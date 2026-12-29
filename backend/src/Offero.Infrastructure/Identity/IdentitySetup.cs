using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Offero.Infrastructure.Persistence;

namespace Offero.Infrastructure.Identity;

public static class IdentitySetup
{
    /// <summary>Identity user/role stores and password/lockout rules. Cookies are configured by the API host.</summary>
    public static IdentityBuilder AddOfferoIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StaffSeedOptions>(configuration.GetSection(StaffSeedOptions.SectionName));
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(1));
        services.AddScoped<StaffSeeder>();

        return services
            .AddIdentityCore<AppUser>(options =>
            {
                // Classic schema; the tables are created by 0003_identity_and_audit.sql.
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version1;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true; // consumers confirm via the e-mail link first
                options.Password.RequiredLength = 12;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<OfferoDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();
    }
}
