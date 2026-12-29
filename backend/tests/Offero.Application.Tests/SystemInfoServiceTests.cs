using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Offero.Application.Platform;

namespace Offero.Application.Tests;

public class SystemInfoServiceTests
{
    [Fact]
    public void Returns_brand_locales_and_current_time()
    {
        var now = new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);
        var service = new SystemInfoService(
            Options.Create(new OfferoOptions { BrandName = "Offero", DefaultCitySlug = "berlin" }),
            new FakeTimeProvider(now));

        var info = service.Get("Development", "0.1.0");

        info.Brand.ShouldBe("Offero");
        info.DefaultCity.ShouldBe("berlin");
        info.SupportedLocales.ShouldBe(new[] { "de", "en" }, ignoreOrder: false);
        info.ServerTimeUtc.ShouldBe(now);
        info.Environment.ShouldBe("Development");
    }
}
