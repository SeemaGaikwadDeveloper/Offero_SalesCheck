namespace Offero.Domain.Accounts;

/// <summary>A user follows a retailer: its sales trigger alerts.</summary>
public sealed class FavouriteRetailer
{
    public Guid UserId { get; set; }
    public Guid RetailerId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A user follows a brand: sales that include it trigger alerts.</summary>
public sealed class FavouriteBrand
{
    public Guid UserId { get; set; }
    public Guid BrandId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A user follows a store: sales valid there trigger alerts.</summary>
public sealed class FavouriteStore
{
    public Guid UserId { get; set; }
    public Guid StoreId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
