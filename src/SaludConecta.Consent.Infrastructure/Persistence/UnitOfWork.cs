using Microsoft.EntityFrameworkCore;
using Npgsql;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;

namespace SaludConecta.Consent.Infrastructure.Persistence;

internal sealed class UnitOfWork(ConsentDbContext dbContext) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent change won the race (e.g. two revocations of the same consent).
            throw new ConflictException("La operación entra en conflicto con un cambio simultáneo. Actualice e intente nuevamente.");
        }
    }
}
