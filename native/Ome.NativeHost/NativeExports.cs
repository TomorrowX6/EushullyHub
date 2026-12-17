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

    public static int SwitchRegisterNativeRaster(
        delegate* unmanaged[Cdecl]<
            byte*, int, int, byte*, int, int, int, int, int, int,
            double, double, double, double, double, double,
            long, float, float, int, int, void> blit,
        delegate* unmanaged[Cdecl]<
            byte*, int, int, int, int,
            double, double, double, double, double, double,
            long, float, void> fill,
        delegate* unmanaged[Cdecl]<byte*, int, long, void> bakeColorKey,
        delegate* unmanaged[Cdecl]<byte*, byte*, int, int, void> blendTransition)
    {
        Ome.Engine.Model.SoftwareAffineRasterizer.NativeBlit = blit != null
            ? (dst, dstW, dstH, src, srcW, srcH, srcX, srcY, width, height, m, tint, tintStrength, opacity, multiplyTint, blend) =>
            {
                if (dst.Length < (long)dstW * dstH * 4 || src.Length < (long)srcW * srcH * 4)
                    return;
                fixed (byte* d = dst, s = src)
                    blit(d, dstW, dstH, s, srcW, srcH, srcX, srcY, width, height,
                         m.XX, m.XY, m.YX, m.YY, m.TX, m.TY,
                         tint, tintStrength, opacity, multiplyTint ? 1 : 0, (int)blend);
            }
            : null;
        Ome.Engine.Model.SoftwareAffineRasterizer.NativeFill = fill != null
            ? (dst, dstW, dstH, width, height, m, color, opacity) =>
            {
                if (dst.Length < (long)dstW * dstH * 4)
                    return;
                fixed (byte* d = dst)
                    fill(d, dstW, dstH, width, height,
                         m.XX, m.XY, m.YX, m.YY, m.TX, m.TY,
                         color, opacity);
            }
            : null;
        Ome.Engine.Hosting.ReferenceRenderer.NativeBakeColorKey = bakeColorKey != null
            ? (px, length, colorKey) =>
            {
                int safeLen = Math.Min(length, px.Length);
                if (safeLen < 4) return;
                fixed (byte* p = px)
                    bakeColorKey(p, safeLen, colorKey);
            }
            : null;
        Ome.Engine.Model.LegacyScreenTransitionComposite.NativeBlendTargetOverSource = blendTransition != null
            ? (target, source, alpha) =>
            {
                int safeLen = Math.Min(target.Length, source.Length);
                if (safeLen < 4) return;
                fixed (byte* t = target, s = source)
                    blendTransition(t, s, safeLen, alpha);
            }
            : null;
        return 0;
    }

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
