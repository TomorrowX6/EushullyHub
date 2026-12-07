using System.Text;

namespace Ome.Engine.Moc;

// A Live2D Cubism 2 motion file (.MTN) as AGE 4.60B's linked runtime reads it (live2d_Live2DMotion_loadMotion@0x4be490;
// docs/engine-re.md, "4.60B's Live2D"; docs/superpowers/specs/2026-11-29-live2d-design.md §2.4, §3.1).

/// <summary>What a motion line drives: a parameter, a <c>VISIBLE:</c> line (which sets a parameter of that whole name,
/// so changes nothing a model draws), a <c>LAYOUT:</c> line (which native parses and never applies), or a Cubism 3/4
/// <c>PartOpacity</c> curve.</summary>
public enum MtnTrackKind { Parameter, Visible, Layout, PartOpacity }

/// <summary>One line of a motion: its name (all before <c>=</c>; a <c>VISIBLE:</c> line keeps the prefix, a
/// <c>LAYOUT:</c> line drops it), what it drives, its values one a frame, and its own fades from <c>$fadein:NAME=</c> and
/// <c>$fadeout:NAME=</c> (-1 for none).</summary>
public sealed class MtnTrack(string name, MtnTrackKind kind, float[] values)
{
    public string Name { get; } = name;
    public MtnTrackKind Kind { get; } = kind;
    public IReadOnlyList<float> Values { get; } = values;
    public int FadeInMs { get; internal set; } = -1;
    public int FadeOutMs { get; internal set; } = -1;
}

/// <summary>A motion file: its frame rate, its fades in milliseconds, its lines in file order, the most values any
/// line has and the length that gives.</summary>
public sealed class MtnMotion(float fps, int fadeInMs, int fadeOutMs, MtnTrack[] tracks, int maxFrames)
{
    public float Fps { get; } = fps;
    public int FadeInMs { get; } = fadeInMs;
    public int FadeOutMs { get; } = fadeOutMs;
    public IReadOnlyList<MtnTrack> Tracks { get; } = tracks;
    /// <summary>The most values of any line, <c>VISIBLE:</c> and <c>LAYOUT:</c> lines included.</summary>
    public int MaxFrames { get; } = maxFrames;
    /// <summary><c>ftol((float)(maxFrames × 1000) / fps)</c>, the loader's own computation.</summary>
    public int LoopDurationMs { get; } = (int)((float)(maxFrames * 1000) / fps);
}

/// <summary>Reads a <c>.MTN</c> as <c>live2d_Live2DMotion_loadMotion@0x4be490</c> does. It never fails: a line it does not
/// understand is skipped.</summary>
public static class MtnReader
{
    public const float DefaultFps = 30f;
    public const int DefaultFadeMs = 1000;

    public static MtnMotion Read(ReadOnlySpan<byte> data)
    {
        float fps = DefaultFps;
        int fadeIn = DefaultFadeMs, fadeOut = DefaultFadeMs, maxFrames = 0;
        var tracks = new List<MtnTrack>();
        var fadeInMap = new List<(string Name, int Ms)>();
        var fadeOutMap = new List<(string Name, int Ms)>();
        for (int i = 0; i < data.Length; i++)
        {
            byte c = data[i];
            if (c is (byte)'\n' or (byte)'\r') continue;
            if (c == '#') i = SkipToLineEnd(data, i);
            else if (c == '$') i = KeyLine(data, i);
            else if (c is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' or (byte)'_')
                i = ParameterLine(data, i);
            // Any other character is skipped alone and the next one tried as a line's start.
        }
        foreach ((string name, int ms) in fadeInMap)
            if (tracks.Find(track => track.Name == name) is { } track) track.FadeInMs = ms;
        foreach ((string name, int ms) in fadeOutMap)
            if (tracks.Find(track => track.Name == name) is { } track) track.FadeOutMs = ms;
        return new MtnMotion(fps, fadeIn, fadeOut, tracks.ToArray(), maxFrames);

        int KeyLine(ReadOnlySpan<byte> buf, int start)
        {
            int afterColon = -1, j = start;
            for (; ; j++)
            {
                if (j >= buf.Length || buf[j] is (byte)'\r' or (byte)'\n') return j;
                if (buf[j] == ':') afterColon = j + 1;          // the last ':' before '=' wins
                if (buf[j] == '=') break;
            }
            int eq = j;
            float value = -1f;                                  // the last number on the line, else -1
            int k = eq + 1;
            for (; k < buf.Length && buf[k] is not ((byte)'\r' or (byte)'\n'); k++)
            {
                if (buf[k] is (byte)',' or (byte)' ' or (byte)'\t') continue;
                (float x, int end) = ParseFloat(buf, k);
                if (end > 0)
                {
                    value = x;
                    k = end - 1;
                }
            }
            if (eq == start + 4 && Is(buf, start + 1, "fps") && value > 5f && value < 121f) fps = value;
            if (Is(buf, start + 1, "fadein"))
            {
                if (eq == start + 7) { if (value >= 0f) fadeIn = (int)value; }
                else if (afterColon == start + 8) Put(fadeInMap, Text(buf[afterColon..eq]), (int)value);
            }
            if (Is(buf, start + 1, "fadeout"))
            {
                if (eq == start + 8) { if (value >= 0f) fadeOut = (int)value; }
                else if (afterColon == start + 9) Put(fadeOutMap, Text(buf[afterColon..eq]), (int)value);
            }
            return SkipToLineEnd(buf, k);
        }

        int ParameterLine(ReadOnlySpan<byte> buf, int start)
        {
            int j = start;
            for (; ; j++)
            {
                if (j >= buf.Length || buf[j] is (byte)'\r' or (byte)'\n') return j;   // no '=': ignored
                if (buf[j] == '=') break;
            }
            int eq = j;
            MtnTrackKind kind;
            string name;
            if (Is(buf, start, "VISIBLE:")) (kind, name) = (MtnTrackKind.Visible, Text(buf[start..eq]));
            else if (Is(buf, start, "LAYOUT:")) (kind, name) = (MtnTrackKind.Layout, Text(buf[(start + 7)..eq]));
            else (kind, name) = (MtnTrackKind.Parameter, Text(buf[start..eq]));
            var values = new List<float>();
            int k = eq + 1;
            for (; k < buf.Length && buf[k] is not ((byte)'\r' or (byte)'\n'); k++)
            {
                if (buf[k] is (byte)',' or (byte)' ' or (byte)'\t') continue;
                (float x, int end) = ParseFloat(buf, k);
                if (end > 0)
                {
                    values.Add(x);
                    k = end - 1;
                }
            }
            tracks.Add(new MtnTrack(name, kind, values.ToArray()));
            if (values.Count > maxFrames) maxFrames = values.Count;
            return k;
        }
    }

    // live2d_parse_float@0x4c8d70: an optional minus, digits, an optional fraction; no exponent. Each step rounds to a
    // float, as native's x87 at single precision does, and the fraction's powers are built by repeated × 0.1f.
    // (0, -1) when nothing is consumed.
    internal static (float Value, int End) ParseFloat(ReadOnlySpan<byte> buf, int pos)
    {
        int i = pos;
        bool negative = i < buf.Length && buf[i] == '-';
        if (negative) i++;
        float r = 0f;
        for (; i < buf.Length && buf[i] is >= (byte)'0' and <= (byte)'9'; i++) r = r * 10f + (buf[i] - '0');
        if (i < buf.Length && buf[i] == '.')
        {
            float scale = 0.1f;
            for (i++; i < buf.Length && buf[i] is >= (byte)'0' and <= (byte)'9'; i++)
            {
                r += (buf[i] - '0') * scale;
                scale *= 0.1f;
            }
        }
        if (i == pos) return (0f, -1);
        return (negative ? -r : r, i);
    }

    private static int SkipToLineEnd(ReadOnlySpan<byte> buf, int i)
    {
        while (i < buf.Length && buf[i] is not ((byte)'\n' or (byte)'\r')) i++;
        return i;
    }

    private static bool Is(ReadOnlySpan<byte> buf, int at, string prefix)
    {
        if (at + prefix.Length > buf.Length) return false;
        for (int index = 0; index < prefix.Length; index++)
            if (buf[at + index] != prefix[index]) return false;
        return true;
    }

    // A key that comes twice keeps its first place and its last value.
    private static void Put(List<(string Name, int Ms)> map, string name, int ms)
    {
        int index = map.FindIndex(entry => entry.Name == name);
        if (index < 0) map.Add((name, ms));
        else map[index] = (name, ms);
    }

    // Names are byte strings, kept one character a byte, as the model's ids are (MocReader).
    private static string Text(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);
}
