using System.Globalization;

namespace Cdax.Annales;

/// <summary>A log file under the log root, parsed from its relative path.</summary>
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
    public const string Suffix = ".jsonl";
    public const string TraceSuffix = ".trace.jsonl";
    public const string Unnamed = "unnamed";
    public const int MaxSlugLength = 128;

    private const string _dayFormat = "yyyy-MM-dd";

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
