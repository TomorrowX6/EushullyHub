using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Natives;

namespace Ome.NativeHost;

/// <summary>
/// Implements ICursorDevice, IWindowDevice, and IShellDialogs by forwarding to the C SDL2/Android/iOS host callbacks.
/// </summary>
internal sealed unsafe class CallbackFrontEndDevices : ICursorDevice, IWindowDevice, IShellDialogs
{
    private readonly OmeHostCallbacks _cbs;
    private readonly Action<int, string> _log;

    public CallbackFrontEndDevices(OmeHostCallbacks cbs, Action<int, string> log)
    {
        _cbs = cbs;
        _log = log;
    }

    public void SetCursor(RgbaImage image, int hotspotX, int hotspotY)
    {
        if (_cbs.CursorSet == null) return;
        byte[] pixels = image.Pixels;
        fixed (byte* ptr = pixels)
        {
            _cbs.CursorSet(ptr, image.Width, image.Height, hotspotX, hotspotY);
        }
    }

    public void ClearCursor()
    {
        if (_cbs.CursorClear != null) _cbs.CursorClear();
    }

    public void WarpCursor(int x, int y)
    {
        if (_cbs.CursorWarp != null) _cbs.CursorWarp(x, y);
    }

    public void ShowScreenMode(bool windowed)
    {
        if (_cbs.WindowSetMode != null) _cbs.WindowSetMode(windowed ? 1 : 0);
    }

    public void ShowDiagnostic(DiagnosticBox box)
    {
        _log(0, $"[dialog] {box.Message.Caption}: {box.Message.Text}");
        if (_cbs.DialogMessage != null)
        {
            byte[] title = Encoding.UTF8.GetBytes((box.Message.Caption ?? "EushullyHub") + "\0");
            byte[] body = Encoding.UTF8.GetBytes((box.Message.Text ?? "") + "\0");
            fixed (byte* pT = title)
            fixed (byte* pB = body)
            {
                _cbs.DialogMessage(pT, pB, 0);
            }
        }
        box.Close();
    }

    public void ShowScriptError(ScriptErrorBox box)
    {
        _log(2, $"[script-error] {box.Message.Caption}: {box.Message.Text}");
        if (_cbs.DialogMessage != null)
        {
            byte[] title = Encoding.UTF8.GetBytes((box.Message.Caption ?? "Script Error") + "\0");
            byte[] body = Encoding.UTF8.GetBytes((box.Message.Text ?? "") + "\0");
            fixed (byte* pT = title)
            fixed (byte* pB = body)
            {
                _cbs.DialogMessage(pT, pB, 1);
            }
        }
        box.Answer(ScriptErrorChoice.Ignore);
    }

    public void ShowTextEntry(TextEntry entry)
    {
        string initialText = entry.Request.CurrentText ?? "";
        if (_cbs.DialogTextEntry == null)
        {
            entry.Answer(true, initialText);
            return;
        }
        byte[] prompt = Encoding.UTF8.GetBytes("Name\0");
        byte[] initial = Encoding.UTF8.GetBytes(initialText + "\0");
        byte[] outBuf = new byte[512];
        int accepted;
        fixed (byte* pPrompt = prompt)
        fixed (byte* pInit = initial)
        fixed (byte* pOut = outBuf)
        {
            accepted = _cbs.DialogTextEntry(pPrompt, pInit, Ome.Engine.Sys4.Cp932Text.NativeNameByteLimit, pOut, outBuf.Length);
        }
        if (accepted != 0)
        {
            int nul = Array.IndexOf(outBuf, (byte)0);
            string text = Encoding.UTF8.GetString(outBuf, 0, nul >= 0 ? nul : outBuf.Length);
            entry.Answer(true, text);
        }
        else
        {
            entry.Answer(false, initialText);
        }
    }
}
