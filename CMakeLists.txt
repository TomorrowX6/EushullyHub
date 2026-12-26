cmake_minimum_required(VERSION 3.22)

if (CMAKE_VERSION VERSION_GREATER_EQUAL "3.24.0")
  cmake_policy(SET CMP0135 NEW)
endif()

project(eushullyhub-android)

include(ExternalProject)
include(ProcessorCount)
ProcessorCount(BUILD_NPROC)
if(NOT BUILD_NPROC OR BUILD_NPROC EQUAL 0)
  set(BUILD_NPROC 4)
endif()

set(stagingDir ${CMAKE_CURRENT_BINARY_DIR}/stage)
set(androidProjectDir ${CMAKE_CURRENT_LIST_DIR}/project)
set(OME_ENGINE_LIB "" CACHE FILEPATH "Path to Android arm64-v8a libome_engine.so")

if(NOT OME_ENGINE_LIB OR NOT EXISTS "${OME_ENGINE_LIB}")
  message(FATAL_ERROR "OME_ENGINE_LIB must point to a built libome_engine.so for ${CMAKE_ANDROID_ARCH_ABI}")
endif()

set(COMMON_CMAKE_ARGS
  -DCMAKE_BUILD_TYPE=${CMAKE_BUILD_TYPE}
  -DCMAKE_TOOLCHAIN_FILE=${CMAKE_TOOLCHAIN_FILE}
  -DCMAKE_FIND_ROOT_PATH=${stagingDir}
  -DCMAKE_ANDROID_ARCH_ABI=${CMAKE_ANDROID_ARCH_ABI}
  -DANDROID_PLATFORM=${ANDROID_PLATFORM}
  -DCMAKE_STAGING_PREFIX:PATH=${stagingDir}
  -DCMAKE_INSTALL_PREFIX:PATH=${stagingDir}
  -DANDROID_USE_LEGACY_TOOLCHAIN_FILE=OFF
  -DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON
  -DCMAKE_POLICY_VERSION_MINIMUM=3.5
  -DCMAKE_POLICY_DEFAULT_CMP0069=NEW
  -DCMAKE_POLICY_DEFAULT_CMP0057=NEW
)

ExternalProject_Add(
  libogg
  URL https://github.com/xiph/ogg/releases/download/v1.3.5/libogg-1.3.5.tar.xz
  URL_HASH SHA1=5a368421a636f7faa4c2f662857cb507dffd7c99
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DBUILD_SHARED_LIBS=OFF
             -DINSTALL_DOCS=OFF
)

ExternalProject_Add(
  libvorbis
  URL https://github.com/xiph/vorbis/releases/download/v1.3.7/libvorbis-1.3.7.tar.xz
  URL_HASH SHA1=0a2dd71a999656b8091506839e8007a61a8fda1f
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DBUILD_SHARED_LIBS=OFF
)
ExternalProject_Add_StepDependencies(libvorbis configure libogg)

ExternalProject_Add(
  freetype
  URL https://downloads.sourceforge.net/project/freetype/freetype2/2.13.3/freetype-2.13.3.tar.xz
      https://download.savannah.gnu.org/releases/freetype/freetype-2.13.3.tar.xz
  URL_HASH SHA256=0550350666d427c74daeb85d5ac7bb353acba5f76956395995311a9c6f063289
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DBUILD_SHARED_LIBS=OFF
             -DFT_DISABLE_HARFBUZZ=ON
             -DFT_DISABLE_BZIP2=ON
             -DFT_DISABLE_PNG=ON
             -DFT_DISABLE_BROTLI=ON
             -DFT_DISABLE_ZLIB=OFF
)

ExternalProject_Add(
  xz
  URL https://github.com/tukaani-project/xz/releases/download/v5.8.4/xz-5.8.4.tar.xz
      https://downloads.sourceforge.net/project/lzmautils/xz-5.8.4.tar.xz
  URL_HASH SHA256=4ce24038fd4221e0d13bc1a2de7a4db56e90b92b3bf75321f6c14be73f65de4b
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DBUILD_SHARED_LIBS=OFF
             -DXZ_TOOL_XZ=OFF
             -DXZ_TOOL_XZDEC=OFF
             -DXZ_TOOL_LZMADEC=OFF
             -DXZ_TOOL_LZMAINFO=OFF
             -DXZ_TOOL_SCRIPTS=OFF
             -DXZ_DOC=OFF
             -DXZ_NLS=OFF
)

ExternalProject_Add(
  libarchive
  URL https://github.com/libarchive/libarchive/releases/download/v3.8.11/libarchive-3.8.11.tar.xz
  URL_HASH SHA256=a3dc0872b1b39da34dc18ef1b944f0f11ffd37425d70ae04be679279f1cf43d2
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DBUILD_SHARED_LIBS=OFF
             -DENABLE_TAR=OFF
             -DENABLE_CPIO=OFF
             -DENABLE_CAT=OFF
             -DENABLE_UNZIP=OFF
             -DENABLE_TEST=OFF
             -DENABLE_OPENSSL=OFF
             -DENABLE_NETTLE=OFF
             -DENABLE_MBEDTLS=OFF
             -DENABLE_LIBB2=OFF
             -DENABLE_LZ4=OFF
             -DENABLE_LZO=OFF
             -DENABLE_ZSTD=OFF
             -DENABLE_BZip2=OFF
             -DENABLE_LIBXML2=OFF
             -DENABLE_EXPAT=OFF
             -DENABLE_PCREPOSIX=OFF
             -DENABLE_PCRE2POSIX=OFF
             -DENABLE_ICONV=OFF
             -DENABLE_ACL=OFF
             -DENABLE_XATTR=OFF
             -DENABLE_LZMA=ON
             -DENABLE_ZLIB=ON
)
ExternalProject_Add_StepDependencies(libarchive configure xz)

ExternalProject_Add(
  SDL2
  URL https://github.com/libsdl-org/SDL/releases/download/release-2.30.9/SDL2-2.30.9.tar.gz
  URL_HASH SHA1=9403df0573d47f62f2de074b582b87576bb4abbc
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DSDL_SHARED=ON
             -DSDL_STATIC=OFF
             -DSDL_TEST=OFF
             -DSDL_TESTS=OFF
             "-DCMAKE_SHARED_LINKER_FLAGS=-Wl,-z,max-page-size=16384"
)

ExternalProject_Add(
  archive_jni
  SOURCE_DIR ${CMAKE_CURRENT_LIST_DIR}/native/archive_jni
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
  BUILD_ALWAYS YES
)
ExternalProject_Add_StepDependencies(archive_jni configure libarchive)

ExternalProject_Add(
  mbedtls
  URL https://github.com/Mbed-TLS/mbedtls/releases/download/mbedtls-3.6.3/mbedtls-3.6.3.tar.bz2
  URL_HASH SHA256=64cd73842cdc05e101172f7b437c65e7312e476206e1dbfd644433d11bc56327
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DCMAKE_INSTALL_LIBDIR=lib
             -DENABLE_TESTING=OFF
             -DENABLE_PROGRAMS=OFF
             -DUSE_SHARED_MBEDTLS_LIBRARY=OFF
             -DUSE_STATIC_MBEDTLS_LIBRARY=ON
             -DMBEDTLS_FATAL_WARNINGS=OFF
)

ExternalProject_Add(
  libsmb2
  URL https://github.com/sahlberg/libsmb2/archive/refs/tags/libsmb2-7.0.0.tar.gz
  URL_HASH SHA256=494c238c7b067781d5ceaa89bb588add88d3e6ad3733fb1f65d296ac23fc5590
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DLIB_SUFFIX=
             -DBUILD_SHARED_LIBS=OFF
             -DENABLE_EXAMPLES=OFF
             -DENABLE_UTILS=OFF
             -DENABLE_LIBKRB5=OFF
             -DENABLE_GSSAPI=OFF
             -DENABLE_LIBDCERPC=OFF
             -DENABLE_LIBQUIC=OFF
             -DENABLE_RDMA=OFF
             -DENABLE_OPENSSL=OFF
)

ExternalProject_Add(
  libnfs
  URL https://github.com/sahlberg/libnfs/archive/refs/tags/libnfs-8.0.1.tar.gz
  URL_HASH SHA256=03653086471ceddd846077151adc6fda9ebc47118010a196e27f4f2e3e5e32f0
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DCMAKE_INSTALL_LIBDIR=lib
             -DBUILD_SHARED_LIBS=OFF
             -DENABLE_TESTS=OFF
             -DENABLE_DOCUMENTATION=OFF
             -DENABLE_UTILS=OFF
             -DENABLE_EXAMPLES=OFF
             -DENABLE_MULTITHREADING=OFF
             -DENABLE_NFS4_2=ON
             -DENABLE_TLS=OFF
)

ExternalProject_Add(
  libssh2
  URL https://github.com/libssh2/libssh2/releases/download/libssh2-1.11.1/libssh2-1.11.1.tar.xz
  URL_HASH SHA256=9954cb54c4f548198a7cbebad248bdc87dd64bd26185708a294b2b50771e3769
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_POSITION_INDEPENDENT_CODE=ON
             -DCMAKE_INSTALL_LIBDIR=lib
             -DBUILD_STATIC_LIBS=ON
             -DBUILD_SHARED_LIBS=OFF
             -DBUILD_EXAMPLES=OFF
             -DBUILD_TESTING=OFF
             -DENABLE_ZLIB_COMPRESSION=OFF
             -DCRYPTO_BACKEND=mbedTLS
             -DMBEDTLS_INCLUDE_DIR=${stagingDir}/include
             -DMBEDCRYPTO_LIBRARY=${stagingDir}/lib/libmbedcrypto.a
)
ExternalProject_Add_StepDependencies(libssh2 configure mbedtls)

ExternalProject_Add(
  sync_jni
  SOURCE_DIR ${CMAKE_CURRENT_LIST_DIR}/native/sync_jni
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DCMAKE_C_VISIBILITY_PRESET=hidden
             -DCMAKE_VISIBILITY_INLINES_HIDDEN=ON
  BUILD_ALWAYS YES
)
ExternalProject_Add_StepDependencies(sync_jni configure libsmb2 libnfs libssh2 mbedtls)

get_filename_component(NDK_LLVM_BIN "${CMAKE_C_COMPILER}" DIRECTORY)
get_filename_component(NDK_LLVM_ROOT "${NDK_LLVM_BIN}" DIRECTORY)
string(REGEX REPLACE "^android-" "" FFMPEG_ANDROID_API "${ANDROID_PLATFORM}")
if(NOT FFMPEG_ANDROID_API)
  set(FFMPEG_ANDROID_API "26")
endif()

if(CMAKE_ANDROID_ARCH_ABI STREQUAL "arm64-v8a")
  set(FFMPEG_ARCH "aarch64")
  set(FFMPEG_TRIPLE "aarch64-linux-android")
elseif(CMAKE_ANDROID_ARCH_ABI STREQUAL "armeabi-v7a")
  set(FFMPEG_ARCH "arm")
  set(FFMPEG_TRIPLE "armv7a-linux-androideabi")
elseif(CMAKE_ANDROID_ARCH_ABI STREQUAL "x86_64")
  set(FFMPEG_ARCH "x86_64")
  set(FFMPEG_TRIPLE "x86_64-linux-android")
else()
  message(FATAL_ERROR "Unsupported ABI for ffmpeg: ${CMAKE_ANDROID_ARCH_ABI}")
endif()

set(FFMPEG_CC "${NDK_LLVM_BIN}/${FFMPEG_TRIPLE}${FFMPEG_ANDROID_API}-clang")
set(FFMPEG_SYSROOT "${NDK_LLVM_ROOT}/sysroot")

set(OME_MOVIE_SOURCE_DIR "${CMAKE_CURRENT_LIST_DIR}/openmaid/native/ome_movie_ffmpeg")
file(READ "${OME_MOVIE_SOURCE_DIR}/ffmpeg-source.json" FFMPEG_SOURCE_PIN)
string(JSON FFMPEG_URL GET "${FFMPEG_SOURCE_PIN}" url)
string(JSON FFMPEG_SHA256 GET "${FFMPEG_SOURCE_PIN}" sha256)

ExternalProject_Add(
  ffmpeg
  URL "${FFMPEG_URL}"
  URL_HASH "SHA256=${FFMPEG_SHA256}"
  CONFIGURE_COMMAND <SOURCE_DIR>/configure
    --prefix=${stagingDir}
    --enable-cross-compile
    --arch=${FFMPEG_ARCH}
    --target-os=android
    --cc=${FFMPEG_CC}
    --as=${FFMPEG_CC}
    --ld=${FFMPEG_CC}
    --ar=${NDK_LLVM_BIN}/llvm-ar
    --ranlib=${NDK_LLVM_BIN}/llvm-ranlib
    --nm=${NDK_LLVM_BIN}/llvm-nm
    --strip=${NDK_LLVM_BIN}/llvm-strip
    --sysroot=${FFMPEG_SYSROOT}
    --enable-static
    --disable-shared
    --enable-pic
    --disable-everything
    --disable-programs
    --disable-doc
    --disable-avdevice
    --disable-avfilter
    --disable-debug
    --disable-network
    --disable-autodetect
    --disable-zlib
    --disable-bzlib
    --disable-lzma
    --disable-iconv
    --disable-vulkan
    --enable-avformat
    --enable-avcodec
    --enable-avutil
    --enable-swscale
    --enable-swresample
    --enable-demuxer=mpegps,mpegvideo
    --enable-parser=mpegvideo,mpegaudio
    --enable-decoder=mpeg1video,mpeg2video,mp1,mp1float,mp2,mp2float,mp3,mp3float,wmav1,wmav2,wmapro
    "--extra-cflags=-fPIC -O2 -ffunction-sections -fdata-sections"
  BUILD_COMMAND make -j${BUILD_NPROC}
  INSTALL_COMMAND make install
)

ExternalProject_Add(
  ome_movie_ffmpeg
  SOURCE_DIR ${CMAKE_CURRENT_LIST_DIR}/native/ome_movie_ffmpeg
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
  BUILD_ALWAYS YES
)
ExternalProject_Add_StepDependencies(ome_movie_ffmpeg configure ffmpeg)

ExternalProject_Add(
  eushully_sdl
  SOURCE_DIR ${CMAKE_CURRENT_LIST_DIR}/native/eushully_sdl
  CMAKE_ARGS ${COMMON_CMAKE_ARGS}
             -DOME_ENGINE_LIB=${OME_ENGINE_LIB}
  BUILD_ALWAYS YES
)
ExternalProject_Add_StepDependencies(eushully_sdl configure SDL2 freetype libvorbis ffmpeg)

install(
  FILES ${stagingDir}/lib/libeushully_sdl.so
        ${stagingDir}/lib/libSDL2.so
        ${stagingDir}/lib/libarchive_jni.so
        ${stagingDir}/lib/libsync_jni.so
        ${stagingDir}/lib/libome_movie_ffmpeg.so
        ${OME_ENGINE_LIB}
  DESTINATION ${androidProjectDir}/app/src/main/jniLibs/${CMAKE_ANDROID_ARCH_ABI})
