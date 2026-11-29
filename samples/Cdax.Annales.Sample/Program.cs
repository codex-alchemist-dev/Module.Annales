using System.Text;
using Cdax.Annales;

var pipeline = new ProgramLogPipeline(
    new LogVerbosityPolicy(ProgramLogLevel.Information),
    new RedactionPipeline(),
    new ConsoleSink());

var wrote = await pipeline.WriteAsync(new ProgramLogEntry(
    DateTimeOffset.UtcNow,
    ProgramLogLevel.Information,
    "sample.worker",
    "Processed {Count} items",
    "Processed 3 items, card 4111 1111 1111 1111 masked"));

return wrote ? 0 : 1;

// Sample consumer (doc 85 P-06): writes entries to the console through a console sink.
internal sealed class ConsoleSink : IProgramLogFileSink
{
    public ValueTask AppendLineAsync(string relativePath, ReadOnlyMemory<byte> line, CancellationToken cancellationToken = default)
    {
        Console.Out.Write($"{relativePath}: {Encoding.UTF8.GetString(line.Span)}");
        return ValueTask.CompletedTask;
    }
}
