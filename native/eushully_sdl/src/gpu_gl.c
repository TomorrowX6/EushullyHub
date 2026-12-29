#include "gpu_gl.h"

#include <SDL.h>
#include <stddef.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#ifdef __ANDROID__
#include <EGL/egl.h>
#include <GLES3/gl3.h>
#include <android/log.h>
#include <dlfcn.h>
#define GPU_LOGI(...) __android_log_print(ANDROID_LOG_INFO, "EushullyGPU", __VA_ARGS__)
#define GPU_LOGE(...) __android_log_print(ANDROID_LOG_ERROR, "EushullyGPU", __VA_ARGS__)
#define GL(fn) gl##fn
#define SHADER_VS_HDR "#version 300 es\nprecision highp float;\n"
#define SHADER_FS_HDR "#version 300 es\nprecision highp float;\n"

typedef EGLint (*PFN_eglGetError)(void);
static PFN_eglGetError g_eglGetError = NULL;
static int g_egl_probed = 0;

static EGLint try_egl_get_error(void) {
    if (!g_egl_probed) {
        g_egl_probed = 1;
        g_eglGetError = (PFN_eglGetError)dlsym(RTLD_DEFAULT, "eglGetError");
        if (!g_eglGetError) {
            g_eglGetError = (PFN_eglGetError)SDL_GL_GetProcAddress("eglGetError");
        }
    }
    return g_eglGetError ? g_eglGetError() : EGL_SUCCESS;
}
#elif defined(EUSHULLY_IOS)
#include <OpenGLES/ES3/gl.h>
#include <SDL_syswm.h>
#define GPU_LOGI(...) do { fprintf(stdout, "[GPU] " __VA_ARGS__); fputc('\n', stdout); fflush(stdout); } while (0)
#define GPU_LOGE(...) do { fprintf(stderr, "[GPU/E] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#define GL(fn) gl##fn
#define SHADER_VS_HDR "#version 300 es\nprecision highp float;\n"
#define SHADER_FS_HDR "#version 300 es\nprecision highp float;\n"
#else
#include <SDL_opengl.h>
#include <SDL_opengl_glext.h>
#define GPU_LOGI(...) do { fprintf(stdout, "[GPU] " __VA_ARGS__); fputc('\n', stdout); fflush(stdout); } while (0)
#define GPU_LOGE(...) do { fprintf(stderr, "[GPU/E] " __VA_ARGS__); fputc('\n', stderr); fflush(stderr); } while (0)
#define GL(fn) g_gl##fn
#define SHADER_VS_HDR "#version 330 core\n"
#define SHADER_FS_HDR "#version 330 core\n"
#endif

#ifndef GL_CONTEXT_LOST
#define GL_CONTEXT_LOST 0x0507
#endif

// Compile-time ABI layout checks matching native/Ome.NativeHost/NativeInterop.cs
_Static_assert(sizeof(OmeGpuQuadVertex) == 48, "OmeGpuQuadVertex must be 48 bytes");
_Static_assert(sizeof(OmeGpuPolyVertex) == 32, "OmeGpuPolyVertex must be 32 bytes");
_Static_assert(sizeof(OmeGpuDrawCmd) == 40, "OmeGpuDrawCmd must be 40 bytes");
_Static_assert(sizeof(OmeGpuRect) == 16, "OmeGpuRect must be 16 bytes");
#if INTPTR_MAX == INT64_MAX
_Static_assert(sizeof(OmeGpuFrame) == 96, "OmeGpuFrame must be 96 bytes on LP64");
#endif

#if !defined(__ANDROID__) && !defined(EUSHULLY_IOS)
// Desktop OpenGL 3.3 Core function pointers loaded dynamically via SDL_GL_GetProcAddress (no GLAD/GLEW).
typedef void (APIENTRYP PFN_glViewport)(GLint, GLint, GLsizei, GLsizei);
typedef void (APIENTRYP PFN_glScissor)(GLint, GLint, GLsizei, GLsizei);
typedef void (APIENTRYP PFN_glEnable)(GLenum);
typedef void (APIENTRYP PFN_glDisable)(GLenum);
typedef void (APIENTRYP PFN_glClearColor)(GLfloat, GLfloat, GLfloat, GLfloat);
typedef void (APIENTRYP PFN_glClear)(GLbitfield);
typedef void (APIENTRYP PFN_glBlendFunc)(GLenum, GLenum);
typedef void (APIENTRYP PFN_glDrawElements)(GLenum, GLsizei, GLenum, const void*);
typedef void (APIENTRYP PFN_glDrawArrays)(GLenum, GLint, GLsizei);
typedef void (APIENTRYP PFN_glPixelStorei)(GLenum, GLint);
typedef void (APIENTRYP PFN_glReadPixels)(GLint, GLint, GLsizei, GLsizei, GLenum, GLenum, void*);
typedef GLenum (APIENTRYP PFN_glGetError)(void);
typedef const GLubyte* (APIENTRYP PFN_glGetString)(GLenum);
typedef void (APIENTRYP PFN_glGetIntegerv)(GLenum, GLint*);
typedef void (APIENTRYP PFN_glGenTextures)(GLsizei, GLuint*);
typedef void (APIENTRYP PFN_glDeleteTextures)(GLsizei, const GLuint*);
typedef void (APIENTRYP PFN_glBindTexture)(GLenum, GLuint);
typedef void (APIENTRYP PFN_glTexImage2D)(GLenum, GLint, GLint, GLsizei, GLsizei, GLint, GLenum, GLenum, const void*);
typedef void (APIENTRYP PFN_glTexSubImage2D)(GLenum, GLint, GLint, GLint, GLsizei, GLsizei, GLenum, GLenum, const void*);
typedef void (APIENTRYP PFN_glTexParameteri)(GLenum, GLenum, GLint);

static PFN_glViewport                g_glViewport;
static PFN_glScissor                 g_glScissor;
static PFN_glEnable                  g_glEnable;
static PFN_glDisable                 g_glDisable;
static PFN_glClearColor              g_glClearColor;
static PFN_glClear                   g_glClear;
static PFN_glBlendFunc               g_glBlendFunc;
static PFNGLBLENDFUNCSEPARATEPROC    g_glBlendFuncSeparate;
static PFNGLBLENDEQUATIONPROC        g_glBlendEquation;
static PFNGLBLENDCOLORPROC           g_glBlendColor;
static PFN_glDrawElements            g_glDrawElements;
static PFN_glDrawArrays              g_glDrawArrays;
static PFN_glPixelStorei             g_glPixelStorei;
static PFN_glReadPixels              g_glReadPixels;
static PFN_glGetError                g_glGetError;
static PFN_glGetString               g_glGetString;
static PFN_glGetIntegerv             g_glGetIntegerv;

static PFN_glGenTextures             g_glGenTextures;
static PFN_glDeleteTextures          g_glDeleteTextures;
static PFN_glBindTexture             g_glBindTexture;
static PFNGLACTIVETEXTUREPROC        g_glActiveTexture;
static PFN_glTexImage2D              g_glTexImage2D;
static PFN_glTexSubImage2D           g_glTexSubImage2D;
static PFN_glTexParameteri           g_glTexParameteri;

static PFNGLGENSAMPLERSPROC          g_glGenSamplers;
static PFNGLDELETESAMPLERSPROC       g_glDeleteSamplers;
static PFNGLBINDSAMPLERPROC          g_glBindSampler;
static PFNGLSAMPLERPARAMETERIPROC    g_glSamplerParameteri;

static PFNGLGENBUFFERSPROC           g_glGenBuffers;
static PFNGLDELETEBUFFERSPROC        g_glDeleteBuffers;
static PFNGLBINDBUFFERPROC           g_glBindBuffer;
static PFNGLBUFFERDATAPROC           g_glBufferData;
static PFNGLBUFFERSUBDATAPROC        g_glBufferSubData;
static PFNGLMAPBUFFERRANGEPROC       g_glMapBufferRange;
static PFNGLUNMAPBUFFERPROC          g_glUnmapBuffer;

static PFNGLGENVERTEXARRAYSPROC      g_glGenVertexArrays;
static PFNGLDELETEVERTEXARRAYSPROC   g_glDeleteVertexArrays;
static PFNGLBINDVERTEXARRAYPROC      g_glBindVertexArray;
static PFNGLENABLEVERTEXATTRIBARRAYPROC g_glEnableVertexAttribArray;
static PFNGLVERTEXATTRIBPOINTERPROC  g_glVertexAttribPointer;

static PFNGLGENFRAMEBUFFERSPROC      g_glGenFramebuffers;
static PFNGLDELETEFRAMEBUFFERSPROC   g_glDeleteFramebuffers;
static PFNGLBINDFRAMEBUFFERPROC      g_glBindFramebuffer;
static PFNGLFRAMEBUFFERTEXTURE2DPROC g_glFramebufferTexture2D;
static PFNGLCHECKFRAMEBUFFERSTATUSPROC g_glCheckFramebufferStatus;
typedef void (APIENTRYP PFN_glInvalidateFramebuffer)(GLenum, GLsizei, const GLenum*);
static PFN_glInvalidateFramebuffer   g_glInvalidateFramebuffer;

static PFNGLCREATESHADERPROC         g_glCreateShader;
static PFNGLSHADERSOURCEPROC         g_glShaderSource;
static PFNGLCOMPILESHADERPROC        g_glCompileShader;
static PFNGLGETSHADERIVPROC          g_glGetShaderiv;
static PFNGLGETSHADERINFOLOGPROC     g_glGetShaderInfoLog;
static PFNGLDELETESHADERPROC         g_glDeleteShader;

static PFNGLCREATEPROGRAMPROC        g_glCreateProgram;
static PFNGLATTACHSHADERPROC         g_glAttachShader;
static PFNGLLINKPROGRAMPROC          g_glLinkProgram;
static PFNGLGETPROGRAMIVPROC         g_glGetProgramiv;
static PFNGLGETPROGRAMINFOLOGPROC    g_glGetProgramInfoLog;
static PFNGLDELETEPROGRAMPROC        g_glDeleteProgram;
static PFNGLISPROGRAMPROC            g_glIsProgram;
static PFNGLUSEPROGRAMPROC           g_glUseProgram;
static PFNGLGETUNIFORMLOCATIONPROC   g_glGetUniformLocation;
static PFNGLUNIFORM1IPROC            g_glUniform1i;
static PFNGLUNIFORM1FPROC            g_glUniform1f;
static PFNGLUNIFORM2FPROC            g_glUniform2f;

static int load_gl_procs(void) {
#define LOAD_GL(name, type) do { \
        g_gl##name = (type)SDL_GL_GetProcAddress("gl" #name); \
        if (!g_gl##name) { GPU_LOGE("missing GL symbol: gl" #name); return -1; } \
    } while (0)

    LOAD_GL(Viewport, PFN_glViewport);
    LOAD_GL(Scissor, PFN_glScissor);
    LOAD_GL(Enable, PFN_glEnable);
    LOAD_GL(Disable, PFN_glDisable);
    LOAD_GL(ClearColor, PFN_glClearColor);
    LOAD_GL(Clear, PFN_glClear);
    LOAD_GL(BlendFunc, PFN_glBlendFunc);
    LOAD_GL(BlendFuncSeparate, PFNGLBLENDFUNCSEPARATEPROC);
    LOAD_GL(BlendEquation, PFNGLBLENDEQUATIONPROC);
    LOAD_GL(BlendColor, PFNGLBLENDCOLORPROC);
    LOAD_GL(DrawElements, PFN_glDrawElements);
    LOAD_GL(DrawArrays, PFN_glDrawArrays);
    LOAD_GL(PixelStorei, PFN_glPixelStorei);
    LOAD_GL(ReadPixels, PFN_glReadPixels);
    LOAD_GL(GetError, PFN_glGetError);
    LOAD_GL(GetString, PFN_glGetString);
    LOAD_GL(GetIntegerv, PFN_glGetIntegerv);

    LOAD_GL(GenTextures, PFN_glGenTextures);
    LOAD_GL(DeleteTextures, PFN_glDeleteTextures);
    LOAD_GL(BindTexture, PFN_glBindTexture);
    LOAD_GL(ActiveTexture, PFNGLACTIVETEXTUREPROC);
    LOAD_GL(TexImage2D, PFN_glTexImage2D);
    LOAD_GL(TexSubImage2D, PFN_glTexSubImage2D);
    LOAD_GL(TexParameteri, PFN_glTexParameteri);

    LOAD_GL(GenSamplers, PFNGLGENSAMPLERSPROC);
    LOAD_GL(DeleteSamplers, PFNGLDELETESAMPLERSPROC);
    LOAD_GL(BindSampler, PFNGLBINDSAMPLERPROC);
    LOAD_GL(SamplerParameteri, PFNGLSAMPLERPARAMETERIPROC);

    LOAD_GL(GenBuffers, PFNGLGENBUFFERSPROC);
    LOAD_GL(DeleteBuffers, PFNGLDELETEBUFFERSPROC);
    LOAD_GL(BindBuffer, PFNGLBINDBUFFERPROC);
    LOAD_GL(BufferData, PFNGLBUFFERDATAPROC);
    LOAD_GL(BufferSubData, PFNGLBUFFERSUBDATAPROC);
    g_glMapBufferRange = (PFNGLMAPBUFFERRANGEPROC)SDL_GL_GetProcAddress("glMapBufferRange");
    g_glUnmapBuffer = (PFNGLUNMAPBUFFERPROC)SDL_GL_GetProcAddress("glUnmapBuffer");

    LOAD_GL(GenVertexArrays, PFNGLGENVERTEXARRAYSPROC);
    LOAD_GL(DeleteVertexArrays, PFNGLDELETEVERTEXARRAYSPROC);
    LOAD_GL(BindVertexArray, PFNGLBINDVERTEXARRAYPROC);
    LOAD_GL(EnableVertexAttribArray, PFNGLENABLEVERTEXATTRIBARRAYPROC);
    LOAD_GL(VertexAttribPointer, PFNGLVERTEXATTRIBPOINTERPROC);

    LOAD_GL(GenFramebuffers, PFNGLGENFRAMEBUFFERSPROC);
    LOAD_GL(DeleteFramebuffers, PFNGLDELETEFRAMEBUFFERSPROC);
    LOAD_GL(BindFramebuffer, PFNGLBINDFRAMEBUFFERPROC);
    LOAD_GL(FramebufferTexture2D, PFNGLFRAMEBUFFERTEXTURE2DPROC);
    LOAD_GL(CheckFramebufferStatus, PFNGLCHECKFRAMEBUFFERSTATUSPROC);
    g_glInvalidateFramebuffer = (PFN_glInvalidateFramebuffer)SDL_GL_GetProcAddress("glInvalidateFramebuffer");

    LOAD_GL(CreateShader, PFNGLCREATESHADERPROC);
    LOAD_GL(ShaderSource, PFNGLSHADERSOURCEPROC);
    LOAD_GL(CompileShader, PFNGLCOMPILESHADERPROC);
    LOAD_GL(GetShaderiv, PFNGLGETSHADERIVPROC);
    LOAD_GL(GetShaderInfoLog, PFNGLGETSHADERINFOLOGPROC);
    LOAD_GL(DeleteShader, PFNGLDELETESHADERPROC);

    LOAD_GL(CreateProgram, PFNGLCREATEPROGRAMPROC);
    LOAD_GL(AttachShader, PFNGLATTACHSHADERPROC);
    LOAD_GL(LinkProgram, PFNGLLINKPROGRAMPROC);
    LOAD_GL(GetProgramiv, PFNGLGETPROGRAMIVPROC);
    LOAD_GL(GetProgramInfoLog, PFNGLGETPROGRAMINFOLOGPROC);
    LOAD_GL(DeleteProgram, PFNGLDELETEPROGRAMPROC);
    LOAD_GL(IsProgram, PFNGLISPROGRAMPROC);
    LOAD_GL(UseProgram, PFNGLUSEPROGRAMPROC);
    LOAD_GL(GetUniformLocation, PFNGLGETUNIFORMLOCATIONPROC);
    LOAD_GL(Uniform1i, PFNGLUNIFORM1IPROC);
    LOAD_GL(Uniform1f, PFNGLUNIFORM1FPROC);
    LOAD_GL(Uniform2f, PFNGLUNIFORM2FPROC);
#undef LOAD_GL
    return 0;
}
#endif

// ---- Constants & Texture Hash Map (open addressing, auto-growing from 2048 slots) ----

#define GPU_MAX_QUADS_PER_DRAW    4096u
#define GPU_TEX_ERROR_CHECK_BYTES ((uint64_t)16u * 1024u * 1024u)
#define TEX_MAP_INIT_CAP          2048u
#define TEX_KEY_EMPTY          0ULL
#define TEX_KEY_TOMBSTONE      UINT64_MAX

typedef struct {
    uint64_t key;
    GLuint   gl_tex;
} TexMapSlot;

static TexMapSlot* g_tex_map = NULL;
static size_t      g_tex_cap = 0;
static size_t      g_tex_count = 0;
static size_t      g_tex_tombstones = 0;

static inline size_t hash_u64(uint64_t x) {
    x ^= x >> 30;
    x *= 0xbf58476d1ce4e5b9ULL;
    x ^= x >> 27;
    x *= 0x94d049bb133111ebULL;
    x ^= x >> 31;
    return (size_t)x;
}

static int tex_map_alloc(size_t cap) {
    TexMapSlot* slots = (TexMapSlot*)calloc(cap, sizeof(TexMapSlot));
    if (!slots) return -1;
    g_tex_map = slots;
    g_tex_cap = cap;
    g_tex_count = 0;
    g_tex_tombstones = 0;
    return 0;
}

static void tex_map_rehash(size_t new_cap) {
    TexMapSlot* old_map = g_tex_map;
    size_t old_cap = g_tex_cap;
    TexMapSlot* next_map = (TexMapSlot*)calloc(new_cap, sizeof(TexMapSlot));
    if (!next_map) return;

    size_t mask = new_cap - 1;
    for (size_t i = 0; i < old_cap; i++) {
        uint64_t k = old_map[i].key;
        if (k != TEX_KEY_EMPTY && k != TEX_KEY_TOMBSTONE) {
            size_t idx = hash_u64(k) & mask;
            while (next_map[idx].key != TEX_KEY_EMPTY) {
                idx = (idx + 1) & mask;
            }
            next_map[idx] = old_map[i];
        }
    }
    free(old_map);
    g_tex_map = next_map;
    g_tex_cap = new_cap;
    g_tex_tombstones = 0;
}

static GLuint tex_map_find(uint64_t key) {
    if (!g_tex_map || g_tex_cap == 0 || key == TEX_KEY_EMPTY || key == TEX_KEY_TOMBSTONE) return 0;
    size_t mask = g_tex_cap - 1;
    size_t idx = hash_u64(key) & mask;
    for (size_t step = 0; step < g_tex_cap; step++) {
        uint64_t k = g_tex_map[idx].key;
        if (k == key) return g_tex_map[idx].gl_tex;
        if (k == TEX_KEY_EMPTY) return 0;
        idx = (idx + 1) & mask;
    }
    return 0;
}

static int tex_map_put(uint64_t key, GLuint gl_tex) {
    if (!g_tex_map || g_tex_cap == 0 || key == TEX_KEY_EMPTY || key == TEX_KEY_TOMBSTONE) return -1;
    if ((g_tex_count + g_tex_tombstones + 1) * 2 >= g_tex_cap) {
        size_t target_cap = (g_tex_count * 4 >= g_tex_cap) ? (g_tex_cap * 2) : g_tex_cap;
        tex_map_rehash(target_cap);
    }
    size_t mask = g_tex_cap - 1;
    size_t idx = hash_u64(key) & mask;
    size_t first_tomb = SIZE_MAX;
    for (size_t step = 0; step < g_tex_cap; step++) {
        uint64_t k = g_tex_map[idx].key;
        if (k == key) {
            g_tex_map[idx].gl_tex = gl_tex;
            return 0;
        }
        if (k == TEX_KEY_TOMBSTONE && first_tomb == SIZE_MAX) {
            first_tomb = idx;
        } else if (k == TEX_KEY_EMPTY) {
            size_t dst = (first_tomb != SIZE_MAX) ? first_tomb : idx;
            if (first_tomb != SIZE_MAX) g_tex_tombstones--;
            g_tex_map[dst].key = key;
            g_tex_map[dst].gl_tex = gl_tex;
            g_tex_count++;
            return 0;
        }
        idx = (idx + 1) & mask;
    }
    if (first_tomb != SIZE_MAX) {
        g_tex_tombstones--;
        g_tex_map[first_tomb].key = key;
        g_tex_map[first_tomb].gl_tex = gl_tex;
        g_tex_count++;
        return 0;
    }
    return -1;
}

static GLuint tex_map_remove(uint64_t key) {
    if (!g_tex_map || g_tex_cap == 0 || key == TEX_KEY_EMPTY || key == TEX_KEY_TOMBSTONE) return 0;
    size_t mask = g_tex_cap - 1;
    size_t idx = hash_u64(key) & mask;
    for (size_t step = 0; step < g_tex_cap; step++) {
        uint64_t k = g_tex_map[idx].key;
        if (k == key) {
            GLuint tex = g_tex_map[idx].gl_tex;
            g_tex_map[idx].key = TEX_KEY_TOMBSTONE;
            g_tex_map[idx].gl_tex = 0;
            g_tex_count--;
            g_tex_tombstones++;
            return tex;
        }
        if (k == TEX_KEY_EMPTY) return 0;
        idx = (idx + 1) & mask;
    }
    return 0;
}

// ---- Shaders ----

static const char* QUAD_VS_SRC =
    SHADER_VS_HDR
    "layout(location = 0) in vec2 a_pos;\n"
    "layout(location = 1) in vec2 a_uv;\n"
    "layout(location = 2) in vec4 a_mul;\n"
    "layout(location = 3) in vec4 a_lerp;\n"
    "uniform vec2 u_canvas_size;\n"
    "out vec2 v_uv;\n"
    "out vec4 v_mul;\n"
    "out vec4 v_lerp;\n"
    "void main() {\n"
    "    vec2 ndc = (a_pos / u_canvas_size) * 2.0 - 1.0;\n"
    "    gl_Position = vec4(ndc, 0.0, 1.0);\n"
    "    v_uv = a_uv;\n"
    "    v_mul = a_mul;\n"
    "    v_lerp = a_lerp;\n"
    "}\n";

static const char* QUAD_FS_SRC =
    SHADER_FS_HDR
    "uniform sampler2D u_tex;\n"
    "uniform int u_alpha_test;\n"
    "in vec2 v_uv;\n"
    "in vec4 v_mul;\n"
    "in vec4 v_lerp;\n"
    "out vec4 frag_color;\n"
    "void main() {\n"
    "    vec4 tex = texture(u_tex, v_uv);\n"
    "    vec3 rgb = mix(tex.rgb, v_lerp.rgb, v_lerp.a) * v_mul.rgb;\n"
    "    float a = tex.a * v_mul.a;\n"
    "    if (u_alpha_test == 1 && a < (0.5 / 255.0)) discard;\n"
    "    frag_color = vec4(rgb, (u_alpha_test == 2) ? 1.0 : a);\n"
    "}\n";

static const char* POLY_VS_SRC =
    SHADER_VS_HDR
    "layout(location = 0) in vec2 a_pos;\n"
    "layout(location = 1) in vec2 a_uv;\n"
    "layout(location = 2) in vec4 a_color;\n"
    "uniform vec2 u_canvas_size;\n"
    "out vec2 v_uv;\n"
    "out vec4 v_color;\n"
    "void main() {\n"
    "    vec2 ndc = (a_pos / u_canvas_size) * 2.0 - 1.0;\n"
    "    gl_Position = vec4(ndc, 0.0, 1.0);\n"
    "    v_uv = a_uv;\n"
    "    v_color = a_color;\n"
    "}\n";

static const char* POLY_FS_SRC =
    SHADER_FS_HDR
    "uniform sampler2D u_tex0;\n"
    "uniform sampler2D u_tex1;\n"
    "uniform int u_tex_mode;\n"
    "in vec2 v_uv;\n"
    "in vec4 v_color;\n"
    "out vec4 frag_color;\n"
    "void main() {\n"
    "    vec4 src = vec4(1.0);\n"
    "    if (u_tex_mode == 1) {\n"
    "        src = texture(u_tex0, v_uv);\n"
    "    } else if (u_tex_mode == 2) {\n"
    "        vec4 t0 = texture(u_tex0, v_uv);\n"
    "        vec4 t1 = texture(u_tex1, v_uv);\n"
    "        src = mix(t0, t1, t1.a);\n"
    "    }\n"
    "    frag_color = src * v_color;\n"
    "}\n";

static const char* BLIT_VS_SRC =
    SHADER_VS_HDR
    "uniform int u_flip_y;\n"
    "out vec2 v_uv;\n"
    "void main() {\n"
    "    float x = (gl_VertexID == 1 || gl_VertexID == 3) ? 1.0 : -1.0;\n"
    "    float y = (gl_VertexID >= 2) ? 1.0 : -1.0;\n"
    "    v_uv = vec2(x * 0.5 + 0.5, (u_flip_y != 0) ? (0.5 - y * 0.5) : (y * 0.5 + 0.5));\n"
    "    gl_Position = vec4(x, y, 0.0, 1.0);\n"
    "}\n";

static const char* BLIT_FS_SRC =
    SHADER_FS_HDR
    "uniform sampler2D u_tex;\n"
    "uniform vec2 u_canvas_size;\n"
    "uniform float u_mosaic_dot;\n"
    "uniform int u_force_opaque;\n"
    "in vec2 v_uv;\n"
    "out vec4 frag_color;\n"
    "void main() {\n"
    "    vec2 uv = v_uv;\n"
    "    if (u_mosaic_dot > 1.0) {\n"
    "        vec2 px = floor(v_uv * u_canvas_size);\n"
    "        vec2 block = floor((px + 0.001) / u_mosaic_dot) * u_mosaic_dot;\n"
    "        uv = (block + 0.5) / u_canvas_size;\n"
    "    }\n"
    "    vec4 c = texture(u_tex, uv);\n"
    "    frag_color = vec4(c.rgb, (u_force_opaque != 0) ? 1.0 : c.a);\n"
    "}\n";

// ---- Global GL State ----

#define VBO_QUAD_INIT_CAP ((GLsizeiptr)65536)
#define VBO_POLY_INIT_CAP ((GLsizeiptr)16384)

static int    g_initialized = 0;
static int    g_context_lost = 0;
static GLint  g_max_tex_size = 4096;

static GLuint g_prog_quad = 0;
static GLint  g_u_quad_canvas = -1;
static GLint  g_u_quad_tex = -1;
static GLint  g_u_quad_alpha_test = -1;
static int    g_quad_u_cw = -1;
static int    g_quad_u_ch = -1;
static int    g_quad_u_alpha_test = -1;

static GLuint g_prog_poly = 0;
static GLint  g_u_poly_canvas = -1;
static GLint  g_u_poly_tex0 = -1;
static GLint  g_u_poly_tex1 = -1;
static GLint  g_u_poly_tex_mode = -1;
static int    g_poly_u_cw = -1;
static int    g_poly_u_ch = -1;
static int    g_poly_u_tex_mode = -1;

static GLuint g_prog_blit = 0;
static GLint  g_u_blit_flip_y = -1;
static GLint  g_u_blit_tex = -1;
static GLint  g_u_blit_canvas = -1;
static GLint  g_u_blit_mosaic = -1;
static GLint  g_u_blit_opaque = -1;
static int    g_blit_u_flip_y = -1;
static int    g_blit_u_cw = -1;
static int    g_blit_u_ch = -1;
static float  g_blit_u_mosaic = -1.0f;
static int    g_blit_u_opaque = -1;

static GLuint     g_vao_quad = 0;
static GLuint     g_vbo_quad = 0;
static GLuint     g_ebo_quad = 0;
static GLsizeiptr g_vbo_quad_cap = 0;
static uint32_t   g_quad_vbo_base = 0;

static GLuint     g_vao_poly = 0;
static GLuint     g_vbo_poly = 0;
static GLsizeiptr g_vbo_poly_cap = 0;

static GLuint g_vao_blit = 0;

static GLuint g_sampler_nearest = 0;
static GLuint g_sampler_linear = 0;
static GLuint g_tex_white = 0;

// Persistent canvas FBO + lazy transition FBO
static GLuint g_fbo_canvas = 0;
static GLuint g_tex_canvas = 0;
static int    g_canvas_w = 0;
static int    g_canvas_h = 0;
static int    g_has_canvas_frame = 0;

static GLuint g_fbo_trans = 0;
static GLuint g_tex_trans = 0;
static int    g_trans_w = 0;
static int    g_trans_h = 0;

static OmeGpuQuadVertex* g_reveal_verts = NULL;
static uint32_t          g_reveal_quad_cap = 0;
static int               g_tex_check_errors_countdown = 0;

static void reset_uniform_caches(void) {
    g_quad_u_cw = g_quad_u_ch = g_quad_u_alpha_test = -1;
    g_poly_u_cw = g_poly_u_ch = g_poly_u_tex_mode = -1;
    g_blit_u_flip_y = g_blit_u_cw = g_blit_u_ch = g_blit_u_opaque = -1;
    g_blit_u_mosaic = -1.0f;
}

static GLuint compile_shader(GLenum type, const char* src, const char* label) {
    GLuint sh = GL(CreateShader)(type);
    if (!sh) return 0;
    GL(ShaderSource)(sh, 1, &src, NULL);
    GL(CompileShader)(sh);
    GLint ok = 0;
    GL(GetShaderiv)(sh, GL_COMPILE_STATUS, &ok);
    if (!ok) {
        char log[1024] = { 0 };
        GL(GetShaderInfoLog)(sh, (GLsizei)sizeof(log) - 1, NULL, log);
        GPU_LOGE("shader compile failed (%s): %s", label, log);
        GL(DeleteShader)(sh);
        return 0;
    }
    return sh;
}

static GLuint link_program(const char* vs_src, const char* fs_src, const char* label) {
    GLuint vs = compile_shader(GL_VERTEX_SHADER, vs_src, label);
    if (!vs) return 0;
    GLuint fs = compile_shader(GL_FRAGMENT_SHADER, fs_src, label);
    if (!fs) {
        GL(DeleteShader)(vs);
        return 0;
    }
    GLuint prog = GL(CreateProgram)();
    GL(AttachShader)(prog, vs);
    GL(AttachShader)(prog, fs);
    GL(LinkProgram)(prog);
    GL(DeleteShader)(vs);
    GL(DeleteShader)(fs);

    GLint ok = 0;
    GL(GetProgramiv)(prog, GL_LINK_STATUS, &ok);
    if (!ok) {
        char log[1024] = { 0 };
        GL(GetProgramInfoLog)(prog, (GLsizei)sizeof(log) - 1, NULL, log);
        GPU_LOGE("program link failed (%s): %s", label, log);
        GL(DeleteProgram)(prog);
        return 0;
    }
    return prog;
}

static void bind_quad_attribs(uint32_t base_quad) {
    GL(BindBuffer)(GL_ARRAY_BUFFER, g_vbo_quad);
    uintptr_t base = (uintptr_t)base_quad * 4u * sizeof(OmeGpuQuadVertex);
    GL(VertexAttribPointer)(0, 2, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuQuadVertex),
                            (const void*)(base + offsetof(OmeGpuQuadVertex, x)));
    GL(VertexAttribPointer)(1, 2, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuQuadVertex),
                            (const void*)(base + offsetof(OmeGpuQuadVertex, u)));
    GL(VertexAttribPointer)(2, 4, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuQuadVertex),
                            (const void*)(base + offsetof(OmeGpuQuadVertex, mr)));
    GL(VertexAttribPointer)(3, 4, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuQuadVertex),
                            (const void*)(base + offsetof(OmeGpuQuadVertex, lr)));
    g_quad_vbo_base = base_quad;
}

static void upload_stream_vbo(GLuint vbo, GLsizeiptr* cap, const void* data, GLsizeiptr bytes) {
    if (bytes <= 0 || !data) return;
    GL(BindBuffer)(GL_ARRAY_BUFFER, vbo);
    if (bytes > *cap) {
        GLsizeiptr new_cap = (*cap > 0) ? *cap : VBO_POLY_INIT_CAP;
        while (new_cap < bytes) new_cap *= 2;
        GL(BufferData)(GL_ARRAY_BUFFER, new_cap, NULL, GL_STREAM_DRAW);
        *cap = new_cap;
        GL(BufferSubData)(GL_ARRAY_BUFFER, 0, bytes, data);
        return;
    }
#if defined(__ANDROID__) || defined(EUSHULLY_IOS)
    void* dst = glMapBufferRange(GL_ARRAY_BUFFER, 0, bytes,
                                 GL_MAP_WRITE_BIT | GL_MAP_INVALIDATE_BUFFER_BIT);
    if (dst) {
        memcpy(dst, data, (size_t)bytes);
        if (glUnmapBuffer(GL_ARRAY_BUFFER) == GL_TRUE) {
            return;
        }
    }
#else
    if (g_glMapBufferRange && g_glUnmapBuffer) {
        void* dst = g_glMapBufferRange(GL_ARRAY_BUFFER, 0, bytes,
                                       GL_MAP_WRITE_BIT | GL_MAP_INVALIDATE_BUFFER_BIT);
        if (dst) {
            memcpy(dst, data, (size_t)bytes);
            if (g_glUnmapBuffer(GL_ARRAY_BUFFER) == GL_TRUE) {
                return;
            }
        }
    }
#endif
    GL(BufferData)(GL_ARRAY_BUFFER, *cap, NULL, GL_STREAM_DRAW);
    GL(BufferSubData)(GL_ARRAY_BUFFER, 0, bytes, data);
}

static int ensure_fbo(GLuint* fbo, GLuint* tex, int* cur_w, int* cur_h, int w, int h) {
    if (w <= 0 || h <= 0) return -1;
    if (*fbo != 0 && *tex != 0 && *cur_w == w && *cur_h == h) return 0;

    int tex_created = 0;
    if (*fbo == 0) GL(GenFramebuffers)(1, fbo);
    if (*tex == 0) {
        GL(GenTextures)(1, tex);
        tex_created = 1;
    }

    GL(BindTexture)(GL_TEXTURE_2D, *tex);
    if (tex_created) {
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_BASE_LEVEL, 0);
        GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAX_LEVEL, 0);
    }
    GL(TexImage2D)(GL_TEXTURE_2D, 0, GL_RGBA8, w, h, 0, GL_RGBA, GL_UNSIGNED_BYTE, NULL);

    GL(BindFramebuffer)(GL_FRAMEBUFFER, *fbo);
    GL(FramebufferTexture2D)(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, *tex, 0);
    GL(BindTexture)(GL_TEXTURE_2D, 0);
    GLenum status = GL(CheckFramebufferStatus)(GL_FRAMEBUFFER);
    if (status != GL_FRAMEBUFFER_COMPLETE) {
        GPU_LOGE("FBO incomplete (%dx%d): status=0x%x", w, h, (unsigned)status);
        *cur_w = 0;
        *cur_h = 0;
        if (fbo == &g_fbo_canvas) {
            g_has_canvas_frame = 0;
        }
        GL(BindFramebuffer)(GL_FRAMEBUFFER, 0);
        if (status == 0) {
            gpu_gl_mark_context_lost();
        }
        return -1;
    }

    GL(Viewport)(0, 0, w, h);
    GL(ClearColor)(0.0f, 0.0f, 0.0f, 0.0f);
    GL(Clear)(GL_COLOR_BUFFER_BIT);
    *cur_w = w;
    *cur_h = h;
    return 1; // 1 = freshly created/resized
}

int gpu_gl_init(void) {
    if (g_initialized) return 0;

#if !defined(__ANDROID__) && !defined(EUSHULLY_IOS)
    if (load_gl_procs() != 0) {
        return -1;
    }
#endif

    const char* vendor   = (const char*)GL(GetString)(GL_VENDOR);
    const char* renderer = (const char*)GL(GetString)(GL_RENDERER);
    const char* version  = (const char*)GL(GetString)(GL_VERSION);
    GLint max_tex_sz = 0;
    GL(GetIntegerv)(GL_MAX_TEXTURE_SIZE, &max_tex_sz);
    g_max_tex_size = (max_tex_sz > 0) ? max_tex_sz : 4096;
    GPU_LOGI("GL context: %s | %s | %s (max_tex=%d)",
             vendor ? vendor : "?", renderer ? renderer : "?", version ? version : "?",
             (int)g_max_tex_size);

    if (tex_map_alloc(TEX_MAP_INIT_CAP) != 0) {
        GPU_LOGE("failed to allocate texture map");
        return -1;
    }

    g_prog_quad = link_program(QUAD_VS_SRC, QUAD_FS_SRC, "quad");
    g_prog_poly = link_program(POLY_VS_SRC, POLY_FS_SRC, "poly");
    g_prog_blit = link_program(BLIT_VS_SRC, BLIT_FS_SRC, "blit");
    if (!g_prog_quad || !g_prog_poly || !g_prog_blit) {
        gpu_gl_shutdown();
        return -1;
    }

    g_u_quad_canvas     = GL(GetUniformLocation)(g_prog_quad, "u_canvas_size");
    g_u_quad_tex        = GL(GetUniformLocation)(g_prog_quad, "u_tex");
    g_u_quad_alpha_test = GL(GetUniformLocation)(g_prog_quad, "u_alpha_test");
    GL(UseProgram)(g_prog_quad);
    GL(Uniform1i)(g_u_quad_tex, 0);

    g_u_poly_canvas     = GL(GetUniformLocation)(g_prog_poly, "u_canvas_size");
    g_u_poly_tex0       = GL(GetUniformLocation)(g_prog_poly, "u_tex0");
    g_u_poly_tex1       = GL(GetUniformLocation)(g_prog_poly, "u_tex1");
    g_u_poly_tex_mode   = GL(GetUniformLocation)(g_prog_poly, "u_tex_mode");
    GL(UseProgram)(g_prog_poly);
    GL(Uniform1i)(g_u_poly_tex0, 0);
    GL(Uniform1i)(g_u_poly_tex1, 1);

    g_u_blit_flip_y     = GL(GetUniformLocation)(g_prog_blit, "u_flip_y");
    g_u_blit_tex        = GL(GetUniformLocation)(g_prog_blit, "u_tex");
    g_u_blit_canvas     = GL(GetUniformLocation)(g_prog_blit, "u_canvas_size");
    g_u_blit_mosaic     = GL(GetUniformLocation)(g_prog_blit, "u_mosaic_dot");
    g_u_blit_opaque     = GL(GetUniformLocation)(g_prog_blit, "u_force_opaque");
    GL(UseProgram)(g_prog_blit);
    GL(Uniform1i)(g_u_blit_tex, 0);
    GL(UseProgram)(0);

    // Samplers (NEAREST and LINEAR, both CLAMP_TO_EDGE)
    GL(GenSamplers)(1, &g_sampler_nearest);
    GL(SamplerParameteri)(g_sampler_nearest, GL_TEXTURE_MIN_FILTER, GL_NEAREST);
    GL(SamplerParameteri)(g_sampler_nearest, GL_TEXTURE_MAG_FILTER, GL_NEAREST);
    GL(SamplerParameteri)(g_sampler_nearest, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
    GL(SamplerParameteri)(g_sampler_nearest, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);

    GL(GenSamplers)(1, &g_sampler_linear);
    GL(SamplerParameteri)(g_sampler_linear, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
    GL(SamplerParameteri)(g_sampler_linear, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
    GL(SamplerParameteri)(g_sampler_linear, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
    GL(SamplerParameteri)(g_sampler_linear, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);

    // 1x1 solid white texture (tex_id == 0 for fills)
    const uint8_t white_px[4] = { 255, 255, 255, 255 };
    GL(GenTextures)(1, &g_tex_white);
    GL(ActiveTexture)(GL_TEXTURE0);
    GL(BindTexture)(GL_TEXTURE_2D, g_tex_white);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_NEAREST);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_NEAREST);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_BASE_LEVEL, 0);
    GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAX_LEVEL, 0);
    GL(PixelStorei)(GL_UNPACK_ALIGNMENT, 4);
    GL(PixelStorei)(GL_PACK_ALIGNMENT, 4);
    GL(TexImage2D)(GL_TEXTURE_2D, 0, GL_RGBA8, 1, 1, 0, GL_RGBA, GL_UNSIGNED_BYTE, white_px);

    // Static quad index buffer for 4096 quads (6 uint16 indices per quad)
    uint16_t* indices = (uint16_t*)malloc(GPU_MAX_QUADS_PER_DRAW * 6u * sizeof(uint16_t));
    if (!indices) {
        gpu_gl_shutdown();
        return -1;
    }
    for (uint32_t q = 0; q < GPU_MAX_QUADS_PER_DRAW; q++) {
        uint16_t v = (uint16_t)(q * 4u);
        indices[q * 6u + 0u] = (uint16_t)(v + 0u);
        indices[q * 6u + 1u] = (uint16_t)(v + 1u);
        indices[q * 6u + 2u] = (uint16_t)(v + 2u);
        indices[q * 6u + 3u] = (uint16_t)(v + 0u);
        indices[q * 6u + 4u] = (uint16_t)(v + 2u);
        indices[q * 6u + 5u] = (uint16_t)(v + 3u);
    }

    GL(GenVertexArrays)(1, &g_vao_quad);
    GL(BindVertexArray)(g_vao_quad);

    GL(GenBuffers)(1, &g_vbo_quad);
    GL(BindBuffer)(GL_ARRAY_BUFFER, g_vbo_quad);
    g_vbo_quad_cap = VBO_QUAD_INIT_CAP;
    GL(BufferData)(GL_ARRAY_BUFFER, g_vbo_quad_cap, NULL, GL_STREAM_DRAW);

    GL(GenBuffers)(1, &g_ebo_quad);
    GL(BindBuffer)(GL_ELEMENT_ARRAY_BUFFER, g_ebo_quad);
    GL(BufferData)(GL_ELEMENT_ARRAY_BUFFER,
                   (GLsizeiptr)(GPU_MAX_QUADS_PER_DRAW * 6u * sizeof(uint16_t)),
                   indices, GL_STATIC_DRAW);
    free(indices);

    GL(EnableVertexAttribArray)(0);
    GL(EnableVertexAttribArray)(1);
    GL(EnableVertexAttribArray)(2);
    GL(EnableVertexAttribArray)(3);
    bind_quad_attribs(0);

    // Polygon VAO + dynamic VBO
    GL(GenVertexArrays)(1, &g_vao_poly);
    GL(BindVertexArray)(g_vao_poly);

    GL(GenBuffers)(1, &g_vbo_poly);
    GL(BindBuffer)(GL_ARRAY_BUFFER, g_vbo_poly);
    g_vbo_poly_cap = VBO_POLY_INIT_CAP;
    GL(BufferData)(GL_ARRAY_BUFFER, g_vbo_poly_cap, NULL, GL_STREAM_DRAW);

    GL(EnableVertexAttribArray)(0);
    GL(EnableVertexAttribArray)(1);
    GL(EnableVertexAttribArray)(2);
    GL(VertexAttribPointer)(0, 2, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuPolyVertex),
                            (const void*)offsetof(OmeGpuPolyVertex, x));
    GL(VertexAttribPointer)(1, 2, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuPolyVertex),
                            (const void*)offsetof(OmeGpuPolyVertex, u));
    GL(VertexAttribPointer)(2, 4, GL_FLOAT, GL_FALSE, (GLsizei)sizeof(OmeGpuPolyVertex),
                            (const void*)offsetof(OmeGpuPolyVertex, r));

    // Empty VAO for attribute-less gl_VertexID fullscreen blit
    GL(GenVertexArrays)(1, &g_vao_blit);
    GL(BindVertexArray)(0);

    GL(Disable)(GL_DEPTH_TEST);
    GL(Disable)(GL_CULL_FACE);
    GL(Disable)(GL_STENCIL_TEST);
    GL(Disable)(GL_SCISSOR_TEST);

    reset_uniform_caches();
    g_context_lost = 0;
    g_initialized = 1;
    return 0;
}

static void gpu_gl_reset_state_internal(int delete_gl_objects) {
    int has_ctx = delete_gl_objects && (SDL_GL_GetCurrentContext() != NULL);

    if (g_tex_map) {
        if (has_ctx) {
            for (size_t i = 0; i < g_tex_cap; i++) {
                uint64_t k = g_tex_map[i].key;
                if (k != TEX_KEY_EMPTY && k != TEX_KEY_TOMBSTONE && g_tex_map[i].gl_tex != 0) {
                    GL(DeleteTextures)(1, &g_tex_map[i].gl_tex);
                }
            }
        }
        free(g_tex_map);
        g_tex_map = NULL;
        g_tex_cap = 0;
        g_tex_count = 0;
        g_tex_tombstones = 0;
    }

    if (has_ctx) {
        if (g_fbo_canvas) GL(DeleteFramebuffers)(1, &g_fbo_canvas);
        if (g_tex_canvas) GL(DeleteTextures)(1, &g_tex_canvas);
        if (g_fbo_trans)  GL(DeleteFramebuffers)(1, &g_fbo_trans);
        if (g_tex_trans)  GL(DeleteTextures)(1, &g_tex_trans);
        if (g_tex_white)       GL(DeleteTextures)(1, &g_tex_white);
        if (g_sampler_nearest) GL(DeleteSamplers)(1, &g_sampler_nearest);
        if (g_sampler_linear)  GL(DeleteSamplers)(1, &g_sampler_linear);
        if (g_vao_quad) GL(DeleteVertexArrays)(1, &g_vao_quad);
        if (g_vbo_quad) GL(DeleteBuffers)(1, &g_vbo_quad);
        if (g_ebo_quad) GL(DeleteBuffers)(1, &g_ebo_quad);
        if (g_vao_poly) GL(DeleteVertexArrays)(1, &g_vao_poly);
        if (g_vbo_poly) GL(DeleteBuffers)(1, &g_vbo_poly);
        if (g_vao_blit) GL(DeleteVertexArrays)(1, &g_vao_blit);
        if (g_prog_quad) GL(DeleteProgram)(g_prog_quad);
        if (g_prog_poly) GL(DeleteProgram)(g_prog_poly);
        if (g_prog_blit) GL(DeleteProgram)(g_prog_blit);
    }

    g_fbo_canvas = 0;
    g_tex_canvas = 0;
    g_fbo_trans = 0;
    g_tex_trans = 0;
    g_canvas_w = g_canvas_h = 0;
    g_trans_w = g_trans_h = 0;
    g_has_canvas_frame = 0;

    g_tex_white = 0;
    g_sampler_nearest = 0;
    g_sampler_linear = 0;

    g_vao_quad = 0;
    g_vbo_quad = 0;
    g_ebo_quad = 0;
    g_vbo_quad_cap = 0;
    g_quad_vbo_base = 0;

    g_vao_poly = 0;
    g_vbo_poly = 0;
    g_vbo_poly_cap = 0;

    g_vao_blit = 0;

    g_prog_quad = 0;
    g_prog_poly = 0;
    g_prog_blit = 0;

    free(g_reveal_verts);
    g_reveal_verts = NULL;
    g_reveal_quad_cap = 0;
    g_tex_check_errors_countdown = 0;

    reset_uniform_caches();
    g_max_tex_size = 4096;
    g_context_lost = 0;
    g_initialized = 0;
}

void gpu_gl_shutdown(void) {
    gpu_gl_reset_state_internal(/*delete_gl_objects=*/1);
}

void gpu_gl_handle_context_lost(void) {
    gpu_gl_reset_state_internal(/*delete_gl_objects=*/0);
}

void gpu_gl_mark_context_lost(void) {
    g_context_lost = 1;
}

void gpu_gl_flush_before_background(void) {
    if (!g_initialized || g_context_lost || SDL_GL_GetCurrentContext() == NULL) return;
#if defined(__ANDROID__) || defined(EUSHULLY_IOS)
    glFinish();
#endif
}

static int drain_gl_errors(void) {
    for (int i = 0; i < 16; i++) {
        GLenum e = GL(GetError)();
        if (e == GL_NO_ERROR) return 0;
        if (e == GL_CONTEXT_LOST) {
            gpu_gl_mark_context_lost();
            return 1;
        }
    }
    return 0;
}

int gpu_gl_check_context_lost(void) {
    if (g_context_lost) return 1;
    if (!g_initialized) {
        g_context_lost = 1;
        return 1;
    }
    if (SDL_GL_GetCurrentContext() == NULL) {
        g_context_lost = 1;
        return 1;
    }
#ifdef __ANDROID__
    if (try_egl_get_error() == EGL_CONTEXT_LOST) {
        g_context_lost = 1;
        return 1;
    }
#endif
    return 0;
}

int gpu_gl_validate_context(void) {
    if (gpu_gl_check_context_lost()) return 1;
    if (g_prog_quad == 0 || GL(IsProgram)(g_prog_quad) == GL_FALSE) {
        g_context_lost = 1;
        return 1;
    }
    return 0;
}

int gpu_gl_tex_upload(uint64_t tex_id, int w, int h, const uint8_t* rgba, int is_update) {
    if (!g_initialized || g_context_lost || tex_id == 0 || w <= 0 || h <= 0 || !rgba ||
        SDL_GL_GetCurrentContext() == NULL) {
        return 0;
    }
    if (w > g_max_tex_size || h > g_max_tex_size) {
        GPU_LOGE("texture %dx%d exceeds GL_MAX_TEXTURE_SIZE (%d)", w, h, (int)g_max_tex_size);
        return 0;
    }

    int created = 0;
    GLuint gl_tex = tex_map_find(tex_id);
    if (gl_tex == 0) {
        GL(GenTextures)(1, &gl_tex);
        if (gl_tex == 0) {
            gpu_gl_mark_context_lost();
            return 0;
        }
        if (tex_map_put(tex_id, gl_tex) != 0) {
            GL(DeleteTextures)(1, &gl_tex);
            return 0;
        }
        created = 1;
        is_update = 0;
    }

    GL(BindTexture)(GL_TEXTURE_2D, gl_tex);

    int is_retry = (is_update == 2);
    int do_subimage = (is_update == 1) && !created;

    if (do_subimage) {
        GL(TexSubImage2D)(GL_TEXTURE_2D, 0, 0, 0, w, h, GL_RGBA, GL_UNSIGNED_BYTE, rgba);
    } else {
        if (created) {
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_BASE_LEVEL, 0);
            GL(TexParameteri)(GL_TEXTURE_2D, GL_TEXTURE_MAX_LEVEL, 0);
        }
        uint64_t tex_bytes = (uint64_t)(uint32_t)w * (uint64_t)(uint32_t)h * 4u;
        int check_err = (tex_bytes >= GPU_TEX_ERROR_CHECK_BYTES) || is_retry || (g_tex_check_errors_countdown > 0);
        if (check_err) {
            // Clear any stale error (bounded) so we accurately attribute glTexImage2D failure (e.g. GL_OUT_OF_MEMORY).
            if (drain_gl_errors()) {
                GL(BindTexture)(GL_TEXTURE_2D, 0);
                (void)tex_map_remove(tex_id);
                return 0;
            }
            GL(TexImage2D)(GL_TEXTURE_2D, 0, GL_RGBA8, w, h, 0, GL_RGBA, GL_UNSIGNED_BYTE, rgba);
            GLenum err = GL(GetError)();
            if (err != GL_NO_ERROR) {
                g_tex_check_errors_countdown = 16;
                if (err == GL_CONTEXT_LOST) {
                    gpu_gl_mark_context_lost();
                }
                GPU_LOGE("glTexImage2D failed (%dx%d): 0x%x", w, h, (unsigned)err);
                GL(BindTexture)(GL_TEXTURE_2D, 0);
                (void)tex_map_remove(tex_id);
                if (!g_context_lost) {
                    GL(DeleteTextures)(1, &gl_tex);
                }
                return 0;
            }
            if (g_tex_check_errors_countdown > 0) {
                g_tex_check_errors_countdown--;
            }
        } else {
            GL(TexImage2D)(GL_TEXTURE_2D, 0, GL_RGBA8, w, h, 0, GL_RGBA, GL_UNSIGNED_BYTE, rgba);
        }
    }
    GL(BindTexture)(GL_TEXTURE_2D, 0);
    return 1;
}

void gpu_gl_tex_delete(uint64_t tex_id) {
    if (!g_initialized || tex_id == 0) return;
    GLuint gl_tex = tex_map_remove(tex_id);
    if (gl_tex != 0 && SDL_GL_GetCurrentContext() != NULL) {
        GL(DeleteTextures)(1, &gl_tex);
    }
}

enum {
    BLEND_STATE_ALPHA       = 0,
    BLEND_STATE_ADDITIVE    = 1,
    BLEND_STATE_SUBTRACTIVE = 2,
    BLEND_STATE_DISABLED    = 3,
};

static inline uint32_t canonical_blend_state(uint32_t blend) {
    switch (blend) {
        case OME_BLEND_ADDITIVE:    return BLEND_STATE_ADDITIVE;
        case OME_BLEND_SUBTRACTIVE: return BLEND_STATE_SUBTRACTIVE;
        case OME_BLEND_COPY:
        case OME_BLEND_COPY_ALL:    return BLEND_STATE_DISABLED;
        case OME_BLEND_OPAQUE:
        case OME_BLEND_ALPHA:
        default:                    return BLEND_STATE_ALPHA;
    }
}

static void apply_blend_state(uint32_t blend, uint32_t* cur_state) {
    uint32_t state = canonical_blend_state(blend);
    if (*cur_state == state) return;
    *cur_state = state;
    switch (state) {
        case BLEND_STATE_ADDITIVE:
            GL(Enable)(GL_BLEND);
            GL(BlendEquation)(GL_FUNC_ADD);
            GL(BlendFunc)(GL_SRC_ALPHA, GL_ONE);
            break;
        case BLEND_STATE_SUBTRACTIVE:
            GL(Enable)(GL_BLEND);
            GL(BlendEquation)(GL_FUNC_REVERSE_SUBTRACT);
            GL(BlendFunc)(GL_SRC_ALPHA, GL_ONE);
            break;
        case BLEND_STATE_DISABLED:
            GL(Disable)(GL_BLEND);
            break;
        case BLEND_STATE_ALPHA:
        default:
            GL(Enable)(GL_BLEND);
            GL(BlendEquation)(GL_FUNC_ADD);
            GL(BlendFunc)(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            break;
    }
}

static void execute_cmds(const OmeGpuDrawCmd* cmds, int start_idx, int count, int cw, int ch) {
    if (!cmds || count <= 0) return;

    GLuint   cur_prog = 0;
    uint32_t cur_blend_state = 0xFFFFFFFFu;
    GLuint   cur_sampler0 = 0;
    GLuint   cur_sampler1 = 0;
    GLuint   cur_tex0 = 0;
    GLuint   cur_tex1 = 0;
    uint64_t cur_tex0_key = UINT64_MAX;
    uint64_t cur_tex1_key = UINT64_MAX;

    for (int i = 0; i < count; i++) {
        const OmeGpuDrawCmd* cmd = &cmds[start_idx + i];
        if (cmd->count == 0) continue;

        apply_blend_state(cmd->blend, &cur_blend_state);

        if (cmd->kind == OME_CMD_QUADS) {
            if (cur_prog != g_prog_quad) {
                cur_prog = g_prog_quad;
                GL(UseProgram)(g_prog_quad);
                if (g_quad_u_cw != cw || g_quad_u_ch != ch) {
                    g_quad_u_cw = cw;
                    g_quad_u_ch = ch;
                    GL(Uniform2f)(g_u_quad_canvas, (GLfloat)cw, (GLfloat)ch);
                }
                GL(BindVertexArray)(g_vao_quad);
            }

            int want_alpha_test = (cmd->blend == OME_BLEND_COPY) ? 1 : 0;
            if (g_quad_u_alpha_test != want_alpha_test) {
                g_quad_u_alpha_test = want_alpha_test;
                GL(Uniform1i)(g_u_quad_alpha_test, want_alpha_test);
            }

            if (cmd->tex0 != cur_tex0_key) {
                GLuint gl_tex = (cmd->tex0 == 0) ? g_tex_white : tex_map_find(cmd->tex0);
                if (cmd->tex0 != 0 && gl_tex == 0) {
                    continue;
                }
                cur_tex0_key = cmd->tex0;
                if (cur_tex0 != gl_tex) {
                    cur_tex0 = gl_tex;
                    GL(BindTexture)(GL_TEXTURE_2D, gl_tex);
                }
            }

            GLuint want_sampler = (cmd->filter == OME_FILTER_NEAREST) ? g_sampler_nearest : g_sampler_linear;
            if (cur_sampler0 != want_sampler) {
                cur_sampler0 = want_sampler;
                GL(BindSampler)(0, want_sampler);
            }

            if (cmd->offset + cmd->count <= GPU_MAX_QUADS_PER_DRAW) {
                if (g_quad_vbo_base != 0) {
                    bind_quad_attribs(0);
                }
                GL(DrawElements)(GL_TRIANGLES,
                                 (GLsizei)(cmd->count * 6u),
                                 GL_UNSIGNED_SHORT,
                                 (const void*)((uintptr_t)cmd->offset * 6u * sizeof(uint16_t)));
            } else {
                uint32_t remaining = cmd->count;
                uint32_t cursor = cmd->offset;
                while (remaining > 0) {
                    uint32_t chunk = (remaining > GPU_MAX_QUADS_PER_DRAW) ? GPU_MAX_QUADS_PER_DRAW : remaining;
                    if (g_quad_vbo_base != cursor) {
                        bind_quad_attribs(cursor);
                    }
                    GL(DrawElements)(GL_TRIANGLES, (GLsizei)(chunk * 6u), GL_UNSIGNED_SHORT, (const void*)0);
                    cursor += chunk;
                    remaining -= chunk;
                }
            }
        } else if (cmd->kind == OME_CMD_POLYGON) {
            if (cur_prog != g_prog_poly) {
                cur_prog = g_prog_poly;
                GL(UseProgram)(g_prog_poly);
                if (g_poly_u_cw != cw || g_poly_u_ch != ch) {
                    g_poly_u_cw = cw;
                    g_poly_u_ch = ch;
                    GL(Uniform2f)(g_u_poly_canvas, (GLfloat)cw, (GLfloat)ch);
                }
                GL(BindVertexArray)(g_vao_poly);
            }

            GLuint t0 = 0;
            uint64_t t0_key = cmd->tex0;
            if (cmd->tex0 != 0) {
                t0 = (cmd->tex0 == cur_tex0_key && cur_tex0 != 0 && cur_tex0 != g_tex_white)
                     ? cur_tex0
                     : tex_map_find(cmd->tex0);
            }
            GLuint t1 = 0;
            uint64_t t1_key = cmd->tex1;
            if (cmd->tex1 != 0) {
                t1 = (cmd->tex1 == cur_tex1_key && cur_tex1 != 0)
                     ? cur_tex1
                     : tex_map_find(cmd->tex1);
            }

            int mode = 0;
            if (t0 == 0 && t1 != 0) {
                t0 = t1;
                t0_key = t1_key;
                t1 = 0;
                t1_key = 0;
                mode = 1;
            } else if (t0 != 0 && t1 != 0) {
                mode = 2;
            } else if (t0 != 0) {
                mode = 1;
            }

            if (g_poly_u_tex_mode != mode) {
                g_poly_u_tex_mode = mode;
                GL(Uniform1i)(g_u_poly_tex_mode, mode);
            }

            if (mode >= 1) {
                cur_tex0_key = t0_key;
                if (cur_tex0 != t0) {
                    cur_tex0 = t0;
                    GL(BindTexture)(GL_TEXTURE_2D, t0);
                }
                if (cur_sampler0 != g_sampler_linear) {
                    cur_sampler0 = g_sampler_linear;
                    GL(BindSampler)(0, g_sampler_linear);
                }
            }
            if (mode == 2) {
                cur_tex1_key = t1_key;
                if (cur_tex1 != t1) {
                    cur_tex1 = t1;
                    GL(ActiveTexture)(GL_TEXTURE1);
                    GL(BindTexture)(GL_TEXTURE_2D, t1);
                    GL(ActiveTexture)(GL_TEXTURE0);
                }
                if (cur_sampler1 != g_sampler_linear) {
                    cur_sampler1 = g_sampler_linear;
                    GL(BindSampler)(1, g_sampler_linear);
                }
            }

            GL(DrawArrays)(GL_TRIANGLES, (GLint)cmd->offset, (GLsizei)cmd->count);
        }
    }

    if (cur_sampler0 != 0) GL(BindSampler)(0, 0);
    if (cur_sampler1 != 0) GL(BindSampler)(1, 0);
    GL(BindVertexArray)(0);
}

static void blit_begin(GLuint src_tex, GLuint sampler, int flip_y, int cw, int ch,
                       float mosaic_dot, int force_opaque) {
    GL(UseProgram)(g_prog_blit);
    if (g_blit_u_flip_y != flip_y) {
        g_blit_u_flip_y = flip_y;
        GL(Uniform1i)(g_u_blit_flip_y, flip_y);
    }
    if (g_blit_u_cw != cw || g_blit_u_ch != ch) {
        g_blit_u_cw = cw;
        g_blit_u_ch = ch;
        GL(Uniform2f)(g_u_blit_canvas, (GLfloat)cw, (GLfloat)ch);
    }
    if (g_blit_u_mosaic != mosaic_dot) {
        g_blit_u_mosaic = mosaic_dot;
        GL(Uniform1f)(g_u_blit_mosaic, mosaic_dot);
    }
    if (g_blit_u_opaque != force_opaque) {
        g_blit_u_opaque = force_opaque;
        GL(Uniform1i)(g_u_blit_opaque, force_opaque);
    }
    GL(BindTexture)(GL_TEXTURE_2D, src_tex);
    GL(BindSampler)(0, sampler);
    GL(BindVertexArray)(g_vao_blit);
}

static void blit_end(void) {
    GL(BindTexture)(GL_TEXTURE_2D, 0);
    GL(BindSampler)(0, 0);
    GL(BindVertexArray)(0);
}

static void blit_fullscreen(GLuint src_tex, GLuint sampler, int flip_y, int cw, int ch,
                            float mosaic_dot, int force_opaque) {
    blit_begin(src_tex, sampler, flip_y, cw, ch, mosaic_dot, force_opaque);
    GL(DrawArrays)(GL_TRIANGLE_STRIP, 0, 4);
    blit_end();
}

static void invalidate_bound_fbo_color(void) {
    static const GLenum att = GL_COLOR_ATTACHMENT0;
#if defined(__ANDROID__) || defined(EUSHULLY_IOS)
    glInvalidateFramebuffer(GL_FRAMEBUFFER, 1, &att);
#else
    if (g_glInvalidateFramebuffer) {
        g_glInvalidateFramebuffer(GL_FRAMEBUFFER, 1, &att);
    }
#endif
}

static void invalidate_fbo_color(GLuint fbo) {
    if (!fbo) return;
#if !defined(__ANDROID__) && !defined(EUSHULLY_IOS)
    if (!g_glInvalidateFramebuffer) return;
#endif
    GL(BindFramebuffer)(GL_FRAMEBUFFER, fbo);
    invalidate_bound_fbo_color();
}

// Batch all patterned/tile reveal rectangles into textured quads sampling g_tex_trans (FBO row 0 == canvas y=0,
// so canvas [left..right] x [top..bottom] maps directly to UVs [left/cw..right/cw] x [top/ch..bottom/ch]).
// Issues 1 draw call for up to GPU_MAX_QUADS_PER_DRAW (4096) tiles, avoiding thousands of glScissor draws.
static void draw_reveal_rects_batched(const OmeGpuRect* rects, int rect_count, GLuint src_tex, int cw, int ch) {
    if (!rects || rect_count <= 0 || cw <= 0 || ch <= 0) return;

    uint32_t want_quads = (uint32_t)rect_count;
    if (want_quads > GPU_MAX_QUADS_PER_DRAW) want_quads = GPU_MAX_QUADS_PER_DRAW;

    OmeGpuQuadVertex stack_fallback[64u * 4u];
    OmeGpuQuadVertex* buf = g_reveal_verts;
    uint32_t max_chunk_quads = g_reveal_quad_cap;

    if (want_quads > g_reveal_quad_cap) {
        uint32_t new_cap = (g_reveal_quad_cap > 0) ? g_reveal_quad_cap : 256u;
        while (new_cap < want_quads && new_cap < GPU_MAX_QUADS_PER_DRAW) new_cap *= 2u;
        if (new_cap > GPU_MAX_QUADS_PER_DRAW) new_cap = GPU_MAX_QUADS_PER_DRAW;
        OmeGpuQuadVertex* grown = (OmeGpuQuadVertex*)realloc(
            g_reveal_verts, (size_t)new_cap * 4u * sizeof(OmeGpuQuadVertex));
        if (grown) {
            g_reveal_verts = grown;
            g_reveal_quad_cap = new_cap;
            buf = grown;
            max_chunk_quads = new_cap;
        }
    }
    if (!buf || max_chunk_quads == 0) {
        buf = stack_fallback;
        max_chunk_quads = 64u;
    }

    const float inv_w = 1.0f / (float)cw;
    const float inv_h = 1.0f / (float)ch;
    int pipeline_bound = 0;
    uint32_t queued = 0;

    for (int r = 0; r <= rect_count; r++) {
        if (r < rect_count) {
            int left   = rects[r].left;
            int top    = rects[r].top;
            int right  = rects[r].right;
            int bottom = rects[r].bottom;
            if (left < 0) left = 0;
            if (top < 0) top = 0;
            if (right > cw) right = cw;
            if (bottom > ch) bottom = ch;
            if (left >= right || top >= bottom) continue;

            float x0 = (float)left,  y0 = (float)top;
            float x1 = (float)right, y1 = (float)bottom;
            float u0 = x0 * inv_w,   v0 = y0 * inv_h;
            float u1 = x1 * inv_w,   v1 = y1 * inv_h;

            OmeGpuQuadVertex* v = &buf[queued * 4u];
            v[0] = (OmeGpuQuadVertex){ x0, y0, u0, v0, 1.0f, 1.0f, 1.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f };
            v[1] = (OmeGpuQuadVertex){ x1, y0, u1, v0, 1.0f, 1.0f, 1.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f };
            v[2] = (OmeGpuQuadVertex){ x1, y1, u1, v1, 1.0f, 1.0f, 1.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f };
            v[3] = (OmeGpuQuadVertex){ x0, y1, u0, v1, 1.0f, 1.0f, 1.0f, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f };
            queued++;
            if (queued < max_chunk_quads) continue;
        }
        if (queued == 0) continue;

        if (!pipeline_bound) {
            pipeline_bound = 1;
            GL(Disable)(GL_BLEND);
            GL(Disable)(GL_SCISSOR_TEST);
            GL(UseProgram)(g_prog_quad);
            if (g_quad_u_cw != cw || g_quad_u_ch != ch) {
                g_quad_u_cw = cw;
                g_quad_u_ch = ch;
                GL(Uniform2f)(g_u_quad_canvas, (GLfloat)cw, (GLfloat)ch);
            }
            if (g_quad_u_alpha_test != 2) {
                g_quad_u_alpha_test = 2;
                GL(Uniform1i)(g_u_quad_alpha_test, 2);
            }
            GL(ActiveTexture)(GL_TEXTURE0);
            GL(BindTexture)(GL_TEXTURE_2D, src_tex);
            GL(BindSampler)(0, g_sampler_nearest);
            GL(BindVertexArray)(g_vao_quad);
            if (g_quad_vbo_base != 0) {
                bind_quad_attribs(0);
            }
        }

        upload_stream_vbo(g_vbo_quad, &g_vbo_quad_cap, buf,
                          (GLsizeiptr)(queued * 4u * sizeof(OmeGpuQuadVertex)));
        GL(DrawElements)(GL_TRIANGLES, (GLsizei)(queued * 6u), GL_UNSIGNED_SHORT, (const void*)0);
        queued = 0;
    }

    if (pipeline_bound) {
        GL(BindTexture)(GL_TEXTURE_2D, 0);
        GL(BindSampler)(0, 0);
        GL(BindVertexArray)(0);
    }
}

void gpu_gl_submit_frame(const OmeGpuFrame* frame) {
    if (!g_initialized || g_context_lost || !frame || frame->canvas_w <= 0 || frame->canvas_h <= 0 ||
        SDL_GL_GetCurrentContext() == NULL) {
        return;
    }

    const int cw = frame->canvas_w;
    const int ch = frame->canvas_h;

    int canvas_created = ensure_fbo(&g_fbo_canvas, &g_tex_canvas, &g_canvas_w, &g_canvas_h, cw, ch);
    if (canvas_created < 0) return;

    // Upload per-frame vertex streams via fixed power-of-2 capacity VBOs + MapBufferRange invalidation
    if (frame->quad_vert_count > 0 && frame->quad_verts) {
        GLsizeiptr bytes = (GLsizeiptr)frame->quad_vert_count * (GLsizeiptr)sizeof(OmeGpuQuadVertex);
        upload_stream_vbo(g_vbo_quad, &g_vbo_quad_cap, frame->quad_verts, bytes);
    }
    if (frame->poly_vert_count > 0 && frame->poly_verts) {
        GLsizeiptr bytes = (GLsizeiptr)frame->poly_vert_count * (GLsizeiptr)sizeof(OmeGpuPolyVertex);
        upload_stream_vbo(g_vbo_poly, &g_vbo_poly_cap, frame->poly_verts, bytes);
    }

    GL(BindFramebuffer)(GL_FRAMEBUFFER, g_fbo_canvas);
    GL(Viewport)(0, 0, cw, ch);
    GL(Disable)(GL_SCISSOR_TEST);

    // Clear canvas FBO if starting clean (or freshly allocated/resized, or whole-screen transition)
    int is_transition = (frame->transition_kind != OME_TRANS_NONE);
    if (canvas_created == 1 || is_transition || !frame->preserve_existing) {
        if (frame->background_rgb != 0) {
            float br = ((frame->background_rgb >> 16) & 0xffu) / 255.0f;
            float bg = ((frame->background_rgb >> 8) & 0xffu) / 255.0f;
            float bb = (frame->background_rgb & 0xffu) / 255.0f;
            GL(ClearColor)(br, bg, bb, 1.0f);
        } else {
            GL(ClearColor)(0.0f, 0.0f, 0.0f, 0.0f);
        }
        GL(Clear)(GL_COLOR_BUFFER_BIT);
    }

    // 1. Render main frame items (or transition Source items) into persistent g_fbo_canvas
    execute_cmds(frame->cmds, 0, frame->cmd_count, cw, ch);

    // 2. Whole-screen transitions (Fade / Patterned reveal) via lazy g_fbo_trans
    if (frame->transition_kind == OME_TRANS_FADE || frame->transition_kind == OME_TRANS_PATTERNED) {
        if (ensure_fbo(&g_fbo_trans, &g_tex_trans, &g_trans_w, &g_trans_h, cw, ch) >= 0) {
            GL(BindFramebuffer)(GL_FRAMEBUFFER, g_fbo_trans);
            GL(Viewport)(0, 0, cw, ch);
            GL(Disable)(GL_SCISSOR_TEST);

            float or_ = ((frame->transition_overlay_rgb >> 16) & 0xffu) / 255.0f;
            float og  = ((frame->transition_overlay_rgb >> 8) & 0xffu) / 255.0f;
            float ob  = (frame->transition_overlay_rgb & 0xffu) / 255.0f;
            GL(ClearColor)(or_, og, ob, 1.0f);
            GL(Clear)(GL_COLOR_BUFFER_BIT);

            execute_cmds(frame->cmds, frame->cmd_count, frame->target_cmd_count, cw, ch);

            // Composite flattened target (g_tex_trans) onto source (g_fbo_canvas)
            GL(BindFramebuffer)(GL_FRAMEBUFFER, g_fbo_canvas);
            GL(Viewport)(0, 0, cw, ch);

            if (frame->transition_kind == OME_TRANS_PATTERNED) {
                if (frame->reveal_rect_count > 0 && frame->reveal_rects) {
                    draw_reveal_rects_batched(frame->reveal_rects, frame->reveal_rect_count, g_tex_trans, cw, ch);
                }
            } else {
                // OME_TRANS_FADE: target = source * (1 - alpha/256) + target * (alpha/256), dst.a = 1.0
                int alpha = frame->transition_alpha;
                if (alpha >= 256) {
                    GL(Disable)(GL_BLEND);
                    blit_fullscreen(g_tex_trans, g_sampler_nearest, 0, cw, ch, 0.0f, 1);
                } else if (alpha > 0) {
                    GL(Enable)(GL_BLEND);
                    GL(BlendEquation)(GL_FUNC_ADD);
                    GL(BlendColor)(0.0f, 0.0f, 0.0f, (GLfloat)alpha / 256.0f);
                    GL(BlendFuncSeparate)(GL_CONSTANT_ALPHA, GL_ONE_MINUS_CONSTANT_ALPHA, GL_ONE, GL_ZERO);
                    blit_fullscreen(g_tex_trans, g_sampler_nearest, 0, cw, ch, 0.0f, 1);
                }
            }
            // Discard transient transition FBO contents so TBDR GPUs skip unnecessary DRAM tile store/reload.
            invalidate_fbo_color(g_fbo_trans);
        }
    }

    // 3. GPU Mosaic post-pass (if mosaic_dot > 1)
    if (frame->transition_mosaic_dot > 1) {
        if (ensure_fbo(&g_fbo_trans, &g_tex_trans, &g_trans_w, &g_trans_h, cw, ch) >= 0) {
            GL(BindFramebuffer)(GL_FRAMEBUFFER, g_fbo_trans);
            invalidate_bound_fbo_color();
            GL(Viewport)(0, 0, cw, ch);
            GL(Disable)(GL_SCISSOR_TEST);
            GL(Disable)(GL_BLEND);
            blit_fullscreen(g_tex_canvas, g_sampler_nearest, 0, cw, ch,
                            (float)frame->transition_mosaic_dot, 0);
            // Zero-copy swap so g_fbo_canvas/g_tex_canvas holds the mosaicked image
            GLuint tmp_fbo = g_fbo_canvas; g_fbo_canvas = g_fbo_trans; g_fbo_trans = tmp_fbo;
            GLuint tmp_tex = g_tex_canvas; g_tex_canvas = g_tex_trans; g_tex_trans = tmp_tex;
            invalidate_fbo_color(g_fbo_trans);
        }
    }

    GL(BindFramebuffer)(GL_FRAMEBUFFER, 0);
    g_has_canvas_frame = 1;
}

int gpu_gl_present(int win_w, int win_h, int vp_x, int vp_y, int vp_w, int vp_h) {
    if (!g_initialized || win_w <= 0 || win_h <= 0) return !g_initialized ? -1 : 0;
    if (gpu_gl_check_context_lost()) return -1;

#ifdef EUSHULLY_IOS
    SDL_SysWMinfo info;
    SDL_VERSION(&info.version);
    if (!SDL_GetWindowWMInfo(SDL_GL_GetCurrentWindow(), &info) ||
            info.subsystem != SDL_SYSWM_UIKIT || !info.info.uikit.framebuffer) return -1;
    GL(BindFramebuffer)(GL_FRAMEBUFFER, info.info.uikit.framebuffer);
    GL(BindRenderbuffer)(GL_RENDERBUFFER, info.info.uikit.colorbuffer);
#else
    GL(BindFramebuffer)(GL_FRAMEBUFFER, 0);
#endif
    GL(Disable)(GL_SCISSOR_TEST);
    GL(Disable)(GL_BLEND);

    // Clear full window (letterbox bars) to opaque black
    GL(Viewport)(0, 0, win_w, win_h);
    GL(ClearColor)(0.0f, 0.0f, 0.0f, 1.0f);
    GL(Clear)(GL_COLOR_BUFFER_BIT);

    if (!g_has_canvas_frame || g_tex_canvas == 0 || vp_w <= 0 || vp_h <= 0) return 0;

    // Default framebuffer has Y=0 at bottom; convert top-down SDL viewport to OpenGL bottom-up
    int gl_vp_y = win_h - (vp_y + vp_h);
    GL(Viewport)(vp_x, gl_vp_y, vp_w, vp_h);

    GLuint sampler = (vp_w == g_canvas_w && vp_h == g_canvas_h) ? g_sampler_nearest : g_sampler_linear;
    blit_fullscreen(g_tex_canvas, sampler, /*flip_y=*/1, g_canvas_w, g_canvas_h, 0.0f, /*force_opaque=*/1);
    return 0;
}

int gpu_gl_read_canvas(uint8_t* out_rgba, int w, int h) {
    if (!g_initialized || !g_has_canvas_frame || !out_rgba || SDL_GL_GetCurrentContext() == NULL) return -1;
    if (w != g_canvas_w || h != g_canvas_h || g_fbo_canvas == 0) return -1;

    GL(BindFramebuffer)(GL_FRAMEBUFFER, g_fbo_canvas);
    GL(PixelStorei)(GL_PACK_ALIGNMENT, 4);
    // Because FBO row 0 == canvas top row (y=0), glReadPixels returns top-down RGBA8 directly!
    GL(ReadPixels)(0, 0, w, h, GL_RGBA, GL_UNSIGNED_BYTE, out_rgba);
    GL(BindFramebuffer)(GL_FRAMEBUFFER, 0);
    return 0;
}
