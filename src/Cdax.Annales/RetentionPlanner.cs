namespace Cdax.Annales;

/// <summary>
/// Retention windows in days, with a floor: no window may be shorter than <see cref="FloorDays"/>.
/// Trace files keep their own, usually shorter, window; a delete is a file delete, never a rewrite.
/// </summary>
public sealed class RetentionPolicy
{
    /// <summary>The shortest retention window allowed, in days.</summary>
    public const int FloorDays = 1;

    /// <summary>Creates a policy with a window for normal files and one for trace files.</summary>
    /// <param name="defaultDays">Days to keep normal files. Must be at least <see cref="FloorDays"/>.</param>
    /// <param name="traceDays">Days to keep trace files. Must be at least <see cref="FloorDays"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">A window is below <see cref="FloorDays"/>.</exception>
    public RetentionPolicy(int defaultDays, int traceDays)
    {
        if (defaultDays < FloorDays)
        {
            throw new ArgumentOutOfRangeException(nameof(defaultDays), defaultDays, $"Retention must be at least {FloorDays} day.");
        }

        if (traceDays < FloorDays)
        {
            throw new ArgumentOutOfRangeException(nameof(traceDays), traceDays, $"Retention must be at least {FloorDays} day.");
        }

        DefaultDays = defaultDays;
        TraceDays = traceDays;
    }

    /// <summary>Days to keep normal files, counting today as day one.</summary>
    public int DefaultDays { get; }

    /// <summary>Days to keep trace files, counting today as day one.</summary>
    public int TraceDays { get; }
}

/// <summary>Plans which log files are due for deletion under a <see cref="RetentionPolicy"/>.</summary>
public static class RetentionPlanner
{
    /// <summary>
    /// Returns the relative paths that are due for deletion. A window of N days keeps the last N days,
    /// counting today as day one: a file dated N or more days before <paramref name="today"/> is due.
    /// Paths that do not parse as log files are never returned.
    /// </summary>
    /// <param name="relativePaths">The relative paths of the log files that exist.</param>
    /// <param name="today">The current UTC day.</param>
    /// <param name="policy">The retention windows.</param>
    /// <returns>The paths that are due for deletion, in input order.</returns>
    public static IReadOnlyList<string> Plan(IEnumerable<string> relativePaths, DateOnly today, RetentionPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(relativePaths);
        ArgumentNullException.ThrowIfNull(policy);

        var due = new List<string>();
        foreach (var path in relativePaths)
        {
            if (!LogLayout.TryParse(path, out var file) || file is null)
            {
                continue;
            }

            var window = file.IsTrace ? policy.TraceDays : policy.DefaultDays;
            var age = today.DayNumber - file.Day.DayNumber;
            if (age >= window)
            {
                due.Add(path);
            }
        }

        return due;
    }
}
