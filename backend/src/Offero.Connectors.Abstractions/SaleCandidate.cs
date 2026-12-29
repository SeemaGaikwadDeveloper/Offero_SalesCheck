using Offero.Domain.Sales;

namespace Offero.Connectors.Abstractions;

/// <summary>
/// A sale mapped from source data onto Offero's model, before validation and de-duplication.
/// StartsAt null: the source gives no start, the pipeline uses the time it first saw the sale.
/// EndsAt null: no announced end. BrandNames are matched to existing brands only.
/// CategorySlugs are Offero category slugs (women, men, shoes, …).
/// </summary>
public sealed record SaleCandidate(
    string Title,
    string? Description,
    string Language,
    SaleType SaleType,
    SaleChannel Channel,
    int? DiscountMinPct,
    int? DiscountMaxPct,
    string? DiscountText,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string SourceUrl,
    IReadOnlyList<string> BrandNames,
    IReadOnlyList<string> CategorySlugs,
    IReadOnlyList<CandidateTranslation> Translations);

public sealed record CandidateTranslation(string Locale, string Title, string? Description);
