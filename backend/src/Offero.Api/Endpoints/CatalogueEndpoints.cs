using Microsoft.AspNetCore.Http.HttpResults;
using Offero.Api.Hosting;
using Offero.Application.Common;
using Offero.Application.Geo;
using Offero.Application.Reference;
using Offero.Application.Retailers;
using Offero.Application.Sales;
using Offero.Application.Stores;

namespace Offero.Api.Endpoints;

internal static class CatalogueEndpoints
{
    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder routes)
    {
        var sales = routes.MapGroup("/sales").WithTags("Sales");

        sales.MapGet("", async ([AsParameters] SaleSearchQuery query, ISaleQueries queries, HttpContext http, CancellationToken ct) =>
                TypedResults.Ok(await queries.SearchAsync(query, RequestLocale.From(http), ct)))
            .Validate<SaleSearchQuery>()
            .WithName("SearchSales")
            .WithSummary("Search current sales by location, radius and filters.")
            .WithDescription("Location precedence: lat+lng, then postcode, then city (default: Berlin, city-wide). " +
                             "Online sales are included unless includeOnline=false or channel=inStore.");

        sales.MapGet("/{id:guid}", async Task<Results<Ok<SaleDetail>, NotFound>> (
                Guid id, double? lat, double? lng, ISaleQueries queries, HttpContext http, CancellationToken ct) =>
                await queries.GetByIdAsync(id, RequestLocale.From(http), lat, lng, ct) is { } sale
                    ? TypedResults.Ok(sale)
                    : TypedResults.NotFound())
            .WithName("GetSale")
            .WithSummary("Sale detail with source link, last-checked time and participating stores.");

        var stores = routes.MapGroup("/stores").WithTags("Stores");

        stores.MapGet("", async ([AsParameters] StoreSearchQuery query, IStoreQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.SearchAsync(query, ct)))
            .Validate<StoreSearchQuery>()
            .WithName("SearchStores")
            .WithSummary("Stores near a location, nearest first.");

        stores.MapGet("/{id:guid}", async Task<Results<Ok<StoreDetail>, NotFound>> (
                Guid id, IStoreQueries queries, HttpContext http, CancellationToken ct) =>
                await queries.GetByIdAsync(id, RequestLocale.From(http), ct) is { } store
                    ? TypedResults.Ok(store)
                    : TypedResults.NotFound())
            .WithName("GetStore")
            .WithSummary("Store address, location and current in-store sales.");

        var retailers = routes.MapGroup("/retailers").WithTags("Retailers");

        retailers.MapGet("", async (IRetailerQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.ListAsync(ct)))
            .WithName("ListRetailers");

        retailers.MapGet("/{slug}", async Task<Results<Ok<RetailerDetail>, NotFound>> (
                string slug, IRetailerQueries queries, CancellationToken ct) =>
                await queries.GetBySlugAsync(slug, ct) is { } retailer
                    ? TypedResults.Ok(retailer)
                    : TypedResults.NotFound())
            .WithName("GetRetailer")
            .WithSummary("Retailer page: details, brands and stores.");

        var reference = routes.MapGroup("").WithTags("Reference data");

        reference.MapGet("/cities", async (IReferenceQueries queries, CancellationToken ct) =>
            TypedResults.Ok(await queries.CitiesAsync(ct))).WithName("ListCities");

        reference.MapGet("/categories", async (IReferenceQueries queries, HttpContext http, CancellationToken ct) =>
            TypedResults.Ok(await queries.CategoriesAsync(RequestLocale.From(http), ct))).WithName("ListCategories");

        reference.MapGet("/brands", async (IReferenceQueries queries, CancellationToken ct) =>
            TypedResults.Ok(await queries.BrandsAsync(ct))).WithName("ListBrands");

        reference.MapGet("/geo/postcodes/{code:regex(^[0-9]{{5}}$)}", async Task<Results<Ok<PostcodeLocation>, NotFound>> (
                string code, IPostcodeLookup lookup, CancellationToken ct) =>
                await lookup.FindAsync(code, ct) is { } location
                    ? TypedResults.Ok(location)
                    : TypedResults.NotFound())
            .WithName("GetPostcode")
            .WithSummary("Centroid of a German postcode.");

        return routes;
    }
}
