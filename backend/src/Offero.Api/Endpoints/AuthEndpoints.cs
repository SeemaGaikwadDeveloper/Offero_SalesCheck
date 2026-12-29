using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Offero.Api.Hosting;
using Offero.Application.Accounts;
using Offero.Infrastructure.Identity;

namespace Offero.Api.Endpoints;

internal static class AuthEndpoints
{
    public sealed record LoginRequest([Required] string Email, [Required] string Password, bool RememberMe = false);

    public sealed record MeResponse(
        Guid Id, string Email, string? DisplayName, string PreferredLocale, bool EmailConfirmed, IReadOnlyList<string> Roles);

    public sealed record AntiforgeryResponse(string Token, string HeaderName);

    /// <summary>Same answer whether or not the address exists, so the API does not reveal accounts.</summary>
    public sealed record AcceptedResponse(string Status);

    private static readonly AcceptedResponse CheckInbox = new("checkInbox");

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder routes)
    {
        var auth = routes.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/antiforgery", (IAntiforgery antiforgery, HttpContext http) =>
            {
                var tokens = antiforgery.GetAndStoreTokens(http);
                return TypedResults.Ok(new AntiforgeryResponse(tokens.RequestToken!, AuthSetup.AntiforgeryHeader));
            })
            .WithName("GetAntiforgeryToken")
            .WithSummary("CSRF token for unsafe requests. Fetch again after login or logout.");

        var unsafeAuth = auth.MapGroup("")
            .AddEndpointFilter<AntiforgeryValidationFilter>()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        unsafeAuth.MapPost("/login", async Task<Results<Ok<MeResponse>, ProblemHttpResult>> (
                LoginRequest request, SignInManager<AppUser> signIn, UserManager<AppUser> users, TimeProvider time) =>
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
                {
                    return InvalidLogin();
                }

                var user = await users.FindByEmailAsync(request.Email.Trim());
                if (user is null)
                {
                    return InvalidLogin();
                }

                var result = await signIn.PasswordSignInAsync(user, request.Password, request.RememberMe, lockoutOnFailure: true);
                if (result.IsLockedOut)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status423Locked,
                        title: "Too many failed attempts. Try again in 15 minutes.");
                }
                if (result.IsNotAllowed && await users.CheckPasswordAsync(user, request.Password))
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden,
                        title: "Please confirm your e-mail address first.",
                        extensions: new Dictionary<string, object?> { ["code"] = "emailNotConfirmed" });
                }
                if (!result.Succeeded)
                {
                    return InvalidLogin();
                }

                user.LastLoginAt = time.GetUtcNow();
                await users.UpdateAsync(user);
                return TypedResults.Ok(await ToMeAsync(user, users));
            })
            .WithName("Login")
            .WithSummary("Sign in with e-mail and password (sets an HttpOnly cookie).");

        unsafeAuth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
            {
                await signIn.SignOutAsync();
                return TypedResults.NoContent();
            })
            .WithName("Logout");

        unsafeAuth.MapPost("/register", async Task<Results<Accepted<AcceptedResponse>, ValidationProblem>> (
                RegisterRequest request, UserManager<AppUser> users, IAccountMailer mailer, TimeProvider time, CancellationToken ct) =>
            {
                var email = request.Email.Trim();
                var existing = await users.FindByEmailAsync(email);

                // Check the password first in both cases, so the answer does not depend on whether the account exists.
                var passwordErrors = new List<string>();
                foreach (var validator in users.PasswordValidators)
                {
                    var check = await validator.ValidateAsync(users, existing ?? new AppUser { Email = email, UserName = email }, request.Password);
                    passwordErrors.AddRange(check.Errors.Select(e => e.Description));
                }
                if (passwordErrors.Count > 0)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["password"] = [.. passwordErrors] });
                }

                if (existing is not null)
                {
                    if (!existing.EmailConfirmed)
                    {
                        await mailer.QueueEmailConfirmationAsync(existing.Id, await users.GenerateEmailConfirmationTokenAsync(existing), ct);
                    }
                    return TypedResults.Accepted((string?)null, CheckInbox);
                }

                var user = new AppUser
                {
                    UserName = email,
                    Email = email,
                    DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim(),
                    PreferredLocale = request.PreferredLocale.ToLowerInvariant(),
                    CreatedAt = time.GetUtcNow(),
                };
                var created = await users.CreateAsync(user, request.Password);
                if (!created.Succeeded)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["email"] = [.. created.Errors.Select(e => e.Description)],
                    });
                }
                await mailer.QueueEmailConfirmationAsync(user.Id, await users.GenerateEmailConfirmationTokenAsync(user), ct);
                return TypedResults.Accepted((string?)null, CheckInbox);
            })
            .Validate<RegisterRequest>()
            .WithName("Register")
            .WithSummary("Create a consumer account. A confirmation link is e-mailed; the answer is the same for known addresses.");

        unsafeAuth.MapPost("/confirm-email", async Task<Results<Ok<MeResponse>, ProblemHttpResult>> (
                ConfirmEmailRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
            {
                var user = await users.FindByIdAsync(request.UserId.ToString());
                var token = IdentityTokens.Decode(request.Token);
                if (user is null || token is null || !(await users.ConfirmEmailAsync(user, token)).Succeeded)
                {
                    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest,
                        title: "This confirmation link is invalid or has expired.");
                }
                await signIn.SignInAsync(user, isPersistent: false);
                return TypedResults.Ok(await ToMeAsync(user, users));
            })
            .Validate<ConfirmEmailRequest>()
            .WithName("ConfirmEmail")
            .WithSummary("Confirm the e-mail address with the link token; signs the user in.");

        unsafeAuth.MapPost("/resend-confirmation", async (
                EmailRequest request, UserManager<AppUser> users, IAccountMailer mailer, CancellationToken ct) =>
            {
                if (await users.FindByEmailAsync(request.Email.Trim()) is { EmailConfirmed: false } user)
                {
                    await mailer.QueueEmailConfirmationAsync(user.Id, await users.GenerateEmailConfirmationTokenAsync(user), ct);
                }
                return TypedResults.Accepted((string?)null, CheckInbox);
            })
            .Validate<EmailRequest>()
            .WithName("ResendConfirmation");

        unsafeAuth.MapPost("/forgot-password", async (
                EmailRequest request, UserManager<AppUser> users, IAccountMailer mailer, CancellationToken ct) =>
            {
                if (await users.FindByEmailAsync(request.Email.Trim()) is { EmailConfirmed: true } user)
                {
                    await mailer.QueuePasswordResetAsync(user.Id, await users.GeneratePasswordResetTokenAsync(user), ct);
                }
                return TypedResults.Accepted((string?)null, CheckInbox);
            })
            .Validate<EmailRequest>()
            .WithName("ForgotPassword")
            .WithSummary("E-mail a password reset link (same answer for unknown addresses).");

        unsafeAuth.MapPost("/reset-password", async Task<Results<NoContent, ValidationProblem>> (
                ResetPasswordRequest request, UserManager<AppUser> users) =>
            {
                var user = await users.FindByIdAsync(request.UserId.ToString());
                var token = IdentityTokens.Decode(request.Token);
                if (user is null || token is null)
                {
                    return InvalidResetLink();
                }
                var result = await users.ResetPasswordAsync(user, token, request.NewPassword);
                if (!result.Succeeded)
                {
                    return result.Errors.Any(e => e.Code == "InvalidToken")
                        ? InvalidResetLink()
                        : TypedResults.ValidationProblem(new Dictionary<string, string[]>
                        {
                            ["newPassword"] = [.. result.Errors.Select(e => e.Description)],
                        });
                }
                await users.SetLockoutEndDateAsync(user, null);
                await users.ResetAccessFailedCountAsync(user);
                return TypedResults.NoContent();
            })
            .Validate<ResetPasswordRequest>()
            .WithName("ResetPassword");

        auth.MapGet("/me", async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> (
                HttpContext http, UserManager<AppUser> users) =>
                http.User.Identity?.IsAuthenticated == true && await users.GetUserAsync(http.User) is { } user
                    ? TypedResults.Ok(await ToMeAsync(user, users))
                    : TypedResults.Unauthorized())
            .WithName("GetCurrentUser");

        return routes;
    }

    private static ProblemHttpResult InvalidLogin() =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "E-mail or password is wrong.");

    private static ValidationProblem InvalidResetLink() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["token"] = ["This reset link is invalid or has expired."],
        });

    internal static async Task<MeResponse> ToMeAsync(AppUser user, UserManager<AppUser> users) =>
        new(user.Id, user.Email!, user.DisplayName, user.PreferredLocale, user.EmailConfirmed,
            (await users.GetRolesAsync(user)).Order().ToList());
}
