namespace Cdax.Annales;

/// <summary>An entry held by a <see cref="ProgramLogTail"/>, with the sequence number a reader resumes from.</summary>
/// <param name="Sequence">The position of the entry in the tail, starting at 1 and never reused.</param>
/// <param name="Entry">The entry as it was appended.</param>
public sealed record ProgramLogTailItem(long Sequence, ProgramLogEntry Entry);

/// <summary>
/// A bounded, thread-safe ring of recent entries for live tail. A reader keeps the last sequence it saw and
/// asks for what came after it with <see cref="ReadAfter"/>. Once the ring is full, the oldest entries are
/// overwritten and <see cref="DroppedCount"/> rises; a reader that fell behind sees the gap as a jump in sequence.
/// </summary>
public sealed class ProgramLogTail
{
    private readonly ProgramLogTailItem?[] _items;
    private readonly object _gate = new();
    private long _nextSequence = 1;
    private long _dropped;

    /// <summary>Creates a tail that keeps the most recent <paramref name="capacity"/> entries.</summary>
    /// <param name="capacity">The number of entries retained. Must be at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 1.</exception>
    public ProgramLogTail(int capacity)
    {
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be at least 1.");
        }

        _items = new ProgramLogTailItem?[capacity];
    }

    /// <summary>The number of entries retained.</summary>
    public int Capacity => _items.Length;

    /// <summary>The number of entries overwritten since the tail was created.</summary>
    public long DroppedCount
    {
        get
        {
            lock (_gate)
            {
                return _dropped;
            }
        }
    }

    /// <summary>The sequence of the newest entry, or 0 when nothing has been appended.</summary>
    public long LatestSequence
    {
        get
        {
            lock (_gate)
            {
                return _nextSequence - 1;
            }
        }
    }

    /// <summary>Appends an entry and returns its sequence number.</summary>
    /// <param name="entry">The entry to retain. Callers normally append after verbosity and redaction.</param>
    /// <returns>The sequence number assigned to <paramref name="entry"/>.</returns>
    public long Append(ProgramLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            var sequence = _nextSequence++;
            var slot = (int)((sequence - 1) % _items.Length);
            if (_items[slot] is not null)
            {
                _dropped++;
            }

            _items[slot] = new ProgramLogTailItem(sequence, entry);
            return sequence;
        }
    }

    /// <summary>
    /// Returns up to <paramref name="maxCount"/> retained entries with a sequence greater than
    /// <paramref name="afterSequence"/>, oldest first. Pass 0 to start from the oldest retained entry.
    /// </summary>
    /// <param name="afterSequence">The last sequence the reader has seen.</param>
    /// <param name="maxCount">The most entries to return. Must be at least 1.</param>
    /// <returns>The matching entries; empty when the reader is caught up.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxCount"/> is less than 1.</exception>
    public IReadOnlyList<ProgramLogTailItem> ReadAfter(long afterSequence, int maxCount)
    {
        if (maxCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCount), maxCount, "Count must be at least 1.");
        }

        lock (_gate)
        {
            var oldestRetained = Math.Max(1, _nextSequence - _items.Length);
            var start = Math.Max(afterSequence + 1, oldestRetained);
            var result = new List<ProgramLogTailItem>();
            for (var sequence = start; sequence < _nextSequence && result.Count < maxCount; sequence++)
            {
                result.Add(_items[(sequence - 1) % _items.Length]!);
            }

            return result;
        }
    }
}
