#include <stdatomic.h>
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
#define TLS_EMU_KEY_BIT(i) (1u << (unsigned)(i))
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
    uint32_t bitmap;
    uint32_t gen[TLS_EMU_MAX_KEYS];
    void *items[TLS_EMU_MAX_KEYS];
} EmulatedTlsData;

MonoNativeTlsKey mono_tls_key_thread;
MonoNativeTlsKey mono_tls_key_jit_tls;
MonoNativeTlsKey mono_tls_key_domain;
MonoNativeTlsKey mono_tls_key_sgen_thread_info;
MonoNativeTlsKey mono_tls_key_lmf_addr;
int32_t mono_tls_offsets[TLS_KEY_NUM];

static Mutex g_tls_mutex = 0;
static _Atomic int g_fake_tls_key = -1;
static _Atomic uint32_t g_allocated_keys = 0;
static _Atomic(TlsDestructor) g_destructors[TLS_EMU_MAX_KEYS];
static _Atomic uint32_t g_key_gen[TLS_EMU_MAX_KEYS];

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
    int fake_key = atomic_load_explicit(&g_fake_tls_key, memory_order_acquire);
    // libnx clears the underlying slot before invoking our destructor. Re-attach
    // `tls` for the duration of the destructor loop so Mono's thread_info_key_dtor
    // (which calls mono_native_tls_set_value / mono_native_tls_get_value) observes
    // this thread's existing keys instead of allocating a fresh zeroed block.
    if (fake_key >= 0)
        threadTlsSet(fake_key, tls);

    for (int pass = 0; pass < TLS_DESTRUCTOR_PASSES; ++pass) {
        int ran = 0;
        for (int i = 0; i < TLS_EMU_MAX_KEYS; ++i) {
            if (!(tls->bitmap & TLS_EMU_KEY_BIT(i)))
                continue;
            uint32_t allocated = atomic_load_explicit(&g_allocated_keys, memory_order_acquire);
            if (!(allocated & TLS_EMU_KEY_BIT(i))) {
                tls->items[i] = NULL;
                tls->bitmap &= ~TLS_EMU_KEY_BIT(i);
                continue;
            }
            uint32_t cur_gen = atomic_load_explicit(&g_key_gen[i], memory_order_acquire);
            if (tls->gen[i] != cur_gen) {
                tls->items[i] = NULL;
                tls->bitmap &= ~TLS_EMU_KEY_BIT(i);
                continue;
            }
            // Preserve destructor-less keys (e.g. domain, thread, SGen thread-info)
            // for the entire destructor loop so teardown callbacks can inspect them.
            TlsDestructor dtor = atomic_load_explicit(&g_destructors[i], memory_order_acquire);
            if (!dtor)
                continue;
            if (atomic_load_explicit(&g_key_gen[i], memory_order_acquire) != cur_gen) {
                tls->items[i] = NULL;
                tls->bitmap &= ~TLS_EMU_KEY_BIT(i);
                continue;
            }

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

    if (fake_key >= 0 && threadTlsGet(fake_key) == tls)
        threadTlsSet(fake_key, NULL);
    free(tls);
}

static EmulatedTlsData *fake_tls_get_or_create(int fake_key)
{
    if (fake_key < 0)
        return NULL;
    EmulatedTlsData *ptr = (EmulatedTlsData *)threadTlsGet(fake_key);
    if (ptr)
        return ptr;
    ptr = (EmulatedTlsData *)calloc(1, sizeof(EmulatedTlsData));
    if (!ptr)
        tls_fatal();
    threadTlsSet(fake_key, ptr);
    return ptr;
}

int mono_native_tls_alloc(MonoNativeTlsKey *key, void *destructor)
{
    if (!key)
        return 0;

    mutexLock(&g_tls_mutex);
    if (atomic_load_explicit(&g_fake_tls_key, memory_order_relaxed) == -1) {
        s32 slot = threadTlsAlloc(tls_thread_destructor);
        if (slot < 0) {
            mutexUnlock(&g_tls_mutex);
            tls_fatal();
        }
        atomic_store_explicit(&g_fake_tls_key, (int)slot, memory_order_release);
    }

    uint32_t allocated = atomic_load_explicit(&g_allocated_keys, memory_order_relaxed);
    int index = -1;
    for (int i = 0; i < TLS_EMU_MAX_KEYS; ++i) {
        if (!(allocated & TLS_EMU_KEY_BIT(i))) {
            index = i;
            break;
        }
    }
    if (index < 0) {
        mutexUnlock(&g_tls_mutex);
        return 0;
    }

    uint32_t next_gen = atomic_load_explicit(&g_key_gen[index], memory_order_relaxed) + 1u;
    if (next_gen == 0u)
        next_gen = 1u;
    atomic_store_explicit(&g_key_gen[index], next_gen, memory_order_release);
    atomic_store_explicit(&g_destructors[index], (TlsDestructor)destructor, memory_order_release);
    atomic_store_explicit(&g_allocated_keys, allocated | TLS_EMU_KEY_BIT(index), memory_order_release);
    *key = index;
    mutexUnlock(&g_tls_mutex);
    return 1;
}

void mono_native_tls_free(MonoNativeTlsKey key)
{
    mutexLock(&g_tls_mutex);
    uint32_t allocated = atomic_load_explicit(&g_allocated_keys, memory_order_relaxed);
    if (key >= 0 && key < TLS_EMU_MAX_KEYS && (allocated & TLS_EMU_KEY_BIT(key))) {
        atomic_store_explicit(&g_allocated_keys, allocated & ~TLS_EMU_KEY_BIT(key), memory_order_release);
        uint32_t next_gen = atomic_load_explicit(&g_key_gen[key], memory_order_relaxed) + 1u;
        if (next_gen == 0u)
            next_gen = 1u;
        atomic_store_explicit(&g_key_gen[key], next_gen, memory_order_release);
        atomic_store_explicit(&g_destructors[key], (TlsDestructor)NULL, memory_order_release);
    }
    mutexUnlock(&g_tls_mutex);
}

int mono_native_tls_set_value(MonoNativeTlsKey key, void *value)
{
    if (key < 0 || key >= TLS_EMU_MAX_KEYS)
        return 0;
    uint32_t allocated = atomic_load_explicit(&g_allocated_keys, memory_order_acquire);
    if (!(allocated & TLS_EMU_KEY_BIT(key)))
        return 0;
    int fake_key = atomic_load_explicit(&g_fake_tls_key, memory_order_acquire);
    if (fake_key < 0)
        return 0;

    if (!value) {
        EmulatedTlsData *data = (EmulatedTlsData *)threadTlsGet(fake_key);
        if (data) {
            data->items[key] = NULL;
            data->bitmap &= ~TLS_EMU_KEY_BIT(key);
        }
        return 1;
    }

    uint32_t gen = atomic_load_explicit(&g_key_gen[key], memory_order_acquire);
    EmulatedTlsData *data = fake_tls_get_or_create(fake_key);
    if (!data)
        return 0;
    data->items[key] = value;
    data->gen[key] = gen;
    data->bitmap |= TLS_EMU_KEY_BIT(key);
    return 1;
}

void *mono_native_tls_get_value(MonoNativeTlsKey key)
{
    if (key < 0 || key >= TLS_EMU_MAX_KEYS)
        return NULL;
    uint32_t allocated = atomic_load_explicit(&g_allocated_keys, memory_order_acquire);
    if (!(allocated & TLS_EMU_KEY_BIT(key)))
        return NULL;
    int fake_key = atomic_load_explicit(&g_fake_tls_key, memory_order_acquire);
    if (fake_key < 0)
        return NULL;

    EmulatedTlsData *data = (EmulatedTlsData *)threadTlsGet(fake_key);
    if (!data || !(data->bitmap & TLS_EMU_KEY_BIT(key)))
        return NULL;
    uint32_t gen = atomic_load_explicit(&g_key_gen[key], memory_order_acquire);
    if (data->gen[key] != gen) {
        data->items[key] = NULL;
        data->bitmap &= ~TLS_EMU_KEY_BIT(key);
        return NULL;
    }
    return data->items[key];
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
