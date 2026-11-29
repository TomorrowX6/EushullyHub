#include "audio_mixer.h"

#include <SDL.h>
#include <vorbis/vorbisfile.h>

#include <math.h>
#include <stdlib.h>
#include <string.h>

#define AUDIO_MAX_CHANNELS 16
#define AUDIO_MAX_BUSES    5
#define AUDIO_OUT_RATE     48000
#define ENDED_QUEUE_CAP    128

typedef struct {
    float* samples;        // interleaved stereo float32 at AUDIO_OUT_RATE
    int64_t frame_count;   // stereo frame count
    int bus;
    int playing;
    int paused;
    int loop;
    int play_id;
    int64_t cursor;
    float gain;
} AudioChannel;

typedef struct {
    int channel;
    int play_id;
} EndedEvent;

static SDL_AudioDeviceID g_dev = 0;
static SDL_mutex* g_mtx = NULL;
static AudioChannel g_ch[AUDIO_MAX_CHANNELS];
static float g_bus_gain[AUDIO_MAX_BUSES];
static int g_bus_muted[AUDIO_MAX_BUSES];

static EndedEvent g_ended[ENDED_QUEUE_CAP];
static int g_ended_head = 0;
static int g_ended_tail = 0;

static float db_to_gain(float db) {
    if (!isfinite(db) || db <= -80.0f) return 0.0f;
    if (db > 12.0f) db = 12.0f;
    return powf(10.0f, db / 20.0f);
}

static void push_ended_locked(int channel, int play_id) {
    if (play_id == 0) return;
    int next = (g_ended_tail + 1) % ENDED_QUEUE_CAP;
    if (next == g_ended_head) {
        g_ended_head = (g_ended_head + 1) % ENDED_QUEUE_CAP;
    }
    g_ended[g_ended_tail].channel = channel;
    g_ended[g_ended_tail].play_id = play_id;
    g_ended_tail = next;
}

static void free_channel_samples_locked(AudioChannel* c) {
    if (c->samples) {
        free(c->samples);
        c->samples = NULL;
    }
    c->frame_count = 0;
    c->cursor = 0;
}

static float* resample_to_48k_stereo(const float* src, int64_t src_frames, int src_channels, int src_rate, int64_t* out_frames) {
    if (!src || src_frames <= 0 || src_rate <= 0 || (src_channels != 1 && src_channels != 2)) {
        *out_frames = 0;
        return NULL;
    }
    if (src_rate == AUDIO_OUT_RATE && src_channels == 2) {
        float* dst = (float*)malloc((size_t)(src_frames * 2) * sizeof(float));
        if (!dst) { *out_frames = 0; return NULL; }
        memcpy(dst, src, (size_t)(src_frames * 2) * sizeof(float));
        *out_frames = src_frames;
        return dst;
    }

    double ratio = (double)AUDIO_OUT_RATE / (double)src_rate;
    int64_t dst_frames = (int64_t)((double)src_frames * ratio);
    if (dst_frames < 1) dst_frames = 1;
    float* dst = (float*)malloc((size_t)(dst_frames * 2) * sizeof(float));
    if (!dst) { *out_frames = 0; return NULL; }

    for (int64_t i = 0; i < dst_frames; i++) {
        double src_pos = (double)i / ratio;
        int64_t idx0 = (int64_t)src_pos;
        if (idx0 >= src_frames) idx0 = src_frames - 1;
        int64_t idx1 = (idx0 + 1 < src_frames) ? (idx0 + 1) : idx0;
        float frac = (float)(src_pos - (double)idx0);

        float l0, r0, l1, r1;
        if (src_channels == 1) {
            l0 = r0 = src[idx0];
            l1 = r1 = src[idx1];
        } else {
            l0 = src[idx0 * 2];
            r0 = src[idx0 * 2 + 1];
            l1 = src[idx1 * 2];
            r1 = src[idx1 * 2 + 1];
        }
        dst[i * 2]     = l0 + (l1 - l0) * frac;
        dst[i * 2 + 1] = r0 + (r1 - r0) * frac;
    }
    *out_frames = dst_frames;
    return dst;
}

/* ---- Ogg Vorbis memory callbacks ---- */
typedef struct {
    const uint8_t* data;
    size_t size;
    size_t pos;
} MemCursor;

static size_t mem_read(void* ptr, size_t size, size_t nmemb, void* datasource) {
    MemCursor* m = (MemCursor*)datasource;
    size_t avail = m->size - m->pos;
    size_t want = size * nmemb;
    if (want > avail) want = (avail / size) * size;
    if (want == 0) return 0;
    memcpy(ptr, m->data + m->pos, want);
    m->pos += want;
    return want / size;
}

static int mem_seek(void* datasource, ogg_int64_t offset, int whence) {
    MemCursor* m = (MemCursor*)datasource;
    int64_t target = 0;
    if (whence == SEEK_SET) target = offset;
    else if (whence == SEEK_CUR) target = (int64_t)m->pos + offset;
    else if (whence == SEEK_END) target = (int64_t)m->size + offset;
    else return -1;
    if (target < 0 || (size_t)target > m->size) return -1;
    m->pos = (size_t)target;
    return 0;
}

static long mem_tell(void* datasource) {
    return (long)((MemCursor*)datasource)->pos;
}

static float* decode_ogg(const uint8_t* data, int len, int64_t* out_frames) {
    *out_frames = 0;
    MemCursor cur = { data, (size_t)len, 0 };
    ov_callbacks cbs = { mem_read, mem_seek, NULL, mem_tell };
    OggVorbis_File vf;
    if (ov_open_callbacks(&cur, &vf, NULL, 0, cbs) != 0) {
        return NULL;
    }
    vorbis_info* vi = ov_info(&vf, -1);
    if (!vi || vi->channels <= 0 || vi->rate <= 0) {
        ov_clear(&vf);
        return NULL;
    }
    int channels = vi->channels > 2 ? 2 : vi->channels;
    int rate = (int)vi->rate;
    ogg_int64_t total_est = ov_pcm_total(&vf, -1);
    size_t cap_frames = (total_est > 0 && total_est < 60 * 60 * 48000LL) ? (size_t)total_est + 4096 : 65536;
    float* pcm = (float*)malloc(cap_frames * (size_t)channels * sizeof(float));
    if (!pcm) {
        ov_clear(&vf);
        return NULL;
    }
    size_t used_frames = 0;
    int bitstream = 0;
    for (;;) {
        float** chan_ptrs = NULL;
        long ret = ov_read_float(&vf, &chan_ptrs, 4096, &bitstream);
        if (ret == 0) break;
        if (ret < 0) continue;
        if (used_frames + (size_t)ret > cap_frames) {
            size_t new_cap = (cap_frames * 2) + (size_t)ret;
            float* grown = (float*)realloc(pcm, new_cap * (size_t)channels * sizeof(float));
            if (!grown) {
                free(pcm);
                ov_clear(&vf);
                return NULL;
            }
            pcm = grown;
            cap_frames = new_cap;
        }
        for (long i = 0; i < ret; i++) {
            for (int c = 0; c < channels; c++) {
                pcm[(used_frames + (size_t)i) * (size_t)channels + (size_t)c] = chan_ptrs[c][i];
            }
        }
        used_frames += (size_t)ret;
    }
    ov_clear(&vf);

    float* resampled = resample_to_48k_stereo(pcm, (int64_t)used_frames, channels, rate, out_frames);
    free(pcm);
    return resampled;
}

static uint16_t rd16(const uint8_t* p) { return (uint16_t)(p[0] | (p[1] << 8)); }
static uint32_t rd32(const uint8_t* p) {
    return (uint32_t)p[0] | ((uint32_t)p[1] << 8) | ((uint32_t)p[2] << 16) | ((uint32_t)p[3] << 24);
}

static float* decode_wav(const uint8_t* data, int len, int64_t* out_frames) {
    *out_frames = 0;
    if (!data || len < 44) return NULL;
    if (memcmp(data, "RIFF", 4) != 0 || memcmp(data + 8, "WAVE", 4) != 0) return NULL;

    uint32_t riff_limit = rd32(data + 4) + 8;
    if (riff_limit > (uint32_t)len) riff_limit = (uint32_t)len;

    uint16_t fmt_tag = 0, channels = 0, bits = 0;
    uint32_t rate = 0;
    const uint8_t* pcm_data = NULL;
    uint32_t pcm_bytes = 0;

    uint32_t pos = 12;
    while (pos + 8 <= riff_limit) {
        const uint8_t* ck = data + pos;
        uint32_t ck_size = rd32(ck + 4);
        uint32_t body_pos = pos + 8;
        if (body_pos + ck_size > riff_limit) ck_size = riff_limit - body_pos;

        if (memcmp(ck, "fmt ", 4) == 0 && ck_size >= 16) {
            fmt_tag = rd16(data + body_pos);
            channels = rd16(data + body_pos + 2);
            rate = rd32(data + body_pos + 4);
            bits = rd16(data + body_pos + 14);
        } else if (memcmp(ck, "data", 4) == 0) {
            pcm_data = data + body_pos;
            pcm_bytes = ck_size;
            break;
        }
        pos = body_pos + ck_size + (ck_size & 1u);
    }

    if (!pcm_data || pcm_bytes == 0 || (channels != 1 && channels != 2) || rate == 0) return NULL;
    if (fmt_tag != 1 && fmt_tag != 3) return NULL;

    uint32_t bytes_per_sample = bits / 8;
    if (bytes_per_sample == 0) return NULL;
    int64_t frames = (int64_t)(pcm_bytes / (bytes_per_sample * channels));
    if (frames <= 0) return NULL;

    float* tmp = (float*)malloc((size_t)(frames * channels) * sizeof(float));
    if (!tmp) return NULL;

    int64_t total_samples = frames * channels;
    if (fmt_tag == 1 && bits == 8) {
        for (int64_t i = 0; i < total_samples; i++)
            tmp[i] = ((int)pcm_data[i] - 128) / 128.0f;
    } else if (fmt_tag == 1 && bits == 16) {
        for (int64_t i = 0; i < total_samples; i++) {
            int16_t s = (int16_t)rd16(pcm_data + i * 2);
            tmp[i] = s / 32768.0f;
        }
    } else if (fmt_tag == 1 && bits == 24) {
        for (int64_t i = 0; i < total_samples; i++) {
            const uint8_t* p = pcm_data + i * 3;
            int32_t v = (int32_t)(p[0] | (p[1] << 8) | (p[2] << 16));
            if (v & 0x800000) v |= ~0xFFFFFF;
            tmp[i] = v / 8388608.0f;
        }
    } else if (fmt_tag == 3 && bits == 32) {
        memcpy(tmp, pcm_data, (size_t)total_samples * sizeof(float));
    } else {
        free(tmp);
        return NULL;
    }

    float* resampled = resample_to_48k_stereo(tmp, frames, (int)channels, (int)rate, out_frames);
    free(tmp);
    return resampled;
}

static void audio_callback(void* userdata, Uint8* stream, int len) {
    (void)userdata;
    float* out = (float*)stream;
    int frames = len / (int)(sizeof(float) * 2);
    memset(out, 0, (size_t)len);

    if (!g_mtx) return;
    SDL_LockMutex(g_mtx);

    float master_gain = g_bus_muted[0] ? 0.0f : g_bus_gain[0];
    for (int ch = 0; ch < AUDIO_MAX_CHANNELS; ch++) {
        AudioChannel* c = &g_ch[ch];
        if (!c->playing || c->paused || !c->samples || c->frame_count <= 0) continue;

        int b = (c->bus >= 0 && c->bus < AUDIO_MAX_BUSES) ? c->bus : 0;
        float gain = master_gain * (g_bus_muted[b] ? 0.0f : g_bus_gain[b]) * c->gain;

        int written = 0;
        while (written < frames) {
            if (c->cursor >= c->frame_count) {
                if (c->loop) {
                    c->cursor = 0;
                } else {
                    int finished_id = c->play_id;
                    c->playing = 0;
                    c->play_id = 0;
                    push_ended_locked(ch, finished_id);
                    break;
                }
            }
            int64_t avail = c->frame_count - c->cursor;
            int chunk = frames - written;
            if ((int64_t)chunk > avail) chunk = (int)avail;

            if (gain > 0.00001f) {
                const float* src = c->samples + c->cursor * 2;
                float* dst = out + written * 2;
                for (int i = 0; i < chunk * 2; i++) {
                    dst[i] += src[i] * gain;
                }
            }
            c->cursor += chunk;
            written += chunk;
        }
    }

    SDL_UnlockMutex(g_mtx);

    // Soft clip to [-1, 1]
    for (int i = 0; i < frames * 2; i++) {
        if (out[i] > 1.0f) out[i] = 1.0f;
        else if (out[i] < -1.0f) out[i] = -1.0f;
    }
}

int eushully_audio_init(void) {
    if (g_mtx) return 0;
    g_mtx = SDL_CreateMutex();
    memset(g_ch, 0, sizeof(g_ch));
    for (int i = 0; i < AUDIO_MAX_BUSES; i++) {
        g_bus_gain[i] = 1.0f;
        g_bus_muted[i] = 0;
    }
    g_ended_head = g_ended_tail = 0;

    SDL_AudioSpec want;
    SDL_zero(want);
    want.freq = AUDIO_OUT_RATE;
    want.format = AUDIO_F32SYS;
    want.channels = 2;
    want.samples = 1024;
    want.callback = audio_callback;

    g_dev = SDL_OpenAudioDevice(NULL, 0, &want, NULL, 0);
    if (g_dev == 0) {
        SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "[audio] SDL_OpenAudioDevice failed (running silent): %s", SDL_GetError());
        return 0;
    }
    SDL_PauseAudioDevice(g_dev, 0);
    return 0;
}

void eushully_audio_shutdown(void) {
    if (g_dev != 0) {
        SDL_CloseAudioDevice(g_dev);
        g_dev = 0;
    }
    if (g_mtx) {
        SDL_LockMutex(g_mtx);
        for (int i = 0; i < AUDIO_MAX_CHANNELS; i++) {
            free_channel_samples_locked(&g_ch[i]);
        }
        SDL_UnlockMutex(g_mtx);
        SDL_DestroyMutex(g_mtx);
        g_mtx = NULL;
    }
}

void eushully_audio_load(int channel, int bus, const uint8_t* data, int len, int encoding, const char* name) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    int64_t frames = 0;
    float* pcm = NULL;
    if (data && len > 0) {
        if (encoding == 1) pcm = decode_ogg(data, len, &frames);
        else pcm = decode_wav(data, len, &frames);
        if (!pcm) {
            SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "[audio] decode failed ch=%d enc=%d name=%s len=%d",
                        channel, encoding, name ? name : "?", len);
        }
    }
    SDL_LockMutex(g_mtx);
    AudioChannel* c = &g_ch[channel];
    c->playing = 0;
    c->paused = 0;
    c->play_id = 0;
    free_channel_samples_locked(c);
    c->samples = pcm;
    c->frame_count = frames;
    c->bus = bus;
    c->gain = 1.0f;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_play(int channel, int loop, float volume_db, int play_id) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    SDL_LockMutex(g_mtx);
    AudioChannel* c = &g_ch[channel];
    if (!c->samples || c->frame_count <= 0) {
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(channel, play_id);
        SDL_UnlockMutex(g_mtx);
        return;
    }
    c->cursor = 0;
    c->loop = loop ? 1 : 0;
    c->gain = db_to_gain(volume_db);
    c->paused = 0;
    c->play_id = play_id;
    c->playing = 1;
    // In headless/no-audio-device mode, end non-looping plays quickly? Leave playing until polled if device=0:
    if (g_dev == 0 && !c->loop) {
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(channel, play_id);
    }
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_stop(int channel) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    SDL_LockMutex(g_mtx);
    g_ch[channel].playing = 0;
    g_ch[channel].paused = 0;
    g_ch[channel].play_id = 0;
    g_ch[channel].cursor = 0;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_unload(int channel) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    SDL_LockMutex(g_mtx);
    g_ch[channel].playing = 0;
    g_ch[channel].paused = 0;
    g_ch[channel].play_id = 0;
    free_channel_samples_locked(&g_ch[channel]);
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_paused(int channel, int paused) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    SDL_LockMutex(g_mtx);
    if (g_ch[channel].playing) g_ch[channel].paused = paused ? 1 : 0;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_volume(int channel, float volume_db) {
    if (!g_mtx || channel < 0 || channel >= AUDIO_MAX_CHANNELS) return;
    SDL_LockMutex(g_mtx);
    g_ch[channel].gain = db_to_gain(volume_db);
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_bus_volume(int bus, float volume_db) {
    if (!g_mtx || bus < 0 || bus >= AUDIO_MAX_BUSES) return;
    SDL_LockMutex(g_mtx);
    g_bus_gain[bus] = db_to_gain(volume_db);
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_bus_muted(int bus, int muted) {
    if (!g_mtx || bus < 0 || bus >= AUDIO_MAX_BUSES) return;
    SDL_LockMutex(g_mtx);
    g_bus_muted[bus] = muted ? 1 : 0;
    SDL_UnlockMutex(g_mtx);
}

int eushully_audio_poll_ended(int* out_channel, int* out_play_id) {
    if (!g_mtx) return 0;
    SDL_LockMutex(g_mtx);
    if (g_ended_head == g_ended_tail) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    EndedEvent ev = g_ended[g_ended_head];
    g_ended_head = (g_ended_head + 1) % ENDED_QUEUE_CAP;
    SDL_UnlockMutex(g_mtx);
    if (out_channel) *out_channel = ev.channel;
    if (out_play_id) *out_play_id = ev.play_id;
    return 1;
}
