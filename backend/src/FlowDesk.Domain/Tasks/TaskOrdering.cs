namespace FlowDesk.Domain.Tasks;

/// <summary>
/// Sort keys for Kanban columns. A moved card gets a key between its neighbours, so one move
/// updates one row instead of renumbering the whole column.
/// </summary>
public static class TaskOrdering
{
    public const decimal Step = 1024m;

    // Halving leaves room for dozens of moves into the same gap before a renumbering is due.
    private const decimal MinimumGap = 0.000001m;

    /// <summary>Returns null when the neighbours are too close and the column must be renumbered.</summary>
    public static decimal? Between(decimal? before, decimal? after) => (before, after) switch
    {
        (null, null) => Step,
        (null, { } next) => next - Step,
        ({ } previous, null) => previous + Step,
        ({ } previous, { } next) when next - previous > MinimumGap => previous + ((next - previous) / 2),
        _ => null
    };
}
