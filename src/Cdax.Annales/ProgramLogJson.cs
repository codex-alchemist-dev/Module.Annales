using System.Buffers;
using System.Globalization;
using System.Text.Json;
using Cdax.Core;

namespace Cdax.Annales;

/// <summary>
/// Writes one entry as one UTF-8 JSON line ending in LF. No reflection, so it is trim and AOT safe.
/// The field names below are the log record contract; changing one is a major version change.
/// </summary>
public static class ProgramLogJson
{
    private const string _timestampFormat = "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'";

    /// <summary>Serialises an entry to one UTF-8 JSON line ending in LF.</summary>
    /// <param name="entry">The entry to serialise. Redact it first when it may contain secrets.</param>
    /// <returns>The line, including its trailing LF.</returns>
    public static ReadOnlyMemory<byte> ToLine(ProgramLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var buffer = new ArrayBufferWriter<byte>(256);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("ts", entry.Timestamp.ToUniversalTime().ToString(_timestampFormat, CultureInfo.InvariantCulture));
            writer.WriteString("level", entry.Level.ToString());
            writer.WriteString("module", entry.ModuleId);
            if (entry.Actor is { } actor)
            {
                WritePrincipal(writer, "actor", actor.Actor);
            }
            else
            {
                writer.WriteNull("actor");
            }

            if (entry.Actor?.OnBehalfOf is { } onBehalfOf)
            {
                // Additive field: written only when present, so a line without it is byte-identical to the pre-Principal format.
                WritePrincipal(writer, "onBehalfOf", onBehalfOf);
            }

            WriteNullableString(writer, "correlationId", entry.CorrelationId);
            WriteNullableString(writer, "traceId", entry.TraceId);
            writer.WriteString("template", entry.Template);
            writer.WriteString("message", entry.Message);

            writer.WriteStartObject("properties");
            if (entry.Properties is not null)
            {
                foreach (var (key, value) in entry.Properties)
                {
                    writer.WriteString(key, value);
                }
            }

            writer.WriteEndObject();

            if (entry.Exception is { } exception)
            {
                writer.WriteStartObject("exception");
                WriteExceptionBody(writer, exception);
                writer.WriteEndObject();
            }
            else
            {
                writer.WriteNull("exception");
            }

            writer.WriteString("taint", entry.Taint.ToString().ToLowerInvariant());
            writer.WriteBoolean("contentBearing", entry.ContentBearing);
            writer.WriteEndObject();
        }

        buffer.GetSpan(1)[0] = (byte)'\n';
        buffer.Advance(1);
        return buffer.WrittenMemory;
    }

    private static void WritePrincipal(Utf8JsonWriter writer, string name, Principal principal)
    {
        writer.WriteStartObject(name);
        writer.WriteString("kind", principal.Kind.ToString().ToLowerInvariant());
        writer.WriteString("id", principal.Id);
        writer.WriteEndObject();
    }

    private static void WriteExceptionBody(Utf8JsonWriter writer, ProgramLogErrorInfo exception)
    {
        writer.WriteString("type", exception.Type);
        writer.WriteString("message", exception.Message);
        writer.WriteString("stack", exception.StackTrace);
        writer.WriteString("fullText", exception.FullText);
        writer.WriteStartArray("inner");
        foreach (var inner in exception.Inner)
        {
            writer.WriteStartObject();
            WriteExceptionBody(writer, inner);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteNullableString(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(name);
        }
        else
        {
            writer.WriteString(name, value);
        }
    }
}
