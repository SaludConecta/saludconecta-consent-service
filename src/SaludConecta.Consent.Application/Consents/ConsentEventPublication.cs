using SaludConecta.Consent.Application.Abstractions;
using SaludConecta.Consent.Application.IntegrationEvents;
using SaludConecta.Consent.Application.Integrity;
using SaludConecta.Consent.Domain.Consents;

namespace SaludConecta.Consent.Application.Consents;

/// <summary>
/// Side effects of every consent event, committed in the same transaction as the event itself (TS004):
/// its evidence entry and its integration event (outbox).
/// </summary>
internal static class ConsentEventPublication
{
    public static void Publish(ConsentEvent consentEvent, IEvidenceRecorder evidence, IIntegrationEventOutbox outbox)
    {
        evidence.Record(EvidenceContent.For(consentEvent));
        outbox.Enqueue(ToIntegrationEvent(consentEvent));
    }

    internal static IIntegrationEvent ToIntegrationEvent(ConsentEvent consentEvent) => consentEvent.Type switch
    {
        ConsentEventType.REQUESTED => new AccessRequestedEvent(
            consentEvent.RequestId,
            consentEvent.PatientId,
            consentEvent.ProfessionalId,
            consentEvent.EstablishmentId,
            consentEvent.Purpose.ToString()),
        ConsentEventType.GRANTED => new ConsentGrantedEvent(
            consentEvent.ConsentId!.Value,
            consentEvent.RequestId,
            consentEvent.PatientId,
            consentEvent.ProfessionalId,
            consentEvent.Scope!.ToNames(),
            consentEvent.ValidUntil!.Value),
        ConsentEventType.DENIED => new ConsentDeniedEvent(consentEvent.RequestId, consentEvent.PatientId, consentEvent.ProfessionalId),
        ConsentEventType.REVOKED => new ConsentRevokedEvent(
            consentEvent.ConsentId!.Value,
            consentEvent.PatientId,
            consentEvent.ProfessionalId,
            consentEvent.OccurredAt),
        ConsentEventType.EXPIRED => new ConsentExpiredEvent(consentEvent.ConsentId!.Value, consentEvent.PatientId, consentEvent.ProfessionalId),
        _ => throw new ArgumentOutOfRangeException(nameof(consentEvent), consentEvent.Type, "Unknown consent event type."),
    };
}
