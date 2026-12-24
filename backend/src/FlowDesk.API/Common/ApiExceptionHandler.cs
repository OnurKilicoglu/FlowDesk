using System.Globalization;
using System.Text.Json;
using FlowDesk.Application.Common;
using FlowDesk.Domain.Common;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Common;

/// <summary>Turns exceptions into RFC 9457 problem details. Unexpected ones never leak their message.</summary>
internal sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var problem = Map(exception);
        if (problem.Status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception");

        if (exception is TooManyAttemptsException throttled)
        {
            context.Response.Headers.RetryAfter =
                Math.Ceiling(throttled.RetryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        context.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem
        });
    }

    private static ProblemDetails Map(Exception exception)
    {
        if (exception is ValidationException validation)
        {
            var errors = validation.Errors
                .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            return new HttpValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Extensions = { ["code"] = "validation_failed" }
            };
        }

        var (status, code, detail) = exception switch
        {
            UnauthorizedException e => (StatusCodes.Status401Unauthorized, e.Code, e.Message),
            ForbiddenException e => (StatusCodes.Status403Forbidden, e.Code, e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message),
            GoneException e => (StatusCodes.Status410Gone, e.Code, e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "changed_meanwhile",
                "This was changed by someone else at the same time. Reload and try again."),
            // PostgreSQL cannot store the NUL character. That is bad input, not a server error.
            PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire }
                or DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire } } =>
                (StatusCodes.Status400BadRequest, "invalid_text", "The text contains characters that cannot be stored."),
            // Something this request refers to was deleted between the check and the write.
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
                (StatusCodes.Status409Conflict, "changed_meanwhile",
                    "This was changed by someone else at the same time. Reload and try again."),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Message),
            TooManyAttemptsException e => (StatusCodes.Status429TooManyRequests, e.Code, e.Message),
            DomainException e => (StatusCodes.Status400BadRequest, "rule_violated", e.Message),
            BadHttpRequestException e => (e.StatusCode, "bad_request", "The request could not be read."),
            _ => (StatusCodes.Status500InternalServerError, "unexpected", "An unexpected error occurred.")
        };
        return new ProblemDetails { Status = status, Detail = detail, Extensions = { ["code"] = code } };
    }
}
