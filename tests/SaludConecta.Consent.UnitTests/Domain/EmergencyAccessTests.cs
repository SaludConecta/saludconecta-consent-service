using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Emergency;
using SaludConecta.Consent.Domain.Shared;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class EmergencyAccessTests
{
    private const string Justification = "Paciente inconsciente ingresado por emergencia, sin acompañantes.";

    [Fact]
    public void Should_Last24HoursWithFixedScopePendingReview_When_Activated()
    {
        var access = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.UNCONSCIOUS_PATIENT, Justification, Now);

        Assert.Equal(Now.AddHours(24), access.EndsAt);
        Assert.Equal(
            [ClinicalCategory.ALLERGIES, ClinicalCategory.CONDITIONS, ClinicalCategory.MEDICATIONS, ClinicalCategory.OBSERVATIONS],
            access.Scope.Categories);
        Assert.False(access.Scope.Contains(ClinicalCategory.DOCUMENTS));
        Assert.Equal(ReviewStatus.PENDING, access.ReviewStatus);
        Assert.True(access.IsActiveAt(Now.AddHours(23)));
        Assert.False(access.IsActiveAt(Now.AddHours(24)));
    }

    [Fact]
    public void Should_RejectShortJustification_When_Activating()
    {
        var exception = Assert.Throws<DomainValidationException>(() =>
            EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.OTHER, "urgente", Now));

        Assert.Equal("justification", exception.Field);
    }

    [Fact]
    public void Should_StoreDecisionAndObservation_When_AdminReviews()
    {
        var access = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.LIFE_THREATENING, Justification, Now);
        var adminId = Guid.NewGuid();

        access.Review(adminId, ReviewStatus.NOT_JUSTIFIED, "No se encontró registro de la emergencia.", Now.AddDays(1));

        Assert.Equal(ReviewStatus.NOT_JUSTIFIED, access.ReviewStatus);
        Assert.Equal(adminId, access.ReviewedBy);
        Assert.Equal("No se encontró registro de la emergencia.", access.ReviewObservation);
    }

    [Fact]
    public void Should_RejectSecondReview_When_AlreadyReviewed()
    {
        var access = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.LIFE_THREATENING, Justification, Now);
        access.Review(Guid.NewGuid(), ReviewStatus.JUSTIFIED, "Correcto.", Now);

        Assert.Throws<BusinessRuleViolationException>(() => access.Review(Guid.NewGuid(), ReviewStatus.NOT_JUSTIFIED, "Cambio de opinión.", Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ok")]
    public void Should_RequireObservation_When_Reviewing(string? observation)
    {
        var access = EmergencyAccess.Activate(ProfessionalId, EstablishmentId, PatientId, EmergencyReason.LIFE_THREATENING, Justification, Now);

        var exception = Assert.Throws<DomainValidationException>(() => access.Review(Guid.NewGuid(), ReviewStatus.JUSTIFIED, observation, Now));

        Assert.Equal("observation", exception.Field);
    }
}
