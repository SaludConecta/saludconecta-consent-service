using System.Text.Json.Nodes;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Consents;
using SaludConecta.Consent.Domain.Integrity;

namespace SaludConecta.Consent.Application.Integrity;

/// <summary>
/// Minimal content certified by each evidence entry. The same function is used when recording and when verifying,
/// so any later change of the stored row changes the hash. Identifiers and metadata only, never clinical data.
/// </summary>
public static class EvidenceContent
{
    public static string ChainKeyFor(Guid patientId) => patientId.ToString();

    public static EvidenceSubject For(ConsentEvent consentEvent) => new(
        EvidenceSubjectType.CONSENT_EVENT,
        consentEvent.EventId,
        ChainKeyFor(consentEvent.PatientId),
        Of(consentEvent));

    public static JsonObject Of(ConsentEvent consentEvent) => new()
    {
        ["eventId"] = consentEvent.EventId.ToString(),
        ["requestId"] = consentEvent.RequestId.ToString(),
        ["sequence"] = consentEvent.Sequence,
        ["type"] = consentEvent.Type.ToString(),
        ["consentId"] = consentEvent.ConsentId?.ToString(),
        ["patientId"] = consentEvent.PatientId.ToString(),
        ["professionalId"] = consentEvent.ProfessionalId.ToString(),
        ["establishmentId"] = consentEvent.EstablishmentId.ToString(),
        ["purpose"] = consentEvent.Purpose.ToString(),
        ["scope"] = consentEvent.Scope is { } scope ? new JsonArray(scope.ToNames().Select(name => (JsonNode?)name).ToArray()) : null,
        ["validFrom"] = Instant(consentEvent.ValidFrom),
        ["validUntil"] = Instant(consentEvent.ValidUntil),
        ["actorKind"] = consentEvent.ActorKind.ToString(),
        ["actorId"] = consentEvent.ActorId?.ToString(),
        ["occurredAt"] = Timestamps.ToCanonicalString(consentEvent.OccurredAt),
    };

    internal static string? Instant(DateTimeOffset? value) => value is { } instant ? Timestamps.ToCanonicalString(instant) : null;
}
