using Offero.Application;
using Offero.Connectors;
using Offero.Infrastructure;
using Offero.Infrastructure.Jobs;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Offero.Worker"));

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddConnectors(builder.Configuration);

// Hangfire server: recurring imports per data source, sale expiry, schedule sync.
// The dashboard is served by the API at /hangfire (admins only).
builder.Services.AddOfferoJobs(builder.Configuration, runServer: true);

builder.Build().Run();
