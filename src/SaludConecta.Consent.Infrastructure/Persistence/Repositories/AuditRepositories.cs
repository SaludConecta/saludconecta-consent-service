using Microsoft.EntityFrameworkCore;
using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Professionals;

namespace SaludConecta.Consent.Infrastructure.Persistence.Repositories;

internal sealed class AccessRecordRepository(ConsentDbContext dbContext) : IAccessRecordRepository
{
    public void Add(AccessRecord record) => dbContext.AccessRecords.Add(record);

    public Task<AccessRecord?> FindAsync(Guid recordId, CancellationToken cancellationToken) =>
        dbContext.AccessRecords.AsNoTracking().FirstOrDefaultAsync(record => record.Id == recordId, cancellationToken);
}

internal sealed class ProfessionalDeactivationRepository(ConsentDbContext dbContext) : IProfessionalDeactivationRepository
{
    public Task<bool> IsDeactivatedAsync(Guid professionalId, CancellationToken cancellationToken) =>
        dbContext.ProfessionalDeactivations.AnyAsync(deactivation => deactivation.ProfessionalId == professionalId, cancellationToken);

    public Task<bool> ExistsAsync(Guid professionalId, CancellationToken cancellationToken) => IsDeactivatedAsync(professionalId, cancellationToken);

    public void Add(ProfessionalDeactivation deactivation) => dbContext.ProfessionalDeactivations.Add(deactivation);
}
