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
}
