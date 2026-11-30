using System.Reflection;
using System.Text.RegularExpressions;

namespace Cdax.Annales.Tests;

/// <summary>Doc 85 P-01: public types and XML docs carry no host or consumer vocabulary, and the public surface is pinned.</summary>
public sealed class PortabilityScanTests
{
    // Forbidden whole words (case-insensitive). Extend the list; shrink the allow-list only with a reason.
    private static readonly string[] _forbidden =
        ["bazaar", "agent", "agents", "soul", "souls", "gc", "gcs", "kanban", "company", "companies", "project", "projects", "resibo", "codex"];

    // Allow-list: documented exceptions as "term in the scanned text". Empty on purpose; nothing needs an exception.
    private static readonly string[] _allowed = [];

    private static readonly string[] _publicTypes =
    [
        "Cdax.Annales.DigitRunRedactionRule",
        "Cdax.Annales.IProgramLogFileSink",
        "Cdax.Annales.IRedactionRule",
        "Cdax.Annales.LogFileRef",
        "Cdax.Annales.LogLayout",
        "Cdax.Annales.LogVerbosityPolicy",
        "Cdax.Annales.ProgramLogEntry",
        "Cdax.Annales.ProgramLogErrorInfo",
        "Cdax.Annales.ProgramLogJson",
        "Cdax.Annales.ProgramLogLevel",
        "Cdax.Annales.ProgramLogPipeline",
        "Cdax.Annales.ProgramLogReader",
        "Cdax.Annales.ProgramLogTail",
        "Cdax.Annales.ProgramLogTailItem",
        "Cdax.Annales.ProgramLogTaint",
        "Cdax.Annales.RedactionPipeline",
        "Cdax.Annales.RetentionPlanner",
        "Cdax.Annales.RetentionPolicy",
    ];

    [Fact]
    public void Public_types_and_member_names_carry_no_host_vocabulary()
    {
        var names = new List<string>();
        foreach (var type in typeof(ProgramLogEntry).Assembly.GetExportedTypes())
        {
            names.Add(type.FullName!);
            names.AddRange(type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(m => m.Name));
        }

        Assert.Empty(Hits(string.Join('\n', names)));
    }

    [Fact]
    public void Xml_docs_carry_no_host_vocabulary()
    {
        var xml = Path.Combine(AppContext.BaseDirectory, "Cdax.Annales.xml");
        Assert.True(File.Exists(xml), "Cdax.Annales.xml must be generated next to the test assembly.");
        Assert.Empty(Hits(File.ReadAllText(xml)));
    }

    [Fact]
    public void Public_surface_is_the_documented_set_and_names_no_actor_type_of_its_own()
    {
        var actual = typeof(ProgramLogEntry).Assembly.GetExportedTypes().Select(t => t.FullName!).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(_publicTypes.Order(StringComparer.Ordinal).ToArray(), actual);
        Assert.Equal(typeof(Cdax.Core.PrincipalAction), typeof(ProgramLogEntry).GetProperty(nameof(ProgramLogEntry.Actor))!.PropertyType);
    }

    private static List<string> Hits(string text)
    {
        var hits = new List<string>();
        foreach (var term in _forbidden)
        {
            foreach (Match match in Regex.Matches(text, $@"\b{Regex.Escape(term)}\b", RegexOptions.IgnoreCase))
            {
                var context = text.Substring(Math.Max(0, match.Index - 20), Math.Min(40, text.Length - Math.Max(0, match.Index - 20)));
                if (!_allowed.Any(a => context.Contains(a, StringComparison.OrdinalIgnoreCase)))
                {
                    hits.Add($"{term}: ...{context}...");
                }
            }
        }

        return hits;
    }
}
