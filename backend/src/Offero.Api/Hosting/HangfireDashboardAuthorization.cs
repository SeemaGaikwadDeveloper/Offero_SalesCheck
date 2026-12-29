using Hangfire;
using Hangfire.Dashboard;
using Offero.Application.Security;

namespace Offero.Api.Hosting;

/// <summary>The job dashboard (/hangfire) is for signed-in admins only.</summary>
internal sealed class HangfireDashboardAuthorization : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var user = context.GetHttpContext().User;
        return user.Identity?.IsAuthenticated == true && user.IsInRole(Roles.Admin);
    }
}
