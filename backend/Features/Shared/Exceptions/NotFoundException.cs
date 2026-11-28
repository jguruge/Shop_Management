namespace ShopManagement.Api.Features.Shared.Exceptions;

public class NotFoundException(string entity, object key)
    : Exception($"{entity} '{key}' was not found.");

public class UnauthorizedException(string message) : Exception(message);
