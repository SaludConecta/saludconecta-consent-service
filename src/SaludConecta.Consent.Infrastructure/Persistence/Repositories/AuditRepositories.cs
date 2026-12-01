using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Professionals;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class AccessRecordRepository(ConsentDbContext dbContext) : IAccessRecordRepository
{
    public void Add(AccessRecord record) => dbContext.AccessRecords.Add(record);

    public Task<AccessRecord?> FindAsync(Guid recordId, CancellationToken cancellationToken) =>
        dbContext.AccessRecords.AsNoTracking().FirstOrDefaultAsync(record => record.Id == recordId, cancellationToken);

    public async Task<(IReadOnlyList<AccessRecord> Items, int Total)> ListForPatientAsync(
        Guid patientId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        Guid? establishmentId,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.AccessRecords.AsNoTracking().Where(record => record.PatientId == patientId);
        if (from is { } start)
        {
            query = query.Where(record => record.AccessedAt >= start);
        }

        if (to is { } end)
        {
            query = query.Where(record => record.AccessedAt < end);
        }

        if (establishmentId is { } establishment)
        {
            query = query.Where(record => record.EstablishmentId == establishment);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(record => record.AccessedAt)
            .ThenByDescending(record => record.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, total);
    }
}

internal sealed class ProfessionalDeactivationRepository(ConsentDbContext dbContext) : IProfessionalDeactivationRepository
{
    public Task<bool> IsDeactivatedAsync(Guid professionalId, CancellationToken cancellationToken) =>
        dbContext.ProfessionalDeactivations.AnyAsync(deactivation => deactivation.ProfessionalId == professionalId, cancellationToken);

    public Task<bool> ExistsAsync(Guid professionalId, CancellationToken cancellationToken) => IsDeactivatedAsync(professionalId, cancellationToken);

    public void Add(ProfessionalDeactivation deactivation) => dbContext.ProfessionalDeactivations.Add(deactivation);
}
