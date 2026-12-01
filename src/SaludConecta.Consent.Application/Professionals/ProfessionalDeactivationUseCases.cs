using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.Exceptions;
using SaludConecta.Consent.Domain.Professionals;

namespace SaludConecta.Consent.Application.Professionals;

/// <summary>Reaction to ProfessionalDeactivatedEvent (IAM): the professional stops being authorized at once.</summary>
public sealed record RecordProfessionalDeactivationCommand(Guid ProfessionalId, Guid EstablishmentId, DateTimeOffset DeactivatedAt);

public sealed class RecordProfessionalDeactivationCommandHandler(
    IProfessionalDeactivationRepository deactivations,
    IUnitOfWork unitOfWork) : ICommandHandler<RecordProfessionalDeactivationCommand, Unit>
{
    public async Task<Unit> HandleAsync(RecordProfessionalDeactivationCommand command, CancellationToken cancellationToken)
    {
        if (!await deactivations.ExistsAsync(command.ProfessionalId, cancellationToken))
        {
            deactivations.Add(ProfessionalDeactivation.Create(command.ProfessionalId, command.EstablishmentId, command.DeactivatedAt));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

internal static class ProfessionalGuard
{
    public static async Task EnsureActiveAsync(this IProfessionalDeactivationRepository deactivations, Guid professionalId, CancellationToken cancellationToken)
    {
        if (await deactivations.IsDeactivatedAsync(professionalId, cancellationToken))
        {
            throw new ForbiddenException("Su cuenta está desactivada.");
        }
    }
}
