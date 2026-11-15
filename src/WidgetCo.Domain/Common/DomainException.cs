namespace WidgetCo.Domain.Common;

/// <summary>
/// Thrown when a business rule (invariant) of the domain is violated.
/// The API maps this to 422 Unprocessable Entity; it is never a technical error.
/// </summary>
public sealed class DomainException(string message) : Exception(message);
