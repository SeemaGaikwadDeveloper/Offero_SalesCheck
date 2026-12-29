namespace Offero.Application.Common;

public sealed record NamedRef(Guid Id, string Name, string Slug);

public sealed record RetailerRef(Guid Id, string Name, string Slug, string? LogoUrl);

public sealed record CategoryRef(Guid Id, string Slug, string Name);

/// <summary>A facet value with the number of matching results.</summary>
public sealed record FacetCount(string Key, string Label, int Count);
