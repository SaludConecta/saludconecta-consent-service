using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Application.Common;
using SaludConecta.Consent.Application.Consents;
using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Shared;
using SaludConecta.Consent.Infrastructure.Persistence.ReadModels;
using ConsentAggregate = SaludConecta.Consent.Domain.Consents.Consent;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class AccessRequestRepository(ConsentDbContext dbContext) : IAccessRequestRepository, IAccessRequestQueries
{
    public void Add(AccessRequest request) => dbContext.AccessRequests.Add(request);

    public Task<AccessRequest?> FindAsync(Guid requestId, CancellationToken cancellationToken) =>
        dbContext.AccessRequests.FirstOrDefaultAsync(request => request.Id == requestId, cancellationToken);

    public Task<bool> ExistsPendingAsync(Guid professionalId, Guid patientId, CancellationToken cancellationToken) =>
        dbContext.AccessRequests.AnyAsync(
            request => request.ProfessionalId == professionalId
                       && request.PatientId == patientId
                       && request.Status == AccessRequestStatus.PENDING,
            cancellationToken);

    public Task<(IReadOnlyList<AccessRequest> Items, int Total)> ListByProfessionalAsync(
        Guid professionalId,
        Guid? patientId,
        AccessRequestStatus? status,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var query = dbContext.AccessRequests.AsNoTracking().Where(request => request.ProfessionalId == professionalId);
        if (patientId is { } id)
        {
            query = query.Where(request => request.PatientId == id);
        }

        return PageAsync(status is { } value ? query.Where(request => request.Status == value) : query, page, cancellationToken);
    }

    public Task<(IReadOnlyList<AccessRequest> Items, int Total)> ListByPatientAsync(
        Guid patientId,
        AccessRequestStatus? status,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var query = dbContext.AccessRequests.AsNoTracking().Where(request => request.PatientId == patientId);
        return PageAsync(status is { } value ? query.Where(request => request.Status == value) : query, page, cancellationToken);
    }

    private static async Task<(IReadOnlyList<AccessRequest> Items, int Total)> PageAsync(
        IQueryable<AccessRequest> query,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.Id)
            .Skip(page.Skip)
            .Take(page.Size)
            .ToListAsync(cancellationToken);
        return (items, total);
    }
}

internal sealed class ConsentEventStore(ConsentDbContext dbContext) : IConsentEventStore
{
    public void Append(ConsentEvent consentEvent) => dbContext.ConsentEvents.Add(consentEvent);

    public async Task<IReadOnlyList<ConsentEvent>> LoadStreamAsync(Guid requestId, CancellationToken cancellationToken) =>
        await dbContext.ConsentEvents
            .AsNoTracking()
            .Where(consentEvent => consentEvent.RequestId == requestId)
            .OrderBy(consentEvent => consentEvent.Sequence)
            .ToListAsync(cancellationToken);

    public Task<ConsentEvent?> FindAsync(Guid eventId, CancellationToken cancellationToken) =>
        dbContext.ConsentEvents.AsNoTracking().FirstOrDefaultAsync(consentEvent => consentEvent.EventId == eventId, cancellationToken);
}

/// <summary>Event-sourced repository: loads from consent_events and keeps the consents projection in step.</summary>
internal sealed class ConsentRepository(ConsentDbContext dbContext, IConsentEventStore eventStore) : IConsentRepository
{
    public async Task<ConsentAggregate?> GetAsync(Guid consentId, CancellationToken cancellationToken)
    {
        var requestId = await dbContext.ConsentEvents
            .Where(consentEvent => consentEvent.ConsentId == consentId)
            .Select(consentEvent => (Guid?)consentEvent.RequestId)
            .FirstOrDefaultAsync(cancellationToken);
        return requestId is { } id ? ConsentAggregate.Rehydrate(await eventStore.LoadStreamAsync(id, cancellationToken)) : null;
    }

    public async Task SaveAsync(ConsentAggregate consent, CancellationToken cancellationToken)
    {
        foreach (var consentEvent in consent.PendingEvents)
        {
            eventStore.Append(consentEvent);
        }

        consent.ClearPendingEvents();

        var projection = await dbContext.Consents.FirstOrDefaultAsync(row => row.ConsentId == consent.Id, cancellationToken);
        if (projection is null)
        {
            projection = new ConsentProjection { ConsentId = consent.Id };
            dbContext.Consents.Add(projection);
        }

        projection.RequestId = consent.RequestId;
        projection.PatientId = consent.PatientId;
        projection.ProfessionalId = consent.ProfessionalId;
        projection.EstablishmentId = consent.EstablishmentId;
        projection.Purpose = consent.Purpose.ToString();
        projection.Scope = consent.Scope.ToString();
        projection.ValidFrom = consent.ValidFrom;
        projection.ValidUntil = consent.ValidUntil;
        projection.Status = consent.Status.ToString();
        projection.RevokedAt = consent.RevokedAt;
        projection.ExpiredAt = consent.ExpiredAt;
        projection.Version = consent.Version;
    }
}

internal sealed class ConsentReadModel(ConsentDbContext dbContext) : IConsentReadModel
{
    private static readonly string Active = nameof(ConsentStatus.ACTIVE);
    private static readonly string Expired = nameof(ConsentStatus.EXPIRED);
    private static readonly string Revoked = nameof(ConsentStatus.REVOKED);

    public async Task<(IReadOnlyList<ConsentSummary> Items, int Total)> ListForPatientAsync(
        Guid patientId,
        ConsentStatus? status,
        DateTimeOffset now,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var query = dbContext.Consents.AsNoTracking().Where(consent => consent.PatientId == patientId);
        query = status switch
        {
            ConsentStatus.ACTIVE => query.Where(consent => consent.Status == Active && consent.ValidUntil > now),
            ConsentStatus.EXPIRED => query.Where(consent => consent.Status == Expired || (consent.Status == Active && consent.ValidUntil <= now)),
            ConsentStatus.REVOKED => query.Where(consent => consent.Status == Revoked),
            _ => query,
        };

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(consent => consent.ValidFrom)
            .ThenByDescending(consent => consent.ConsentId)
            .Skip(page.Skip)
            .Take(page.Size)
            .ToListAsync(cancellationToken);
        return (rows.Select(row => ToSummary(row, now)).ToList(), total);
    }

    public async Task<ConsentSummary?> FindAsync(Guid consentId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var row = await dbContext.Consents.AsNoTracking().FirstOrDefaultAsync(consent => consent.ConsentId == consentId, cancellationToken);
        return row is null ? null : ToSummary(row, now);
    }

    public async Task<IReadOnlyList<ConsentSummary>> ListActiveAsync(
        Guid professionalId,
        Guid patientId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Consents
            .AsNoTracking()
            .Where(consent => consent.ProfessionalId == professionalId
                              && consent.PatientId == patientId
                              && consent.Status == Active
                              && consent.ValidFrom <= now
                              && consent.ValidUntil > now)
            .ToListAsync(cancellationToken);
        return rows.Select(row => ToSummary(row, now)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> ListProfessionalsWithActiveConsentAsync(
        Guid patientId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await dbContext.Consents
            .AsNoTracking()
            .Where(consent => consent.PatientId == patientId
                              && consent.Status == Active
                              && consent.ValidFrom <= now
                              && consent.ValidUntil > now)
            .Select(consent => consent.ProfessionalId)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ConsentSummary>> ListForPairAsync(
        Guid professionalId,
        Guid patientId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Consents
            .AsNoTracking()
            .Where(consent => consent.ProfessionalId == professionalId && consent.PatientId == patientId)
            .OrderByDescending(consent => consent.ValidFrom)
            .ToListAsync(cancellationToken);
        return rows.Select(row => ToSummary(row, now)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> ListDueForExpirationAsync(DateTimeOffset now, int max, CancellationToken cancellationToken) =>
        await dbContext.Consents
            .AsNoTracking()
            .Where(consent => consent.Status == Active && consent.ValidUntil <= now)
            .OrderBy(consent => consent.ValidUntil)
            .Select(consent => consent.ConsentId)
            .Take(max)
            .ToListAsync(cancellationToken);

    internal static ConsentSummary ToSummary(ConsentProjection row, DateTimeOffset now)
    {
        var status = Enum.Parse<ConsentStatus>(row.Status);
        if (status == ConsentStatus.ACTIVE && now >= row.ValidUntil)
        {
            status = ConsentStatus.EXPIRED;
        }

        return new ConsentSummary(
            row.ConsentId,
            row.RequestId,
            row.PatientId,
            row.ProfessionalId,
            row.EstablishmentId,
            Enum.Parse<Purpose>(row.Purpose),
            Scope.Parse(row.Scope),
            row.ValidFrom,
            row.ValidUntil,
            status,
            row.RevokedAt);
    }
}
