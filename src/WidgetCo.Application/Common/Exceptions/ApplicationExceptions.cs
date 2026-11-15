namespace WidgetCo.Application.Common.Exceptions;

// Technology-neutral exceptions. Infrastructure translates SDK errors into these (e.g. Cosmos 412 ->
// ConcurrencyException), so the business tier never sees Azure SDK types.
// The API maps them to HTTP status codes; the Functions let ConcurrencyException/NotFoundException
// bubble up so the queue message is retried.

/// <summary>The requested resource does not exist (404).</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"{resource} '{key}' was not found.")
{
    public string Resource { get; } = resource;
    public object Key { get; } = key;
}

/// <summary>The request conflicts with the current state, e.g. shipping an order twice (409).</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>Optimistic concurrency check failed: someone else changed the item first (409 / retry).</summary>
public sealed class ConcurrencyException(string message, Exception? inner = null) : Exception(message, inner);
