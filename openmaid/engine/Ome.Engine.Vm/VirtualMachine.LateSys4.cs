using System.Buffers;
using System.Text;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Text;

namespace Ome.Engine.Vm;

/// <summary>
/// Late-SYS4 AGE 4.82J / 4.85S (Tenmei no Conquista, Amayui Labyrinth Meister) opcodes:
/// Direct2D/DirectWrite vector/text drawing lowered onto OpenMaid mutable surfaces, XInput mode,
/// AGF cursor loading, texture lock stubs, and XAudio2 DSP / voice lip-sync metering.
/// </summary>
public sealed partial class VirtualMachine
{
    // Dedicated internal surface slot pool outside AGE's 0..999 script slots (and outside 1000..1999 snapshot/DirectDraw
    // sentinel range) so D2D/DWrite surfaces never collide with script-managed textures.
    internal const int D2DSurfacePoolStart = 2048;
    internal const int D2DSurfacePoolCount = 96;

    internal static bool IsD2DSurfacePoolSlot(long slot)
        => slot >= D2DSurfacePoolStart && slot < D2DSurfacePoolStart + D2DSurfacePoolCount;
    private static readonly SearchValues<char> LineBreaks = SearchValues.Create("\r\n");

    private enum D2DBrushKind { Solid, Radial, Bitmap }
    private enum D2DResourceKind { Brush, Format, Layout }

    private sealed record D2DGradientStop(float Pos, byte Alpha, int Rgb);

    private sealed class D2DBrush
    {
        public D2DBrushKind Kind;
        public byte Alpha = 255;
        public int Rgb;
        public D2DGradientStop[] Stops = [];
        public float Cx, Cy, OffX, OffY, Rx, Ry;
        public int BitmapSurfaceSlot = -1;
    }

    private sealed class DWriteFormat
    {
        public string FontFamily = ImmediateSurfaceTextRenderer.DefaultFontFace;
        public float FontSize = 20f;
        public int Weight = 400;
        public int TextAlign;
        public int ParagraphAlign;
    }

    private sealed class DWriteLayout
    {
        public int FormatId;
        public float MaxW;
        public float MaxH;
        public string Text = "";
    }

    private sealed class LateSys4D2DState
    {
        public readonly Dictionary<int, D2DBrush> Brushes = new();
        public readonly Dictionary<int, DWriteFormat> Formats = new();
        public readonly Dictionary<int, DWriteLayout> Layouts = new();
        public readonly Dictionary<int, List<D2DResourceKind>> ResourceOrder = new();
        public readonly Dictionary<long, int> ObjectSurfaceSlots = new();
        public readonly Dictionary<int, long> SlotOwners = new();
        public int NextPoolIndex;
        public bool SweptOrphanPoolOnInit;

        public void Reset()
        {
            Brushes.Clear();
            Formats.Clear();
            Layouts.Clear();
            ResourceOrder.Clear();
            ObjectSurfaceSlots.Clear();
            SlotOwners.Clear();
            NextPoolIndex = 0;
            SweptOrphanPoolOnInit = false;
        }

        public void TrackResource(int id, D2DResourceKind kind)
        {
            if (!ResourceOrder.TryGetValue(id, out var order))
            {
                order = new List<D2DResourceKind>(2);
                ResourceOrder[id] = order;
            }
            order.Remove(kind);
            order.Add(kind);
        }

        public void ReleaseResource(int id)
        {
            if (ResourceOrder.TryGetValue(id, out var order) && order.Count > 0)
            {
                D2DResourceKind kind = order[^1];
                order.RemoveAt(order.Count - 1);
                if (order.Count == 0) ResourceOrder.Remove(id);
                switch (kind)
                {
                    case D2DResourceKind.Brush: Brushes.Remove(id); break;
                    case D2DResourceKind.Format: Formats.Remove(id); break;
                    case D2DResourceKind.Layout: Layouts.Remove(id); break;
                }
                return;
            }
            Brushes.Remove(id);
            Formats.Remove(id);
            Layouts.Remove(id);
        }

        /// <summary>Reclaims D2D pool surfaces whose owning retained object has been erased or rebound elsewhere,
        /// as well as any orphaned surfaces left over from a previous scene reset (op 0x9).</summary>
        public void SweepDeadSurfaceSlots(GfxState gfx, Graphics graphics)
        {
            if (!SweptOrphanPoolOnInit)
            {
                SweptOrphanPoolOnInit = true;
                int poolEnd = D2DSurfacePoolStart + D2DSurfacePoolCount;
                foreach (int liveSlot in graphics.LiveSurfaceSlots())
                {
                    if (liveSlot >= D2DSurfacePoolStart && liveSlot < poolEnd && !SlotOwners.ContainsKey(liveSlot))
                        graphics.ReleaseSurface(liveSlot);
                }
            }
            if (SlotOwners.Count == 0) return;

            List<int>? deadSlots = null;
            foreach (var pair in SlotOwners)
            {
                if (!gfx.TryGetSourceSlot(pair.Value, out int boundSlot) || boundSlot != pair.Key)
                    (deadSlots ??= new List<int>()).Add(pair.Key);
            }
            if (deadSlots == null) return;
            foreach (int slot in deadSlots)
            {
                long oldOwner = SlotOwners[slot];
                SlotOwners.Remove(slot);
                if (ObjectSurfaceSlots.TryGetValue(oldOwner, out int recordedSlot) && recordedSlot == slot)
                    ObjectSurfaceSlots.Remove(oldOwner);
                graphics.ReleaseSurface(slot);
            }
        }

        public int AllocateSurfaceSlot(long gfxObj, GfxState gfx, Graphics graphics)
        {
            SweepDeadSurfaceSlots(gfx, graphics);

            if (ObjectSurfaceSlots.TryGetValue(gfxObj, out int existing)
                && SlotOwners.TryGetValue(existing, out long owner)
                && owner == gfxObj)
                return existing;

            for (int probe = 0; probe < D2DSurfacePoolCount; probe++)
            {
                int idx = (NextPoolIndex + probe) % D2DSurfacePoolCount;
                int candidate = D2DSurfacePoolStart + idx;
                if (!SlotOwners.ContainsKey(candidate))
                {
                    NextPoolIndex = (idx + 1) % D2DSurfacePoolCount;
                    ObjectSurfaceSlots[gfxObj] = candidate;
                    SlotOwners[candidate] = gfxObj;
                    return candidate;
                }
            }

            // All slots are live: wrap round-robin and evict the previous owner from ObjectSurfaceSlots so the
            // evicted handle does not retain a stale alias to the overwritten surface.
            int slot = D2DSurfacePoolStart + (NextPoolIndex++ % D2DSurfacePoolCount);
            if (SlotOwners.TryGetValue(slot, out long evictedOwner)
                && ObjectSurfaceSlots.TryGetValue(evictedOwner, out int evictedSlot)
                && evictedSlot == slot)
                ObjectSurfaceSlots.Remove(evictedOwner);
            ObjectSurfaceSlots[gfxObj] = slot;
            SlotOwners[slot] = gfxObj;
            return slot;
        }
    }

    private float ReadFloatAtAddress(VmAddress baseAddr, int index)
    {
        VmAddress cell = baseAddr.Offset(index);
        if (cell.Space is VmAddressSpace.GlobalFloat or VmAddressSpace.LocalFloat)
            return BitConverter.Int32BitsToSingle(unchecked((int)ReadFloatCell(cell)));
        return ReadIntCell(cell);
    }

    // 0x30c (AGE 4.82J+): set-gamepad-xinput-mode (flags)
    private StepResult OpSetGamepadXInputMode(Instruction ins, int pc)
    {
        _scene.GamepadXInputMode = unchecked((int)Read(ins.ArgArray[0]));
        return StepResult.Next;
    }

    // 0x1c9 (AGE 4.85S): set-agf-cursor-image (catalogEntryId)(hotX)(hotY)
    private StepResult OpSetAgfCursorImage(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _ = Read(a[0]);
        _ = Read(a[1]);
        _ = Read(a[2]);
        return StepResult.Next;
    }

    // 0x262 / 0x263 (AGE 4.85S): LockTextureEx / UnLockTextureEx (texId) — RGBA surfaces are CPU-readable directly.
    private StepResult OpLockTextureEx(Instruction ins, int pc)
    {
        _ = Read(ins.ArgArray[0]);
        return StepResult.Next;
    }

    private StepResult OpUnlockTextureEx(Instruction ins, int pc)
    {
        _ = Read(ins.ArgArray[0]);
        return StepResult.Next;
    }

    // 0x358 / 0x35a (AGE 4.85S): XAudio2 channel DSP parameters (route, slot, p3, p4, p5)
    private StepResult OpXa2SetChannelDsp1(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _ = Read(a[0]); _ = Read(a[1]); _ = Read(a[2]); _ = Read(a[3]); _ = Read(a[4]);
        return StepResult.Next;
    }

    private StepResult OpXa2SetChannelDsp2(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        _ = Read(a[0]); _ = Read(a[1]); _ = Read(a[2]); _ = Read(a[3]); _ = Read(a[4]);
        return StepResult.Next;
    }

    // 0x363 (AGE 4.85S): set-audio-channel-meter-enabled (route, slot, enable)
    private StepResult OpXa2SetChannelMeterEnabled(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int route = unchecked((int)Read(a[0]));
        int slot = unchecked((int)Read(a[1]));
        bool enable = Read(a[2]) > 0;
        _scene.AudioMeters[(route, slot)] = enable;
        return StepResult.Next;
    }

    // 0x364 (AGE 4.85S): get-audio-channel-meter (route, slot, outInt) — Live2D lip-sync voice RMS meter
    private StepResult OpXa2GetChannelMeter(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int route = unchecked((int)Read(a[0]));
        int slot = unchecked((int)Read(a[1]));
        int meter = 0;
        if (_scene.AudioMeters.TryGetValue((route, slot), out bool enabled) && enabled)
        {
            if (route == 2 && _audio.IsVoicePlaying)
            {
                // Smooth pseudo-voice syllable envelope so Live2D mouths animate naturally while audio plays.
                long t = _waits.InputClockMilliseconds;
                meter = (int)(32 + 28 * Math.Abs(Math.Sin(t * 0.018)));
            }
        }
        Write(a[2], meter);
        return StepResult.Next;
    }

    // 0x384 (AGE 4.82J+): d2d-create-solid-brush (brushId, alpha, rgb)
    private StepResult OpD2DCreateSolidBrush(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        int alpha = Math.Clamp(unchecked((int)Read(a[1])), 0, 255);
        int rgb = unchecked((int)Read(a[2])) & 0x00ff_ffff;
        _scene.D2D.Brushes[id] = new D2DBrush
        {
            Kind = D2DBrushKind.Solid,
            Alpha = (byte)alpha,
            Rgb = rgb,
        };
        _scene.D2D.TrackResource(id, D2DResourceKind.Brush);
        return StepResult.Next;
    }

    // 0x386 (AGE 4.82J+): ComCRadialBrush (brushId, posFltArr*, alphaArr*, rgbArr*, stopCount, cx, cy, offX, offY, rx, ry)
    private StepResult OpD2DCreateRadialBrush(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        int stopCount = Math.Clamp(unchecked((int)Read(a[4])), 0, 64);
        var stops = new D2DGradientStop[stopCount];
        if (stopCount > 0)
        {
            VmAddress posBase = BaseAddr(a[1]);
            VmAddress alphaBase = BaseAddr(a[2]);
            VmAddress rgbBase = BaseAddr(a[3]);
            for (int i = 0; i < stopCount; i++)
            {
                float pos = ReadFloatAtAddress(posBase, i);
                int alpha = Math.Clamp(unchecked((int)ReadIntCell(alphaBase.Offset(i))), 0, 255);
                int rgb = unchecked((int)ReadIntCell(rgbBase.Offset(i))) & 0x00ff_ffff;
                stops[i] = new D2DGradientStop(pos, (byte)alpha, rgb);
            }
        }
        _scene.D2D.Brushes[id] = new D2DBrush
        {
            Kind = D2DBrushKind.Radial,
            Alpha = stops.Length > 0 ? stops[0].Alpha : (byte)255,
            Rgb = stops.Length > 0 ? stops[0].Rgb : 0,
            Stops = stops,
            Cx = ReadFloat(a[5]),
            Cy = ReadFloat(a[6]),
            OffX = ReadFloat(a[7]),
            OffY = ReadFloat(a[8]),
            Rx = ReadFloat(a[9]),
            Ry = ReadFloat(a[10]),
        };
        _scene.D2D.TrackResource(id, D2DResourceKind.Brush);
        return StepResult.Next;
    }

    // 0x391 (AGE 4.85S): d2d-create-bitmap-brush (brushId, texSlot)
    private StepResult OpD2DCreateBitmapBrush(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        int texSlot = unchecked((int)Read(a[1]));
        _scene.D2D.Brushes[id] = new D2DBrush
        {
            Kind = D2DBrushKind.Bitmap,
            Alpha = 255,
            Rgb = 0x00ff_ffff,
            BitmapSurfaceSlot = texSlot,
        };
        _scene.D2D.TrackResource(id, D2DResourceKind.Brush);
        return StepResult.Next;
    }

    // 0x387 (AGE 4.82J+): dwrite-create-text-format (formatId, fontFamily, fontSizeFlt, weight, stretch, style, wordWrap, trimming)
    private StepResult OpDWriteCreateTextFormat(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        string family = ReadStr(a[1]);
        float size = ReadFloat(a[2]);
        int weight = unchecked((int)Read(a[3]));
        _scene.D2D.Formats[id] = new DWriteFormat
        {
            FontFamily = string.IsNullOrWhiteSpace(family) ? ImmediateSurfaceTextRenderer.DefaultFontFace : family,
            FontSize = size > 1f ? size : 18f,
            Weight = weight,
        };
        _scene.D2D.TrackResource(id, D2DResourceKind.Format);
        return StepResult.Next;
    }

    // 0x388 (AGE 4.82J+): dwrite-set-text-alignment (formatId, textAlign, paragraphAlign)
    private StepResult OpDWriteSetTextAlignment(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        if (_scene.D2D.Formats.TryGetValue(id, out var fmt))
        {
            fmt.TextAlign = unchecked((int)Read(a[1]));
            fmt.ParagraphAlign = unchecked((int)Read(a[2]));
        }
        return StepResult.Next;
    }

    // 0x389 (AGE 4.82J+): dwrite-create-text-layout (layoutId, formatId, maxW, maxH, textStr, openTypeTag)
    private StepResult OpDWriteCreateTextLayout(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        int id = unchecked((int)Read(a[0]));
        _scene.D2D.Layouts[id] = new DWriteLayout
        {
            FormatId = unchecked((int)Read(a[1])),
            MaxW = ReadFloat(a[2]),
            MaxH = ReadFloat(a[3]),
            Text = ReadStr(a[4]),
        };
        _scene.D2D.TrackResource(id, D2DResourceKind.Layout);
        return StepResult.Next;
    }

    private void PrepareD2DSurface(int slot, int w, int h)
    {
        if (_graphics.TryGetSurfaceSize(slot, out var dim) && dim.W == w && dim.H == h
            && _graphics.ClearSurfacePixels(slot))
            return;
        _graphics.CreateSurface(slot, w, h);
    }

    // 0x38f (AGE 4.82J+): d2d-queue-draw-text-layout (gfxObj, brushId, layoutId, xFlt, yFlt, flags)
    private StepResult OpD2DQueueDrawTextLayout(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long gfxObj = Read(a[0]);
        int brushId = unchecked((int)Read(a[1]));
        int layoutId = unchecked((int)Read(a[2]));
        int x = (int)MathF.Round(ReadFloat(a[3]));
        int y = (int)MathF.Round(ReadFloat(a[4]));

        if (!_scene.D2D.Layouts.TryGetValue(layoutId, out var layout) || string.IsNullOrEmpty(layout.Text))
            return StepResult.Next;

        _scene.D2D.Formats.TryGetValue(layout.FormatId, out var fmt);
        _scene.D2D.Brushes.TryGetValue(brushId, out var brush);

        int fontSize = Math.Clamp((int)MathF.Round(fmt?.FontSize ?? 20f), 8, 128);
        int w = Math.Clamp((int)MathF.Ceiling(layout.MaxW > 0f ? layout.MaxW : layout.Text.Length * fontSize), 16, 2048);
        List<string> lines = WrapDWriteLines(layout.Text, w, fontSize, _memory.Encoding);
        int lineStep = Math.Max(fontSize + 2, (int)MathF.Ceiling(fontSize * 1.2f));
        int totalTextH = lines.Count <= 1 ? fontSize : (lines.Count - 1) * lineStep + fontSize;
        int h = Math.Clamp(
            (int)MathF.Ceiling(layout.MaxH > 0f ? layout.MaxH : MathF.Max(fontSize * 1.5f, totalTextH + 4)),
            fontSize + 4, 1024);

        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj, Gfx, _graphics);
        PrepareD2DSurface(slot, w, h);

        int startY = (fmt?.ParagraphAlign ?? 0) switch
        {
            1 => Math.Max(0, h - totalTextH),       // DWRITE_PARAGRAPH_ALIGNMENT_FAR (bottom)
            2 => Math.Max(0, (h - totalTextH) / 2), // DWRITE_PARAGRAPH_ALIGNMENT_CENTER
            _ => 0,                                 // DWRITE_PARAGRAPH_ALIGNMENT_NEAR (top)
        };

        var style = AdvTextStyle.Default with
        {
            PrimaryFontSize = fontSize,
            TextColor = brush?.Rgb ?? 0x00ff_ffff,
            EffectColor = 0,
            FontFace = fmt?.FontFamily ?? ImmediateSurfaceTextRenderer.DefaultFontFace,
            Bold = (fmt?.Weight ?? 400) >= 600,
        };

        int textAlign = fmt?.TextAlign ?? 0;
        for (int i = 0; i < lines.Count; i++)
        {
            int drawY = startY + i * lineStep;
            if (drawY >= h) break;
            string line = lines[i];
            if (line.Length == 0) continue;
            int estWidth = Math.Min(w, EstimateDWriteLineWidth(line, fontSize, _memory.Encoding));
            int drawX = textAlign switch
            {
                1 => Math.Max(0, w - estWidth),       // DWRITE_TEXT_ALIGNMENT_TRAILING (right)
                2 => Math.Max(0, (w - estWidth) / 2), // DWRITE_TEXT_ALIGNMENT_CENTER
                _ => 0,                               // DWRITE_TEXT_ALIGNMENT_LEADING (left)
            };
            _text.DrawStringToSurface(slot, drawX, drawY, line, style);
        }

        if (brush != null && (brush.Alpha < 255 || brush.Kind == D2DBrushKind.Bitmap))
        {
            _graphics.ApplyD2DBrushToSurface(
                slot,
                brush.Alpha,
                brush.Kind == D2DBrushKind.Bitmap ? brush.BitmapSurfaceSlot : -1);
        }

        Gfx.BindDraw(gfxObj, slot, 0, 0, w, h, x, y);
        return StepResult.Next;
    }

    private static int EstimateDWriteLineWidth(string line, int fontSize, Encoding encoding)
        => (int)MathF.Ceiling(encoding.GetByteCount(line) * (fontSize * 0.5f));

    private static List<string> WrapDWriteLines(string text, int maxWidth, int fontSize, Encoding encoding)
    {
        var result = new List<string>();
        float halfChar = fontSize * 0.5f;
        ReadOnlySpan<char> textSpan = text.AsSpan();
        int start = 0;
        while (start <= textSpan.Length)
        {
            int nlRel = textSpan[start..].IndexOfAny(LineBreaks);
            int nl = nlRel < 0 ? -1 : start + nlRel;
            ReadOnlySpan<char> paragraph = nl < 0 ? textSpan[start..] : textSpan[start..nl];
            if (paragraph.Length == 0)
            {
                result.Add("");
            }
            else
            {
                int pos = 0;
                while (pos < paragraph.Length)
                {
                    float width = 0f;
                    int end = pos;
                    while (end < paragraph.Length)
                    {
                        char ch = paragraph[end];
                        int charLen;
                        int byteCount;
                        if (ch < 0x80)
                        {
                            charLen = 1;
                            byteCount = 1;
                        }
                        else
                        {
                            charLen = char.IsHighSurrogate(ch) && end + 1 < paragraph.Length && char.IsLowSurrogate(paragraph[end + 1])
                                ? 2 : 1;
                            byteCount = Math.Max(1, encoding.GetByteCount(paragraph.Slice(end, charLen)));
                        }
                        float cw = byteCount * halfChar;
                        if (end > pos && width + cw > maxWidth) break;
                        width += cw;
                        end += charLen;
                    }
                    result.Add(pos == 0 && end == paragraph.Length && start == 0 && nl < 0
                        ? text
                        : new string(paragraph[pos..end]));
                    pos = end;
                }
            }
            if (nl < 0) break;
            start = (textSpan[nl] == '\r' && nl + 1 < textSpan.Length && textSpan[nl + 1] == '\n') ? nl + 2 : nl + 1;
        }
        return result;
    }

    private readonly record struct BitmapBrushData(int Width, int Height, byte[] Pixels);

    // 0x390 (AGE 4.82J+): d2d-queue-fill-ellipse (gfxObj, brushId, cx, cy, rx, ry, strokeW)
    private StepResult OpD2DQueueFillEllipse(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long gfxObj = Read(a[0]);
        int brushId = unchecked((int)Read(a[1]));
        float cx = ReadFloat(a[2]);
        float cy = ReadFloat(a[3]);
        float rx = MathF.Max(1f, ReadFloat(a[4]));
        float ry = MathF.Max(1f, ReadFloat(a[5]));
        float strokeW = a.Length > 6 ? ReadFloat(a[6]) : 0f;

        if (!_scene.D2D.Brushes.TryGetValue(brushId, out var brush))
            return StepResult.Next;

        if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(rx) || !float.IsFinite(ry))
            return StepResult.Next;
        if (!float.IsFinite(strokeW)) strokeW = 0f;
        strokeW = Math.Clamp(strokeW, 0f, 256f);

        BitmapBrushData? bitmap = ResolveBitmapBrush(brush);
        bool stroked = strokeW > 0f;
        float halfStroke = stroked ? strokeW * 0.5f : 0f;
        float outerRx = rx + halfStroke;
        float outerRy = ry + halfStroke;
        float innerRx = stroked ? MathF.Max(0f, rx - halfStroke) : 0f;
        float innerRy = stroked ? MathF.Max(0f, ry - halfStroke) : 0f;
        bool hasHole = stroked && innerRx > 0f && innerRy > 0f;

        int left = (int)MathF.Floor(cx - outerRx);
        int top = (int)MathF.Floor(cy - outerRy);
        int w = Math.Clamp((int)MathF.Ceiling(outerRx * 2f) + 2, 2, 2048);
        int h = Math.Clamp((int)MathF.Ceiling(outerRy * 2f) + 2, 2, 2048);

        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj, Gfx, _graphics);
        try
        {
            PrepareD2DSurface(slot, w, h);
        }
        catch (OutOfMemoryException)
        {
            return StepResult.Next;
        }
        float invOuterRx = 1f / outerRx;
        float invOuterRy = 1f / outerRy;
        float invInnerRx = hasHole ? 1f / innerRx : 0f;
        float invInnerRy = hasHole ? 1f / innerRy : 0f;
        float lcx = cx - left;
        float lcy = cy - top;
        _graphics.MutateSurfaceBytes(slot, (sw, sh, rgba) =>
        {
            for (int py = 0; py < sh; py++)
            {
                float dy = py + 0.5f - lcy;
                float ny = dy * invOuterRy;
                float ny2 = ny * ny;
                if (ny2 > 1f) continue;
                float iny2 = hasHole ? (dy * invInnerRy) * (dy * invInnerRy) : 2f;
                int row = py * sw * 4;
                for (int px = 0; px < sw; px++)
                {
                    float dx = px + 0.5f - lcx;
                    float nx = dx * invOuterRx;
                    float d2 = nx * nx + ny2;
                    if (d2 > 1f) continue;
                    if (hasHole)
                    {
                        float inx = dx * invInnerRx;
                        if (inx * inx + iny2 < 1f) continue;
                    }
                    SampleBrush(brush, MathF.Sqrt(d2), left + px, top + py, bitmap,
                                out byte r, out byte g, out byte b, out byte al);
                    int idx = row + px * 4;
                    rgba[idx] = r;
                    rgba[idx + 1] = g;
                    rgba[idx + 2] = b;
                    rgba[idx + 3] = al;
                }
            }
            return true;
        }, updateSize: false, requestPresentation: false);
        Gfx.BindDraw(gfxObj, slot, 0, 0, w, h, left, top);
        return StepResult.Next;
    }

    private BitmapBrushData? ResolveBitmapBrush(D2DBrush brush)
        => brush.Kind == D2DBrushKind.Bitmap && brush.BitmapSurfaceSlot >= 0
           && _graphics.TryGetSurfaceRgba(brush.BitmapSurfaceSlot, out int bw, out int bh, out byte[] pixels)
            ? new BitmapBrushData(bw, bh, pixels)
            : null;

    private static void SampleBitmapPixel(BitmapBrushData bitmap, int wx, int wy, out byte r, out byte g, out byte b, out byte a)
    {
        int bw = bitmap.Width;
        int bh = bitmap.Height;
        int bx = ((wx % bw) + bw) % bw;
        int by = ((wy % bh) + bh) % bh;
        int bi = (by * bw + bx) * 4;
        byte[] pixels = bitmap.Pixels;
        r = pixels[bi];
        g = pixels[bi + 1];
        b = pixels[bi + 2];
        a = pixels[bi + 3];
    }

    private static void SampleBrush(D2DBrush brush, float t, int wx, int wy, BitmapBrushData? bitmap,
                                    out byte r, out byte g, out byte b, out byte a)
    {
        if (brush.Kind == D2DBrushKind.Bitmap && bitmap is { Width: > 0, Height: > 0 } bmp)
        {
            SampleBitmapPixel(bmp, wx, wy, out r, out g, out b, out byte ba);
            a = (byte)(ba * brush.Alpha / 255);
            return;
        }
        if (brush.Kind == D2DBrushKind.Radial && brush.Stops.Length >= 2)
        {
            t = Math.Clamp(t, 0f, 1f);
            D2DGradientStop s0 = brush.Stops[0];
            D2DGradientStop s1 = brush.Stops[^1];
            for (int i = 0; i < brush.Stops.Length - 1; i++)
            {
                if (t <= brush.Stops[i + 1].Pos || i == brush.Stops.Length - 2)
                {
                    s0 = brush.Stops[i];
                    s1 = brush.Stops[i + 1];
                    break;
                }
            }
            float span = MathF.Max(1e-5f, s1.Pos - s0.Pos);
            float f = Math.Clamp((t - s0.Pos) / span, 0f, 1f);
            r = (byte)(((s0.Rgb >> 16) & 0xff) * (1f - f) + ((s1.Rgb >> 16) & 0xff) * f);
            g = (byte)(((s0.Rgb >> 8) & 0xff) * (1f - f) + ((s1.Rgb >> 8) & 0xff) * f);
            b = (byte)((s0.Rgb & 0xff) * (1f - f) + (s1.Rgb & 0xff) * f);
            a = (byte)(s0.Alpha * (1f - f) + s1.Alpha * f);
            return;
        }
        r = (byte)((brush.Rgb >> 16) & 0xff);
        g = (byte)((brush.Rgb >> 8) & 0xff);
        b = (byte)(brush.Rgb & 0xff);
        a = brush.Alpha;
    }

    // 0x392 (AGE 4.82J+): d2d-release-resource (slotId)
    private StepResult OpD2DReleaseResource(Instruction ins, int pc)
    {
        int id = unchecked((int)Read(ins.ArgArray[0]));
        _scene.D2D.ReleaseResource(id);
        _scene.D2D.SweepDeadSurfaceSlots(Gfx, _graphics);
        return StepResult.Next;
    }

    // 0x393 (AGE 4.85S): ComDrawLine (gfxObj, brushId, xFltArr*, yFltArr*, pointCount, strokeWidth)
    private StepResult OpD2DDrawPolyline(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long gfxObj = Read(a[0]);
        int brushId = unchecked((int)Read(a[1]));
        int count = Math.Clamp(unchecked((int)Read(a[4])), 0, 1024);
        float rawStrokeW = ReadFloat(a[5]);
        float strokeW = float.IsFinite(rawStrokeW) ? Math.Clamp(rawStrokeW, 1f, 256f) : 1f;
        if (count < 2 || !_scene.D2D.Brushes.TryGetValue(brushId, out var brush))
            return StepResult.Next;

        VmAddress xBase = BaseAddr(a[2]);
        VmAddress yBase = BaseAddr(a[3]);
        var xs = new float[count];
        var ys = new float[count];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            float xv = ReadFloatAtAddress(xBase, i);
            float yv = ReadFloatAtAddress(yBase, i);
            if (!float.IsFinite(xv) || !float.IsFinite(yv)) return StepResult.Next;
            xs[i] = xv;
            ys[i] = yv;
            if (xv < minX) minX = xv;
            if (xv > maxX) maxX = xv;
            if (yv < minY) minY = yv;
            if (yv > maxY) maxY = yv;
        }

        int pad = (int)MathF.Ceiling(strokeW) + 2;
        int left = (int)MathF.Floor(minX) - pad;
        int top = (int)MathF.Floor(minY) - pad;
        double spanW = Math.Ceiling((double)maxX - minX) + pad * 2.0;
        double spanH = Math.Ceiling((double)maxY - minY) + pad * 2.0;
        int w = (int)Math.Clamp(spanW, 2.0, 2048.0);
        int h = (int)Math.Clamp(spanH, 2.0, 2048.0);
        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj, Gfx, _graphics);
        try
        {
            PrepareD2DSurface(slot, w, h);
        }
        catch (OutOfMemoryException)
        {
            return StepResult.Next;
        }
        BitmapBrushData? bitmap = ResolveBitmapBrush(brush);
        int halfThick = Math.Clamp((int)MathF.Round(strokeW * 0.5f), 0, 128);

        _graphics.MutateSurfaceBytes(slot, (sw, sh, rgba) =>
        {
            for (int i = 0; i < count - 1; i++)
            {
                float x0 = xs[i] - left, y0 = ys[i] - top;
                float x1 = xs[i + 1] - left, y1 = ys[i + 1] - top;
                double dist = Math.Max(Math.Abs((double)x1 - x0), Math.Abs((double)y1 - y0));
                int steps = (int)Math.Clamp(Math.Ceiling(dist), 1.0, 4096.0);
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    int cx = (int)MathF.Round(x0 + (x1 - x0) * t);
                    int cy = (int)MathF.Round(y0 + (y1 - y0) * t);
                    for (int dy = -halfThick; dy <= halfThick; dy++)
                    {
                        int py = cy + dy;
                        if ((uint)py >= (uint)sh) continue;
                        for (int dx = -halfThick; dx <= halfThick; dx++)
                        {
                            int px = cx + dx;
                            if ((uint)px >= (uint)sw) continue;
                            SampleBrush(brush, t, left + px, top + py, bitmap,
                                        out byte r, out byte g, out byte b, out byte al);
                            int idx = (py * sw + px) * 4;
                            rgba[idx] = r; rgba[idx + 1] = g; rgba[idx + 2] = b; rgba[idx + 3] = al;
                        }
                    }
                }
            }
            return true;
        }, updateSize: false, requestPresentation: false);
        Gfx.BindDraw(gfxObj, slot, 0, 0, w, h, left, top);
        return StepResult.Next;
    }

    // 0x396 (AGE 4.82J+): d2d-set-scale (gfxObj, pivotX, pivotY, scaleX_pct, scaleY_pct)
    private StepResult OpD2DSetScale(Instruction ins, int pc)
    {
        long gfxObj = Read(ins.ArgArray[0]);
        double px = ReadNumber(ins, 1);
        double py = ReadNumber(ins, 2);
        double sx = ReadNumber(ins, 3);
        double sy = ReadNumber(ins, 4);
        Gfx.SetObjectAnchor(gfxObj, (px, py, 0));
        Gfx.SetCurrentScale(gfxObj, (sx, sy, 100));
        return StepResult.Next;
    }

    // 0x398 (AGE 4.85S): d2d-set-translation (gfxObj, dxFlt, dyFlt)
    private StepResult OpD2DSetTranslation(Instruction ins, int pc)
    {
        long gfxObj = Read(ins.ArgArray[0]);
        Gfx.SetCurrentTranslation(gfxObj, (ReadNumber(ins, 1), ReadNumber(ins, 2), 0));
        return StepResult.Next;
    }

    // 0x399 (AGE 4.82J+): d2d-animate-scale (gfxObj, delayMs, durationMs, pivotX, pivotY, targetScaleX_pct, targetScaleY_pct)
    private StepResult OpD2DAnimateScale(Instruction ins, int pc)
    {
        long gfxObj = Read(ins.ArgArray[0]);
        long delay = Read(ins.ArgArray[1]);
        long duration = Read(ins.ArgArray[2]);
        Gfx.SetObjectAnchor(gfxObj, (ReadNumber(ins, 3), ReadNumber(ins, 4), 0));
        Gfx.SetScaleChannel(gfxObj, delay, duration, (ReadNumber(ins, 5), ReadNumber(ins, 6), 100));
        return StepResult.Next;
    }

    // 0x39b (AGE 4.85S): d2d-animate-translation (gfxObj, delayMs, durationMs, dxFlt, dyFlt)
    private StepResult OpD2DAnimateTranslation(Instruction ins, int pc)
    {
        long gfxObj = Read(ins.ArgArray[0]);
        Gfx.SetTranslationChannel(gfxObj, Read(ins.ArgArray[1]), Read(ins.ArgArray[2]),
            (ReadNumber(ins, 3), ReadNumber(ins, 4), 0));
        return StepResult.Next;
    }
}
