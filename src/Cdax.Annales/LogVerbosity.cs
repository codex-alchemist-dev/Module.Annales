namespace Cdax.Annales;

/// <summary>
/// Verbosity tiers: one global minimum level and optional per-module minimums that replace it for that module.
/// Pure policy; it does not read configuration. A host maps its settings onto these values.
/// </summary>
public sealed class LogVerbosityPolicy
{
    private readonly ProgramLogLevel _globalMinimum;
    private readonly IReadOnlyDictionary<string, ProgramLogLevel> _moduleMinimums;

    public LogVerbosityPolicy(
        ProgramLogLevel globalMinimum,
        IReadOnlyDictionary<string, ProgramLogLevel>? moduleMinimums = null)
    {
        _globalMinimum = globalMinimum;
        _moduleMinimums = moduleMinimums ?? new Dictionary<string, ProgramLogLevel>();
    }

    public ProgramLogLevel GlobalMinimum => _globalMinimum;

    public ProgramLogLevel MinimumFor(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        return _moduleMinimums.TryGetValue(moduleId, out var level) ? level : _globalMinimum;
    }

    public bool IsEnabled(ProgramLogLevel level, string moduleId) => level >= MinimumFor(moduleId);
}
