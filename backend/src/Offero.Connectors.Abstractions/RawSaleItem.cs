using System.Text.Json;

namespace Offero.Connectors.Abstractions;

/// <summary>
/// A sale exactly as the source described it. <see cref="Payload"/> is stored verbatim in
/// import_items for audit; <see cref="Candidate"/> is the connector's mapping of that payload
/// onto Offero's fields. Offero never invents sale data: every candidate field must come from the source.
/// </summary>
/// <param name="ExternalRef">Stable id of this sale within the source.</param>
/// <param name="SourceUrl">Public page where shoppers can verify the sale.</param>
/// <param name="Payload">The source data (or the subset that the candidate was derived from).</param>
/// <param name="FetchedAt">When the source was read.</param>
/// <param name="Candidate">Normalised sale, or null when the item could not be mapped (recorded as failed).</param>
/// <param name="Problem">Why <paramref name="Candidate"/> is null.</param>
public sealed record RawSaleItem(
    string ExternalRef,
    string SourceUrl,
    JsonElement Payload,
    DateTimeOffset FetchedAt,
    SaleCandidate? Candidate = null,
    string? Problem = null);
