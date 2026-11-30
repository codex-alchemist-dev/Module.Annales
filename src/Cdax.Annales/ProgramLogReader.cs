using System.Globalization;
using System.Text.Json;
using Cdax.Core;

namespace Cdax.Annales;

/// <summary>
/// Reads one JSON line written by <see cref="ProgramLogJson"/> back into a <see cref="ProgramLogEntry"/>.
/// Unknown properties are ignored, so a newer writer can add fields without breaking this reader.
/// A null <c>properties</c> object is read back as an empty dictionary. Compatibility: lines written before actors were
/// <see cref="Principal"/>s may carry a free-text actor kind (or an id a principal cannot hold); such an actor is read back as
/// null so the line still parses, and its text stays in the file.
/// </summary>
public static class ProgramLogReader
{
    private const int _maxExceptionDepth = 64;

    /// <summary>Parses one log line. Returns false instead of throwing when the line is not a valid log record.</summary>
    /// <param name="line">One UTF-8 JSON object, with or without its trailing newline.</param>
    /// <param name="entry">The parsed entry when the method returns true; otherwise null.</param>
    /// <returns>True when the line parsed as a log record.</returns>
    public static bool TryReadLine(ReadOnlySpan<byte> line, out ProgramLogEntry? entry)
    {
        entry = null;
        try
        {
            using var document = JsonDocument.Parse(line.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!TryString(root, "ts", out var ts)
                || !DateTimeOffset.TryParse(ts, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp)
                || !TryString(root, "level", out var levelText)
                || !Enum.TryParse<ProgramLogLevel>(levelText, ignoreCase: false, out var level)
                || !TryString(root, "module", out var module)
                || !TryString(root, "template", out var template)
                || !TryString(root, "message", out var message)
                || !TryString(root, "taint", out var taintText)
                || !Enum.TryParse<ProgramLogTaint>(taintText, ignoreCase: true, out var taint)
                || !TryProperty(root, "contentBearing", out var contentBearing)
                || contentBearing.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !TryActor(root, out var actor)
                || !TryProperty(root, "properties", out var properties)
                || properties.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null)
                || !TryException(root, out var exception))
            {
                return false;
            }

            entry = new ProgramLogEntry(
                timestamp,
                level,
                module,
                template,
                message,
                actor,
                OptionalString(root, "correlationId"),
                OptionalString(root, "traceId"),
                ReadProperties(properties),
                exception,
                taint,
                contentBearing.GetBoolean());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryProperty(JsonElement element, string name, out JsonElement value) =>
        element.TryGetProperty(name, out value);

    private static bool TryString(JsonElement element, string name, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(name, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString() ?? string.Empty;
        return true;
    }

    private static string? OptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool TryActor(JsonElement root, out PrincipalAction? actor)
    {
        actor = null;
        if (!root.TryGetProperty("actor", out var element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        // A malformed actor object is a bad line; a well-formed one the Principal model cannot hold (legacy free-text kind) is dropped.
        if (!TryString(element, "kind", out var kind) || !TryString(element, "id", out var id))
        {
            return false;
        }

        if (!Principal.TryParse(kind + ":" + id, out var principal))
        {
            return true;
        }

        Principal? onBehalfOf = null;
        if (root.TryGetProperty("onBehalfOf", out var behalf) && behalf.ValueKind == JsonValueKind.Object
            && TryString(behalf, "kind", out var behalfKind) && TryString(behalf, "id", out var behalfId)
            && Principal.TryParse(behalfKind + ":" + behalfId, out var parsedBehalf))
        {
            onBehalfOf = parsedBehalf;
        }

        actor = new PrincipalAction(principal, onBehalfOf);
        return true;
    }

    private static bool TryException(JsonElement root, out ProgramLogErrorInfo? exception)
    {
        exception = null;
        if (!root.TryGetProperty("exception", out var element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        exception = ReadException(element, 0);
        return exception is not null;
    }

    private static ProgramLogErrorInfo? ReadException(JsonElement element, int depth)
    {
        if (depth > _maxExceptionDepth
            || element.ValueKind != JsonValueKind.Object
            || !TryString(element, "type", out var type)
            || !TryString(element, "message", out var message)
            || !TryString(element, "stack", out var stack)
            || !TryString(element, "fullText", out var fullText)
            || !element.TryGetProperty("inner", out var innerElement)
            || innerElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var inner = new List<ProgramLogErrorInfo>();
        foreach (var child in innerElement.EnumerateArray())
        {
            var parsed = ReadException(child, depth + 1);
            if (parsed is null)
            {
                return null;
            }

            inner.Add(parsed);
        }

        return new ProgramLogErrorInfo(type, message, stack, fullText, inner);
    }

    private static Dictionary<string, string>? ReadProperties(JsonElement properties)
    {
        if (properties.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>();
        }

        var result = new Dictionary<string, string>();
        foreach (var property in properties.EnumerateObject())
        {
            result[property.Name] = property.Value.GetString() ?? string.Empty;
        }

        return result;
    }
}
