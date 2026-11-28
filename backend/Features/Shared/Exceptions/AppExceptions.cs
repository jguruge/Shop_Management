namespace ShopManagement.Api.Features.Shared.Exceptions;

// 400 — a business rule was broken (e.g. price below minimum, credit limit exceeded)
public class BusinessRuleException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}

// 403 — signed in, but not allowed
public class ForbiddenException(string message) : Exception(message);

// 409 — duplicate or conflicting state
public class ConflictException(string message) : Exception(message);
