using System.Runtime.InteropServices;
using Ome.Engine.Devices;
using Ome.Engine.Hosting;
using Ome.Engine.Model;
using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>A texture a surface or a resource resolves to: its pixels, a name for the logs, its asset id, and whether
/// its pixels are replaced while it is shown (a script-drawn surface, a movie).</summary>
public readonly record struct SurfaceTexture(RgbaImage Image, string Name, int AssetId, bool IsDynamic,
                                             long ContentVersion = -1);

/// <summary>Display-lowering texture reference: either CPU <see cref="Image"/> pixels or a GPU-resident static
/// texture (<see cref="Image"/> is null, dimensions carried in <see cref="Width"/>/<see cref="Height"/>).</summary>
internal readonly record struct ResolvedFrameTexture(
    RgbaImage? Image, string Name, int AssetId, bool IsDynamic, int Width, int Height, long ContentVersion = -1);

// The surface table (native's 1,000 surface records) and its pixels. Each op that native runs as one call is one
// method here, doing the record (GfxState) and the pixels in native's order.
public sealed partial class Graphics
{
    /// <summary>The bytes of decoded catalog images the native keeps by default. A surface holds only its resource id
    /// and each frame resolves the pixels, so the images drawn lately stay and the rest are decoded again when next
    /// drawn. What the frame being lowered draws stays even past the budget. Native AGE keeps a surface's pixels until
    /// the surface is released.</summary>
    public const long DecodedImageBudgetBytes = 256L << 20;

    /// <summary>The bytes of colour-keyed catalog images kept for repeated surface pixel reads and blits.</summary>
    public const long ColorKeyedImageBudgetBytes = 32L << 20;

    /// <summary>The bytes of decoded standalone ACIF alpha masks (<c>.ACI</c>) kept for masked blits.</summary>
    public const long DecodedAlphaMaskBudgetBytes = 8L << 20;

    private sealed record CachedColorKeyedImage(RgbaImage Image, WeakReference<byte[]> Source)
    {
        public bool IsFrom(byte[] pixels) => Source.TryGetTarget(out byte[]? source) && ReferenceEquals(source, pixels);
    }

    // Copy-on-write ownership and auxiliary caches for surfaces. Held in one non-IEnumerable read-only part so scene
    // resets keep surfaces intact and ownership checks stay isolated from per-scene state.
    private sealed class SurfaceCoWState
    {
        public readonly record struct FrameExposedBuffer(byte[] Pixels, long FrameGen, int BufferIndex);

        // Slots whose current _surfaceImages[slot] buffer is privately owned (allocated or cloned since the last
        // LowerFrame / ResolveSurfaceTexture / public SurfacePixels escape). Absent slots are treated as shared.
        public readonly HashSet<int> PrivateSlots = new();
        // Slots whose current buffer escaped ONLY through display LowerFrame (never via SurfacePixels/external),
        // making it eligible for safe 2-buffer ping-pong reuse once its frame slot is no longer in flight.
        public readonly Dictionary<int, FrameExposedBuffer> FrameOnlyShared = new();
        // Per-slot alternate pixel buffer retired from a prior display frame for zero-LOH CoW ping-pong reuse.
        public readonly Dictionary<int, FrameExposedBuffer> CowBackBuffers = new();
        public readonly List<FrameItem> PublishItems = new();
        public long Version;
        // Per-slot monotonic mutation counter so mutating one animated surface does not invalidate
        // unrelated dynamic color-key cache entries in ReferenceRenderer.
        public readonly long[] SlotVersions = new long[GfxState.SurfaceRecordCount];
        public readonly Dictionary<int, long> OverflowSlotVersions = new();
        public long LowerFrameGen;
        public int CurrentLowerFrameBuffer;
        public bool InDisplayLowerFrame;
        public ByteBudgetCache<(int AssetId, long ColorKey), CachedColorKeyedImage> ColorKeyedImages =
            new(ColorKeyedImageBudgetBytes);
        public ByteBudgetCache<int, AciMask?> AciMasks = new(DecodedAlphaMaskBudgetBytes);
        public readonly Dictionary<int, bool> DecodedHasEmbeddedAlpha = new();

        public long BumpSlotVersion(int slot)
        {
            long version = ++Version;
            if ((uint)slot < (uint)SlotVersions.Length)
                SlotVersions[slot] = version;
            else
                OverflowSlotVersions[slot] = version;
            return version;
        }

        public long GetSlotVersion(int slot)
        {
            if ((uint)slot < (uint)SlotVersions.Length)
                return SlotVersions[slot];
            return OverflowSlotVersions.TryGetValue(slot, out long version) ? version : Version;
        }
    }

    private static readonly string?[] SurfaceSlotNames = new string?[1000];
    private static readonly string?[] MovieMaskSlotNames = new string?[1000];

    private readonly ByteBudgetCache<int, RgbaImage?> _images;            // packed catalog id -> decoded pixels
    // Mutable AGE surfaces use copy-on-write: unpublished private buffers mutate in place with zero LOH cloning;
    // once exposed to a lowered frame or an external reader, the next write clones once into a fresh RgbaImage so
    // renderers and GPU texture caches observe immutable snapshots by array identity.
    private readonly Dictionary<int, RgbaImage> _surfaceImages = new();
    private readonly Dictionary<int, long> _surfaceColorKeys = new();
    private readonly Dictionary<int, long> _surfaceResources = new();    // surface slot -> packed catalog id
    // slot -> dimensions of the currently allocated surface. Slot 0 begins as the selected game's logical canvas, but
    // op 0x1fa releases it like any other slot; later queries return 0x0.
    private readonly Dictionary<int, (int W, int H)> _slotDims = new();
    // The slots op 0x1f8 made with kind 1, an A8R8G8B8 render target (the surface's +0x418): native draws a colour
    // mode 2 object into one ONE/ZERO (gfx_object_blit_d3d9; docs/engine-re.md, "Object blend modes").
    private readonly HashSet<int> _alphaRenderTargets = new();
    // The slots op 0x1f8 made with kind 2, an X8R8G8B8 render target on any device that has the format (display
    // +0x464): it has no alpha channel, so what native draws into it (a clear, a present, a fill, a copy) samples
    // opaque.
    private readonly HashSet<int> _opaqueRenderTargets = new();
    private readonly SurfaceCoWState _surfaceCoW = new();

    /// <summary>Monotonic counter incremented whenever any surface's pixel contents are mutated.</summary>
    public long SurfaceVersion => _surfaceCoW.Version;

    /// <summary>Per-slot monotonic counter incremented only when <paramref name="slot"/>'s pixels mutate.</summary>
    public long SurfaceSlotVersion(int slot) => _surfaceCoW.GetSlotVersion(slot);

    internal bool IsSurfacePrivate(int slot) => _surfaceCoW.PrivateSlots.Contains(slot);

    public void SetAuxiliaryCacheBudgets(long colorKeyedBudgetBytes, long aciMaskBudgetBytes)
    {
        _surfaceCoW.ColorKeyedImages = new ByteBudgetCache<(int AssetId, long ColorKey), CachedColorKeyedImage>(colorKeyedBudgetBytes);
        _surfaceCoW.AciMasks = new ByteBudgetCache<int, AciMask?>(aciMaskBudgetBytes);
    }

    /// <summary>The engine build's <c>GfxRules.SpriteAlphaTest</c>: whether an object's draw keeps the alpha test
    /// D3DX's sprite turns on, so a copy (colour mode 2 into a kind-1 render target) leaves out its texels of alpha
    /// 0.</summary>
    public bool SpriteAlphaTest { get; init; } = true;

    /// <summary><c>--gfx-log</c>: print set-texture/create-texture slot assignments.</summary>
    public bool TraceOps { get; set; }

    /// <summary>The CLI's <c>gfx</c> oracle: one line per surface op (create, load, release, size, draw).</summary>
    public Action<string>? OpTrace { get; set; }

    // ---- the ops ----

    /// <summary>Op 0x1f8: release the slot, then allocate a blank surface of the given size there. Its
    /// <paramref name="kind"/> is native's texture kind (gfx_surface_texture_create: 1 and 2 are render targets, 1 with
    /// an alpha channel; anything else a managed texture); the port keeps whether it is 1.</summary>
    public void CreateSurface(int slot, int width, int height, long kind = 0)
    {
        ReleaseSurfacePixels(slot, out RgbaImage? releasedPrivate, notifyGpuRelease: false);
        if (releasedPrivate is { } prev
            && (prev.Width != System.Math.Max(0, width) || prev.Height != System.Math.Max(0, height)))
            releasedPrivate = null;
        State.CreateSurface(slot);
        CreateSurfacePixels(slot, width, height, releasedPrivate);
        if (kind == 1) _alphaRenderTargets.Add(slot);
        if (kind == 2)
        {
            _opaqueRenderTargets.Add(slot);
            KeepOpaque(slot, _surfaceImages[slot]);
        }
        OpTrace?.Invoke($"create-texture slot={slot} {width}x{height}" + (kind != 0 ? $" kind={kind}" : ""));
    }

    /// <summary>Ops 0x1f9 and 0x249: release the slot, then load a resource into it with a colour key. Op 0x249
    /// constructs native's mode-1 surface subclass (<paramref name="rawTextureMode"/>); the pixels are the same.
    /// Returns the box AGE throws for a load it refuses (<see cref="ResourceMap.CheckPictureLoad"/>), null when it
    /// loads. A record AGE cannot open leaves the slot's pixels and record, without its movie, which the ops delete
    /// before the open. A record whose header AGE refuses leaves the slot released and its record's resource id -1, as
    /// gfx_surface_load_asset leaves it. A load the port cannot decode but AGE would draw is traced and refuses
    /// nothing.</summary>
    public AgeBoxMessage? LoadSurface(int slot, long resourceId, long colorKey, bool rawTextureMode = false)
    {
        if (DeferDecodeOnLoad && _res != null)
        {
            PictureLoadFailure? refused = TryCheckAndProbeTextureSizeWithRecovery(
                resourceId, out AssetEntry? probedAsset, out int probedW, out int probedH);
            if (refused != null)
            {
                if (refused.Opened)
                {
                    ReleaseSurfacePixels(slot);
                    State.ClearSurface(slot);
                }
                else
                {
                    foreach (ISurfaceListener listener in _listeners) listener.SurfaceMovieDeleted(slot);
                }
                OpTrace?.Invoke($"set-texture slot={slot} res=0x{resourceId:x} refused"
                                + (refused.Opened ? $" ({_res.RecordName(resourceId)}: not a picture)" : " (no record opens)"));
                return refused.Box;
            }
            if (probedAsset == null || (probedW > 0 && probedH > 0))
            {
                ReleaseSurfacePixels(slot);
                State.SetSurface(slot, resourceId, colorKey, rawTextureMode);
                CommitProbedSurface(resourceId, slot, colorKey, probedAsset, probedW, probedH);
                return null;
            }
            // Rare fallback: valid picture header whose dimensions could not be probed without full decode.
        }
        AssetEntry? asset = null;
        RgbaImage? image = null;
        Exception? decodeError = null;
        bool fromCache = false;
        if (_res != null)
        {
            PictureLoadFailure? refused = TryCheckAndDecodeTextureWithRecovery(
                resourceId, throwOnExhaustedOom: false, out asset, out image, out decodeError, out fromCache);
            if (refused != null)
            {
                if (refused.Opened)
                {
                    ReleaseSurfacePixels(slot);
                    State.ClearSurface(slot);
                }
                else
                {
                    foreach (ISurfaceListener listener in _listeners) listener.SurfaceMovieDeleted(slot);
                }
                OpTrace?.Invoke($"set-texture slot={slot} res=0x{resourceId:x} refused"
                                + (refused.Opened ? $" ({_res.RecordName(resourceId)}: not a picture)" : " (no record opens)"));
                return refused.Box;
            }
            if (decodeError is OutOfMemoryException)
            {
                _print($"Texture load OOM slot={slot} res=0x{resourceId:x} ({asset?.Name ?? "<none>"}): preserving existing slot");
                return null;
            }
        }
        ReleaseSurfacePixels(slot);
        State.SetSurface(slot, resourceId, colorKey, rawTextureMode);
        CommitLoadedSurfacePixels(resourceId, slot, colorKey, asset, image, decodeError, fromCache);
        return null;
    }

    /// <summary>Op 0x1fb: bind object <paramref name="handle"/> to the slot's surface with a source rectangle and a
    /// position. Nothing draws now: the frame draws the retained objects.</summary>
    public void DrawTexture(long handle, int slot, int srcX, int srcY, int width, int height, int dstX, int dstY)
    {
        State.BindDraw(handle, slot, srcX, srcY, width, height, dstX, dstY);
        if (OpTrace is { } trace)
        {
            long resourceId;
            bool loaded;
            loaded = _surfaceResources.TryGetValue(slot, out resourceId);
            string file = loaded ? _res?.ResolveTexture(resourceId)?.Name ?? "<none>" : "<none>";
            trace($"draw-texture slot={slot} src=({srcX},{srcY} {width}x{height}) dst=({dstX},{dstY}) file={file}");
        }
    }

    /// <summary>A numbered load's restore loop reopens a flagged record through gfx_surface_load_asset, without a
    /// release first. A load AGE refuses raises no box there: the loop's catch writes the open's message to the host
    /// trace, and the loop writes 「画像ファイル %s の読み込みに失敗しました」 there, then goes on with the next record (here
    /// a diagnostic). A refused header leaves the slot released and its record's resource id -1, as
    /// gfx_surface_load_asset leaves it; a record that does not open leaves the slot and its restored record.</summary>
    public void ReloadSurface(int slot, long resourceId, long colorKey)
    {
        if (DeferDecodeOnLoad && _res != null)
        {
            PictureLoadFailure? refused = TryCheckAndProbeTextureSizeWithRecovery(
                resourceId, out AssetEntry? probedAsset, out int probedW, out int probedH);
            if (refused != null)
            {
                if (refused.Opened)
                {
                    ReleaseSurfacePixels(slot);
                    State.ClearSurface(slot);
                }
                _print($"load: surface {slot} not restored: {refused.Box.Text(AgeBoxText.JapaneseText)} "
                       + "(AGE writes it to its trace and goes on)");
                return;
            }
            if (probedAsset == null || (probedW > 0 && probedH > 0))
            {
                State.SetSurface(slot, resourceId, colorKey);
                CommitProbedSurface(resourceId, slot, colorKey, probedAsset, probedW, probedH);
                return;
            }
        }
        AssetEntry? asset = null;
        RgbaImage? image = null;
        Exception? decodeError = null;
        bool fromCache = false;
        if (_res != null)
        {
            PictureLoadFailure? refused = TryCheckAndDecodeTextureWithRecovery(
                resourceId, throwOnExhaustedOom: false, out asset, out image, out decodeError, out fromCache);
            if (refused != null)
            {
                if (refused.Opened)
                {
                    ReleaseSurfacePixels(slot);
                    State.ClearSurface(slot);
                }
                _print($"load: surface {slot} not restored: {refused.Box.Text(AgeBoxText.JapaneseText)} "
                       + "(AGE writes it to its trace and goes on)");
                return;
            }
        }
        State.SetSurface(slot, resourceId, colorKey);
        CommitLoadedSurfacePixels(resourceId, slot, colorKey, asset, image, decodeError, fromCache);
    }

    private PictureLoadFailure? TryCheckAndProbeTextureSizeWithRecovery(
        long resourceId, out AssetEntry? asset, out int width, out int height)
    {
        asset = null;
        width = 0;
        height = 0;
        try
        {
            return _res!.TryCheckAndProbeTextureSize(
                resourceId, TryGetCachedDecodedImage, out asset, out width, out height);
        }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            try
            {
                return _res!.TryCheckAndProbeTextureSize(
                    resourceId, TryGetCachedDecodedImage, out asset, out width, out height);
            }
            catch (OutOfMemoryException)
            {
                asset = null;
                width = 0;
                height = 0;
                return null;
            }
        }
    }

    private PictureLoadFailure? TryCheckAndDecodeTextureWithRecovery(
        long resourceId, bool throwOnExhaustedOom,
        out AssetEntry? asset, out RgbaImage? image, out Exception? decodeError, out bool fromCache)
    {
        asset = null;
        image = null;
        decodeError = null;
        fromCache = false;
        bool retryOnOom = false;
        try
        {
            PictureLoadFailure? refused = _res!.TryCheckAndDecodeTexture(
                resourceId, TryGetCachedDecodedImage, out asset, out image, out decodeError, out fromCache);
            if (refused != null || decodeError is not OutOfMemoryException)
                return refused;
            retryOnOom = true;
        }
        catch (OutOfMemoryException)
        {
            retryOnOom = true;
        }
        if (retryOnOom)
        {
            RecoverMemoryPressure();
            try
            {
                PictureLoadFailure? retryRefused = _res!.TryCheckAndDecodeTexture(
                    resourceId, TryGetCachedDecodedImage, out asset, out image, out decodeError, out fromCache);
                if (throwOnExhaustedOom && retryRefused == null && decodeError is OutOfMemoryException oom)
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(oom).Throw();
                return retryRefused;
            }
            catch (OutOfMemoryException ex) when (!throwOnExhaustedOom)
            {
                decodeError = ex;
                image = null;
            }
        }
        return null;
    }

    private bool IsSlotReleaseProtected(int slot)
        => IsReleaseGuarded(slot) || (DrawMode == 0 && slot is 0 or 1 or 2);

    /// <summary>Op 0x1fa: release one surface. The release worker leaves a guarded slot as it is, record included
    /// (<see cref="IsReleaseGuarded"/>).</summary>
    public void ReleaseSurface(int slot)
    {
        if (IsSlotReleaseProtected(slot))
        {
            OpTrace?.Invoke($"release-surface slot={slot} guarded");
            return;
        }
        ReleaseSurfacePixels(slot);
        State.ClearSurface(slot);
    }

    /// <summary>The release that ops 0x1f8, 0x1f9 and 0x249 run before they allocate.</summary>
    private void ReleaseSurfacePixels(int slot)
        => ReleaseSurfacePixels(slot, out _, notifyGpuRelease: true);

    private void ReleaseSurfacePixels(int slot, out RgbaImage? releasedPrivate, bool notifyGpuRelease = true)
    {
        ReleaseSlotPixels(slot, out releasedPrivate, notifyGpuRelease);
        OpTrace?.Invoke($"release-surface slot={slot}");
    }

    /// <summary>The release worker over a range (op 0x23d's fixed [42,1000), and the AutoFreeTex releases over all
    /// 1,000 slots). It passes over a guarded slot (<see cref="IsReleaseGuarded"/>).</summary>
    public void ReleaseSurfaceRange(int firstSlot, int count)
    {
        State.ReleaseSurfaceRange(firstSlot, count, IsSlotReleaseProtected);
        ReleaseSurfacePixelRange(firstSlot, count);
        if (count >= 32)
        {
            _oomDecodeRetryAfterMs.Clear();
            MaybeCompactOnSceneUnload();
        }
        OpTrace?.Invoke($"release-surface-range first={firstSlot} count={count}");
    }

    /// <summary>Op 0x208: the size of the slot's surface, 0 × 0 when none.</summary>
    public (int Width, int Height) SurfaceSize(int slot)
    {
        var size = _slotDims.TryGetValue(slot, out var d) ? (d.W, d.H) : (0, 0);
        OpTrace?.Invoke($"get-tex-size slot={slot} -> {size.Item1}x{size.Item2}");
        return size;
    }

    /// <summary>display:TextureBit, which engine_initialize_graphics_from_settings reads once (32 registered): the bits
    /// a texel takes in <see cref="TextureMemory"/>.</summary>
    public int TextureBits { get; init; } = 32;

    /// <summary>
    /// Op 0x24a: native's two texture memory counters, the bytes of the textures its surfaces hold, the render targets
    /// (kinds 1 and 2) first, then the rest. gfx_surface_texture_create adds a texture's width × height ×
    /// display:TextureBit / 8 to one of them and gfx_surface_texture_release subtracts it, in 32-bit arithmetic. A
    /// large image's tiles together have its size, so each surface counts its own size, and native's device gives every
    /// texture the size asked for. Native's count was its surfaces' at the logo, the title and the first field
    /// (Verita, 2026-11-25), but for one texture the port leaves out: the display background's, which takes its size
    /// from the Direct3D device (1024 × 428 there, 1,753,088 bytes; docs/engine-re.md, "Texture memory counters").
    /// </summary>
    public (int RenderTargets, int Others) TextureMemory()
    {
        int renderTargets = 0, others = 0;
        foreach (int slot in LiveSurfaceSlots())
        {
            if (!_slotDims.TryGetValue(slot, out var size)) continue;
            int bytes = unchecked(size.H * size.W * TextureBits) / 8;
            if (_alphaRenderTargets.Contains(slot) || _opaqueRenderTargets.Contains(slot))
                renderTargets = unchecked(renderTargets + bytes);
            else others = unchecked(others + bytes);
        }
        return (renderTargets, others);
    }

    /// <summary>Op 0x20b / SYS3 op 0x020: a clipped alpha/RGB fill of a surface.</summary>
    public void FillSurfaceRect(SurfaceRectFill fill)
    {
        State.MarkSurfaceContentWritten(fill.SurfaceSlot);
        int fx = fill.X, fy = fill.Y, fw = fill.Width, fh = fill.Height;
        if (DrawMode == 0 && _scene.SurfaceClipRects.TryGetValue(fill.SurfaceSlot, out var clip)
            && !ClipRectInPlace(ref fx, ref fy, ref fw, ref fh, clip))
        {
            fw = 0;
            fh = 0;
        }
        if (fw > 0 && fh > 0
            && TryAcquireWriteTarget(fill.SurfaceSlot, fx, fy, fw, fh,
                                     out RgbaImage? updated, out bool inPlace)
            && updated != null)
        {
            if (RgbaSurfaceOps.FillRect(updated, fx, fy, fw, fh,
                                        unchecked((byte)fill.Alpha), fill.Rgb))
            {
                CommitWriteTarget(fill.SurfaceSlot, updated, inPlace);
                if (DrawMode != 0 || fill.SurfaceSlot == 0)
                {
                    if (DrawMode == 0 && fill.SurfaceSlot == 0) _scene.DirectDrawLastWrittenSlot = 0;
                    RequestPresentation();
                }
            }
        }
        _timeline?.Event("surface-fill", new()
        {
            ["surface"] = fill.SurfaceSlot, ["x"] = fill.X, ["y"] = fill.Y,
            ["w"] = fill.Width, ["h"] = fill.Height, ["alpha"] = fill.Alpha, ["rgb"] = fill.Rgb,
        });
    }

    /// <summary>
    /// Op 0x32 (gfx_scale_copy_surface_rect@0x47c6c0; 4.33G the same): a scaled copy. When one axis grows and the
    /// other shrinks, native goes through scratch surface 32: it creates a blank surface there as large as the larger
    /// extent on each axis (gfx_surface_create_blank, which destroys any surface the slot held), enlarges the source
    /// into it, shrinks it into the destination and releases it (retained_gfx_release_surface). Slot 32 is left with
    /// no surface, its record's resource id -1 and its created flag 1, whatever a script kept there. Native decides on
    /// its clipped rectangles; the port decides on the requested ones, which differ only for a rectangle that crosses
    /// a surface's edge. Retail never takes this path: Kamidori's two calls only shrink.
    /// </summary>
    public void ScaleCopySurfaceRect(SurfaceRectCopy copy)
    {
        bool mixed = copy.Width > 0 && copy.Height > 0 && copy.DestinationWidth > 0 && copy.DestinationHeight > 0
                     && (copy.DestinationWidth < copy.Width && copy.DestinationHeight > copy.Height
                         || copy.DestinationWidth > copy.Width && copy.DestinationHeight < copy.Height);
        if (!mixed || !CopyResolves(copy))
        {
            CopySurfaceRect(copy);
            return;
        }
        CreateSurface(ScratchSurface, Math.Max(copy.Width, copy.DestinationWidth),
                      Math.Max(copy.Height, copy.DestinationHeight));
        CopySurfaceRect(copy);
        ReleaseSurface(ScratchSurface);
    }

    // Whether both of a copy's surfaces are there: native traces a missing one and copies nothing.
    private bool CopyResolves(SurfaceRectCopy copy)
        => GetSurfacePixelsInternal(copy.SourceSurface) != null
           && (GetSurfacePixelsInternal(copy.DestinationSurface) != null
               || _slotDims.TryGetValue(copy.DestinationSurface, out var dimensions)
                  && dimensions.W >= 0 && dimensions.H >= 0);

    /// <summary>Ops 0x207 and 0x32: a paired-clipped (0x207) or scaled (0x32) copy between surfaces.</summary>
    public void CopySurfaceRect(SurfaceRectCopy copy)
    {
        State.MarkSurfaceContentWritten(copy.DestinationSurface);
        RgbaImage? source = GetSurfacePixelsInternal(copy.SourceSurface);
        if (source == null || !CanResolveWriteTarget(copy.DestinationSurface))
        {
            System.Console.Error.WriteLine(
                $"surface copy unresolved source={copy.SourceSurface} destination={copy.DestinationSurface}");
            return;
        }

        bool copied = false;
        if (copy.Width > 0 && copy.Height > 0 && copy.DestinationWidth > 0 && copy.DestinationHeight > 0)
        {
            RgbaImage? updated = AcquireWriteTarget(copy.DestinationSurface, out bool inPlace);
            if (updated != null)
            {
                copied = copy.Width == copy.DestinationWidth && copy.Height == copy.DestinationHeight
                    ? RgbaSurfaceOps.CopyRect(source, updated, copy.SourceX, copy.SourceY,
                                              copy.Width, copy.Height, copy.DestinationX, copy.DestinationY)
                    : RgbaSurfaceOps.ScaleCopyRect(source, updated, copy.SourceX, copy.SourceY,
                                                   copy.Width, copy.Height, copy.DestinationX, copy.DestinationY,
                                                   copy.DestinationWidth, copy.DestinationHeight,
                                                   opaqueSource: SurfaceKind(copy.SourceSurface) != 0);
                if (copied)
                {
                    CommitWriteTarget(copy.DestinationSurface, updated, inPlace);
                    NoteCopySources(copy.SourceSurface, copy.DestinationSurface);
                    RequestPresentation();
                }
            }
        }
        _timeline?.Event("surface-copy", new()
        {
            ["source"] = copy.SourceSurface, ["source_x"] = copy.SourceX, ["source_y"] = copy.SourceY,
            ["w"] = copy.Width, ["h"] = copy.Height,
            ["source_w"] = copy.Width, ["source_h"] = copy.Height,
            ["destination"] = copy.DestinationSurface,
            ["destination_x"] = copy.DestinationX, ["destination_y"] = copy.DestinationY,
            ["destination_w"] = copy.DestinationWidth,
            ["destination_h"] = copy.DestinationHeight,
        });
    }

    /// <summary>
    /// Op 0x35, native MosaicTexture (gfx_mosaic_texture: 4.24J 0x479ac0, 4.24N 0x47add0, 4.33G 0x480400, 4.38D
    /// 0x48ee10; docs/engine-re.md, "Op 0x35, the mosaic copy"). The destination's record reads created first, whatever
    /// follows. Native refuses with its trace a missing surface, the same surface twice, a dot of 0 and a rectangle
    /// outside its surface. Otherwise it walks the destination rectangle's size from the source rectangle's origin, so
    /// the source rectangle only places the reads, and each dot x dot block takes the source pixel at its top-left
    /// corner, opaque when the source is a render target. The destination keeps its pixels outside the rectangle.
    /// </summary>
    public SurfaceMosaicResult MosaicSurfaceRect(SurfaceMosaicCopy copy)
    {
        State.MarkSurfaceContentWritten(copy.DestinationSurface);
        if (MosaicRefusal(copy) is { } refusal)
            return new(SurfaceMosaicOutcome.Refused, "関数：MosaicTexture エラー：" + refusal);
        int width = unchecked(copy.DestinationRight - copy.DestinationLeft);
        int height = unchecked(copy.DestinationBottom - copy.DestinationTop);
        if (width <= 0 || height <= 0) return new(SurfaceMosaicOutcome.Copied);
        long dot = copy.Dot;
        if (dot < 0)
        {
            // Native indexes its line buffer at x / dot, which is negative from x = -dot on.
            if (width > -dot)
                return new(SurfaceMosaicOutcome.WritesBeforeLineBuffer, $"dot {copy.Dot} over {width} pixels");
            dot = -dot;   // one column, and the rows of -dot's blocks
        }

        RgbaImage? source = GetSurfacePixelsInternal(copy.SourceSurface);
        if (source == null || !CanResolveWriteTarget(copy.DestinationSurface))
        {
            System.Console.Error.WriteLine(
                $"surface mosaic unresolved source={copy.SourceSurface} destination={copy.DestinationSurface}");
            return new(SurfaceMosaicOutcome.Copied);
        }
        // The last pixel each axis samples, which the source rectangle's test does not cover.
        long lastX = copy.SourceLeft + (width - 1) / dot * dot, lastY = copy.SourceTop + (height - 1) / dot * dot;
        if (lastX >= source.Width || lastY >= source.Height)
            return new(SurfaceMosaicOutcome.ReadsPastSource,
                       $"pixel ({lastX},{lastY}) of surface {copy.SourceSurface}, which is {source.Width}x{source.Height}");

        RgbaImage? updated = AcquireWriteTarget(copy.DestinationSurface, out bool inPlace);
        if (updated == null) return new(SurfaceMosaicOutcome.Copied);
        if (copy.DestinationLeft < 0 || copy.DestinationTop < 0
            || copy.DestinationRight > updated.Width || copy.DestinationBottom > updated.Height
            || copy.SourceLeft < 0 || copy.SourceTop < 0)
            return new(SurfaceMosaicOutcome.Copied);
        bool opaque = SurfaceKind(copy.SourceSurface) != 0;   // native forces the alpha of a kind other than 0
        byte[] from = source.Pixels, to = updated.Pixels;
        int maxDim = System.Math.Max(width, height);
        int effectiveDot = dot > maxDim ? maxDim : (int)dot;
        bool handled = false;
        if (NativeAcceleration.MosaicRect is { } nativeMosaicRect)
        {
            handled = nativeMosaicRect(
                from, source.Width, source.Height,
                to, updated.Width, updated.Height,
                copy.SourceLeft, copy.SourceTop,
                copy.DestinationLeft, copy.DestinationTop,
                width, height, effectiveDot, opaque);
        }
        if (!handled
            && NativeAcceleration.IsAvailable
            && copy.SourceLeft == 0 && copy.SourceTop == 0
            && copy.DestinationLeft == 0 && copy.DestinationTop == 0
            && width == source.Width && height == source.Height
            && width == updated.Width && height == updated.Height
            && NativeAcceleration.Mosaic is { } nativeMosaic)
        {
            System.Buffer.BlockCopy(from, 0, to, 0, to.Length);
            if (effectiveDot > 1)
                nativeMosaic(to, width, height, effectiveDot);
            if (opaque)
            {
                if (NativeAcceleration.SetAlphaOpaque is { } nativeOpaque)
                    nativeOpaque(to, to.Length);
                else
                    for (int i = 3; i < to.Length; i += 4) to[i] = 255;
            }
            handled = true;
        }
        if (!handled)
        {
            for (int y = 0; y < height; y++)
            {
                long sampleRow = (copy.SourceTop + (y - y % dot)) * source.Width + copy.SourceLeft;
                int row = (copy.DestinationTop + y) * updated.Width + copy.DestinationLeft;
                for (int x = 0; x < width; x++)
                {
                    int at = checked((int)(sampleRow + (x - x % dot)) * 4), into = (row + x) * 4;
                    to[into] = from[at];
                    to[into + 1] = from[at + 1];
                    to[into + 2] = from[at + 2];
                    to[into + 3] = opaque ? (byte)255 : from[at + 3];
                }
            }
        }
        CommitWriteTarget(copy.DestinationSurface, updated, inPlace);
        NoteCopySources(copy.SourceSurface, copy.DestinationSurface);
        RequestPresentation();
        _timeline?.Event("surface-mosaic", new()
        {
            ["source"] = copy.SourceSurface, ["source_x"] = copy.SourceLeft, ["source_y"] = copy.SourceTop,
            ["destination"] = copy.DestinationSurface,
            ["destination_x"] = copy.DestinationLeft, ["destination_y"] = copy.DestinationTop,
            ["w"] = width, ["h"] = height, ["dot"] = copy.Dot,
        });
        return new(SurfaceMosaicOutcome.Copied);
    }

    // MosaicTexture's refusals in its order, each the text after 「関数：MosaicTexture エラー：」.
    private string? MosaicRefusal(SurfaceMosaicCopy copy)
    {
        if (!HoldsSurface(copy.SourceSurface))
            return $"転送元テクスチャが作成されていません． TEXTURE={copy.SourceSurface}";
        if (!HoldsSurface(copy.DestinationSurface))
            return $"転送先テクスチャが作成されていません． TEXTURE={copy.DestinationSurface}";
        if (copy.SourceSurface == copy.DestinationSurface)
            return $"転送先と転送元が同じですTEXTURE = {copy.DestinationSurface}";
        if (copy.Dot == 0) return "モザイクサイズの指定が不正ですsize = 0";
        if (OutsideSurface(copy.SourceSurface, copy.SourceLeft, copy.SourceTop, copy.SourceRight, copy.SourceBottom))
            return $"転送元の座標が不正です ({copy.SourceLeft},{copy.SourceTop})-({copy.SourceRight},{copy.SourceBottom})";
        if (OutsideSurface(copy.DestinationSurface, copy.DestinationLeft, copy.DestinationTop, copy.DestinationRight,
                           copy.DestinationBottom))
            return $"転送先の座標が不正です ({copy.DestinationLeft},{copy.DestinationTop})-"
                   + $"({copy.DestinationRight},{copy.DestinationBottom})";
        return null;
    }

    // MosaicTexture's rectangle test: reject negative origin, inverted bounds, or right/bottom past surface dimensions
    // without 32-bit wraparound false negatives.
    private bool OutsideSurface(int slot, int left, int top, int right, int bottom)
    {
        (int W, int H) size = _slotDims.GetValueOrDefault(slot);
        return left < 0 || top < 0 || right < 0 || bottom < 0
            || right > size.W || bottom > size.H;
    }

    /// <summary>Op 0x20e: clear the selected render target's pixels; the backbuffer (-1) clears at its next
    /// publication.</summary>
    public void ClearRenderTarget()
    {
        int surfaceSlot = State.CurrentRenderTargetSlot;
        if (surfaceSlot < 0)
        {
            _scene.BackbufferClearPending = true;
        }
        else
        {
            // Clear in-place if the buffer is still private since the last LowerFrame/escape; otherwise allocate a
            // fresh buffer so any published frame and the GPU texture cache keep an immutable array identity.
            _surfaceCopySources.Remove(surfaceSlot);
            if (_surfaceImages.TryGetValue(surfaceSlot, out var image))
            {
                if (_surfaceCoW.PrivateSlots.Contains(surfaceSlot))
                {
                    ZeroPixelBytes(image.Pixels);
                    KeepOpaque(surfaceSlot, image);
                    _surfaceCoW.BumpSlotVersion(surfaceSlot);
                }
                else
                {
                    _surfaceImages[surfaceSlot] = KeepOpaque(
                        surfaceSlot, new RgbaImage(image.Width, image.Height, AcquireCoWBuffer(surfaceSlot, image, copyPixels: false)));
                    _surfaceCoW.PrivateSlots.Add(surfaceSlot);
                    _surfaceCoW.BumpSlotVersion(surfaceSlot);
                }
            }
            else if (_slotDims.TryGetValue(surfaceSlot, out var dimensions)
                     && dimensions.W > 0 && dimensions.H > 0)
            {
                _surfaceImages[surfaceSlot] = KeepOpaque(surfaceSlot, new RgbaImage(
                    dimensions.W, dimensions.H,
                    AllocatePixelBytes(checked(dimensions.W * dimensions.H * 4))));
                _surfaceCoW.PrivateSlots.Add(surfaceSlot);
                _surfaceCoW.BumpSlotVersion(surfaceSlot);
            }
        }
        _timeline?.Event("render-target-clear", new() { ["surface"] = surfaceSlot });
    }

    // ---- pixels ----

    private static void ZeroPixelBytes(byte[] pixels)
    {
        if (Ome.Engine.Hosting.NativeAcceleration.FillU32 is { } nativeZero)
            nativeZero(pixels, pixels.Length, 0u);
        else
            System.Array.Clear(pixels);
    }

    // A render target without an alpha channel (kind 2) takes every write at alpha 255, as an X8R8G8B8 texture samples.
    // The image is the caller's private buffer, set in place.
    private RgbaImage KeepOpaque(int slot, RgbaImage image)
    {
        if (_opaqueRenderTargets.Count == 0 || !_opaqueRenderTargets.Contains(slot)) return image;
        byte[] pixels = image.Pixels;
        if (Ome.Engine.Hosting.NativeAcceleration.SetAlphaOpaque is { } nativeOpaque)
            nativeOpaque(pixels, pixels.Length);
        else
            for (int index = 3; index < pixels.Length; index += 4) pixels[index] = 255;
        return image;
    }

    private void CreateSurfacePixels(int slot, int width, int height, RgbaImage? reusablePrivate = null)
    {
        _surfaceResources.Remove(slot);
        _surfaceCopySources.Remove(slot);
        _alphaRenderTargets.Remove(slot);
        _opaqueRenderTargets.Remove(slot);
        int safeWidth = System.Math.Max(0, width);
        int safeHeight = System.Math.Max(0, height);
        long byteCountLong = (long)safeWidth * safeHeight * 4L;
        if (byteCountLong > 512L * 1024L * 1024L)
        {
            safeWidth = 0;
            safeHeight = 0;
            byteCountLong = 0;
        }
        int byteCount = (int)byteCountLong;
        if (reusablePrivate is { } prev
            && prev.Width == safeWidth
            && prev.Height == safeHeight
            && prev.Pixels.Length == byteCount)
        {
            ZeroPixelBytes(prev.Pixels);
            _surfaceImages[slot] = prev;
        }
        else
        {
            _surfaceImages[slot] = new RgbaImage(safeWidth, safeHeight, AllocatePixelBytes(byteCount));
        }
        _surfaceCoW.PrivateSlots.Add(slot);
        _surfaceCoW.FrameOnlyShared.Remove(slot);
        _surfaceCoW.BumpSlotVersion(slot);
        _surfaceColorKeys.Remove(slot);
        _scene.SurfaceClipRects.Remove(slot);
        _slotDims[slot] = (safeWidth, safeHeight);
        if (TraceOps) _print($"[op] create-texture slot={slot} {width}x{height}");
    }

    private void CommitProbedSurface(
        long resourceId, int slot, long colorKey,
        AssetEntry? asset, int width, int height)
    {
        _renderTargetSnapshots.Remove(slot);
        if (_surfaceImages.Remove(slot))
            _gpuStaticTextures?.OnDynamicSurfaceReleased(slot);
        _surfaceCoW.PrivateSlots.Remove(slot);
        _surfaceCoW.FrameOnlyShared.Remove(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        _surfaceCopySources.Remove(slot);
        _alphaRenderTargets.Remove(slot);
        _opaqueRenderTargets.Remove(slot);
        _surfaceColorKeys[slot] = colorKey;
        _scene.SurfaceClipRects.Remove(slot);
        _surfaceResources[slot] = resourceId;
        _slotDims[slot] = width > 0 && height > 0 ? (width, height) : (0, 0);
        if (TraceOps) _print($"[op] set-texture slot={slot} resId=0x{resourceId:x} -> {(asset?.Name ?? "<none>")}");
        OpTrace?.Invoke($"set-texture slot={slot} res=0x{resourceId:x} -> {(asset?.Name ?? "<unresolved>")}"
                        + (width <= 0 || height <= 0 ? " [NO AGF]" : ""));
    }

    // The catalog image is decoded synchronously on the VM thread, so a size queried at once sees its real size.
    private void CommitLoadedSurfacePixels(
        long resourceId, int slot, long colorKey,
        AssetEntry? asset, RgbaImage? image, Exception? decodeError, bool fromCache)
    {
        _renderTargetSnapshots.Remove(slot);
        if (_surfaceImages.Remove(slot))
            _gpuStaticTextures?.OnDynamicSurfaceReleased(slot);
        _surfaceCoW.PrivateSlots.Remove(slot);
        _surfaceCoW.FrameOnlyShared.Remove(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        _surfaceCopySources.Remove(slot);
        _alphaRenderTargets.Remove(slot);
        _opaqueRenderTargets.Remove(slot);
        _surfaceColorKeys[slot] = colorKey;
        _scene.SurfaceClipRects.Remove(slot);
        _surfaceResources[slot] = resourceId;
        if (asset != null && !fromCache)
        {
            if (decodeError != null)
            {
                _print($"AGF decode failed {asset.Name}: {decodeError.Message}");
                image = null;
            }
            if (decodeError is not OutOfMemoryException)
            {
                ClearOomDecodeBackoff(asset.PackedId);
                _images.Set(asset.PackedId, image, image?.Pixels.LongLength ?? 0);
                _images.Trim();
            }
            else
            {
                NoteOomDecodeFailure(asset.PackedId);
            }
        }
        _slotDims[slot] = image != null ? (image.Width, image.Height) : (0, 0);
        if (TraceOps) _print($"[op] set-texture slot={slot} resId=0x{resourceId:x} -> {(asset?.Name ?? "<none>")}");
        OpTrace?.Invoke($"set-texture slot={slot} res=0x{resourceId:x} -> {(asset?.Name ?? "<unresolved>")}"
                        + (image == null ? " [NO AGF]" : ""));
    }

    private bool TryGetCachedDecodedImage(int packedId, out RgbaImage? image)
        => _images.TryGet(packedId, out image);

    private void ReleaseSlotPixels(int slot, out RgbaImage? releasedPrivate, bool notifyGpuRelease = true)
    {
        bool hadDynamic = _surfaceImages.ContainsKey(slot) || _movies.IsBound(slot);
        _renderTargetSnapshots.Remove(slot);
        // Native deletes the slot's movie object first, finished or not.
        foreach (ISurfaceListener listener in _listeners) listener.SurfaceReleasing(slot);
        // Capture the previous buffer ONLY if it remained private through SurfaceReleasing notifications.
        releasedPrivate = _surfaceCoW.PrivateSlots.Remove(slot)
                          && _surfaceImages.TryGetValue(slot, out var own)
            ? own
            : null;
        _surfaceCoW.FrameOnlyShared.Remove(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        _surfaceImages.Remove(slot);
        _surfaceCopySources.Remove(slot);
        _surfaceColorKeys.Remove(slot);
        _scene.SurfaceClipRects.Remove(slot);
        _surfaceResources.Remove(slot);
        _slotDims.Remove(slot);
        _alphaRenderTargets.Remove(slot);
        _opaqueRenderTargets.Remove(slot);
        if (notifyGpuRelease && hadDynamic)
            _gpuStaticTextures?.OnDynamicSurfaceReleased(slot);
        foreach (ISurfaceListener listener in _listeners) listener.SurfaceReleased(slot);
    }

    private void ReleaseSurfacePixelRange(int firstSlot, int count)
    {
        int end = checked(firstSlot + count);
        if (_gpuStaticTextures is { } gpu)
        {
            for (int slot = firstSlot; slot < end; slot++)
            {
                if (!IsSlotReleaseProtected(slot) && (_surfaceImages.ContainsKey(slot) || _movies.IsBound(slot)))
                    gpu.OnDynamicSurfaceReleased(slot);
            }
        }
        foreach (ISurfaceListener listener in _listeners) listener.SurfaceRangeReleasing(firstSlot, count);
        for (int slot = firstSlot; slot < end; slot++)
            if (!IsSlotReleaseProtected(slot)) _renderTargetSnapshots.Remove(slot);
        for (int slot = firstSlot; slot < end; slot++)
        {
            if (IsSlotReleaseProtected(slot)) continue;
            _surfaceImages.Remove(slot);
            _surfaceCoW.PrivateSlots.Remove(slot);
            _surfaceCoW.FrameOnlyShared.Remove(slot);
            _surfaceCoW.CowBackBuffers.Remove(slot);
            _surfaceCopySources.Remove(slot);
            _surfaceColorKeys.Remove(slot);
            _scene.SurfaceClipRects.Remove(slot);
            _slotDims.Remove(slot);
            _alphaRenderTargets.Remove(slot);
            _opaqueRenderTargets.Remove(slot);
        }
        for (int slot = firstSlot; slot < end; slot++)
            if (!IsSlotReleaseProtected(slot)) _surfaceResources.Remove(slot);
        foreach (ISurfaceListener listener in _listeners) listener.SurfaceRangeReleased(firstSlot, count);
        _timeline?.Event("surface-range-release", new() { ["first"] = firstSlot, ["count"] = count });
    }

    /// <summary>A stable copy of a surface's pixels, or null when it has none (op 0x1ae's thumbnail).</summary>
    public RgbaImage? CaptureSurfacePixels(int slot)
    {
        RgbaImage? image = GetSurfacePixelsInternal(slot);
        return image == null
            ? null
            : new RgbaImage(image.Width, image.Height, ClonePixelBytes(image.Pixels));
    }

    public bool ReplaceSurfacePixels(int slot, int width, int height, byte[] rgba)
        => ReplaceSurfacePixels(slot, new RgbaImage(width, height, rgba));

    /// <summary>Replace a surface's pixels from outside (op 0x1af's thumbnail): the surface forgets its resource and
    /// colour key, and the layouts retained on it go.</summary>
    public bool ReplaceSurfacePixels(int slot, RgbaImage image)
    {
        if (image.Width <= 0 || image.Height <= 0
            || image.Pixels.Length != checked(image.Width * image.Height * 4))
            return false;
        State.SetExternalSurface(slot);
        _surfaceImages[slot] =
            new RgbaImage(image.Width, image.Height, ClonePixelBytes(image.Pixels));
        _surfaceCoW.PrivateSlots.Add(slot);
        _surfaceCoW.FrameOnlyShared.Remove(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        _surfaceCoW.BumpSlotVersion(slot);
        _surfaceColorKeys.Remove(slot);
        _scene.SurfaceClipRects.Remove(slot);
        _surfaceResources.Remove(slot);
        _surfaceCopySources.Remove(slot);
        _alphaRenderTargets.Remove(slot);
        _opaqueRenderTargets.Remove(slot);
        _renderTargetSnapshots.Remove(slot);
        foreach (ISurfaceListener listener in _listeners) listener.SurfaceReplaced(slot);
        _slotDims[slot] = (image.Width, image.Height);
        RequestPresentation();
        return true;
    }

    /// <summary>A surface's current pixels: its own, or its resource's with the colour key applied; null when it has
    /// neither. Calling this marks a private surface buffer as shared so subsequent mutations clone before writing.</summary>
    public RgbaImage? SurfacePixels(int slot)
    {
        if (_surfaceImages.TryGetValue(slot, out var mutable))
        {
            MarkExternallyShared(slot);
            return mutable;
        }
        return GetResourceSurfacePixels(slot);
    }

    /// <summary>Publish new pixels for a surface (text drawn into it, a movie mask's capture). The surface keeps its
    /// resource and colour key; <paramref name="updateSize"/> also records the image's size as the surface's.</summary>
    public void PublishSurfacePixels(int slot, RgbaImage image, bool updateSize = true)
    {
        _surfaceImages[slot] = image;
        // Caller retains a reference to image; treat as shared so later Graphics mutations never alias it.
        MarkExternallyShared(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        _surfaceCoW.BumpSlotVersion(slot);
        if (updateSize) _slotDims[slot] = (image.Width, image.Height);
    }

    /// <summary>Clears a surface slot's pixels in place when privately owned, or allocates a fresh private zeroed
    /// buffer when shared so subsequent text runs reuse it without extra LOH allocations.</summary>
    public bool ClearSurfacePixels(int slot)
    {
        if (_surfaceImages.TryGetValue(slot, out var image) && image.Width > 0 && image.Height > 0)
        {
            if (_surfaceCoW.PrivateSlots.Contains(slot))
            {
                ZeroPixelBytes(image.Pixels);
                _surfaceCoW.BumpSlotVersion(slot);
                return true;
            }
            _surfaceImages[slot] = new RgbaImage(image.Width, image.Height, AcquireCoWBuffer(slot, image, copyPixels: false));
            _surfaceCoW.PrivateSlots.Add(slot);
            _surfaceCoW.BumpSlotVersion(slot);
            return true;
        }
        if (TryGetSurfaceSize(slot, out var dimensions) && dimensions.W > 0 && dimensions.H > 0)
        {
            long byteCount = (long)dimensions.W * dimensions.H * 4L;
            if (byteCount <= 0 || byteCount > 256L * 1024L * 1024L) return false;
            _surfaceImages[slot] = new RgbaImage(dimensions.W, dimensions.H, AllocatePixelBytes((int)byteCount));
            _surfaceCoW.PrivateSlots.Add(slot);
            _surfaceCoW.BumpSlotVersion(slot);
            return true;
        }
        return false;
    }

    /// <summary>Copy-on-write write target acquisition for retained text surfaces: reuses the existing private
    /// buffer in place when dimensions match (clearing it when <paramref name="copyPixels"/> is false), clones or
    /// reuses a retired CoW back-buffer when shared, or allocates a fresh zeroed buffer if missing or resized.</summary>
    public RgbaImage AcquireOrCreateWriteTarget(int slot, int width, int height, out bool inPlace, bool copyPixels = true)
    {
        if (_surfaceImages.TryGetValue(slot, out var mutable) && mutable.Width == width && mutable.Height == height)
        {
            if (_surfaceCoW.PrivateSlots.Contains(slot))
            {
                if (!copyPixels) ZeroPixelBytes(mutable.Pixels);
                inPlace = true;
                return mutable;
            }
            inPlace = false;
            return new RgbaImage(width, height, AcquireCoWBuffer(slot, mutable, copyPixels: copyPixels));
        }
        if (copyPixels && GetResourceSurfacePixels(slot) is { } resImg && resImg.Width == width && resImg.Height == height)
        {
            inPlace = false;
            return new RgbaImage(width, height, ClonePixelBytes(resImg.Pixels));
        }
        inPlace = false;
        long byteCount = (long)width * height * 4L;
        if (byteCount <= 0 || byteCount > 256L * 1024L * 1024L)
            throw new OutOfMemoryException($"Surface {slot} dimensions {width}x{height} exceed safe limit.");
        return new RgbaImage(width, height, AllocatePixelBytes((int)byteCount));
    }

    /// <summary>Commits a private buffer obtained from <see cref="AcquireOrCreateWriteTarget"/> while keeping the
    /// slot in <c>PrivateSlots</c> until the next frame publication.</summary>
    public void CommitPrivateWriteTarget(int slot, RgbaImage image, bool inPlace, bool updateSize = true)
    {
        CommitWriteTarget(slot, image, inPlace);
        if (updateSize) _slotDims[slot] = (image.Width, image.Height);
    }

    /// <summary>
    /// Copy-on-write mutation helper for callers (such as text rendering) that draw into a surface slot. Reuses the
    /// slot's buffer in place when it is still private since the last frame publication, or clones once when shared.
    /// </summary>
    public bool MutateSurface(int slot, Func<RgbaImage, bool> mutate, bool updateSize = false,
                              bool requestPresentation = true)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        RgbaImage? target = AcquireWriteTarget(slot, out bool inPlace);
        if (target == null || target.Width <= 0 || target.Height <= 0) return false;
        if (!mutate(target)) return false;
        CommitWriteTarget(slot, target, inPlace);
        if (updateSize) _slotDims[slot] = (target.Width, target.Height);
        if (requestPresentation) RequestPresentation();
        return true;
    }

    /// <summary>Device-free RGBA write helper for VM-layer callers (Late-SYS4 D2D shapes) so vector shapes can
    /// rasterize directly into a freshly created private surface with 1x instead of 3x LOH allocation.</summary>
    public bool MutateSurfaceBytes(int slot, Func<int, int, byte[], bool> mutate, bool updateSize = false,
                                   bool requestPresentation = true)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        return MutateSurface(slot, img => mutate(img.Width, img.Height, img.Pixels), updateSize, requestPresentation);
    }

    /// <summary>Device-free RGBA view of <paramref name="slot"/> for handler-layer helpers (such as Late-SYS4 D2D
    /// bitmap brushes) that cannot name <see cref="RgbaImage"/> across the <c>Ome.Engine.Vm</c> boundary.</summary>
    public bool TryGetSurfaceRgba(int slot, out int width, out int height, out byte[] pixels)
    {
        if (SurfacePixels(slot) is { Width: > 0, Height: > 0 } image)
        {
            width = image.Width;
            height = image.Height;
            pixels = image.Pixels;
            return true;
        }
        width = 0;
        height = 0;
        pixels = [];
        return false;
    }

    /// <summary>Modulates non-transparent pixels in <paramref name="slot"/> by <paramref name="brushAlpha"/> and, when
    /// <paramref name="bitmapSlot"/> &gt;= 0 resolves to a surface, fills their RGB/alpha from that tiled bitmap.</summary>
    public void ApplyD2DBrushToSurface(int slot, byte brushAlpha, int bitmapSlot = -1)
    {
        RgbaImage? bitmap = bitmapSlot >= 0 ? SurfacePixels(bitmapSlot) : null;
        if (bitmap == null && brushAlpha == 255) return;
        MutateSurface(slot, image =>
        {
            byte[] dst = image.Pixels;
            int w = image.Width, h = image.Height;
            bool changed = false;
            if (bitmap is { Width: > 0, Height: > 0 })
            {
                byte[] src = bitmap.Pixels;
                int bw = bitmap.Width, bh = bitmap.Height;
                for (int py = 0; py < h; py++)
                {
                    int by = py % bh;
                    int dstRow = py * w * 4;
                    int srcRow = by * bw * 4;
                    for (int px = 0; px < w; px++)
                    {
                        int di = dstRow + px * 4;
                        byte cov = dst[di + 3];
                        if (cov == 0) continue;
                        int si = srcRow + (px % bw) * 4;
                        dst[di] = src[si];
                        dst[di + 1] = src[si + 1];
                        dst[di + 2] = src[si + 2];
                        dst[di + 3] = (byte)(cov * src[si + 3] * brushAlpha / (255 * 255));
                        changed = true;
                    }
                }
            }
            else if (brushAlpha < 255)
            {
                for (int i = 3; i < dst.Length; i += 4)
                {
                    byte cov = dst[i];
                    if (cov == 0) continue;
                    dst[i] = (byte)(cov * brushAlpha / 255);
                    changed = true;
                }
            }
            return changed;
        }, requestPresentation: false);
    }

    /// <summary>Take a surface's own pixels away (a movie starting on it keeps them until its first sample).</summary>
    public RgbaImage? TakeSurfacePixels(int slot)
    {
        MarkExternallyShared(slot);
        _surfaceCoW.CowBackBuffers.Remove(slot);
        return _surfaceImages.Remove(slot, out RgbaImage? image) ? image : null;
    }

    /// <summary>The surface draws without a colour key (a movie bound to it).</summary>
    public void ForgetSurfaceColorKey(int slot)
    {
        _surfaceColorKeys.Remove(slot);
    }

    /// <summary>SYS3 DirectDraw: assign a colorkey (0x016 packed RGB) to an existing surface slot.</summary>
    public void SetSurfaceColorKey(int slot, long colorKey)
    {
        if (colorKey < 0) _surfaceColorKeys.Remove(slot);
        else _surfaceColorKeys[slot] = colorKey & 0x00ff_ffff;
    }

    /// <summary>SYS3 DirectDraw: set a destination clipping rectangle on <paramref name="slot"/> (op 0x015).</summary>
    public void SetSurfaceClipRect(int slot, int x, int y, int w, int h)
    {
        _scene.SurfaceClipRects[slot] = (x, y, System.Math.Max(0, w), System.Math.Max(0, h));
    }

    private static bool ClipRectInPlace(ref int x, ref int y, ref int w, ref int h, (int X, int Y, int W, int H) clip)
    {
        long left = System.Math.Max((long)x, clip.X);
        long top = System.Math.Max((long)y, clip.Y);
        long right = System.Math.Min((long)x + w, (long)clip.X + clip.W);
        long bottom = System.Math.Min((long)y + h, (long)clip.Y + clip.H);
        if (right <= left || bottom <= top) return false;
        x = checked((int)left);
        y = checked((int)top);
        w = checked((int)(right - left));
        h = checked((int)(bottom - top));
        return true;
    }

    private static bool ClipBlit1To1(ref int sx, ref int sy, ref int sw, ref int sh,
                                     ref int dx, ref int dy, (int X, int Y, int W, int H) clip)
    {
        long cl = clip.X, ct = clip.Y, cr = (long)clip.X + clip.W, cb = (long)clip.Y + clip.H;
        long sX = sx, sY = sy, dX = dx, dY = dy, w = sw, h = sh;
        if (dX < cl) { long n = cl - dX; dX = cl; sX += n; w -= n; }
        if (dY < ct) { long n = ct - dY; dY = ct; sY += n; h -= n; }
        w = System.Math.Min(w, cr - dX);
        h = System.Math.Min(h, cb - dY);
        if (w <= 0 || h <= 0) return false;
        sx = checked((int)sX);
        sy = checked((int)sY);
        sw = checked((int)w);
        sh = checked((int)h);
        dx = checked((int)dX);
        dy = checked((int)dY);
        return true;
    }

    /// <summary>SYS3 DirectDraw: blit rect from <paramref name="sourceSlot"/> into <paramref name="destinationSlot"/>
    /// (op 0x011). When <paramref name="useKey"/> is true, respects alpha and colorkey; when false, blends embedded
    /// ACIF alpha without colorkeying if present, otherwise performs a raw opaque copy preserving colorkey pixels.</summary>
    public void DirectBlitSurfaceRect(int sourceSlot, int destinationSlot,
                                      int sx, int sy, int sw, int sh,
                                      int dx, int dy, bool useKey)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip)
            && !ClipBlit1To1(ref sx, ref sy, ref sw, ref sh, ref dx, ref dy, clip))
            return;
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out bool hasEmbeddedAlpha);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || destination == null || sw <= 0 || sh <= 0) return;
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        bool wrote;
        if (useKey)
        {
            long key = _surfaceColorKeys.GetValueOrDefault(sourceSlot, -1);
            wrote = RgbaSurfaceOps.BlitRectAlphaOrKey(source, updated, sx, sy, sw, sh, dx, dy, key);
        }
        else if (hasEmbeddedAlpha)
        {
            wrote = RgbaSurfaceOps.BlitRectAlphaOrKey(source, updated, sx, sy, sw, sh, dx, dy, colorKey: -1);
        }
        else
        {
            wrote = RgbaSurfaceOps.CopyRect(source, updated, sx, sy, sw, sh, dx, dy);
        }
        if (wrote)
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: scaled blit from <paramref name="sourceSlot"/> into <paramref name="destinationSlot"/>
    /// (op 0x00b).</summary>
    public void DirectScaleBlitSurfaceRect(int sourceSlot, int destinationSlot,
                                           int sx, int sy, int sw, int sh,
                                           int dx, int dy, int dw, int dh, bool useKey)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out bool hasEmbeddedAlpha);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || destination == null || sw <= 0 || sh <= 0 || dw <= 0 || dh <= 0) return;
        int clipLeft = 0, clipTop = 0, clipRight = destination.Width, clipBottom = destination.Height;
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip))
        {
            clipLeft = clip.X;
            clipTop = clip.Y;
            clipRight = checked((int)System.Math.Min((long)destination.Width, (long)clip.X + clip.W));
            clipBottom = checked((int)System.Math.Min((long)destination.Height, (long)clip.Y + clip.H));
            if (clipRight <= clipLeft || clipBottom <= clipTop) return;
        }
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        bool wrote;
        if (useKey)
        {
            long key = _surfaceColorKeys.GetValueOrDefault(sourceSlot, -1);
            wrote = RgbaSurfaceOps.ScaleBlitRectAlphaOrKey(source, updated, sx, sy, sw, sh, dx, dy, dw, dh, key,
                clipLeft, clipTop, clipRight, clipBottom);
        }
        else if (hasEmbeddedAlpha)
        {
            wrote = RgbaSurfaceOps.ScaleBlitRectAlphaOrKey(source, updated, sx, sy, sw, sh, dx, dy, dw, dh, colorKey: -1,
                clipLeft, clipTop, clipRight, clipBottom);
        }
        else
        {
            wrote = RgbaSurfaceOps.ScaleCopyRect(source, updated, sx, sy, sw, sh, dx, dy, dw, dh,
                opaqueSource: false, clipLeft, clipTop, clipRight, clipBottom);
        }
        if (wrote)
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: tint/darken a rectangle toward <paramref name="rgb"/> (op 0x01e).</summary>
    public void DirectTintSurfaceRect(int sourceSlot, int destinationSlot,
                                      int x, int y, int w, int h, int alpha, long rgb)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip)
            && !ClipRectInPlace(ref x, ref y, ref w, ref h, clip))
            return;
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out _);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || destination == null || w <= 0 || h <= 0) return;
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        if (RgbaSurfaceOps.TintRect(source, updated, x, y, w, h, alpha, rgb))
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: alpha-blend <paramref name="sourceSlot"/> over <paramref name="bgSlot"/>
    /// into <paramref name="destinationSlot"/> (op 0x01f).</summary>
    public void DirectAlphaBlendSurfaceRect(int sourceSlot, int bgSlot, int destinationSlot,
                                            int sx, int sy, int sw, int sh,
                                            int dx, int dy, int alpha)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip)
            && !ClipBlit1To1(ref sx, ref sy, ref sw, ref sh, ref dx, ref dy, clip))
            return;
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out _);
        RgbaImage? bg = GetRawDirectDrawSurfacePixels(bgSlot, out _) ?? EnsureDirectDrawDestination(bgSlot);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || bg == null || destination == null || sw <= 0 || sh <= 0) return;
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        long key = _surfaceColorKeys.GetValueOrDefault(sourceSlot, -1);
        if (RgbaSurfaceOps.AlphaBlendOver(source, bg, updated, sx, sy, sw, sh, dx, dy, alpha, key))
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: additive-blend <paramref name="sourceSlot"/> over <paramref name="bgSlot"/>
    /// into <paramref name="destinationSlot"/> (op 0x034).</summary>
    public void DirectAdditiveBlendSurfaceRect(int sourceSlot, int bgSlot, int destinationSlot,
                                               int sx, int sy, int sw, int sh,
                                               int dx, int dy, int alpha)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip)
            && !ClipBlit1To1(ref sx, ref sy, ref sw, ref sh, ref dx, ref dy, clip))
            return;
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out _);
        RgbaImage? bg = GetRawDirectDrawSurfacePixels(bgSlot, out _) ?? EnsureDirectDrawDestination(bgSlot);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || bg == null || destination == null || sw <= 0 || sh <= 0) return;
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        long key = _surfaceColorKeys.GetValueOrDefault(sourceSlot, -1);
        if (RgbaSurfaceOps.AdditiveBlendOver(source, bg, updated, sx, sy, sw, sh, dx, dy, alpha, key))
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: ACIF alpha-masked blit (op 0x02d, e.g. SO023.ACI).</summary>
    public void DirectMaskedBlendSurfaceRect(long aciResourceId, int sourceSlot, int bgSlot, int destinationSlot,
                                             int sx, int sy, int sw, int sh, int dx, int dy)
    {
        State.MarkSurfaceContentWritten(destinationSlot);
        AssetEntry? aciEntry = _res?.ResolveAlphaMask(aciResourceId);
        if (aciEntry == null)
        {
            DirectBlitSurfaceRect(sourceSlot, destinationSlot, sx, sy, sw, sh, dx, dy, useKey: true);
            return;
        }
        if (_scene.SurfaceClipRects.TryGetValue(destinationSlot, out var clip)
            && !ClipBlit1To1(ref sx, ref sy, ref sw, ref sh, ref dx, ref dy, clip))
            return;
        AciMask? mask = DecodeAlphaMask(aciEntry);
        if (mask == null) return;
        RgbaImage? source = GetRawDirectDrawSurfacePixels(sourceSlot, out _);
        RgbaImage? bg = GetRawDirectDrawSurfacePixels(bgSlot, out _) ?? EnsureDirectDrawDestination(bgSlot);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || bg == null || destination == null || sw <= 0 || sh <= 0) return;
        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        if (RgbaSurfaceOps.MaskedBlendOver(mask, source, bg, updated, sx, sy, sw, sh, dx, dy))
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
    }

    /// <summary>SYS3 DirectDraw: copy a dirty rectangle from <paramref name="sourceSlot"/> onto primary display slot 0
    /// and request presentation (op 0x015).</summary>
    public void DirectPresentSurfaceRect(int sourceSlot, int x, int y, int w, int h)
    {
        if (sourceSlot != 0)
            DirectBlitSurfaceRect(sourceSlot, 0, x, y, w, h, x, y, useKey: false);
        _scene.DirectDrawLastWrittenSlot = 0;
        RequestPresentation();
    }

    /// <summary>SYS3 DirectDraw: flip/present backbuffer slot 1 onto primary display slot 0 (op 0x00c).</summary>
    public void DirectFlipPrimarySurface()
    {
        if (GetRawDirectDrawSurfacePixels(1, out _) is { } back)
            DirectBlitSurfaceRect(1, 0, 0, 0, back.Width, back.Height, 0, 0, useKey: false);
        _scene.DirectDrawLastWrittenSlot = 0;
        RequestPresentation();
    }

    /// <summary>SYS3 DirectDraw: draw decimal digit atlas glyphs directly onto <paramref name="destinationSlot"/>
    /// (op 0x13b, direct-surface sibling of SYS4's op 0x23b).</summary>
    public bool DrawDecimalGlyphsToSurface(int styleIndex, int value, int destinationSlot,
                                           int x, int y, int digitCapacity, int flags)
    {
        if (!State.TryGetNumericGlyphStyle(styleIndex, out NumericGlyphStyle style)) return false;
        if (digitCapacity <= 0) return true;
        digitCapacity = System.Math.Min(digitCapacity, 64);
        int sourceCellAdvance = unchecked(style.DigitWidth + style.SourceCellSpacing);
        int destinationCellAdvance = unchecked(style.DigitWidth + style.DestinationCellSpacing);
        long remaining = System.Math.Abs((long)value);
        int digitCount = 1;
        for (long n = remaining / 10; n != 0; n /= 10) digitCount++;

        State.MarkSurfaceContentWritten(destinationSlot);
        RgbaImage? source = GetRawDirectDrawSurfacePixels(style.SurfaceSlot, out _);
        RgbaImage? destination = EnsureDirectDrawDestination(destinationSlot);
        if (source == null || destination == null) return true;

        RgbaImage updated = AcquireWritableDirectDrawTarget(destinationSlot, destination, out bool inPlace);
        long key = _surfaceColorKeys.GetValueOrDefault(style.SurfaceSlot, -1);
        bool hasClip = _scene.SurfaceClipRects.TryGetValue(destinationSlot, out var dstClip);
        bool wroteAny = false;

        for (int slot = digitCapacity - 1; slot >= 0; slot--)
        {
            int digit = (int)(remaining % 10);
            int drawX;
            bool draw;
            if ((flags & 0x2) != 0)
            {
                draw = slot == digitCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * slot
                    - (digitCapacity - digitCount) * destinationCellAdvance / 2);
            }
            else if ((flags & 0x4) != 0)
            {
                digitCount--;
                draw = slot == digitCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * digitCount);
            }
            else
            {
                draw = (flags & 0x1) != 0 || slot == digitCapacity - 1 || remaining != 0;
                drawX = unchecked(x + destinationCellAdvance * slot);
            }
            if (draw)
            {
                int srcX = unchecked(style.AtlasX + digit * sourceCellAdvance);
                int srcY = style.AtlasY, gw = style.DigitWidth, gh = style.DigitHeight, dstX = drawX, dstY = y;
                if ((!hasClip || ClipBlit1To1(ref srcX, ref srcY, ref gw, ref gh, ref dstX, ref dstY, dstClip))
                    && RgbaSurfaceOps.BlitRectAlphaOrKey(source, updated, srcX, srcY, gw, gh, dstX, dstY, key))
                    wroteAny = true;
            }
            remaining /= 10;
        }
        if (wroteAny)
        {
            CommitWriteTarget(destinationSlot, updated, inPlace);
            if (destinationSlot == 0)
            {
                _scene.DirectDrawLastWrittenSlot = 0;
                RequestPresentation();
            }
        }
        return true;
    }

    /// <summary>SYS3 DirectDraw (<c>DrawMode=0</c>): pre-register and materialize the three implicit system surfaces
    /// (slot 0 primary, slot 1 backbuffer, slot 2 offscreen backup) as opaque black at canvas size if absent.</summary>
    private void EnsureDirectDrawSystemSurfaces()
    {
        if (_screenWidth <= 0 || _screenHeight <= 0) return;
        for (int slot = 0; slot <= 2; slot++)
        {
            if (!_slotDims.ContainsKey(slot))
                _slotDims[slot] = (_screenWidth, _screenHeight);
            if (!_surfaceImages.ContainsKey(slot) && !_surfaceResources.ContainsKey(slot))
            {
                var blank = new RgbaImage(_screenWidth, _screenHeight,
                    AllocatePixelBytes(checked(_screenWidth * _screenHeight * 4)));
                RgbaSurfaceOps.FillRect(blank, 0, 0, _screenWidth, _screenHeight, 255, 0);
                _surfaceImages[slot] = blank;
                _surfaceCoW.PrivateSlots.Add(slot);
                _surfaceCoW.BumpSlotVersion(slot);
            }
        }
    }

    private RgbaImage? EnsureDirectDrawDestination(int slot)
    {
        if (GetRawDirectDrawSurfacePixels(slot, out _) is { } existing) return existing;
        if (_slotDims.TryGetValue(slot, out var dim) && dim.W > 0 && dim.H > 0)
        {
            var blank = new RgbaImage(dim.W, dim.H, AllocatePixelBytes(checked(dim.W * dim.H * 4)));
            RgbaSurfaceOps.FillRect(blank, 0, 0, dim.W, dim.H, 255, 0);
            _surfaceImages[slot] = blank;
            _surfaceCoW.PrivateSlots.Add(slot);
            _surfaceCoW.BumpSlotVersion(slot);
            return blank;
        }
        if ((slot == 0 || (DrawMode == 0 && slot is 1 or 2)) && _screenWidth > 0 && _screenHeight > 0)
        {
            _slotDims[slot] = (_screenWidth, _screenHeight);
            var sys = new RgbaImage(_screenWidth, _screenHeight,
                AllocatePixelBytes(checked(_screenWidth * _screenHeight * 4)));
            RgbaSurfaceOps.FillRect(sys, 0, 0, _screenWidth, _screenHeight, 255, 0);
            _surfaceImages[slot] = sys;
            _surfaceCoW.PrivateSlots.Add(slot);
            _surfaceCoW.BumpSlotVersion(slot);
            return sys;
        }
        return null;
    }

    private RgbaImage? GetRawDirectDrawSurfacePixels(int slot, out bool hasEmbeddedAlpha)
    {
        if (_surfaceImages.TryGetValue(slot, out RgbaImage? mutable))
        {
            hasEmbeddedAlpha = false;
            return mutable;
        }
        if (_surfaceResources.TryGetValue(slot, out long resourceId)
            && ResolveResIdTexture(resourceId) is { } resolved)
        {
            hasEmbeddedAlpha = HasEmbeddedAlpha(resolved);
            return resolved.Image;
        }
        hasEmbeddedAlpha = false;
        return null;
    }

    private bool HasEmbeddedAlpha(SurfaceTexture texture)
    {
        if (texture.IsDynamic) return HasNonOpaqueAlpha(texture.Image);
        if (_surfaceCoW.DecodedHasEmbeddedAlpha.TryGetValue(texture.AssetId, out bool cached))
            return cached;
        bool hasAlpha = HasNonOpaqueAlpha(texture.Image);
        _surfaceCoW.DecodedHasEmbeddedAlpha[texture.AssetId] = hasAlpha;
        return hasAlpha;
    }

    private static bool HasNonOpaqueAlpha(RgbaImage image)
    {
        byte[] pixels = image.Pixels;
        if (Ome.Engine.Hosting.NativeAcceleration.HasNonOpaqueAlpha is { } nativeCheck)
            return nativeCheck(pixels, pixels.Length);
        if (BitConverter.IsLittleEndian)
        {
            ReadOnlySpan<uint> span = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
            for (int i = 0; i < span.Length; i++)
            {
                if ((span[i] & 0xff00_0000u) != 0xff00_0000u)
                    return true;
            }
            return false;
        }
        for (int i = 3; i < pixels.Length; i += 4)
        {
            if (pixels[i] != 255)
                return true;
        }
        return false;
    }

    private RgbaImage? GetSurfacePixelsInternal(int slot)
        => _surfaceImages.TryGetValue(slot, out var mutable) ? mutable : GetResourceSurfacePixels(slot);

    private RgbaImage? GetResourceSurfacePixels(int slot)
    {
        if (!_surfaceResources.TryGetValue(slot, out long resourceId)) return null;
        var resolved = ResolveResIdTexture(resourceId);
        if (resolved == null) return null;
        long colorKey = _surfaceColorKeys.GetValueOrDefault(slot, -1);
        return ResolveColorKeyedImage(resolved.Value.Image, resolved.Value.AssetId, resolved.Value.IsDynamic, colorKey);
    }

    private RgbaImage ResolveColorKeyedImage(RgbaImage raw, int assetId, bool dynamic, long colorKey)
    {
        if (!BlendMath.HasColorKey(colorKey)) return raw;
        if (dynamic) return WithColorKeyWithRecovery(raw, colorKey);
        var cacheKey = (assetId, colorKey);
        var cache = _surfaceCoW.ColorKeyedImages;
        if (cache.TryGet(cacheKey, out var cached) && cached.IsFrom(raw.Pixels))
            return cached.Image;
        RgbaImage keyed = WithColorKeyWithRecovery(raw, colorKey);
        long bytes = keyed.Pixels.LongLength;
        if (bytes <= cache.BudgetBytes)
        {
            cache.Set(cacheKey, new CachedColorKeyedImage(keyed, new WeakReference<byte[]>(raw.Pixels)), bytes);
            cache.Trim();
        }
        return keyed;
    }

    private RgbaImage WithColorKeyWithRecovery(RgbaImage raw, long colorKey)
    {
        MaybeCompactUnderPressure(raw.Pixels.Length);
        try
        {
            return RgbaSurfaceOps.WithColorKey(raw, colorKey);
        }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            try { return RgbaSurfaceOps.WithColorKey(raw, colorKey); }
            catch (OutOfMemoryException) { return raw; }
        }
    }

    private AciMask? DecodeAlphaMask(AssetEntry aciEntry)
    {
        var cache = _surfaceCoW.AciMasks;
        if (cache.TryGet(aciEntry.PackedId, out AciMask? cached))
            return cached;
        AciMask? mask;
        bool oomFailed = false;
        try { mask = _res!.DecodeAlphaMask(aciEntry); }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            try { mask = _res!.DecodeAlphaMask(aciEntry); }
            catch (OutOfMemoryException ex)
            {
                _print($"ACI decode OOM {aciEntry.Name}: {ex.Message}");
                mask = null;
                oomFailed = true;
            }
            catch (System.Exception ex)
            {
                _print($"ACI decode failed {aciEntry.Name}: {ex.Message}");
                mask = null;
            }
        }
        catch (System.Exception ex)
        {
            _print($"ACI decode failed {aciEntry.Name}: {ex.Message}");
            mask = null;
        }
        if (!oomFailed)
        {
            long bytes = mask?.Alpha.LongLength ?? 0;
            if (bytes <= cache.BudgetBytes)
            {
                cache.Set(aciEntry.PackedId, mask, bytes);
                cache.Trim();
            }
        }
        return mask;
    }

    private bool CanResolveWriteTarget(int slot)
        => _surfaceImages.ContainsKey(slot)
           || GetResourceSurfacePixels(slot) != null
           || (_slotDims.TryGetValue(slot, out var dimensions) && dimensions.W >= 0 && dimensions.H >= 0);

    private bool TryAcquireWriteTarget(int slot, int x, int y, int width, int height,
                                       out RgbaImage? target, out bool inPlace)
    {
        if (_surfaceImages.TryGetValue(slot, out var existing))
        {
            if (x >= existing.Width || y >= existing.Height
                || (long)x + width <= 0 || (long)y + height <= 0)
            {
                target = null;
                inPlace = false;
                return false;
            }
            if (_surfaceCoW.PrivateSlots.Contains(slot))
            {
                target = existing;
                inPlace = true;
                return true;
            }
            target = new RgbaImage(existing.Width, existing.Height, AcquireCoWBuffer(slot, existing, copyPixels: true));
            inPlace = false;
            return true;
        }
        if (GetResourceSurfacePixels(slot) is { } resImg)
        {
            if (x >= resImg.Width || y >= resImg.Height
                || (long)x + width <= 0 || (long)y + height <= 0)
            {
                target = null;
                inPlace = false;
                return false;
            }
            target = new RgbaImage(resImg.Width, resImg.Height, ClonePixelBytes(resImg.Pixels));
            inPlace = false;
            return true;
        }
        if (_slotDims.TryGetValue(slot, out var dimensions) && dimensions.W >= 0 && dimensions.H >= 0)
        {
            if (x >= dimensions.W || y >= dimensions.H
                || (long)x + width <= 0 || (long)y + height <= 0)
            {
                target = null;
                inPlace = false;
                return false;
            }
            target = new RgbaImage(dimensions.W, dimensions.H, AllocatePixelBytes(checked(dimensions.W * dimensions.H * 4)));
            inPlace = false;
            return true;
        }
        target = null;
        inPlace = false;
        return false;
    }

    private RgbaImage? AcquireWriteTarget(int slot, out bool inPlace)
    {
        if (_surfaceImages.TryGetValue(slot, out var existing))
        {
            if (_surfaceCoW.PrivateSlots.Contains(slot))
            {
                inPlace = true;
                return existing;
            }
            inPlace = false;
            return new RgbaImage(existing.Width, existing.Height, AcquireCoWBuffer(slot, existing, copyPixels: true));
        }
        if (GetResourceSurfacePixels(slot) is { } resImg)
        {
            inPlace = false;
            return new RgbaImage(resImg.Width, resImg.Height, ClonePixelBytes(resImg.Pixels));
        }
        if (_slotDims.TryGetValue(slot, out var dimensions) && dimensions.W >= 0 && dimensions.H >= 0)
        {
            inPlace = false;
            return new RgbaImage(dimensions.W, dimensions.H, AllocatePixelBytes(checked(dimensions.W * dimensions.H * 4)));
        }
        inPlace = false;
        return null;
    }

    private RgbaImage AcquireWritableDirectDrawTarget(int slot, RgbaImage resolved, out bool inPlace)
    {
        if (_surfaceImages.TryGetValue(slot, out var current) && ReferenceEquals(current, resolved))
        {
            if (_surfaceCoW.PrivateSlots.Contains(slot))
            {
                inPlace = true;
                return current;
            }
            inPlace = false;
            return new RgbaImage(current.Width, current.Height, AcquireCoWBuffer(slot, current, copyPixels: true));
        }
        inPlace = false;
        return new RgbaImage(resolved.Width, resolved.Height, ClonePixelBytes(resolved.Pixels));
    }

    private bool IsFrameBufferClear(int bufferIndex)
    {
        FrameDescription? frame = (uint)bufferIndex < (uint)_frames.Length ? _frames[bufferIndex] : null;
        return frame == null || (frame.Items.Count == 0 && frame.ScreenTransition == null);
    }

    private void MarkExternallyShared(int slot)
    {
        _surfaceCoW.PrivateSlots.Remove(slot);
        _surfaceCoW.FrameOnlyShared.Remove(slot);
    }

    private void MarkDisplayFrameExposed(int slot, byte[] pixels)
    {
        bool wasPrivate = _surfaceCoW.PrivateSlots.Remove(slot);
        if (_surfaceCoW.InDisplayLowerFrame
            && _scene.ScreenTransition == null
            && _scene.DirectDrawTransitionSource == null)
        {
            if (wasPrivate
                || (_surfaceCoW.FrameOnlyShared.TryGetValue(slot, out var prev)
                    && ReferenceEquals(prev.Pixels, pixels)))
            {
                _surfaceCoW.FrameOnlyShared[slot] = new SurfaceCoWState.FrameExposedBuffer(
                    pixels, _surfaceCoW.LowerFrameGen, _surfaceCoW.CurrentLowerFrameBuffer);
            }
        }
        else
        {
            _surfaceCoW.FrameOnlyShared.Remove(slot);
        }
    }

    // Safe 2-buffer ping-pong CoW buffer acquisition: reuses an alternate byte[] buffer from an already-completed
    // display frame when no screen transition or external snapshot can alias it, avoiding per-frame LOH clones.
    private byte[] AcquireCoWBuffer(int slot, RgbaImage existing, bool copyPixels)
    {
        int neededBytes = existing.Pixels.Length;
        byte[]? reused = null;
        if (_scene.ScreenTransition == null
            && _scene.DirectDrawTransitionSource == null
            && _surfaceCoW.CowBackBuffers.TryGetValue(slot, out var back))
        {
            if (back.Pixels.Length == neededBytes
                && !ReferenceEquals(back.Pixels, existing.Pixels)
                && (back.FrameGen <= _surfaceCoW.LowerFrameGen - 2 || IsFrameBufferClear(back.BufferIndex)))
            {
                reused = back.Pixels;
                _surfaceCoW.CowBackBuffers.Remove(slot);
            }
            else if (back.Pixels.Length != neededBytes)
            {
                _surfaceCoW.CowBackBuffers.Remove(slot);
            }
        }
        else if (_scene.ScreenTransition != null || _scene.DirectDrawTransitionSource != null)
        {
            _surfaceCoW.CowBackBuffers.Remove(slot);
        }

        if (_surfaceCoW.FrameOnlyShared.Remove(slot, out var exposed)
            && ReferenceEquals(exposed.Pixels, existing.Pixels)
            && _scene.ScreenTransition == null
            && _scene.DirectDrawTransitionSource == null)
        {
            _surfaceCoW.CowBackBuffers[slot] = exposed;
        }

        if (reused != null)
        {
            if (copyPixels)
                System.Buffer.BlockCopy(existing.Pixels, 0, reused, 0, neededBytes);
            else
                ZeroPixelBytes(reused);
            return reused;
        }

        return copyPixels ? ClonePixelBytes(existing.Pixels) : AllocatePixelBytes(neededBytes);
    }

    private void CommitWriteTarget(int slot, RgbaImage target, bool inPlace)
    {
        RgbaImage finalImage = KeepOpaque(slot, target);
        if (!inPlace) _surfaceImages[slot] = finalImage;
        _surfaceCoW.PrivateSlots.Add(slot);
        _surfaceCoW.BumpSlotVersion(slot);
    }

    private static string SurfaceName(int slot)
        => (uint)slot < (uint)SurfaceSlotNames.Length
            ? SurfaceSlotNames[slot] ??= $"<surface:{slot}>"
            : $"<surface:{slot}>";

    private static string MovieMaskSurfaceName(int slot)
        => (uint)slot < (uint)MovieMaskSlotNames.Length
            ? MovieMaskSlotNames[slot] ??= $"<movie-mask:{slot}>"
            : $"<movie-mask:{slot}>";

    /// <summary>Record a surface's size without pixels (a movie's before its first frame).</summary>
    public void SetSurfaceSize(int slot, int width, int height) => _slotDims[slot] = (width, height);

    /// <summary>Forget a surface's size (a movie that failed to start).</summary>
    public void ForgetSurfaceSize(int slot) => _slotDims.Remove(slot);

    /// <summary>The surface's size, if it has one.</summary>
    public bool TryGetSurfaceSize(int slot, out (int W, int H) size) => _slotDims.TryGetValue(slot, out size);

    // ---- texture resolution ----

    /// <summary>Resolve a resource through universal packed addressing and decode it from the loose-first asset
    /// store; a movie resource resolves to its playing frame, or to nothing.</summary>
    public SurfaceTexture? ResolveResIdTexture(long resId)
    {
        if (_movies.TryResolveResource(resId, out var movie) && movie != null)
            return new SurfaceTexture(movie.Image, movie.Name, movie.AssetId, true);
        // Movie payloads use the same .AGF extension as still images. Do not misclassify the MPEG program stream
        // before its first frame or during the cleanup frame after its surface binding is detached. Packed catalog
        // identity is immutable, so a resource which entered the typed movie path remains a movie even when it has
        // no live playback.
        if (_movies.IsKnownMovieResource(resId)) return null;
        var asset = _res?.ResolveTexture(resId);
        var image = asset != null ? Decode(asset) : null;
        return asset != null && image != null ? new SurfaceTexture(image, asset.Name, asset.PackedId, false) : null;
    }

    /// <summary>What a surface shows: a movie mask's capture, a movie's frame, its own pixels, or its resource.
    /// A movie bound without a frame shows nothing. Exposing a surface's own pixels marks its buffer shared so any
    /// later write clones once instead of mutating the snapshot handed to a frame.</summary>
    public SurfaceTexture? ResolveSurfaceTexture(int surfaceSlot, long fallbackResourceId)
    {
        if (surfaceSlot == DirectDrawTransitionSnapshotSlot && _scene.DirectDrawTransitionSource is { } snapshot)
            return new SurfaceTexture(snapshot, "<directdraw-transition-source>",
                                      int.MinValue + DirectDrawTransitionSnapshotSlot, true);
        if (_movies.IsMaskedSurface(surfaceSlot))
            if (_surfaceImages.TryGetValue(surfaceSlot, out var masked))
            {
                MarkDisplayFrameExposed(surfaceSlot, masked.Pixels);
                return new SurfaceTexture(masked, MovieMaskSurfaceName(surfaceSlot), int.MinValue + surfaceSlot, true,
                                          _surfaceCoW.GetSlotVersion(surfaceSlot));
            }
        if (_movies.TryResolveSurface(surfaceSlot, out var movie) && movie != null)
            return new SurfaceTexture(movie.Image, movie.Name, movie.AssetId, true);
        if (_movies.IsBound(surfaceSlot)) return null;
        if (_surfaceImages.TryGetValue(surfaceSlot, out var surface))
        {
            MarkDisplayFrameExposed(surfaceSlot, surface.Pixels);
            return new SurfaceTexture(surface, SurfaceName(surfaceSlot), int.MinValue + surfaceSlot, true,
                                      _surfaceCoW.GetSlotVersion(surfaceSlot));
        }
        if (fallbackResourceId == 0) return null;
        SurfaceTexture? resolved = ResolveResIdTexture(fallbackResourceId);
        if (resolved is { } tex
            && _surfaceResources.TryGetValue(surfaceSlot, out long currentResourceId)
            && currentResourceId == fallbackResourceId
            && (!_slotDims.TryGetValue(surfaceSlot, out var existingDims) || (existingDims.W == 0 && existingDims.H == 0)))
            _slotDims[surfaceSlot] = (tex.Image.Width, tex.Image.Height);
        return resolved;
    }

    /// <summary>Display-only texture resolution: when an immutable catalog texture is already resident in the GPU
    /// renderer's VRAM cache, returns its dimensions without decoding RGBA bytes onto the managed heap.</summary>
    internal ResolvedFrameTexture? ResolveDisplayResIdTexture(long resId, long colorKey)
    {
        if (_movies.TryResolveResource(resId, out var movie) && movie != null)
            return new ResolvedFrameTexture(movie.Image, movie.Name, movie.AssetId, IsDynamic: true,
                                            movie.Image.Width, movie.Image.Height);
        if (_movies.IsKnownMovieResource(resId)) return null;
        AssetEntry? asset = _res?.ResolveTexture(resId);
        if (asset == null) return null;
        if (_gpuStaticTextures is { } gpu
            && gpu.TryGetResidentStaticTexture(asset.PackedId, colorKey, out int gw, out int gh))
            return new ResolvedFrameTexture(null, asset.Name, asset.PackedId, IsDynamic: false, gw, gh);
        RgbaImage? image = Decode(asset);
        return image != null
            ? new ResolvedFrameTexture(image, asset.Name, asset.PackedId, IsDynamic: false, image.Width, image.Height)
            : null;
    }

    internal ResolvedFrameTexture? ResolveDisplaySurfaceTexture(int surfaceSlot, long fallbackResourceId, long colorKey)
    {
        if (surfaceSlot == DirectDrawTransitionSnapshotSlot && _scene.DirectDrawTransitionSource is { } snapshot)
            return new ResolvedFrameTexture(snapshot, "<directdraw-transition-source>",
                                            int.MinValue + DirectDrawTransitionSnapshotSlot, IsDynamic: true,
                                            snapshot.Width, snapshot.Height);
        if (_movies.IsMaskedSurface(surfaceSlot))
            if (_surfaceImages.TryGetValue(surfaceSlot, out var masked))
            {
                MarkDisplayFrameExposed(surfaceSlot, masked.Pixels);
                return new ResolvedFrameTexture(masked, MovieMaskSurfaceName(surfaceSlot), int.MinValue + surfaceSlot,
                                                IsDynamic: true, masked.Width, masked.Height,
                                                ContentVersion: _surfaceCoW.GetSlotVersion(surfaceSlot));
            }
        if (_movies.TryResolveSurface(surfaceSlot, out var movie) && movie != null)
            return new ResolvedFrameTexture(movie.Image, movie.Name, movie.AssetId, IsDynamic: true,
                                            movie.Image.Width, movie.Image.Height);
        if (_movies.IsBound(surfaceSlot)) return null;
        if (_surfaceImages.TryGetValue(surfaceSlot, out var surface))
        {
            MarkDisplayFrameExposed(surfaceSlot, surface.Pixels);
            return new ResolvedFrameTexture(surface, SurfaceName(surfaceSlot), int.MinValue + surfaceSlot,
                                            IsDynamic: true, surface.Width, surface.Height,
                                            ContentVersion: _surfaceCoW.GetSlotVersion(surfaceSlot));
        }
        if (fallbackResourceId == 0) return null;
        ResolvedFrameTexture? resolved = ResolveDisplayResIdTexture(fallbackResourceId, colorKey);
        if (resolved is { } tex
            && _surfaceResources.TryGetValue(surfaceSlot, out long currentResourceId)
            && currentResourceId == fallbackResourceId
            && (!_slotDims.TryGetValue(surfaceSlot, out var existingDims) || (existingDims.W == 0 && existingDims.H == 0)))
            _slotDims[surfaceSlot] = (tex.Width, tex.Height);
        return resolved;
    }

    /// <summary>The packed resource id surface <paramref name="slot"/> loaded, or null when it loaded none (released,
    /// created blank, or given pixels from outside).</summary>
    public long? SurfaceResource(int slot)
    {
        return _surfaceResources.TryGetValue(slot, out long resourceId) ? resourceId : null;
    }

    /// <summary>The slots holding a surface (pixels or a loaded resource), for the timeline.</summary>
    public int[] LiveSurfaceSlots()
    {
        var slots = new SortedSet<int>();
        slots.UnionWith(_surfaceImages.Keys);
        slots.UnionWith(_surfaceResources.Keys);
        return slots.ToArray();
    }

    /// <summary>Drops the decoded images, so each is read again when next drawn: after a language switch, its
    /// language assets apply from the next load (localization spec §12).</summary>
    public void ForgetDecodedImages()
    {
        InvalidateLoweredPrefixCache();
        _images.Clear();
        _surfaceCoW.DecodedHasEmbeddedAlpha.Clear();
        _oomDecodeRetryAfterMs.Clear();
        _surfaceCoW.ColorKeyedImages.Clear();
        _surfaceCoW.AciMasks.Clear();
        _res?.ClearPictureCheckCache();
        _gpuStaticTextures?.InvalidateStaticTextures();
    }

    /// <summary>The bytes and count of the decoded catalog images, colour-keyed copies, and ACI masks kept.</summary>
    public long DecodedImageBytes => _images.Bytes;
    public int DecodedImageCount => _images.Count;
    public long ColorKeyedImageBytes => _surfaceCoW.ColorKeyedImages.Bytes;
    public int ColorKeyedImageCount => _surfaceCoW.ColorKeyedImages.Count;
    public long DecodedAlphaMaskBytes => _surfaceCoW.AciMasks.Bytes;
    public int DecodedAlphaMaskCount => _surfaceCoW.AciMasks.Count;

    private RgbaImage? Decode(AssetEntry asset)
    {
        if (_images.TryGet(asset.PackedId, out var cached)) return cached;
        if (IsOomDecodeBackedOff(asset.PackedId)) return null;
        RgbaImage? image;
        bool oomFailed = false;
        try
        {
            image = _res!.DecodeTexture(asset);
        }
        catch (OutOfMemoryException)
        {
            RecoverMemoryPressure();
            try
            {
                image = _res!.DecodeTexture(asset);
            }
            catch (OutOfMemoryException e)
            {
                _print($"AGF decode OOM {asset.Name}: {e.Message}");
                image = null;
                oomFailed = true;
            }
            catch (System.Exception e)
            {
                _print($"AGF decode failed {asset.Name}: {e.Message}");
                image = null;
            }
        }
        catch (System.Exception e)
        {
            _print($"AGF decode failed {asset.Name}: {e.Message}");
            image = null;
        }
        if (!oomFailed)
        {
            ClearOomDecodeBackoff(asset.PackedId);
            _images.Set(asset.PackedId, image, image?.Pixels.LongLength ?? 0);
            _images.Trim();
        }
        else
        {
            NoteOomDecodeFailure(asset.PackedId);
        }
        return image;
    }
}
