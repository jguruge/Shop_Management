using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Shared.Http;

// Maps exceptions to { status, detail, code? } JSON responses
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var (status, detail, code) = ex switch
            {
                UnauthorizedException e => (401, e.Message, null),
                ForbiddenException e => (403, e.Message, null),
                NotFoundException e => (404, e.Message, null),
                ConflictException e => (409, e.Message, null),
                BusinessRuleException e => (400, e.Message, e.Code),
                DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } =>
                    (409, $"A record with the same value already exists ({pg.ConstraintName}).", "duplicate"),
                DbUpdateConcurrencyException => (409, "The record was changed by someone else. Reload and try again.", "concurrency"),
                OperationCanceledException => (499, "Request cancelled.", null),
                _ => (500, "An unexpected error occurred.", (string?)null)
            };

            if (status == 500) logger.LogError(ex, "Unhandled exception");

            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(status, detail, code));
        }
    }
}

public record ErrorResponse(int Status, string Detail, string? Code);
