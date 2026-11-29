namespace Cdax.Annales;

/// <summary>
/// One program log record. <see cref="Template"/> is the message template and must never contain
/// interpolated user text; <see cref="Message"/> is the rendered text after redaction.
/// </summary>
public sealed record ProgramLogEntry(
    DateTimeOffset Timestamp,
    ProgramLogLevel Level,
    string ModuleId,
    string Template,
    string Message,
    ProgramLogActor? Actor = null,
    string? CorrelationId = null,
    string? TraceId = null,
    IReadOnlyDictionary<string, string>? Properties = null,
    ProgramLogErrorInfo? Exception = null,
    ProgramLogTaint Taint = ProgramLogTaint.Unknown,
    bool ContentBearing = false)
{
    /// <summary>Trace entries and content-bearing entries go to the short-retention trace file.</summary>
    public bool IsTraceRouted => Level == ProgramLogLevel.Trace || ContentBearing;
}

/// <summary>
/// Who the work was for or by. A generic actor pair; a host maps its own principal type onto it
/// (for example Cdax.Core's Principal) in its adapter, so this contract names no product.
/// </summary>
public sealed record ProgramLogActor(string Kind, string Id);

/// <summary>An exception captured with its full chain. Built with <see cref="FromException"/>.</summary>
public sealed record ProgramLogErrorInfo(
    string Type,
    string Message,
    string StackTrace,
    string FullText,
    IReadOnlyList<ProgramLogErrorInfo> Inner)
{
    /// <summary>Inner exceptions are captured to this depth; deeper chains are cut off.</summary>
    public const int MaxDepth = 8;

    public static ProgramLogErrorInfo FromException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return Capture(exception, 0);
    }

    private static ProgramLogErrorInfo Capture(Exception exception, int depth)
    {
        var inner = new List<ProgramLogErrorInfo>();
        if (depth < MaxDepth)
        {
            if (exception is AggregateException aggregate)
            {
                foreach (var child in aggregate.InnerExceptions)
                {
                    inner.Add(Capture(child, depth + 1));
                }
            }
            else if (exception.InnerException is { } child)
            {
                inner.Add(Capture(child, depth + 1));
            }
        }

        return new ProgramLogErrorInfo(
            exception.GetType().FullName ?? exception.GetType().Name,
            exception.Message,
            exception.StackTrace ?? string.Empty,
            exception.ToString(),
            inner);
    }
}
