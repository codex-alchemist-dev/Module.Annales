# Module.Annales

Program logging contract for .NET 11: structured log records, verbosity tiers, UTC day rotation,
redaction and retention planning. Extracted from the Bazaar design (doc 81 section 6, doc 85).

Contracts and pure logic only. No third-party packages. Providers (disk, console, OpenTelemetry,
live tail) are separate packages and are not in this repository.

## What is in the box

- `ProgramLogEntry`, `ProgramLogLevel` (Trace to Attention), `ProgramLogActor`, `ProgramLogErrorInfo`: the record contract.
- `ProgramLogJson`: one UTF-8 JSON line per entry, LF terminated, no reflection.
- `LogVerbosityPolicy`: global minimum level with per-module overrides.
- `LogLayout`: file planning (`global/` and `module/<slug>/`, UTC days, `.trace.jsonl` for Trace and content-bearing entries), slug filter, file parsing.
- `RedactionPipeline`: mandatory digit-run rule (13 to 19 digits) that cannot be removed, plus host rules.
- `RetentionPolicy` and `RetentionPlanner`: per-class windows with a one-day floor.
- `ProgramLogPipeline`: verbosity, redaction, planning, then one line per target via `IProgramLogFileSink`.

## Build and test

```
dotnet format Annales.slnx --verify-no-changes
dotnet build Annales.slnx -c Release
dotnet test tests/Cdax.Annales.Tests/Cdax.Annales.Tests.csproj -c Release --no-build
dotnet run --project samples/Cdax.Annales.Sample/Cdax.Annales.Sample.csproj -c Release --no-build
```

The sample consumer uses only the library's public surface and no Bazaar code.

## Open points

- The record field names and layout are the contract as written in doc 81 section 6, which is PROPOSED in Bazaar. Changing a field name is a major version change.
- Attention ranks highest. Doc 81 does not say whether it bypasses verbosity; this library does not special-case it.
- Principal mapping (Cdax.Core `Principal`) belongs to an adapter package, so this library names no product.
- Tail fan-out, verbosity leases, and the never-committed guard are not in this first cut.
- The `IProgramLogFileSink` contract is the only seam a provider needs; provider packages live elsewhere.

Licence: AGPL-3.0-only (see LICENSE).
