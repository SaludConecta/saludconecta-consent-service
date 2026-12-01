using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Emergency;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class EmergencyAccessRepository(ConsentDbContext dbContext) : IEmergencyAccessRepository
{
    public void Add(EmergencyAccess emergencyAccess) => dbContext.EmergencyAccesses.Add(emergencyAccess);

    public Task<EmergencyAccess?> FindAsync(Guid emergencyAccessId, CancellationToken cancellationToken) =>
        dbContext.EmergencyAccesses.FirstOrDefaultAsync(emergencyAccess => emergencyAccess.Id == emergencyAccessId, cancellationToken);

    public async Task<IReadOnlyList<EmergencyAccess>> ListActiveAsync(
        Guid professionalId,
        Guid patientId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await dbContext.EmergencyAccesses
            .AsNoTracking()
            .Where(emergencyAccess => emergencyAccess.ProfessionalId == professionalId
                                      && emergencyAccess.PatientId == patientId
                                      && emergencyAccess.StartsAt <= now
                                      && emergencyAccess.EndsAt > now)
            .OrderByDescending(emergencyAccess => emergencyAccess.EndsAt)
            .ToListAsync(cancellationToken);

    public Task<int> CountStartedBetweenAsync(Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        dbContext.EmergencyAccesses.CountAsync(
            emergencyAccess => emergencyAccess.ProfessionalId == professionalId
                               && emergencyAccess.StartsAt > from
                               && emergencyAccess.StartsAt <= to,
            cancellationToken);

    public async Task<(IReadOnlyList<EmergencyAccess> Items, int Total)> ListByEstablishmentAsync(
        Guid establishmentId,
        ReviewStatus? reviewStatus,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.EmergencyAccesses.AsNoTracking().Where(emergencyAccess => emergencyAccess.EstablishmentId == establishmentId);
        if (reviewStatus is { } status)
        {
            query = query.Where(emergencyAccess => emergencyAccess.ReviewStatus == status);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(emergencyAccess => emergencyAccess.StartsAt)
            .ThenByDescending(emergencyAccess => emergencyAccess.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
        return (items, total);
    }
}
