namespace Offero.Api.Hosting;

/// <summary>Adds baseline security headers to every API response.</summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    public Task InvokeAsync(HttpContext context)
    {
        // Decide now: inside the dashboard's app.Map("/hangfire") branch Request.Path no longer
        // starts with /hangfire by the time the response starts (it moves to PathBase).
        var path = context.Request.Path;
        var needsInlineAssets = path.StartsWithSegments("/scalar") || path.StartsWithSegments("/hangfire");

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=()";

            // The API itself serves JSON only; the docs UI (dev only) and the job dashboard need inline scripts.
            if (!needsInlineAssets)
            {
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }

            if (!environment.IsDevelopment())
            {
                headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
            }

            return Task.CompletedTask;
        });

        return next(context);
    }
}
