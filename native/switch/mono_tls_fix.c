#include <stdint.h>
#include <stdlib.h>

#ifdef __SWITCH__
#include <switch.h>
#else
typedef uint32_t Mutex;
typedef int32_t s32;
typedef uint64_t u64;
void switch_tls_test_mutex_lock(Mutex *m);
void switch_tls_test_mutex_unlock(Mutex *m);
s32 switch_tls_test_alloc(void (*destructor)(void *));
void *switch_tls_test_get(s32 slot_id);
void switch_tls_test_set(s32 slot_id, void *value);
#define mutexLock switch_tls_test_mutex_lock
#define mutexUnlock switch_tls_test_mutex_unlock
#define threadTlsAlloc switch_tls_test_alloc
#define threadTlsGet switch_tls_test_get
#define threadTlsSet switch_tls_test_set
#endif

// Replacement for mono-nx-sdk rel-3's mono-tls.o (built from dotnet_runtime d75fa786b88e).
// Fixes two bugs in libmonosgen-2.0.a's emulated libnx TLS:
// 1. Missing `continue;` in tls_thread_destructor inverted the bitmap check, calling
//    destructors such as thread_info_key_dtor(NULL) for unset keys (aborting in
//    unregister_thread) while skipping destructors for keys the thread actually used.
// 2. Setting a key to NULL (e.g. mono_thread_info_detach) left its bitmap bit set;
//    POSIX TLS never runs destructors for NULL values.

#define TLS_EMU_MAX_KEYS 32
#define TLS_EMU_KEY_BIT(i) (1ULL << (unsigned)(i))
#define TLS_DESTRUCTOR_PASSES 4

enum {
    TLS_KEY_DOMAIN = 0,
    TLS_KEY_JIT_TLS = 1,
    TLS_KEY_LMF_ADDR = 2,
    TLS_KEY_SGEN_THREAD_INFO = 3,
    TLS_KEY_THREAD = 4,
    TLS_KEY_NUM = 5,
};

typedef int32_t MonoNativeTlsKey;
typedef void (*TlsDestructor)(void *);

typedef struct {
    u64 bitmap;
    void *items[TLS_EMU_MAX_KEYS];
} EmulatedTlsData;

MonoNativeTlsKey mono_tls_key_thread;
MonoNativeTlsKey mono_tls_key_jit_tls;
MonoNativeTlsKey mono_tls_key_domain;
MonoNativeTlsKey mono_tls_key_sgen_thread_info;
MonoNativeTlsKey mono_tls_key_lmf_addr;
int32_t mono_tls_offsets[TLS_KEY_NUM];

static Mutex g_tls_mutex = 0;
static s32 g_fake_tls_key = -1;
static u64 g_allocated_keys = 0;
static TlsDestructor g_destructors[TLS_EMU_MAX_KEYS];

static void tls_fatal(void)
{
#ifdef __SWITCH__
    diagAbortWithResult(MAKERESULT(Module_Libnx, LibnxError_OutOfMemory));
#else
    abort();
#endif
}

static void tls_thread_destructor(void *raw)
{
    if (!raw)
        return;

    EmulatedTlsData *tls = (EmulatedTlsData *)raw;
    // libnx clears the underlying slot before invoking our destructor. Re-attach
    // `tls` for the duration of the destructor loop so Mono's thread_info_key_dtor
    // (which calls mono_native_tls_set_value / mono_native_tls_get_value) observes
    // this thread's existing keys instead of allocating a fresh zeroed block.
    if (g_fake_tls_key >= 0)
        threadTlsSet(g_fake_tls_key, tls);

    for (int pass = 0; pass < TLS_DESTRUCTOR_PASSES; ++pass) {
        int ran = 0;
        for (int i = 0; i < TLS_EMU_MAX_KEYS; ++i) {
            if (!(g_allocated_keys & TLS_EMU_KEY_BIT(i)))
                continue;
            if (!(tls->bitmap & TLS_EMU_KEY_BIT(i)))
                continue;
            // Preserve destructor-less keys (e.g. domain, thread, SGen thread-info)
            // for the entire destructor loop so teardown callbacks can inspect them.
            TlsDestructor dtor = g_destructors[i];
            if (!dtor)
                continue;

            void *value = tls->items[i];
            tls->items[i] = NULL;
            tls->bitmap &= ~TLS_EMU_KEY_BIT(i);
            if (value) {
                dtor(value);
                ran = 1;
            }
        }
        if (!ran)
            break;
    }

    if (g_fake_tls_key >= 0 && threadTlsGet(g_fake_tls_key) == tls)
        threadTlsSet(g_fake_tls_key, NULL);
    free(tls);
}

static EmulatedTlsData *fake_tls_get_or_create(void)
{
    if (g_fake_tls_key < 0)
        return NULL;
    EmulatedTlsData *ptr = (EmulatedTlsData *)threadTlsGet(g_fake_tls_key);
    if (ptr)
        return ptr;
    ptr = (EmulatedTlsData *)calloc(1, sizeof(EmulatedTlsData));
    if (!ptr)
        tls_fatal();
    threadTlsSet(g_fake_tls_key, ptr);
    return ptr;
}

int mono_native_tls_alloc(MonoNativeTlsKey *key, void *destructor)
{
    if (!key)
        return 0;

    mutexLock(&g_tls_mutex);
    if (g_fake_tls_key == -1) {
        g_fake_tls_key = threadTlsAlloc(tls_thread_destructor);
        if (g_fake_tls_key < 0) {
            mutexUnlock(&g_tls_mutex);
            tls_fatal();
        }
    }

    int index = -1;
    for (int i = 0; i < TLS_EMU_MAX_KEYS; ++i) {
        if (!(g_allocated_keys & TLS_EMU_KEY_BIT(i))) {
            index = i;
            break;
        }
    }
    if (index < 0) {
        mutexUnlock(&g_tls_mutex);
        return 0;
    }

    g_allocated_keys |= TLS_EMU_KEY_BIT(index);
    g_destructors[index] = (TlsDestructor)destructor;
    *key = index;
    mutexUnlock(&g_tls_mutex);
    return 1;
}

void mono_native_tls_free(MonoNativeTlsKey key)
{
    mutexLock(&g_tls_mutex);
    if (key >= 0 && key < TLS_EMU_MAX_KEYS && (g_allocated_keys & TLS_EMU_KEY_BIT(key))) {
        g_allocated_keys &= ~TLS_EMU_KEY_BIT(key);
        g_destructors[key] = NULL;
    }
    mutexUnlock(&g_tls_mutex);
}

int mono_native_tls_set_value(MonoNativeTlsKey key, void *value)
{
    if (key < 0 || key >= TLS_EMU_MAX_KEYS || !(g_allocated_keys & TLS_EMU_KEY_BIT(key)))
        return 0;

    if (!value) {
        EmulatedTlsData *data = g_fake_tls_key >= 0 ? (EmulatedTlsData *)threadTlsGet(g_fake_tls_key) : NULL;
        if (data) {
            data->items[key] = NULL;
            data->bitmap &= ~TLS_EMU_KEY_BIT(key);
        }
        return 1;
    }

    EmulatedTlsData *data = fake_tls_get_or_create();
    if (!data)
        return 0;
    data->items[key] = value;
    data->bitmap |= TLS_EMU_KEY_BIT(key);
    return 1;
}

void *mono_native_tls_get_value(MonoNativeTlsKey key)
{
    if (key < 0 || key >= TLS_EMU_MAX_KEYS || !(g_allocated_keys & TLS_EMU_KEY_BIT(key)))
        return NULL;

    EmulatedTlsData *data = g_fake_tls_key >= 0 ? (EmulatedTlsData *)threadTlsGet(g_fake_tls_key) : NULL;
    return data ? data->items[key] : NULL;
}

void mono_tls_init_gc_keys(void)
{
    mono_native_tls_alloc(&mono_tls_key_sgen_thread_info, NULL);
    mono_tls_offsets[TLS_KEY_SGEN_THREAD_INFO] = -1;
}

void mono_tls_init_runtime_keys(void)
{
    mono_native_tls_alloc(&mono_tls_key_thread, NULL);
    mono_tls_offsets[TLS_KEY_THREAD] = -1;
    mono_native_tls_alloc(&mono_tls_key_jit_tls, NULL);
    mono_tls_offsets[TLS_KEY_JIT_TLS] = -1;
    mono_native_tls_alloc(&mono_tls_key_domain, NULL);
    mono_tls_offsets[TLS_KEY_DOMAIN] = -1;
    mono_native_tls_alloc(&mono_tls_key_lmf_addr, NULL);
    mono_tls_offsets[TLS_KEY_LMF_ADDR] = -1;
}

void *mono_tls_get_thread_extern(void)
{
    return mono_native_tls_get_value(mono_tls_key_thread);
}

void *mono_tls_get_jit_tls_extern(void)
{
    return mono_native_tls_get_value(mono_tls_key_jit_tls);
}

void *mono_tls_get_domain_extern(void)
{
    return mono_native_tls_get_value(mono_tls_key_domain);
}

void *mono_tls_get_sgen_thread_info_extern(void)
{
    return mono_native_tls_get_value(mono_tls_key_sgen_thread_info);
}

void *mono_tls_get_lmf_addr_extern(void)
{
    return mono_native_tls_get_value(mono_tls_key_lmf_addr);
}
