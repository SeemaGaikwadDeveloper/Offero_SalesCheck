using Microsoft.AspNetCore.Identity;

namespace Offero.Infrastructure.Identity;

/// <summary>Staff and consumer accounts. Staff have the Admin or Editor role; consumers have no role.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    public string PreferredLocale { get; set; } = "de";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }
}
