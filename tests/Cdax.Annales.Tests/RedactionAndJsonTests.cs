using System.Text;
using System.Text.Json;
using Cdax.Annales;
using Cdax.Core;

namespace Cdax.Annales.Tests;

public sealed class RedactionAndJsonTests
{
    private sealed class UpperRule : IRedactionRule
    {
        public string Name => "upper";

        public string Apply(string text) => text.Replace("secret", "[x]", StringComparison.Ordinal);
    }

    [Fact]
    public void Mandatory_rule_is_always_first_and_extra_rules_follow()
    {
        var pipeline = new RedactionPipeline([new UpperRule()]);
        Assert.Equal(["digit-run", "upper"], pipeline.RuleNames);
    }

    [Theory]
    [InlineData("card 4111 1111 1111 1111 done", "card [redacted:number] done")]
    [InlineData("card 4111-1111-1111-1111", "card [redacted:number]")]
    [InlineData("account 1234567890123", "account [redacted:number]")]
    [InlineData("short 12345 stays", "short 12345 stays")]
    [InlineData("twelve 123456789012 stays", "twelve 123456789012 stays")]
    public void Digit_runs_of_13_to_19_are_redacted(string input, string expected)
    {
        Assert.Equal(expected, new RedactionPipeline().Redact(input));
    }

    [Fact]
    public void Extra_rules_apply_after_the_mandatory_rule()
    {
        var pipeline = new RedactionPipeline([new UpperRule()]);
        Assert.Equal("a [x] b [redacted:number]", pipeline.Redact("a secret b 1234567890123"));
    }

    [Fact]
    public void Entry_redaction_covers_message_properties_and_exception()
    {
        var entry = new ProgramLogEntry(
            DateTimeOffset.UnixEpoch,
            ProgramLogLevel.Error,
            "kodo",
            "t 1234567890123",
            "card 1234567890123",
            Properties: new Dictionary<string, string> { ["pan"] = "4111111111111111" },
            Exception: new ProgramLogErrorInfo("T", "1234567890123", "s", "full 1234567890123", []));

        var redacted = new RedactionPipeline().Redact(entry);

        Assert.Equal("card [redacted:number]", redacted.Message);
        Assert.Equal("[redacted:number]", redacted.Properties!["pan"]);
        Assert.Equal("[redacted:number]", redacted.Exception!.Message);
        Assert.Equal("full [redacted:number]", redacted.Exception.FullText);
    }

    [Fact]
    public void Json_line_is_one_utf8_line_with_contract_fields()
    {
        var entry = new ProgramLogEntry(
            new DateTimeOffset(2026, 11, 19, 1, 2, 3, TimeSpan.Zero),
            ProgramLogLevel.Warning,
            "kodo",
            "Disk {Percent}",
            "Disk 91%\nline two \"quoted\"",
            Actor: new PrincipalAction(Principal.Service("device-1"), Principal.User("dom")),
            CorrelationId: "c1",
            Properties: new Dictionary<string, string> { ["Percent"] = "91" },
            Taint: ProgramLogTaint.Soft);

        var bytes = ProgramLogJson.ToLine(entry);
        var text = Encoding.UTF8.GetString(bytes.Span);

        Assert.EndsWith("\n", text, StringComparison.Ordinal);
        Assert.Single(text.TrimEnd('\n').Split('\n'));

        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        Assert.Equal("2026-11-19T01:02:03.000000Z", root.GetProperty("ts").GetString());
        Assert.Equal("Warning", root.GetProperty("level").GetString());
        Assert.Equal("kodo", root.GetProperty("module").GetString());
        Assert.Equal("service", root.GetProperty("actor").GetProperty("kind").GetString());
        Assert.Equal("device-1", root.GetProperty("actor").GetProperty("id").GetString());
        Assert.Equal("user", root.GetProperty("onBehalfOf").GetProperty("kind").GetString());
        Assert.Equal("dom", root.GetProperty("onBehalfOf").GetProperty("id").GetString());
        Assert.Equal("Disk 91%\nline two \"quoted\"", root.GetProperty("message").GetString());
        Assert.Equal("91", root.GetProperty("properties").GetProperty("Percent").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("exception").ValueKind);
        Assert.Equal("soft", root.GetProperty("taint").GetString());
        Assert.False(root.GetProperty("contentBearing").GetBoolean());
    }

    [Fact]
    public void Exception_capture_includes_inner_and_aggregate_exceptions()
    {
        var inner = new InvalidOperationException("inner");
        var outer = new InvalidOperationException("outer", inner);
        var captured = ProgramLogErrorInfo.FromException(outer);

        Assert.Equal("outer", captured.Message);
        Assert.Single(captured.Inner);
        Assert.Equal("inner", captured.Inner[0].Message);

        var aggregate = new AggregateException(new ArgumentException("a"), new FormatException("b"));
        Assert.Equal(2, ProgramLogErrorInfo.FromException(aggregate).Inner.Count);
    }

    [Fact]
    public void Exception_capture_stops_at_max_depth()
    {
        Exception chain = new InvalidOperationException("leaf");
        for (var i = 0; i < ProgramLogErrorInfo.MaxDepth + 10; i++)
        {
            chain = new InvalidOperationException($"level {i}", chain);
        }

        var depth = 0;
        for (var node = ProgramLogErrorInfo.FromException(chain); node.Inner.Count > 0; node = node.Inner[0])
        {
            depth++;
        }

        Assert.Equal(ProgramLogErrorInfo.MaxDepth, depth);
    }
}
