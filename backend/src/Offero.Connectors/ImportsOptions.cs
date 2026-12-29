namespace Offero.Connectors;

/// <summary>Settings shared by all connectors (section "Imports").</summary>
public sealed class ImportsOptions
{
    public const string SectionName = "Imports";

    /// <summary>
    /// Folder that file-based feeds are read from; a data source's filePath is relative to it and
    /// may not leave it. Relative values are resolved against the application folder.
    /// Default: the bundled SAMPLE feeds.
    /// </summary>
    public string FeedDirectory { get; set; } = "sample-feeds";

    /// <summary>Feeds larger than this are rejected (bytes, after decompression).</summary>
    public long MaxFeedBytes { get; set; } = 200L * 1024 * 1024;

    /// <summary>Identifies Offero to remote servers.</summary>
    public string UserAgent { get; set; } = "Offero/0.1 (+https://offero.example; feed import)";

    /// <summary>
    /// Named secrets, e.g. feed URLs that contain API keys. Data sources refer to them by name
    /// ("urlSecret"), so the database never stores credentials. Set via environment variables,
    /// e.g. Imports__Secrets__AWIN_NORDLICHT=https://…
    /// </summary>
    public Dictionary<string, string> Secrets { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public string ResolveFeedDirectory() =>
        Path.GetFullPath(Path.IsPathRooted(FeedDirectory) ? FeedDirectory : Path.Combine(AppContext.BaseDirectory, FeedDirectory));
}
