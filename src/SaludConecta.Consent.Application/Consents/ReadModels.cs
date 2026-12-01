using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.Application.Consents;

/// <summary>Row of the consents projection, with the status already effective at the query instant.</summary>
public sealed record ConsentSummary(
    Guid ConsentId,
    Guid RequestId,
    Guid PatientId,
    Guid ProfessionalId,
    Guid EstablishmentId,
    Purpose Purpose,
    Scope Scope,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidUntil,
    ConsentStatus Status,
    DateTimeOffset? RevokedAt);

/// <summary>Queries over the consents projection (read side of the event-sourced aggregate).</summary>
public interface IConsentReadModel
{
    Task<(IReadOnlyList<ConsentSummary> Items, int Total)> ListForPatientAsync(
        Guid patientId,
        ConsentStatus? status,
        DateTimeOffset now,
        PageRequest page,
        CancellationToken cancellationToken);

    Task<ConsentSummary?> FindAsync(Guid consentId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Consents of the professional over the patient that are ACTIVE now.</summary>
    Task<IReadOnlyList<ConsentSummary>> ListActiveAsync(Guid professionalId, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Professionals holding a consent in force over the patient (high-priority alert notifications).</summary>
    Task<IReadOnlyList<Guid>> ListProfessionalsWithActiveConsentAsync(Guid patientId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Every consent of the professional over the patient, most recent first.</summary>
    Task<IReadOnlyList<ConsentSummary>> ListForPairAsync(Guid professionalId, Guid patientId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>ACTIVE consents whose validity already ended (input of the expiration job).</summary>
    Task<IReadOnlyList<Guid>> ListDueForExpirationAsync(DateTimeOffset now, int max, CancellationToken cancellationToken);
}

/// <summary>Queries over access requests.</summary>
public interface IAccessRequestQueries
{
    Task<(IReadOnlyList<AccessRequest> Items, int Total)> ListByProfessionalAsync(
        Guid professionalId,
        Guid? patientId,
        AccessRequestStatus? status,
        PageRequest page,
        CancellationToken cancellationToken);

    Task<(IReadOnlyList<AccessRequest> Items, int Total)> ListByPatientAsync(
        Guid patientId,
        AccessRequestStatus? status,
        PageRequest page,
        CancellationToken cancellationToken);
}
