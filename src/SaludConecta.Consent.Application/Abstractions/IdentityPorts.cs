namespace SaludConecta.Consent.Application.Abstractions;

/// <summary>Establishment reference as published by IAM.</summary>
public sealed record EstablishmentReference(Guid EstablishmentId, string Name);

/// <summary>Display data of a user or known patient, read from IAM (GET /internal/v1/users/{userId}).</summary>
public sealed record DirectoryUser(
    Guid UserId,
    string Role,
    string FullName,
    EstablishmentReference? Establishment,
    Guid? PatientId,
    string Status,
    bool HasAccount);

/// <summary>Read-only access to IAM user data (names to display, patient ownership).</summary>
public interface IIdentityDirectory
{
    /// <summary>Returns null when IAM does not know the id. Throws <see cref="Exceptions.DependencyUnavailableException"/> if IAM cannot be reached.</summary>
    Task<DirectoryUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>Outcome of a re-authentication against IAM.</summary>
public enum CredentialVerificationResult
{
    Valid,
    Invalid,
    Locked,
}

/// <summary>Re-authentication of a professional before an emergency access (POST /internal/v1/credentials/verify).</summary>
public interface ICredentialVerifier
{
    Task<CredentialVerificationResult> VerifyAsync(Guid accountId, string password, CancellationToken cancellationToken);
}
