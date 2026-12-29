namespace Offero.Application.Platform;

public sealed record SystemInfo(
    string Brand,
    string Version,
    string Environment,
    string DefaultCity,
    IReadOnlyList<string> SupportedLocales,
    DateTimeOffset ServerTimeUtc);
