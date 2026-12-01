using SaludConecta.Consent.Domain.Common;
using SaludConecta.Consent.Domain.Shared;

namespace SaludConecta.Consent.UnitTests.Domain;

public sealed class ScopeTests
{
    [Fact]
    public void Should_RemoveDuplicatesAndKeepEnumOrder_When_Created()
    {
        var scope = Scope.Of(ClinicalCategory.MEDICATIONS, ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS);

        Assert.Equal([ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS], scope.Categories);
        Assert.Equal("ALLERGIES,MEDICATIONS", scope.ToString());
        Assert.Equal(scope, Scope.Parse("MEDICATIONS,ALLERGIES"));
    }

    [Fact]
    public void Should_Reject_When_Empty()
    {
        Assert.Throws<DomainValidationException>(() => Scope.Of(Array.Empty<ClinicalCategory>()));
    }

    [Fact]
    public void Should_DetectSubset_When_ComparingScopes()
    {
        var requested = Scope.Of(ClinicalCategory.ALLERGIES, ClinicalCategory.MEDICATIONS);

        Assert.True(Scope.Of(ClinicalCategory.ALLERGIES).IsSubsetOf(requested));
        Assert.False(Scope.Of(ClinicalCategory.DOCUMENTS).IsSubsetOf(requested));
    }
}
