namespace Offero.Application.Common;

/// <summary>The request conflicts with the current state (e.g. an invalid status change). Maps to HTTP 409.</summary>
public sealed class ConflictException(string message) : Exception(message);
