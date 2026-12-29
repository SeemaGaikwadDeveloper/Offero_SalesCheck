using Offero.Domain.Common;

namespace Offero.Domain.Catalogue;

public sealed class Brand : Entity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? WebsiteUrl { get; set; }

    public bool IsSample { get; set; }
}
