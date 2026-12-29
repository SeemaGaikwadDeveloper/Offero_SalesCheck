using System.Reflection;
using Offero.Application.Platform;

namespace Offero.Api.Endpoints;

internal static class SystemEndpoints
{
    private static readonly string Version =
        typeof(SystemEndpoints).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0]
        ?? "0.0.0";

    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/system").WithTags("System");

        group.MapGet("/info", (ISystemInfoService service, IHostEnvironment env) =>
                TypedResults.Ok(service.Get(env.EnvironmentName, Version)))
            .WithName("GetSystemInfo")
            .WithSummary("Brand, version, environment and supported locales.");

        return routes;
    }
}
