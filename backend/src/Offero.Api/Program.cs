using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Offero.Api.Endpoints;
using Offero.Api.Hosting;
using Offero.Application;
using Offero.Connectors;
using Hangfire;
using Offero.Infrastructure;
using Offero.Infrastructure.Jobs;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Offero.Api"));

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddDatabaseInitialization();
builder.Services.AddOfferoAuth(builder.Configuration, builder.Environment);
builder.Services.AddConnectors(builder.Configuration);
builder.Services.AddOfferoJobs(builder.Configuration, runServer: false); // client + dashboard; the worker runs the jobs

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOfferoRateLimiting(builder.Configuration);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Offero API";
    document.Info.Version = "v1";
    document.Info.Description = "Find seasonal, mid-season, clearance and flash sales at fashion stores.";
    return Task.CompletedTask;
}));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                      // /openapi/v1.json
    app.MapScalarApiReference(options =>   // /scalar/v1
        options.WithTitle("Offero API"));
}

// Job dashboard for admins (sign in through the web app first). Skipped when jobs are off (tests).
if (app.Configuration.GetValue("Jobs:Enabled", true))
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = [new HangfireDashboardAuthorization()],
        DashboardTitle = "Offero jobs",
        AppPath = "/admin/data-sources",
        DisplayStorageConnectionString = false,
    });
}

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false, // process is up; no dependency checks
    ResponseWriter = HealthResponseWriter.WriteAsync,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(Offero.Infrastructure.DependencyInjection.ReadyTag),
    ResponseWriter = HealthResponseWriter.WriteAsync,
});

var api = app.MapGroup("/api/v1").RequireRateLimiting(RateLimitPolicies.Public);
api.MapSystemEndpoints();
api.MapCatalogueEndpoints();
api.MapAuthEndpoints();
api.MapAccountEndpoints();
api.MapNotificationEndpoints();
api.MapAdminEndpoints();

app.Run();

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program;
