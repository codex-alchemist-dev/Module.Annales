namespace Cdax.Annales;

/// <summary>
/// Provider contract: appends one UTF-8 JSON line (ending in LF) to a file under the log root.
/// The line buffer is only valid for the duration of the call; a sink must copy it to keep it.
/// Disk, console, OpenTelemetry and live-tail sinks are provider packages outside this library.
/// </summary>
public interface IProgramLogFileSink
{
    /// <summary>Appends one line to the file at <paramref name="relativePath"/>, creating it if needed.</summary>
    /// <param name="relativePath">The path relative to the log root, with forward slashes.</param>
    /// <param name="line">One UTF-8 JSON line ending in LF. Valid only during the call.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    ValueTask AppendLineAsync(string relativePath, ReadOnlyMemory<byte> line, CancellationToken cancellationToken = default);
}

/// <summary>
/// Verbosity, then redaction, then planning, then one line per target file. Holds no state beyond its
/// configuration, so one instance can be shared. Sink failures are not swallowed here; a host decides
/// how to isolate them (a circuit breaker, for example).
/// </summary>
public sealed class ProgramLogPipeline
{
    private readonly LogVerbosityPolicy _verbosity;
    private readonly RedactionPipeline _redaction;
    private readonly IProgramLogFileSink _sink;

    /// <summary>Creates a pipeline from its three parts.</summary>
    /// <param name="verbosity">Decides which entries are written.</param>
    /// <param name="redaction">Redacts each written entry.</param>
    /// <param name="sink">Receives one line per target file.</param>
    public ProgramLogPipeline(LogVerbosityPolicy verbosity, RedactionPipeline redaction, IProgramLogFileSink sink)
    {
        _verbosity = verbosity ?? throw new ArgumentNullException(nameof(verbosity));
        _redaction = redaction ?? throw new ArgumentNullException(nameof(redaction));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
    }

    /// <summary>Writes an entry if verbosity allows it.</summary>
    /// <param name="entry">The entry to write.</param>
    /// <param name="cancellationToken">Cancels the writes.</param>
    /// <returns>False when the entry was filtered out by verbosity; true when it was written.</returns>
    public async ValueTask<bool> WriteAsync(ProgramLogEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!_verbosity.IsEnabled(entry.Level, entry.ModuleId))
        {
            return false;
        }

        var redacted = _redaction.Redact(entry);
        var line = ProgramLogJson.ToLine(redacted);
        foreach (var path in LogLayout.Plan(redacted))
        {
            await _sink.AppendLineAsync(path, line, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }
}
