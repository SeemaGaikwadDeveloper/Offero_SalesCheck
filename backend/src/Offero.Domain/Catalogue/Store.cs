using NetTopologySuite.Geometries;
using Offero.Domain.Common;
using Offero.Domain.Geography;

namespace Offero.Domain.Catalogue;

public enum StoreStatus
{
    Active = 1,
    Closed = 2,
    Hidden = 3,
}

/// <summary>A physical shop of a retailer.</summary>
public sealed class Store : Entity
{
    public Guid RetailerId { get; set; }

    public Retailer Retailer { get; set; } = null!;

    public string Name { get; set; } = string.Empty;

    public string Street { get; set; } = string.Empty;

    public string? HouseNumber { get; set; }

    public string Postcode { get; set; } = string.Empty;

    public Guid CityId { get; set; }

    public City City { get; set; } = null!;

    public Point Location { get; set; } = null!;

    public string? Phone { get; set; }

    public StoreStatus Status { get; set; } = StoreStatus.Active;

    public bool IsSample { get; set; }
}
