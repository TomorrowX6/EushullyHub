namespace Ome.Engine.Model;

/// <summary>
/// A cache bounded by the bytes its entries hold. <see cref="Trim"/> drops the least recently used entries until the
/// cache is within its budget, except those used since the last <see cref="BeginFrame"/>: a renderer that calls it
/// once per frame never loses what the frame it is drawing uses, and the cache may exceed its budget for that frame.
/// Without a frame, every entry may go. Not thread-safe: each cache belongs to one thread.
/// </summary>
public sealed class ByteBudgetCache<TKey, TValue> where TKey : notnull
{
    private sealed class Entry(TKey key, TValue value, long bytes, long lastUse)
    {
        public readonly TKey Key = key;
        public TValue Value = value;
        public long Bytes = bytes;
        public long LastUse = lastUse;
        public Entry? Prev;
        public Entry? Next;
    }

    private readonly Dictionary<TKey, Entry> _entries = new();
    private readonly Action<TKey, TValue>? _dropped;
    // Intrusive doubly-linked list kept in strict ascending LastUse order: _head is LRU (oldest), _tail is MRU (newest).
    private Entry? _head;
    private Entry? _tail;
    private long _clock;
    private long _frameStart = long.MaxValue;

    /// <param name="budgetBytes">The bytes <see cref="Trim"/> brings the cache back to.</param>
    /// <param name="dropped">Called for each entry the cache drops (trimmed, removed or cleared), to release what it
    /// holds outside the managed heap.</param>
    public ByteBudgetCache(long budgetBytes, Action<TKey, TValue>? dropped = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(budgetBytes);
        BudgetBytes = budgetBytes;
        _dropped = dropped;
    }

    public long BudgetBytes { get; }

    /// <summary>The bytes the entries hold, as each was set.</summary>
    public long Bytes { get; private set; }

    public int Count => _entries.Count;

    /// <summary>The entries <see cref="Trim"/> has dropped since the cache was made.</summary>
    public long Trimmed { get; private set; }

    /// <summary>Marks the start of a frame: the entries used from now on are the frame's, which <see cref="Trim"/>
    /// keeps.</summary>
    public void BeginFrame() => _frameStart = _clock + 1;

    /// <summary>Marks the end of a frame so subsequent <see cref="Trim"/> calls outside a frame may evict entries
    /// added or touched since the last <see cref="BeginFrame"/>.</summary>
    public void EndFrame() => _frameStart = long.MaxValue;

    /// <summary>The entry under <paramref name="key"/>, which now counts as just used.</summary>
    public bool TryGet(TKey key, out TValue value)
    {
        if (_entries.TryGetValue(key, out Entry? entry))
        {
            entry.LastUse = ++_clock;
            MoveToTail(entry);
            value = entry.Value;
            return true;
        }
        value = default!;
        return false;
    }

    /// <summary>Adds the entry, or replaces the one under <paramref name="key"/> without calling the drop callback
    /// for it (the caller made the new value from the old one, or released the old one itself).</summary>
    public void Set(TKey key, TValue value, long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        if (_entries.TryGetValue(key, out Entry? entry))
        {
            Bytes += bytes - entry.Bytes;
            entry.Value = value;
            entry.Bytes = bytes;
            entry.LastUse = ++_clock;
            MoveToTail(entry);
            return;
        }
        var created = new Entry(key, value, bytes, ++_clock);
        _entries[key] = created;
        AppendTail(created);
        Bytes += bytes;
    }

    public void Remove(TKey key)
    {
        if (_entries.Remove(key, out Entry? entry))
        {
            Unlink(entry);
            Drop(entry);
        }
    }

    /// <summary>Removes every entry whose key matches.</summary>
    public void RemoveWhere(Func<TKey, bool> match)
    {
        if (_entries.Count == 0) return;
        Entry? dropHead = null;
        Entry? dropTail = null;
        for (Entry? node = _head; node != null;)
        {
            Entry? next = node.Next;
            if (match(node.Key))
            {
                Unlink(node);
                _entries.Remove(node.Key);
                Bytes -= node.Bytes;
                if (_dropped != null)
                {
                    if (dropTail == null) dropHead = dropTail = node;
                    else
                    {
                        dropTail.Next = node;
                        dropTail = node;
                    }
                    node.Next = null;
                }
            }
            node = next;
        }
        for (Entry? node = dropHead; node != null;)
        {
            Entry? next = node.Next;
            node.Next = null;
            _dropped!(node.Key, node.Value);
            node = next;
        }
    }

    public void Clear()
    {
        if (_entries.Count == 0) return;
        Entry? dropHead = _dropped != null ? _head : null;
        _entries.Clear();
        _head = null;
        _tail = null;
        Bytes = 0;
        for (Entry? node = dropHead; node != null;)
        {
            Entry? next = node.Next;
            node.Prev = null;
            node.Next = null;
            _dropped!(node.Key, node.Value);
            node = next;
        }
    }

    /// <summary>Drops the least recently used entries, outside the current frame, until the cache holds no more than
    /// its budget.</summary>
    public void Trim()
    {
        while (Bytes > BudgetBytes && _head is { } oldest && oldest.LastUse < _frameStart)
        {
            Unlink(oldest);
            _entries.Remove(oldest.Key);
            Drop(oldest);
            Trimmed++;
        }
    }

    private void AppendTail(Entry entry)
    {
        entry.Prev = _tail;
        entry.Next = null;
        if (_tail != null) _tail.Next = entry;
        else _head = entry;
        _tail = entry;
    }

    private void Unlink(Entry entry)
    {
        Entry? prev = entry.Prev;
        Entry? next = entry.Next;
        if (prev != null) prev.Next = next;
        else _head = next;
        if (next != null) next.Prev = prev;
        else _tail = prev;
        entry.Prev = null;
        entry.Next = null;
    }

    private void MoveToTail(Entry entry)
    {
        if (ReferenceEquals(entry, _tail)) return;
        Unlink(entry);
        AppendTail(entry);
    }

    private void Drop(Entry entry)
    {
        Bytes -= entry.Bytes;
        _dropped?.Invoke(entry.Key, entry.Value);
    }
}
