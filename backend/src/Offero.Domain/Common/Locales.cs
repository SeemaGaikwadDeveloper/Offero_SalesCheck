namespace Offero.Domain.Common;

/// <summary>Interface and content languages supported by Offero.</summary>
public static class Locales
{
    public const string German = "de";
    public const string English = "en";
    public const string Default = German;

    public static IReadOnlyList<string> Supported { get; } = [German, English];

    public static bool IsSupported(string? locale) =>
        locale is not null && Supported.Contains(locale, StringComparer.OrdinalIgnoreCase);
}
