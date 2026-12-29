using System.Text.Json;
using FluentValidation;

namespace Offero.Api.Hosting;

/// <summary>Validates the first endpoint argument of type <typeparamref name="T"/> and returns 400 on failure.</summary>
internal sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is not null)
        {
            var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                // Same field names as the JSON body and as service-level errors: "scheduleCron", "translations[0].title".
                var errors = result.ToDictionary().ToDictionary(e => CamelCasePath(e.Key), e => e.Value);
                return TypedResults.ValidationProblem(errors);
            }
        }

        return await next(context);
    }

    internal static string CamelCasePath(string path) =>
        string.Join('.', path.Split('.').Select(segment => JsonNamingPolicy.CamelCase.ConvertName(segment)));
}

internal static class ValidationFilterExtensions
{
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>().ProducesValidationProblem();
}
