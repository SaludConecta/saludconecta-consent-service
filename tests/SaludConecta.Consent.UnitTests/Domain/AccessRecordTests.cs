using SaludConecta.Consent.Domain.Audit;
using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;
using static SaludConecta.Consent.UnitTests.Domain.ConsentTestData;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class AccessRecordTests
{
    [Fact]
    public void Should_RecordWhoWhatWhenAndBasis_When_Created()
    {
        var consentId = Guid.NewGuid();

        var record = AccessRecord.Create(ProfessionalId, AccessActorRole.PROFESSIONAL, PatientId, EstablishmentId, ClinicalCategory.ALLERGIES,
            "Resumen clínico", ["AllergyIntolerance/1"], LegalBasis.CONSENT, consentId, null, Now);

        Assert.Equal(consentId, record.ConsentId);
        Assert.Equal(Now, record.AccessedAt);
        Assert.Equal(["AllergyIntolerance/1"], record.ResourceIds);
    }

    [Fact]
    public void Should_Reject_When_ConsentBasisHasNoConsent()
    {
        Assert.Throws<DomainValidationException>(() => AccessRecord.Create(ProfessionalId, AccessActorRole.PROFESSIONAL, PatientId, EstablishmentId,
            ClinicalCategory.ALLERGIES, "Resumen clínico", [], LegalBasis.CONSENT, null, null, Now));
    }

    [Fact]
    public void Should_Reject_When_ProfessionalClaimsOwnerBasis()
    {
        Assert.Throws<DomainValidationException>(() => AccessRecord.Create(ProfessionalId, AccessActorRole.PROFESSIONAL, PatientId, null,
            ClinicalCategory.ALLERGIES, "Resumen clínico", [], LegalBasis.OWNER, null, null, Now));
    }
}
