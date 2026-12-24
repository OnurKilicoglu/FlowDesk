using FluentValidation;
using FluentValidation.Results;

namespace FlowDesk.Application.Common;

/// <summary>Expected failures. <see cref="Code"/> is a stable identifier clients can branch on.</summary>
public abstract class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class UnauthorizedException(string code, string message) : AppException(code, message);

public sealed class ForbiddenException(string code, string message) : AppException(code, message);

public sealed class NotFoundException(string code, string message) : AppException(code, message);

/// <summary>The resource existed but can never be used again.</summary>
public sealed class GoneException(string code, string message) : AppException(code, message);

public sealed class ConflictException(string code, string message) : AppException(code, message);

public sealed class TooManyAttemptsException(TimeSpan retryAfter)
    : AppException("too_many_attempts", "Too many failed attempts. Try again later.")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

public static class FieldError
{
    public static ValidationException For(string property, string message) =>
        new([new ValidationFailure(property, message)]);
}
