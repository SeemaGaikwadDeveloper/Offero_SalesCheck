using Offero.Domain.Common;

namespace Offero.Domain.Catalogue;

public enum RetailerStatus
{
    Active = 1,
    Hidden = 2,
}

/// <summary>A fashion retailer or chain. Has stores, carries brands and runs sales.</summary>
public sealed class Retailer : Entity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public string? WebsiteUrl { get; set; }

    public string? LogoUrl { get; set; }

    public string? Description { get; set; }

    /// <summary>Whether the retailer's online shop delivers to Germany.</summary>
    public bool ShipsToDe { get; set; } = true;

    public RetailerStatus Status { get; set; } = RetailerStatus.Active;

    public bool IsSample { get; set; }

    public ICollection<Store> Stores { get; set; } = [];

    public ICollection<Brand> Brands { get; set; } = [];
}
