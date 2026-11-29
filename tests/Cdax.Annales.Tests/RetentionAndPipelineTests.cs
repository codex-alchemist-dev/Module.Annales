using System.Text;
using Cdax.Annales;

namespace Cdax.Annales.Tests;

public sealed class RetentionAndPipelineTests
{
    private sealed class RecordingSink : IProgramLogFileSink
    {
        public List<(string Path, string Text)> Writes { get; } = [];

        public ValueTask AppendLineAsync(string relativePath, ReadOnlyMemory<byte> line, CancellationToken cancellationToken = default)
        {
            Writes.Add((relativePath, Encoding.UTF8.GetString(line.Span)));
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public void Retention_keeps_window_counting_today_as_day_one()
    {
        var today = new DateOnly(2026, 11, 29);
        var policy = new RetentionPolicy(defaultDays: 7, traceDays: 2);
        var files = new[]
        {
            "global/2026-11-29.jsonl", // age 0, kept
            "global/2026-11-23.jsonl", // age 6, kept
            "global/2026-11-22.jsonl", // age 7, due
            "global/2026-11-28.trace.jsonl", // age 1, kept
            "global/2026-11-27.trace.jsonl", // age 2, due (trace window 2)
            "module/kodo/2026-11-01.jsonl", // due
            "not-a-log.txt", // never returned
        };

        var due = RetentionPlanner.Plan(files, today, policy);

        Assert.Equal(["global/2026-11-22.jsonl", "global/2026-11-27.trace.jsonl", "module/kodo/2026-11-01.jsonl"], due);
    }

    [Fact]
    public void Retention_has_a_one_day_floor()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetentionPolicy(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetentionPolicy(1, 0));
    }

    [Fact]
    public async Task Pipeline_filters_redacts_and_routes()
    {
        var sink = new RecordingSink();
        var pipeline = new ProgramLogPipeline(
            new LogVerbosityPolicy(ProgramLogLevel.Information),
            new RedactionPipeline(),
            sink);

        var at = new DateTimeOffset(2026, 11, 19, 8, 0, 0, TimeSpan.Zero);

        var filtered = await pipeline.WriteAsync(new ProgramLogEntry(at, ProgramLogLevel.Debug, "kodo", "t", "debug"), TestContext.Current.CancellationToken);
        var written = await pipeline.WriteAsync(new ProgramLogEntry(at, ProgramLogLevel.Error, "kodo", "t", "card 4111111111111111"), TestContext.Current.CancellationToken);

        Assert.False(filtered);
        Assert.True(written);
        Assert.Equal(2, sink.Writes.Count);
        Assert.Equal("global/2026-11-19.jsonl", sink.Writes[0].Path);
        Assert.Equal("module/kodo/2026-11-19.jsonl", sink.Writes[1].Path);
        Assert.DoesNotContain("4111111111111111", sink.Writes[0].Text, StringComparison.Ordinal);
        Assert.Contains("[redacted:number]", sink.Writes[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pipeline_sends_trace_entries_to_trace_files()
    {
        var sink = new RecordingSink();
        var pipeline = new ProgramLogPipeline(new LogVerbosityPolicy(ProgramLogLevel.Trace), new RedactionPipeline(), sink);

        await pipeline.WriteAsync(new ProgramLogEntry(DateTimeOffset.UnixEpoch, ProgramLogLevel.Trace, "kodo", "t", "m"), TestContext.Current.CancellationToken);

        Assert.All(sink.Writes, write => Assert.EndsWith(".trace.jsonl", write.Path, StringComparison.Ordinal));
    }
}
