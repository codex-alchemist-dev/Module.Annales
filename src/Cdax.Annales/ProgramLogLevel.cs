namespace Cdax.Annales;

/// <summary>
/// Severity of a program log entry, lowest first. <see cref="Attention"/> is the
/// high-visibility tier for signals such as configuration drift; it ranks highest.
/// </summary>
public enum ProgramLogLevel
{
    Trace = 0,
    Debug = 1,
    Information = 2,
    Warning = 3,
    Error = 4,
    Critical = 5,
    Attention = 6,
}

/// <summary>Whether the content of an entry came from outside (external input taint, doc 15 in Bazaar).</summary>
public enum ProgramLogTaint
{
    Unknown = 0,
    None = 1,
    Soft = 2,
    Hard = 3,
}
