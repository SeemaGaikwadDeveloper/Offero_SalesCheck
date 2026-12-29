namespace Offero.Application.Admin;

/// <summary>Retailers, brands and stores. Throws NotFound / RequestValidation / Conflict exceptions.</summary>
public interface IAdminCatalogueService
{
    Task<IReadOnlyList<AdminRetailer>> ListRetailersAsync(string? q, CancellationToken ct);
    Task<AdminRetailer> GetRetailerAsync(Guid id, CancellationToken ct);
    Task<AdminRetailer> CreateRetailerAsync(RetailerInput input, CancellationToken ct);
    Task<AdminRetailer> UpdateRetailerAsync(Guid id, RetailerInput input, CancellationToken ct);
    Task DeleteRetailerAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<AdminBrand>> ListBrandsAsync(string? q, CancellationToken ct);
    Task<AdminBrand> CreateBrandAsync(BrandInput input, CancellationToken ct);
    Task<AdminBrand> UpdateBrandAsync(Guid id, BrandInput input, CancellationToken ct);
    Task DeleteBrandAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<AdminStore>> ListStoresAsync(Guid? retailerId, string? q, CancellationToken ct);
    Task<AdminStore> GetStoreAsync(Guid id, CancellationToken ct);
    Task<AdminStore> CreateStoreAsync(StoreInput input, CancellationToken ct);
    Task<AdminStore> UpdateStoreAsync(Guid id, StoreInput input, CancellationToken ct);
    Task DeleteStoreAsync(Guid id, CancellationToken ct);

    Task<GeocodeResult?> GeocodeAsync(AddressInput input, CancellationToken ct);
}

/// <summary>
/// Sale editing and the review workflow:
/// Draft → (submit) → PendingReview → (approve) → Published, (reject) → Rejected → (submit) → PendingReview.
/// Editors' changes to a published sale send it back to review.
/// </summary>
public interface IAdminSaleService
{
    Task<PagedResult<AdminSaleListItem>> ListAsync(AdminSaleQuery query, CancellationToken ct);
    Task<IReadOnlyList<SaleStatusCount>> CountByStatusAsync(CancellationToken ct);
    Task<AdminSaleDetail> GetAsync(Guid id, CancellationToken ct);
    Task<AdminSaleDetail> CreateAsync(SaleInput input, CancellationToken ct);
    Task<AdminSaleDetail> UpdateAsync(Guid id, SaleInput input, CancellationToken ct);
    Task<AdminSaleDetail> SubmitAsync(Guid id, CancellationToken ct);
    Task<AdminSaleDetail> ApproveAsync(Guid id, CancellationToken ct);
    Task<AdminSaleDetail> RejectAsync(Guid id, RejectInput input, CancellationToken ct);
    Task<AdminSaleDetail> UnpublishAsync(Guid id, CancellationToken ct);
    Task<AdminSaleDetail> RemoveAsync(Guid id, CancellationToken ct);
}

public interface IAuditLogQueries
{
    Task<PagedResult<AuditEntryDto>> ListAsync(AuditLogQuery query, CancellationToken ct);
}
