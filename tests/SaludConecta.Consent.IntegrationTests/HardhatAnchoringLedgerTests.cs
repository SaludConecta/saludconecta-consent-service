using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Nethereum.Hex.HexTypes;
using Nethereum.Web3;
using Nethereum.Web3.Accounts;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Infrastructure.Blockchain;

namespace SaludConecta.Consent.IntegrationTests;

/// <summary>
/// Smoke test of the Nethereum adapter against a real IntegrityAnchor on a local Hardhat node
/// (`npx hardhat node` in saludconecta-anchoring-contract). Skipped when no node answers at HARDHAT_RPC_URL.
/// </summary>
public sealed class HardhatAnchoringLedgerTests
{
    // Hardhat's public test account #0 (also used by local-env/docker-compose.yml). Not a secret.
    private const string DefaultTestKey = "0xac0974bec39a17e36ba4a6b4d238ff944bacb478cbed5efcae784d7bf4f2ff80";
    private static readonly string RpcUrl = Environment.GetEnvironmentVariable("HARDHAT_RPC_URL") ?? "http://127.0.0.1:8545";
    private static readonly string PrivateKey = Environment.GetEnvironmentVariable("HARDHAT_PRIVATE_KEY") ?? DefaultTestKey;

    [Fact]
    public async Task Should_PublishAndReadOneRootPerPeriod_When_ContractIsDeployed()
    {
        Assert.SkipUnless(await IsNodeUpAsync(), $"No Hardhat node at {RpcUrl}.");
        var deploymentFile = await DeployAsync();
        var ledger = new NethereumAnchoringLedger(
            new AnchoringOptions { RpcUrl = RpcUrl, DeploymentFile = deploymentFile, PrivateKey = PrivateKey },
            NullLogger<NethereumAnchoringLedger>.Instance);
        var periodId = RandomNumberGenerator.GetInt32(100_000, int.MaxValue);
        var root = RandomNumberGenerator.GetBytes(32);

        Assert.Null(await ledger.FindAsync(periodId, TestContext.Current.CancellationToken));
        var transactionHash = await ledger.PublishAsync(periodId, root, TestContext.Current.CancellationToken);
        var anchored = await ledger.FindAsync(periodId, TestContext.Current.CancellationToken);

        Assert.Matches("^0x[0-9a-f]{64}$", transactionHash);
        Assert.Equal(root, anchored!.Root);
        Assert.True(anchored.AnchoredAt > DateTimeOffset.UnixEpoch);
        await Assert.ThrowsAsync<DependencyUnavailableException>(() =>
            ledger.PublishAsync(periodId, RandomNumberGenerator.GetBytes(32), TestContext.Current.CancellationToken));
    }

    /// <summary>Deploys a fresh IntegrityAnchor from the contract repo's artifact and writes a deployment file like deploy.ts.</summary>
    private static async Task<string> DeployAsync()
    {
        var artifactPath = Path.Combine(FindWorkspace(), "saludconecta-anchoring-contract", "artifacts", "contracts", "IntegrityAnchor.sol", "IntegrityAnchor.json");
        Assert.SkipUnless(File.Exists(artifactPath), "The anchoring contract has not been compiled.");
        using var artifact = JsonDocument.Parse(await File.ReadAllTextAsync(artifactPath, TestContext.Current.CancellationToken));
        var abi = artifact.RootElement.GetProperty("abi").GetRawText();
        var bytecode = artifact.RootElement.GetProperty("bytecode").GetString()!;
        var account = new Account(PrivateKey);
        var web3 = new Web3(account, RpcUrl);
        var receipt = await web3.Eth.DeployContract.SendRequestAndWaitForReceiptAsync(
            abi, bytecode, account.Address, new HexBigInteger(3_000_000), null, account.Address);

        var path = Path.Combine(Path.GetTempPath(), $"consent-anchor-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            path,
            $$"""{"contractName":"IntegrityAnchor","address":"{{receipt.ContractAddress}}","abi":{{abi}}}""",
            TestContext.Current.CancellationToken);
        return path;
    }

    private static async Task<bool> IsNodeUpAsync()
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var response = await client.PostAsJsonAsync(RpcUrl, new { jsonrpc = "2.0", method = "eth_chainId", @params = Array.Empty<object>(), id = 1 });
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static string FindWorkspace()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "saludconecta-anchoring-contract")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? AppContext.BaseDirectory;
    }
}
