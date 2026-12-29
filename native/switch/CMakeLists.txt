cmake_minimum_required(VERSION 3.26)
project(EushullyHubSwitch LANGUAGES C CXX)

if(NOT NINTENDO_SWITCH)
    message(FATAL_ERROR "Configure with devkitPro's aarch64-none-elf-cmake")
endif()
set(MONO_NX_SOURCE "" CACHE PATH "Pinned mono-nx source directory")
set(MONO_NX_SDK "" CACHE PATH "Unpacked mono-nx SDK")
set(SWITCH_ICON "" CACHE FILEPATH "256x256 Homebrew Menu JPEG icon")
if(NOT EXISTS "${MONO_NX_SOURCE}/native/shared/core.h" OR
   NOT IS_DIRECTORY "${MONO_NX_SDK}/dotnet_runtime" OR NOT EXISTS "${SWITCH_ICON}")
    message(FATAL_ERROR "Missing Switch build inputs; run native/switch/build.sh")
endif()

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(runtime "${MONO_NX_SDK}/dotnet_runtime/artifacts")
set(mono_obj "${runtime}/obj/mono/libnx.arm64.Debug")
set(mono_lib "${mono_obj}/out/lib")
set(native_lib "${runtime}/bin/native/net9.0-libnx-Debug-arm64")
set(icu "${MONO_NX_SDK}/icu/libnx")
set(mono_shared "${MONO_NX_SOURCE}/native/shared")
set(sdl_src "${CMAKE_CURRENT_SOURCE_DIR}/../eushully_sdl/src")

find_package(SDL2 REQUIRED CONFIG)
find_package(SDL2_ttf REQUIRED CONFIG)
find_package(Freetype REQUIRED)
find_library(VORBISFILE vorbisfile REQUIRED)
find_library(VORBIS vorbis REQUIRED)
find_library(OGG ogg REQUIRED)
find_path(VORBIS_INCLUDE_DIR vorbis/vorbisfile.h REQUIRED)

include(ExternalProject)
find_program(MAKE_EXECUTABLE make REQUIRED)
find_program(PATCH_EXECUTABLE patch REQUIRED)
set(ffmpeg "${CMAKE_CURRENT_BINARY_DIR}/ffmpeg")
set(ffmpeg_source https://ffmpeg.org/releases/ffmpeg-7.1.5.tar.xz CACHE STRING "FFmpeg source archive")
# devkitPro's prebuilt FFmpeg enables GPL components. Build only the LGPL xWMA decoders.
ExternalProject_Add(ffmpeg_wma
    URL "${ffmpeg_source}"
    URL_HASH SHA256=de668509caf9e35e3cd162473441fdb29538c6d96ed080292b3cf9e6fc5d558f
    DOWNLOAD_EXTRACT_TIMESTAMP TRUE
    PATCH_COMMAND "${PATCH_EXECUTABLE}" -p1 -i "${CMAKE_CURRENT_SOURCE_DIR}/ffmpeg-sysctl.patch"
    CONFIGURE_COMMAND <SOURCE_DIR>/configure
        --prefix=${ffmpeg} --arch=aarch64 --target-os=none --enable-cross-compile
        --cc=${CMAKE_C_COMPILER} --ar=${CMAKE_AR} --nm=${CMAKE_NM}
        --ranlib=${CMAKE_RANLIB} --strip=${CMAKE_STRIP}
        "--extra-cflags=-march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -fPIC -O2 -ffunction-sections -fdata-sections"
        "--extra-ldflags=-fPIE -specs=$ENV{DEVKITPRO}/libnx/switch.specs"
        "--extra-libs=-L$ENV{DEVKITPRO}/libnx/lib -lnx"
        --disable-everything --disable-autodetect --disable-programs --disable-doc
        --disable-avdevice --disable-avformat --disable-avfilter --disable-swscale --disable-swresample
        --disable-network --enable-pthreads --disable-runtime-cpudetect --disable-debug
        --disable-gpl --disable-shared --enable-static --enable-pic
        --enable-avcodec --enable-avutil --enable-decoder=wmav1,wmav2,wmapro
    BUILD_COMMAND "${MAKE_EXECUTABLE}" -j4
    INSTALL_COMMAND "${MAKE_EXECUTABLE}" install
    INSTALL_BYPRODUCTS "${ffmpeg}/lib/libavcodec.a" "${ffmpeg}/lib/libavutil.a")

add_executable(EushullyHub
    main.c mono_bridge.c mono_tls_fix.c switch_raster.c switch_codecs.c picker.c library.c preferences.c controller_profile.c runtime_menu.c rename_replace.c online.c modifiers.c diagnostics.c locale.c artwork.c webdav_sync.c
    "${sdl_src}/main_sdl.c" "${sdl_src}/audio_mixer.c" "${sdl_src}/font_ft.c"
    "${sdl_src}/gpu_gl.c" "${sdl_src}/keymap_vk.c"
    "${mono_shared}/core.c" "${mono_shared}/heap.c" "${mono_shared}/io_shims.c"
    "${mono_shared}/io_util.c" "${mono_shared}/dl_shim.c"
    "${mono_shared}/dl_shim_dotnet.c" "${mono_shared}/dl_shim_libnx.c"
    "${mono_shared}/third_party/ini/ini.c")
get_filename_component(repo_root "${CMAKE_CURRENT_SOURCE_DIR}/../.." ABSOLUTE)
find_program(PYTHON_EXECUTABLE python3 REQUIRED)
add_custom_command(OUTPUT "${CMAKE_CURRENT_BINARY_DIR}/online_catalog.h"
    COMMAND "${PYTHON_EXECUTABLE}" "${CMAKE_CURRENT_SOURCE_DIR}/gen_catalog.py" "${repo_root}" "${CMAKE_CURRENT_BINARY_DIR}/online_catalog.h"
    DEPENDS gen_catalog.py
        "${repo_root}/project/app/src/main/java/io/github/eushullyhub/GameCatalog.kt"
        "${repo_root}/project/app/src/main/java/io/github/eushullyhub/PartyModifierCatalog.kt"
        "${repo_root}/project/app/src/main/java/io/github/eushullyhub/ItemModifierCatalog.kt"
        "${repo_root}/project/app/src/main/res/values/strings.xml"
        "${repo_root}/project/app/src/main/res/values-ja/strings.xml"
        "${repo_root}/project/app/src/main/res/values-zh/strings.xml"
    VERBATIM)
target_sources(EushullyHub PRIVATE "${CMAKE_CURRENT_BINARY_DIR}/online_catalog.h")
target_include_directories(EushullyHub PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}" "${CMAKE_CURRENT_BINARY_DIR}" "${sdl_src}" "${mono_shared}"
    "${runtime}/bin/mono/libnx.arm64.Debug/include/mono-2.0" "${icu}/include"
    "${ffmpeg}/include" "${VORBIS_INCLUDE_DIR}")
target_compile_definitions(EushullyHub PRIVATE SDL_MAIN_HANDLED EUSHULLY_HAVE_FFMPEG=1 EUSHULLY_HAVE_LIBPNG=1 U_DISABLE_RENAMING=1)
target_compile_options(EushullyHub PRIVATE $<$<NOT:$<CONFIG:Debug>>:-O3> -march=armv8-a+crc+crypto -mtune=cortex-a57 -ffunction-sections -fdata-sections)
set_source_files_properties(mono_bridge.c PROPERTIES COMPILE_DEFINITIONS "EUSHULLY_BUILD_COMMIT=\"${EUSHULLY_BUILD_COMMIT}\"")
target_link_options(EushullyHub PRIVATE "-Wl,--wrap=SystemNative_Rename" "-Wl,--wrap=SystemNative_CopyFile" "-Wl,--gc-sections")
add_dependencies(EushullyHub ffmpeg_wma)
target_link_libraries(EushullyHub PRIVATE
    "-Wl,--start-group"
    "${native_lib}/libSystem.IO.Compression.Native.a"
    "${native_lib}/libSystem.Globalization.Native.a"
    "${native_lib}/libSystem.Native.a"
    "${icu}/lib/libicui18n.a" "${icu}/lib/libicuuc.a" "${icu}/lib/libicudata.a"
    "${mono_lib}/libmonosgen-2.0.a"
    "${mono_lib}/libmono-component-debugger-static.a"
    "${mono_lib}/libmono-component-diagnostics_tracing-stub-static.a"
    "${mono_lib}/libmono-component-hot_reload-stub-static.a"
    "${mono_lib}/libmono-component-marshal-ilgen-static.a"
    "${mono_obj}/_deps/fetchzlibng-build/libz.a"
    SDL2::SDL2-static SDL2_ttf::SDL2_ttf-static Freetype::Freetype
    "${VORBISFILE}" "${VORBIS}" "${OGG}"
    "${ffmpeg}/lib/libavcodec.a" "${ffmpeg}/lib/libavutil.a"
    curl SDL2_image png16 jpeg webp m pthread "-Wl,--end-group")

set(EUSHULLY_SWITCH_VERSION "" CACHE STRING "Version displayed by the Switch Homebrew Menu")
if(EUSHULLY_SWITCH_VERSION STREQUAL "")
    set(EUSHULLY_SWITCH_VERSION "0.5.25")
endif()
nx_generate_nacp(EushullyHub.nacp NAME "EushullyHub" AUTHOR "EushullyHub" VERSION "${EUSHULLY_SWITCH_VERSION}")
nx_create_nro(EushullyHub NACP EushullyHub.nacp ICON "${SWITCH_ICON}")
