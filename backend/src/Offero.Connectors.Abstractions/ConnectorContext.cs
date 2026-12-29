using System.Text.Json;

namespace Offero.Connectors.Abstractions;

/// <param name="DataSourceId">The configured data source being run.</param>
/// <param name="ImportRunId">The import run this fetch belongs to.</param>
/// <param name="Configuration">Connector-specific configuration (already checked by <see cref="ISaleConnector.ValidateConfiguration"/>).</param>
/// <param name="LastSuccessfulRunAt">For incremental fetches; null on first run.</param>
/// <param name="RetailerName">Display name of the retailer the source belongs to.</param>
public sealed record ConnectorContext(
    Guid DataSourceId,
    Guid ImportRunId,
    JsonElement Configuration,
    DateTimeOffset? LastSuccessfulRunAt,
    string RetailerName = "");
