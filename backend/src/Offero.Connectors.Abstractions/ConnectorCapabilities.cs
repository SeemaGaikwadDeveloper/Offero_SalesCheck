namespace Offero.Connectors.Abstractions;

[Flags]
public enum ConnectorCapabilities
{
    None = 0,

    /// <summary>Makes outbound HTTP requests; must use the shared polite HTTP client.</summary>
    UsesHttp = 1 << 0,

    /// <summary>
    /// Cannot run until an admin has recorded a review of the source's terms of use
    /// (scrapers, unofficial APIs). Enforced by the pipeline's compliance gate.
    /// </summary>
    RequiresTermsReview = 1 << 1,

    /// <summary>Must honour robots.txt for every request.</summary>
    RequiresRobotsTxt = 1 << 2,

    /// <summary>Items always land in the review queue regardless of the auto-publish setting.</summary>
    AlwaysReview = 1 << 3,
}
