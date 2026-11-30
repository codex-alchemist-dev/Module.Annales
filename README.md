# Module.Annales

Program logging contract for .NET: structured log records, verbosity tiers, UTC day rotation,
redaction, retention planning, a live tail buffer and a line reader.

Namespace `Cdax.Annales`. Targets `net10.0` (LTS) and `net11.0` (current stable). AOT-compatible.
No package dependencies. The only project dependency is `Cdax.Core` (for `Principal` and `PrincipalAction`), vendored as the `external/Cdax.Core` submodule (clone with `--recurse-submodules`); a host that mounts this repo sets `CdaxCorePath` so one Cdax.Core is used. No reference to any host product.

Providers (disk writers, console, OpenTelemetry, network tail) are separate packages. This library
defines the seam they implement, `IProgramLogFileSink`, and nothing more.

## What is in the box

| Type | Purpose |
| --- | --- |
| `ProgramLogEntry`, `ProgramLogLevel`, `ProgramLogTaint`, `ProgramLogErrorInfo` | The record contract. |
| `ProgramLogJson` | One UTF-8 JSON line per entry, LF terminated, written without reflection. |
| `ProgramLogReader` | Reads a line back into an entry. Returns `false` for anything that is not a record. |
| `LogVerbosityPolicy` | Global minimum level with per-module overrides. |
| `LogLayout` | File planning and parsing: `global/` and `module/<slug>/`, UTC days, `.trace.jsonl` for Trace and content-bearing entries. |
| `RedactionPipeline`, `IRedactionRule`, `DigitRunRedactionRule` | Mandatory card-number rule plus your own rules. |
| `RetentionPolicy`, `RetentionPlanner` | Per-class windows, counting today as day one, with a one-day floor. |
| `ProgramLogPipeline`, `IProgramLogFileSink` | Verbosity, then redaction, then planning, then one line per target. |
| `ProgramLogTail` | Bounded in-memory ring for live tail, with sequence numbers and a dropped count. |

## Usage

### Write an entry through the pipeline

```csharp
using Cdax.Annales;

var pipeline = new ProgramLogPipeline(
    new LogVerbosityPolicy(ProgramLogLevel.Information),
    new RedactionPipeline(),
    new MySink());   // your IProgramLogFileSink

await pipeline.WriteAsync(new ProgramLogEntry(
    DateTimeOffset.UtcNow,
    ProgramLogLevel.Information,
    "billing.worker",
    "Charged {Count} invoices",
    "Charged 3 invoices, card 4111 1111 1111 1111 masked"));
// The card number is written as [redacted:number]. The line goes to
// global/<day>.jsonl and module/billing.worker/<day>.jsonl.
```

`WriteAsync` returns `false` when the verbosity policy drops the entry.

### Implement a sink

```csharp
internal sealed class ConsoleSink : IProgramLogFileSink
{
    public ValueTask AppendLineAsync(string relativePath, ReadOnlyMemory<byte> line, CancellationToken cancellationToken = default)
    {
        Console.Out.Write($"{relativePath}: {Encoding.UTF8.GetString(line.Span)}");
        return ValueTask.CompletedTask;
    }
}
```

The path is relative to the log root and always uses forward slashes. A file is append-only; rotation means a new file name.

### Verbosity with module overrides

```csharp
var policy = new LogVerbosityPolicy(ProgramLogLevel.Information, new Dictionary<string, ProgramLogLevel>
{
    ["billing.worker"] = ProgramLogLevel.Debug,   // this module logs from Debug up
});
bool wanted = policy.IsEnabled(ProgramLogLevel.Debug, "billing.worker");   // true
bool quiet = policy.IsEnabled(ProgramLogLevel.Debug, "web.frontend");      // false
```

### Redaction

```csharp
var redaction = new RedactionPipeline(new[] { new MyTokenRule() });
// The digit-run rule always runs first. Extra rules run in the order given.
```

Redaction applies to the message, the properties and the exception text.

### File layout and parsing

```csharp
var paths = LogLayout.Plan(entry);            // two relative paths: global and module
var slug = LogLayout.Slug("../etc");          // "etc": unsafe characters removed, leading dots stripped

if (LogLayout.TryParse("module/billing.worker/2026-11-19.trace.jsonl", out var file))
{
    Console.WriteLine($"{file!.Day} trace={file.IsTrace}");
}
```

### Retention

```csharp
var policy = new RetentionPolicy(defaultDays: 30, traceDays: 3);
var due = RetentionPlanner.Plan(existingRelativePaths, DateOnly.FromDateTime(DateTime.UtcNow), policy);
// due lists the relative paths to delete. Nothing is deleted here; your sink or host does that.
```

### Live tail

```csharp
var tail = new ProgramLogTail(capacity: 500);
tail.Append(entry);                           // returns the sequence number

long cursor = 0;
foreach (var item in tail.ReadAfter(cursor, maxCount: 100))
{
    cursor = item.Sequence;
    Render(item.Entry);
}

if (tail.DroppedCount > 0)
{
    // Older entries were overwritten before this reader caught up.
}
```

### Reading a line back

```csharp
if (ProgramLogReader.TryReadLine(lineBytes, out var entry))
{
    Console.WriteLine(entry!.Message);
}
```

Unknown fields are ignored, so a newer writer can add fields without breaking this reader.

## Contract

- The field names written by `ProgramLogJson` are the record contract. Changing one is a major version change.
- `actor` is a `PrincipalAction` (`Cdax.Core`): `{"kind":"user","id":"..."}` with the principal's lowercase kind, plus an `onBehalfOf` object of the same shape that is written only when the actor acted for someone else. Lines without it are byte-identical to the earlier format.
- Compatibility reader: lines written when the actor kind was free text may carry a kind that is not agent, user, service or system (or an id a principal cannot hold). `ProgramLogReader` still returns the entry, with `Actor` null; the original text stays in the file.
- `ts` is UTC with microsecond precision. `contentBearing` and `taint` are always present.
- Attention is the highest level. This library does not special-case it, so it passes through the verbosity policy like any other level.

## Build and test

```
dotnet format Annales.slnx --verify-no-changes
dotnet build Annales.slnx -c Release
dotnet run --project tests/Cdax.Annales.Tests -c Release --no-build -f net11.0
dotnet run --project samples/Cdax.Annales.Sample -c Release --no-build -f net11.0
```

Use `-f net10.0` for the LTS leg. Test projects use xUnit v3 on Microsoft Testing Platform, so they run as executables.

## Licence

AGPL-3.0-only. See [LICENSE](LICENSE).
