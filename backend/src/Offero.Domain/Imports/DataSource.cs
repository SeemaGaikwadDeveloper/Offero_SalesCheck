using Offero.Domain.Catalogue;
using Offero.Domain.Common;

namespace Offero.Domain.Imports;

/// <summary>
/// A configured source of sale data: one connector type (e.g. "affiliate-feed") plus its settings,
/// bound to one retailer. Imported sales keep a link to their source and the source's external id.
/// </summary>
public sealed class DataSource : Entity
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Matches ISaleConnector.Type.</summary>
    public string ConnectorType { get; set; } = string.Empty;

    public Guid RetailerId { get; set; }

    public Retailer Retailer { get; set; } = null!;

    /// <summary>Connector settings as JSON. Never holds secrets: those are referenced by name and live in configuration.</summary>
    public string Configuration { get; set; } = "{}";

    /// <summary>Standard 5-field cron expression (Europe/Berlin). Null: manual runs only.</summary>
    public string? ScheduleCron { get; set; }

    public bool IsEnabled { get; set; }

    /// <summary>Publish new sales without review (only for trusted official sources).</summary>
    public bool AutoPublish { get; set; }

    /// <summary>Expire this source's sales that no longer appear in a successful run.</summary>
    public bool ExpireWhenMissing { get; set; } = true;

    /// <summary>When an admin checked the source's terms of use (and robots.txt where relevant).</summary>
    public DateTimeOffset? TermsReviewedAt { get; set; }

    public Guid? TermsReviewedBy { get; set; }

    public string? TermsNotes { get; set; }

    public bool IsSample { get; set; }

    public DateTimeOffset? LastRunAt { get; set; }

    public DateTimeOffset? LastSuccessAt { get; set; }
}
