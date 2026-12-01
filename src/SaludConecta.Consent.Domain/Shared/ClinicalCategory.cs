namespace SaludConecta.Consent.Domain.Shared;

/// <summary>Clinical information categories an access can cover (OpenAPI ClinicalCategory).</summary>
public enum ClinicalCategory
{
    ALLERGIES,
    CONDITIONS,
    MEDICATIONS,
    OBSERVATIONS,
    ENCOUNTERS,
    DOCUMENTS,
}

/// <summary>Why a professional requests access.</summary>
public enum Purpose
{
    CONSULTATION,
    REFERRAL,
}
