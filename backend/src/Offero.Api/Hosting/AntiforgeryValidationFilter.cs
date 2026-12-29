using Microsoft.AspNetCore.Antiforgery;

namespace Offero.Api.Hosting;

/// <summary>
/// Cookie-authenticated JSON endpoints need explicit CSRF validation: the SPA fetches a token from
/// GET /api/v1/auth/antiforgery and sends it in the X-XSRF-TOKEN header on every unsafe request.
/// </summary>
internal sealed class AntiforgeryValidationFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
        {
            return await next(context);
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Missing or invalid antiforgery token.",
                detail: "Fetch a token from /api/v1/auth/antiforgery and send it in the X-XSRF-TOKEN header.");
        }

        return await next(context);
    }
}
