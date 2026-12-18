using System.Buffers;
using System.Text;
using Ome.Engine.Sys4;
using Ome.Engine.Text;

namespace Ome.NativeHost;

/// <summary>
/// Portable FreeType2-backed glyph mask rasterizer implementing OpenMaidEngine's full text device contracts
/// (IIdentifiedGlyphMaskRasterizer, IGameFontRasterizer, ILanguageFontRasterizer, IFontMetricsProbe).
/// Applies GdiGlyphRealization and VerticalGlyphs in C# so AGE text layout, ruby, shadows, and outlines match native.
/// </summary>
internal sealed unsafe class CallbackGlyphRasterizer :
    IIdentifiedGlyphMaskRasterizer, IGameFontRasterizer, ILanguageFontRasterizer, IFontMetricsProbe
{
    private readonly OmeHostCallbacks _cbs;
    private readonly Action<int, string> _log;
    private readonly object _gate = new();
    private const int MaxScratchCovBytes = 1024 * 1024;
    private readonly Dictionary<string, (int FontId, OpenTypeFace? Face)> _gameFonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _faceUtf8Cache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _loggedOpenTypeFallback = new(StringComparer.OrdinalIgnoreCase);
    private byte[] _scratchCov = new byte[256 * 256];
    private Func<string, IReadOnlyList<string>?>? _languageFonts;
    private volatile bool _preferScOverride;

    public void SetPreferScOverride(bool preferSc) => _preferScOverride = preferSc;

    public GlyphRasterizerBackendInfo BackendInfo { get; } = new(
        "portable-freetype2-sdl",
        "FreeType2 CJK/JP portable rasterizer",
        GlyphRasterPolicy.PortableUnicode,
        NativePixelExact: false,
        "FreeType2 coverage (0..16) + GdiGlyphRealization metrics");

    public CallbackGlyphRasterizer(OmeHostCallbacks cbs, Action<int, string> log)
    {
        _cbs = cbs;
        _log = log;
    }

    public void AddGameFont(string faceName, byte[] fontFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(faceName);
        ArgumentNullException.ThrowIfNull(fontFile);
        OpenTypeFace? face = null;
        try
        {
            face = OpenTypeFace.ReadData(fontFile, $"catalog font {faceName}")[0];
        }
        catch (Exception error)
        {
            _log(1, $"[text] game font {faceName} OpenType parse warning: {error.Message}");
        }

        int fontId = -1;
        if (_cbs.FontRegisterMemory != null)
        {
            byte[] faceUtf8 = Encoding.UTF8.GetBytes(faceName + "\0");
            fixed (byte* pName = faceUtf8)
            fixed (byte* pData = fontFile)
            {
                fontId = _cbs.FontRegisterMemory(pName, pData, fontFile.Length);
            }
        }
        lock (_gate)
        {
            _gameFonts[faceName] = (fontId, face);
        }
    }

    public void UseLanguageFonts(Func<string, IReadOnlyList<string>?>? fontsFor)
    {
        lock (_gate)
        {
            _languageFonts = fontsFor;
        }
    }

    public GlyphMask Rasterize(GlyphRasterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_gate)
        {
            if (request.Vertical)
            {
                var horiz = Realize(request with { Vertical = false });
                return VerticalGlyphs.FromHorizontal(horiz.Mask, request);
            }
            return Realize(request).Mask;
        }
    }

    public FontProbeMetrics Measure(string faceName, int pixelHeight, int width, int weight, ushort code)
        => MeasureCore(faceName, pixelHeight, width, weight, code);

    public FontProbeMetrics MeasureReference(int pixelHeight, int width, int weight, ushort code)
        => MeasureCore(AspectFontRealization.ReferenceFace, pixelHeight, width, weight, code);

    public EnumeratedFontFamily? Replacement(string faceName) => null;

    private FontProbeMetrics MeasureCore(string faceName, int pixelHeight, int width, int weight, ushort code)
    {
        byte[] bytes = code <= 0xff ? [(byte)code] : [(byte)(code >> 8), (byte)code];
        string text = Sys4TextEncoding.ActiveCodePage == 65001
            ? Sys4TextEncoding.DecodeCp932Bytes(bytes)
            : Sys4TextEncoding.Replacing.GetString(bytes);
        int scalar = text.Length > 0 && Rune.DecodeFromUtf16(text, out Rune rune, out _) == OperationStatus.Done
            ? rune.Value
            : ' ';
        var req = new GlyphRasterRequest(faceName, pixelHeight, width, weight, scalar, code,
                                         GlyphRasterPolicy.PortableUnicode, antialias: true);
        lock (_gate)
        {
            var (mask, face, simulated) = Realize(req);
            if (face != null)
            {
                try
                {
                    int glyph = face.GlyphIndex(req.UnicodeScalar);
                    return GdiGlyphRealization.Measure(mask, face, req, simulated, glyph);
                }
                catch (Exception error) when (error is ArgumentOutOfRangeException or OverflowException
                                              or InvalidDataException or IndexOutOfRangeException)
                {
                    if (_loggedOpenTypeFallback.Add(faceName))
                        _log(1, $"[text] game font {faceName} OpenType measure fallback: {error.Message}");
                }
            }
            return GdiGlyphRealization.Measure(mask, null, req, simulated, 0);
        }
    }

    private (GlyphMask Mask, OpenTypeFace? Face, bool SimulatedBold) Realize(GlyphRasterRequest request)
    {
        var (natural, face) = RasterizeNatural(request);
        // FreeType applies FT_GlyphSlot_Embolden for weight >= 600; only synthesize bold when no native rasterizer ran.
        bool simulated = _cbs.FontRasterize == null && request.Weight >= 700;
        GlyphMask mask;
        try
        {
            mask = GdiGlyphRealization.Draw(natural, face, request, simulated);
        }
        catch (Exception error) when (face != null && (error is ArgumentOutOfRangeException or OverflowException
                                       or InvalidDataException or IndexOutOfRangeException))
        {
            if (_loggedOpenTypeFallback.Add(request.FontFace))
                _log(1, $"[text] game font {request.FontFace} OpenType draw fallback: {error.Message}");
            face = null;
            mask = GdiGlyphRealization.Draw(natural, null, request, simulated);
        }
        if (face == null && IsMonospacedFallbackFace(request.FontFace))
            mask = FitMonospacedFallbackMask(mask, request);
        return (mask, face, simulated);
    }

    internal static bool IsMonospacedFallbackFace(string? fontFace)
    {
        if (string.IsNullOrWhiteSpace(fontFace)) return false;
        ReadOnlySpan<char> name = fontFace.AsSpan().Trim();
        if (name.Length > 0 && name[0] == '@')
            name = name[1..].TrimStart();
        if (name.IsEmpty) return false;

        // Explicitly exclude proportional variants (ＭＳ Ｐゴシック, MS PGothic, PMingLiU, etc.).
        if (name.StartsWith("ＭＳ Ｐ", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("ＭＳ　Ｐ", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("ＭＳＰ", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("MS P", StringComparison.OrdinalIgnoreCase)
            || name.Equals("PMingLiU", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("PMingLiU-", StringComparison.OrdinalIgnoreCase))
            return false;

        return name.Equals("ＭＳ ゴシック", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ＭＳ　ゴシック", StringComparison.OrdinalIgnoreCase)
            || name.Equals("MS Gothic", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ＭＳ 明朝", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ＭＳ　明朝", StringComparison.OrdinalIgnoreCase)
            || name.Equals("MS Mincho", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ＭＳゴシック", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ＭＳ明朝", StringComparison.OrdinalIgnoreCase)
            || name.Equals("FixedSys", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Terminal", StringComparison.OrdinalIgnoreCase)
            || name.Equals("SimSun", StringComparison.OrdinalIgnoreCase)
            || name.Equals("NSimSun", StringComparison.OrdinalIgnoreCase)
            || name.Equals("MingLiU", StringComparison.OrdinalIgnoreCase);
    }

    internal static GlyphMask FitMonospacedFallbackMask(GlyphMask mask, GlyphRasterRequest request)
    {
        int halfCell = request.RequestedWidth != 0
            ? Math.Abs(request.RequestedWidth)
            : Math.Max(1, request.PixelHeight / 2);
        int cells = CharacterCells.HalfCells(request);
        int targetAdvance = Math.Max(1, cells * halfCell);

        GlyphMask fitted = mask;
        if (fitted.Width > targetAdvance)
        {
            double narrowScale = (double)targetAdvance / fitted.Width;
            while (Math.Ceiling(fitted.Width * narrowScale) > targetAdvance)
                narrowScale = Math.BitDecrement(narrowScale);
            fitted = GlyphMaskNarrowing.Resize(fitted, narrowScale);
        }

        int originX = Math.Clamp(fitted.OriginX, 0, Math.Max(0, targetAdvance - fitted.Width));
        int cellWidth = Math.Max(fitted.Width, targetAdvance);
        if (fitted.OriginX == originX && fitted.CellAdvanceX == targetAdvance && fitted.CellWidth == cellWidth)
            return fitted;

        return new GlyphMask(
            fitted.Width,
            fitted.Height,
            fitted.Stride,
            originX,
            fitted.OriginY,
            targetAdvance,
            fitted.CellAdvanceY,
            cellWidth,
            fitted.CellHeight,
            fitted.Coverage.Span,
            fitted.Ascent,
            fitted.Monochrome);
    }

    private (GlyphMask Mask, OpenTypeFace? Face) RasterizeNatural(GlyphRasterRequest request)
    {
        bool raw = Sys4TextEncoding.TryGetRawCode(request.UnicodeScalar, out int rawCode);
        if (raw || request.UnicodeScalar is < 0x20 or 0x7f)
        {
            int cellW = (raw && rawCode > 0xff) ? request.PixelHeight : Math.Max(1, request.PixelHeight / 2);
            int ascent = (int)Math.Round(request.PixelHeight * 0.85);
            return (new GlyphMask(0, 0, 0, 0, 0, cellW, 0, cellW, request.PixelHeight,
                                  ReadOnlySpan<byte>.Empty, ascent, monochrome: !request.Antialias), null);
        }

        int fontId = SelectFontId(request.FontFace, out OpenTypeFace? otFace);
        if (_cbs.FontRasterize == null)
        {
            int adv = request.UnicodeScalar >= 0x80 ? request.PixelHeight : Math.Max(1, request.PixelHeight / 2);
            return (new GlyphMask(0, 0, 0, 0, 0, adv, 0, adv, request.PixelHeight,
                                  ReadOnlySpan<byte>.Empty, (int)Math.Round(request.PixelHeight * 0.85),
                                  monochrome: !request.Antialias), otFace);
        }

        byte[] faceUtf8 = GetFaceUtf8(request.FontFace);
        bool preferSc = _preferScOverride || Sys4TextEncoding.IsWordMaiActive || Sys4TextEncoding.ActiveCodePage is 936 or 65001;
        // Bit 0: antialias, Bit 1: prefer SC fallback when embedded GameFont misses a glyph, Bit 2: explicit flag present
        int rasterFlags = (request.Antialias ? 1 : 0) | (preferSc ? 2 : 0) | 4;
        int w = 0, h = 0, ox = 0, oy = 0, advX = 0, asc = 0, desc = 0;
        int ok;
        fixed (byte* pFace = faceUtf8)
        fixed (byte* pCov = _scratchCov)
        {
            ok = _cbs.FontRasterize(
                fontId, pFace, request.PixelHeight, request.Weight,
                request.UnicodeScalar, rasterFlags,
                &w, &h, &ox, &oy, &advX, &asc, &desc,
                pCov, _scratchCov.Length);
        }

        if (ok == -2 && w > 0 && h > 0)
        {
            long required = (long)w * h;
            if (required > _scratchCov.Length && required <= MaxScratchCovBytes)
            {
                int nextCap = (int)Math.Min(MaxScratchCovBytes, Math.Max(required, (long)_scratchCov.Length * 2));
                _scratchCov = new byte[nextCap];
                w = h = ox = oy = advX = asc = desc = 0;
                fixed (byte* pFace = faceUtf8)
                fixed (byte* pCov = _scratchCov)
                {
                    ok = _cbs.FontRasterize(
                        fontId, pFace, request.PixelHeight, request.Weight,
                        request.UnicodeScalar, rasterFlags,
                        &w, &h, &ox, &oy, &advX, &asc, &desc,
                        pCov, _scratchCov.Length);
                }
            }
        }

        if (ok <= 0 || w < 0 || h < 0 || (long)w * h > _scratchCov.Length)
        {
            int fallbackAdv = request.UnicodeScalar >= 0x80 ? request.PixelHeight : Math.Max(1, request.PixelHeight / 2);
            return (new GlyphMask(0, 0, 0, 0, 0, fallbackAdv, 0, fallbackAdv, request.PixelHeight,
                                  ReadOnlySpan<byte>.Empty, (int)Math.Round(request.PixelHeight * 0.85),
                                  monochrome: !request.Antialias), otFace);
        }

        int len = w * h;
        // Clamp and trim directly from _scratchCov into one final allocation.
        if (!request.Antialias)
        {
            for (int i = 0; i < len; i++) _scratchCov[i] = _scratchCov[i] >= 8 ? (byte)16 : (byte)0;
        }
        else
        {
            for (int i = 0; i < len; i++) if (_scratchCov[i] > 16) _scratchCov[i] = 16;
        }

        byte[] cov;
        (cov, w, h, ox, oy) = ExtractTrimmed(_scratchCov, w, h, ox, oy);
        int cellHeight = Math.Max(request.PixelHeight, asc + desc);
        if (asc <= 0) asc = (int)Math.Round(request.PixelHeight * 0.85);
        int cellWidth = Math.Max(w, advX);
        return (new GlyphMask(w, h, w, ox, oy, advX, 0, cellWidth, cellHeight,
                              cov, asc, monochrome: !request.Antialias), otFace);
    }

    private byte[] GetFaceUtf8(string faceName)
    {
        if (!_faceUtf8Cache.TryGetValue(faceName, out byte[]? utf8))
        {
            int byteCount = Encoding.UTF8.GetByteCount(faceName);
            utf8 = new byte[byteCount + 1];
            Encoding.UTF8.GetBytes(faceName, utf8);
            _faceUtf8Cache[faceName] = utf8;
        }
        return utf8;
    }

    private int SelectFontId(string faceName, out OpenTypeFace? face)
    {
        if (_gameFonts.TryGetValue(faceName, out var entry) && entry.FontId >= 4)
        {
            face = entry.Face;
            return entry.FontId;
        }
        face = null;
        bool preferSc = _preferScOverride || Sys4TextEncoding.IsWordMaiActive || Sys4TextEncoding.ActiveCodePage is 936 or 65001;
        bool isSerif = faceName.Contains("明朝", StringComparison.OrdinalIgnoreCase)
            || faceName.Contains("Mincho", StringComparison.OrdinalIgnoreCase)
            || faceName.Contains("Serif", StringComparison.OrdinalIgnoreCase)
            || faceName.Contains("宋体", StringComparison.OrdinalIgnoreCase);
        if (preferSc)
            return isSerif ? 3 : 2; // 2 = SC sans/gothic, 3 = SC serif/mincho
        return isSerif ? 1 : 0; // 0 = JP sans/gothic, 1 = JP serif/mincho
    }

    private static (byte[] Coverage, int Width, int Height, int OriginX, int OriginY) ExtractTrimmed(
        byte[] scratch, int width, int height, int originX, int originY)
    {
        if (width <= 0 || height <= 0) return ([], 0, 0, 0, 0);
        int left = width, right = -1, top = height, bottom = -1;
        for (int y = 0; y < height; y++)
        {
            int rowStart = y * width;
            for (int x = 0; x < width; x++)
            {
                if (scratch[rowStart + x] == 0) continue;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                if (y > bottom) bottom = y;
            }
        }
        if (right < left) return ([], 0, 0, 0, 0);
        int newW = right - left + 1, newH = bottom - top + 1;
        byte[] trimmed = new byte[newW * newH];
        if (left == 0 && newW == width)
        {
            Buffer.BlockCopy(scratch, top * width, trimmed, 0, newW * newH);
        }
        else
        {
            for (int y = 0; y < newH; y++)
                Buffer.BlockCopy(scratch, (top + y) * width + left, trimmed, y * newW, newW);
        }
        return (trimmed, newW, newH, originX + left, originY - top);
    }
}
