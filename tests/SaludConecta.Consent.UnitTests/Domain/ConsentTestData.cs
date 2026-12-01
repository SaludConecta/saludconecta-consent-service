using SaludConecta.Consent.Domain.AccessRequests;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.UnitTests.Domain;

internal static class ConsentTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    public static readonly Guid PatientId = Guid.Parse("22222222-0000-0000-0000-000000000001");
    public static readonly Guid ProfessionalId = Guid.Parse("33333333-0000-0000-0000-000000000002");
    public static readonly Guid EstablishmentId = Guid.Parse("11111111-0000-0000-0000-000000000001");

    public static AccessRequest PendingRequest(int hours = 72, Scope? scope = null) =>
        AccessRequest.Create(
            ProfessionalId,
            EstablishmentId,
            PatientId,
            Purpose.CONSULTATION,
            scope ?? Scope.Of(ClinicalCategory.ALLERGIES, ClinicalCategory.CONDITIONS, ClinicalCategory.MEDICATIONS, ClinicalCategory.OBSERVATIONS),
            hours,
            AccessJustification.Create("Control de hipertensión, revisar medicación actual."),
            Now).Request;
}
