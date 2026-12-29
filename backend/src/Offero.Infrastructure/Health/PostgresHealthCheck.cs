using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Offero.Infrastructure.Health;

/// <summary>Checks that PostgreSQL is reachable and that the PostGIS extension is installed.</summary>
internal sealed class PostgresHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand(
                "SELECT (SELECT extversion FROM pg_extension WHERE extname = 'postgis'), version()");
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);

            var postgisVersion = reader.IsDBNull(0) ? null : reader.GetString(0);
            var data = new Dictionary<string, object>
            {
                ["postgres"] = string.Join(' ', reader.GetString(1).Split(' ').Take(2)),
                ["postgis"] = postgisVersion ?? "missing",
            };

            return postgisVersion is null
                ? HealthCheckResult.Unhealthy("PostgreSQL is reachable but the PostGIS extension is not installed.", data: data)
                : HealthCheckResult.Healthy("PostgreSQL and PostGIS are available.", data);
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL is not reachable.", ex);
        }
    }
}
