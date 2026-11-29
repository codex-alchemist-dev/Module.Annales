using System.Text.RegularExpressions;

namespace Cdax.Annales;

/// <summary>A text rule applied before an entry is written. Rules are pure: no I/O.</summary>
public interface IRedactionRule
{
    string Name { get; }

    string Apply(string text);
}

/// <summary>
/// Mandatory rule, always first and never removable (doc 85 R-18). Replaces runs of 13 to 19 digits,
/// optionally grouped by single spaces or hyphens, which look like card or account numbers.
/// </summary>
public sealed partial class DigitRunRedactionRule : IRedactionRule
{
    public const string Replacement = "[redacted:number]";

    public string Name => "digit-run";

    public string Apply(string text) => DigitRun().Replace(text, Replacement);

    [GeneratedRegex(@"(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DigitRun();
}

/// <summary>
/// Runs the mandatory rule and then the host's extra rules over an entry's text. A host can add
/// rules but cannot remove or reorder the mandatory one.
/// </summary>
public sealed class RedactionPipeline
{
    private readonly IReadOnlyList<IRedactionRule> _rules;

    public RedactionPipeline(IEnumerable<IRedactionRule>? additionalRules = null)
    {
        var rules = new List<IRedactionRule> { new DigitRunRedactionRule() };
        if (additionalRules is not null)
        {
            rules.AddRange(additionalRules);
        }

        _rules = rules;
    }

    public IReadOnlyList<string> RuleNames => _rules.Select(rule => rule.Name).ToList();

    public string Redact(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var current = text;
        foreach (var rule in _rules)
        {
            current = rule.Apply(current);
        }

        return current;
    }

    public ProgramLogEntry Redact(ProgramLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry with
        {
            Template = Redact(entry.Template),
            Message = Redact(entry.Message),
            Properties = RedactProperties(entry.Properties),
            Exception = entry.Exception is null ? null : RedactException(entry.Exception),
        };
    }

    private Dictionary<string, string>? RedactProperties(IReadOnlyDictionary<string, string>? properties)
    {
        if (properties is null)
        {
            return null;
        }

        var result = new Dictionary<string, string>(properties.Count);
        foreach (var (key, value) in properties)
        {
            result[key] = Redact(value);
        }

        return result;
    }

    private ProgramLogErrorInfo RedactException(ProgramLogErrorInfo exception)
    {
        var inner = new List<ProgramLogErrorInfo>(exception.Inner.Count);
        foreach (var child in exception.Inner)
        {
            inner.Add(RedactException(child));
        }

        return exception with
        {
            Message = Redact(exception.Message),
            StackTrace = Redact(exception.StackTrace),
            FullText = Redact(exception.FullText),
            Inner = inner,
        };
    }
}
