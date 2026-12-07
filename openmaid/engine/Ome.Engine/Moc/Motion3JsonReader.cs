using System.Text.Json;

namespace Ome.Engine.Moc;

/// <summary>
/// Pure-C#, NativeAOT-safe reader for Live2D Cubism 3/4 motion files (<c>.MOTION3.JSON</c> / <c>.JSON</c>).
/// Samples Linear (0), Bezier (1), Stepped (2) and InverseStepped (3) curves at the motion's frame rate into
/// <see cref="MtnMotion"/> tracks for both <c>Parameter</c> and <c>PartOpacity</c> targets.
/// </summary>
public static class Motion3JsonReader
{
    private const int MaxSampledFrames = 1_000_000;

    private readonly record struct CurveSegment(int Type, float T0, float V0, float Cx1, float Cy1, float Cx2, float Cy2, float T1, float V1);

    private sealed record ParsedCurve(string Id, MtnTrackKind Kind, int FadeInMs, int FadeOutMs,
                                      float FirstT, float FirstV, float LastT, float LastV,
                                      List<CurveSegment> Segments);

    /// <summary>An empty motion returned as a safe fallback when a corrupt JSON motion cannot be parsed.</summary>
    public static MtnMotion Empty => new(MtnReader.DefaultFps, MtnReader.DefaultFadeMs, MtnReader.DefaultFadeMs, [], 0);

    public static MtnMotion Read(ReadOnlySpan<byte> data, string name = "motion")
    {
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
            data = data[3..];

        var options = new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        using JsonDocument doc = JsonDocument.Parse(data.ToArray(), options);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"{name}: motion3.json root is not a JSON object");

        float fps = MtnReader.DefaultFps;
        float duration = 0f;
        int fadeInMs = MtnReader.DefaultFadeMs;
        int fadeOutMs = MtnReader.DefaultFadeMs;

        if (TryGetPropertyIgnoreCase(root, "Meta", out JsonElement meta) && meta.ValueKind == JsonValueKind.Object)
        {
            if (TryReadFloat(meta, "Fps", out float metaFps) && metaFps > 0f && float.IsFinite(metaFps))
                fps = Math.Clamp(metaFps, 1f, 240f);
            if (TryReadFloat(meta, "Duration", out float metaDur) && metaDur >= 0f && float.IsFinite(metaDur))
                duration = metaDur;
            if (TryReadFloat(meta, "FadeInTime", out float metaFadeIn) && metaFadeIn >= 0f && float.IsFinite(metaFadeIn))
                fadeInMs = (int)MathF.Round(metaFadeIn * 1000f);
            if (TryReadFloat(meta, "FadeOutTime", out float metaFadeOut) && metaFadeOut >= 0f && float.IsFinite(metaFadeOut))
                fadeOutMs = (int)MathF.Round(metaFadeOut * 1000f);
        }

        var parsedCurves = new List<ParsedCurve>();
        float maxCurveTime = 0f;

        if (TryGetPropertyIgnoreCase(root, "Curves", out JsonElement curvesEl) && curvesEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement curveEl in curvesEl.EnumerateArray())
            {
                if (curveEl.ValueKind != JsonValueKind.Object) continue;
                if (!TryReadString(curveEl, "Target", out string? target) || string.IsNullOrEmpty(target)) continue;
                MtnTrackKind kind;
                if (target.Equals("Parameter", StringComparison.OrdinalIgnoreCase)) kind = MtnTrackKind.Parameter;
                else if (target.Equals("PartOpacity", StringComparison.OrdinalIgnoreCase)) kind = MtnTrackKind.PartOpacity;
                else continue;

                if (!TryReadString(curveEl, "Id", out string? id) || string.IsNullOrEmpty(id)) continue;

                int trackFadeIn = -1, trackFadeOut = -1;
                if (TryReadFloat(curveEl, "FadeInTime", out float fIn) && fIn >= 0f && float.IsFinite(fIn))
                    trackFadeIn = (int)MathF.Round(fIn * 1000f);
                if (TryReadFloat(curveEl, "FadeOutTime", out float fOut) && fOut >= 0f && float.IsFinite(fOut))
                    trackFadeOut = (int)MathF.Round(fOut * 1000f);

                if (!TryGetPropertyIgnoreCase(curveEl, "Segments", out JsonElement segsEl)
                    || segsEl.ValueKind != JsonValueKind.Array)
                    continue;

                var nums = new List<float>();
                foreach (JsonElement item in segsEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Number && item.TryGetSingle(out float val) && float.IsFinite(val))
                        nums.Add(val);
                }
                if (nums.Count < 2) continue;

                float firstT = nums[0];
                float firstV = nums[1];
                float curT = firstT;
                float curV = firstV;
                var segments = new List<CurveSegment>();
                int idx = 2;
                while (idx < nums.Count)
                {
                    int segType = (int)MathF.Round(nums[idx]);
                    if (segType == 1) // Bezier: cx1, cy1, cx2, cy2, t1, v1
                    {
                        if (idx + 6 >= nums.Count) break;
                        float cx1 = nums[idx + 1], cy1 = nums[idx + 2];
                        float cx2 = nums[idx + 3], cy2 = nums[idx + 4];
                        float t1 = nums[idx + 5], v1 = nums[idx + 6];
                        segments.Add(new CurveSegment(1, curT, curV, cx1, cy1, cx2, cy2, t1, v1));
                        curT = t1;
                        curV = v1;
                        idx += 7;
                    }
                    else if (segType is 0 or 2 or 3) // Linear, Stepped, InverseStepped: t1, v1
                    {
                        if (idx + 2 >= nums.Count) break;
                        float t1 = nums[idx + 1], v1 = nums[idx + 2];
                        segments.Add(new CurveSegment(segType, curT, curV, 0f, 0f, 0f, 0f, t1, v1));
                        curT = t1;
                        curV = v1;
                        idx += 3;
                    }
                    else
                    {
                        break;
                    }
                }

                if (curT > maxCurveTime) maxCurveTime = curT;
                parsedCurves.Add(new ParsedCurve(id, kind, trackFadeIn, trackFadeOut, firstT, firstV, curT, curV, segments));
            }
        }

        if (parsedCurves.Count == 0)
            return new MtnMotion(fps, fadeInMs, fadeOutMs, [], 0);

        float effectiveDuration = duration > 0f ? duration : maxCurveTime;
        double rawFrameCount = Math.Ceiling((double)effectiveDuration * fps) + 1.0;
        int frameCount = rawFrameCount > MaxSampledFrames
            ? MaxSampledFrames
            : Math.Max(1, (int)rawFrameCount);

        var tracks = new MtnTrack[parsedCurves.Count];
        float invFps = 1f / fps;
        for (int c = 0; c < parsedCurves.Count; c++)
        {
            ParsedCurve curve = parsedCurves[c];
            var values = new float[frameCount];
            int segCursor = 0;
            for (int frame = 0; frame < frameCount; frame++)
            {
                float t = frame * invFps;
                values[frame] = EvaluateCurve(curve, t, ref segCursor);
            }
            var track = new MtnTrack(curve.Id, curve.Kind, values)
            {
                FadeInMs = curve.FadeInMs,
                FadeOutMs = curve.FadeOutMs,
            };
            tracks[c] = track;
        }

        return new MtnMotion(fps, fadeInMs, fadeOutMs, tracks, frameCount);
    }

    private static float EvaluateCurve(ParsedCurve curve, float t, ref int segCursor)
    {
        List<CurveSegment> segs = curve.Segments;
        if (segs.Count == 0 || t <= curve.FirstT) return curve.FirstV;
        if (t >= curve.LastT) return curve.LastV;

        while (segCursor < segs.Count - 1 && t > segs[segCursor].T1)
            segCursor++;

        CurveSegment seg = segs[segCursor];
        if (t <= seg.T0) return seg.V0;
        if (t >= seg.T1) return seg.V1;
        float dt = seg.T1 - seg.T0;
        if (dt <= 0f) return seg.V1;

        return seg.Type switch
        {
            0 => seg.V0 + (seg.V1 - seg.V0) * ((t - seg.T0) / dt),
            1 => EvaluateBezier(seg, t),
            2 => seg.V0,
            3 => seg.V1,
            _ => seg.V0,
        };
    }

    // Cubic Bezier evaluation solving Bx(u) = t with safeguarded Newton-bisection for both restricted and
    // unrestricted Beziers, then evaluating By(u).
    private static float EvaluateBezier(CurveSegment s, float t)
    {
        float u = Math.Clamp((t - s.T0) / (s.T1 - s.T0), 0f, 1f);
        float lo = 0f, hi = 1f;
        for (int iter = 0; iter < 8; iter++)
        {
            float omt = 1f - u;
            float omt2 = omt * omt;
            float u2 = u * u;
            float x = omt2 * omt * s.T0
                    + 3f * omt2 * u * s.Cx1
                    + 3f * omt * u2 * s.Cx2
                    + u2 * u * s.T1;
            float err = x - t;
            if (MathF.Abs(err) < 1e-6f) break;
            if (err < 0f) lo = u;
            else hi = u;

            float dx = 3f * omt2 * (s.Cx1 - s.T0)
                     + 6f * omt * u * (s.Cx2 - s.Cx1)
                     + 3f * u2 * (s.T1 - s.Cx2);
            if (dx > 1e-6f)
            {
                float next = u - err / dx;
                u = next > lo && next < hi ? next : 0.5f * (lo + hi);
            }
            else
            {
                u = 0.5f * (lo + hi);
            }
        }
        float inv = 1f - u;
        float inv2 = inv * inv;
        float uSq = u * u;
        return inv2 * inv * s.V0
             + 3f * inv2 * u * s.Cy1
             + 3f * inv * uSq * s.Cy2
             + uSq * u * s.V1;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.TryGetProperty(name, out value)) return true;
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static bool TryReadFloat(JsonElement obj, string name, out float value)
    {
        if (TryGetPropertyIgnoreCase(obj, name, out JsonElement el)
            && el.ValueKind == JsonValueKind.Number
            && el.TryGetSingle(out value))
            return true;
        value = 0f;
        return false;
    }

    private static bool TryReadString(JsonElement obj, string name, out string? value)
    {
        if (TryGetPropertyIgnoreCase(obj, name, out JsonElement el)
            && el.ValueKind == JsonValueKind.String)
        {
            value = el.GetString();
            return true;
        }
        value = null;
        return false;
    }
}
