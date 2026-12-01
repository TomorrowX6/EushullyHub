using System.Runtime.InteropServices;
using System.Text;

namespace Ome.NativeHost;

/// <summary>
/// C ABI exports compiled via .NET 10 NativeAOT into libome_engine.so / libome_engine.dylib.
/// Matches native/eushully_sdl/src/ome_abi.h.
/// </summary>
public static unsafe class NativeExports
{
    private static readonly object Gate = new();
    private static volatile EngineSession? _session;
    private static volatile string _lastError = "";

    private static int WriteUtf8Safe(string? value, byte* buf, int cap)
    {
        if (buf == null || cap <= 0) return 0;
        if (string.IsNullOrEmpty(value) || cap == 1)
        {
            buf[0] = 0;
            return 0;
        }
        int maxBytes = cap - 1;
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        int count = bytes.Length;
        if (count > maxBytes)
        {
            count = maxBytes;
            // Avoid splitting a multi-byte UTF-8 sequence when truncating.
            while (count > 0 && (bytes[count] & 0xC0) == 0x80)
                count--;
        }
        if (count > 0)
        {
            fixed (byte* src = bytes)
            {
                Buffer.MemoryCopy(src, buf, maxBytes, count);
            }
        }
        buf[count] = 0;
        return count;
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_version")]
    public static int Version() => 2;

    [UnmanagedCallersOnly(EntryPoint = "ome_probe_game")]
    public static int ProbeGame(byte* gameRoot, byte* outJson, int outCap)
    {
        try
        {
            string? root = NativeUtf8.Read(gameRoot);
            if (string.IsNullOrWhiteSpace(root))
            {
                WriteUtf8Safe("", outJson, outCap);
                return -1;
            }
            string json = EngineSession.ProbeGameJson(root);
            WriteUtf8Safe(json, outJson, outCap);
            return 0;
        }
        catch (Exception ex)
        {
            _lastError = EngineSession.FormatBoundedError(ex.ToString());
            WriteUtf8Safe(ex.Message, outJson, outCap);
            return -1;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_create")]
    public static int Create(OmeCreateConfig* cfg, OmeHostCallbacks* cbs, byte* outErr, int outErrCap)
    {
        if (cfg == null || cbs == null)
        {
            _lastError = "null config or callbacks";
            WriteUtf8Safe(_lastError, outErr, outErrCap);
            return -1;
        }
        lock (Gate)
        {
            try
            {
                _lastError = "";
                _session?.Dispose();
                _session = null;
                _session = new EngineSession(*cfg, *cbs);
                return 0;
            }
            catch (Exception ex)
            {
                string formatted = EngineSession.FormatBoundedError(ex.ToString());
                _lastError = formatted;
                WriteUtf8Safe(formatted, outErr, outErrCap);
                return -1;
            }
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_canvas_size")]
    public static void GetCanvasSize(int* outW, int* outH)
    {
        try
        {
            EngineSession? s = _session;
            if (outW != null) *outW = s?.CanvasWidth ?? 800;
            if (outH != null) *outH = s?.CanvasHeight ?? 600;
        }
        catch
        {
            if (outW != null) *outW = 800;
            if (outH != null) *outH = 600;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_game_title")]
    public static int GetGameTitle(byte* outBuf, int outCap)
    {
        try
        {
            return WriteUtf8Safe(_session?.GameTitle ?? "EushullyHub", outBuf, outCap);
        }
        catch
        {
            return WriteUtf8Safe("EushullyHub", outBuf, outCap);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_step_frame")]
    public static int StepFrame(int timeoutMs, byte** outPixels, int* outW, int* outH)
    {
        EngineSession? s = _session;
        if (s == null) return -1;
        try
        {
            int rc = s.StepFrame(timeoutMs, out byte* px, out int w, out int h);
            if (outPixels != null) *outPixels = px;
            if (outW != null) *outW = w;
            if (outH != null) *outH = h;
            return rc;
        }
        catch (Exception ex)
        {
            string formatted = EngineSession.FormatBoundedError(ex.ToString());
            _lastError = formatted;
            s.SetLastError(formatted);
            return -2;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_pointer_move")]
    public static void InputPointerMove(int x, int y)
    {
        try { _session?.PointerMoved(x, y); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_button")]
    public static void InputMouseButton(int button, int pressed, int x, int y)
    {
        try { _session?.MouseButton(button, pressed != 0, x, y); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_touch_button")]
    public static void InputTouchButton(int button, int pressed, int x, int y)
    {
        try { _session?.TouchButton(button, pressed != 0, x, y); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_wheel")]
    public static void InputMouseWheel(int delta)
    {
        try { _session?.MouseWheel(delta); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_hwheel")]
    public static void InputMouseHWheel(int delta)
    {
        try { _session?.MouseHorizontalWheel(delta); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_key")]
    public static void InputKey(int vk, int pressed)
    {
        try { _session?.Key(vk, pressed != 0); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_button")]
    public static void InputJoyButton(int btn, int pressed)
    {
        try { _session?.JoystickButton(btn, pressed != 0); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_pov")]
    public static void InputJoyPov(int pov)
    {
        try { _session?.JoystickPov(pov); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_axis")]
    public static void InputJoyAxis(int axis, float value)
    {
        try { _session?.JoystickAxis(axis, value); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_speed")]
    public static void SetSpeed(float speed)
    {
        try { _session?.SetSpeed(speed); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_speed")]
    public static float GetSpeed()
    {
        try { return _session?.GetSpeed() ?? 1.0f; } catch { return 1.0f; }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_ctrl_skip")]
    public static void SetCtrlSkip(int held)
    {
        try { _session?.SetCtrlSkip(held != 0); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_request_return_to_title")]
    public static void RequestReturnToTitle()
    {
        try { _session?.RequestReturnToTitle(); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_request_redraw")]
    public static void RequestRedraw()
    {
        try { _session?.RequestRedraw(); } catch { }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_is_waiting")]
    public static int IsWaiting()
    {
        try { return (_session?.IsWaiting ?? false) ? 1 : 0; } catch { return 0; }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_step_count")]
    public static int GetStepCount(long* outSteps)
    {
        try
        {
            EngineSession? s = _session;
            if (s == null || outSteps == null) return -1;
            *outSteps = s.Steps;
            return 0;
        }
        catch
        {
            return -1;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_last_error")]
    public static int GetLastError(byte* outBuf, int outCap)
    {
        try
        {
            string? err = _session?.LastError;
            if (string.IsNullOrEmpty(err))
                err = _lastError;
            return WriteUtf8Safe(err, outBuf, outCap);
        }
        catch
        {
            return WriteUtf8Safe("", outBuf, outCap);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_read_global_int")]
    public static int ReadGlobalInt(int addr, long* outVal)
    {
        try
        {
            EngineSession? s = _session;
            if (s == null || outVal == null) return -1;
            return s.TryReadGlobalInt(addr, out *outVal) ? 0 : -1;
        }
        catch
        {
            return -1;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_write_global_int")]
    public static int WriteGlobalInt(int addr, long val)
    {
        try
        {
            EngineSession? s = _session;
            if (s == null) return -1;
            return s.TryWriteGlobalInt(addr, val) ? 0 : -1;
        }
        catch
        {
            return -1;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_destroy")]
    public static void Destroy()
    {
        lock (Gate)
        {
            EngineSession? s = _session;
            _session = null;
            if (s != null)
            {
                try { s.Dispose(); } catch { }
            }
        }
    }
}
