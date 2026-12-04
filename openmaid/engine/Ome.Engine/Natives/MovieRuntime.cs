using Ome.Engine.Sys4;

namespace Ome.Engine.Natives;

/// <summary>One playback's decoder as the movie native runs it (<see cref="Movies"/>): when it started, how long it
/// waits before its first frame, and the fail-safe deadline after which it counts as complete.</summary>
internal sealed record MovieRuntime(string Name, int AssetId, long ResourceId, IMovieDecoder Decoder,
                                    long MovieFlags, long InitialPositionMs,
                                    long StartedAtTimestamp, long StartDelayMs,
                                    long? PresentationDurationMs, long WatchdogMs,
                                    long BaseDurationMs = -1, double PlaybackRate = 1.0)
{
    public const long MinKnownWatchdogMs = 5_000;
    public const long MaxKnownWatchdogMs = 3_600_000;
    public const long UnknownDurationWatchdogMs = 30_000;
    public const long WatchdogGraceMs = 2_000;

    /// <summary>A looping movie opened again at its end (<see cref="Model.MovieFlagBits.Loops"/>): the frame service
    /// adopts it without a log line.</summary>
    public bool Restarted { get; init; }

    public static long ComputeWatchdogMs(long baseDurationMs, long startDelayMs, double playbackRate)
    {
        double rate = double.IsFinite(playbackRate) && playbackRate > 0 ? playbackRate : 1.0;
        long safeDelayMs = Math.Max(0, startDelayMs);
        if (baseDurationMs < 0)
        {
            double scaledUnknown = UnknownDurationWatchdogMs / rate;
            if (!double.IsFinite(scaledUnknown) || scaledUnknown >= MaxKnownWatchdogMs)
                return MaxKnownWatchdogMs;
            return Math.Clamp((long)Math.Ceiling(scaledUnknown), MinKnownWatchdogMs, MaxKnownWatchdogMs);
        }
        double scaledDuration = baseDurationMs / rate;
        double total = scaledDuration + safeDelayMs + WatchdogGraceMs;
        if (!double.IsFinite(total) || total >= MaxKnownWatchdogMs)
            return MaxKnownWatchdogMs;
        return Math.Clamp((long)Math.Ceiling(total), MinKnownWatchdogMs, MaxKnownWatchdogMs);
    }

    public MovieRuntime WithPlaybackRate(double playbackRate)
    {
        double rate = double.IsFinite(playbackRate) && playbackRate > 0 ? playbackRate : 1.0;
        return this with
        {
            PlaybackRate = rate,
            WatchdogMs = ComputeWatchdogMs(BaseDurationMs, StartDelayMs, rate),
        };
    }

    /// <summary>Open the decoder now, on the caller's thread, so its stop time is known at once (op 0x23f).
    /// <see cref="StartedAtTimestamp"/> is <paramref name="time"/>'s timestamp at the open.</summary>
    public static MovieRuntime Open(string name, int assetId, long resourceId, MoviePayload payload,
                                    IMovieDecoderFactory factory, long movieFlags = 0,
                                    long initialPositionMs = 0, long startDelayMs = 0,
                                    long? presentationDurationMs = null, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        long safeDelayMs = Math.Max(0, startDelayMs);
        long? safeDurationMs = presentationDurationMs is >= 0
            ? Math.Max(0, presentationDurationMs.Value)
            : null;
        IMovieDecoder decoder = factory.Open(
            payload.Name, payload.Bytes, Math.Max(0, initialPositionMs), safeDurationMs);
        long remainingMs = decoder.StopTimeMs is >= 0 and var stopTime
            ? Math.Max(0, stopTime - decoder.InitialPositionMs)
            : -1;
        long baseDurationMs = safeDurationMs ?? remainingMs;
        long watchdogMs = ComputeWatchdogMs(baseDurationMs, safeDelayMs, 1.0);
        return new MovieRuntime(name, assetId, resourceId, decoder, movieFlags,
            decoder.InitialPositionMs, (time ?? TimeProvider.System).GetTimestamp(),
            safeDelayMs, safeDurationMs, watchdogMs, baseDurationMs, 1.0);
    }
}
