using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Offero.Application.Security;

namespace Offero.Infrastructure.Identity;

public sealed class StaffSeedOptions
{
    public const string SectionName = "StaffSeed";

    /// <summary>
    /// Development only. Accounts to create if they don't exist yet. E-mail and role come from
    /// appsettings.Development.json; passwords only from .env / user secrets (StaffSeed:Users:N:Password).
    /// </summary>
    public List<StaffAccount> Users { get; set; } = [];

    public sealed class StaffAccount
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = Roles.Editor;
        public string? DisplayName { get; set; }
    }
}

/// <summary>Creates the development staff accounts listed in configuration (never runs outside Development).</summary>
internal sealed class StaffSeeder(
    UserManager<AppUser> users,
    IOptions<StaffSeedOptions> options,
    TimeProvider time,
    ILogger<StaffSeeder> logger)
{
    public async Task SeedAsync()
    {
        foreach (var account in options.Value.Users)
        {
            if (string.IsNullOrWhiteSpace(account.Email) || await users.FindByEmailAsync(account.Email) is not null)
            {
                continue;
            }
            if (string.IsNullOrEmpty(account.Password))
            {
                logger.LogWarning(
                    "No password configured for development account {Email} – skipped. Run scripts/setup-dev.sh (sets STAFF_*_PASSWORD).",
                    account.Email);
                continue;
            }
            if (!Roles.All.Contains(account.Role))
            {
                throw new InvalidOperationException($"Unknown role '{account.Role}' for seeded user {account.Email}.");
            }

            var user = new AppUser
            {
                UserName = account.Email,
                Email = account.Email,
                EmailConfirmed = true,
                DisplayName = account.DisplayName,
                CreatedAt = time.GetUtcNow(),
            };
            var created = await users.CreateAsync(user, account.Password);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not seed {account.Email}: {string.Join("; ", created.Errors.Select(e => e.Description))}");
            }
            await users.AddToRoleAsync(user, account.Role);
            logger.LogInformation("Seeded development {Role} account {Email}", account.Role, account.Email);
        }
    }
}
