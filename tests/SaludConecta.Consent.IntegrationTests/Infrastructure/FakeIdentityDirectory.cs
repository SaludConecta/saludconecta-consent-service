using System.Collections.Concurrent;
using SaludConecta.Consent.Application.Abstractions;

namespace SaludConecta.Consent.IntegrationTests.Infrastructure;

/// <summary>In-memory stand-in for IAM (users and re-authentication).</summary>
public sealed class FakeIdentityDirectory : IIdentityDirectory, ICredentialVerifier
{
    public const string ValidPassword = "Demo1234!";

    private readonly ConcurrentDictionary<Guid, DirectoryUser> _users = new();
    private readonly ConcurrentDictionary<Guid, bool> _locked = new();

    public void Add(DirectoryUser user)
    {
        _users[user.UserId] = user;
        if (user.PatientId is { } patientId && user.UserId != patientId)
        {
            // IAM resolves a patientId to the account that owns it.
            _users[patientId] = user;
        }
    }

    public void Lock(Guid accountId) => _locked[accountId] = true;

    public Task<DirectoryUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(_users.GetValueOrDefault(userId));

    public Task<CredentialVerificationResult> VerifyAsync(Guid accountId, string password, CancellationToken cancellationToken)
    {
        if (_locked.ContainsKey(accountId))
        {
            return Task.FromResult(CredentialVerificationResult.Locked);
        }

        return Task.FromResult(_users.ContainsKey(accountId) && password == ValidPassword
            ? CredentialVerificationResult.Valid
            : CredentialVerificationResult.Invalid);
    }
}
