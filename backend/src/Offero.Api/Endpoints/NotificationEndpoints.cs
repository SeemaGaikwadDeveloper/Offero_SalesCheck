using Microsoft.AspNetCore.Http.HttpResults;
using Offero.Api.Hosting;
using Offero.Application.Accounts;

namespace Offero.Api.Endpoints;

/// <summary>
/// Links from e-mails. They work without signing in: the token in the link is the permission.
/// No antiforgery check, because mail clients call the one-click unsubscribe directly (RFC 8058).
/// </summary>
internal static class NotificationEndpoints
{
    public sealed record ResultResponse(bool Ok);

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder routes)
    {
        var notifications = routes.MapGroup("/notifications").WithTags("Notifications");

        notifications.MapPost("/optin/confirm", async Task<Results<Ok<ResultResponse>, ProblemHttpResult>> (
                OptInConfirmRequest request, HttpContext http, IAccountService accounts, CancellationToken ct) =>
                await accounts.ConfirmOptInAsync(request.Token, AccountEndpoints.Client(http), ct)
                    ? TypedResults.Ok(new ResultResponse(true))
                    : TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest,
                        title: "This confirmation link is invalid, already used or expired."))
            .Validate<OptInConfirmRequest>()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithName("ConfirmAlertsOptIn")
            .WithSummary("Double opt-in: confirms consent to e-mail alerts.");

        notifications.MapGet("/unsubscribe", async Task<Results<Ok<UnsubscribeInfo>, NotFound>> (
                string? token, IUnsubscribeService unsubscribe, CancellationToken ct) =>
                await unsubscribe.GetInfoAsync(token ?? "", ct) is { } info ? TypedResults.Ok(info) : TypedResults.NotFound())
            .WithName("GetUnsubscribeInfo");

        notifications.MapPost("/unsubscribe", async Task<Results<Ok<ResultResponse>, NotFound>> (
                string? token, HttpContext http, IUnsubscribeService unsubscribe, CancellationToken ct) =>
                await unsubscribe.UnsubscribeAsync(token ?? "", AccountEndpoints.Client(http), ct)
                    ? TypedResults.Ok(new ResultResponse(true))
                    : TypedResults.NotFound())
            .DisableAntiforgery()
            .WithName("Unsubscribe")
            .WithSummary("Turn e-mail alerts off. Also the RFC 8058 one-click target (List-Unsubscribe-Post).");

        return routes;
    }
}
