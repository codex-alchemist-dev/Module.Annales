using System.Globalization;

namespace Cdax.Annales;

/// <summary>A log file under the log root, parsed from its relative path.</summary>
/// <param name="RelativePath">The path relative to the log root, with forward slashes.</param>
/// <param name="Day">The UTC day the file covers.</param>
/// <param name="IsTrace">True for a trace file (<c>.trace.jsonl</c>), false for a normal file (<c>.jsonl</c>).</param>
public sealed record LogFileRef(string RelativePath, DateOnly Day, bool IsTrace);

/// <summary>
/// Pure planning of log file paths. Paths are relative to the log root and always use forward slashes.
/// Nothing here touches the disk. Layout:
/// <code>
/// global/2026-11-19.jsonl                    entries at or above the global tier
/// global/2026-11-19.trace.jsonl              Trace and content-bearing entries
/// module/&lt;module-id&gt;/2026-11-19.jsonl        one module's entries
/// module/&lt;module-id&gt;/2026-11-19.trace.jsonl  one module's Trace and content-bearing entries
/// </code>
/// Days follow UTC. A file is append-only; rotation means a new file name.
/// </summary>
public static class LogLayout
{
    /// <summary>The suffix of a normal log file.</summary>
    public const string Suffix = ".jsonl";

    /// <summary>The suffix of a trace log file.</summary>
    public const string TraceSuffix = ".trace.jsonl";

    /// <summary>The directory name used when a module id has no safe characters left.</summary>
    public const string Unnamed = "unnamed";

    /// <summary>The longest directory name a slug can produce.</summary>
    public const int MaxSlugLength = 128;

    private const string _dayFormat = "yyyy-MM-dd";

    /// <summary>Returns the relative paths an entry is written to.</summary>
    /// <param name="entry">The entry to plan.</param>
    /// <returns>The global path and the module path, using the trace suffix when the entry is trace-routed.</returns>
    public static IReadOnlyList<string> Plan(ProgramLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var day = DateOnly.FromDateTime(entry.Timestamp.UtcDateTime).ToString(_dayFormat, CultureInfo.InvariantCulture);
        var suffix = entry.IsTraceRouted ? TraceSuffix : Suffix;
        return [$"global/{day}{suffix}", $"module/{Slug(entry.ModuleId)}/{day}{suffix}"];
    }

    /// <summary>
    /// Turns a module or principal id into a safe directory name: only ASCII letters, digits, '_', '-' and '.'
    /// survive, leading dots are stripped, so the result can never leave the log root.
    /// </summary>
    /// <param name="id">The id to convert.</param>
    /// <returns>A directory name of at most <see cref="MaxSlugLength"/> characters, or <see cref="Unnamed"/>.</returns>
    public static string Slug(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var filtered = new string(id.Where(IsSlugCharacter).ToArray()).TrimStart('.');
        if (filtered.Length == 0)
        {
            return Unnamed;
        }

        return filtered.Length > MaxSlugLength ? filtered[..MaxSlugLength] : filtered;
    }

    /// <summary>Parses a relative log path into a <see cref="LogFileRef"/>.</summary>
    /// <param name="relativePath">The path relative to the log root.</param>
    /// <param name="file">The parsed file when the method returns true; otherwise null.</param>
    /// <returns>True when the path is a well-formed log file path.</returns>
    public static bool TryParse(string relativePath, out LogFileRef? file)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        file = null;
        var parts = relativePath.Split('/');
        string fileName;
        if (parts.Length == 2 && parts[0] == "global")
        {
            fileName = parts[1];
        }
        else if (parts.Length == 3 && parts[0] == "module")
        {
            fileName = parts[2];
        }
        else
        {
            return false;
        }

        string stem;
        bool isTrace;
        if (fileName.EndsWith(TraceSuffix, StringComparison.Ordinal))
        {
            stem = fileName[..^TraceSuffix.Length];
            isTrace = true;
        }
        else if (fileName.EndsWith(Suffix, StringComparison.Ordinal))
        {
            stem = fileName[..^Suffix.Length];
            isTrace = false;
        }
        else
        {
            return false;
        }

        if (!DateOnly.TryParseExact(stem, _dayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return false;
        }

        file = new LogFileRef(relativePath, day, isTrace);
        return true;
    }

    private static bool IsSlugCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.';
}
