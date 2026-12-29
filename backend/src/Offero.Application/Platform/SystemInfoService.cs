using Microsoft.Extensions.Options;
using Offero.Domain.Common;

namespace Offero.Application.Platform;

public interface ISystemInfoService
{
    SystemInfo Get(string environmentName, string version);
}

internal sealed class SystemInfoService(IOptions<OfferoOptions> options, TimeProvider time) : ISystemInfoService
{
    public SystemInfo Get(string environmentName, string version) => new(
        Brand: options.Value.BrandName,
        Version: version,
        Environment: environmentName,
        DefaultCity: options.Value.DefaultCitySlug,
        SupportedLocales: Locales.Supported,
        ServerTimeUtc: time.GetUtcNow());
}
