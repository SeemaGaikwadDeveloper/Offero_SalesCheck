using System.Text.RegularExpressions;

namespace Offero.Application.Common;

/// <summary>
/// Validates standard 5-field cron expressions (minute hour day-of-month month day-of-week) as
/// understood by Hangfire: numbers, '*', ranges, steps and lists. Names (MON, JAN) are not accepted.
/// </summary>
public static partial class CronSchedule
{
    private static readonly (int Min, int Max)[] Ranges = [(0, 59), (0, 23), (1, 31), (1, 12), (0, 7)];

    /// <summary>True for a valid expression that runs at most every 5 minutes.</summary>
    public static bool IsValid(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return false;
        }
        var fields = expression.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 5)
        {
            return false;
        }
        for (var i = 0; i < 5; i++)
        {
            foreach (var part in fields[i].Split(','))
            {
                var match = Part().Match(part);
                if (!match.Success)
                {
                    return false;
                }
                var (min, max) = Ranges[i];
                if (match.Groups["from"].Success)
                {
                    var from = int.Parse(match.Groups["from"].Value);
                    var to = match.Groups["to"].Success ? int.Parse(match.Groups["to"].Value) : from;
                    if (from < min || to > max || from > to)
                    {
                        return false;
                    }
                }
                if (match.Groups["step"].Success && int.Parse(match.Groups["step"].Value) is var step && (step < 1 || step > max))
                {
                    return false;
                }
            }
        }

        // Imports must not hammer sources: reject every-minute schedules such as "* * * * *" or "*/2 * * * *".
        return !fields[0].Split(',').Any(part =>
            part == "*" || (part.StartsWith("*/", StringComparison.Ordinal) && int.Parse(part[2..]) < 5));
    }

    [GeneratedRegex(@"^(?:\*|(?<from>\d{1,2})(?:-(?<to>\d{1,2}))?)(?:/(?<step>\d{1,2}))?$")]
    private static partial Regex Part();
}
