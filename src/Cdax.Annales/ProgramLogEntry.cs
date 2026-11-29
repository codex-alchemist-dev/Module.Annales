namespace Cdax.Annales;

/// <summary>
/// One program log record. <see cref="Template"/> is the message template and must never contain
/// interpolated user text; <see cref="Message"/> is the rendered text after redaction.
/// </summary>
/// <param name="Timestamp">When the event happened. Stored and written in UTC.</param>
/// <param name="Level">The severity.</param>
/// <param name="ModuleId">The module or component that logged the entry. Also selects the per-module verbosity and directory.</param>
/// <param name="Template">The message template, with named placeholders and no interpolated user text.</param>
/// <param name="Message">The rendered message.</param>
/// <param name="Actor">Who the work was for or by, when known.</param>
/// <param name="CorrelationId">An identifier that ties related entries together, such as a request or run id.</param>
/// <param name="TraceId">An OpenTelemetry trace id, when one exists.</param>
/// <param name="Properties">Extra named values, written as strings.</param>
/// <param name="Exception">A captured exception chain, when the entry reports one.</param>
/// <param name="Taint">Whether the content came from outside.</param>
/// <param name="ContentBearing">True when the entry carries prompt, response or record text. Routed to trace files.</param>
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
    /// <summary>True when the entry belongs in the short-retention trace file: a Trace entry or a content-bearing one.</summary>
    public bool IsTraceRouted => Level == ProgramLogLevel.Trace || ContentBearing;
}

/// <summary>
/// Who the work was for or by. A generic actor pair; a host maps its own principal type onto it
/// (for example Cdax.Core's Principal) in its adapter, so this contract names no product.
/// </summary>
/// <param name="Kind">The kind of actor, such as user, service, agent or system. Free text chosen by the host.</param>
/// <param name="Id">The actor's identifier within its kind.</param>
public sealed record ProgramLogActor(string Kind, string Id);

/// <summary>An exception captured with its full chain. Built with <see cref="FromException"/>.</summary>
/// <param name="Type">The full name of the exception type.</param>
/// <param name="Message">The exception message.</param>
/// <param name="StackTrace">The stack trace, or an empty string when none exists.</param>
/// <param name="FullText">The exception's full text, as <see cref="Exception.ToString"/> renders it.</param>
/// <param name="Inner">The inner exceptions, including each member of an aggregate, captured to <see cref="MaxDepth"/>.</param>
public sealed record ProgramLogErrorInfo(
    string Type,
    string Message,
    string StackTrace,
    string FullText,
    IReadOnlyList<ProgramLogErrorInfo> Inner)
{
    /// <summary>Inner exceptions are captured to this depth; deeper chains are cut off.</summary>
    public const int MaxDepth = 8;

    /// <summary>Captures an exception and its inner exceptions into a record.</summary>
    /// <param name="exception">The exception to capture.</param>
    /// <returns>The captured record, with inner exceptions cut off at <see cref="MaxDepth"/>.</returns>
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
