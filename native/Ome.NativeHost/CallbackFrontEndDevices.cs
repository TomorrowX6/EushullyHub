using System.Globalization;
using System.Text;
using Ome.Engine.Devices;
using Ome.Engine.Model;
using Ome.Engine.Natives;
using Ome.Engine.Profiles;
using Ome.Engine.Sys4;

namespace Ome.NativeHost;

/// <summary>
/// Implements ICursorDevice, IWindowDevice, and IShellDialogs by forwarding to the C SDL2/Android/iOS host callbacks.
/// </summary>
internal sealed unsafe class CallbackFrontEndDevices : ICursorDevice, IWindowDevice, IShellDialogs
{
    private const int HostDialogMaxUtf16Chars = 255;
    private const int MaxTextEntryRetries = 32;
    private const int MaxConsecutiveIdenticalScriptErrors = 4;
    private const long ScriptErrorBurstWindowMs = 5_000;

    private readonly OmeHostCallbacks _cbs;
    private readonly Action<int, string> _log;
    private GameTextEntry _textEntryRule = GameTextEntry.NameEntry;
    private volatile bool _dialogsCancelled;
    private readonly object _scriptErrorLock = new();
    private string? _lastScriptErrorKey;
    private int _consecutiveScriptErrors;
    private long _lastScriptErrorTimestampMs;

    public CallbackFrontEndDevices(OmeHostCallbacks cbs, Action<int, string> log)
    {
        _cbs = cbs;
        _log = log;
    }

    public void CancelPendingDialogs()
    {
        _dialogsCancelled = true;
    }

    public void SetTextEntryRule(GameTextEntry? rule)
    {
        _textEntryRule = rule ?? GameTextEntry.NameEntry;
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
        ResetScriptErrorBurstCounter();
        _log(0, $"[dialog] {box.Message.Caption}: {box.Message.Text}");
        if (!_dialogsCancelled && _cbs.DialogMessage != null)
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
        string caption = box.Message.Caption ?? "Script Error";
        string text = box.Message.Text ?? "";
        string key = $"{caption}\0{text}";
        long nowMs = Environment.TickCount64;
        int consecutive;
        lock (_scriptErrorLock)
        {
            if (string.Equals(key, _lastScriptErrorKey, StringComparison.Ordinal)
                && unchecked(nowMs - _lastScriptErrorTimestampMs) <= ScriptErrorBurstWindowMs)
            {
                _consecutiveScriptErrors++;
            }
            else
            {
                _lastScriptErrorKey = key;
                _consecutiveScriptErrors = 1;
            }
            _lastScriptErrorTimestampMs = nowMs;
            consecutive = _consecutiveScriptErrors;
        }

        if (consecutive > MaxConsecutiveIdenticalScriptErrors)
        {
            _log(2, $"[script-error] repeated identical error ({consecutive}x within {ScriptErrorBurstWindowMs}ms); aborting to prevent infinite loop: {caption}: {text}");
            box.Answer(ScriptErrorChoice.Abort);
            return;
        }

        _log(2, $"[script-error] {caption}: {text}");
        if (!_dialogsCancelled && _cbs.DialogMessage != null)
        {
            byte[] title = Encoding.UTF8.GetBytes(caption + "\0");
            byte[] body = Encoding.UTF8.GetBytes(text + "\0");
            fixed (byte* pT = title)
            fixed (byte* pB = body)
            {
                _cbs.DialogMessage(pT, pB, 1);
            }
        }
        box.Answer(ScriptErrorChoice.Ignore);
    }

    private void ResetScriptErrorBurstCounter()
    {
        lock (_scriptErrorLock)
        {
            _lastScriptErrorKey = null;
            _consecutiveScriptErrors = 0;
            _lastScriptErrorTimestampMs = 0;
        }
    }

    public void ShowTextEntry(TextEntry entry)
    {
        ResetScriptErrorBurstCounter();
        string initialText = entry.Request.CurrentText ?? "";
        if (_dialogsCancelled)
        {
            entry.Answer(false, initialText);
            return;
        }
        GameTextEntry rule = _textEntryRule.WithMaxCharacters(entry.Request.MaxCharacters);
        if (_cbs.DialogTextEntry == null)
        {
            TextEntryCheck fallbackCheck = rule.Check(initialText);
            entry.Answer(true, fallbackCheck.Error == FullwidthTextValidationError.None ? fallbackCheck.Text : initialText);
            return;
        }

        string basePrompt = BuildTextEntryPrompt(rule);
        string currentPrompt = basePrompt;
        string currentText = initialText;
        string? lastRejectedText = null;
        byte[] outBuf = new byte[1024];

        for (int attempt = 0; entry.IsOpen && !_dialogsCancelled && attempt < MaxTextEntryRetries; attempt++)
        {
            byte[] promptBytes = Encoding.UTF8.GetBytes(currentPrompt + "\0");
            byte[] initialBytes = Encoding.UTF8.GetBytes(currentText + "\0");
            Array.Clear(outBuf, 0, outBuf.Length);

            int accepted;
            fixed (byte* pPrompt = promptBytes)
            fixed (byte* pInit = initialBytes)
            fixed (byte* pOut = outBuf)
            {
                accepted = _cbs.DialogTextEntry(pPrompt, pInit, HostDialogMaxUtf16Chars, pOut, outBuf.Length);
            }
            if (!entry.IsOpen) return;
            if (_dialogsCancelled || accepted == 0)
            {
                entry.Answer(false, initialText);
                return;
            }

            int nul = Array.IndexOf(outBuf, (byte)0);
            string entered = Encoding.UTF8.GetString(outBuf, 0, nul >= 0 ? nul : outBuf.Length);
            TextEntryCheck check = rule.Check(entered);
            if (check.Error == FullwidthTextValidationError.None)
            {
                entry.Answer(true, check.Text);
                return;
            }

            // Guard against non-interactive host callbacks that echo the same rejected string forever.
            if (lastRejectedText != null && string.Equals(entered, lastRejectedText, StringComparison.Ordinal))
            {
                _log(1, "[dialog] text entry returned unchanged rejected text; cancelling");
                entry.Answer(false, initialText);
                return;
            }
            lastRejectedText = entered;

            currentText = entered;
#if EUSHULLY_SWITCH
            currentPrompt = $"{basePrompt} {(check.Error == FullwidthTextValidationError.TooLong ? 1 : 2)}";
#else
            string errorMsg = BuildValidationErrorMessage(rule, check.Error);
            currentPrompt = string.IsNullOrEmpty(basePrompt)
                ? errorMsg
                : $"{errorMsg}\n{basePrompt}";
#endif
        }

        if (entry.IsOpen)
        {
            _log(1, _dialogsCancelled
                ? "[dialog] text entry cancelled during shutdown"
                : $"[dialog] text entry exceeded {MaxTextEntryRetries} retries; cancelling");
            entry.Answer(false, initialText);
        }
    }

    private static string BuildTextEntryPrompt(GameTextEntry rule)
    {
#if EUSHULLY_SWITCH
        return rule.Limit switch
        {
            TextEntryLimit.FullwidthBytes => $"F {rule.MaxBytes / 2} {rule.MaxBytes}",
            TextEntryLimit.Bytes => $"B {rule.MaxBytes} {Sys4TextEncoding.ActiveCodePage}",
            TextEntryLimit.Width => $"W {Math.Max(1, rule.MaxCharacters)} 0",
            _ => "T 0 0",
        };
#else
        if (rule.Text.TryGetValue("ja", out var ja) && ja.TryGetValue("name-entry.prompt", out string? rawPrompt)
            && !string.IsNullOrWhiteSpace(rawPrompt))
        {
            return rule.Prompt(rawPrompt);
        }
        return rule.Limit switch
        {
            TextEntryLimit.FullwidthBytes =>
                $"Full-width only / 仅限全角字符 (≤ {rule.MaxBytes / 2} chars / {rule.MaxBytes} bytes)",
            TextEntryLimit.Bytes =>
                Sys4TextEncoding.ActiveCodePage == 65001
                    ? $"≤ {rule.MaxBytes} bytes (UTF-8)"
                    : $"≤ {rule.MaxBytes} bytes (CP{Sys4TextEncoding.ActiveCodePage})",
            TextEntryLimit.Width =>
                $"≤ {Math.Max(1, rule.MaxCharacters)} full-width chars",
            _ => "Enter text",
        };
#endif
    }

#if !EUSHULLY_SWITCH
    private static string BuildValidationErrorMessage(GameTextEntry rule, FullwidthTextValidationError error)
    {
        if (error == FullwidthTextValidationError.TooLong)
        {
            int maxFullwidth = Math.Max(1, rule.MaxBytes / 2);
            return rule.Limit == TextEntryLimit.FullwidthBytes
                ? $"字数超出限制（最多 {maxFullwidth} 个全角字符 / {rule.MaxBytes} 字节）"
                : $"字数超出限制（最多 {rule.MaxBytes} 字节）";
        }
        return "仅允许输入全角字符（不可包含半角英文/数字/空格）";
    }
#endif
}
