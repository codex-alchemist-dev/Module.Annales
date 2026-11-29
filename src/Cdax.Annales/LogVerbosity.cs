namespace Cdax.Annales;

/// <summary>
/// Verbosity tiers: one global minimum level and optional per-module minimums that replace it for that module.
/// Pure policy; it does not read configuration. A host maps its settings onto these values.
/// </summary>
public sealed class LogVerbosityPolicy
{
    private readonly ProgramLogLevel _globalMinimum;
    private readonly IReadOnlyDictionary<string, ProgramLogLevel> _moduleMinimums;

    /// <summary>Creates a policy with a global minimum and optional per-module overrides.</summary>
    /// <param name="globalMinimum">The lowest level written for modules without an override.</param>
    /// <param name="moduleMinimums">Per-module minimums keyed by module id. May be null.</param>
    public LogVerbosityPolicy(
        ProgramLogLevel globalMinimum,
        IReadOnlyDictionary<string, ProgramLogLevel>? moduleMinimums = null)
    {
        _globalMinimum = globalMinimum;
        _moduleMinimums = moduleMinimums ?? new Dictionary<string, ProgramLogLevel>();
    }

    /// <summary>The global minimum level.</summary>
    public ProgramLogLevel GlobalMinimum => _globalMinimum;

    /// <summary>Returns the minimum level that applies to <paramref name="moduleId"/>.</summary>
    /// <param name="moduleId">The module id.</param>
    /// <returns>The module's override when one exists; otherwise the global minimum.</returns>
    public ProgramLogLevel MinimumFor(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        return _moduleMinimums.TryGetValue(moduleId, out var level) ? level : _globalMinimum;
    }

    /// <summary>Returns true when an entry at <paramref name="level"/> from <paramref name="moduleId"/> should be written.</summary>
    /// <param name="level">The entry's level.</param>
    /// <param name="moduleId">The module id.</param>
    /// <returns>True when the level is at or above the module's minimum.</returns>
    public bool IsEnabled(ProgramLogLevel level, string moduleId) => level >= MinimumFor(moduleId);
}
