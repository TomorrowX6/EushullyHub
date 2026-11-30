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
    private const int D2DSurfacePoolStart = 900;
    private const int D2DSurfacePoolCount = 96;

    private enum D2DBrushKind { Solid, Radial, Bitmap }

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
        public readonly Dictionary<long, int> ObjectSurfaceSlots = new();
        public int NextPoolIndex;

        public int AllocateSurfaceSlot(long gfxObj)
        {
            if (ObjectSurfaceSlots.TryGetValue(gfxObj, out int existing))
                return existing;
            int slot = D2DSurfacePoolStart + (NextPoolIndex++ % D2DSurfacePoolCount);
            ObjectSurfaceSlots[gfxObj] = slot;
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
        return StepResult.Next;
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
        int h = Math.Clamp((int)MathF.Ceiling(layout.MaxH > 0f ? layout.MaxH : fontSize * 1.5f), fontSize + 4, 1024);

        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj);
        _graphics.CreateSurface(slot, w, h);

        int drawX = 0;
        if (fmt != null && fmt.TextAlign == 2) // DWRITE_TEXT_ALIGNMENT_CENTER
        {
            int estWidth = Math.Min(w, (int)(_memory.Encoding.GetByteCount(layout.Text) * (fontSize * 0.5f)));
            drawX = Math.Max(0, (w - estWidth) / 2);
        }
        int drawY = 0;
        if (fmt != null && fmt.ParagraphAlign == 2) // DWRITE_PARAGRAPH_ALIGNMENT_CENTER
        {
            drawY = Math.Max(0, (h - fontSize) / 2);
        }

        var style = AdvTextStyle.Default with
        {
            PrimaryFontSize = fontSize,
            TextColor = brush?.Rgb ?? 0x00ff_ffff,
            EffectColor = 0,
            FontFace = fmt?.FontFamily ?? ImmediateSurfaceTextRenderer.DefaultFontFace,
            Bold = (fmt?.Weight ?? 400) >= 600,
        };
        _text.DrawStringToSurface(slot, drawX, drawY, layout.Text, style);
        Gfx.BindDraw(gfxObj, slot, 0, 0, w, h, x, y);
        return StepResult.Next;
    }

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

        if (!_scene.D2D.Brushes.TryGetValue(brushId, out var brush))
            return StepResult.Next;

        int left = (int)MathF.Floor(cx - rx);
        int top = (int)MathF.Floor(cy - ry);
        int w = Math.Clamp((int)MathF.Ceiling(rx * 2f) + 2, 2, 2048);
        int h = Math.Clamp((int)MathF.Ceiling(ry * 2f) + 2, 2, 2048);

        byte[] rgba = new byte[w * h * 4];
        float invRx = 1f / rx;
        float invRy = 1f / ry;
        float lcx = cx - left;
        float lcy = cy - top;
        for (int py = 0; py < h; py++)
        {
            float ny = (py + 0.5f - lcy) * invRy;
            float ny2 = ny * ny;
            if (ny2 > 1f) continue;
            int row = py * w * 4;
            for (int px = 0; px < w; px++)
            {
                float nx = (px + 0.5f - lcx) * invRx;
                float d2 = nx * nx + ny2;
                if (d2 > 1f) continue;
                SampleBrush(brush, MathF.Sqrt(d2), out byte r, out byte g, out byte b, out byte al);
                int idx = row + px * 4;
                rgba[idx] = r;
                rgba[idx + 1] = g;
                rgba[idx + 2] = b;
                rgba[idx + 3] = al;
            }
        }

        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj);
        _graphics.CreateSurface(slot, w, h);
        _graphics.ReplaceSurfacePixels(slot, w, h, rgba);
        Gfx.BindDraw(gfxObj, slot, 0, 0, w, h, left, top);
        return StepResult.Next;
    }

    private static void SampleBrush(D2DBrush brush, float t, out byte r, out byte g, out byte b, out byte a)
    {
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
        _scene.D2D.Brushes.Remove(id);
        _scene.D2D.Formats.Remove(id);
        _scene.D2D.Layouts.Remove(id);
        return StepResult.Next;
    }

    // 0x393 (AGE 4.85S): ComDrawLine (gfxObj, brushId, xFltArr*, yFltArr*, pointCount, strokeWidth)
    private StepResult OpD2DDrawPolyline(Instruction ins, int pc)
    {
        var a = ins.ArgArray;
        long gfxObj = Read(a[0]);
        int brushId = unchecked((int)Read(a[1]));
        int count = Math.Clamp(unchecked((int)Read(a[4])), 0, 1024);
        float strokeW = MathF.Max(1f, ReadFloat(a[5]));
        if (count < 2 || !_scene.D2D.Brushes.TryGetValue(brushId, out var brush))
            return StepResult.Next;

        VmAddress xBase = BaseAddr(a[2]);
        VmAddress yBase = BaseAddr(a[3]);
        var xs = new float[count];
        var ys = new float[count];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            xs[i] = ReadFloatAtAddress(xBase, i);
            ys[i] = ReadFloatAtAddress(yBase, i);
            if (xs[i] < minX) minX = xs[i];
            if (xs[i] > maxX) maxX = xs[i];
            if (ys[i] < minY) minY = ys[i];
            if (ys[i] > maxY) maxY = ys[i];
        }

        int pad = (int)MathF.Ceiling(strokeW) + 2;
        int left = (int)MathF.Floor(minX) - pad;
        int top = (int)MathF.Floor(minY) - pad;
        int w = Math.Clamp((int)MathF.Ceiling(maxX - minX) + pad * 2, 2, 2048);
        int h = Math.Clamp((int)MathF.Ceiling(maxY - minY) + pad * 2, 2, 2048);
        byte[] rgba = new byte[w * h * 4];
        byte r = (byte)((brush.Rgb >> 16) & 0xff);
        byte g = (byte)((brush.Rgb >> 8) & 0xff);
        byte b = (byte)(brush.Rgb & 0xff);
        byte al = brush.Alpha;
        int halfThick = Math.Max(0, (int)MathF.Round(strokeW * 0.5f));

        for (int i = 0; i < count - 1; i++)
        {
            float x0 = xs[i] - left, y0 = ys[i] - top;
            float x1 = xs[i + 1] - left, y1 = ys[i + 1] - top;
            int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0))));
            for (int s = 0; s <= steps; s++)
            {
                float t = (float)s / steps;
                int cx = (int)MathF.Round(x0 + (x1 - x0) * t);
                int cy = (int)MathF.Round(y0 + (y1 - y0) * t);
                for (int dy = -halfThick; dy <= halfThick; dy++)
                {
                    int py = cy + dy;
                    if ((uint)py >= (uint)h) continue;
                    for (int dx = -halfThick; dx <= halfThick; dx++)
                    {
                        int px = cx + dx;
                        if ((uint)px >= (uint)w) continue;
                        int idx = (py * w + px) * 4;
                        rgba[idx] = r; rgba[idx + 1] = g; rgba[idx + 2] = b; rgba[idx + 3] = al;
                    }
                }
            }
        }

        int slot = _scene.D2D.AllocateSurfaceSlot(gfxObj);
        _graphics.CreateSurface(slot, w, h);
        _graphics.ReplaceSurfacePixels(slot, w, h, rgba);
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
        Gfx.SetScaleChannel(gfxObj, 0, 0, (sx, sy, 100));
        return StepResult.Next;
    }

    // 0x398 (AGE 4.85S): d2d-set-translation (gfxObj, dxFlt, dyFlt)
    private StepResult OpD2DSetTranslation(Instruction ins, int pc)
    {
        long gfxObj = Read(ins.ArgArray[0]);
        Gfx.SetTranslationChannel(gfxObj, 0, 0, (ReadNumber(ins, 1), ReadNumber(ins, 2), 0));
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
