#include "audio_mixer.h"

#include <SDL.h>
#include <vorbis/vorbisfile.h>

#ifdef __SWITCH__
#include <switch.h>
#endif

#ifdef EUSHULLY_HAVE_FFMPEG
#include <libavcodec/avcodec.h>
#include <libavutil/buffer.h>
#include <libavutil/channel_layout.h>
#include <libavutil/error.h>
#include <libavutil/frame.h>
#include <libavutil/mem.h>
#include <libavutil/samplefmt.h>
#include <libavutil/version.h>
#endif

#include <math.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#define AUDIO_MAX_CHANNELS     96
#define AUDIO_MAX_BUSES        5
#define AUDIO_OUT_RATE         48000
#define AUDIO_CALLBACK_FRAMES  1024
#define AUDIO_STREAM_THRESHOLD (64 * 1024)
#define STREAM_CHUNK_FRAMES    2048
#define STREAM_TARGET_FILL     1024
#define ENDED_QUEUE_CAP        256

typedef enum {
    SRC_PCM16 = 0,       // Fully decoded compact int16_t at native sample rate & channels (1 or 2)
    SRC_OGG_STREAM = 1,  // In-memory compressed OGG bytes + open OggVorbis_File streamed in callback
#ifdef EUSHULLY_HAVE_FFMPEG
    SRC_XWMA_STREAM = 2, // In-memory compressed xWMA data + open AVCodecContext streamed in callback
#endif
} AudioSourceKind;

typedef struct {
    uint8_t* data;
    size_t   size;
    size_t   pos;
} MemCursor;

typedef struct {
    AudioSourceKind kind;
    int    channels;        // 1 or 2 (output channels of stored/decoded samples)
    int    orig_channels;   // original channel count (for >2ch downmix path)
    int    sample_rate;     // native Hz
    double step;            // (double)sample_rate / (double)AUDIO_OUT_RATE

    // SRC_PCM16 storage
    int16_t* pcm;
    int64_t  frame_count;

    // SRC_OGG_STREAM / SRC_XWMA_STREAM storage (heap-stable &src->mem passed to ov_open_callbacks)
    MemCursor      mem;
    OggVorbis_File vf;
    int            vf_open;
#ifdef EUSHULLY_HAVE_FFMPEG
    AVCodecContext* avctx;
    AVPacket*       avpkt;
    AVFrame*        avframe;
    AVBufferRef*    xwma_pkt_buf;
    size_t          xwma_pos;
    int             xwma_block_align;
    int             xwma_frame_pos;
    int             xwma_draining;
#endif
    int            stream_consumed;
    int            needs_rewind;
    int            eof;
    int16_t        buf[(STREAM_CHUNK_FRAMES + 2) * 2];
    int            buf_frames;
    double         buf_pos;
} AudioSource;

typedef struct {
    AudioSource* source;
    int    bus;
    int    playing;
    int    paused;
    int    loop;
    int    play_id;
    double pos;             // fractional frame index for SRC_PCM16
    float  gain;
} AudioChannel;

typedef struct {
    int channel;
    int play_id;
} EndedEvent;

#ifdef __SWITCH__
enum {
    SWITCH_AUDIO_BUFFERS = 3,
    SWITCH_AUDIO_BYTES = AUDIO_CALLBACK_FRAMES * 2 * sizeof(int16_t),
    SWITCH_AUDIO_PAGE_BYTES = (SWITCH_AUDIO_BYTES + 0xfff) & ~0xfff,
};
static _Alignas(0x1000) Uint8 g_audio_samples[SWITCH_AUDIO_BUFFERS][SWITCH_AUDIO_PAGE_BYTES];
static AudioOutBuffer g_audio_buffers[SWITCH_AUDIO_BUFFERS];
static SDL_Thread *g_audio_thread;
static SDL_atomic_t g_audio_running;
#else
static SDL_AudioDeviceID g_dev = 0;
#endif
static SDL_mutex* g_mtx = NULL;
static int g_audio_active = 0;
static int g_audio_global_paused = 0;
static AudioChannel g_ch[AUDIO_MAX_CHANNELS];
static float g_bus_gain[AUDIO_MAX_BUSES];
static int g_bus_muted[AUDIO_MAX_BUSES];
static int g_user_bus_permille[AUDIO_MAX_BUSES] = { 1000, 1000, 1000, 1000, 1000 };
static int g_user_bus_muted[AUDIO_MAX_BUSES] = { 0, 0, 0, 0, 0 };

static inline float user_bus_gain(int bus) {
    if (bus < 0 || bus >= AUDIO_MAX_BUSES) return 1.0f;
    if (__atomic_load_n(&g_user_bus_muted[bus], __ATOMIC_RELAXED)) return 0.0f;
    int pm = __atomic_load_n(&g_user_bus_permille[bus], __ATOMIC_RELAXED);
    if (pm <= 0) return 0.0f;
    if (pm >= 1000) return 1.0f;
    return (float)pm * 0.001f;
}

#ifndef __SWITCH__
#define MOVIE_FRAMES 16384
typedef struct MovieStream {
    struct MovieStream* next;
    intptr_t id;
    float samples[MOVIE_FRAMES * 2];
    int head, count, sample_rate, bus, muted, resumed, underruns, starving;
    double position, elapsed, rate;
    Uint64 last_tick;
} MovieStream;

static MovieStream* g_movies;
static intptr_t g_next_movie_id = 1;

static MovieStream* find_movie_locked(intptr_t id) {
    if (id == 0) return NULL;
    for (MovieStream* s = g_movies; s; s = s->next) {
        if (s->id == id) return s;
    }
    return NULL;
}

static void* movie_open(int sample_rate, int bus, int muted) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) || sample_rate <= 0) return NULL;
    MovieStream* s = calloc(1, sizeof(*s));
    if (!s) return NULL;
    s->sample_rate = sample_rate;
    s->bus = bus >= 0 && bus < AUDIO_MAX_BUSES ? bus : 0;
    s->muted = muted;
    s->rate = 1;
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        free(s);
        return NULL;
    }
    intptr_t id = 0;
    do {
        id = g_next_movie_id++;
        if (id <= 0) {
            g_next_movie_id = 1;
            id = g_next_movie_id++;
        }
    } while (id == 0 || find_movie_locked(id) != NULL);
    s->id = id;
    s->next = g_movies;
    g_movies = s;
    SDL_UnlockMutex(g_mtx);
    return (void*)id;
}

static void movie_close(void* stream) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx) return;
    MovieStream* removed = NULL;
    SDL_LockMutex(g_mtx);
    MovieStream** link = &g_movies;
    while (*link && (*link)->id != id) link = &(*link)->next;
    if (*link) {
        removed = *link;
        *link = removed->next;
    }
    SDL_UnlockMutex(g_mtx);
    free(removed);
}

static void movie_resume(void* stream, int resumed) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE)) return;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    if (s) {
        s->resumed = resumed;
        s->last_tick = SDL_GetPerformanceCounter();
    }
    SDL_UnlockMutex(g_mtx);
}

static int movie_free_frames(void* stream) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE)) return 0;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    int free_frames = s ? (MOVIE_FRAMES - s->count) : 0;
    SDL_UnlockMutex(g_mtx);
    return free_frames;
}

static int movie_push(void* stream, const float* stereo, int frames) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) || frames < 0 || frames > MOVIE_FRAMES) return 0;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    if (!s || frames > MOVIE_FRAMES - s->count) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    int tail = (s->head + s->count) % MOVIE_FRAMES;
    for (int i = 0; i < frames; i++, tail = (tail + 1) % MOVIE_FRAMES) {
        s->samples[tail * 2] = stereo ? stereo[i * 2] : 0;
        s->samples[tail * 2 + 1] = stereo ? stereo[i * 2 + 1] : 0;
    }
    s->count += frames;
    SDL_UnlockMutex(g_mtx);
    return 1;
}

static void movie_consume(MovieStream* s, double frames) {
    s->elapsed += frames;
    s->position += frames;
    int advance = (int)fmin(s->count, s->position);
    s->head = (s->head + advance) % MOVIE_FRAMES;
    s->count -= advance;
    s->position = s->count ? s->position - advance : 0;
}

static double movie_heard(void* stream) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE)) return 0;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    if (!s) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    if (!g_dev && s->resumed) {
        Uint64 now = SDL_GetPerformanceCounter();
        double dt = (double)(now - s->last_tick) / SDL_GetPerformanceFrequency();
        if (dt > 0.25) dt = 0.25;
        if (dt > 0.0) movie_consume(s, dt * s->sample_rate * s->rate);
        s->last_tick = now;
    }
    double heard = s->elapsed / s->sample_rate;
    if (g_dev) heard = fmax(0, heard - (double)AUDIO_CALLBACK_FRAMES / AUDIO_OUT_RATE * s->rate);
    SDL_UnlockMutex(g_mtx);
    return heard;
}

static int movie_underruns(void* stream) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE)) return 0;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    int count = s ? s->underruns : 0;
    SDL_UnlockMutex(g_mtx);
    return count;
}

static void movie_rate(void* stream, double rate) {
    intptr_t id = (intptr_t)stream;
    if (!id || !g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) || !isfinite(rate) || rate <= 0) return;
    SDL_LockMutex(g_mtx);
    MovieStream* s = g_audio_active ? find_movie_locked(id) : NULL;
    if (s) s->rate = rate;
    SDL_UnlockMutex(g_mtx);
}

const OmeMovieAudioCallbacks eushully_movie_audio = {
    movie_open, movie_close, movie_resume, movie_free_frames, movie_push, movie_heard, movie_underruns, movie_rate
};

static void mix_movies(float* mix, int frames, float master_gain) {
    for (MovieStream* s = g_movies; s; s = s->next) {
        if (!s->resumed) continue;
        double step = (double)s->sample_rate * s->rate / AUDIO_OUT_RATE;
        float bus_user = (s->bus == 0) ? 1.0f : user_bus_gain(s->bus);
        float bus_gain = (s->bus == 0) ? 1.0f : (g_bus_muted[s->bus] ? 0.0f : (g_bus_gain[s->bus] * bus_user));
        float gain = s->muted ? 0.0f : master_gain * bus_gain;
        int i = 0;
        for (; i < frames && s->count; i++) {
            int next = s->count > 1 ? (s->head + 1) % MOVIE_FRAMES : s->head;
            for (int ch = 0; ch < 2; ch++) {
                float a = s->samples[s->head * 2 + ch];
                float b = s->samples[next * 2 + ch];
                mix[i * 2 + ch] += (a + (b - a) * (float)s->position) * gain;
            }
            movie_consume(s, step);
        }
        if (i) s->starving = 0;
        if (i < frames) {
            if (!s->starving) s->underruns++;
            s->starving = 1;
            movie_consume(s, (frames - i) * step);
        }
    }
}

#endif

static EndedEvent g_ended[ENDED_QUEUE_CAP];
static int g_ended_head = 0;
static int g_ended_tail = 0;

static float db_to_gain(float db) {
    if (!isfinite(db) || db <= -80.0f) return 0.0f;
    if (db > 12.0f) db = 12.0f;
    return powf(10.0f, db / 20.0f);
}

static inline int16_t float_to_s16(float v) {
    if (!(v >= -1.0f)) return (v < -1.0f) ? -32767 : 0;
    if (v > 1.0f) return 32767;
    return (int16_t)(v * 32767.0f);
}

static void push_ended_locked(int channel, int play_id) {
    if (play_id == 0) return;
    int tail = __atomic_load_n(&g_ended_tail, __ATOMIC_RELAXED);
    int head = __atomic_load_n(&g_ended_head, __ATOMIC_RELAXED);
    int next = (tail + 1) % ENDED_QUEUE_CAP;
    if (next == head) {
        __atomic_store_n(&g_ended_head, (head + 1) % ENDED_QUEUE_CAP, __ATOMIC_RELEASE);
    }
    g_ended[tail].channel = channel;
    g_ended[tail].play_id = play_id;
    __atomic_store_n(&g_ended_tail, next, __ATOMIC_RELEASE);
}

static void destroy_audio_source(AudioSource* src) {
    if (!src) return;
    if (src->vf_open) {
        ov_clear(&src->vf);
        src->vf_open = 0;
    }
#ifdef EUSHULLY_HAVE_FFMPEG
    if (src->avframe) {
        av_frame_free(&src->avframe);
    }
    if (src->avpkt) {
        av_packet_free(&src->avpkt);
    }
    if (src->avctx) {
        avcodec_free_context(&src->avctx);
    }
    if (src->xwma_pkt_buf) {
        av_buffer_unref(&src->xwma_pkt_buf);
    }
#endif
    if (src->mem.data) {
        free(src->mem.data);
        src->mem.data = NULL;
    }
    if (src->pcm) {
        free(src->pcm);
        src->pcm = NULL;
    }
    free(src);
}

/* ---- Ogg Vorbis memory callbacks ---- */

static size_t mem_read(void* ptr, size_t size, size_t nmemb, void* datasource) {
    MemCursor* m = (MemCursor*)datasource;
    if (size == 0 || nmemb == 0) return 0;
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

static AudioSource* open_ogg_stream(const uint8_t* data, int len) {
    AudioSource* src = (AudioSource*)calloc(1, sizeof(AudioSource));
    if (!src) return NULL;

    src->mem.data = (uint8_t*)malloc((size_t)len);
    if (!src->mem.data) {
        free(src);
        return NULL;
    }
    memcpy(src->mem.data, data, (size_t)len);
    src->mem.size = (size_t)len;
    src->mem.pos = 0;

    ov_callbacks cbs = { mem_read, mem_seek, NULL, mem_tell };
    if (ov_open_callbacks(&src->mem, &src->vf, NULL, 0, cbs) != 0) {
        free(src->mem.data);
        free(src);
        return NULL;
    }
    src->vf_open = 1;

    vorbis_info* vi = ov_info(&src->vf, -1);
    if (!vi || vi->channels <= 0 || vi->rate <= 0) {
        destroy_audio_source(src);
        return NULL;
    }

    src->kind = SRC_OGG_STREAM;
    src->orig_channels = vi->channels;
    src->channels = vi->channels > 2 ? 2 : vi->channels;
    src->sample_rate = (int)vi->rate;
    src->step = (double)vi->rate / (double)AUDIO_OUT_RATE;
    return src;
}

static AudioSource* decode_ogg_short(const uint8_t* data, int len) {
    MemCursor cur = { (uint8_t*)data, (size_t)len, 0 };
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

    int orig_channels = vi->channels;
    int channels = orig_channels > 2 ? 2 : orig_channels;
    int rate = (int)vi->rate;
    ogg_int64_t total_est = ov_pcm_total(&vf, -1);
    // Cap upfront allocation for short (<=64 KiB) OGGs at 30 s (~5.5 MiB) so corrupted granulepos cannot OOM.
    const size_t max_short_init_frames = 48000u * 30u;
    const size_t max_short_frames = 48000u * 120u;
    size_t cap_frames = (total_est > 0 && (uint64_t)total_est <= max_short_init_frames)
        ? (size_t)total_est + 1024u : 32768u;
    size_t frame_bytes = (size_t)channels * sizeof(int16_t);
    if (cap_frames > SIZE_MAX / frame_bytes) {
        ov_clear(&vf);
        return NULL;
    }

    int16_t* pcm = (int16_t*)malloc(cap_frames * frame_bytes);
    if (!pcm) {
        ov_clear(&vf);
        return NULL;
    }

    size_t used_frames = 0;
    int bitstream = 0;
    int big_endian = (SDL_BYTEORDER == SDL_BIG_ENDIAN) ? 1 : 0;
    int err_retries = 0;

    for (;;) {
        if (orig_channels <= 2) {
            if (used_frames + 2048u > cap_frames) {
                if (cap_frames >= max_short_frames) break;
                size_t new_cap = (cap_frames <= max_short_frames / 2u) ? (cap_frames * 2u + 2048u) : max_short_frames;
                if (new_cap < used_frames + 2048u) new_cap = used_frames + 2048u;
                if (new_cap > max_short_frames) new_cap = max_short_frames;
                if (new_cap <= used_frames || new_cap > SIZE_MAX / frame_bytes) {
                    free(pcm);
                    ov_clear(&vf);
                    return NULL;
                }
                int16_t* grown = (int16_t*)realloc(pcm, new_cap * frame_bytes);
                if (!grown) {
                    free(pcm);
                    ov_clear(&vf);
                    return NULL;
                }
                pcm = grown;
                cap_frames = new_cap;
            }
            size_t avail_bytes = (cap_frames - used_frames) * frame_bytes;
            int bytes_avail = (int)(avail_bytes > 16384u ? 16384u : avail_bytes);
            long ret = ov_read(&vf, (char*)(pcm + used_frames * (size_t)channels),
                               bytes_avail, big_endian, 2, 1, &bitstream);
            if (ret == 0) break;
            if (ret < 0) {
                if (++err_retries > 8) break;
                continue;
            }
            err_retries = 0;
            used_frames += (size_t)ret / frame_bytes;
        } else {
            float** chan_ptrs = NULL;
            long ret = ov_read_float(&vf, &chan_ptrs, 2048, &bitstream);
            if (ret == 0) break;
            if (ret < 0) {
                if (++err_retries > 8) break;
                continue;
            }
            err_retries = 0;
            vorbis_info* cur_vi = ov_info(&vf, bitstream);
            int cur_ch = cur_vi ? cur_vi->channels : 0;
            if (!chan_ptrs || cur_ch <= 0) break;
            if (used_frames + (size_t)ret > cap_frames) {
                if (used_frames + (size_t)ret > max_short_frames) break;
                size_t new_cap = (cap_frames <= max_short_frames / 2u)
                    ? (cap_frames * 2u + (size_t)ret) : max_short_frames;
                if (new_cap < used_frames + (size_t)ret) new_cap = used_frames + (size_t)ret;
                if (new_cap > max_short_frames) new_cap = max_short_frames;
                if (new_cap > SIZE_MAX / frame_bytes) {
                    free(pcm);
                    ov_clear(&vf);
                    return NULL;
                }
                int16_t* grown = (int16_t*)realloc(pcm, new_cap * frame_bytes);
                if (!grown) {
                    free(pcm);
                    ov_clear(&vf);
                    return NULL;
                }
                pcm = grown;
                cap_frames = new_cap;
            }
            const float* left_p = chan_ptrs[0];
            const float* right_p = (cur_ch >= 2) ? chan_ptrs[1] : chan_ptrs[0];
            for (long i = 0; i < ret; i++) {
                pcm[(used_frames + (size_t)i) * 2 + 0] = float_to_s16(left_p[i]);
                pcm[(used_frames + (size_t)i) * 2 + 1] = float_to_s16(right_p[i]);
            }
            used_frames += (size_t)ret;
        }
    }
    ov_clear(&vf);

    if (used_frames == 0) {
        free(pcm);
        return NULL;
    }

    AudioSource* src = (AudioSource*)calloc(1, sizeof(AudioSource));
    if (!src) {
        free(pcm);
        return NULL;
    }
    src->kind = SRC_PCM16;
    src->channels = channels;
    src->orig_channels = orig_channels;
    src->sample_rate = rate;
    src->step = (double)rate / (double)AUDIO_OUT_RATE;
    src->pcm = pcm;
    src->frame_count = (int64_t)used_frames;
    return src;
}

static uint16_t rd16(const uint8_t* p) { return (uint16_t)(p[0] | (p[1] << 8)); }
static uint32_t rd32(const uint8_t* p) {
    return (uint32_t)p[0] | ((uint32_t)p[1] << 8) | ((uint32_t)p[2] << 16) | ((uint32_t)p[3] << 24);
}

static AudioSource* decode_wav_s16(const uint8_t* data, int len) {
    if (!data || len < 44) return NULL;
    if (memcmp(data, "RIFF", 4) != 0 || memcmp(data + 8, "WAVE", 4) != 0) return NULL;

    static const uint8_t ksdataformat_subtype_tail[14] = {
        0x00, 0x00, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00,
        0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71
    };

    size_t ulen = (size_t)len;
    uint32_t riff_sz = rd32(data + 4);
    size_t riff_limit = ulen;
    if (riff_sz >= 4u && (size_t)riff_sz <= ulen - 8u) {
        riff_limit = (size_t)riff_sz + 8u;
    }

    uint16_t fmt_tag = 0, channels = 0, bits = 0;
    uint32_t rate = 0;
    const uint8_t* pcm_data = NULL;
    size_t pcm_bytes = 0;
    int got_fmt = 0;

    size_t pos = 12u;
    while (pos <= riff_limit && riff_limit - pos >= 8u) {
        const uint8_t* ck = data + pos;
        uint32_t raw_ck_size = rd32(ck + 4);
        size_t body_pos = pos + 8u;
        size_t avail = riff_limit - body_pos;
        size_t ck_size = ((size_t)raw_ck_size > avail) ? avail : (size_t)raw_ck_size;

        if (memcmp(ck, "fmt ", 4) == 0 && ck_size >= 16u) {
            uint16_t tag = rd16(data + body_pos);
            channels = rd16(data + body_pos + 2);
            rate = rd32(data + body_pos + 4);
            bits = rd16(data + body_pos + 14);
            if (tag == 0xFFFEu) {
                // WAVE_FORMAT_EXTENSIBLE: inspect 16-byte SubFormat GUID at offset 24.
                if (ck_size >= 40u) {
                    const uint8_t* subfmt = data + body_pos + 24;
                    if (memcmp(subfmt + 2, ksdataformat_subtype_tail, sizeof(ksdataformat_subtype_tail)) == 0) {
                        uint16_t sub_tag = rd16(subfmt);
                        if (sub_tag == 1u || sub_tag == 3u) {
                            tag = sub_tag;
                        }
                    }
                }
            }
            fmt_tag = tag;
            got_fmt = 1;
            if (pcm_data) break;
        } else if (memcmp(ck, "data", 4) == 0) {
            pcm_data = data + body_pos;
            pcm_bytes = ck_size;
            if (got_fmt) break;
        }

        size_t pad = ck_size & 1u;
        if (ck_size > avail - pad) break;
        pos = body_pos + ck_size + pad;
    }

    if (!got_fmt || !pcm_data || pcm_bytes == 0 || (channels != 1 && channels != 2) || rate == 0) return NULL;
    if (fmt_tag != 1u && fmt_tag != 3u) return NULL;
    if (bits != 8u && bits != 16u && bits != 24u && bits != 32u) return NULL;

    size_t bytes_per_sample = (size_t)(bits / 8u);
    size_t frame_bytes = bytes_per_sample * (size_t)channels;
    if (frame_bytes == 0) return NULL;
    size_t uframes = pcm_bytes / frame_bytes;
    if (uframes == 0) return NULL;
    if (uframes > SIZE_MAX / ((size_t)channels * sizeof(int16_t))) return NULL;

    int64_t frames = (int64_t)uframes;
    int64_t total_samples = frames * (int64_t)channels;
    int16_t* dst = (int16_t*)malloc((size_t)total_samples * sizeof(int16_t));
    if (!dst) return NULL;

    if (fmt_tag == 1 && bits == 8) {
        for (int64_t i = 0; i < total_samples; i++) {
            dst[i] = (int16_t)(((int)pcm_data[i] - 128) << 8);
        }
    } else if (fmt_tag == 1 && bits == 16) {
#if SDL_BYTEORDER == SDL_LIL_ENDIAN
        memcpy(dst, pcm_data, (size_t)total_samples * sizeof(int16_t));
#else
        for (int64_t i = 0; i < total_samples; i++) {
            dst[i] = (int16_t)rd16(pcm_data + i * 2);
        }
#endif
    } else if (fmt_tag == 1 && bits == 24) {
        for (int64_t i = 0; i < total_samples; i++) {
            const uint8_t* p = pcm_data + i * 3;
            dst[i] = (int16_t)((uint16_t)p[1] | ((uint16_t)p[2] << 8));
        }
    } else if (fmt_tag == 1 && bits == 32) {
        for (int64_t i = 0; i < total_samples; i++) {
            dst[i] = (int16_t)(uint16_t)(rd32(pcm_data + i * 4) >> 16);
        }
    } else if (fmt_tag == 3 && bits == 32) {
        for (int64_t i = 0; i < total_samples; i++) {
            float f;
            memcpy(&f, pcm_data + i * 4, sizeof(float));
            dst[i] = float_to_s16(f);
        }
    } else {
        free(dst);
        return NULL;
    }

    AudioSource* src = (AudioSource*)calloc(1, sizeof(AudioSource));
    if (!src) {
        free(dst);
        return NULL;
    }
    src->kind = SRC_PCM16;
    src->channels = (int)channels;
    src->orig_channels = (int)channels;
    src->sample_rate = (int)rate;
    src->step = (double)rate / (double)AUDIO_OUT_RATE;
    src->pcm = dst;
    src->frame_count = frames;
    return src;
}

#ifdef EUSHULLY_HAVE_FFMPEG
/* ---- RIFF xWMA (WMAv1 / WMAv2 / WMAPro) parser & FFmpeg libavcodec decoder ---- */

typedef struct {
    uint16_t format_tag;      // 0x0160 (WMAv1), 0x0161 (WMAv2), 0x0162 (WMAPro)
    uint16_t channels;
    uint32_t sample_rate;
    uint32_t avg_bytes_per_sec;
    uint16_t block_align;
    uint16_t bits_per_sample;
    const uint8_t* extradata;
    uint16_t extradata_size;
    size_t   data_offset;
    size_t   data_size;
} XwmaInfo;

static int parse_xwma_header(const uint8_t* data, size_t len, XwmaInfo* out) {
    memset(out, 0, sizeof(*out));
    if (!data || len < 28) return 0;
    if (memcmp(data, "RIFF", 4) != 0) return 0;
    if (memcmp(data + 8, "XWMA", 4) != 0 && memcmp(data + 8, "WAVE", 4) != 0) return 0;

    uint32_t riff_sz = rd32(data + 4);
    size_t riff_limit = len;
    if (riff_sz >= 4 && (size_t)riff_sz <= len - 8) {
        riff_limit = (size_t)riff_sz + 8;
    }

    int got_fmt = 0;
    int got_data = 0;
    size_t pos = 12;
    while (pos + 8 <= riff_limit) {
        const uint8_t* ck = data + pos;
        uint32_t ck_size = rd32(ck + 4);
        size_t body_pos = pos + 8;
        size_t avail = riff_limit - body_pos;
        size_t bounded = ((size_t)ck_size > avail) ? avail : (size_t)ck_size;

        if (memcmp(ck, "fmt ", 4) == 0) {
            if (bounded < 16) return 0;
            out->format_tag        = rd16(data + body_pos + 0);
            out->channels          = rd16(data + body_pos + 2);
            out->sample_rate       = rd32(data + body_pos + 4);
            out->avg_bytes_per_sec = rd32(data + body_pos + 8);
            out->block_align       = rd16(data + body_pos + 12);
            out->bits_per_sample   = rd16(data + body_pos + 14);
            out->extradata         = NULL;
            out->extradata_size    = 0;
            if (bounded >= 18) {
                uint16_t cb_size = rd16(data + body_pos + 16);
                size_t extra_avail = bounded - 18;
                if ((size_t)cb_size > extra_avail) cb_size = (uint16_t)extra_avail;
                if (cb_size > 0) {
                    out->extradata = data + body_pos + 18;
                    out->extradata_size = cb_size;
                }
            }
            got_fmt = 1;
        } else if (memcmp(ck, "data", 4) == 0) {
            out->data_offset = body_pos;
            out->data_size   = (ck_size == 0) ? avail : bounded;
            got_data = 1;
            if (got_fmt) break;
        }

        size_t advance = bounded + (bounded & 1u);
        if (advance > avail) break;
        pos = body_pos + advance;
    }

    if (!got_fmt || !got_data || out->data_size == 0) return 0;
    if (out->format_tag != 0x0160 && out->format_tag != 0x0161 && out->format_tag != 0x0162) return 0;
    if (out->channels < 1 || out->channels > 8) return 0;
    if (out->sample_rate < 4000 || out->sample_rate > 192000) return 0;
    if (out->block_align <= 1) out->block_align = 2230;
    if (out->bits_per_sample == 0) out->bits_per_sample = 16;
    return 1;
}

static AVCodecContext* xwma_open_codec(const XwmaInfo* info) {
    enum AVCodecID codec_id = AV_CODEC_ID_NONE;
    if (info->format_tag == 0x0160)      codec_id = AV_CODEC_ID_WMAV1;
    else if (info->format_tag == 0x0161) codec_id = AV_CODEC_ID_WMAV2;
    else if (info->format_tag == 0x0162) codec_id = AV_CODEC_ID_WMAPRO;
    else return NULL;

    const AVCodec* codec = avcodec_find_decoder(codec_id);
    if (!codec) return NULL;

    AVCodecContext* ctx = avcodec_alloc_context3(codec);
    if (!ctx) return NULL;

#if LIBAVUTIL_VERSION_MAJOR >= 58 || (LIBAVUTIL_VERSION_MAJOR == 57 && LIBAVUTIL_VERSION_MINOR >= 24)
    av_channel_layout_default(&ctx->ch_layout, (int)info->channels);
#else
    ctx->channels = (int)info->channels;
    ctx->channel_layout = av_get_default_channel_layout((int)info->channels);
#endif
    ctx->sample_rate = (int)info->sample_rate;
    ctx->block_align = (int)info->block_align;
    ctx->bits_per_coded_sample = (int)info->bits_per_sample;
    ctx->bit_rate = (int64_t)info->avg_bytes_per_sec * 8;

    // Normalize fake xWMA bitrates written by Microsoft's xWMA encoder (mirrors FFmpeg xwma.c).
    if (codec_id == AV_CODEC_ID_WMAV2) {
        int ch = (int)info->channels;
        int sr = (int)info->sample_rate;
        int64_t br = ctx->bit_rate;
        if (ch == 1) {
            if (sr == 22050 && (br == 48000 || br == 192000))      br = 20000;
            else if (sr == 32000 && (br == 48000 || br == 192000)) br = 20000;
            else if (sr == 44100 && (br == 96000 || br == 192000)) br = 48000;
        } else if (ch == 2) {
            if (sr == 22050 && (br == 48000 || br == 192000))      br = 32000;
            else if (sr == 32000 && br == 192000)                  br = 48000;
        }
        ctx->bit_rate = br;
    }

    if (info->extradata && info->extradata_size > 0) {
        ctx->extradata = (uint8_t*)av_mallocz((size_t)info->extradata_size + AV_INPUT_BUFFER_PADDING_SIZE);
        if (!ctx->extradata) {
            avcodec_free_context(&ctx);
            return NULL;
        }
        memcpy(ctx->extradata, info->extradata, info->extradata_size);
        ctx->extradata_size = (int)info->extradata_size;
    } else if (codec_id == AV_CODEC_ID_WMAV2) {
        // Standard xWMA files omit WMAv2 extradata; synthesize FFmpeg's 6-byte xWMA extradata.
        ctx->extradata = (uint8_t*)av_mallocz(6 + AV_INPUT_BUFFER_PADDING_SIZE);
        if (!ctx->extradata) {
            avcodec_free_context(&ctx);
            return NULL;
        }
        ctx->extradata[4] = 31;
        ctx->extradata_size = 6;
    } else if (codec_id == AV_CODEC_ID_WMAPRO) {
        ctx->extradata = (uint8_t*)av_mallocz(18 + AV_INPUT_BUFFER_PADDING_SIZE);
        if (!ctx->extradata) {
            avcodec_free_context(&ctx);
            return NULL;
        }
        ctx->extradata[0]  = (uint8_t)info->bits_per_sample;
        ctx->extradata[14] = 224;
        ctx->extradata_size = 18;
    }

    if (avcodec_open2(ctx, codec, NULL) < 0) {
        avcodec_free_context(&ctx);
        return NULL;
    }
    return ctx;
}

static void xwma_frame_to_s16(const AVFrame* frame, int src_offset, int n_frames,
                              int out_ch, int16_t* dst) {
    if (n_frames <= 0) return;
#if LIBAVUTIL_VERSION_MAJOR >= 58 || (LIBAVUTIL_VERSION_MAJOR == 57 && LIBAVUTIL_VERSION_MINOR >= 24)
    int in_ch = frame->ch_layout.nb_channels;
#else
    int in_ch = frame->channels;
#endif
    if (in_ch <= 0) {
        memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
        return;
    }

    enum AVSampleFormat fmt = (enum AVSampleFormat)frame->format;
    if (fmt == AV_SAMPLE_FMT_FLTP) {
        if (!frame->extended_data || !frame->extended_data[0]) {
            memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
            return;
        }
        const float* p0 = (const float*)frame->extended_data[0] + src_offset;
        if (out_ch == 1) {
            for (int i = 0; i < n_frames; i++) {
                dst[i] = float_to_s16(p0[i]);
            }
        } else {
            const float* p1 = (in_ch >= 2 && frame->extended_data[1])
                              ? ((const float*)frame->extended_data[1] + src_offset)
                              : p0;
            for (int i = 0; i < n_frames; i++) {
                dst[i * 2 + 0] = float_to_s16(p0[i]);
                dst[i * 2 + 1] = float_to_s16(p1[i]);
            }
        }
    } else if (fmt == AV_SAMPLE_FMT_FLT) {
        if (!frame->data[0]) {
            memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
            return;
        }
        const float* p = (const float*)frame->data[0] + (size_t)src_offset * (size_t)in_ch;
        if (out_ch == 1) {
            for (int i = 0; i < n_frames; i++) {
                dst[i] = float_to_s16(p[(size_t)i * (size_t)in_ch]);
            }
        } else {
            int r_off = (in_ch >= 2) ? 1 : 0;
            for (int i = 0; i < n_frames; i++) {
                const float* f = p + (size_t)i * (size_t)in_ch;
                dst[i * 2 + 0] = float_to_s16(f[0]);
                dst[i * 2 + 1] = float_to_s16(f[r_off]);
            }
        }
    } else if (fmt == AV_SAMPLE_FMT_S16P) {
        if (!frame->extended_data || !frame->extended_data[0]) {
            memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
            return;
        }
        const int16_t* p0 = (const int16_t*)frame->extended_data[0] + src_offset;
        if (out_ch == 1) {
            memcpy(dst, p0, (size_t)n_frames * sizeof(int16_t));
        } else {
            const int16_t* p1 = (in_ch >= 2 && frame->extended_data[1])
                                ? ((const int16_t*)frame->extended_data[1] + src_offset)
                                : p0;
            for (int i = 0; i < n_frames; i++) {
                dst[i * 2 + 0] = p0[i];
                dst[i * 2 + 1] = p1[i];
            }
        }
    } else if (fmt == AV_SAMPLE_FMT_S16) {
        if (!frame->data[0]) {
            memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
            return;
        }
        const int16_t* p = (const int16_t*)frame->data[0] + (size_t)src_offset * (size_t)in_ch;
        if (in_ch == out_ch) {
            memcpy(dst, p, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
        } else if (out_ch == 1) {
            for (int i = 0; i < n_frames; i++) {
                dst[i] = p[(size_t)i * (size_t)in_ch];
            }
        } else {
            int r_off = (in_ch >= 2) ? 1 : 0;
            for (int i = 0; i < n_frames; i++) {
                const int16_t* s = p + (size_t)i * (size_t)in_ch;
                dst[i * 2 + 0] = s[0];
                dst[i * 2 + 1] = s[r_off];
            }
        }
    } else {
        memset(dst, 0, (size_t)n_frames * (size_t)out_ch * sizeof(int16_t));
    }
}

static AudioSource* open_xwma_stream(const uint8_t* data, int len) {
    XwmaInfo info;
    if (!parse_xwma_header(data, (size_t)len, &info)) return NULL;

    AVCodecContext* ctx = xwma_open_codec(&info);
    if (!ctx) return NULL;

    AudioSource* src = (AudioSource*)calloc(1, sizeof(AudioSource));
    if (!src) {
        avcodec_free_context(&ctx);
        return NULL;
    }

    src->avctx = ctx;
    src->avpkt = av_packet_alloc();
    src->avframe = av_frame_alloc();
    src->xwma_pkt_buf = av_buffer_allocz((size_t)info.block_align + AV_INPUT_BUFFER_PADDING_SIZE);
    src->mem.data = (uint8_t*)malloc(info.data_size);
    if (!src->avpkt || !src->avframe || !src->xwma_pkt_buf || !src->mem.data) {
        destroy_audio_source(src);
        return NULL;
    }

    memcpy(src->mem.data, data + info.data_offset, info.data_size);
    src->mem.size = info.data_size;
    src->mem.pos = 0;

    src->kind = SRC_XWMA_STREAM;
    src->orig_channels = (int)info.channels;
    src->channels = (info.channels > 2) ? 2 : (int)info.channels;
    src->sample_rate = (int)info.sample_rate;
    src->step = (double)info.sample_rate / (double)AUDIO_OUT_RATE;
    src->xwma_pos = 0;
    src->xwma_block_align = (int)info.block_align;
    src->xwma_frame_pos = 0;
    src->xwma_draining = 0;
    return src;
}

static int xwma_append_frame(const AVFrame* frame, int out_ch,
                             int16_t** pcm_ptr, size_t* used_ptr, size_t* cap_ptr) {
    if (frame->nb_samples <= 0) return 1;
    size_t add = (size_t)frame->nb_samples;
    size_t frame_bytes = (size_t)out_ch * sizeof(int16_t);
    if (add > SIZE_MAX - *used_ptr) return 0;
    if (*used_ptr + add > *cap_ptr) {
        size_t max_frames = SIZE_MAX / frame_bytes;
        if (*used_ptr + add > max_frames) return 0;
        size_t new_cap = (*cap_ptr <= (max_frames - add) / 2u) ? (*cap_ptr * 2u + add) : (*used_ptr + add);
        int16_t* grown = (int16_t*)realloc(*pcm_ptr, new_cap * frame_bytes);
        if (!grown) return 0;
        *pcm_ptr = grown;
        *cap_ptr = new_cap;
    }
    xwma_frame_to_s16(frame, 0, frame->nb_samples, out_ch, *pcm_ptr + (*used_ptr) * (size_t)out_ch);
    *used_ptr += add;
    return 1;
}

static AudioSource* decode_xwma_short(const uint8_t* data, int len) {
    XwmaInfo info;
    if (!parse_xwma_header(data, (size_t)len, &info)) return NULL;

    AVCodecContext* ctx = xwma_open_codec(&info);
    if (!ctx) return NULL;

    AVPacket* pkt = av_packet_alloc();
    AVFrame* frame = av_frame_alloc();
    AVBufferRef* pkt_buf = av_buffer_allocz((size_t)info.block_align + AV_INPUT_BUFFER_PADDING_SIZE);
    if (!pkt || !frame || !pkt_buf) {
        av_buffer_unref(&pkt_buf);
        av_frame_free(&frame);
        av_packet_free(&pkt);
        avcodec_free_context(&ctx);
        return NULL;
    }

    int orig_channels = (int)info.channels;
    int out_ch = (orig_channels > 2) ? 2 : orig_channels;
    size_t cap_frames = 32768;
    if (info.avg_bytes_per_sec > 0) {
        double est_sec = (double)info.data_size / (double)info.avg_bytes_per_sec;
        double est_frames = (est_sec + 0.5) * (double)info.sample_rate;
        if (est_frames > 4096.0 && est_frames < 480000.0) {
            cap_frames = (size_t)est_frames + 2048;
        }
    }

    int16_t* pcm = (int16_t*)malloc(cap_frames * (size_t)out_ch * sizeof(int16_t));
    if (!pcm) {
        av_buffer_unref(&pkt_buf);
        av_frame_free(&frame);
        av_packet_free(&pkt);
        avcodec_free_context(&ctx);
        return NULL;
    }

    size_t used_frames = 0;
    const uint8_t* raw = data + info.data_offset;
    size_t pos = 0;
    int err_retries = 0;
    int eagain_retries = 0;
    int oom = 0;

    while (pos < info.data_size && !oom) {
        size_t left = info.data_size - pos;
        size_t pkt_sz = (size_t)info.block_align;
        if (pkt_sz > left) pkt_sz = left;

        int sr;
        if (pkt_sz <= (size_t)info.block_align && av_buffer_is_writable(pkt_buf)) {
            memcpy(pkt_buf->data, raw + pos, pkt_sz);
            memset(pkt_buf->data + pkt_sz, 0, AV_INPUT_BUFFER_PADDING_SIZE);
            pkt->buf = pkt_buf;
            pkt->data = pkt_buf->data;
            pkt->size = (int)pkt_sz;
            sr = avcodec_send_packet(ctx, pkt);
            pkt->buf = NULL;
            pkt->data = NULL;
            pkt->size = 0;
        } else {
            av_packet_unref(pkt);
            if (av_new_packet(pkt, (int)pkt_sz) < 0) {
                oom = 1;
                break;
            }
            memcpy(pkt->data, raw + pos, pkt_sz);
            sr = avcodec_send_packet(ctx, pkt);
            av_packet_unref(pkt);
        }

        if (sr == AVERROR(EAGAIN)) {
            // Drain pending output frames, then retry this packet without advancing pos.
            int drained = 0;
            while (avcodec_receive_frame(ctx, frame) == 0) {
                drained = 1;
                if (!xwma_append_frame(frame, out_ch, &pcm, &used_frames, &cap_frames)) {
                    oom = 1;
                    av_frame_unref(frame);
                    break;
                }
                av_frame_unref(frame);
            }
            if (drained) {
                eagain_retries = 0;
            } else if (++eagain_retries > 8) {
                break;
            }
            continue;
        }
        eagain_retries = 0;

        pos += pkt_sz;
        if (sr < 0) {
            if (pos >= info.data_size) break; // Trailing partial block; proceed to flush.
            if (++err_retries > 8) break;
            continue;
        }
        err_retries = 0;

        while (avcodec_receive_frame(ctx, frame) == 0) {
            if (!xwma_append_frame(frame, out_ch, &pcm, &used_frames, &cap_frames)) {
                oom = 1;
                av_frame_unref(frame);
                break;
            }
            av_frame_unref(frame);
        }
    }

    if (!oom) {
        if (avcodec_send_packet(ctx, NULL) == 0) {
            while (avcodec_receive_frame(ctx, frame) == 0) {
                if (!xwma_append_frame(frame, out_ch, &pcm, &used_frames, &cap_frames)) {
                    oom = 1;
                    av_frame_unref(frame);
                    break;
                }
                av_frame_unref(frame);
            }
        }
    }

    av_frame_free(&frame);
    av_packet_free(&pkt);
    avcodec_free_context(&ctx);
    av_buffer_unref(&pkt_buf);

    if (oom || used_frames == 0) {
        free(pcm);
        return NULL;
    }

    AudioSource* src = (AudioSource*)calloc(1, sizeof(AudioSource));
    if (!src) {
        free(pcm);
        return NULL;
    }
    src->kind = SRC_PCM16;
    src->channels = out_ch;
    src->orig_channels = orig_channels;
    src->sample_rate = (int)info.sample_rate;
    src->step = (double)info.sample_rate / (double)AUDIO_OUT_RATE;
    src->pcm = pcm;
    src->frame_count = (int64_t)used_frames;
    return src;
}

static double rewind_buf_pos(double current_pos, int preserve_frac) {
    if (!preserve_frac) return 0.0;
    double frac = fmod(current_pos, 1.0);
    if (!isfinite(frac) || frac < 0.0) frac = 0.0;
    return frac;
}

static void xwma_stream_rewind(AudioSource* src, int preserve_frac) {
    src->buf_frames = 0;
    src->buf_pos = rewind_buf_pos(src->buf_pos, preserve_frac);
    src->eof = 0;
    src->needs_rewind = 0;
    src->xwma_pos = 0;
    src->xwma_frame_pos = 0;
    src->xwma_draining = 0;
    if (src->avframe) av_frame_unref(src->avframe);
    if (src->avpkt) av_packet_unref(src->avpkt);
    if (src->avctx) avcodec_flush_buffers(src->avctx);
}

static void xwma_stream_refill(AudioSource* src) {
    int err_retries = 0;
    int eagain_retries = 0;

    while (src->buf_frames < STREAM_TARGET_FILL && !src->eof) {
        int space = STREAM_CHUNK_FRAMES - src->buf_frames;
        if (space <= 0) break;

        // 1. Drain any remaining samples from the currently held decoded AVFrame.
        if (src->xwma_frame_pos < src->avframe->nb_samples) {
            int avail = src->avframe->nb_samples - src->xwma_frame_pos;
            int take = (avail < space) ? avail : space;
            xwma_frame_to_s16(src->avframe, src->xwma_frame_pos, take, src->channels,
                              src->buf + src->buf_frames * src->channels);
            src->xwma_frame_pos += take;
            src->buf_frames += take;
            src->stream_consumed = 1;
            if (src->xwma_frame_pos >= src->avframe->nb_samples) {
                av_frame_unref(src->avframe);
                src->xwma_frame_pos = 0;
            }
            continue;
        }

        // 2. Pull the next decoded frame from libavcodec.
        int r = avcodec_receive_frame(src->avctx, src->avframe);
        if (r == 0) {
            eagain_retries = 0;
            src->xwma_frame_pos = 0;
            if (src->avframe->nb_samples <= 0) {
                av_frame_unref(src->avframe);
            }
            continue;
        }
        if (r == AVERROR_EOF) {
            src->eof = 1;
            break;
        }
        if (r != AVERROR(EAGAIN)) {
            if (src->xwma_draining || ++err_retries > 8) {
                src->eof = 1;
                break;
            }
            continue;
        }

        // 3. Decoder needs input: feed the next block_align-sized xWMA packet, or flush at EOF.
        if (src->xwma_draining) {
            src->eof = 1;
            break;
        }

        if (src->xwma_pos >= src->mem.size) {
            if (avcodec_send_packet(src->avctx, NULL) < 0) {
                src->eof = 1;
                break;
            }
            src->xwma_draining = 1;
            continue;
        }

        size_t left = src->mem.size - src->xwma_pos;
        size_t pkt_sz = (size_t)src->xwma_block_align;
        if (pkt_sz > left) pkt_sz = left;

        int sr;
        if (src->xwma_pkt_buf && pkt_sz <= (size_t)src->xwma_block_align
            && av_buffer_is_writable(src->xwma_pkt_buf)) {
            memcpy(src->xwma_pkt_buf->data, src->mem.data + src->xwma_pos, pkt_sz);
            memset(src->xwma_pkt_buf->data + pkt_sz, 0, AV_INPUT_BUFFER_PADDING_SIZE);
            src->avpkt->buf = src->xwma_pkt_buf;
            src->avpkt->data = src->xwma_pkt_buf->data;
            src->avpkt->size = (int)pkt_sz;
            sr = avcodec_send_packet(src->avctx, src->avpkt);
            src->avpkt->buf = NULL;
            src->avpkt->data = NULL;
            src->avpkt->size = 0;
        } else {
            av_packet_unref(src->avpkt);
            if (av_new_packet(src->avpkt, (int)pkt_sz) < 0) {
                src->eof = 1;
                break;
            }
            memcpy(src->avpkt->data, src->mem.data + src->xwma_pos, pkt_sz);
            sr = avcodec_send_packet(src->avctx, src->avpkt);
            av_packet_unref(src->avpkt);
        }

        if (sr == AVERROR(EAGAIN)) {
            if (++eagain_retries > 8) {
                src->eof = 1;
                break;
            }
            continue;
        }
        eagain_retries = 0;
        src->xwma_pos += pkt_sz;
        if (sr < 0) {
            if (src->xwma_pos >= src->mem.size) {
                // Trailing partial block rejected by wmadec; flush decoder to drain final frame.
                if (avcodec_send_packet(src->avctx, NULL) < 0) {
                    src->eof = 1;
                    break;
                }
                src->xwma_draining = 1;
            } else if (++err_retries > 8) {
                src->eof = 1;
                break;
            }
        } else {
            err_retries = 0;
            src->stream_consumed = 1;
        }
    }
}
#endif /* EUSHULLY_HAVE_FFMPEG */

static int stream_is_open(const AudioSource* src) {
    if (src->kind == SRC_OGG_STREAM) return src->vf_open;
#ifdef EUSHULLY_HAVE_FFMPEG
    if (src->kind == SRC_XWMA_STREAM) return src->avctx && src->avpkt && src->avframe && src->mem.data;
#endif
    return 0;
}

#ifndef EUSHULLY_HAVE_FFMPEG
static double rewind_buf_pos(double current_pos, int preserve_frac) {
    if (!preserve_frac) return 0.0;
    double frac = fmod(current_pos, 1.0);
    if (!isfinite(frac) || frac < 0.0) frac = 0.0;
    return frac;
}
#endif

static void stream_rewind(AudioSource* src, int preserve_frac) {
#ifdef EUSHULLY_HAVE_FFMPEG
    if (src->kind == SRC_XWMA_STREAM) {
        xwma_stream_rewind(src, preserve_frac);
        return;
    }
#endif
    src->buf_frames = 0;
    src->buf_pos = rewind_buf_pos(src->buf_pos, preserve_frac);
    src->eof = 0;
    src->needs_rewind = 0;
    if (ov_pcm_seek(&src->vf, 0) != 0) {
        ov_raw_seek(&src->vf, 0);
    }
}

static void stream_refill(AudioSource* src) {
    int idx = (int)src->buf_pos;
    if (idx < 0) idx = 0;
    if (idx > src->buf_frames) idx = src->buf_frames;

    int keep = src->buf_frames - idx;
    if (keep > 0 && idx > 0) {
        memmove(src->buf, src->buf + idx * src->channels,
                (size_t)keep * (size_t)src->channels * sizeof(int16_t));
    }
    src->buf_pos -= (double)idx;
    src->buf_frames = keep;

#ifdef EUSHULLY_HAVE_FFMPEG
    if (src->kind == SRC_XWMA_STREAM) {
        xwma_stream_refill(src);
        return;
    }
#endif

    int bitstream = 0;
    int big_endian = (SDL_BYTEORDER == SDL_BIG_ENDIAN) ? 1 : 0;
    int err_retries = 0;

    while (src->buf_frames < STREAM_TARGET_FILL && !src->eof) {
        int space = STREAM_CHUNK_FRAMES - src->buf_frames;
        if (space <= 0) break;

        if (src->orig_channels <= 2) {
            int bytes_want = space * src->channels * (int)sizeof(int16_t);
            long ret = ov_read(&src->vf,
                               (char*)(src->buf + src->buf_frames * src->channels),
                               bytes_want, big_endian, 2, 1, &bitstream);
            if (ret == 0) {
                src->eof = 1;
                break;
            }
            if (ret < 0) {
                if (++err_retries > 8) {
                    src->eof = 1;
                    break;
                }
                continue;
            }
            err_retries = 0;
            src->stream_consumed = 1;
            src->buf_frames += (int)(ret / (long)(src->channels * (int)sizeof(int16_t)));
        } else {
            float** chan_ptrs = NULL;
            long ret = ov_read_float(&src->vf, &chan_ptrs, space, &bitstream);
            if (ret == 0) {
                src->eof = 1;
                break;
            }
            if (ret < 0) {
                if (++err_retries > 8) {
                    src->eof = 1;
                    break;
                }
                continue;
            }
            err_retries = 0;
            vorbis_info* cur_vi = ov_info(&src->vf, bitstream);
            int cur_ch = cur_vi ? cur_vi->channels : 0;
            if (!chan_ptrs || cur_ch <= 0) {
                src->eof = 1;
                break;
            }
            src->stream_consumed = 1;
            const float* left_p = chan_ptrs[0];
            const float* right_p = (cur_ch >= 2) ? chan_ptrs[1] : chan_ptrs[0];
            for (long i = 0; i < ret; i++) {
                int dst_f = src->buf_frames + (int)i;
                src->buf[dst_f * 2 + 0] = float_to_s16(left_p[i]);
                src->buf[dst_f * 2 + 1] = float_to_s16(right_p[i]);
            }
            src->buf_frames += (int)ret;
        }
    }
}

static void mix_pcm16_channel(AudioChannel* c, int ch_idx, float* mix, int frames, float gain) {
    AudioSource* src = c->source;
    const int64_t total = src->frame_count;
    if (!src->pcm || total <= 0) {
        int finished_id = c->play_id;
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(ch_idx, finished_id);
        return;
    }

    const int channels = src->channels;
    const double step = src->step;
    const float scale = gain * (1.0f / 32768.0f);
    const int audible = (gain > 0.00001f);

    if (!audible) {
        double end_pos = c->pos + step * (double)frames;
        if (end_pos >= (double)total) {
            if (c->loop) {
                c->pos = fmod(end_pos, (double)total);
                if (c->pos < 0.0) c->pos = 0.0;
            } else {
                int finished_id = c->play_id;
                c->playing = 0;
                c->play_id = 0;
                push_ended_locked(ch_idx, finished_id);
            }
        } else {
            c->pos = end_pos;
        }
        return;
    }

    const int16_t* pcm = src->pcm;
    const int native_rate = (src->sample_rate == AUDIO_OUT_RATE);
    double pos = c->pos;
    int written = 0;

    while (written < frames) {
        if (pos >= (double)total) {
            if (c->loop) {
                pos = fmod(pos, (double)total);
                if (pos < 0.0) pos = 0.0;
            } else {
                int finished_id = c->play_id;
                c->playing = 0;
                c->play_id = 0;
                push_ended_locked(ch_idx, finished_id);
                break;
            }
        }

        if (native_rate && pos == (double)(int64_t)pos) {
            int64_t idx = (int64_t)pos;
            int run = frames - written;
            int64_t avail = total - idx;
            if ((int64_t)run > avail) run = (int)avail;
            float* m = mix + written * 2;
            if (channels == 1) {
                const int16_t* p = pcm + idx;
                for (int i = 0; i < run; i++) {
                    float s = (float)p[i] * scale;
                    m[i * 2 + 0] += s;
                    m[i * 2 + 1] += s;
                }
            } else {
                const int16_t* p = pcm + idx * 2;
                for (int i = 0; i < run; i++) {
                    m[i * 2 + 0] += (float)p[i * 2 + 0] * scale;
                    m[i * 2 + 1] += (float)p[i * 2 + 1] * scale;
                }
            }
            pos += (double)run;
            written += run;
            continue;
        }

        if (total > 1 && pos < (double)(total - 1) - 1e-6 && step > 0.0) {
            double limit = (double)(total - 1) - 1e-6;
            double safe_steps = floor((limit - pos) / step);
            int run = frames - written;
            if ((double)run > safe_steps) run = (int)safe_steps;
            while (run > 0 && (pos + step * (double)(run - 1)) >= limit) {
                run--;
            }
            if (run > 0) {
                float* m = mix + written * 2;
                if (channels == 1) {
                    for (int i = 0; i < run; i++) {
                        int64_t idx0 = (int64_t)pos;
                        float frac = (float)(pos - (double)idx0);
                        float l0 = (float)pcm[idx0];
                        float l1 = (float)pcm[idx0 + 1];
                        float s = (l0 + (l1 - l0) * frac) * scale;
                        m[i * 2 + 0] += s;
                        m[i * 2 + 1] += s;
                        pos += step;
                    }
                } else {
                    for (int i = 0; i < run; i++) {
                        int64_t idx0 = (int64_t)pos;
                        float frac = (float)(pos - (double)idx0);
                        const int16_t* s0 = pcm + idx0 * 2;
                        float l0 = (float)s0[0];
                        float r0 = (float)s0[1];
                        float l1 = (float)s0[2];
                        float r1 = (float)s0[3];
                        m[i * 2 + 0] += (l0 + (l1 - l0) * frac) * scale;
                        m[i * 2 + 1] += (r0 + (r1 - r0) * frac) * scale;
                        pos += step;
                    }
                }
                written += run;
                continue;
            }
        }

        // Boundary sample (near total - 1 / loop wrap)
        int64_t idx0 = (int64_t)pos;
        if (idx0 >= total) idx0 = total - 1;
        int64_t idx1 = (idx0 + 1 < total) ? (idx0 + 1) : (c->loop ? 0 : idx0);
        float frac = (float)(pos - (double)idx0);

        float l0, r0, l1, r1;
        if (channels == 1) {
            l0 = r0 = (float)pcm[idx0];
            l1 = r1 = (float)pcm[idx1];
        } else {
            l0 = (float)pcm[idx0 * 2 + 0];
            r0 = (float)pcm[idx0 * 2 + 1];
            l1 = (float)pcm[idx1 * 2 + 0];
            r1 = (float)pcm[idx1 * 2 + 1];
        }
        mix[written * 2 + 0] += (l0 + (l1 - l0) * frac) * scale;
        mix[written * 2 + 1] += (r0 + (r1 - r0) * frac) * scale;
        pos += step;
        written++;
    }

    c->pos = pos;
}

static void mix_stream_channel(AudioChannel* c, int ch_idx, float* mix, int frames, float gain) {
    AudioSource* src = c->source;
    if (!stream_is_open(src)) {
        int finished_id = c->play_id;
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(ch_idx, finished_id);
        return;
    }

    if (src->needs_rewind) {
        stream_rewind(src, 0);
    }
    src->stream_consumed = 1;

    const int channels = src->channels;
    const double step = src->step;
    const float scale = gain * (1.0f / 32768.0f);
    const int audible = (gain > 0.00001f);
    const int native_rate = (src->sample_rate == AUDIO_OUT_RATE);

    int written = 0;
    int loop_retries = 0;

    while (written < frames) {
        int idx = (int)src->buf_pos;
        if (idx + 1 >= src->buf_frames && !src->eof) {
            stream_refill(src);
            idx = (int)src->buf_pos;
        }

        if (idx >= src->buf_frames) {
            if (c->loop) {
                if (++loop_retries > 2) {
                    int finished_id = c->play_id;
                    c->playing = 0;
                    c->play_id = 0;
                    push_ended_locked(ch_idx, finished_id);
                    break;
                }
                stream_rewind(src, 1);
                continue;
            } else {
                int finished_id = c->play_id;
                c->playing = 0;
                c->play_id = 0;
                push_ended_locked(ch_idx, finished_id);
                break;
            }
        }

        loop_retries = 0;

        if (src->buf_frames > 1 && src->buf_pos < (double)(src->buf_frames - 1) - 1e-6 && step > 0.0) {
            double limit = (double)(src->buf_frames - 1) - 1e-6;
            double safe_steps = floor((limit - src->buf_pos) / step);
            int run = frames - written;
            if ((double)run > safe_steps) run = (int)safe_steps;
            while (run > 0 && (src->buf_pos + step * (double)(run - 1)) >= limit) {
                run--;
            }
            if (run > 0) {
                if (!audible) {
                    src->buf_pos += step * (double)run;
                    written += run;
                    continue;
                }
                float* m = mix + written * 2;
                const int16_t* buf = src->buf;
                if (native_rate && src->buf_pos == (double)idx) {
                    if (channels == 1) {
                        const int16_t* p = buf + idx;
                        for (int i = 0; i < run; i++) {
                            float s = (float)p[i] * scale;
                            m[i * 2 + 0] += s;
                            m[i * 2 + 1] += s;
                        }
                    } else {
                        const int16_t* p = buf + idx * 2;
                        for (int i = 0; i < run; i++) {
                            m[i * 2 + 0] += (float)p[i * 2 + 0] * scale;
                            m[i * 2 + 1] += (float)p[i * 2 + 1] * scale;
                        }
                    }
                    src->buf_pos += (double)run;
                    written += run;
                    continue;
                }
                double pos = src->buf_pos;
                if (channels == 1) {
                    for (int i = 0; i < run; i++) {
                        int i0 = (int)pos;
                        float frac = (float)(pos - (double)i0);
                        float l0 = (float)buf[i0];
                        float l1 = (float)buf[i0 + 1];
                        float s = (l0 + (l1 - l0) * frac) * scale;
                        m[i * 2 + 0] += s;
                        m[i * 2 + 1] += s;
                        pos += step;
                    }
                } else {
                    for (int i = 0; i < run; i++) {
                        int i0 = (int)pos;
                        float frac = (float)(pos - (double)i0);
                        const int16_t* s0 = buf + i0 * 2;
                        float l0 = (float)s0[0];
                        float r0 = (float)s0[1];
                        float l1 = (float)s0[2];
                        float r1 = (float)s0[3];
                        m[i * 2 + 0] += (l0 + (l1 - l0) * frac) * scale;
                        m[i * 2 + 1] += (r0 + (r1 - r0) * frac) * scale;
                        pos += step;
                    }
                }
                src->buf_pos = pos;
                written += run;
                continue;
            }
        }

        if (audible) {
            int idx1 = (idx + 1 < src->buf_frames) ? (idx + 1) : idx;
            float frac = (float)(src->buf_pos - (double)idx);

            float l0, r0, l1, r1;
            if (channels == 1) {
                l0 = r0 = (float)src->buf[idx];
                l1 = r1 = (float)src->buf[idx1];
            } else {
                l0 = (float)src->buf[idx * 2 + 0];
                r0 = (float)src->buf[idx * 2 + 1];
                l1 = (float)src->buf[idx1 * 2 + 0];
                r1 = (float)src->buf[idx1 * 2 + 1];
            }
            mix[written * 2 + 0] += (l0 + (l1 - l0) * frac) * scale;
            mix[written * 2 + 1] += (r0 + (r1 - r0) * frac) * scale;
        }
        src->buf_pos += step;
        written++;
    }
}

static void audio_callback(void* userdata, Uint8* stream, int len) {
    (void)userdata;
    int16_t* out16 = (int16_t*)stream;
    int total_frames = len / (int)(sizeof(int16_t) * 2);
    if (!g_mtx || total_frames <= 0 || __atomic_load_n(&g_audio_global_paused, __ATOMIC_ACQUIRE)) {
        memset(stream, 0, (size_t)len);
        return;
    }

    SDL_LockMutex(g_mtx);

    int active_ch[AUDIO_MAX_CHANNELS];
    int active_cnt = 0;
    for (int ch = 0; ch < AUDIO_MAX_CHANNELS; ch++) {
        AudioChannel* c = &g_ch[ch];
        if (c->playing && !c->paused && c->source) {
            active_ch[active_cnt++] = ch;
        }
    }

#ifndef __SWITCH__
    if (active_cnt == 0 && !g_movies) {
#else
    if (active_cnt == 0) {
#endif
        SDL_UnlockMutex(g_mtx);
        memset(stream, 0, (size_t)len);
        return;
    }

    float master_gain = g_bus_muted[0] ? 0.0f : (g_bus_gain[0] * user_bus_gain(0));
    float mix[AUDIO_CALLBACK_FRAMES * 2];
    int offset = 0;
    while (offset < total_frames) {
        int slice = total_frames - offset;
        if (slice > AUDIO_CALLBACK_FRAMES) slice = AUDIO_CALLBACK_FRAMES;

        memset(mix, 0, (size_t)slice * 2 * sizeof(float));
#ifndef __SWITCH__
        mix_movies(mix, slice, master_gain);
#endif

        for (int k = 0; k < active_cnt; k++) {
            int ch = active_ch[k];
            AudioChannel* c = &g_ch[ch];
            if (!c->playing || c->paused || !c->source) continue;

            int b = (c->bus >= 0 && c->bus < AUDIO_MAX_BUSES) ? c->bus : 0;
            float bus_user = (b == 0) ? 1.0f : user_bus_gain(b);
            float gain = master_gain * (g_bus_muted[b] ? 0.0f : (g_bus_gain[b] * bus_user)) * c->gain;

            if (c->source->kind != SRC_PCM16) {
                mix_stream_channel(c, ch, mix, slice, gain);
            } else {
                mix_pcm16_channel(c, ch, mix, slice, gain);
            }
        }

        int16_t* dst = out16 + offset * 2;
        int samples = slice * 2;
        for (int i = 0; i < samples; i++) {
            dst[i] = float_to_s16(mix[i]);
        }
        offset += slice;
    }

    SDL_UnlockMutex(g_mtx);

    int written_bytes = total_frames * (int)(sizeof(int16_t) * 2);
    if (written_bytes < len) {
        memset(stream + written_bytes, 0, (size_t)(len - written_bytes));
    }
}

#ifdef __SWITCH__
static Result switch_submit_audio(AudioOutBuffer *buffer) {
    armDCacheFlush(buffer->buffer, buffer->data_size);
    return audoutAppendAudioOutBuffer(buffer);
}

static int switch_restart_audio_out(void) {
    audoutStopAudioOut();
    for (int i = 0; i < SWITCH_AUDIO_BUFFERS; i++) {
        memset(g_audio_samples[i], 0, SWITCH_AUDIO_PAGE_BYTES);
        g_audio_buffers[i] = (AudioOutBuffer){
            .buffer = g_audio_samples[i],
            .buffer_size = SWITCH_AUDIO_PAGE_BYTES,
            .data_size = SWITCH_AUDIO_BYTES,
        };
        if (R_FAILED(switch_submit_audio(&g_audio_buffers[i])))
            return 0;
    }
    return R_SUCCEEDED(audoutStartAudioOut());
}

static int switch_audio_worker(void *userdata) {
    (void)userdata;
    // Pin audio worker to Core 2 so it never preempts Main (Core 0) or ome-engine (Core 1).
    (void)svcSetThreadCoreMask(CUR_THREAD_HANDLE, 2, 1u << 2);
    (void)svcSetThreadPriority(CUR_THREAD_HANDLE, 0x24);

    enum { MAX_CONSECUTIVE_FAILURES = 25 };
    int consecutive_failures = 0;
    int restarted_once = 0;

    while (SDL_AtomicGet(&g_audio_running)) {
        AudioOutBuffer *released = NULL;
        u32 count = 0;
        // Event-driven wait (50 ms timeout so shutdown exits cleanly) instead of 250 Hz SDL_Delay(4) polling.
        Result rc = audoutWaitPlayFinish(&released, &count, 50000000ULL);
        if (R_FAILED(rc)) {
            if (R_VALUE(rc) == KERNELRESULT(TimedOut)) {
                consecutive_failures = 0;
                continue;
            }
            consecutive_failures++;
            if (consecutive_failures == 1 || consecutive_failures >= MAX_CONSECUTIVE_FAILURES) {
                SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO,
                            "audoutWaitPlayFinish failed (%d/%d): 0x%x",
                            consecutive_failures, MAX_CONSECUTIVE_FAILURES, rc);
            }
            if (consecutive_failures >= MAX_CONSECUTIVE_FAILURES) {
                if (!restarted_once) {
                    restarted_once = 1;
                    consecutive_failures = 0;
                    if (switch_restart_audio_out()) {
                        SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "Switch audout restarted after wait failure");
                        continue;
                    }
                    SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "Switch audout restart failed");
                }
                break;
            }
            SDL_Delay(20);
            continue;
        }
        if (!count || !released) {
            consecutive_failures = 0;
            continue;
        }
        if (__atomic_load_n(&g_audio_global_paused, __ATOMIC_ACQUIRE)) {
            memset(released->buffer, 0, SWITCH_AUDIO_BYTES);
        } else {
            audio_callback(NULL, released->buffer, SWITCH_AUDIO_BYTES);
        }
        while (SDL_AtomicGet(&g_audio_running)) {
            rc = switch_submit_audio(released);
            if (R_SUCCEEDED(rc)) {
                consecutive_failures = 0;
                restarted_once = 0;
                break;
            }
            consecutive_failures++;
            if (consecutive_failures == 1 || consecutive_failures >= MAX_CONSECUTIVE_FAILURES) {
                SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO,
                            "audoutAppendAudioOutBuffer failed (%d/%d): 0x%x",
                            consecutive_failures, MAX_CONSECUTIVE_FAILURES, rc);
            }
            if (consecutive_failures >= MAX_CONSECUTIVE_FAILURES) {
                if (!restarted_once) {
                    restarted_once = 1;
                    consecutive_failures = 0;
                    if (switch_restart_audio_out()) {
                        SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "Switch audout restarted after append failure");
                        break;
                    }
                    SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "Switch audout restart failed");
                }
                SDL_AtomicSet(&g_audio_running, 0);
                break;
            }
            SDL_Delay(20);
        }
    }
    SDL_AtomicSet(&g_audio_running, 0);
    return 0;
}

static void switch_open_audio(void) {
    if (R_FAILED(audoutInitialize()))
        return;

    for (int i = 0; i < SWITCH_AUDIO_BUFFERS; i++) {
        memset(g_audio_samples[i], 0, SWITCH_AUDIO_PAGE_BYTES);
        g_audio_buffers[i] = (AudioOutBuffer){
            .buffer = g_audio_samples[i],
            .buffer_size = SWITCH_AUDIO_PAGE_BYTES,
            .data_size = SWITCH_AUDIO_BYTES,
        };
        if (R_FAILED(switch_submit_audio(&g_audio_buffers[i])))
            goto fail;
    }
    if (R_FAILED(audoutStartAudioOut()))
        goto fail;

    SDL_AtomicSet(&g_audio_running, 1);
    g_audio_thread = SDL_CreateThread(switch_audio_worker, "eushully-audio", NULL);
    if (g_audio_thread)
        return;
    SDL_AtomicSet(&g_audio_running, 0);
    audoutStopAudioOut();
fail:
    audoutExit();
    SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "Could not start Switch audio (running silent)");
}
#endif

int eushully_audio_init(void) {
    if (!g_mtx) {
        g_mtx = SDL_CreateMutex();
        if (!g_mtx) return -1;
    }
    SDL_LockMutex(g_mtx);
    if (g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    memset(g_ch, 0, sizeof(g_ch));
    for (int i = 0; i < AUDIO_MAX_BUSES; i++) {
        g_bus_gain[i] = 1.0f;
        g_bus_muted[i] = 0;
    }
    __atomic_store_n(&g_ended_head, 0, __ATOMIC_RELEASE);
    __atomic_store_n(&g_ended_tail, 0, __ATOMIC_RELEASE);
    __atomic_store_n(&g_audio_global_paused, 0, __ATOMIC_RELEASE);
    __atomic_store_n(&g_audio_active, 1, __ATOMIC_RELEASE);
    SDL_UnlockMutex(g_mtx);

#ifdef __SWITCH__
    // Poll released buffers so shutdown never waits on SDL's Switch renderer.
    switch_open_audio();
#else
    SDL_AudioSpec want;
    SDL_zero(want);
    want.freq = AUDIO_OUT_RATE;
    want.format = AUDIO_S16SYS;
    want.channels = 2;
    want.samples = AUDIO_CALLBACK_FRAMES;
    want.callback = audio_callback;

    g_dev = SDL_OpenAudioDevice(NULL, 0, &want, NULL, 0);
    if (g_dev == 0) {
        SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "[audio] SDL_OpenAudioDevice failed (running silent): %s", SDL_GetError());
        return 0;
    }
    SDL_PauseAudioDevice(g_dev, 0);
#endif
    return 0;
}

void eushully_audio_shutdown(void) {
#ifdef __SWITCH__
    if (g_audio_thread) {
        SDL_AtomicSet(&g_audio_running, 0);
        SDL_WaitThread(g_audio_thread, NULL);
        g_audio_thread = NULL;
        audoutStopAudioOut();
        audoutExit();
    }
#else
    if (g_dev != 0) {
        SDL_CloseAudioDevice(g_dev);
        g_dev = 0;
    }
#endif
    if (g_mtx) {
        AudioSource* to_free[AUDIO_MAX_CHANNELS];
        SDL_LockMutex(g_mtx);
        __atomic_store_n(&g_audio_active, 0, __ATOMIC_RELEASE);
#ifndef __SWITCH__
        while (g_movies) {
            MovieStream* next = g_movies->next;
            free(g_movies);
            g_movies = next;
        }
#endif
        for (int i = 0; i < AUDIO_MAX_CHANNELS; i++) {
            to_free[i] = g_ch[i].source;
            g_ch[i].source = NULL;
            g_ch[i].playing = 0;
        }
        __atomic_store_n(&g_ended_head, 0, __ATOMIC_RELEASE);
        __atomic_store_n(&g_ended_tail, 0, __ATOMIC_RELEASE);
        SDL_UnlockMutex(g_mtx);
        for (int i = 0; i < AUDIO_MAX_CHANNELS; i++) {
            destroy_audio_source(to_free[i]);
        }
        // Keep g_mtx allocated for process lifetime so a lingering engine thread after
        // ome_destroy()'s 5s timeout never locks a destroyed mutex.
    }
}

void eushully_audio_load(int channel, int bus, const uint8_t* data, int len, int encoding, const char* name) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }

    // Detach and destroy any existing source on this channel BEFORE decoding/allocating the replacement
    // so large WAV BGM swaps never keep 3 copies (old PCM + transient WAV buffer + new PCM) live simultaneously.
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return;
    }
    AudioChannel* ch_pre = &g_ch[channel];
    AudioSource* old_src = ch_pre->source;
    ch_pre->source = NULL;
    ch_pre->playing = 0;
    ch_pre->paused = 0;
    ch_pre->play_id = 0;
    ch_pre->pos = 0.0;
    SDL_UnlockMutex(g_mtx);
    destroy_audio_source(old_src);

    // Decode or open Vorbis/xWMA stream BEFORE acquiring g_mtx so the audio callback never stalls!
    AudioSource* next_src = NULL;
    if (data && len > 0) {
        if (encoding == 1) {
            if (len > AUDIO_STREAM_THRESHOLD) {
                next_src = open_ogg_stream(data, len);
            } else {
                next_src = decode_ogg_short(data, len);
            }
        } else if (encoding == 2) {
#ifdef EUSHULLY_HAVE_FFMPEG
            if (len > AUDIO_STREAM_THRESHOLD) {
                next_src = open_xwma_stream(data, len);
            } else {
                next_src = decode_xwma_short(data, len);
            }
#else
            SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "[audio] xWMA decoding disabled (built without FFmpeg) ch=%d name=%s",
                        channel, name ? name : "?");
#endif
        } else {
            next_src = decode_wav_s16(data, len);
        }
        if (next_src && next_src->kind != SRC_PCM16) {
            // Pre-decode the initial streaming chunk outside g_mtx so the first audio_callback
            // does not stall holding g_mtx during Vorbis/xWMA decoder warm-up.
            stream_refill(next_src);
            next_src->stream_consumed = 0;
        }
        if (!next_src) {
            SDL_LogWarn(SDL_LOG_CATEGORY_AUDIO, "[audio] load/decode failed ch=%d enc=%d name=%s len=%d",
                        channel, encoding, name ? name : "?", len);
        }
    }

    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        destroy_audio_source(next_src);
        return;
    }
    AudioChannel* c = &g_ch[channel];
    AudioSource* prev_src = c->source;
    c->playing = 0;
    c->paused = 0;
    c->play_id = 0;
    c->pos = 0.0;
    c->source = next_src;
    c->bus = bus;
    c->gain = 1.0f;
    SDL_UnlockMutex(g_mtx);

    // Free any concurrently installed channel source AFTER releasing g_mtx!
    destroy_audio_source(prev_src);
}

void eushully_audio_play(int channel, int loop, float volume_db, int play_id) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }
    float gain = db_to_gain(volume_db);
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return;
    }
    AudioChannel* c = &g_ch[channel];
    if (!c->source || (c->source->kind == SRC_PCM16 && c->source->frame_count <= 0)) {
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(channel, play_id);
        SDL_UnlockMutex(g_mtx);
        return;
    }

    c->pos = 0.0;
    if (c->source->kind != SRC_PCM16 && c->source->stream_consumed) {
        c->source->needs_rewind = 1;
    }
    c->loop = loop ? 1 : 0;
    c->gain = gain;
    c->paused = 0;
    c->play_id = play_id;
    c->playing = 1;

#ifdef __SWITCH__
    int output_available = SDL_AtomicGet(&g_audio_running);
#else
    int output_available = g_dev != 0;
#endif
    if (!output_available && !c->loop) {
        c->playing = 0;
        c->play_id = 0;
        push_ended_locked(channel, play_id);
    }
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_stop(int channel) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return;
    }
    AudioChannel* c = &g_ch[channel];
    c->playing = 0;
    c->paused = 0;
    c->play_id = 0;
    c->pos = 0.0;
    if (c->source && c->source->kind != SRC_PCM16 && c->source->stream_consumed) {
        c->source->needs_rewind = 1;
    }
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_unload(int channel) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return;
    }
    AudioChannel* c = &g_ch[channel];
    AudioSource* old_src = c->source;
    c->source = NULL;
    c->playing = 0;
    c->paused = 0;
    c->play_id = 0;
    c->pos = 0.0;
    SDL_UnlockMutex(g_mtx);

    destroy_audio_source(old_src);
}

void eushully_audio_set_paused(int channel, int paused) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }
    SDL_LockMutex(g_mtx);
    if (g_audio_active && g_ch[channel].playing) g_ch[channel].paused = paused ? 1 : 0;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_global_paused(int paused) {
    __atomic_store_n(&g_audio_global_paused, paused ? 1 : 0, __ATOMIC_RELEASE);
}

void eushully_audio_set_volume(int channel, float volume_db) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        channel < 0 || channel >= AUDIO_MAX_CHANNELS) {
        return;
    }
    float gain = db_to_gain(volume_db);
    SDL_LockMutex(g_mtx);
    if (g_audio_active) g_ch[channel].gain = gain;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_bus_volume(int bus, float volume_db) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        bus < 0 || bus >= AUDIO_MAX_BUSES) {
        return;
    }
    float gain = db_to_gain(volume_db);
    SDL_LockMutex(g_mtx);
    if (g_audio_active) g_bus_gain[bus] = gain;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_bus_muted(int bus, int muted) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE) ||
        bus < 0 || bus >= AUDIO_MAX_BUSES) {
        return;
    }
    SDL_LockMutex(g_mtx);
    if (g_audio_active) g_bus_muted[bus] = muted ? 1 : 0;
    SDL_UnlockMutex(g_mtx);
}

void eushully_audio_set_user_bus_volume(int bus, float linear_gain) {
    if (bus < 0 || bus >= AUDIO_MAX_BUSES) return;
    if (linear_gain < 0.0f) linear_gain = 0.0f;
    if (linear_gain > 1.0f) linear_gain = 1.0f;
    int pm = (int)(linear_gain * 1000.0f + 0.5f);
    __atomic_store_n(&g_user_bus_permille[bus], pm, __ATOMIC_RELAXED);
}

void eushully_audio_set_user_bus_muted(int bus, int muted) {
    if (bus < 0 || bus >= AUDIO_MAX_BUSES) return;
    __atomic_store_n(&g_user_bus_muted[bus], muted ? 1 : 0, __ATOMIC_RELAXED);
}

float eushully_audio_get_user_bus_volume(int bus) {
    if (bus < 0 || bus >= AUDIO_MAX_BUSES) return 1.0f;
    return (float)__atomic_load_n(&g_user_bus_permille[bus], __ATOMIC_RELAXED) * 0.001f;
}

int eushully_audio_get_user_bus_muted(int bus) {
    if (bus < 0 || bus >= AUDIO_MAX_BUSES) return 0;
    return __atomic_load_n(&g_user_bus_muted[bus], __ATOMIC_RELAXED) ? 1 : 0;
}

int eushully_audio_poll_ended(int* out_channel, int* out_play_id) {
    if (!g_mtx || !__atomic_load_n(&g_audio_active, __ATOMIC_ACQUIRE)) return 0;
    // Lock-free inline atomic emptiness check (~1 ns) to avoid per-VM-opcode mutex contention
    // with the real-time audio callback thread.
    if (__atomic_load_n(&g_ended_head, __ATOMIC_ACQUIRE) ==
        __atomic_load_n(&g_ended_tail, __ATOMIC_ACQUIRE)) {
        return 0;
    }
    SDL_LockMutex(g_mtx);
    if (!g_audio_active) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    int head = __atomic_load_n(&g_ended_head, __ATOMIC_RELAXED);
    int tail = __atomic_load_n(&g_ended_tail, __ATOMIC_RELAXED);
    if (head == tail) {
        SDL_UnlockMutex(g_mtx);
        return 0;
    }
    EndedEvent ev = g_ended[head];
    __atomic_store_n(&g_ended_head, (head + 1) % ENDED_QUEUE_CAP, __ATOMIC_RELEASE);
    SDL_UnlockMutex(g_mtx);
    if (out_channel) *out_channel = ev.channel;
    if (out_play_id) *out_play_id = ev.play_id;
    return 1;
}
