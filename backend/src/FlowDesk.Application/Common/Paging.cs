using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public abstract class PagedQuery
{
    /// <summary>Case and accent insensitive.</summary>
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public bool Descending { get; init; }
}

public abstract class PagedQueryValidator<T> : AbstractValidator<T> where T : PagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public static class PagingExtensions
{
    public static async Task<PagedResult<T>> ToPageAsync<T>(this IQueryable<T> source, PagedQuery query, CancellationToken ct)
    {
        var total = await source.CountAsync(ct);
        var items = await source.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new PagedResult<T>(items, total, query.Page, query.PageSize);
    }
}

public static class TextSearch
{
    /// <summary>
    /// Runs in PostgreSQL as <c>search_fold</c>. Lowercases and strips Turkish accents, so
    /// "isik" finds "IŞIK". Plain lower() cannot, because it treats I, İ and ı as unrelated.
    /// </summary>
    public static string Fold(string value) =>
        throw new InvalidOperationException("Only usable inside a database query.");
}

public static class LocalTime
{
    /// <summary>Runs in PostgreSQL as <c>local_day</c>: the calendar date of an instant in a time zone.</summary>
    public static DateOnly DayOf(DateTimeOffset instant, string timeZone) =>
        throw new InvalidOperationException("Only usable inside a database query.");
}
