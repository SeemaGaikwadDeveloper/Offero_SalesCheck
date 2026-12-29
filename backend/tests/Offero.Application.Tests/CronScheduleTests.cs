using Offero.Application.Common;

namespace Offero.Application.Tests;

public class CronScheduleTests
{
    [Theory]
    [InlineData("0 */6 * * *")]
    [InlineData("15 3 * * 1-5")]
    [InlineData("*/5 * * * *")]
    [InlineData("0,30 8-20 * * *")]
    [InlineData("0 0 1 1 0")]
    public void Valid_expressions(string cron) => CronSchedule.IsValid(cron).ShouldBeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("* * * * *")]        // every minute
    [InlineData("*/2 * * * *")]      // too often
    [InlineData("0 */6 * *")]        // 4 fields
    [InlineData("0 0 * * * *")]      // 6 fields
    [InlineData("60 * * * *")]
    [InlineData("0 24 * * *")]
    [InlineData("0 0 0 * *")]
    [InlineData("0 0 * 13 *")]
    [InlineData("0 0 * * MON")]
    [InlineData("5-1 * * * *")]
    public void Invalid_expressions(string? cron) => CronSchedule.IsValid(cron).ShouldBeFalse();
}
