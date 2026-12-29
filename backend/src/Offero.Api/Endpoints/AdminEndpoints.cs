using Offero.Api.Hosting;
using Offero.Application.Admin;
using Offero.Application.Security;

namespace Offero.Api.Endpoints;

/// <summary>Back office. All routes need a staff role; unsafe methods also need the antiforgery header.</summary>
internal static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder routes)
    {
        var admin = routes.MapGroup("/admin")
            .RequireAuthorization(Policies.Staff)
            .AddEndpointFilter<AntiforgeryValidationFilter>()
            .WithTags("Admin");

        MapRetailers(admin.MapGroup("/retailers"));
        MapBrands(admin.MapGroup("/brands"));
        MapStores(admin.MapGroup("/stores"));
        MapSales(admin.MapGroup("/sales"));
        admin.MapImportEndpoints();

        admin.MapPost("/geocode", async (AddressInput input, IAdminCatalogueService service, CancellationToken ct) =>
                await service.GeocodeAsync(input, ct) is { } result
                    ? Results.Ok(result)
                    : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Address not found."))
            .Validate<AddressInput>()
            .WithName("AdminGeocode")
            .WithSummary("Coordinates for a store address (OpenStreetMap Nominatim).");

        admin.MapGet("/audit-log", async ([AsParameters] AuditLogQuery query, IAuditLogQueries audit, CancellationToken ct) =>
                TypedResults.Ok(await audit.ListAsync(query, ct)))
            .RequireAuthorization(Policies.Admin)
            .WithName("AdminAuditLog");

        return routes;
    }

    private static void MapRetailers(RouteGroupBuilder group)
    {
        group.MapGet("", async (string? q, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ListRetailersAsync(q, ct))).WithName("AdminListRetailers");
        group.MapGet("/{id:guid}", async (Guid id, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.GetRetailerAsync(id, ct))).WithName("AdminGetRetailer");
        group.MapPost("", async (RetailerInput input, IAdminCatalogueService s, CancellationToken ct) =>
            {
                var created = await s.CreateRetailerAsync(input, ct);
                return TypedResults.Created($"/api/v1/admin/retailers/{created.Id}", created);
            })
            .Validate<RetailerInput>().WithName("AdminCreateRetailer");
        group.MapPut("/{id:guid}", async (Guid id, RetailerInput input, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.UpdateRetailerAsync(id, input, ct))).Validate<RetailerInput>().WithName("AdminUpdateRetailer");
        group.MapDelete("/{id:guid}", async (Guid id, IAdminCatalogueService s, CancellationToken ct) =>
            {
                await s.DeleteRetailerAsync(id, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.Admin).WithName("AdminDeleteRetailer");
    }

    private static void MapBrands(RouteGroupBuilder group)
    {
        group.MapGet("", async (string? q, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ListBrandsAsync(q, ct))).WithName("AdminListBrands");
        group.MapPost("", async (BrandInput input, IAdminCatalogueService s, CancellationToken ct) =>
            {
                var created = await s.CreateBrandAsync(input, ct);
                return TypedResults.Created($"/api/v1/admin/brands/{created.Id}", created);
            })
            .Validate<BrandInput>().WithName("AdminCreateBrand");
        group.MapPut("/{id:guid}", async (Guid id, BrandInput input, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.UpdateBrandAsync(id, input, ct))).Validate<BrandInput>().WithName("AdminUpdateBrand");
        group.MapDelete("/{id:guid}", async (Guid id, IAdminCatalogueService s, CancellationToken ct) =>
            {
                await s.DeleteBrandAsync(id, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.Admin).WithName("AdminDeleteBrand");
    }

    private static void MapStores(RouteGroupBuilder group)
    {
        group.MapGet("", async (Guid? retailerId, string? q, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ListStoresAsync(retailerId, q, ct))).WithName("AdminListStores");
        group.MapGet("/{id:guid}", async (Guid id, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.GetStoreAsync(id, ct))).WithName("AdminGetStore");
        group.MapPost("", async (StoreInput input, IAdminCatalogueService s, CancellationToken ct) =>
            {
                var created = await s.CreateStoreAsync(input, ct);
                return TypedResults.Created($"/api/v1/admin/stores/{created.Id}", created);
            })
            .Validate<StoreInput>().WithName("AdminCreateStore")
            .WithSummary("Create a store. Without lat/lng the address is geocoded.");
        group.MapPut("/{id:guid}", async (Guid id, StoreInput input, IAdminCatalogueService s, CancellationToken ct) =>
            TypedResults.Ok(await s.UpdateStoreAsync(id, input, ct))).Validate<StoreInput>().WithName("AdminUpdateStore");
        group.MapDelete("/{id:guid}", async (Guid id, IAdminCatalogueService s, CancellationToken ct) =>
            {
                await s.DeleteStoreAsync(id, ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(Policies.Admin).WithName("AdminDeleteStore");
    }

    private static void MapSales(RouteGroupBuilder group)
    {
        group.MapGet("", async ([AsParameters] AdminSaleQuery query, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ListAsync(query, ct))).Validate<AdminSaleQuery>().WithName("AdminListSales");
        group.MapGet("/stats", async (IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.CountByStatusAsync(ct))).WithName("AdminSaleStats");
        group.MapGet("/{id:guid}", async (Guid id, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.GetAsync(id, ct))).WithName("AdminGetSale");
        group.MapPost("", async (SaleInput input, IAdminSaleService s, CancellationToken ct) =>
            {
                var created = await s.CreateAsync(input, ct);
                return TypedResults.Created($"/api/v1/admin/sales/{created.Id}", created);
            })
            .Validate<SaleInput>().WithName("AdminCreateSale").WithSummary("Create a sale as draft.");
        group.MapPut("/{id:guid}", async (Guid id, SaleInput input, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.UpdateAsync(id, input, ct)))
            .Validate<SaleInput>().WithName("AdminUpdateSale")
            .WithSummary("Edit a sale. An editor's change to a published sale sends it back to review.");

        group.MapPost("/{id:guid}/submit", async (Guid id, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.SubmitAsync(id, ct))).WithName("AdminSubmitSale");
        group.MapPost("/{id:guid}/approve", async (Guid id, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.ApproveAsync(id, ct))).RequireAuthorization(Policies.Admin).WithName("AdminApproveSale");
        group.MapPost("/{id:guid}/reject", async (Guid id, RejectInput input, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.RejectAsync(id, input, ct)))
            .Validate<RejectInput>().RequireAuthorization(Policies.Admin).WithName("AdminRejectSale");
        group.MapPost("/{id:guid}/unpublish", async (Guid id, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.UnpublishAsync(id, ct))).RequireAuthorization(Policies.Admin).WithName("AdminUnpublishSale");
        group.MapDelete("/{id:guid}", async (Guid id, IAdminSaleService s, CancellationToken ct) =>
            TypedResults.Ok(await s.RemoveAsync(id, ct)))
            .RequireAuthorization(Policies.Admin).WithName("AdminRemoveSale")
            .WithSummary("Mark a sale as removed (kept for the audit trail).");
    }
}
