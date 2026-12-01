namespace SaludConecta.Consent.Interfaces.Resources;

public sealed record EstablishmentSummaryResource(Guid EstablishmentId, string Name);

/// <summary>OpenAPI PersonSummary.</summary>
public sealed record PersonSummaryResource(Guid Id, string FullName, EstablishmentSummaryResource? Establishment, string? Profession);

/// <summary>Paged list (page is 1-based).</summary>
public sealed record PageResource<T>(IReadOnlyList<T> Items, int Page, int Size, int Total);
