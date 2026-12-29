using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Offero.Api.Hosting;
using Offero.Application.Accounts;
using Offero.Application.Common;
using Offero.Application.Notifications;
using Offero.Application.Security;
using Offero.Infrastructure.Identity;

namespace Offero.Api.Endpoints;

/// <summary>The signed-in user's own data: profile, favourites, alerts, consents, export and deletion.</summary>
internal static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder routes)
    {
        var me = routes.MapGroup("/me")
            .RequireAuthorization()
            .AddEndpointFilter<AntiforgeryValidationFilter>()
            .WithTags("Account");

        me.MapPatch("", async Task<Results<Ok<AuthEndpoints.MeResponse>, UnauthorizedHttpResult>> (
                UpdateProfileRequest request, HttpContext http, UserManager<AppUser> users) =>
            {
                if (await users.GetUserAsync(http.User) is not { } user)
                {
                    return TypedResults.Unauthorized();
                }
                user.DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
                user.PreferredLocale = request.PreferredLocale.ToLowerInvariant();
                await users.UpdateAsync(user);
                return TypedResults.Ok(await AuthEndpoints.ToMeAsync(user, users));
            })
            .Validate<UpdateProfileRequest>()
            .WithName("UpdateProfile");

        me.MapGet("/favourites", async (ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            TypedResults.Ok(await accounts.GetFavouritesAsync(user.UserId!.Value, ct))).WithName("GetFavourites");
        me.MapPut("/favourites/{kind}/{id:guid}", async (string kind, Guid id, ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            {
                await accounts.AddFavouriteAsync(user.UserId!.Value, ParseKind(kind), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("AddFavourite")
            .WithSummary("Follow a retailer, brand or store (kind: retailers | brands | stores).");
        me.MapDelete("/favourites/{kind}/{id:guid}", async (string kind, Guid id, ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            {
                await accounts.RemoveFavouriteAsync(user.UserId!.Value, ParseKind(kind), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveFavourite");

        me.MapGet("/alerts", async (ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            TypedResults.Ok(await accounts.GetAlertSettingsAsync(user.UserId!.Value, ct))).WithName("GetAlertSettings");
        me.MapPut("/alerts", async (AlertPreferencesInput input, ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
                TypedResults.Ok(await accounts.UpdateAlertPreferencesAsync(user.UserId!.Value, input, ct)))
            .Validate<AlertPreferencesInput>()
            .WithName("UpdateAlertPreferences");

        me.MapGet("/consents", async (ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            TypedResults.Ok(await accounts.GetConsentsAsync(user.UserId!.Value, ct))).WithName("GetConsents");
        me.MapPost("/consents/email-alerts", async (
                ConsentRequest request, HttpContext http, ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
                TypedResults.Ok(await accounts.SetAlertsConsentAsync(user.UserId!.Value, request.Granted, Client(http), ct)))
            .WithName("SetAlertsConsent")
            .WithSummary("Grant (sends a double opt-in e-mail) or withdraw (immediate) consent to e-mail alerts.");

        me.MapGet("/export", async (ICurrentUser user, IAccountService accounts, CancellationToken ct) =>
            {
                var export = await accounts.ExportAsync(user.UserId!.Value, ct);
                var bytes = JsonSerializer.SerializeToUtf8Bytes(export, ExportJson);
                return TypedResults.File(bytes, "application/json", "offero-data-export.json");
            })
            .WithName("ExportMyData")
            .WithSummary("Everything Offero stores about you, as a JSON file (GDPR Art. 15/20).");

        me.MapDelete("", async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                [FromBody] DeleteAccountRequest request, HttpContext http, UserManager<AppUser> users, SignInManager<AppUser> signIn,
                IAccountService accounts, CancellationToken ct) =>
            {
                if (await users.GetUserAsync(http.User) is not { } user)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
                }
                if ((await users.GetRolesAsync(user)).Any(r => r is Roles.Admin or Roles.Editor))
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict,
                        title: "Staff accounts are removed by an administrator.");
                }
                if (!await users.CheckPasswordAsync(user, request.Password))
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["The password is wrong."] });
                }
                await accounts.DeleteAsync(user.Id, Client(http), ct);
                await signIn.SignOutAsync();
                return TypedResults.NoContent();
            })
            .Validate<DeleteAccountRequest>()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithName("DeleteAccount")
            .WithSummary("Delete the account and its data (password required). Consent records stay, de-linked, as proof.");

        return routes;
    }

    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static FavouriteKind ParseKind(string kind) =>
        EnumParsing.TryParse<FavouriteKind>(kind, out var parsed)
            ? parsed
            : throw new RequestValidationException("kind", "Use retailers, brands or stores.");

    internal static ClientInfo Client(HttpContext http) =>
        new(http.Connection.RemoteIpAddress?.ToString(), http.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null);
}
