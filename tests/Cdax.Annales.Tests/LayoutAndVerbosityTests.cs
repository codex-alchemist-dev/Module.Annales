using Cdax.Annales;

namespace Cdax.Annales.Tests;

public sealed class LayoutAndVerbosityTests
{
    private static ProgramLogEntry Entry(ProgramLogLevel level, string module = "kodo", DateTimeOffset? ts = null, bool content = false) =>
        new(ts ?? new DateTimeOffset(2026, 11, 19, 12, 0, 0, TimeSpan.Zero), level, module, "t", "m", ContentBearing: content);

    [Fact]
    public void Information_goes_to_global_and_module_files()
    {
        var paths = LogLayout.Plan(Entry(ProgramLogLevel.Information));
        Assert.Equal(["global/2026-11-19.jsonl", "module/kodo/2026-11-19.jsonl"], paths);
    }

    [Fact]
    public void Trace_and_content_bearing_entries_go_to_trace_files()
    {
        Assert.Equal(["global/2026-11-19.trace.jsonl", "module/kodo/2026-11-19.trace.jsonl"], LogLayout.Plan(Entry(ProgramLogLevel.Trace)));
        Assert.Equal(["global/2026-11-19.trace.jsonl", "module/kodo/2026-11-19.trace.jsonl"], LogLayout.Plan(Entry(ProgramLogLevel.Information, content: true)));
    }

    [Fact]
    public void Day_boundary_is_utc()
    {
        var local = new DateTimeOffset(2026, 11, 19, 23, 59, 59, TimeSpan.FromHours(-5));
        var paths = LogLayout.Plan(Entry(ProgramLogLevel.Warning, ts: local));
        Assert.Equal("global/2026-11-20.jsonl", paths[0]);
    }

    [Theory]
    [InlineData("../../etc", "etc")]
    [InlineData("..\\evil", "evil")]
    [InlineData("a b/c", "abc")]
    [InlineData("example.kodo", "example.kodo")]
    [InlineData("...", "unnamed")]
    [InlineData("", "unnamed")]
    public void Slug_cannot_leave_the_log_root(string input, string expected)
    {
        Assert.Equal(expected, LogLayout.Slug(input));
    }

    [Fact]
    public void Slug_is_capped_in_length()
    {
        Assert.Equal(LogLayout.MaxSlugLength, LogLayout.Slug(new string('a', 500)).Length);
    }

    [Fact]
    public void TryParse_reads_global_and_module_files()
    {
        Assert.True(LogLayout.TryParse("global/2026-11-19.trace.jsonl", out var trace));
        Assert.True(trace!.IsTrace);
        Assert.Equal(new DateOnly(2026, 11, 19), trace.Day);

        Assert.True(LogLayout.TryParse("module/kodo/2026-11-18.jsonl", out var normal));
        Assert.False(normal!.IsTrace);
    }

    [Theory]
    [InlineData("global/not-a-day.jsonl")]
    [InlineData("other/2026-11-19.jsonl")]
    [InlineData("global/2026-11-19.txt")]
    [InlineData("../global/2026-11-19.jsonl")]
    public void TryParse_rejects_anything_else(string path)
    {
        Assert.False(LogLayout.TryParse(path, out _));
    }

    [Fact]
    public void Verbosity_uses_global_minimum_and_module_override()
    {
        var policy = new LogVerbosityPolicy(
            ProgramLogLevel.Information,
            new Dictionary<string, ProgramLogLevel> { ["kodo"] = ProgramLogLevel.Debug });

        Assert.False(policy.IsEnabled(ProgramLogLevel.Trace, "tabula"));
        Assert.False(policy.IsEnabled(ProgramLogLevel.Debug, "tabula"));
        Assert.True(policy.IsEnabled(ProgramLogLevel.Information, "tabula"));
        Assert.True(policy.IsEnabled(ProgramLogLevel.Debug, "kodo"));
    }

    [Fact]
    public void Attention_ranks_highest()
    {
        Assert.True(ProgramLogLevel.Attention > ProgramLogLevel.Critical);
    }
}
