using System.Runtime;
using Ome.Engine.Diagnostics;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>
/// The graphics native (docs/superpowers/specs/2026-11-12-engine-layering-design.md §5.2, §6.3; milestone 7). It owns
/// the retained objects (<see cref="State"/>), the surface table with its pixels (<c>Graphics.Surfaces.cs</c>), the
/// render-target captures and the whole-screen transition (<c>Graphics.Transitions.cs</c>), and it lowers each frame
/// into a frame description (<c>Graphics.Frame.cs</c>) that a renderer or the reference renderer draws.
/// </summary>
/// <remarks>
/// <para>Engine thread only (spec §5.1, rule 4): it runs the ops and lowers the frames, in the input and waits native's
/// frame turns. Surfaces are replaced, never written in place, so the front end draws a frame with the pixels it was
/// lowered with while the engine thread goes on.</para>
/// <para>The movie native (<see cref="Movies"/>) answers which surfaces a movie owns (<see cref="IGraphicsMovies"/>),
/// and it and the text native hear when a surface is released or replaced (<see cref="ISurfaceListener"/>).</para>
/// </remarks>
public sealed partial class Graphics
{
    private readonly ResourceMap? _res;
    private readonly FrameClock _clock;
    private readonly TimelineLog? _timeline;
    private readonly Action<string> _print;
    private readonly int _screenWidth;
    private readonly int _screenHeight;
    private readonly long _managedMemoryCapacityBytes;
    private IGraphicsMovies _movies = NoGraphicsMovies.Instance;
    private volatile IGpuStaticTextureIndex? _gpuStaticTextures;
    private ISurfaceListener[] _listeners = [];
    private const long OomDecodeCooldownMs = 5_000;
    internal const long UntrustedAvailableMemoryFloorBytes = 256L << 20;
    private Action? _onMemoryPressure;
    private long _lastPressureCompactMs = long.MinValue / 2;
    private long _pressureCompactCooldownMs = 3000;
    private readonly Dictionary<int, long> _oomDecodeRetryAfterMs = new();
    internal Func<int, byte[]>? RawPixelAllocatorForTesting { get; set; }

    private bool IsOomDecodeBackedOff(int packedId)
    {
        if (!_oomDecodeRetryAfterMs.TryGetValue(packedId, out long retryAfterMs))
            return false;
        if (_clock.NowMs < retryAfterMs)
            return true;
        _oomDecodeRetryAfterMs.Remove(packedId);
        return false;
    }

    private void NoteOomDecodeFailure(int packedId)
        => _oomDecodeRetryAfterMs[packedId] = _clock.NowMs + OomDecodeCooldownMs;

    private void ClearOomDecodeBackoff(int packedId)
        => _oomDecodeRetryAfterMs.Remove(packedId);

    /// <summary>Registers a host callback invoked when the graphics native sheds caches under memory pressure
    /// (e.g. to clear script AST caches, glyph caches, and GPU upload scratch buffers before LOH compaction).</summary>
    public void SetMemoryPressureHandler(Action? handler) => _onMemoryPressure = handler;

    /// <summary>Drops all evictable decoded/auxiliary graphics caches, notifies the host memory-pressure callback,
    /// and runs a compacting full GC (including LOH compaction) to recover from fragmentation or spikes.</summary>
    public void RecoverMemoryPressure()
    {
        _lastPressureCompactMs = Environment.TickCount64;
        _pressureCompactCooldownMs = 3000;
        try
        {
            _images.Clear();
            _surfaceCoW.ColorKeyedImages.Clear();
            _surfaceCoW.AciMasks.Clear();
            _surfaceCoW.CowBackBuffers.Clear();
            _surfaceCoW.FrameOnlyShared.Clear();
            _blurScratch.ClearBuffers();
            InvalidateLoweredPrefixCache();
            _live2DModels.Clear();
            _live2DMotions.Clear();
            AgfDecoder.ReleaseScratchBuffers();
            try { _onMemoryPressure?.Invoke(); }
            catch (OutOfMemoryException) { }
        }
        finally
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    private void MaybeCompactUnderPressure(int requestedBytes)
    {
        if (requestedBytes < (1 << 20)) return;
        MaybeCompactIfFragmented(commitRatioForFrag: 0.55, fragThresholdBytes: 48L << 20, highCommitRatio: 0.72);
    }

    private void MaybeCompactOnSceneUnload()
        => MaybeCompactIfFragmented(commitRatioForFrag: 0.45, fragThresholdBytes: 40L << 20, highCommitRatio: 0.70);

    internal long ManagedMemoryCapacityBytes => _managedMemoryCapacityBytes;
    internal long PressureCompactCooldownMsForTesting => _pressureCompactCooldownMs;

    internal long ResolveManagedMemoryCapacityBytes(long runtimeAvailableMemoryBytes)
        => _managedMemoryCapacityBytes > 0 ? _managedMemoryCapacityBytes : runtimeAvailableMemoryBytes;

    internal (bool ShouldCompact, bool HighCommit) EvaluateMemoryPressure(
        long runtimeAvailableBytes,
        long committedBytes,
        long lohFragmentationBytes,
        double commitRatioForFrag,
        long fragThresholdBytes,
        double highCommitRatio)
    {
        long available = ResolveManagedMemoryCapacityBytes(runtimeAvailableBytes);
        if (available <= 0)
            return (false, false);

        // Mono on libnx/console runtimes without OS memory-limit queries falls back to a 128 MiB
        // TotalAvailableMemoryBytes (_DEFAULT_MEM_SIZE). When no explicit capacity was provided,
        // refuse to trigger highCommit thrashing against that untrusted <= 256 MiB floor.
        bool trustedCapacity = _managedMemoryCapacityBytes > 0 || available > UntrustedAvailableMemoryFloorBytes;
        if (committedBytes < (long)(available * commitRatioForFrag))
            return (false, false);

        bool highCommit = trustedCapacity && committedBytes >= (long)(available * highCommitRatio);
        if (!highCommit && lohFragmentationBytes < fragThresholdBytes)
            return (false, false);

        return (true, highCommit);
    }

    private void MaybeCompactIfFragmented(double commitRatioForFrag, long fragThresholdBytes, double highCommitRatio)
    {
        long now = Environment.TickCount64;
        if (now - _lastPressureCompactMs < _pressureCompactCooldownMs) return;

        GCMemoryInfo info = GC.GetGCMemoryInfo();
        long lohFrag = info.GenerationInfo.Length > 3 ? info.GenerationInfo[3].FragmentationAfterBytes : 0;
        MaybeCompactIfFragmentedCore(
            now,
            info.TotalAvailableMemoryBytes,
            info.TotalCommittedBytes,
            lohFrag,
            commitRatioForFrag,
            fragThresholdBytes,
            highCommitRatio,
            static () =>
            {
                GCMemoryInfo after = GC.GetGCMemoryInfo();
                return (after.TotalAvailableMemoryBytes, after.TotalCommittedBytes);
            });
    }

    internal bool TryCompactIfFragmentedForTesting(
        long runtimeAvailableBytes,
        long committedBytes,
        long lohFragmentationBytes,
        double commitRatioForFrag = 0.55,
        long fragThresholdBytes = 48L << 20,
        double highCommitRatio = 0.72,
        long? nowMs = null,
        Func<(long AvailableBytes, long CommittedBytes)>? afterSample = null)
        => MaybeCompactIfFragmentedCore(
            nowMs ?? Environment.TickCount64,
            runtimeAvailableBytes,
            committedBytes,
            lohFragmentationBytes,
            commitRatioForFrag,
            fragThresholdBytes,
            highCommitRatio,
            afterSample ?? (() => (runtimeAvailableBytes, committedBytes)));

    private bool MaybeCompactIfFragmentedCore(
        long now,
        long runtimeAvailableBytes,
        long committedBytes,
        long lohFragmentationBytes,
        double commitRatioForFrag,
        long fragThresholdBytes,
        double highCommitRatio,
        Func<(long AvailableBytes, long CommittedBytes)> sampleAfter)
    {
        if (now - _lastPressureCompactMs < _pressureCompactCooldownMs) return false;

        (bool shouldCompact, bool highCommit) = EvaluateMemoryPressure(
            runtimeAvailableBytes,
            committedBytes,
            lohFragmentationBytes,
            commitRatioForFrag,
            fragThresholdBytes,
            highCommitRatio);
        if (!shouldCompact) return false;

        _lastPressureCompactMs = now;
        try
        {
            _images.Trim();
            _surfaceCoW.ColorKeyedImages.Clear();
            _surfaceCoW.AciMasks.Clear();
            _surfaceCoW.CowBackBuffers.Clear();
            _surfaceCoW.FrameOnlyShared.Clear();
            _blurScratch.ClearBuffers();
            AgfDecoder.ReleaseScratchBuffers();
            if (highCommit)
            {
                try { _onMemoryPressure?.Invoke(); }
                catch (OutOfMemoryException) { }
            }
        }
        finally
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(
                GC.MaxGeneration,
                highCommit ? GCCollectionMode.Aggressive : GCCollectionMode.Forced,
                blocking: true,
                compacting: true);
        }

        // Back off if committed heap stays above the high-commit watermark after compaction so we never enter
        // a 3-second cache-thrashing loop when retained live surfaces legitimately occupy a large share of the heap.
        (long afterRuntimeAvailable, long afterCommitted) = sampleAfter();
        long afterAvailable = ResolveManagedMemoryCapacityBytes(afterRuntimeAvailable);
        bool afterTrusted = _managedMemoryCapacityBytes > 0 || afterAvailable > UntrustedAvailableMemoryFloorBytes;
        if (afterAvailable > 0
            && afterTrusted
            && afterCommitted >= (long)(afterAvailable * highCommitRatio))
        {
            _pressureCompactCooldownMs = Math.Min(_pressureCompactCooldownMs * 2, 30_000);
        }
        else
        {
            _pressureCompactCooldownMs = 3000;
        }
        return true;
    }

    internal byte[] AllocatePixelBytes(int byteLength)
    {
        MaybeCompactUnderPressure(byteLength);
        Func<int, byte[]>? allocator = RawPixelAllocatorForTesting;
        try
        {
            return allocator != null ? allocator(byteLength) : new byte[byteLength];
        }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            return allocator != null ? allocator(byteLength) : new byte[byteLength];
        }
    }

    internal byte[] ClonePixelBytes(byte[] source)
    {
        byte[] copy = AllocatePixelBytes(source.Length);
        Buffer.BlockCopy(source, 0, copy, 0, source.Length);
        return copy;
    }

    /// <param name="resources">The catalog the surfaces load from; null for a run with no assets.</param>
    /// <param name="clock">The engine's frame clock.</param>
    /// <param name="canvas">The logical screen. Slot 0 begins as it; a canvas of 0 × 0 leaves slot 0 empty.</param>
    /// <param name="timeline"><c>--timeline-log</c>'s writer.</param>
    /// <param name="print">Where diagnostics go (a failed decode).</param>
    /// <param name="decodedImageBudgetBytes">The bytes of decoded catalog images kept (<see
    /// cref="DecodedImageBudgetBytes"/> by default).</param>
    /// <param name="gameRandom">The game's generator (<see cref="GameRandom"/>); a new one seeded from the tick count
    /// when none is given.</param>
    /// <param name="managedMemoryCapacityBytes">Optional explicit managed heap capacity override in bytes for hosts
    /// where <see cref="GCMemoryInfo.TotalAvailableMemoryBytes"/> is unreliable (e.g. Mono-NX's 128 MiB fallback);
    /// 0 uses the runtime value.</param>
    public Graphics(ResourceMap? resources, FrameClock clock, Sys4LogicalCanvas canvas, TimelineLog? timeline = null,
                    Action<string>? print = null, long decodedImageBudgetBytes = DecodedImageBudgetBytes,
                    CrtRandom? gameRandom = null, long managedMemoryCapacityBytes = 0)
    {
        GameRandom = gameRandom ?? CrtRandom.FromTickCount();
        _images = new ByteBudgetCache<int, RgbaImage?>(decodedImageBudgetBytes);
        _res = resources;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _timeline = timeline;
        _print = print ?? (_ => { });
        _screenWidth = canvas.Width;
        _screenHeight = canvas.Height;
        _managedMemoryCapacityBytes = managedMemoryCapacityBytes > 0 ? managedMemoryCapacityBytes : 0;
        if (_screenWidth > 0 && _screenHeight > 0) _slotDims[0] = (_screenWidth, _screenHeight);
        State.Live2DScreen = (_screenWidth, _screenHeight);
        CreateCompositeSurfaces();
    }

    /// <summary>A native with no catalog and no screen, for a VM run without a front end: a created surface has its
    /// size, a loaded one loads nothing and reads 0 × 0, and slot 0 is empty.</summary>
    public static Graphics Headless() => new(null, new FrameClock(), new Sys4LogicalCanvas(0, 0));

    /// <summary>The retained objects, the surface records and the presentation channels.</summary>
    public GfxState State { get; } = new();

    /// <summary>The game's generator, the C runtime's <c>rand()</c> (<see cref="CrtRandom"/>): the title's leaves draw
    /// from it, and script memory takes the same one for op 0x60 and Lua.</summary>
    public CrtRandom GameRandom { get; }

    /// <summary>The logical screen.</summary>
    public Sys4LogicalCanvas Canvas => new(_screenWidth, _screenHeight);

    private readonly int _drawMode = 1;

    /// <summary>AGE startup <c>DRAWMODE</c> (1 for SYS4 D3D9 retained objects, 0 for SYS3 DirectDraw 2D surfaces).</summary>
    public int DrawMode
    {
        get => _drawMode;
        init
        {
            _drawMode = value;
            if (_drawMode == 0) EnsureDirectDrawSystemSurfaces();
        }
    }

    /// <summary>The movie native, which answers which surfaces a movie shows (it attaches itself).</summary>
    public void AttachMovies(IGraphicsMovies movies) => _movies = movies ?? NoGraphicsMovies.Instance;

    /// <summary>Attaches a GPU-resident static texture index so display frame lowering can skip CPU RGBA decoding
    /// when an immutable catalog texture is already resident in GPU VRAM.</summary>
    public void AttachGpuStaticTextureIndex(IGpuStaticTextureIndex? index)
    {
        _gpuStaticTextures = index;
        InvalidateLoweredPrefixCache();
    }

    /// <summary>When true, <see cref="LoadSurface"/> and <see cref="ReloadSurface"/> verify headers and probe image
    /// dimensions (~1 KiB) without eagerly decoding full RGBA pixels into LOH; decoding happens lazily on first draw
    /// or CPU pixel access. Prevents burst OOM spikes during map-load scripts such as <c>SETMAPTEX.BIN</c>.</summary>
    public bool DeferDecodeOnLoad { get; set; }

    /// <summary>Add one who hears that a surface is released or replaced: the movie native and the text native.
    /// Listeners hear in the order they were added. Composition adds them before the engine runs.</summary>
    public void Listen(ISurfaceListener listener)
        => _listeners = [.. _listeners, listener ?? throw new ArgumentNullException(nameof(listener))];

    // ---- presentation requests ----

    private bool _presentRequested = true;

    /// <summary>Something changed that the next frame must show (a surface write, an explicit present).</summary>
    public void RequestPresentation() => _presentRequested = true;

    /// <summary>Whether a presentation is requested and not yet taken.</summary>
    public bool PresentationRequested => _presentRequested;

    /// <summary>Take the pending request: true once per request.</summary>
    public bool TakePresentationRequest()
    {
        bool requested = _presentRequested;
        _presentRequested = false;
        return requested;
    }
}

/// <summary>Thread-safe index of static catalog textures currently resident in a GPU renderer's VRAM cache, allowing
/// <see cref="Graphics.LowerFrame"/> to emit zero-copy GPU-resident items without decoding RGBA bytes on the CPU.</summary>
public interface IGpuStaticTextureIndex
{
    bool TryGetResidentStaticTexture(int assetId, long colorKey, out int width, out int height);
    void InvalidateStaticTextures();
    void OnDynamicSurfaceReleased(int slot) { }
}

/// <summary>The movie native as the graphics native needs it: which surfaces and resources a movie shows, and which
/// surfaces a movie mask transition draws into.</summary>
public interface IGraphicsMovies
{
    /// <summary>A movie mask transition publishes its frames into the surface's own pixels.</summary>
    bool IsMaskedSurface(int surfaceSlot);

    /// <summary>The frame a movie bound to the surface shows; false when no movie has a frame there.</summary>
    bool TryResolveSurface(int surfaceSlot, out MovieSurfaceFrame? frame);

    /// <summary>A movie is bound to the surface, with or without a frame yet.</summary>
    bool IsBound(int surfaceSlot);

    /// <summary>The frame of a playing movie of this resource.</summary>
    bool TryResolveResource(long resourceId, out MovieSurfaceFrame? frame);

    /// <summary>The resource is a movie, playing or not, so it never decodes as a picture.</summary>
    bool IsKnownMovieResource(long resourceId);
}

/// <summary>Hears what happens to a surface: the movie native stops the movies on it, and the text native drops the
/// layouts retained on it (implementation plan §3.2, addition 2).</summary>
public interface ISurfaceListener
{
    /// <summary>Before surface <paramref name="slot"/> is released: native deletes the slot's movie first.</summary>
    void SurfaceReleasing(int slot);

    /// <summary>Before a range of surfaces is released.</summary>
    void SurfaceRangeReleasing(int firstSlot, int count);

    /// <summary>Surface <paramref name="slot"/> was released.</summary>
    void SurfaceReleased(int slot);

    /// <summary>A range of surfaces was released.</summary>
    void SurfaceRangeReleased(int firstSlot, int count);

    /// <summary>Surface <paramref name="slot"/>'s pixels were replaced from outside (op 0x1af's thumbnail).</summary>
    void SurfaceReplaced(int slot);

    /// <summary>Surface <paramref name="slot"/>'s movie is deleted and the surface stays: ops 0x1f9 and 0x249 delete it
    /// before they open the resource, so a resource that does not open leaves the slot's pixels and record without
    /// it (docs/engine-re.md, "A failed picture load").</summary>
    void SurfaceMovieDeleted(int slot);
}

internal sealed class NoGraphicsMovies : IGraphicsMovies
{
    public static readonly NoGraphicsMovies Instance = new();

    public bool IsMaskedSurface(int surfaceSlot) => false;

    public bool TryResolveSurface(int surfaceSlot, out MovieSurfaceFrame? frame)
    {
        frame = null;
        return false;
    }

    public bool IsBound(int surfaceSlot) => false;

    public bool TryResolveResource(long resourceId, out MovieSurfaceFrame? frame)
    {
        frame = null;
        return false;
    }

    public bool IsKnownMovieResource(long resourceId) => false;
}
