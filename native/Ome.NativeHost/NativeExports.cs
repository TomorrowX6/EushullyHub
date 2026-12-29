using System.Diagnostics;
using System.Text;
#if EUSHULLY_SWITCH
using UnmanagedCallersOnly = Ome.NativeHost.SwitchManagedExportAttribute;
#else
using System.Runtime.InteropServices;
#endif

namespace Ome.NativeHost;

/// <summary>
/// C ABI exports compiled via .NET 10 NativeAOT into libome_engine.so / libome_engine.dylib.
/// Matches native/eushully_sdl/src/ome_abi.h.
/// </summary>
public static unsafe class NativeExports
{
    private static readonly object LifecycleGate = new();
    private static readonly object StateGate = new();
    private static EngineSession? _session;
    private static int _activeCalls;
    private static bool _destroying;
    private static volatile string _lastError = "";

    private static EngineSession? TryAcquireSession()
    {
        lock (StateGate)
        {
            if (_destroying || _session == null)
                return null;
            _activeCalls++;
            return _session;
        }
    }

    private static void ReleaseSession()
    {
        lock (StateGate)
        {
            _activeCalls--;
            if (_activeCalls == 0 && _destroying)
                Monitor.PulseAll(StateGate);
        }
    }

    private static void DestroyCurrentSessionLocked()
    {
        EngineSession? toDispose;
        lock (StateGate)
        {
            toDispose = _session;
            if (toDispose == null)
                return;
            _destroying = true;
            _session = null;
        }

        try
        {
            // Wake any in-flight wait/dialog calls before waiting for active native calls to drain.
            try { toDispose.SignalShutdown(); } catch { }

            bool callsDrained;
            lock (StateGate)
            {
                long deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 5L;
                while (_activeCalls > 0)
                {
                    long remainingTicks = deadline - Stopwatch.GetTimestamp();
                    if (remainingTicks <= 0) break;
                    int waitMs = (int)Math.Clamp((remainingTicks * 1000L) / Stopwatch.Frequency, 1L, 250L);
                    Monitor.Wait(StateGate, waitMs);
                }
                callsDrained = _activeCalls == 0;
            }

            string? sessionErr = toDispose.LastError;
            if (!string.IsNullOrEmpty(sessionErr))
                _lastError = sessionErr;

            try { toDispose.Dispose(allowMovieShutdown: callsDrained); } catch { }
        }
        finally
        {
            lock (StateGate)
            {
                _destroying = false;
            }
        }
    }

    private static int WriteUtf8Safe(string? value, byte* buf, int cap)
        => NativeUtf8.Write(value, buf, cap);

    private static string FormatExceptionSafe(Exception ex)
    {
        try
        {
            return EngineSession.FormatBoundedError(ex.ToString());
        }
        catch
        {
            if (ex is OutOfMemoryException) return "Out of memory";
            try { return ex.GetType().Name; }
            catch { return "Unhandled engine exception"; }
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_version")]
    public static int Version() => 2;

#if !EUSHULLY_SWITCH
    [UnmanagedCallersOnly(EntryPoint = "ome_movie_backend_version")]
    public static uint MovieBackendVersion()
    {
        try { return FfmpegMovieDecoderFactory.NativeAbiVersion; }
        catch (Exception ex)
        {
            _lastError = FormatExceptionSafe(ex);
            return 0;
        }
    }
#endif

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
            string formatted = FormatExceptionSafe(ex);
            _lastError = formatted;
            string? msg = null;
            try { msg = ex.Message; } catch { }
            WriteUtf8Safe(string.IsNullOrEmpty(msg) ? formatted : msg, outJson, outCap);
            return -1;
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_create")]
    public static int Create(OmeCreateConfig* cfg, OmeHostCallbacks* cbs, byte* outErr, int outErrCap)
        => CreateSession(cfg, cbs, null, outErr, outErrCap);

#if !EUSHULLY_SWITCH
    [UnmanagedCallersOnly(EntryPoint = "ome_create_with_movies")]
    public static int CreateWithMovies(OmeCreateConfig* cfg, OmeHostCallbacks* cbs,
                                       OmeMovieAudioCallbacks* audio, byte* outErr, int outErrCap)
        => CreateSession(cfg, cbs, audio, outErr, outErrCap);
#endif

    private static int CreateSession(OmeCreateConfig* cfg, OmeHostCallbacks* cbs,
                                     OmeMovieAudioCallbacks* audio, byte* outErr, int outErrCap)
    {
        if (cfg == null || cbs == null)
        {
            _lastError = "null config or callbacks";
            WriteUtf8Safe(_lastError, outErr, outErrCap);
            return -1;
        }
        lock (LifecycleGate)
        {
            DestroyCurrentSessionLocked();
            try
            {
                _lastError = "";
                var created = new EngineSession(*cfg, *cbs, audio == null ? null : new CallbackMovieAudio(*audio));
                lock (StateGate)
                {
                    _session = created;
                    _destroying = false;
                }
                return 0;
            }
            catch (Exception ex)
            {
                string formatted = FormatExceptionSafe(ex);
                _lastError = formatted;
                WriteUtf8Safe(formatted, outErr, outErrCap);
                return -1;
            }
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_canvas_size")]
    public static void GetCanvasSize(int* outW, int* outH)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null)
        {
            if (outW != null) *outW = 800;
            if (outH != null) *outH = 600;
            return;
        }
        try
        {
            if (outW != null) *outW = s.CanvasWidth;
            if (outH != null) *outH = s.CanvasHeight;
        }
        catch
        {
            if (outW != null) *outW = 800;
            if (outH != null) *outH = 600;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_game_title")]
    public static int GetGameTitle(byte* outBuf, int outCap)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null)
        {
            try { return WriteUtf8Safe("EushullyHub", outBuf, outCap); }
            catch { return 0; }
        }
        try
        {
            return WriteUtf8Safe(s.GameTitle ?? "EushullyHub", outBuf, outCap);
        }
        catch
        {
            return WriteUtf8Safe("EushullyHub", outBuf, outCap);
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_step_frame")]
    public static int StepFrame(int timeoutMs, byte** outPixels, int* outW, int* outH)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            int rc = s.StepFrame(timeoutMs, out byte* px, out int w, out int h);
            if (outPixels != null) *outPixels = px;
            if (outW != null) *outW = w;
            if (outH != null) *outH = h;
            if (rc == -2 && !string.IsNullOrEmpty(s.LastError))
                _lastError = s.LastError;
            return rc;
        }
        catch (Exception ex)
        {
            string formatted = FormatExceptionSafe(ex);
            _lastError = formatted;
            try { s.SetLastError(formatted); } catch { }
            return -2;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_pointer_move")]
    public static void InputPointerMove(int x, int y)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.PointerMoved(x, y); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_button")]
    public static void InputMouseButton(int button, int pressed, int x, int y)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.MouseButton(button, pressed != 0, x, y); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_touch_button")]
    public static void InputTouchButton(int button, int pressed, int x, int y)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.TouchButton(button, pressed != 0, x, y); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_cancel_touch")]
    public static void InputCancelTouch()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.CancelTouch(); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_wheel")]
    public static void InputMouseWheel(int delta)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.MouseWheel(delta); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_mouse_hwheel")]
    public static void InputMouseHWheel(int delta)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.MouseHorizontalWheel(delta); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_key")]
    public static void InputKey(int vk, int pressed)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.Key(vk, pressed != 0); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_button")]
    public static void InputJoyButton(int btn, int pressed)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.JoystickButton(btn, pressed != 0); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_pov")]
    public static void InputJoyPov(int pov)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.JoystickPov(pov); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_input_joy_axis")]
    public static void InputJoyAxis(int axis, float value)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.JoystickAxis(axis, value); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_speed")]
    public static void SetSpeed(float speed)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.SetSpeed(speed); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_speed")]
    public static float GetSpeed()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return 1.0f;
        try { return s.GetSpeed(); } catch { return 1.0f; }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_ctrl_skip")]
    public static void SetCtrlSkip(int held)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.SetCtrlSkip(held != 0); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_request_return_to_title")]
    public static void RequestReturnToTitle()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.RequestReturnToTitle(); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_request_redraw")]
    public static void RequestRedraw()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.RequestRedraw(); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_gpu_reset_textures")]
    public static void GpuResetTextures()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.ResetGpuTextures(); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_trim_memory")]
    public static void TrimMemory(int level)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.TrimMemory(level); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_flush_saves")]
    public static void FlushSaves()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.FlushSaves(); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_step_timings")]
    public static void GetStepTimings(int* lowerUs, int* drawUs)
    {
        int l = 0, d = 0;
        EngineSession? s = TryAcquireSession();
        if (s != null)
        {
            try { s.GetStepTimings(out l, out d); } catch { }
            finally { ReleaseSession(); }
        }
        if (lowerUs != null) *lowerUs = l;
        if (drawUs != null) *drawUs = d;
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_is_waiting")]
    public static int IsWaiting()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return 0;
        try { return s.IsWaiting ? 1 : 0; } catch { return 0; }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_is_modal_movie_playing")]
    public static int IsModalMoviePlaying()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return 0;
        try { return s.IsModalMoviePlaying ? 1 : 0; } catch { return 0; }
        finally { ReleaseSession(); }
    }

#if !EUSHULLY_SWITCH
    [UnmanagedCallersOnly(EntryPoint = "ome_set_movies_paused")]
    public static void SetMoviesPaused(int paused)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.SetMoviesPaused(paused != 0); } catch { }
        finally { ReleaseSession(); }
    }
#endif

    [UnmanagedCallersOnly(EntryPoint = "ome_get_step_count")]
    public static int GetStepCount(long* outSteps)
    {
        if (outSteps == null) return -1;
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            *outSteps = s.Steps;
            return 0;
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_last_error")]
    public static int GetLastError(byte* outBuf, int outCap)
    {
        string? err = null;
        EngineSession? s = TryAcquireSession();
        if (s != null)
        {
            try { err = s.LastError; } catch { }
            finally { ReleaseSession(); }
        }
        try
        {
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
        if (outVal == null) return -1;
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            return s.TryReadGlobalInt(addr, out *outVal) ? 0 : -1;
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_write_global_int")]
    public static int WriteGlobalInt(int addr, long val)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            return s.TryWriteGlobalInt(addr, val) ? 0 : -1;
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_read_global_string")]
    public static int ReadGlobalString(int addr, byte* outUtf8, int outCap)
    {
        if (outUtf8 == null || outCap <= 0) return -1;
        EngineSession? s = TryAcquireSession();
        if (s == null)
        {
            outUtf8[0] = 0;
            return -1;
        }
        try
        {
            return s.TryReadGlobalString(addr, outUtf8, outCap);
        }
        catch
        {
            outUtf8[0] = 0;
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_read_global_int_batch")]
    public static int ReadGlobalIntBatch(int* addrs, int count, long* outVals)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            return s.TryReadGlobalIntBatch(addrs, count, outVals);
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_write_global_int_batch")]
    public static int WriteGlobalIntBatch(int* addrs, long* vals, int count)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            return s.TryWriteGlobalIntBatch(addrs, vals, count);
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_query_items_json")]
    public static int QueryItemsJson(
        int nameBase, int nameStride, int nameOffset,
        int stockBase, int catBase, int auxBase, int aux2Base,
        int minId, int maxId, byte* outJson, int outCap)
    {
        if (outJson == null || outCap < 3)
        {
            if (outJson != null && outCap > 0)
                outJson[0] = 0;
            return -1;
        }
        EngineSession? s = TryAcquireSession();
        if (s == null)
        {
            outJson[0] = 0;
            return -1;
        }
        try
        {
            return s.TryQueryItemsJson(
                nameBase, nameStride, nameOffset,
                stockBase, catBase, auxBase, aux2Base,
                minId, maxId, outJson, outCap);
        }
        catch
        {
            outJson[0] = 0;
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_get_saved_int_limit")]
    public static int GetSavedIntLimit()
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return 0;
        try
        {
            return Math.Max(0, s.SavedIntLimit);
        }
        catch
        {
            return 0;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_scan_global_ints")]
    public static int ScanGlobalInts(
        int mode, long targetValue, int maxAddr,
        int* outAddrs, long* outVals, int maxResults)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return -1;
        try
        {
            return s.ScanGlobalInts(mode, targetValue, maxAddr, outAddrs, outVals, maxResults);
        }
        catch
        {
            return -1;
        }
        finally
        {
            ReleaseSession();
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_ai_capture_enabled")]
    public static void SetAiCaptureEnabled(int enabled)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.SetAiCaptureEnabled(enabled != 0); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_set_ai_inject_enabled")]
    public static void SetAiInjectEnabled(int enabled, int preferSc)
    {
        EngineSession? s = TryAcquireSession();
        if (s == null) return;
        try { s.SetAiInjectEnabled(enabled != 0, preferSc != 0); } catch { }
        finally { ReleaseSession(); }
    }

    [UnmanagedCallersOnly(EntryPoint = "ome_destroy")]
    public static void Destroy()
    {
        lock (LifecycleGate)
        {
            DestroyCurrentSessionLocked();
        }
    }

#if EUSHULLY_SWITCH
    private static void WriteSwitchError(Exception error, byte* output, int cap)
    {
        Trace.WriteLine(error);
        WriteUtf8Safe(SwitchZip.ErrorKey(error), output, cap);
    }

    public static int SwitchRememberSaveFolder(byte* root, byte* game, byte* id, byte* output, int cap)
    {
        try
        {
            SwitchOnline.RememberSaveFolder(new string((sbyte*)root), new string((sbyte*)game), new string((sbyte*)id));
            return 0;
        }
        catch (Exception ex)
        {
            WriteSwitchError(ex, output, cap);
            return -1;
        }
    }

    public static int SwitchDetectCodePage(byte* path)
    {
        try { return EngineSession.DetectSwitchCodePage(new string((sbyte*)path)); }
        catch { return 0; }
    }

    public static int SwitchModifierProfile(byte* path, byte* output, int cap)
    {
        try { return WriteUtf8Safe(EngineSession.SwitchInstalledProfileId(new string((sbyte*)path)), output, cap); }
        catch { return WriteUtf8Safe("", output, cap); }
    }

    public static int SwitchPatchAction(int action, byte* root, byte* game, byte* output, int cap)
    {
        lock (LifecycleGate)
        {
            try
            {
                lock (StateGate)
                    if (_session != null || _destroying)
                        throw SwitchZip.UserError(new InvalidOperationException("Exit the game before managing patches."));
                var patches = new SwitchPatches(new string((sbyte*)root), new string((sbyte*)game));
                switch (action)
                {
                    case 0: return (patches.HasArchive ? 1 : 0) | (patches.HasBackup ? 2 : 0);
                    case 1: patches.Apply(); break;
                    case 2: patches.Restore(); break;
                    default: throw new ArgumentOutOfRangeException(nameof(action));
                }
                return 0;
            }
            catch (Exception ex)
            {
                WriteSwitchError(ex, output, cap);
                return -1;
            }
        }
    }

    public static int SwitchUpdateCheck(int consent, byte* commit, byte* output, int cap,
        delegate* unmanaged[Cdecl]<byte*, byte*, int, int*, nint, int> fetch,
        delegate* unmanaged[Cdecl]<int, int, int> progress)
    {
        if (consent != SwitchOnline.TermsVersion)
            return -1;
        try
        {
            var (status, runId) = SwitchUpdates.Check(new string((sbyte*)commit), url =>
            {
                var buffer = new byte[2 * 1024 * 1024];
                int length = 0;
                fixed (byte* remote = Encoding.UTF8.GetBytes(url + '\0'), data = buffer)
                {
                    int code = fetch(remote, data, buffer.Length, &length, (nint)progress);
                    int safeLen = Math.Clamp(length, 0, buffer.Length);
                    return (code, buffer[..safeLen]);
                }
            });
            WriteUtf8Safe(runId, output, cap);
            return status;
        }
        catch (Exception ex)
        {
            WriteSwitchError(ex, output, cap);
            return -1;
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchDownload
    {
        public byte* Url, Path;
        public long Offset, Limit;
        public int Retry;
    }

    public static int SwitchOnlineAction(int action, int consent, int concurrency, byte* root, byte* id, byte* output, int cap,
        delegate* unmanaged[Cdecl]<SwitchDownload*, int, long, long, nint, byte*, int, int> fetch,
        delegate* unmanaged[Cdecl]<byte*, byte*, nint, int> hash,
        delegate* unmanaged[Cdecl]<int, int, int> progress)
    {
        if (consent != SwitchOnline.TermsVersion)
            return -1;
        lock (LifecycleGate)
        {
            try
            {
                lock (StateGate)
                    if (_session != null || _destroying)
                        throw SwitchZip.UserError(new InvalidOperationException("Exit the game before installing downloads."));
                string result = SwitchOnline.Run(new string((sbyte*)root), new string((sbyte*)id), action, concurrency,
                    (downloads, done, total) =>
                    {
                        byte[] urls = Encoding.UTF8.GetBytes(string.Join('\0', downloads.Select(item => item.Url)) + '\0');
                        byte[] paths = Encoding.UTF8.GetBytes(string.Join('\0', downloads.Select(item => item.Path)) + '\0');
                        var error = new byte[512];
                        var batchArr = new SwitchDownload[downloads.Length];
                        fixed (SwitchDownload* batch = batchArr)
                        fixed (byte* err = error, remote = urls, local = paths)
                        {
                            int urlOffset = 0, pathOffset = 0;
                            for (int i = 0; i < downloads.Length; ++i)
                            {
                                var item = downloads[i];
                                batch[i] = new() { Url = remote + urlOffset, Path = local + pathOffset,
                                    Offset = item.Offset, Limit = item.Limit };
                                urlOffset += Encoding.UTF8.GetByteCount(item.Url) + 1;
                                pathOffset += Encoding.UTF8.GetByteCount(item.Path) + 1;
                            }
                            CheckDownloadResult(fetch(batch, downloads.Length, done, total, (nint)progress, err, error.Length), err);
                            int retries = 0;
                            for (int i = 0; i < downloads.Length; ++i)
                            {
                                if (batch[i].Retry == 0)
                                {
                                    done += batch[i].Limit;
                                    continue;
                                }
                                File.Delete(downloads[i].Path);
                                batch[i].Offset = 0;
                                batch[retries++] = batch[i];
                            }
                            if (retries > 0)
                                CheckDownloadResult(fetch(batch, retries, done, total, (nint)progress, err, error.Length), err);
                        }
                    },
                    (path, expected) =>
                    {
                        fixed (byte* local = Encoding.UTF8.GetBytes(path + '\0'), digest = expected)
                            return hash(local, digest, (nint)progress);
                    },
                    (phase, percent) =>
                    {
                        if (progress(phase, percent) != 0)
                            throw SwitchZip.UserError(new OperationCanceledException("Download paused. Select the same game to resume."));
                    }, EngineSession.ValidateSwitchInstall, EngineSession.SwitchInstalledProfileId);
                WriteUtf8Safe(result, output, cap);
                return 0;
            }
            catch (Exception ex)
            {
                WriteSwitchError(ex, output, cap);
                return -1;
            }
        }
    }

    private static void CheckDownloadResult(int status, byte* error)
    {
        if (status == -2)
            throw SwitchZip.UserError(new OperationCanceledException("Download paused. Select the same game to resume."));
        if (status < 0)
            throw SwitchZip.UserError(new IOException(new string((sbyte*)error)));
    }

    public static int SwitchImportAction(byte* root, byte* source, byte* output, int cap,
        delegate* unmanaged[Cdecl]<int, int, int> progress)
    {
        lock (LifecycleGate)
        {
            try
            {
                string basePath = new((sbyte*)root);
                if (source == null)
                {
                    string list = string.Join('\n', SwitchImport.Sources(basePath));
                    int size = Encoding.UTF8.GetByteCount(list);
                    if (size < cap)
                        WriteUtf8Safe(list, output, cap);
                    return size;
                }
                long lastUpdate = 0;
                int lastPhase = -1, lastPercent = -1;
                string game = SwitchImport.Install(basePath, new string((sbyte*)source),
                    EngineSession.ValidateSwitchInstall,
                    (phase, done, total) =>
                    {
                        int percent = total > 0 ? (int)(100 * done / total) : 0;
                        long now = Environment.TickCount64;
                        if (phase == lastPhase && percent == lastPercent && now - lastUpdate < 100)
                            return;
                        (lastPhase, lastPercent, lastUpdate) = (phase, percent, now);
                        if (progress != null && progress(phase, percent) != 0)
                            throw SwitchZip.UserError(new OperationCanceledException("Import cancelled."));
                    });
                WriteUtf8Safe(game, output, cap);
                return 0;
            }
            catch (Exception ex)
            {
                WriteSwitchError(ex, output, cap);
                return -1;
            }
        }
    }

#endif

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchBlitArgs
    {
        public byte* Dst;
        public byte* Src;
        public int DstW, DstH, SrcW, SrcH, SrcX, SrcY, Width, Height;
        public double MXX, MXY, MYX, MYY, MTX, MTY;
        public long Tint;
        public float TintStrength, Opacity;
        public int MultiplyTint, Blend;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchFillArgs
    {
        public byte* Dst;
        public int DstW, DstH, Width, Height;
        public double MXX, MXY, MYX, MYY, MTX, MTY;
        public long Color;
        public float Opacity;
        public int Pad1;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchPolygonArgs
    {
        public byte* Dst;
        public Ome.Engine.Devices.FramePolygonVertex* Vertices;
        public byte* First;
        public byte* Second;
        public int DstW, DstH, VertexCount, Blend;
        public float Opacity;
        public int FirstW, FirstH, SecondW, SecondH, Pad0;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchBufferOpArgs
    {
        public byte* Dst;
        public byte* Src;
        public int Op, ByteLen, Arg0, Arg1, Arg2, Pad0;
        public long Arg64;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchGlyphArgs
    {
        public byte* Dst;
        public byte* Coverage;
        public int* OffsetsXy;
        public int DstW, DstH, MaskW, MaskH, MaskStride;
        public int OriginX, OriginY, BaselineX, BaselineY;
        public int OffsetCount, Monochrome, CoverageShift, CoverageAlphaMode, DrawMain;
        public long EffectRgb, TextRgb;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchLzssArgs
    {
        public byte* Src;
        public byte* Dst;
        public int SrcLen, ExpectedSize;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchAgfConvertArgs
    {
        public byte* Src;
        public byte* Alpha;
        public uint* Palette;
        public byte* Dst;
        public int Width, Height, SrcStride, Bpp, HasAlpha, TopDown, UseSrcAlpha, Pad0;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchPngDecodeArgs
    {
        public byte* PngBytes;
        public byte* OutRgba;
        public int PngLen, OutCap, OutW, OutH, ProbeOnly, Pad0;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchSurfaceOpArgs
    {
        public byte* Dst;
        public byte* Src;
        public byte* Bg;
        public byte* Mask;
        public int Op, DstW, DstH, SrcW, SrcH, BgW, BgH, MaskW, MaskH;
        public int Sx, Sy, Sw, Sh, Dx, Dy, Dw, Dh;
        public int ClipL, ClipT, ClipR, ClipB, Alpha, Flags, Pad0;
        public long Color;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public unsafe struct SwitchLeafArgs
    {
        public float* Vertices;          // vertex_count * 6 floats: (px, py, pz, nx, ny, nz)
        public int* Indices;             // triangle_count * 3 int
        public int* TriMaterials;        // triangle_count int
        public float* Materials;         // material_count * 7 floats: (diffRGBA, emisRGB)
        public float* ViewProjM;         // 16 floats: row-major 4x4 viewProjection matrix
        public float* Lights;            // light_count * 6 floats: (toLightXYZ, diffRGB)
        public Ome.Engine.Devices.FramePolygonVertex* OutVerts;
        public int VertexCount;
        public int TriangleCount;
        public int MaterialCount;
        public int LightCount;
        public int OutCap;
        public uint LeafColorArgb;
        public float ViewportW;
        public float ViewportH;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float RotYaw;
        public float RotPitch;
        public float RotRoll;
        public float Scale;
        public float Fade;
        public float AmbR;
        public float AmbG;
        public float AmbB;
        public float Pad0;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public unsafe struct SwitchAgercOpArgs
    {
        public int* WallX;
        public int* WallY;
        public int* Points;
        public int* Boxes;
        public int* PointCounts;
        public int* WallCollides;
        public int* OutResult;
        public int SubOp;
        public int Count;
        public int FromX;
        public int FromY;
        public int ToX;
        public int ToY;
        public int Radius;
        public int RadiusSq;
        public int StartPoly;
        public int StartEdge;
        public int QueryX;
        public int QueryY;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SwitchNativeAccelTable
    {
        public int AbiVersion;
        public int Pad0;
        public delegate* unmanaged[Cdecl]<SwitchBlitArgs*, void> BlitRgba;
        public delegate* unmanaged[Cdecl]<SwitchFillArgs*, void> FillRgba;
        public delegate* unmanaged[Cdecl]<SwitchPolygonArgs*, void> DrawPolygon;
        public delegate* unmanaged[Cdecl]<SwitchBufferOpArgs*, int> BufferOp;
        public delegate* unmanaged[Cdecl]<SwitchGlyphArgs*, int> DrawGlyph;
        public delegate* unmanaged[Cdecl]<SwitchLzssArgs*, int> LzssDecode;
        public delegate* unmanaged[Cdecl]<SwitchAgfConvertArgs*, void> AgfConvert;
        public delegate* unmanaged[Cdecl]<SwitchPngDecodeArgs*, int> PngDecode;
        public delegate* unmanaged[Cdecl]<SwitchSurfaceOpArgs*, int> SurfaceOp;
        public delegate* unmanaged[Cdecl]<void> ConfigureEngineThread;
        public delegate* unmanaged[Cdecl]<SwitchLeafArgs*, int> LowerLeaf;
    }

    private const int SwitchNativeAccelAbiVersion = 4;
    private const int SwitchBufFillU32 = 0;
    private const int SwitchBufBakeColorKey = 1;
    private const int SwitchBufSetAlphaOpaque = 2;
    private const int SwitchBufBlendTransition = 3;
    private const int SwitchBufHasNonOpaqueAlpha = 4;
    private const int SwitchBufMosaic = 5;
    private const int SwitchBufCrc32Msb = 6;
    private const int SwitchBufCrc32Reflected = 7;
    private const int SwitchBufRevealRects = 8;
    private const int SwitchBufSetClipRect = 9;
    private const int SwitchBufAgercOp = 10;

    private const int SwitchAgercFindClash = 0;
    private const int SwitchAgercPointInPolygons = 1;

    private const int SwitchSurfFillRect = 0;
    private const int SwitchSurfBlitAlphaKey = 1;
    private const int SwitchSurfScaleBlitAlphaKey = 2;
    private const int SwitchSurfScaleCopyRect = 3;
    private const int SwitchSurfTintRect = 4;
    private const int SwitchSurfAlphaBlendOver = 5;
    private const int SwitchSurfAdditiveBlendOver = 6;
    private const int SwitchSurfMaskedBlendOver = 7;
    private const int SwitchSurfMovieMaskExtract = 8;
    private const int SwitchSurfMovieMaskApply = 9;
    private const int SwitchSurfMosaicRect = 10;
    private const int SwitchSurfCopyRect = 11;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool VerifySwitchBlendKindAbi()
        => CheckBlendKind(Ome.Engine.Model.BlendKind.Opaque, 0)
        && CheckBlendKind(Ome.Engine.Model.BlendKind.Alpha, 1)
        && CheckBlendKind(Ome.Engine.Model.BlendKind.Additive, 2)
        && CheckBlendKind(Ome.Engine.Model.BlendKind.Subtractive, 3)
        && CheckBlendKind(Ome.Engine.Model.BlendKind.Copy, 4)
        && CheckBlendKind(Ome.Engine.Model.BlendKind.CopyAll, 5);

    private static bool CheckBlendKind(Ome.Engine.Model.BlendKind kind, int expected)
        => (int)kind == expected;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool TryRegisterSwitchDrawPolygon(delegate* unmanaged[Cdecl]<SwitchPolygonArgs*, void> drawPolygon)
    {
        if (drawPolygon == null || sizeof(Ome.Engine.Devices.FramePolygonVertex) != 20)
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeDrawPolygon = null;
            return false;
        }
        Ome.Engine.Model.SoftwareAffineRasterizer.NativeDrawPolygon =
            (dst, dstW, dstH, vertices, blend, opacity, first, firstW, firstH, second, secondW, secondH) =>
            {
                if (dst.Length < (long)dstW * dstH * 4 || vertices.Length < 3)
                    return;
                if (first != null && first.Length < (long)firstW * firstH * 4)
                    first = null;
                if (second != null && second.Length < (long)secondW * secondH * 4)
                    second = null;
                fixed (byte* d = dst, f = first, s = second)
                fixed (Ome.Engine.Devices.FramePolygonVertex* v = vertices)
                {
                    SwitchPolygonArgs args = new()
                    {
                        Dst = d, Vertices = v, First = f, Second = s,
                        DstW = dstW, DstH = dstH, VertexCount = vertices.Length,
                        Blend = (int)blend, Opacity = opacity,
                        FirstW = first != null ? firstW : 0, FirstH = first != null ? firstH : 0,
                        SecondW = second != null ? secondW : 0, SecondH = second != null ? secondH : 0,
                    };
                    drawPolygon(&args);
                }
            };
        return true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool TryRegisterSwitchLowerLeaf(delegate* unmanaged[Cdecl]<SwitchLeafArgs*, int> lowerLeaf)
    {
        if (lowerLeaf == null
            || sizeof(SwitchLeafArgs) != 136
            || sizeof(Ome.Engine.Sys4.XMeshVertex) != 24
            || sizeof(System.Numerics.Matrix4x4) != 64)
        {
            Ome.Engine.Hosting.NativeAcceleration.LowerLeaf = null;
            return false;
        }
        Ome.Engine.Hosting.NativeAcceleration.LowerLeaf =
            (Ome.Engine.Sys4.XMeshVertex[] vertices, int[] indices, int[] triMaterials, float[] materials, int materialCount,
             in System.Numerics.Matrix4x4 viewProj, ReadOnlySpan<float> lights, int lightCount,
             float viewportW, float viewportH,
             float posX, float posY, float posZ, float rotYaw, float rotPitch, float rotRoll,
             float scale, float fade, float ambR, float ambG, float ambB, uint leafColorArgb,
             Span<Ome.Engine.Devices.FramePolygonVertex> outVerts) =>
            {
                int triCount = indices.Length / 3;
                if (vertices.Length == 0 || triCount <= 0 || outVerts.Length < 3)
                    return 0;
                if (materialCount <= 0 || materials.Length < materialCount * 7)
                    return -1;
                if (materialCount > 1 && triMaterials.Length < triCount)
                    return -1;
                if (lightCount < 0 || lights.Length < lightCount * 6)
                    return -1;
                System.Numerics.Matrix4x4 vpCopy = viewProj;
                fixed (Ome.Engine.Sys4.XMeshVertex* v = vertices)
                fixed (int* idx = indices, tm = triMaterials)
                fixed (float* mat = materials, lgt = lights)
                fixed (Ome.Engine.Devices.FramePolygonVertex* outV = outVerts)
                {
                    SwitchLeafArgs args = new()
                    {
                        Vertices = (float*)v,
                        Indices = idx,
                        TriMaterials = tm,
                        Materials = mat,
                        ViewProjM = &vpCopy.M11,
                        Lights = lightCount > 0 ? lgt : null,
                        OutVerts = outV,
                        VertexCount = vertices.Length,
                        TriangleCount = triCount,
                        MaterialCount = materialCount,
                        LightCount = lightCount,
                        OutCap = outVerts.Length,
                        LeafColorArgb = leafColorArgb,
                        ViewportW = viewportW,
                        ViewportH = viewportH,
                        PosX = posX,
                        PosY = posY,
                        PosZ = posZ,
                        RotYaw = rotYaw,
                        RotPitch = rotPitch,
                        RotRoll = rotRoll,
                        Scale = scale,
                        Fade = fade,
                        AmbR = ambR,
                        AmbG = ambG,
                        AmbB = ambB,
                        Pad0 = 0f,
                    };
                    return lowerLeaf(&args);
                }
            };
        return true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool TryRegisterSwitchRevealRects(delegate* unmanaged[Cdecl]<SwitchBufferOpArgs*, int> bufferOp)
    {
        if (bufferOp == null || sizeof(Ome.Engine.Devices.FrameRect) != 16)
        {
            Ome.Engine.Hosting.NativeAcceleration.RevealRects = null;
            return false;
        }
        Ome.Engine.Hosting.NativeAcceleration.RevealRects =
            (byte[] dst, byte[] src, int width, int height, ReadOnlySpan<Ome.Engine.Devices.FrameRect> rects) =>
            {
                if (width <= 0 || height <= 0) return true;
                int safeLen = Math.Min(dst.Length, src.Length);
                if (safeLen < (long)width * height * 4) return false;
                if (rects.IsEmpty) return true;
                fixed (byte* d = dst, s = src)
                fixed (Ome.Engine.Devices.FrameRect* r = rects)
                {
                    SwitchBufferOpArgs args = new()
                    {
                        Dst = d,
                        Src = s,
                        Op = SwitchBufRevealRects,
                        ByteLen = safeLen,
                        Arg0 = width,
                        Arg1 = height,
                        Arg2 = rects.Length,
                        Arg64 = unchecked((long)(nuint)r),
                    };
                    return bufferOp(&args) != 0;
                }
            };
        return true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool TryRegisterSwitchAgerc(delegate* unmanaged[Cdecl]<SwitchBufferOpArgs*, int> bufferOp)
    {
        if (bufferOp == null || sizeof(SwitchAgercOpArgs) != 104)
        {
            Ome.Engine.Hosting.NativeAcceleration.AgercFindClash = null;
            Ome.Engine.Hosting.NativeAcceleration.AgercPointInPolygons = null;
            return false;
        }
        Ome.Engine.Hosting.NativeAcceleration.AgercFindClash =
            (int[] wallX, int[] wallY, int[] points, int[] boxes, int[] pointCounts, int[] wallCollides,
             int count, int fromX, int fromY, ref int toX, ref int toY, int radius, int radiusSq,
             int startPoly, int startEdge, Span<int> outResult) =>
            {
                if (count <= 0 || outResult.Length < 7
                    || wallX.Length < count * 100 || wallY.Length < count * 100
                    || points.Length < count * 200 || boxes.Length < count * 4
                    || pointCounts.Length < count || wallCollides.Length < count)
                    return -1;
                fixed (int* wx = wallX, wy = wallY, pts = points, bx = boxes, pc = pointCounts, wc = wallCollides, o = outResult)
                {
                    SwitchAgercOpArgs agercArgs = new()
                    {
                        WallX = wx, WallY = wy, Points = pts, Boxes = bx,
                        PointCounts = pc, WallCollides = wc, OutResult = o,
                        SubOp = SwitchAgercFindClash, Count = count,
                        FromX = fromX, FromY = fromY, ToX = toX, ToY = toY,
                        Radius = radius, RadiusSq = radiusSq,
                        StartPoly = startPoly, StartEdge = startEdge,
                    };
                    SwitchBufferOpArgs bufArgs = new()
                    {
                        Op = SwitchBufAgercOp,
                        Arg0 = SwitchAgercFindClash,
                        Arg64 = unchecked((long)(nuint)(&agercArgs)),
                    };
                    int rc = bufferOp(&bufArgs);
                    if (rc == 1)
                    {
                        toX = outResult[4];
                        toY = outResult[5];
                    }
                    return rc;
                }
            };
        Ome.Engine.Hosting.NativeAcceleration.AgercPointInPolygons =
            (int[] points, int[] boxes, int[] pointCounts, int count, int x, int y) =>
            {
                if (count <= 0 || points.Length < count * 200 || boxes.Length < count * 4 || pointCounts.Length < count)
                    return -2;
                fixed (int* pts = points, bx = boxes, pc = pointCounts)
                {
                    SwitchAgercOpArgs agercArgs = new()
                    {
                        Points = pts, Boxes = bx, PointCounts = pc,
                        SubOp = SwitchAgercPointInPolygons, Count = count,
                        QueryX = x, QueryY = y,
                    };
                    SwitchBufferOpArgs bufArgs = new()
                    {
                        Op = SwitchBufAgercOp,
                        Arg0 = SwitchAgercPointInPolygons,
                        Arg64 = unchecked((long)(nuint)(&agercArgs)),
                    };
                    return bufferOp(&bufArgs);
                }
            };
        return true;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void TrySetSwitchMaxQueuedCatchUpsLimit()
    {
        // Bound op 0xcf catch-up bursts so a slow load/render frame on Switch never triggers a 127-frame spiral.
        Ome.Engine.Vm.VirtualMachine.MaxQueuedCatchUpsLimit = 4;
    }

    public static int SwitchRegisterNativeAccel(SwitchNativeAccelTable* table)
    {
        if (table == null || table->AbiVersion != SwitchNativeAccelAbiVersion || !VerifySwitchBlendKindAbi())
            return -1;

        var blit = table->BlitRgba;
        var fill = table->FillRgba;
        var drawPolygon = table->DrawPolygon;
        var bufferOp = table->BufferOp;
        var drawGlyph = table->DrawGlyph;
        var lzssDecode = table->LzssDecode;
        var agfConvert = table->AgfConvert;
        var pngDecode = table->PngDecode;
        var surfaceOp = table->SurfaceOp;
        var configureThread = table->ConfigureEngineThread;
        var lowerLeaf = table->LowerLeaf;

        int mask = 0;

        // Bit 0 (0x001): BlitRgba
        if (blit != null)
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeBlit =
                (dst, dstW, dstH, src, srcW, srcH, srcX, srcY, width, height, m, tint, tintStrength, opacity, multiplyTint, blend) =>
                {
                    if (dst.Length < (long)dstW * dstH * 4 || src.Length < (long)srcW * srcH * 4)
                        return;
                    fixed (byte* d = dst, s = src)
                    {
                        SwitchBlitArgs args = new()
                        {
                            Dst = d, Src = s,
                            DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                            SrcX = srcX, SrcY = srcY, Width = width, Height = height,
                            MXX = m.XX, MXY = m.XY, MYX = m.YX, MYY = m.YY, MTX = m.TX, MTY = m.TY,
                            Tint = tint, TintStrength = tintStrength, Opacity = opacity,
                            MultiplyTint = multiplyTint ? 1 : 0, Blend = (int)blend,
                        };
                        blit(&args);
                    }
                };
            mask |= 0x001;
        }
        else
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeBlit = null;
        }

        // Bit 1 (0x002): FillRgba
        if (fill != null)
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeFill =
                (dst, dstW, dstH, width, height, m, color, opacity) =>
                {
                    if (dst.Length < (long)dstW * dstH * 4)
                        return;
                    fixed (byte* d = dst)
                    {
                        SwitchFillArgs args = new()
                        {
                            Dst = d, DstW = dstW, DstH = dstH, Width = width, Height = height,
                            MXX = m.XX, MXY = m.XY, MYX = m.YX, MYY = m.YY, MTX = m.TX, MTY = m.TY,
                            Color = color, Opacity = opacity,
                        };
                        fill(&args);
                    }
                };
            mask |= 0x002;
        }
        else
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeFill = null;
        }

        // Bit 2 (0x004): DrawPolygon (independently guarded by sizeof(FramePolygonVertex) == 20)
        try
        {
            if (TryRegisterSwitchDrawPolygon(drawPolygon))
                mask |= 0x004;
        }
        catch
        {
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeDrawPolygon = null;
        }

        // Bit 3 (0x008): BufferOp
        if (bufferOp != null)
        {
            Ome.Engine.Hosting.ReferenceRenderer.NativeBakeColorKey = (px, length, colorKey) =>
            {
                int safeLen = Math.Min(length, px.Length);
                if (safeLen < 4) return;
                fixed (byte* p = px)
                {
                    SwitchBufferOpArgs args = new() { Dst = p, Op = SwitchBufBakeColorKey, ByteLen = safeLen, Arg64 = colorKey };
                    bufferOp(&args);
                }
            };

            Ome.Engine.Model.LegacyScreenTransitionComposite.NativeBlendTargetOverSource = (target, source, alpha) =>
            {
                int safeLen = Math.Min(target.Length, source.Length);
                if (safeLen < 4) return;
                fixed (byte* t = target, s = source)
                {
                    SwitchBufferOpArgs args = new() { Dst = t, Src = s, Op = SwitchBufBlendTransition, ByteLen = safeLen, Arg0 = alpha };
                    bufferOp(&args);
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.FillU32 = (dst, length, packed) =>
            {
                int safeLen = Math.Min(length, dst.Length);
                if (safeLen <= 0) return;
                fixed (byte* d = dst)
                {
                    SwitchBufferOpArgs args = new() { Dst = d, Op = SwitchBufFillU32, ByteLen = safeLen, Arg0 = unchecked((int)packed) };
                    bufferOp(&args);
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SetAlphaOpaque = (dst, length) =>
            {
                int safeLen = Math.Min(length, dst.Length);
                if (safeLen < 4) return;
                fixed (byte* d = dst)
                {
                    SwitchBufferOpArgs args = new() { Dst = d, Op = SwitchBufSetAlphaOpaque, ByteLen = safeLen };
                    bufferOp(&args);
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.HasNonOpaqueAlpha = (src, length) =>
            {
                int safeLen = Math.Min(length, src.Length);
                if (safeLen < 4) return false;
                fixed (byte* s = src)
                {
                    SwitchBufferOpArgs args = new() { Src = s, Op = SwitchBufHasNonOpaqueAlpha, ByteLen = safeLen };
                    return bufferOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.Mosaic = (pixels, width, height, dot) =>
            {
                if (pixels.Length < (long)width * height * 4) return;
                fixed (byte* p = pixels)
                {
                    SwitchBufferOpArgs args = new() { Dst = p, Op = SwitchBufMosaic, Arg0 = width, Arg1 = height, Arg2 = dot };
                    bufferOp(&args);
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.Crc32Msb = data =>
            {
                fixed (byte* s = data)
                {
                    SwitchBufferOpArgs args = new() { Src = s, Op = SwitchBufCrc32Msb, ByteLen = data.Length };
                    return unchecked((uint)bufferOp(&args));
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.Crc32Reflected = data =>
            {
                fixed (byte* s = data)
                {
                    SwitchBufferOpArgs args = new() { Src = s, Op = SwitchBufCrc32Reflected, ByteLen = data.Length };
                    return unchecked((uint)bufferOp(&args));
                }
            };

            Ome.Engine.Model.SoftwareAffineRasterizer.NativeSetClipRect = (x0, y0, x1, y1, enabled) =>
            {
                long packedOrigin = enabled
                    ? unchecked((long)(((ulong)(uint)y0 << 32) | (uint)x0))
                    : 0L;
                SwitchBufferOpArgs args = new()
                {
                    Op = SwitchBufSetClipRect,
                    Arg0 = enabled ? x1 : 0,
                    Arg1 = enabled ? y1 : 0,
                    Arg2 = enabled ? 1 : 0,
                    Arg64 = packedOrigin,
                };
                bufferOp(&args);
            };

            try
            {
                TryRegisterSwitchAgerc(bufferOp);
            }
            catch
            {
                Ome.Engine.Hosting.NativeAcceleration.AgercFindClash = null;
                Ome.Engine.Hosting.NativeAcceleration.AgercPointInPolygons = null;
            }

            mask |= 0x008;
        }
        else
        {
            Ome.Engine.Hosting.ReferenceRenderer.NativeBakeColorKey = null;
            Ome.Engine.Model.LegacyScreenTransitionComposite.NativeBlendTargetOverSource = null;
            Ome.Engine.Hosting.NativeAcceleration.FillU32 = null;
            Ome.Engine.Hosting.NativeAcceleration.SetAlphaOpaque = null;
            Ome.Engine.Hosting.NativeAcceleration.HasNonOpaqueAlpha = null;
            Ome.Engine.Hosting.NativeAcceleration.Mosaic = null;
            Ome.Engine.Hosting.NativeAcceleration.Crc32Msb = null;
            Ome.Engine.Hosting.NativeAcceleration.Crc32Reflected = null;
            Ome.Engine.Model.SoftwareAffineRasterizer.NativeSetClipRect = null;
            Ome.Engine.Hosting.NativeAcceleration.AgercFindClash = null;
            Ome.Engine.Hosting.NativeAcceleration.AgercPointInPolygons = null;
        }

        // Bit 4 (0x010): DrawGlyph
        if (drawGlyph != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.DrawGlyph =
                (dst, dstW, dstH, coverage, maskW, maskH, maskStride, originX, originY,
                 baselineX, baselineY, offsetsXy, monochrome, coverageShift, coverageAlphaMode,
                 drawMain, effectRgb, textRgb) =>
                {
                    if (dst.Length < (long)dstW * dstH * 4 || maskW <= 0 || maskH <= 0 || maskStride < maskW
                        || coverage.Length < (long)(maskH - 1) * maskStride + maskW)
                        return false;
                    fixed (byte* d = dst, cov = coverage)
                    fixed (int* offs = offsetsXy)
                    {
                        SwitchGlyphArgs args = new()
                        {
                            Dst = d, Coverage = cov, OffsetsXy = offs,
                            DstW = dstW, DstH = dstH, MaskW = maskW, MaskH = maskH, MaskStride = maskStride,
                            OriginX = originX, OriginY = originY, BaselineX = baselineX, BaselineY = baselineY,
                            OffsetCount = offsetsXy.Length >> 1, Monochrome = monochrome ? 1 : 0,
                            CoverageShift = coverageShift, CoverageAlphaMode = coverageAlphaMode,
                            DrawMain = drawMain ? 1 : 0, EffectRgb = effectRgb, TextRgb = textRgb,
                        };
                        return drawGlyph(&args) != 0;
                    }
                };
            mask |= 0x010;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.DrawGlyph = null;
        }

        // Bit 5 (0x020): LzssDecode
        if (lzssDecode != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.LzssDecode = (source, destination) =>
            {
                fixed (byte* s = source, d = destination)
                {
                    SwitchLzssArgs args = new() { Src = s, Dst = d, SrcLen = source.Length, ExpectedSize = destination.Length };
                    return lzssDecode(&args);
                }
            };
            mask |= 0x020;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.LzssDecode = null;
        }

        // Bit 6 (0x040): AgfConvert
        if (agfConvert != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.AgfConvert =
                (src, alpha, palette, dst, width, height, srcStride, bpp, hasAlpha, topDown, useSrcAlpha) =>
                {
                    if (dst.Length < (long)width * height * 4 || src.Length < (long)srcStride * height)
                        return;
                    if (hasAlpha && alpha.Length < (long)width * height)
                        hasAlpha = false;
                    fixed (byte* s = src, a = alpha, d = dst)
                    fixed (uint* pal = palette)
                    {
                        SwitchAgfConvertArgs args = new()
                        {
                            Src = s, Alpha = hasAlpha ? a : null, Palette = pal, Dst = d,
                            Width = width, Height = height, SrcStride = srcStride, Bpp = bpp,
                            HasAlpha = hasAlpha ? 1 : 0, TopDown = topDown ? 1 : 0, UseSrcAlpha = useSrcAlpha ? 1 : 0,
                        };
                        agfConvert(&args);
                    }
                };
            mask |= 0x040;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.AgfConvert = null;
        }

        // Bit 7 (0x080): PngDecode
        if (pngDecode != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.PngDecode =
                (ReadOnlySpan<byte> pngBytes, out int width, out int height, out byte[]? rgba) =>
                {
                    width = 0; height = 0; rgba = null;
                    fixed (byte* p = pngBytes)
                    {
                        SwitchPngDecodeArgs probe = new() { PngBytes = p, PngLen = pngBytes.Length, ProbeOnly = 1 };
                        int rc = pngDecode(&probe);
                        if (rc != 0) return rc;
                        long needed = (long)probe.OutW * probe.OutH * 4L;
                        if (probe.OutW <= 0 || probe.OutH <= 0 || needed > int.MaxValue) return -1;
                        var buffer = new byte[(int)needed];
                        fixed (byte* outPtr = buffer)
                        {
                            SwitchPngDecodeArgs dec = new()
                            {
                                PngBytes = p, OutRgba = outPtr,
                                PngLen = pngBytes.Length, OutCap = buffer.Length, ProbeOnly = 0,
                            };
                            rc = pngDecode(&dec);
                            if (rc != 0) return rc;
                            width = dec.OutW;
                            height = dec.OutH;
                            rgba = buffer;
                            return 0;
                        }
                    }
                };
            mask |= 0x080;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.PngDecode = null;
        }

        // Bit 8 (0x100): SurfaceOp (including MosaicRect via SwitchSurfMosaicRect = 10)
        if (surfaceOp != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.SurfaceFillRect = (dst, dstW, dstH, x, y, w, h, alpha, rgb) =>
            {
                if (dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Op = SwitchSurfFillRect, DstW = dstW, DstH = dstH,
                        Dx = x, Dy = y, Dw = w, Dh = h, Alpha = alpha, Color = rgb,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceBlitAlphaKey = (src, srcW, srcH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy, colorKey) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfBlitAlphaKey,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy, Color = colorKey,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceScaleBlitAlphaKey = (src, srcW, srcH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy, dw, dh, colorKey, clipL, clipT, clipR, clipB) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfScaleBlitAlphaKey,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy, Dw = dw, Dh = dh,
                        ClipL = clipL, ClipT = clipT, ClipR = clipR, ClipB = clipB, Color = colorKey,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceScaleCopyRect = (src, srcW, srcH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy, dw, dh, opaqueSource, clipL, clipT, clipR, clipB) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfScaleCopyRect,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy, Dw = dw, Dh = dh,
                        ClipL = clipL, ClipT = clipT, ClipR = clipR, ClipB = clipB,
                        Flags = opaqueSource ? 1 : 0,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceTintRect = (src, srcW, srcH, dst, dstW, dstH, x, y, w, h, alpha, rgb) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfTintRect,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Dx = x, Dy = y, Dw = w, Dh = h, Alpha = alpha, Color = rgb,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceAlphaBlendOver = (src, srcW, srcH, bg, bgW, bgH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy, alpha, colorKey) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || bg.Length < (long)bgW * bgH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, b = bg, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Bg = b, Op = SwitchSurfAlphaBlendOver,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH, BgW = bgW, BgH = bgH,
                        Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy, Alpha = alpha, Color = colorKey,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceAdditiveBlendOver = (src, srcW, srcH, bg, bgW, bgH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy, alpha, colorKey) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || bg.Length < (long)bgW * bgH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* s = src, b = bg, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Bg = b, Op = SwitchSurfAdditiveBlendOver,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH, BgW = bgW, BgH = bgH,
                        Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy, Alpha = alpha, Color = colorKey,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceMaskedBlendOver = (maskBuf, maskW, maskH, src, srcW, srcH, bg, bgW, bgH, dst, dstW, dstH, sx, sy, sw, sh, dx, dy) =>
            {
                if (maskBuf.Length < (long)maskW * maskH || src.Length < (long)srcW * srcH * 4
                    || bg.Length < (long)bgW * bgH * 4 || dst.Length < (long)dstW * dstH * 4) return false;
                fixed (byte* m = maskBuf, s = src, b = bg, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Bg = b, Mask = m, Op = SwitchSurfMaskedBlendOver,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH, BgW = bgW, BgH = bgH,
                        MaskW = maskW, MaskH = maskH, Sx = sx, Sy = sy, Sw = sw, Sh = sh, Dx = dx, Dy = dy,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.MovieMaskExtract = (src, srcW, srcH, dst, dstW, dstH) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH) return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfMovieMaskExtract,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.MovieMaskApply = (src, dst, dstW, dstH, maskBuf, maskW, maskH, x, y) =>
            {
                if (src.Length < (long)dstW * dstH * 4 || dst.Length < (long)dstW * dstH * 4 || maskBuf.Length < (long)maskW * maskH) return false;
                fixed (byte* s = src, d = dst, m = maskBuf)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Mask = m, Op = SwitchSurfMovieMaskApply,
                        DstW = dstW, DstH = dstH, MaskW = maskW, MaskH = maskH, Dx = x, Dy = y,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.MosaicRect = (src, srcW, srcH, dst, dstW, dstH, sx, sy, dx, dy, width, height, dot, opaque) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4 || width <= 0 || height <= 0 || dot <= 0)
                    return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfMosaicRect,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Sx = sx, Sy = sy, Sw = width, Sh = height,
                        Dx = dx, Dy = dy, Dw = width, Dh = height,
                        Alpha = dot, Flags = opaque ? 1 : 0, Color = dot,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            Ome.Engine.Hosting.NativeAcceleration.SurfaceCopyRect = (src, srcW, srcH, dst, dstW, dstH, sx, sy, w, h, dx, dy) =>
            {
                if (src.Length < (long)srcW * srcH * 4 || dst.Length < (long)dstW * dstH * 4 || w <= 0 || h <= 0)
                    return false;
                fixed (byte* s = src, d = dst)
                {
                    SwitchSurfaceOpArgs args = new()
                    {
                        Dst = d, Src = s, Op = SwitchSurfCopyRect,
                        DstW = dstW, DstH = dstH, SrcW = srcW, SrcH = srcH,
                        Sx = sx, Sy = sy, Sw = w, Sh = h, Dx = dx, Dy = dy,
                    };
                    return surfaceOp(&args) != 0;
                }
            };

            mask |= 0x100;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.SurfaceFillRect = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceBlitAlphaKey = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceScaleBlitAlphaKey = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceScaleCopyRect = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceTintRect = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceAlphaBlendOver = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceAdditiveBlendOver = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceMaskedBlendOver = null;
            Ome.Engine.Hosting.NativeAcceleration.MovieMaskExtract = null;
            Ome.Engine.Hosting.NativeAcceleration.MovieMaskApply = null;
            Ome.Engine.Hosting.NativeAcceleration.MosaicRect = null;
            Ome.Engine.Hosting.NativeAcceleration.SurfaceCopyRect = null;
        }

        // Bit 9 (0x200): ConfigureEngineThread
        if (configureThread != null)
        {
            Ome.Engine.Hosting.NativeAcceleration.ConfigureEngineThread = () => configureThread();
            mask |= 0x200;
        }
        else
        {
            Ome.Engine.Hosting.NativeAcceleration.ConfigureEngineThread = null;
        }

        // Bit 10 (0x400): LowerLeaf (independently guarded so it can never abort bits 0..9)
        try
        {
            if (TryRegisterSwitchLowerLeaf(lowerLeaf))
                mask |= 0x400;
        }
        catch
        {
            Ome.Engine.Hosting.NativeAcceleration.LowerLeaf = null;
        }

        // Bit 11 (0x800): RevealRects (independently guarded by sizeof(FrameRect) == 16)
        try
        {
            if (TryRegisterSwitchRevealRects(bufferOp))
                mask |= 0x800;
        }
        catch
        {
            Ome.Engine.Hosting.NativeAcceleration.RevealRects = null;
        }

        // Apply VM catch-up bound AFTER core registration so any static init issue can never abort hooks.
        try
        {
            TrySetSwitchMaxQueuedCatchUpsLimit();
        }
        catch
        {
        }

        return mask;
    }

#if EUSHULLY_SWITCH
    public static int SwitchSaveAction(int action, byte* root, byte* game, byte* name, byte* output, int cap)
    {
        lock (LifecycleGate)
        {
            lock (StateGate)
            {
                if (_session != null || _destroying)
                {
                    WriteUtf8Safe("Exit the game before managing saves.", output, cap);
                    return -1;
                }
            }
            try
            {
                var saves = new SwitchSaves(new string((sbyte*)root), new string((sbyte*)game));
                switch (action)
                {
                    case 0:
                        string files = string.Join('\n', saves.List());
                        int size = Encoding.UTF8.GetByteCount(files);
                        if (size < cap)
                            WriteUtf8Safe(files, output, cap);
                        return size;
                    case 1: saves.Delete(new string((sbyte*)name)); break;
                    case 2: saves.Export(); break;
                    case 3: saves.Import(restore: false); break;
                    case 4: saves.Import(restore: true); break;
                    default: throw new ArgumentOutOfRangeException(nameof(action));
                }
                return 0;
            }
            catch (Exception ex)
            {
                WriteSwitchError(ex, output, cap);
                return -1;
            }
        }
    }
#endif
}
