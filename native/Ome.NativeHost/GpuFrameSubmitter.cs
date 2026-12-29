using System.Collections.Concurrent;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Threading;
using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Natives;

namespace Ome.NativeHost;

/// <summary>
/// Lowers OpenMaidEngine's <see cref="FrameDescription"/> directly into batched GPU draw commands
/// (<see cref="OmeGpuFrame"/>) for the native OpenGL ES 3.0 / OpenGL 3.3 Core backend.
/// Mirrors <c>ReferenceRenderer</c> and <c>GpuRetainedRenderer</c> semantics pixel-accurately:
/// integer-translation nearest vs. affine bilinear sampling, multiply and LERP tinting,
/// color-key baking via pooled staging memory, 0/1/2-texture polygons, and full GPU screen transitions.
/// Implements <see cref="IGpuStaticTextureIndex"/> so the engine thread can skip CPU RGBA decoding for
/// immutable catalog textures already resident in GPU VRAM.
/// </summary>
internal sealed unsafe class GpuFrameSubmitter : IDisposable, IGpuStaticTextureIndex
{
    // Matches GPU_MAX_QUADS_PER_DRAW in gpu_gl.c (4096 quads * 4 verts = 16384 <= uint16 max).
    private const uint MaxQuadsPerCmd = 4096;
    // Cap retained single-buffer color-key staging memory (covers large scrolling HD map textures up to 16 MiB
    // without pinning power-of-two buckets in ArrayPool<byte>.Shared on the render thread).
    private const int MaxRetainedColorKeyScratchBytes = 16 * 1024 * 1024;
    private const int ColorKeyScratchGranularity = 256 * 1024;
    // Floor for dynamic VRAM budget shrinking on GL_OUT_OF_MEMORY recovery.
    private const long MinDynamicTextureBudgetBytes = 32L << 20;

    private readonly record struct GpuTexKey(int AssetId, long ColorKey, long DynamicKey, bool IsDynamic);

    private sealed class GpuTextureCache
    {
        private sealed class Entry(GpuTexKey key, CachedGpuTex value, long bytes, long lastUse)
        {
            public readonly GpuTexKey Key = key;
            public CachedGpuTex Value = value;
            public long Bytes = bytes;
            public long LastUse = lastUse;
            public Entry? Prev;
            public Entry? Next;
        }

        private readonly Dictionary<GpuTexKey, Entry> _entries = new();
        private readonly Action<GpuTexKey, CachedGpuTex> _dropped;
        private Entry? _head;
        private Entry? _tail;
        private long _clock;
        private long _frameStart = long.MaxValue;

        public GpuTextureCache(long budgetBytes, Action<GpuTexKey, CachedGpuTex> dropped)
        {
            BudgetBytes = Math.Max(0, budgetBytes);
            _dropped = dropped;
        }

        public long BudgetBytes { get; set; }
        public long Bytes { get; private set; }
        public int Count => _entries.Count;

        public void BeginFrame() => _frameStart = _clock + 1;

        public bool TryGet(GpuTexKey key, out CachedGpuTex value)
        {
            if (_entries.TryGetValue(key, out Entry? entry))
            {
                entry.LastUse = ++_clock;
                MoveToTail(entry);
                value = entry.Value;
                return true;
            }
            value = null!;
            return false;
        }

        public void Set(GpuTexKey key, CachedGpuTex value, long bytes)
        {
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

        public void Remove(GpuTexKey key)
        {
            if (_entries.Remove(key, out Entry? entry))
            {
                Unlink(entry);
                Drop(entry);
            }
        }

        public void RemoveWhere(Func<GpuTexKey, bool> match)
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
                    if (dropTail == null) dropHead = dropTail = node;
                    else
                    {
                        dropTail.Next = node;
                        dropTail = node;
                    }
                    node.Next = null;
                }
                node = next;
            }
            for (Entry? node = dropHead; node != null;)
            {
                Entry? next = node.Next;
                node.Next = null;
                _dropped(node.Key, node.Value);
                node = next;
            }
        }

        public void Clear()
        {
            if (_entries.Count == 0) return;
            Entry? dropHead = _head;
            _entries.Clear();
            _head = null;
            _tail = null;
            Bytes = 0;
            for (Entry? node = dropHead; node != null;)
            {
                Entry? next = node.Next;
                node.Prev = null;
                node.Next = null;
                _dropped(node.Key, node.Value);
                node = next;
            }
        }

        public void Trim()
        {
            while (Bytes > BudgetBytes && _head is { } oldest && oldest.LastUse < _frameStart)
            {
                Unlink(oldest);
                _entries.Remove(oldest.Key);
                Drop(oldest);
            }
        }

        public long EvictLruBytes(long targetFreeBytes)
        {
            long freed = 0;
            while (freed < targetFreeBytes && _head is { } oldest && oldest.LastUse < _frameStart)
            {
                Unlink(oldest);
                _entries.Remove(oldest.Key);
                freed += oldest.Bytes;
                Drop(oldest);
            }
            return freed;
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
            _dropped(entry.Key, entry.Value);
        }
    }

    private sealed class CachedGpuTex
    {
        public ulong TexId;
        public int Width;
        public int Height;
        public bool IsFullyOpaque;
        public WeakReference<byte[]> SourcePixels = null!;

        public bool IsFrom(byte[] pixels)
            => SourcePixels.TryGetTarget(out byte[]? src) && ReferenceEquals(src, pixels);
    }

    private readonly OmeHostCallbacks _cbs;
    private readonly Action? _onMemoryPressure;
    private readonly long _initialBudgetBytes;
    private readonly GpuTextureCache _textures;
    private readonly ConcurrentDictionary<(int AssetId, long ColorKey), (int Width, int Height)> _residentStaticTextures = new();
    private readonly ConcurrentQueue<int> _releasedDynamicSlots = new();
    private readonly HashSet<long> _pendingReleasedSlots = new();
    private ulong _nextTexId = 1;
    private volatile bool _disposed;
    private byte[]? _colorKeyScratch;
    private volatile bool _trimScratchPending;
    private long _invalidateGen;
    private long _appliedInvalidateGen;
    private bool _hadResidentMiss;
    private int _frameWidth;
    private int _frameHeight;
    private bool _firstDrawnCoversCanvas;

    // Per-Submit 1-entry fast path for consecutive quads referencing the same texture (e.g. 1,526 road dots on slot 72).
    private bool _lastTexValid;
    private GpuTexKey _lastTexKey;
    private byte[]? _lastTexSourcePixels;
    private ulong _lastTexId;
    private int _lastTexW;
    private int _lastTexH;
    private bool _lastTexOpaque;

    private void ClearLastTexFastCache()
    {
        _lastTexValid = false;
        _lastTexSourcePixels = null;
    }

    private OmeGpuQuadVertex[] _quadVerts = new OmeGpuQuadVertex[1024];
    private int _quadVertCount;

    private OmeGpuPolyVertex[] _polyVerts = new OmeGpuPolyVertex[256];
    private int _polyVertCount;

    private OmeGpuDrawCmd[] _cmds = new OmeGpuDrawCmd[256];
    private int _cmdCount;

    private OmeGpuRect[] _revealRects = new OmeGpuRect[64];
    private int _revealRectCount;

    public GpuFrameSubmitter(OmeHostCallbacks cbs, long textureBudgetBytes, Action? onMemoryPressure = null)
    {
        _cbs = cbs;
        _onMemoryPressure = onMemoryPressure;
        _initialBudgetBytes = Math.Max(0, textureBudgetBytes);
        _textures = new GpuTextureCache(
            _initialBudgetBytes,
            (key, cached) =>
            {
                if (!key.IsDynamic)
                    _residentStaticTextures.TryRemove((key.AssetId, key.ColorKey), out _);
                if (_cbs.GpuTexDelete != null && cached.TexId != 0)
                    _cbs.GpuTexDelete(cached.TexId);
            });
    }

    public bool TryGetResidentStaticTexture(int assetId, long colorKey, out int width, out int height)
    {
        if (!_disposed
            && Volatile.Read(ref _appliedInvalidateGen) == Volatile.Read(ref _invalidateGen)
            && _residentStaticTextures.TryGetValue((assetId, colorKey), out var dims)
            && dims.Width > 0 && dims.Height > 0)
        {
            width = dims.Width;
            height = dims.Height;
            return true;
        }
        width = 0;
        height = 0;
        return false;
    }

    public void InvalidateStaticTextures()
    {
        Interlocked.Increment(ref _invalidateGen);
        _residentStaticTextures.Clear();
    }

    public void OnDynamicSurfaceReleased(int slot)
    {
        if (!_disposed)
            _releasedDynamicSlots.Enqueue(slot);
    }

    public void ForgetStaticTextures()
    {
        ClearLastTexFastCache();
        long targetGen = Volatile.Read(ref _invalidateGen);
        _residentStaticTextures.Clear();
        _textures.RemoveWhere(key => !key.IsDynamic);
        Interlocked.Exchange(ref _colorKeyScratch, null);
        Volatile.Write(ref _appliedInvalidateGen, targetGen);
    }

    /// <summary>Thread-safe, lock-free drop of idle retained color-key staging memory from the engine thread
    /// before GC compaction runs; if a render-thread upload is currently active, it drops its local buffer on exit.</summary>
    public void ReleaseIdleScratch()
    {
        _trimScratchPending = true;
        Interlocked.Exchange(ref _colorKeyScratch, null);
    }

    public bool Submit(FrameDescription frame)
    {
        if (_disposed || _cbs.GpuSubmitFrame == null) return false;

        if (Volatile.Read(ref _appliedInvalidateGen) != Volatile.Read(ref _invalidateGen))
            ForgetStaticTextures();

        if (!_releasedDynamicSlots.IsEmpty)
        {
            _pendingReleasedSlots.Clear();
            while (_releasedDynamicSlots.TryDequeue(out int releasedSlot))
                _pendingReleasedSlots.Add(releasedSlot);
            if (_pendingReleasedSlots.Count > 0)
            {
                _textures.RemoveWhere(key => key.IsDynamic && _pendingReleasedSlots.Contains(key.DynamicKey));
                _pendingReleasedSlots.Clear();
            }
        }

        _hadResidentMiss = false;
        ClearLastTexFastCache();
        // Always advance the cache frame boundary (even on AppendLayers frames) so VRAM never grows past budget.
        _textures.BeginFrame();

        try
        {
        _quadVertCount = 0;
        _polyVertCount = 0;
        _cmdCount = 0;
        _revealRectCount = 0;

        int sourceCmdCount;
        int targetCmdCount = 0;
        int preserveExisting;
        int transKind = OmeGpuConsts.TransNone;
        uint transOverlayRgb = 0;
        int transAlpha = 0;
        int transMosaicDot = 0;

        if (frame.ScreenTransition is { } screen)
        {
            preserveExisting = 0;
            EmitItems(screen.Source, coalesceFloor: 0);
            sourceCmdCount = _cmdCount;

            transOverlayRgb = (uint)(screen.OverlayRgb & 0x00ff_ffff);
            transAlpha = Math.Clamp(screen.Alpha, 0, 256);
            transMosaicDot = screen.MosaicDot;

            if (transAlpha != 0)
            {
                EmitItems(screen.Target, coalesceFloor: sourceCmdCount);
                targetCmdCount = _cmdCount - sourceCmdCount;

                if (screen.Patterned)
                {
                    transKind = OmeGpuConsts.TransPatterned;
                    int rectCount = screen.Reveal.Count;
                    EnsureRevealCapacity(rectCount);
                    for (int i = 0; i < rectCount; i++)
                    {
                        FrameRect r = screen.Reveal[i];
                        _revealRects[i] = new OmeGpuRect
                        {
                            Left = r.Left,
                            Top = r.Top,
                            Right = r.Right,
                            Bottom = r.Bottom,
                        };
                    }
                    _revealRectCount = rectCount;
                }
                else
                {
                    transKind = OmeGpuConsts.TransFade;
                }
            }
            else if (transMosaicDot > 1)
            {
                transKind = OmeGpuConsts.TransMosaic;
            }
        }
        else
        {
            _frameWidth = frame.Width;
            _frameHeight = frame.Height;
            _firstDrawnCoversCanvas = false;
            EmitItems(frame.Items, coalesceFloor: 0);
            sourceCmdCount = _cmdCount;
            // TBDR FBO optimization: when not appending partial layers and the first emitted draw opaquely covers
            // the entire canvas [0, 0, cw, ch], clear the FBO (preserve_existing = 0) to avoid a full-screen GMEM
            // tile load from DRAM before the opaque background overwrites every pixel anyway.
            preserveExisting = (frame.PreserveExistingPixels && (frame.AppendLayers || !_firstDrawnCoversCanvas)) ? 1 : 0;
        }

        // If any static GPU-resident lookup missed during this frame, skip submitting the incomplete/partial
        // draw list so missing sprites or untextured meshes never flash or bake into PreserveExistingPixels FBOs;
        // the caller requests a fresh full redraw with CPU pixels instead.
        if (!_hadResidentMiss)
        {
            fixed (OmeGpuQuadVertex* pQuads = _quadVerts)
            fixed (OmeGpuPolyVertex* pPolys = _polyVerts)
            fixed (OmeGpuDrawCmd* pCmds = _cmds)
            fixed (OmeGpuRect* pRects = _revealRects)
            {
                var gpuFrame = new OmeGpuFrame
                {
                    CanvasW = frame.Width,
                    CanvasH = frame.Height,
                    BackgroundRgb = (uint)(frame.BackgroundRgb & 0x00ff_ffff),
                    PreserveExisting = preserveExisting,

                    QuadVerts = _quadVertCount > 0 ? pQuads : null,
                    QuadVertCount = _quadVertCount,
                    Pad0 = 0,

                    PolyVerts = _polyVertCount > 0 ? pPolys : null,
                    PolyVertCount = _polyVertCount,
                    Pad1 = 0,

                    Cmds = _cmdCount > 0 ? pCmds : null,
                    CmdCount = sourceCmdCount,
                    TargetCmdCount = targetCmdCount,

                    TransitionKind = transKind,
                    TransitionOverlayRgb = transOverlayRgb,
                    TransitionAlpha = transAlpha,
                    TransitionMosaicDot = transMosaicDot,

                    RevealRects = _revealRectCount > 0 ? pRects : null,
                    RevealRectCount = _revealRectCount,
                    Pad2 = 0,
                };

                _cbs.GpuSubmitFrame(&gpuFrame);
            }
        }
        }
        catch (OutOfMemoryException)
        {
            Interlocked.Exchange(ref _colorKeyScratch, null);
            InvalidateStaticTextures();
            try { _onMemoryPressure?.Invoke(); } catch { }
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            _hadResidentMiss = true;
        }
        finally
        {
            ClearLastTexFastCache();
            _textures.Trim();
            if (_trimScratchPending)
            {
                _trimScratchPending = false;
                Interlocked.Exchange(ref _colorKeyScratch, null);
            }
        }
        return _hadResidentMiss;
    }

    private void EmitItems(List<FrameItem> items, int coalesceFloor)
    {
        ReadOnlySpan<FrameItem> span = CollectionsMarshal.AsSpan(items);
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly FrameItem item = ref span[i];
            if (item.Kind == FrameItemKind.Fill)
                EmitFill(in item, coalesceFloor);
            else if (item.Kind == FrameItemKind.Polygon)
                EmitPolygon(in item, coalesceFloor);
            else
                EmitTexture(in item, coalesceFloor);
        }
    }

    private void EmitFill(in FrameItem item, int coalesceFloor)
    {
        if (item.Width <= 0 || item.Height <= 0) return;
        float opacity = Math.Clamp(item.Opacity, 0f, 1f);
        if (opacity <= 0f) return;

        float tr = ((item.Tint >> 16) & 0xff) / 255f;
        float tg = ((item.Tint >> 8) & 0xff) / 255f;
        float tb = (item.Tint & 0xff) / 255f;

        Affine2D matrix = item.Matrix;
        if (_cmdCount == 0 && opacity >= 1f && CoversCanvasAxisAligned(item.Width, item.Height, in matrix, _frameWidth, _frameHeight))
            _firstDrawnCoversCanvas = true;

        EmitQuad(
            texId: 0,
            blend: OmeGpuConsts.BlendAlpha,
            filter: OmeGpuConsts.FilterNearest,
            width: item.Width,
            height: item.Height,
            matrix: matrix,
            u0: 0f, v0: 0f, u1: 1f, v1: 1f,
            mr: tr, mg: tg, mb: tb, ma: opacity,
            lr: 0f, lg: 0f, lb: 0f, ls: 0f,
            coalesceFloor: coalesceFloor);
    }

    private void EmitTexture(in FrameItem item, int coalesceFloor)
    {
        float opacity = Math.Clamp(item.Opacity, 0f, 1f);
        if (opacity <= 0f && item.Blend != BlendKind.CopyAll) return;

        ulong texId;
        int texW, texH;
        bool isFullyOpaque;
        if (item.Pixels is { } source)
        {
            texW = source.Width;
            texH = source.Height;
            texId = ResolveTexture(source, item.AssetId, item.ColorKey, item.Dynamic, item.DynamicKey, out isFullyOpaque);
            if (texId == 0) return;
        }
        else if (!item.Dynamic && item.TextureWidth > 0 && item.TextureHeight > 0)
        {
            if (!TryResolveResidentStaticTexture(item.AssetId, item.ColorKey, out texId, out texW, out texH, out isFullyOpaque))
                return;
        }
        else
        {
            return;
        }

        int srcX = item.SourceX;
        int srcY = item.SourceY;
        int width = item.Width;
        int height = item.Height;
        Affine2D matrix = item.Matrix;

        if (!FrameItem.ClipSourceToImage(texW, texH,
                                         ref srcX, ref srcY, ref width, ref height, ref matrix))
            return;

        uint filter = SoftwareAffineRasterizer.IsIntegerTranslation(matrix)
            ? OmeGpuConsts.FilterNearest
            : OmeGpuConsts.FilterLinear;

        uint blend = item.Blend switch
        {
            BlendKind.Additive    => OmeGpuConsts.BlendAdditive,
            BlendKind.Subtractive => OmeGpuConsts.BlendSubtractive,
            BlendKind.Copy        => OmeGpuConsts.BlendCopy,
            BlendKind.CopyAll     => OmeGpuConsts.BlendCopyAll,
            // BlendKind.Opaque and BlendKind.Alpha share SRCALPHA/INVSRCALPHA so color-keyed alpha=0
            // texels stay transparent and adjacent Opaque/Alpha quads coalesce into one draw call.
            _                     => OmeGpuConsts.BlendAlpha,
        };

        if (_cmdCount == 0
            && (blend == OmeGpuConsts.BlendCopyAll || (blend == OmeGpuConsts.BlendAlpha && opacity >= 1f && isFullyOpaque))
            && CoversCanvasAxisAligned(width, height, in matrix, _frameWidth, _frameHeight))
        {
            _firstDrawnCoversCanvas = true;
        }

        float invW = 1.0f / texW;
        float invH = 1.0f / texH;
        float u0 = srcX * invW;
        float v0 = srcY * invH;
        float u1 = (srcX + width) * invW;
        float v1 = (srcY + height) * invH;

        float tr = ((item.Tint >> 16) & 0xff) / 255f;
        float tg = ((item.Tint >> 8) & 0xff) / 255f;
        float tb = (item.Tint & 0xff) / 255f;

        float mr, mg, mb, lr, lg, lb, ls;
        if (item.MultiplyTint)
        {
            mr = tr; mg = tg; mb = tb;
            lr = 0f; lg = 0f; lb = 0f; ls = 0f;
        }
        else
        {
            mr = 1f; mg = 1f; mb = 1f;
            lr = tr; lg = tg; lb = tb;
            ls = Math.Clamp(item.TintStrength / 255f, 0f, 1f);
        }

        EmitQuad(texId, blend, filter, width, height, matrix, u0, v0, u1, v1,
                 mr, mg, mb, opacity, lr, lg, lb, ls, coalesceFloor);
    }

    private void EmitQuad(
        ulong texId, uint blend, uint filter,
        int width, int height, Affine2D matrix,
        float u0, float v0, float u1, float v1,
        float mr, float mg, float mb, float ma,
        float lr, float lg, float lb, float ls,
        int coalesceFloor)
    {
        uint quadIndex = (uint)(_quadVertCount >> 2);
        EnsureQuadCapacity(_quadVertCount + 4);

        var p0 = matrix.Apply(0, 0);
        var p1 = matrix.Apply(width, 0);
        var p2 = matrix.Apply(width, height);
        var p3 = matrix.Apply(0, height);

        int idx = _quadVertCount;
        _quadVerts[idx] = new OmeGpuQuadVertex
        {
            X = (float)p0.X, Y = (float)p0.Y, U = u0, V = v0,
            MR = mr, MG = mg, MB = mb, MA = ma,
            LR = lr, LG = lg, LB = lb, LS = ls,
        };
        _quadVerts[idx + 1] = new OmeGpuQuadVertex
        {
            X = (float)p1.X, Y = (float)p1.Y, U = u1, V = v0,
            MR = mr, MG = mg, MB = mb, MA = ma,
            LR = lr, LG = lg, LB = lb, LS = ls,
        };
        _quadVerts[idx + 2] = new OmeGpuQuadVertex
        {
            X = (float)p2.X, Y = (float)p2.Y, U = u1, V = v1,
            MR = mr, MG = mg, MB = mb, MA = ma,
            LR = lr, LG = lg, LB = lb, LS = ls,
        };
        _quadVerts[idx + 3] = new OmeGpuQuadVertex
        {
            X = (float)p3.X, Y = (float)p3.Y, U = u0, V = v1,
            MR = mr, MG = mg, MB = mb, MA = ma,
            LR = lr, LG = lg, LB = lb, LS = ls,
        };
        _quadVertCount = idx + 4;

        if (_cmdCount > coalesceFloor)
        {
            ref OmeGpuDrawCmd last = ref _cmds[_cmdCount - 1];
            if (last.Kind == OmeGpuConsts.CmdQuads
                && last.Tex0 == texId
                && last.Blend == blend
                && last.Filter == filter
                && last.Count < MaxQuadsPerCmd
                && last.Offset + last.Count == quadIndex)
            {
                last.Count++;
                return;
            }
        }

        EnsureCmdCapacity(_cmdCount + 1);
        _cmds[_cmdCount++] = new OmeGpuDrawCmd
        {
            Tex0 = texId,
            Tex1 = 0,
            Kind = OmeGpuConsts.CmdQuads,
            Blend = blend,
            Filter = filter,
            Offset = quadIndex,
            Count = 1,
            Pad = 0,
        };
    }

    private void EmitPolygon(in FrameItem item, int coalesceFloor)
    {
        FramePolygonGeometry? geom = item.Polygon;
        if (geom == null || geom.VertexCount < 3) return;

        float opacity = Math.Clamp(item.Opacity, 0f, 1f);
        if (opacity <= 0f && geom.Blend != FramePolygonBlend.Replace) return;

        ulong tex0 = 0;
        if (item.Pixels is { Width: > 0, Height: > 0 } firstPixels)
            tex0 = ResolveTexture(firstPixels, item.AssetId, item.ColorKey, item.Dynamic, item.DynamicKey, out _);
        else if (!item.Dynamic && item.TextureWidth > 0 && item.TextureHeight > 0)
            TryResolveResidentStaticTexture(item.AssetId, item.ColorKey, out tex0, out _, out _, out _);

        ulong tex1 = 0;
        if (item.SecondTexture is { } secondTex)
        {
            if (secondTex.Pixels is { Width: > 0, Height: > 0 } secondPixels)
                tex1 = ResolveTexture(secondPixels, secondTex.AssetId, secondTex.ColorKey, secondTex.Dynamic, secondTex.DynamicKey, out _);
            else if (!secondTex.Dynamic && secondTex.TextureWidth > 0 && secondTex.TextureHeight > 0)
                TryResolveResidentStaticTexture(secondTex.AssetId, secondTex.ColorKey, out tex1, out _, out _, out _);
        }

        // Native binds available textures to stages in order: a second texture without a first becomes stage 0.
        if (tex0 == 0 && tex1 != 0)
        {
            tex0 = tex1;
            tex1 = 0;
        }

        ReadOnlySpan<FramePolygonVertex> src = geom.VertexSpan;
        int vertCount = src.Length - (src.Length % 3);
        uint firstVert = (uint)_polyVertCount;
        EnsurePolyCapacity(_polyVertCount + vertCount);

        for (int i = 0; i < vertCount; i++)
        {
            FramePolygonVertex v = src[i];
            uint argb = v.Argb;
            _polyVerts[_polyVertCount++] = new OmeGpuPolyVertex
            {
                X = v.X,
                Y = v.Y,
                U = v.U,
                V = v.V,
                R = ((argb >> 16) & 0xff) / 255f,
                G = ((argb >> 8) & 0xff) / 255f,
                B = (argb & 0xff) / 255f,
                A = (((argb >> 24) & 0xff) / 255f) * opacity,
            };
        }

        uint blend = geom.Blend switch
        {
            FramePolygonBlend.Additive    => OmeGpuConsts.BlendAdditive,
            FramePolygonBlend.Subtractive => OmeGpuConsts.BlendSubtractive,
            FramePolygonBlend.Replace     => OmeGpuConsts.BlendCopyAll,
            _                             => OmeGpuConsts.BlendAlpha,
        };

        if (_cmdCount > coalesceFloor)
        {
            ref OmeGpuDrawCmd last = ref _cmds[_cmdCount - 1];
            if (last.Kind == OmeGpuConsts.CmdPolygon
                && last.Tex0 == tex0
                && last.Tex1 == tex1
                && last.Blend == blend
                && last.Offset + last.Count == firstVert)
            {
                last.Count += (uint)vertCount;
                return;
            }
        }

        EnsureCmdCapacity(_cmdCount + 1);
        _cmds[_cmdCount++] = new OmeGpuDrawCmd
        {
            Tex0 = tex0,
            Tex1 = tex1,
            Kind = OmeGpuConsts.CmdPolygon,
            Blend = blend,
            Filter = OmeGpuConsts.FilterLinear,
            Offset = firstVert,
            Count = (uint)vertCount,
            Pad = 0,
        };
    }

    private bool TryResolveResidentStaticTexture(int assetId, long colorKey, out ulong texId, out int width, out int height, out bool isFullyOpaque)
    {
        var key = new GpuTexKey(assetId, colorKey, 0L, IsDynamic: false);
        if (_lastTexValid && _lastTexKey == key && _lastTexId != 0)
        {
            texId = _lastTexId;
            width = _lastTexW;
            height = _lastTexH;
            isFullyOpaque = _lastTexOpaque;
            return true;
        }
        if (_textures.TryGet(key, out CachedGpuTex? cached) && cached.TexId != 0 && cached.Width > 0 && cached.Height > 0)
        {
            texId = cached.TexId;
            width = cached.Width;
            height = cached.Height;
            isFullyOpaque = cached.IsFullyOpaque;
            _lastTexValid = true;
            _lastTexKey = key;
            _lastTexSourcePixels = null;
            _lastTexId = texId;
            _lastTexW = width;
            _lastTexH = height;
            _lastTexOpaque = isFullyOpaque;
            return true;
        }
        _residentStaticTextures.TryRemove((assetId, colorKey), out _);
        _hadResidentMiss = true;
        texId = 0;
        width = 0;
        height = 0;
        isFullyOpaque = false;
        return false;
    }

    private bool UploadPixelsWithVramRecovery(ulong texId, RgbaImage source, long colorKey, bool isUpdate, long texBytes, out bool isFullyOpaque)
    {
        if (UploadPixels(texId, source, colorKey, isUpdate, isRetry: false, out isFullyOpaque))
            return true;
        // GL_OUT_OF_MEMORY recovery: shrink budget dynamically (down to safe floor), evict 50% of LRU VRAM, retry ONCE.
        ClearLastTexFastCache();
        long minBudget = Math.Min(_initialBudgetBytes, MinDynamicTextureBudgetBytes);
        _textures.BudgetBytes = Math.Max(minBudget, _textures.BudgetBytes / 2);
        long targetFree = Math.Max(_textures.Bytes / 2, texBytes);
        if (_textures.EvictLruBytes(targetFree) > 0 && UploadPixels(texId, source, colorKey, isUpdate, isRetry: true, out isFullyOpaque))
            return true;
        // Do not flag _hadResidentMiss on permanent upload failures (e.g. texture exceeds GL_MAX_TEXTURE_SIZE
        // or VRAM remains exhausted after eviction): redrawing cannot cure them and would livelock presentation.
        isFullyOpaque = false;
        return false;
    }

    private ulong ResolveTexture(RgbaImage source, int assetId, long colorKey, bool dynamic, long dynamicKey, out bool isFullyOpaque)
    {
        var key = new GpuTexKey(assetId, colorKey, dynamic ? dynamicKey : 0L, dynamic);
        if (_lastTexValid
            && _lastTexKey == key
            && _lastTexW == source.Width
            && _lastTexH == source.Height
            && (!dynamic || ReferenceEquals(_lastTexSourcePixels, source.Pixels)))
        {
            isFullyOpaque = _lastTexOpaque;
            return _lastTexId;
        }
        long texBytes = (long)source.Width * source.Height * 4;

        if (!_textures.TryGet(key, out CachedGpuTex? cached))
        {
            ulong texId = _nextTexId++;
            if (!UploadPixelsWithVramRecovery(texId, source, colorKey, isUpdate: false, texBytes, out isFullyOpaque))
                return 0;
            try
            {
                cached = new CachedGpuTex
                {
                    TexId = texId,
                    Width = source.Width,
                    Height = source.Height,
                    IsFullyOpaque = isFullyOpaque,
                    SourcePixels = new WeakReference<byte[]>(source.Pixels),
                };
                _textures.Set(key, cached, texBytes);
                if (!dynamic)
                    _residentStaticTextures[(assetId, colorKey)] = (source.Width, source.Height);
                _lastTexValid = true;
                _lastTexKey = key;
                _lastTexSourcePixels = dynamic ? source.Pixels : null;
                _lastTexId = texId;
                _lastTexW = source.Width;
                _lastTexH = source.Height;
                _lastTexOpaque = isFullyOpaque;
                return texId;
            }
            catch
            {
                if (_cbs.GpuTexDelete != null)
                    _cbs.GpuTexDelete(texId);
                throw;
            }
        }

        // Static catalog textures are immutable until ForgetStaticTextures() (e.g. language asset switch): skip
        // redundant GL re-upload when the CPU decoded cache evicted and re-decoded the same asset into a new byte[].
        bool sameDims = cached.Width == source.Width && cached.Height == source.Height;
        if (!sameDims || (dynamic && !cached.IsFrom(source.Pixels)))
        {
            if (!UploadPixelsWithVramRecovery(cached.TexId, source, colorKey, isUpdate: sameDims, texBytes, out bool updatedOpaque))
            {
                ClearLastTexFastCache();
                if (!dynamic)
                    _residentStaticTextures.TryRemove((assetId, colorKey), out _);
                _textures.Remove(key);
                isFullyOpaque = false;
                return 0;
            }
            cached.IsFullyOpaque = updatedOpaque;
            cached.SourcePixels.SetTarget(source.Pixels);
            if (!sameDims)
            {
                cached.Width = source.Width;
                cached.Height = source.Height;
                _textures.Set(key, cached, texBytes);
            }
            if (!dynamic)
                _residentStaticTextures[(assetId, colorKey)] = (source.Width, source.Height);
        }

        isFullyOpaque = cached.IsFullyOpaque;
        _lastTexValid = true;
        _lastTexKey = key;
        _lastTexSourcePixels = dynamic ? source.Pixels : null;
        _lastTexId = cached.TexId;
        _lastTexW = cached.Width;
        _lastTexH = cached.Height;
        _lastTexOpaque = isFullyOpaque;
        return cached.TexId;
    }

    private bool UploadPixels(ulong texId, RgbaImage source, long colorKey, bool isUpdate, bool isRetry, out bool isFullyOpaque)
    {
        isFullyOpaque = false;
        if (_cbs.GpuTexUpload == null) return false;
        byte[] srcPixels = source.Pixels;
        int uploadMode = isUpdate ? 1 : (isRetry ? 2 : 0);

        if (!BlendMath.HasColorKey(colorKey))
        {
            isFullyOpaque = CheckFullyOpaque(srcPixels, srcPixels.Length);
            fixed (byte* p = srcPixels)
            {
                return _cbs.GpuTexUpload(texId, source.Width, source.Height, p, uploadMode) != 0;
            }
        }

        int byteLen = srcPixels.Length;
        bool retainable = byteLen <= MaxRetainedColorKeyScratchBytes;
        byte[]? scratch = null;
        try
        {
            if (retainable)
            {
                byte[]? rented = Interlocked.Exchange(ref _colorKeyScratch, null);
                if (rented != null && rented.Length >= byteLen)
                {
                    scratch = rented;
                }
                else
                {
                    rented = null;
                    int allocSize = Math.Min(
                        MaxRetainedColorKeyScratchBytes,
                        checked(((byteLen + ColorKeyScratchGranularity - 1) / ColorKeyScratchGranularity) * ColorKeyScratchGranularity));
                    scratch = AllocateColorKeyScratch(allocSize, ref _colorKeyScratch, _onMemoryPressure);
                }
            }
            else
            {
                // Oversized sheet (>6 MiB, e.g. 2000x2000 UI sheet): use an exact-sized transient buffer so GC can reclaim it immediately.
                scratch = AllocateColorKeyScratch(byteLen, ref _colorKeyScratch, _onMemoryPressure);
            }
            Buffer.BlockCopy(srcPixels, 0, scratch, 0, byteLen);
            isFullyOpaque = BakeColorKeyAndCheckOpaque(scratch, byteLen, colorKey);
            fixed (byte* p = scratch)
            {
                return _cbs.GpuTexUpload(texId, source.Width, source.Height, p, uploadMode) != 0;
            }
        }
        finally
        {
            if (retainable && scratch != null && !_disposed && !_trimScratchPending)
            {
                Interlocked.CompareExchange(ref _colorKeyScratch, scratch, null);
                if (_disposed || _trimScratchPending)
                    Interlocked.Exchange(ref _colorKeyScratch, null);
            }
        }
    }

    private static byte[] AllocateColorKeyScratch(int byteLen, ref byte[]? scratchSlot, Action? onMemoryPressure)
    {
        try
        {
            return new byte[byteLen];
        }
        catch (OutOfMemoryException)
        {
            Interlocked.Exchange(ref scratchSlot, null);
            try { onMemoryPressure?.Invoke(); } catch { }
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            return new byte[byteLen];
        }
    }

    private static bool CoversCanvasAxisAligned(int w, int h, in Affine2D m, int cw, int ch)
    {
        if (w <= 0 || h <= 0 || cw <= 0 || ch <= 0) return false;
        if (m.XY != 0.0 || m.YX != 0.0) return false;
        double x0 = m.TX;
        double x1 = w * m.XX + m.TX;
        double y0 = m.TY;
        double y1 = h * m.YY + m.TY;
        double minX = x0 < x1 ? x0 : x1;
        double maxX = x0 > x1 ? x0 : x1;
        double minY = y0 < y1 ? y0 : y1;
        double maxY = y0 > y1 ? y0 : y1;
        return minX <= 0.0 && minY <= 0.0 && maxX >= cw && maxY >= ch;
    }

    private static bool CheckFullyOpaque(byte[] px, int length)
    {
        if (BitConverter.IsLittleEndian)
        {
            ReadOnlySpan<uint> pixels = MemoryMarshal.Cast<byte, uint>(px.AsSpan(0, length & ~3));
            for (int i = 0; i < pixels.Length; i++)
            {
                if ((pixels[i] & 0xff00_0000u) != 0xff00_0000u)
                    return false;
            }
            return true;
        }
        for (int i = 3; i < length; i += 4)
        {
            if (px[i] != 255) return false;
        }
        return true;
    }

    private static bool BakeColorKeyAndCheckOpaque(byte[] px, int length, long colorKey)
    {
        byte kr = (byte)((colorKey >> 16) & 0xff);
        byte kg = (byte)((colorKey >> 8) & 0xff);
        byte kb = (byte)(colorKey & 0xff);
        bool fullyOpaque = true;
        if (BitConverter.IsLittleEndian)
        {
            uint keyRgb = (uint)kr | ((uint)kg << 8) | ((uint)kb << 16);
            Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(px.AsSpan(0, length & ~3));
            for (int i = 0; i < pixels.Length; i++)
            {
                uint p = pixels[i];
                if ((p & 0x00ff_ffffu) == keyRgb)
                {
                    pixels[i] = keyRgb;
                    fullyOpaque = false;
                }
                else if ((p & 0xff00_0000u) != 0xff00_0000u)
                {
                    fullyOpaque = false;
                }
            }
            return fullyOpaque;
        }
        for (int i = 0; i + 3 < length; i += 4)
        {
            if (px[i] == kr && px[i + 1] == kg && px[i + 2] == kb)
            {
                px[i + 3] = 0;
                fullyOpaque = false;
            }
            else if (px[i + 3] != 255)
            {
                fullyOpaque = false;
            }
        }
        return fullyOpaque;
    }

    private void EnsureQuadCapacity(int needed)
    {
        if (needed <= _quadVerts.Length) return;
        int cap = _quadVerts.Length;
        while (cap < needed) cap *= 2;
        Array.Resize(ref _quadVerts, cap);
    }

    private void EnsurePolyCapacity(int needed)
    {
        if (needed <= _polyVerts.Length) return;
        int cap = _polyVerts.Length;
        while (cap < needed) cap *= 2;
        Array.Resize(ref _polyVerts, cap);
    }

    private void EnsureCmdCapacity(int needed)
    {
        if (needed <= _cmds.Length) return;
        int cap = _cmds.Length;
        while (cap < needed) cap *= 2;
        Array.Resize(ref _cmds, cap);
    }

    private void EnsureRevealCapacity(int needed)
    {
        if (needed <= _revealRects.Length) return;
        int cap = _revealRects.Length;
        while (cap < needed) cap *= 2;
        Array.Resize(ref _revealRects, cap);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ClearLastTexFastCache();
        _residentStaticTextures.Clear();
        Interlocked.Exchange(ref _colorKeyScratch, null);
        _textures.Clear();
    }
}
