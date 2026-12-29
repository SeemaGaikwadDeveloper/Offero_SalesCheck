using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Offero.Connectors.Abstractions;
using Offero.Connectors.AffiliateFeed;

namespace Offero.Connectors;

public static class DependencyInjection
{
    /// <summary>Registers all connector implementations as <see cref="ISaleConnector"/> plus the registry.</summary>
    public static IServiceCollection AddConnectors(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ImportsOptions>(configuration.GetSection(ImportsOptions.SectionName));
        services.AddHttpClient(AffiliateFeedConnector.HttpClientName, (sp, http) =>
        {
            http.Timeout = TimeSpan.FromMinutes(5);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(sp.GetRequiredService<IOptions<ImportsOptions>>().Value.UserAgent);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All });
        services.AddSingleton<ISaleConnector, AffiliateFeedConnector>();
        services.AddSingleton<IConnectorRegistry, ConnectorRegistry>();
        return services;
    }
}
