using Microsoft.EntityFrameworkCore;
using Npgsql;
using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Infrastructure.Integrity;

namespace SaludConecta.Consent.Infrastructure.Persistence;

/// <summary>
/// Commits the state change, its events, its evidence entries and its outbox messages in one transaction (TS004).
/// </summary>
internal sealed class UnitOfWork(ConsentDbContext dbContext, EvidenceRecorder evidenceRecorder, EvidenceChainWriter chainWriter)
    : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!evidenceRecorder.HasPending)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            if (dbContext.Database.CurrentTransaction is not null)
            {
                await chainWriter.AppendAsync(evidenceRecorder.TakePending(), cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await chainWriter.AppendAsync(evidenceRecorder.TakePending(), cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent change won the race (e.g. two revocations of the same consent).
            throw new ConflictException("La operación entra en conflicto con un cambio simultáneo. Actualice e intente nuevamente.");
        }
    }
}
