using Ome.Engine.Devices;
using Ome.Engine.Model;

namespace Ome.Engine.Natives;

public sealed partial class Audio
{
    // voice_mute_next_flags (ctx+0x1493c), one per voice in AGE 4.45D (ctx+0x14c68[N]): op 0x1d5 or 0x2f7 requests
    // (bit 0), the voice's next play (op 0xc4 or 0x2f4) promotes it (0x10001) and plays muted, and a promoted request
    // belongs to that earlier voice, so the voice after it clears it.
    private const int VoiceMuteRequested = 0x1;
    private const int VoiceMutePromoted = 0x10000;

    private const int VoiceVolumeArmed = 0x1;
    private const int VoiceVolumeApplied = 0x10000;

    // A voice start: its clip and variant, whether it is muted, and AGE 4.48I's volume scale for it (null: none).
    private sealed record VoiceStart(AudioClip Clip, int PlaybackVariant, bool Muted, int? Scale = null);

    // A voice's delayed start (ops 0x2c0 and 0x2f5): the voice facade's +0x41c..+0x42c, in AGE 4.45D its per-voice
    // arrays +0x424..+0x454. The start disarms it but keeps it: its variant stays the voice's until op 0x2f6 stops the
    // voice or another request replaces it, and 4.45D's background cycle arms it again.
    private sealed class ScheduledVoice(AudioClip clip, int playbackVariant, uint delayMs)
    {
        public AudioClip Clip { get; } = clip;
        public int PlaybackVariant { get; } = playbackVariant;
        public uint DelayMs { get; } = delayMs;
        public bool Armed = true;
        public uint? StartMs;
    }

    // Kept in each voice channel's sound-buffer state by voice_play_indexed_asset.
    private readonly int[] _voicePlaybackVariants = new int[MaxVoices];
    // Each voice channel holds its last voice: voice_play_indexed_asset decodes each one there, and only a decode or op
    // 0x2f6 replaces it (op 0x1bc and the Voice route only stop it). The level is the one the voice was given: 0 when
    // muted.
    private readonly bool[] _voiceLoaded = new bool[MaxVoices];
    private readonly int[] _voiceChannelLevels = [FullLevel, FullLevel, FullLevel];
    // Whether the voice the channel holds was muted: native's channel mute (+0x564), which a volume change leaves.
    private readonly bool[] _voiceChannelMuted = new bool[MaxVoices];

    /// <summary>The playback variant voice 0's channel last started with: 0 for a line (op 0xc4), 1 for a History replay
    /// (op 0x1bd). Its audible meaning is unproven; the port only keeps it.</summary>
    public int VoicePlaybackVariant
    {
        get { return _voicePlaybackVariants[0]; }
    }

    /// <summary>Op 0xc4 (voice 0, variant 0) and op 0x2f4 (any voice and variant): a line's voice. A pending mute request
    /// of the voice is promoted and the voice plays muted, at volume 0, so its completion keeps Auto's timing.</summary>
    public void PlayVoice(long voiceId, int playbackVariant = 0, int voice = 0)
    {
        int flags = Promoted(_scene.VoiceMuteFlags[voice]);
        _scene.VoiceMuteFlags[voice] = flags;
        _scene.VoiceVolumeFlags[voice] = Promoted(_scene.VoiceVolumeFlags[voice]);
        StartVoice(voice, voiceId, playbackVariant, muted: (flags & VoiceMuteRequested) != 0, ArmedScale(voice));
        UpdateTimedWork();
    }

    // A play takes a request that a play before it promoted (0x10000) for that play's, and promotes one that is only
    // requested (bit 0): the mute flags, and AGE 4.48I's volume flags alike.
    private static int Promoted(int flags)
    {
        if ((flags & VoiceMutePromoted) != 0) return 0;
        if ((flags & VoiceMuteRequested) != 0) return flags | VoiceMutePromoted;
        return flags;
    }

    // The scale voice_play_indexed_asset@0x4ab4e0 gives the voice's channel (+0x618[12 + N]): op 0x2ff's while the voice's
    // volume flag has bit 0, else none (-1).
    private int? ArmedScale(int voice)
        => (_scene.VoiceVolumeFlags[voice] & VoiceVolumeArmed) != 0 ? _scene.VoiceVolumeScales[voice] : null;

    // sound_channel_set_volume@0x4a6060: the channel's level times its scale over 10000 when it has one. Native's level is
    // the master volume times the route's over 10000 first; the port's bus applies those. A level above full is full.
    private static int ScaledLevel(int? scale)
        => scale is int factor && factor >= 0
            ? (int)Math.Clamp((long)FullLevel * factor / 10_000, 0, FullLevel)
            : FullLevel;

    /// <summary>Op 0x2ff (AGE 4.48I): voice <paramref name="voice"/>'s next play (op 0xc4, 0x2f4 or 0x1bd) is at
    /// <paramref name="scale"/> hundredths of a percent of its level.</summary>
    public void ArmNextVoiceVolume(int voice, int scale)
    {
        _scene.VoiceVolumeFlags[voice] = VoiceVolumeArmed;
        _scene.VoiceVolumeScales[voice] = scale;
    }

    /// <summary>Op 0x302 (AGE 4.48I): the voice playing on <paramref name="voice"/>'s channel goes to
    /// <paramref name="scale"/> hundredths of a percent of its level now (voice_apply_volume_scale_now@0x4ab8d0), unless
    /// it was muted; the voice's next play takes the flag back.</summary>
    public void SetVoiceVolume(int voice, int scale)
    {
        _scene.VoiceVolumeFlags[voice] = VoiceVolumeApplied;
        _scene.VoiceVolumeScales[voice] = scale;
        _timeline?.Event("voice-volume", new() { ["voice"] = voice, ["scale"] = scale });
        if (!_voiceLoaded[voice] || _voiceChannelMuted[voice]) return;
        _voiceChannelLevels[voice] = ScaledLevel(scale);
        _device.SetVolume(_voiceBase + voice, NativeAudioVolume.ToDecibels(_voiceChannelLevels[voice]));
    }

    /// <summary>Op 0x1bd: a voice replayed from History, on voice 0 with playback variant 1. It plays audibly and
    /// consumes a pending mute request.</summary>
    public void PlayHistoryVoice(long voiceId)
    {
        if ((_scene.VoiceMuteFlags[0] & (VoiceMuteRequested | VoiceMutePromoted)) != 0) _scene.VoiceMuteFlags[0] = 0;
        // AGE 4.48I's op_0x1bd_play_history_voice@0x420c30 promotes the volume flag as a line's play does.
        _scene.VoiceVolumeFlags[0] = Promoted(_scene.VoiceVolumeFlags[0]);
        StartVoice(0, voiceId, 1, muted: false, ArmedScale(0));
        UpdateTimedWork();
    }

    /// <summary>Op 0x1d5 (voice 0) and op 0x2f7: the voice's next play (op 0xc4 or 0x2f4) is at volume 0.</summary>
    public void MuteNextVoice(int voice = 0)
    {
        _scene.VoiceMuteFlags[voice] = VoiceMuteRequested;
    }

    /// <summary>Op 0x1bc's audio part: stop every voice, drop the voices fast-forward held back and clear the mute
    /// requests.</summary>
    public void ResetMessageVoiceState()
    {
        _timeline?.Event("voice-stop", new());
        for (int voice = 0; voice < _voices; voice++)
        {
            _scene.HeldVoices[voice] = null;
            _scene.VoiceMuteFlags[voice] = 0;
            _scene.VoiceVolumeFlags[voice] = 0;
            StopChannel(_voiceBase + voice);
        }
        UpdateTimedWork();
    }

    /// <summary>Op 0x2f6: stop a voice and forget it (voice_stop_n@0x4a9d00): its channel releases the sound, and its
    /// delayed start, held voice and mute request go.</summary>
    public void StopVoice(int voice)
    {
        _timeline?.Event("voice-stop", new() { ["voice"] = voice });
        _scene.ScheduledVoices[voice] = null;
        _scene.HeldVoices[voice] = null;
        _scene.VoiceMuteFlags[voice] = 0;
        _scene.VoiceVolumeFlags[voice] = 0;
        _voiceLoaded[voice] = false;
        _voicePlaybackVariants[voice] = 0;
        UnloadChannel(_voiceBase + voice);
        UpdateTimedWork();
    }

    /// <summary>Op 0x2f8: a voice's pan in hundredths of a decibel, -10000 (left) to 10000 (right)
    /// (sound_set_channel_level@0x4a4e60, which stores it and calls IDirectSoundBuffer::SetPan on the voice's
    /// buffer). The port's channels have no pan, so it is only recorded: every site of 天秤のLa DEA。 passes 0, the
    /// centre, and the next play sets the pan of ctx+0x4e8c, which nothing writes.</summary>
    public void SetVoicePan(int voice, long pan)
    {
        _timeline?.Event("voice-pan", new() { ["voice"] = voice, ["pan"] = Math.Clamp(pan, -10_000, 10_000) });
    }

    /// <summary>Op 0x2c0 (voice 0) and op 0x2f5: replace the voice's delayed start. The delay counts from the first
    /// tick outside a statement block (voice_tick_delayed_playback@0x4884d0), and the start arms the duck release as
    /// op 0x1bf does.</summary>
    public void ScheduleVoicePlayback(long voiceId, int playbackVariant, long delayMs, int voice = 0)
    {
        AudioClip? clip = _assets.Voice(voiceId);
        _timeline?.Event("voice-scheduled", new()
        {
            ["id"] = voiceId, ["file"] = clip?.Name, ["playback_variant"] = playbackVariant,
            ["delay_ms"] = unchecked((uint)delayMs), ["voice"] = voice,
        });
        _scene.ScheduledVoices[voice] =
            clip == null ? null : new ScheduledVoice(clip, playbackVariant, unchecked((uint)delayMs));
        UpdateTimedWork();
    }

    /// <summary>Fast-forward ended: play each voice it held back (<see cref="IFastForwardListener"/>; op 0xfa plays
    /// them in voice order).</summary>
    void IFastForwardListener.FastForwardChannelSet(FastForwardChannel channel, bool value, bool active, bool changed)
    {
        if (!changed || active) return;
        for (int voice = 0; voice < _voices; voice++)
        {
            if (_scene.HeldVoices[voice] is not { } held) continue;
            _scene.HeldVoices[voice] = null;
            DispatchVoice(voice, held.Clip, held.PlaybackVariant, held.Muted, duck: true, held.Scale);
        }
        UpdateTimedWork();
    }

    private void StartVoice(int voice, long voiceId, int playbackVariant, bool muted, int? scale = null)
    {
        AudioClip? clip = _assets.Voice(voiceId);
        _timeline?.Event("voice", new() { ["id"] = voiceId, ["file"] = clip?.Name,
            ["playback_variant"] = playbackVariant, ["muted"] = muted, ["voice"] = voice, ["scale"] = scale });
        if (clip == null) return;
        var start = new VoiceStart(clip, playbackVariant, muted, scale);
        // A voice requested while fast-forward runs is held and played by the notice of its end; otherwise it plays
        // now.
        bool first = false;
        if (_skip.WhileFastForward(() =>
            {
                first = _scene.HeldVoices[voice] == null;
                _scene.HeldVoices[voice] = start;
            }))
        {
            if (first) StopChannel(_voiceBase + voice);
            return;
        }
        DispatchVoice(voice, clip, playbackVariant, muted, duck: true, scale);
    }

    private void DispatchVoice(int voice, AudioClip clip, int playbackVariant, bool muted, bool duck, int? scale = null, bool loop = false)
    {
        // voice_bgm_duck_begin reads sound:MusicFadeOnVoicePlaying and its volume (percent) at each voice start; the
        // 設定 dialog's ｻｳﾝﾄﾞ page sets both. It ducks whenever op 0x1cf bit 0 is clear, muted voices included; a
        // suppressed start leaves an earlier duck in place. AGE 4.45D's background voice starts without it.
        if (duck)
        {
            (bool duckOnVoice, int duckPercent) = DuckSettings();
            if (duckOnVoice && (_scene.DuckControl & 1) == 0) BeginDuck(duckPercent);
        }
        _voicePlaybackVariants[voice] = playbackVariant;
        _voiceLoaded[voice] = true;
        _voiceChannelLevels[voice] = muted ? 0 : ScaledLevel(scale);
        _voiceChannelMuted[voice] = muted;
        _device.Load(_voiceBase + voice, AudioBus.Voice, clip);
        PlayChannel(_voiceBase + voice, loop: loop, NativeAudioVolume.ToDecibels(_voiceChannelLevels[voice]));
    }

    // Ops 0xb5/0xba on a voice channel: the voice the channel holds plays again from its start at its level, so a muted
    // one stays muted. No duck begins: voice_bgm_duck_begin belongs to a voice op. The start mode goes to the buffer's
    // field voice_play_indexed_asset writes the playback variant to, so it becomes the variant; the port plays it once,
    // as it plays every voice.
    private void StartVoiceChannel(int voice, int startMode)
    {
        if (!_voiceLoaded[voice]) return;
        _timeline?.Event("sfx-start", new() { ["channel"] = _voiceBase + voice, ["start_mode"] = startMode });
        _voicePlaybackVariants[voice] = startMode;
        PlayChannel(_voiceBase + voice, loop: false, NativeAudioVolume.ToDecibels(_voiceChannelLevels[voice]));
    }

    /// <summary>sound:MusicFadeOnVoicePlaying (registered default 1) and sound:MusicFadeOnVoicePlayingVolume (50).</summary>
    private (bool Enabled, int Percent) DuckSettings()
    {
        if (_settings == null) return (true, 50);
        try
        {
            return (_settings.LoadInt("sound", "MusicFadeOnVoicePlaying", 1) != 0,
                    _settings.LoadInt("sound", "MusicFadeOnVoicePlayingVolume", 50));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return (true, 50);
        }
    }

    // A background voice: a delayed start whose variant has bits 0 and 1 set, under BackgroundVoices.
    private bool IsBackgroundVoice(int voice)
        => BackgroundVoices && _scene.ScheduledVoices[voice] is { } request && IsBackgroundVariant(request.PlaybackVariant);

    private static bool IsBackgroundVariant(int playbackVariant) => (playbackVariant & 3) == 3;

    private bool HasScheduledVoice()
    {
        for (int voice = 0; voice < _voices; voice++)
            if (_scene.ScheduledVoices[voice] is { } request && (request.Armed || IsBackgroundVoice(voice))) return true;
        return false;
    }

    // The facade's tick (voice_tick_delayed_playback@0x4884d0; AGE 4.45D's 0x4a9dc0 for each voice in turn). A start
    // takes the request's first tick, and the voice starts once the unsigned time since reaches the delay, at once for
    // no delay. The start clears the voice's mute request, promoted or not, so the voice is heard. After a start that is
    // not a background voice's, the engine tick (4.24J 0x411a72..0x411aae, 4.45D 0x4125ea..0x412626) begins the duck,
    // marks a voice pending for Auto while the Voice route is on, and arms the duck release as op 0x1bf does.
    private void ServiceDelayedVoices(long now)
    {
        uint now32 = unchecked((uint)now);
        bool started = false;
        for (int voice = 0; voice < _voices; voice++)
        {
            if (_scene.ScheduledVoices[voice] is not { } request) continue;
            bool background = IsBackgroundVoice(voice);
            if (background && !CycleBackgroundVoice(voice, request)) continue;
            if (!request.Armed) continue;
            request.StartMs ??= now32;
            if (unchecked(now32 - request.StartMs.Value) < request.DelayMs) continue;
            request.Armed = false;
            _scene.VoiceMuteFlags[voice] = 0;
            // 4.45D starts its delayed voices with the variant's bit 0 (so a background voice loops); the builds before
            // pass the variant as it was given.
            int playbackVariant = BackgroundVoices ? request.PlaybackVariant & 1 : request.PlaybackVariant;
            _timeline?.Event("voice-scheduled-start", new()
            {
                ["file"] = request.Clip.Name, ["playback_variant"] = playbackVariant, ["voice"] = voice,
            });
            // voice_play_indexed_asset reads the volume flag as it starts the voice.
            // Zero-delay background voices loop seamlessly on the device without silence gaps or re-decoding.
            DispatchVoice(voice, request.Clip, playbackVariant, muted: false, duck: !background, ArmedScale(voice),
                          loop: background && request.DelayMs == 0);
            if (!background)
            {
                // Release the one-shot scheduled clip reference so finished voice payloads are not pinned in RAM.
                _scene.ScheduledVoices[voice] = null;
                started = true;
            }
        }
        if (!started) return;
        if (VoiceRouteEnabled) _skip.NoteVoiceStarted();
        ArmDuckRelease();
    }

    // AGE 4.45D's background cycle for one voice (0x4a9de7..0x4a9eb4). While another voice plays, a playing background
    // voice pauses and arms its start again, and one that is not playing disarms. When the others are silent, one
    // that is not playing arms again. False when the tick goes on to the next voice.
    private bool CycleBackgroundVoice(int voice, ScheduledVoice request)
    {
        bool othersPlay = false;
        for (int other = 1; other < MaxVoices; other++)
            if (_playing[_voiceBase + (voice + other) % MaxVoices]) othersPlay = true;
        if (_playing[_voiceBase + voice])
        {
            if (!othersPlay) return true;
            request.Armed = true;
            request.StartMs = null;
            StopChannel(_voiceBase + voice);
            return true;
        }
        if (othersPlay)
        {
            request.Armed = false;
            return false;
        }
        if (!request.Armed)
        {
            request.Armed = true;
            request.StartMs = null;
        }
        return true;
    }
}
