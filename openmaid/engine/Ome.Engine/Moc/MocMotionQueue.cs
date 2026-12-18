namespace Ome.Engine.Moc;

// The motions as AGE 4.60B's linked runtime plays them (docs/engine-re.md, "4.60B's Live2D";
// docs/superpowers/specs/2026-11-29-live2d-design.md §2.4, §3.1). Native times them on the wall clock in milliseconds,
// read once per queue entry per update; the port passes its frame clock (design §3.5). The arithmetic is native's, in
// floats in native's order: its x87 runs at single precision, so each step rounds to a float.

/// <summary>A motion as AGE holds it once op 0x34e has loaded it (native's <c>Live2DMotion</c>): the file's data and the
/// state a load sets on it, the fades (an op 0x352 override replaces the file's) and the loop flag.</summary>
public sealed class MocMotion(MtnMotion data)
{
    public MtnMotion Data { get; } = data;
    public int FadeInMs { get; set; } = data.FadeInMs;
    public int FadeOutMs { get; set; } = data.FadeOutMs;
    /// <summary>The motion restarts at its end (<c>+0x24</c>); AGE sets it for motion A.</summary>
    public bool Loop { get; set; }
    /// <summary>A restart restarts the fade-in too (<c>+0x25</c>, 1 from the constructor).</summary>
    public bool LoopFadeIn { get; set; } = true;
    /// <summary><c>AMotion</c>'s weight (<c>+0xc</c>), which nothing in AGE writes.</summary>
    public float Weight { get; set; } = 1f;

    /// <summary><c>getDurationMSec@0x4bd7e0</c>: -1 for a looping motion, else the file's length.</summary>
    public int DurationMs => Loop ? -1 : Data.LoopDurationMs;

    // Cached track -> parameter/part index mapping for the last bound (MocParameters, MocPose) pair.
    internal MocParameters? BoundParameters;
    internal MocPose? BoundPose;
    internal int[]? TrackTargetIndices;
}

/// <summary>A model's motion queue (native's <c>MotionQueueManager</c>, <c>0x4bca20</c> to <c>0x4bcd40</c>): the playing
/// motions, oldest first, each writing over what the ones before it left.</summary>
public sealed class MocMotionQueue
{
    private sealed class Entry(MocMotion motion)
    {
        public readonly MocMotion Motion = motion;
        public bool Started, Finished;
        public long StartMs = -1, FadeInStartMs, EndMs = -1;
    }

    private readonly List<Entry> _entries = new();

    /// <summary>How many motions are queued.</summary>
    public int Count => _entries.Count;

    /// <summary><c>isFinished@0x4bcca0</c>: no motion still plays. <see cref="Update"/> removes a motion in the update
    /// that finishes it, so this is true when the queue is empty.</summary>
    public bool IsFinished => _entries.TrueForAll(entry => entry.Finished);

    /// <summary><c>startMotion@0x4bca20</c>: every queued motion starts fading out (its end comes no later than now plus
    /// its fade-out, <c>startFadeout@0x4bff40</c>), and <paramref name="motion"/> joins the queue. It starts at its
    /// first update.</summary>
    public void Start(MocMotion motion, long nowMs)
    {
        foreach (Entry entry in _entries)
        {
            long end = nowMs + entry.Motion.FadeOutMs;
            if (entry.EndMs < 0 || end < entry.EndMs) entry.EndMs = end;
        }
        _entries.Add(new Entry(motion));
    }

    /// <summary><c>stopAllMotions@0x4bcd40</c>: every motion goes, with no fade.</summary>
    public void StopAll() => _entries.Clear();

    /// <summary><c>MotionQueueManager::updateParam@0x4bcb50</c>: each motion, oldest first, writes the parameters for
    /// <paramref name="nowMs"/>; one that finishes goes. False when the queue was empty.</summary>
    public bool Update(MocParameters parameters, long nowMs) => UpdateCore(parameters, pose: null, nowMs);

    /// <summary>Updates both parameters and Cubism 3/4 <see cref="MtnTrackKind.PartOpacity"/> tracks on
    /// <paramref name="pose"/>.</summary>
    public bool Update(MocPose pose, long nowMs) => UpdateCore(pose.Parameters, pose, nowMs);

    private bool UpdateCore(MocParameters parameters, MocPose? pose, long nowMs)
    {
        bool updated = false;
        for (int index = 0; index < _entries.Count;)
        {
            Entry entry = _entries[index];
            UpdateEntry(entry, parameters, pose, nowMs);
            updated = true;
            if (entry.Finished) _entries.RemoveAt(index);
            else index++;
        }
        return updated;
    }

    // AMotion::updateParam@0x4bfff0.
    private static void UpdateEntry(Entry entry, MocParameters parameters, MocPose? pose, long now)
    {
        if (entry.Finished) return;
        MocMotion motion = entry.Motion;
        if (!entry.Started)
        {
            entry.Started = true;
            entry.StartMs = now;                        // minus AMotion's offset, which AGE leaves at 0
            entry.FadeInStartMs = now;
            int duration = motion.DurationMs;
            if (entry.EndMs < 0) entry.EndMs = duration > 0 ? entry.StartMs + duration : -1;
        }
        float fadeIn = FadeIn(motion.FadeInMs, entry, now);
        float fadeOut = FadeOut(motion.FadeOutMs, entry, now);
        float weight = fadeOut * fadeIn * motion.Weight;
        UpdateParameters(motion, parameters, pose, now, weight, entry);
        if (entry.EndMs > 0 && entry.EndMs < now) entry.Finished = true;
    }

    private static float FadeIn(int fadeInMs, Entry entry, long now)
        => fadeInMs == 0 ? 1f : Ease((float)((double)(now - entry.FadeInStartMs) / fadeInMs));

    private static float FadeOut(int fadeOutMs, Entry entry, long now)
        => fadeOutMs == 0 || entry.EndMs < 0 ? 1f : Ease((float)((double)(entry.EndMs - now) / fadeOutMs));

    // Live2DMotion::updateParamExe@0x4bdb40.
    private static void UpdateParameters(MocMotion motion, MocParameters parameters, MocPose? pose, long now,
                                         float weight, Entry entry)
    {
        MtnMotion data = motion.Data;
        long elapsed = System.Math.Max(0, now - entry.StartMs);
        float frame = (float)((double)elapsed * data.Fps) * 0.001f;
        int index = (int)frame;
        float fraction = frame - index;
        // The motion's own fades as integers (ftol: 1 only at exactly 1), for a line with a fade of its own.
        int motionFadeIn = (int)FadeIn(motion.FadeInMs, entry, now);
        int motionFadeOut = (int)FadeOut(motion.FadeOutMs, entry, now);
        IReadOnlyList<MtnTrack> tracks = data.Tracks;
        int trackCount = tracks.Count;
        int[]? targetIndices = motion.TrackTargetIndices;
        if (targetIndices == null
            || targetIndices.Length != trackCount
            || !ReferenceEquals(motion.BoundParameters, parameters)
            || !ReferenceEquals(motion.BoundPose, pose))
        {
            targetIndices = new int[trackCount];
            for (int t = 0; t < trackCount; t++)
            {
                MtnTrack tr = tracks[t];
                if (tr.Values.Count == 0 || tr.Kind == MtnTrackKind.Layout)
                    targetIndices[t] = -1;
                else if (tr.Kind == MtnTrackKind.PartOpacity)
                    targetIndices[t] = pose != null && pose.TryGetPartIndex(tr.Name, out int partIndex) ? partIndex : -1;
                else
                    targetIndices[t] = parameters.IndexOf(tr.Name);
            }
            motion.TrackTargetIndices = targetIndices;
            motion.BoundParameters = parameters;
            motion.BoundPose = pose;
        }
        for (int t = 0; t < trackCount; t++)
        {
            int targetIdx = targetIndices[t];
            if (targetIdx < 0) continue;
            MtnTrack track = tracks[t];
            int count = track.Values.Count;
            if (track.Kind == MtnTrackKind.PartOpacity)
            {
                float curOp = pose!.GetPartOpacityByIndex(targetIdx);
                float opA = track.Values[System.Math.Min(index, count - 1)];
                float opB = track.Values[System.Math.Min(index + 1, count - 1)];
                float opVal = System.MathF.Abs(opB - opA) > 0.4f ? opA : opA + (opB - opA) * fraction;
                float opWritten;
                if (track.FadeInMs < 0 && track.FadeOutMs < 0) opWritten = curOp + (opVal - curOp) * weight;
                else
                {
                    float trackFadeIn = track.FadeInMs < 0 ? motionFadeIn : FadeIn(track.FadeInMs, entry, now);
                    float trackFadeOut = track.FadeOutMs < 0 ? motionFadeOut : FadeOut(track.FadeOutMs, entry, now);
                    float trackWeight = trackFadeOut * motion.Weight * trackFadeIn;
                    opWritten = curOp + (opVal - curOp) * trackWeight;
                }
                pose.SetPartOpacityByIndex(targetIdx, System.Math.Clamp(opWritten, 0f, 1f));
                continue;
            }
            int parameter = targetIdx;
            if (track.Kind == MtnTrackKind.Visible)
            {
                // ALive2DModel::setParamFloat@0x4bd3e0 at weight 1: the value, no interpolation, no fade.
                parameters.Set(parameter, track.Values[System.Math.Min(index, count - 1)]);
                continue;
            }
            float range = (parameters.Maximum(parameter) - parameters.Minimum(parameter)) * 0.4f;
            float current = parameters[parameter];
            float a = track.Values[System.Math.Min(index, count - 1)];
            float b = track.Values[System.Math.Min(index + 1, count - 1)];
            float value = a;
            float interpolated = a + (b - a) * fraction;
            // A step of more than 40% of the parameter's range is not interpolated.
            if (b > a) { if (!(b - a > range)) value = interpolated; }
            else if (b == a) value = interpolated;
            else if (!(a - b > range)) value = interpolated;
            float written;
            if (track.FadeInMs < 0 && track.FadeOutMs < 0) written = current + (value - current) * weight;
            else
            {
                float trackFadeIn = track.FadeInMs < 0 ? motionFadeIn : FadeIn(track.FadeInMs, entry, now);
                float trackFadeOut = track.FadeOutMs < 0 ? motionFadeOut : FadeOut(track.FadeOutMs, entry, now);
                float trackWeight = trackFadeOut * motion.Weight * trackFadeIn;   // not the queue's weight
                written = current + (value - current) * trackWeight;
            }
            parameters.Set(parameter, written);
        }
        if (index >= data.MaxFrames)
        {
            if (motion.Loop)
            {
                entry.StartMs = now;
                if (motion.LoopFadeIn) entry.FadeInStartMs = now;
            }
            else entry.Finished = true;
        }
    }

    /// <summary><c>live2d_ease_sine@0x4c8d00</c>: 0 below 0, 1 above 1, else <c>0.5 - cos(t × 3.1415) × 0.5</c> (3.1415,
    /// not π), each step rounded to a float but the cosine.</summary>
    public static float Ease(float t)
    {
        if (t < 0) return 0f;
        if (t > 1) return 1f;
        float half = (float)(System.Math.Cos(t * 3.1415f) * 0.5);
        return 0.5f - half;
    }
}
