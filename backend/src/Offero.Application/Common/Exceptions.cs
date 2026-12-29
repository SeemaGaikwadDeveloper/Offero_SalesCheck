namespace Offero.Application.Common;

/// <summary>The requested resource does not exist or is not publicly visible. Maps to HTTP 404.</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"{resource} '{key}' was not found.")
{
    public string Resource { get; } = resource;
}

/// <summary>The request is well-formed but refers to something unknown (e.g. a postcode). Maps to HTTP 400.</summary>
public sealed class RequestValidationException(string field, string message) : Exception(message)
{
    public IDictionary<string, string[]> Errors { get; } = new Dictionary<string, string[]> { [field] = [message] };
}
