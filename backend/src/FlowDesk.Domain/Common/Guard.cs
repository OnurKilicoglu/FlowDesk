namespace FlowDesk.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string name)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new DomainException($"{name} is required.");
        if (trimmed.Length > maxLength)
            throw new DomainException($"{name} must be at most {maxLength} characters.");
        return trimmed;
    }

    /// <summary>Blank becomes null, so "no value" has a single representation.</summary>
    public static string? Optional(string? value, int maxLength, string name) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, maxLength, name);
}
