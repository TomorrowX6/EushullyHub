#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

if [ -z "${ANDROID_NDK_HOME:-}" ]; then
    echo "You need to set ANDROID_NDK_HOME to point to your Android NDK." >&2
    exit 1
fi

DOTNET_BIN="${DOTNET_BIN:-$(command -v dotnet || echo /root/.dotnet/dotnet)}"
if [ ! -x "$DOTNET_BIN" ]; then
    echo "dotnet 10 SDK not found (checked $DOTNET_BIN)." >&2
    exit 1
fi

ABI_NAMES="${ABI_NAMES:-arm64-v8a}"
ANDROID_API_LEVEL="${ANDROID_API_LEVEL:-26}"
export CMAKE_BUILD_PARALLEL_LEVEL="${CMAKE_BUILD_PARALLEL_LEVEL:-4}"

NDK_LLVM_BIN="$(ls -d "${ANDROID_NDK_HOME}"/toolchains/llvm/prebuilt/*/bin | head -n 1)"
CLANG_BIN="${NDK_LLVM_BIN}/aarch64-linux-android${ANDROID_API_LEVEL}-clang"
LLVM_STRIP="${NDK_LLVM_BIN}/llvm-strip"
LLVM_OBJCOPY="${NDK_LLVM_BIN}/llvm-objcopy"

# 1. Ensure OpenMaid opcode metadata is generated
if [ ! -f "${ROOT_DIR}/openmaid/build/opcodes.json" ]; then
    (cd "${ROOT_DIR}/openmaid" && python3 -X utf8 tools/opcodes_build.py --build)
fi

for abi in ${ABI_NAMES}; do
    if [ "${abi}" != "arm64-v8a" ]; then
        echo "Unsupported ABI '${abi}' (currently arm64-v8a only)." >&2
        exit 1
    fi

    OME_OUT="${ROOT_DIR}/build/android-${abi}/ome_native"
    mkdir -p "${OME_OUT}"

    echo "==> Publishing OpenMaid NativeAOT engine (linux-bionic-arm64)..."
    PATH="${NDK_LLVM_BIN}:${PATH}" "${DOTNET_BIN}" publish \
        "${ROOT_DIR}/native/Ome.NativeHost/Ome.NativeHost.csproj" \
        -c Release \
        -r linux-bionic-arm64 \
        -o "${OME_OUT}" \
        -p:CppCompilerAndLinker="${CLANG_BIN}" \
        -p:ObjCopyName="${LLVM_OBJCOPY}" \
        -p:StripSymbols=false

    OME_SO="${OME_OUT}/libome_engine.so"
    if [ ! -f "${OME_SO}" ]; then
        echo "Expected ${OME_SO} after NativeAOT publish!" >&2
        exit 1
    fi

    echo "==> Building SDL2, FreeType2, Ogg/Vorbis, libarchive, archive_jni, sync_jni (mbedTLS/libsmb2/libnfs/libssh2), FFmpeg/ome_movie_ffmpeg, and eushully_sdl..."
    cmake -B "${ROOT_DIR}/build/android-${abi}/native" \
        -S "${ROOT_DIR}" \
        -GNinja \
        -DCMAKE_BUILD_TYPE=Release \
        -DCMAKE_ANDROID_ARCH_ABI="${abi}" \
        -DANDROID_PLATFORM="${ANDROID_API_LEVEL}" \
        -DANDROID_USE_LEGACY_TOOLCHAIN_FILE=OFF \
        -DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON \
        -DCMAKE_TOOLCHAIN_FILE="${ANDROID_NDK_HOME}/build/cmake/android.toolchain.cmake" \
        -DOME_ENGINE_LIB="${OME_SO}"

    ninja -C "${ROOT_DIR}/build/android-${abi}/native" install

    if [ -x "${LLVM_STRIP}" ] && [ -d "${ROOT_DIR}/project/app/src/main/jniLibs/${abi}" ]; then
        "${LLVM_STRIP}" --strip-unneeded "${ROOT_DIR}/project/app/src/main/jniLibs/${abi}"/*.so
    fi

    MOVIE_SO="${ROOT_DIR}/project/app/src/main/jniLibs/${abi}/libome_movie_ffmpeg.so"
    if [ ! -f "${MOVIE_SO}" ]; then
        echo "Expected ${MOVIE_SO} after Android native install!" >&2
        exit 1
    fi
    LLVM_NM="${NDK_LLVM_BIN}/llvm-nm"
    if [ -x "${LLVM_NM}" ]; then
        EXPORTED_SYMS="$("${LLVM_NM}" -D --defined-only "${MOVIE_SO}")"
        for sym in ome_movie_abi_version ome_movie_open ome_movie_seek ome_movie_decode_video ome_movie_decode_audio ome_movie_last_error ome_movie_close; do
            if ! printf '%s\n' "${EXPORTED_SYMS}" | grep -Eq "[[:space:]]${sym}\$"; then
                echo "Missing exported symbol '${sym}' in ${MOVIE_SO}" >&2
                exit 1
            fi
        done
    fi

    SYNC_SO="${ROOT_DIR}/project/app/src/main/jniLibs/${abi}/libsync_jni.so"
    if [ ! -f "${SYNC_SO}" ]; then
        echo "Expected ${SYNC_SO} after Android native install!" >&2
        exit 1
    fi
    if [ -x "${LLVM_NM}" ]; then
        SYNC_EXPORTED_SYMS="$("${LLVM_NM}" -D --defined-only "${SYNC_SO}")"
        for sym in \
            Java_io_github_eushullyhub_NativeSyncClient_nativeIsProtocolSupported \
            Java_io_github_eushullyhub_NativeSyncClient_nativeNormalizeUrl \
            Java_io_github_eushullyhub_NativeSyncClient_nativeTestConnection \
            Java_io_github_eushullyhub_NativeSyncClient_nativeOpenSession \
            Java_io_github_eushullyhub_NativeSyncClient_nativeCancelSession \
            Java_io_github_eushullyhub_NativeSyncClient_nativeCloseSession \
            Java_io_github_eushullyhub_NativeSyncClient_nativeEnsureDir \
            Java_io_github_eushullyhub_NativeSyncClient_nativeListDir \
            Java_io_github_eushullyhub_NativeSyncClient_nativeDownload \
            Java_io_github_eushullyhub_NativeSyncClient_nativeUpload \
            Java_io_github_eushullyhub_NativeSyncClient_nativeDelete; do
            if ! printf '%s\n' "${SYNC_EXPORTED_SYMS}" | grep -Eq "[[:space:]]${sym}\$"; then
                echo "Missing exported symbol '${sym}' in ${SYNC_SO}" >&2
                exit 1
            fi
        done
    fi
done

echo "==> Done! Native libraries installed to project/app/src/main/jniLibs/"
ls -lh "${ROOT_DIR}/project/app/src/main/jniLibs/arm64-v8a/"
