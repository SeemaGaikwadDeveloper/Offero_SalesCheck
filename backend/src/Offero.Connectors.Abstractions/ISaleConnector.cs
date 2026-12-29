using System.Text.Json;

namespace Offero.Connectors.Abstractions;

/// <summary>
/// A pluggable source of sale data (affiliate feed, newsletter mailbox, partner API,
/// compliant scraper, …). One connector type can back many configured data sources.
/// Connectors only fetch and describe raw items; normalisation, validation,
/// de-duplication and persistence happen in the shared import pipeline.
/// </summary>
public interface ISaleConnector
{
    /// <summary>Stable identifier stored in data_sources.connector_type, e.g. "affiliate-feed".</summary>
    string Type { get; }

    string DisplayName { get; }

    ConnectorCapabilities Capabilities { get; }

    /// <summary>JSON Schema for the connector's configuration; drives the admin form.</summary>
    string ConfigurationSchemaJson { get; }

    /// <summary>Checks a configuration before it is saved or run. Returns human-readable problems (empty = valid).</summary>
    IReadOnlyList<string> ValidateConfiguration(JsonElement configuration) => [];

    /// <summary>An example configuration shown in the admin form.</summary>
    string ExampleConfigurationJson => "{}";

    IAsyncEnumerable<RawSaleItem> FetchAsync(ConnectorContext context, CancellationToken cancellationToken);
}
