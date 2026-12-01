using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;

namespace SaludConecta.Consent.Application.People;

/// <summary>OpenAPI PersonSummary.</summary>
public sealed record PersonSummaryView(Guid Id, string FullName, EstablishmentReference? Establishment, string? Profession);

/// <summary>
/// Display names come from IAM. If IAM does not answer, the screen still works and shows "Información no
/// disponible" (never an invented value). Lookups are memoized for the current use case.
/// </summary>
public sealed class PeopleResolver(IIdentityDirectory directory)
{
    public const string NotAvailable = "Información no disponible";
    public const string SystemName = "SaludConecta (proceso automático)";

    private readonly Dictionary<Guid, DirectoryUser?> _cache = [];

    /// <summary>A professional (or admin) with their establishment.</summary>
    public async Task<PersonSummaryView> ProfessionalAsync(Guid accountId, Guid? establishmentId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(accountId, cancellationToken);
        var establishment = user?.Establishment
                            ?? (establishmentId is { } id ? new EstablishmentReference(id, NotAvailable) : null);
        return new PersonSummaryView(accountId, user?.FullName ?? NotAvailable, establishment, null);
    }

    /// <summary>A patient, identified by patientId (also for patients without an account).</summary>
    public async Task<PersonSummaryView> PatientAsync(Guid patientId, CancellationToken cancellationToken)
    {
        var user = await FindAsync(patientId, cancellationToken);
        return new PersonSummaryView(patientId, user?.FullName ?? NotAvailable, null, null);
    }

    public static PersonSummaryView System() => new(Guid.Empty, SystemName, null, null);

    private async Task<DirectoryUser?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(id, out var cached))
        {
            return cached;
        }

        DirectoryUser? user;
        try
        {
            user = await directory.FindUserAsync(id, cancellationToken);
        }
        catch (DependencyUnavailableException)
        {
            user = null;
        }

        _cache[id] = user;
        return user;
    }
}
