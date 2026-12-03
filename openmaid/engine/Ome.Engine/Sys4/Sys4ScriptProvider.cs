using Ome.Engine.Hosting;
using Ome.Engine.Model;

namespace Ome.Engine.Sys4;

/// <summary>Loads root and call-script bytecode through the native loose-first asset-store seam.</summary>
public sealed class Sys4ScriptProvider : IScriptProvider
{
    /// <summary>Default strong-cache estimated AST memory budget (32 MiB). Dead one-shot boot init scripts
    /// (STINIT/EBINIT/TUMES/append inits) are evicted once the budget or entry cap is exceeded and fall back to
    /// <see cref="WeakReference{T}"/> so live frames keep instant zero-reparse hits while dead ASTs become GC-eligible.</summary>
    public const long DefaultCacheBudgetBytes = 32L << 20;

    /// <summary>Default maximum number of strongly pinned scripts in the LRU cache.</summary>
    public const int DefaultMaxCachedScripts = 32;

    private sealed class StrongEntry(long key, Script script, long estimatedBytes)
    {
        public readonly long Key = key;
        public readonly Script Script = script;
        public readonly long EstimatedBytes = estimatedBytes;
        public StrongEntry? Prev;
        public StrongEntry? Next;
    }

    private readonly OpcodeTable _table;
    private readonly IAssetStore _store;
    private readonly long _cacheBudgetBytes;
    private readonly int _maxCachedScripts;
    private readonly object _sync = new();
    private readonly Dictionary<long, StrongEntry> _strongCache = new();
    private readonly Dictionary<long, WeakReference<Script>> _weakCache = new();
    private StrongEntry? _lruHead; // oldest (evict first)
    private StrongEntry? _lruTail; // newest (MRU)
    private long _strongEstimatedBytes;

    public Sys4AssetCatalog Catalog { get; }
    public IReadOnlyList<string> ScriptNames => Catalog.ScriptNames;
    public IReadOnlyList<int> MountedAppendSelectors => Catalog.AppendPacks.Keys.ToArray();

    /// <summary>Number of scripts currently strongly pinned in the bounded LRU cache.</summary>
    public int StrongCachedScriptCount { get { lock (_sync) return _strongCache.Count; } }

    /// <summary>Estimated managed AST bytes currently strongly pinned in the bounded LRU cache.</summary>
    public long StrongCachedEstimatedBytes { get { lock (_sync) return _strongEstimatedBytes; } }

    public Sys4ScriptProvider(OpcodeTable table, Sys4AssetCatalog catalog, IAssetStore store)
        : this(table, catalog, store, DefaultCacheBudgetBytes, DefaultMaxCachedScripts) { }

    public Sys4ScriptProvider(OpcodeTable table, Sys4AssetCatalog catalog, IAssetStore store,
                              long cacheBudgetBytes, int maxCachedScripts = DefaultMaxCachedScripts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cacheBudgetBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCachedScripts);
        _table = table;
        Catalog = catalog;
        _store = store;
        _cacheBudgetBytes = cacheBudgetBytes;
        _maxCachedScripts = maxCachedScripts;
    }

    public static Sys4ScriptProvider Load(OpcodeTable table)
    {
        var catalog = Sys4AssetCatalog.Load(Paths.Sys4Ini);
        return new Sys4ScriptProvider(table, catalog,
            new Sys4AssetStore(catalog, Paths.GameDir, Paths.GameDir));
    }

    private Action? _onMemoryPressure;

    /// <summary>Registers a memory-pressure recovery handler invoked once before retrying an OOM script parse.</summary>
    public void SetMemoryPressureHandler(Action? handler) => _onMemoryPressure = handler;

    /// <summary>Drops all strongly pinned scripts from the LRU cache; active references stay reachable via the weak table.</summary>
    public void ClearCache()
    {
        lock (_sync)
        {
            _strongCache.Clear();
            _lruHead = null;
            _lruTail = null;
            _strongEstimatedBytes = 0;
        }
    }

    /// <summary>The script a packed id names. A failure is not kept: the loader's 再試行 asks again.</summary>
    public Script? GetById(long id)
    {
        var entry = Catalog.ResolvePacked(id);
        if (entry is not { IsPlaceholder: false }
            || !entry.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase))
            return null;
        return GetOrLoad(entry);
    }

    /// <summary>What asset_open_indexed_entry@0x44f390 says for an id <see cref="GetById"/> found nothing for
    /// (<see cref="Sys4AssetCatalog.OpenFailure"/>). Null too for a record that opens but is not a script: it fails the
    /// loader's header check, whose message goes through the host.</summary>
    public AgeBoxMessage? LoadFailure(long id) => Catalog.OpenFailure(id);

    public string? EntryName(long id) => Catalog.ResolvePacked(id)?.Name;

    public Script? GetByName(string name)
    {
        var entry = Catalog.ResolveName(name);
        if (entry is not { IsPlaceholder: false }
            || !entry.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase))
            return null;
        return GetOrLoad(entry);
    }

    /// <summary><see cref="GetByName"/>, then the mounted append catalogs' records by their <c>$n$</c> names, each the
    /// script <see cref="GetById"/> gives for its packed id.</summary>
    public Script? GetByMountedName(string name)
        => GetByName(name) ?? (Catalog.ResolveMountedName(name) is { IsPlaceholder: false } entry
                               && entry.Name.EndsWith(".BIN", StringComparison.OrdinalIgnoreCase)
                                   ? GetById(entry.PackedId) : null);

    public Script RequireByName(string name)
        => GetByName(name) ?? throw new FileNotFoundException($"script is not in SYS4INI: {name}", name);

    private Script GetOrLoad(AssetEntry entry)
    {
        long key = unchecked((uint)entry.PackedId);
        lock (_sync)
        {
            if (TryGetLocked(key, out Script? cached))
                return cached!;
        }

        Script parsed = Parse(entry);
        long estimatedBytes = EstimateAstBytes(parsed);

        lock (_sync)
        {
            if (TryGetLocked(key, out Script? raced))
                return raced!;

            _weakCache[key] = new WeakReference<Script>(parsed);
            InsertStrongLocked(key, parsed, estimatedBytes);
            PruneWeakCacheLocked();
            return parsed;
        }
    }

    private bool TryGetLocked(long key, out Script? script)
    {
        if (_strongCache.TryGetValue(key, out StrongEntry? entry))
        {
            MoveToTailLocked(entry);
            script = entry.Script;
            return true;
        }
        if (_weakCache.TryGetValue(key, out WeakReference<Script>? weak))
        {
            if (weak.TryGetTarget(out Script? alive))
            {
                // Live script still referenced by an active frame / callback / preload slot: promote back if it fits.
                InsertStrongLocked(key, alive, EstimateAstBytes(alive));
                script = alive;
                return true;
            }
            _weakCache.Remove(key);
        }
        script = null;
        return false;
    }

    private void InsertStrongLocked(long key, Script script, long estimatedBytes)
    {
        if (_maxCachedScripts <= 0 || _cacheBudgetBytes <= 0 || estimatedBytes > _cacheBudgetBytes)
            return;

        if (_strongCache.TryGetValue(key, out StrongEntry? existing))
        {
            MoveToTailLocked(existing);
            return;
        }

        var created = new StrongEntry(key, script, estimatedBytes);
        _strongCache[key] = created;
        AppendTailLocked(created);
        _strongEstimatedBytes += estimatedBytes;

        while ((_strongCache.Count > _maxCachedScripts || _strongEstimatedBytes > _cacheBudgetBytes)
               && _lruHead is { } oldest && !ReferenceEquals(oldest, created))
        {
            UnlinkLocked(oldest);
            _strongCache.Remove(oldest.Key);
            _strongEstimatedBytes -= oldest.EstimatedBytes;
        }
    }

    private void PruneWeakCacheLocked()
    {
        int threshold = Math.Max(_maxCachedScripts * 4, 128);
        if (_weakCache.Count <= threshold) return;
        List<long>? dead = null;
        foreach (var pair in _weakCache)
        {
            if (!_strongCache.ContainsKey(pair.Key) && !pair.Value.TryGetTarget(out _))
                (dead ??= new List<long>()).Add(pair.Key);
        }
        if (dead != null)
            foreach (long deadKey in dead)
                _weakCache.Remove(deadKey);
    }

    private void AppendTailLocked(StrongEntry entry)
    {
        entry.Prev = _lruTail;
        entry.Next = null;
        if (_lruTail != null) _lruTail.Next = entry;
        else _lruHead = entry;
        _lruTail = entry;
    }

    private void UnlinkLocked(StrongEntry entry)
    {
        StrongEntry? prev = entry.Prev;
        StrongEntry? next = entry.Next;
        if (prev != null) prev.Next = next;
        else _lruHead = next;
        if (next != null) next.Prev = prev;
        else _lruTail = prev;
        entry.Prev = null;
        entry.Next = null;
    }

    private void MoveToTailLocked(StrongEntry entry)
    {
        if (ReferenceEquals(entry, _lruTail)) return;
        UnlinkLocked(entry);
        AppendTailLocked(entry);
    }

    internal static long EstimateAstBytes(Script script)
    {
        long bytes = 256;
        bytes += (long)script.BodyDwordArray.Length * 4L;
        Instruction[] instructions = script.InstructionArray;
        bytes += (long)instructions.Length * 112L;
        long operands = 0;
        for (int i = 0; i < instructions.Length; i++)
            operands += instructions[i].ArgArray.Length;
        bytes += operands * 16L;
        bytes += ((long)script.ReadMessageOffsets.Count
                  + script.ScriptCallOffsets.Count
                  + script.LocalCallOffsets.Count) * 4L;
        bytes += (long)script.IndexByOffset.Count * 16L;
        foreach (string s in script.Strings.Values)
            bytes += 48L + (long)s.Length * 2L;
        return bytes;
    }

    private Script Parse(AssetEntry entry)
    {
        try
        {
            return Sys4Loader.Parse(_store.ReadAll(entry), _table, entry.Name, unchecked((uint)entry.PackedId));
        }
        catch (OutOfMemoryException)
        {
            ClearCache();
            _onMemoryPressure?.Invoke();
            return Sys4Loader.Parse(_store.ReadAll(entry), _table, entry.Name, unchecked((uint)entry.PackedId));
        }
    }
}
