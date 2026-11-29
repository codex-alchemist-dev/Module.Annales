using System.Text;
using Cdax.Annales;

namespace Cdax.Annales.Tests;

public sealed class TailAndReaderTests
{
    private static ProgramLogEntry Entry(string message, ProgramLogLevel level = ProgramLogLevel.Information) =>
        new(new DateTimeOffset(2026, 11, 19, 8, 30, 0, 123, TimeSpan.Zero), level, "sample.worker", "Item {Id}", message);

    [Fact]
    public void Tail_rejects_zero_capacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProgramLogTail(0));
    }

    [Fact]
    public void Tail_numbers_entries_from_one_and_reports_latest()
    {
        var tail = new ProgramLogTail(4);
        Assert.Equal(0, tail.LatestSequence);
        Assert.Equal(1, tail.Append(Entry("a")));
        Assert.Equal(2, tail.Append(Entry("b")));
        Assert.Equal(2, tail.LatestSequence);
        Assert.Equal(0, tail.DroppedCount);
    }

    [Fact]
    public void Tail_reads_only_entries_after_the_reader_position()
    {
        var tail = new ProgramLogTail(10);
        tail.Append(Entry("a"));
        tail.Append(Entry("b"));
        tail.Append(Entry("c"));

        var all = tail.ReadAfter(0, 10);
        Assert.Equal([1L, 2L, 3L], all.Select(item => item.Sequence));
        Assert.Equal(["a", "b", "c"], all.Select(item => item.Entry.Message));

        var rest = tail.ReadAfter(2, 10);
        Assert.Equal([3L], rest.Select(item => item.Sequence));
        Assert.Empty(tail.ReadAfter(3, 10));
    }

    [Fact]
    public void Tail_respects_max_count()
    {
        var tail = new ProgramLogTail(10);
        for (var i = 0; i < 5; i++)
        {
            tail.Append(Entry($"m{i}"));
        }

        var page = tail.ReadAfter(0, 2);
        Assert.Equal([1L, 2L], page.Select(item => item.Sequence));
        Assert.Equal([3L, 4L], tail.ReadAfter(2, 2).Select(item => item.Sequence));
    }

    [Fact]
    public void Tail_read_rejects_zero_max_count()
    {
        var tail = new ProgramLogTail(2);
        Assert.Throws<ArgumentOutOfRangeException>(() => tail.ReadAfter(0, 0));
    }

    [Fact]
    public void Tail_overwrites_oldest_and_counts_drops()
    {
        var tail = new ProgramLogTail(3);
        for (var i = 1; i <= 5; i++)
        {
            tail.Append(Entry($"m{i}"));
        }

        Assert.Equal(2, tail.DroppedCount);
        Assert.Equal(5, tail.LatestSequence);

        // A reader that was at 0 jumps to the oldest retained entry, so the gap shows as a sequence jump.
        var items = tail.ReadAfter(0, 10);
        Assert.Equal([3L, 4L, 5L], items.Select(item => item.Sequence));
        Assert.Equal(["m3", "m4", "m5"], items.Select(item => item.Entry.Message));
    }

    [Fact]
    public void Tail_append_rejects_null()
    {
        var tail = new ProgramLogTail(1);
        Assert.Throws<ArgumentNullException>(() => tail.Append(null!));
    }

    [Fact]
    public void Reader_round_trips_the_writer_contract()
    {
        var original = new ProgramLogEntry(
            new DateTimeOffset(2026, 11, 19, 8, 30, 0, 123, TimeSpan.Zero),
            ProgramLogLevel.Warning,
            "sample.worker",
            "Processed {Count} items",
            "Processed 3 items",
            new ProgramLogActor("user", "u-42"),
            "corr-1",
            "trace-9",
            new Dictionary<string, string> { ["Count"] = "3", ["note"] = "ok" },
            ProgramLogErrorInfo.FromException(new InvalidOperationException("boom", new ArgumentException("inner"))),
            ProgramLogTaint.Hard,
            ContentBearing: true);

        var line = ProgramLogJson.ToLine(original);

        Assert.True(ProgramLogReader.TryReadLine(line.Span, out var parsed));
        Assert.NotNull(parsed);
        Assert.Equal(original.Timestamp, parsed.Timestamp);
        Assert.Equal(original.Level, parsed.Level);
        Assert.Equal(original.ModuleId, parsed.ModuleId);
        Assert.Equal(original.Template, parsed.Template);
        Assert.Equal(original.Message, parsed.Message);
        Assert.Equal(original.Actor, parsed.Actor);
        Assert.Equal(original.CorrelationId, parsed.CorrelationId);
        Assert.Equal(original.TraceId, parsed.TraceId);
        Assert.Equal(original.Taint, parsed.Taint);
        Assert.True(parsed.ContentBearing);
        Assert.Equal("3", parsed.Properties!["Count"]);
        Assert.Equal("ok", parsed.Properties["note"]);
        Assert.NotNull(parsed.Exception);
        Assert.Equal("boom", parsed.Exception.Message);
        Assert.Single(parsed.Exception.Inner);
        Assert.Equal("inner", parsed.Exception.Inner[0].Message);
    }

    [Fact]
    public void Reader_accepts_a_line_with_its_trailing_newline()
    {
        var line = ProgramLogJson.ToLine(Entry("hello"));
        Assert.True(ProgramLogReader.TryReadLine(line.Span, out var parsed));
        Assert.Equal("hello", parsed!.Message);
    }

    [Fact]
    public void Reader_ignores_unknown_properties()
    {
        var text = """{"ts":"2026-11-19T08:30:00.000123Z","level":"Information","module":"m","template":"t","message":"x","taint":"unknown","contentBearing":false,"actor":null,"properties":null,"exception":null,"futureField":1}""";
        Assert.True(ProgramLogReader.TryReadLine(Encoding.UTF8.GetBytes(text), out var parsed));
        Assert.Equal("x", parsed!.Message);
        Assert.Empty(parsed.Properties!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2,3]")]
    [InlineData("""{"ts":"2026-11-19T08:30:00Z","level":"Loud","module":"m","template":"t","message":"x","taint":"unknown","contentBearing":false,"actor":null,"properties":{},"exception":null}""")]
    [InlineData("""{"ts":"2026-11-19T08:30:00Z","level":"Information","module":"m","template":"t","message":"x","taint":"unknown","contentBearing":"yes","actor":null,"properties":{},"exception":null}""")]
    [InlineData("""{"ts":"2026-11-19T08:30:00Z","level":"Information","module":"m","template":"t","message":"x","taint":"unknown","contentBearing":false,"properties":{},"exception":null}""")]
    public void Reader_returns_false_for_lines_that_are_not_records(string text)
    {
        Assert.False(ProgramLogReader.TryReadLine(Encoding.UTF8.GetBytes(text), out var parsed));
        Assert.Null(parsed);
    }
}
