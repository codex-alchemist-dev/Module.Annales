namespace Cdax.Annales;

/// <summary>
/// Severity of a program log entry, lowest first. <see cref="Attention"/> is the high-visibility tier for
/// signals such as configuration drift; it ranks highest.
/// </summary>
public enum ProgramLogLevel
{
    /// <summary>Fine-grained diagnostic detail. Routed to trace files.</summary>
    Trace = 0,

    /// <summary>Diagnostic detail useful while developing or investigating.</summary>
    Debug = 1,

    /// <summary>Normal operational events.</summary>
    Information = 2,

    /// <summary>Something unexpected that the program recovered from.</summary>
    Warning = 3,

    /// <summary>A failed operation.</summary>
    Error = 4,

    /// <summary>A failure that threatens the program as a whole.</summary>
    Critical = 5,

    /// <summary>A high-visibility signal that needs a person to look, such as drift. Ranks highest.</summary>
    Attention = 6,
}

/// <summary>Whether the content of an entry came from outside (external input taint).</summary>
public enum ProgramLogTaint
{
    /// <summary>The taint of the content is not known.</summary>
    Unknown = 0,

    /// <summary>The content is known to be internal.</summary>
    None = 1,

    /// <summary>The content contains derived or relayed text that came from outside.</summary>
    Soft = 2,

    /// <summary>The content came directly from an untrusted external source.</summary>
    Hard = 3,
}
