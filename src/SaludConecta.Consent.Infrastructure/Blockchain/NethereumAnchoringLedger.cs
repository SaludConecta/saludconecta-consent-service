using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nethereum.ABI.FunctionEncoding.Attributes;
using Nethereum.Contracts;
using Nethereum.Hex.HexTypes;
using Nethereum.Web3;
using Nethereum.Web3.Accounts;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Application.Integrity;

namespace SaludConecta.Consent.Infrastructure.Blockchain;

public sealed class AnchoringOptions
{
    public const string SectionName = "Anchoring";

    /// <summary>Runs BlockchainAnchoringJob (daily at <see cref="RunAtUtc"/>).</summary>
    public bool Enabled { get; set; } = true;

    public string RunAtUtc { get; set; } = "00:10";

    public string RpcUrl { get; set; } = string.Empty;

    /// <summary>deployments/localhost.json of saludconecta-anchoring-contract (address and ABI).</summary>
    public string DeploymentFile { get; set; } = string.Empty;

    /// <summary>Key of the "anchorer" account. Only through configuration (environment), never in the repository.</summary>
    public string PrivateKey { get; set; } = string.Empty;

    public int ReceiptTimeoutSeconds { get; set; } = 60;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(RpcUrl) && !string.IsNullOrWhiteSpace(DeploymentFile) && !string.IsNullOrWhiteSpace(PrivateKey);
}

/// <summary>When Anchoring__* is not configured: entries stay MATCH_PENDING_ANCHOR and anchoring reports 503.</summary>
internal sealed class UnconfiguredAnchoringLedger : IAnchoringLedger
{
    private const string Message = "El anclaje en blockchain no está configurado.";

    public Task<string> PublishAsync(long periodId, byte[] root, CancellationToken cancellationToken) =>
        throw new DependencyUnavailableException(Message);

    public Task<LedgerAnchor?> FindAsync(long periodId, CancellationToken cancellationToken) =>
        throw new DependencyUnavailableException(Message);
}

/// <summary>IntegrityAnchor through JSON-RPC (Nethereum). Address and ABI come from the deployment file.</summary>
internal sealed class NethereumAnchoringLedger : IAnchoringLedger
{
    private readonly AnchoringOptions _options;
    private readonly ILogger<NethereumAnchoringLedger> _logger;
    private readonly Lazy<(Contract Contract, string From)> _contract;

    public NethereumAnchoringLedger(AnchoringOptions options, ILogger<NethereumAnchoringLedger> logger)
    {
        _options = options;
        _logger = logger;
        _contract = new Lazy<(Contract, string)>(Load);
    }

    public async Task<string> PublishAsync(long periodId, byte[] root, CancellationToken cancellationToken)
    {
        try
        {
            var (contract, from) = _contract.Value;
            var anchor = contract.GetFunction("anchor");
            var arguments = new object[] { (ulong)periodId, root };
            var gas = await anchor.EstimateGasAsync(from, null, null, arguments);
            using var receiptTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            receiptTimeout.CancelAfter(TimeSpan.FromSeconds(_options.ReceiptTimeoutSeconds));
            var receipt = await anchor.SendTransactionAndWaitForReceiptAsync(from, gas, new HexBigInteger(0), receiptTimeout, arguments);
            if (receipt.Status?.Value != BigInteger.One)
            {
                throw new DependencyUnavailableException("La transacción de anclaje fue rechazada por la red.");
            }

            _logger.LogInformation("Anchored period {PeriodId} in transaction {TransactionHash}", periodId, receipt.TransactionHash);
            return receipt.TransactionHash;
        }
        catch (Exception exception) when (exception is not DependencyUnavailableException && !cancellationToken.IsCancellationRequested)
        {
            throw new DependencyUnavailableException("No se pudo publicar el anclaje en la red blockchain.", exception);
        }
    }

    public async Task<LedgerAnchor?> FindAsync(long periodId, CancellationToken cancellationToken)
    {
        try
        {
            var output = await _contract.Value.Contract.GetFunction("getAnchor")
                .CallDeserializingToObjectAsync<GetAnchorOutput>((ulong)periodId);
            return output.Root.All(b => b == 0)
                ? null
                : new LedgerAnchor(output.Root, DateTimeOffset.FromUnixTimeSeconds((long)output.AnchoredAt));
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependencyUnavailableException("No se pudo consultar el anclaje en la red blockchain.", exception);
        }
    }

    private (Contract Contract, string From) Load()
    {
        using var deployment = JsonDocument.Parse(File.ReadAllText(_options.DeploymentFile));
        var address = deployment.RootElement.GetProperty("address").GetString()
                      ?? throw new InvalidOperationException("The deployment file has no address.");
        var abi = deployment.RootElement.GetProperty("abi").GetRawText();
        var account = new Account(_options.PrivateKey);
        var web3 = new Web3(account, _options.RpcUrl);
        return (web3.Eth.GetContract(abi, address), account.Address);
    }

    [FunctionOutput]
    public sealed class GetAnchorOutput : IFunctionOutputDTO
    {
        [Parameter("bytes32", "root", 1)]
        public byte[] Root { get; set; } = [];

        [Parameter("uint64", "anchoredAt", 2)]
        public ulong AnchoredAt { get; set; }

        [Parameter("uint256", "blockNumber", 3)]
        public BigInteger BlockNumber { get; set; }
    }
}
