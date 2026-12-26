cmake_minimum_required(VERSION 3.24)
project(eushully-ios-dependencies LANGUAGES C CXX)
if(NOT CMAKE_SYSTEM_NAME STREQUAL "iOS" OR NOT EUSHULLY_STAGE)
    message(FATAL_ERROR "Select the iOS SDK and stage with build-native.sh")
endif()

include(ExternalProject)
set(common
    -DCMAKE_SYSTEM_NAME=iOS
    -DCMAKE_SYSTEM_PROCESSOR=arm64
    -DCMAKE_OSX_SYSROOT=${CMAKE_OSX_SYSROOT}
    -DCMAKE_OSX_ARCHITECTURES=${CMAKE_OSX_ARCHITECTURES}
    -DCMAKE_OSX_DEPLOYMENT_TARGET=${CMAKE_OSX_DEPLOYMENT_TARGET}
    -DCMAKE_BUILD_TYPE=${CMAKE_BUILD_TYPE}
    -DCMAKE_INSTALL_PREFIX=${EUSHULLY_STAGE}
    -DCMAKE_STAGING_PREFIX=${EUSHULLY_STAGE}
    -DCMAKE_PREFIX_PATH=${EUSHULLY_STAGE}
    -DCMAKE_FIND_ROOT_PATH=${EUSHULLY_STAGE}
    -DCMAKE_FIND_ROOT_PATH_MODE_LIBRARY=ONLY
    -DCMAKE_FIND_ROOT_PATH_MODE_INCLUDE=ONLY
    -DCMAKE_FIND_ROOT_PATH_MODE_PACKAGE=ONLY
    -DCMAKE_POLICY_VERSION_MINIMUM=3.5
    -DBUILD_SHARED_LIBS=OFF
    -DBUILD_TESTING=OFF)

function(dependency name)
    cmake_parse_arguments(PARSE_ARGV 1 dep "" "URL_HASH" "URL;CMAKE_ARGS")
    ExternalProject_Add(${name} URL ${dep_URL} URL_HASH ${dep_URL_HASH}
        CMAKE_ARGS ${common} ${dep_CMAKE_ARGS})
endfunction()

dependency(SDL2 URL https://www.libsdl.org/release/SDL2-2.30.9.tar.gz
    URL_HASH SHA1=9403df0573d47f62f2de074b582b87576bb4abbc
    CMAKE_ARGS
    -DSDL_SHARED=OFF -DSDL_STATIC=ON -DSDL_TEST=OFF -DSDL_TESTS=OFF)
ExternalProject_Add_Step(SDL2 eushully_uikit_resize_patch
    COMMAND ${CMAKE_COMMAND} -DSOURCE_DIR=<SOURCE_DIR>
        -P ${CMAKE_CURRENT_LIST_DIR}/patch-sdl-uikit-resize.cmake
    DEPENDEES patch DEPENDERS configure
    DEPENDS ${CMAKE_CURRENT_LIST_DIR}/patch-sdl-uikit-resize.cmake)
ExternalProject_Add(freetype
    GIT_REPOSITORY https://github.com/freetype/freetype.git
    GIT_TAG VER-2-15-0 GIT_SHALLOW TRUE
    CMAKE_ARGS ${common} -DFT_DISABLE_HARFBUZZ=ON -DFT_DISABLE_BROTLI=ON
        -DFT_DISABLE_BZIP2=ON -DFT_DISABLE_PNG=ON)
dependency(libogg URL https://downloads.xiph.org/releases/ogg/libogg-1.3.5.tar.xz
    URL_HASH SHA1=5a368421a636f7faa4c2f662857cb507dffd7c99)
dependency(libvorbis URL https://github.com/xiph/vorbis/releases/download/v1.3.7/libvorbis-1.3.7.tar.xz
    https://downloads.xiph.org/releases/vorbis/libvorbis-1.3.7.tar.xz
    URL_HASH SHA1=0a2dd71a999656b8091506839e8007a61a8fda1f)
ExternalProject_Add_StepDependencies(libvorbis configure libogg)
dependency(xz URL https://github.com/tukaani-project/xz/releases/download/v5.8.4/xz-5.8.4.tar.xz
    https://downloads.sourceforge.net/project/lzmautils/xz-5.8.4.tar.xz
    URL_HASH SHA256=4ce24038fd4221e0d13bc1a2de7a4db56e90b92b3bf75321f6c14be73f65de4b
    CMAKE_ARGS
    -DXZ_TOOL_XZ=OFF -DXZ_TOOL_XZDEC=OFF -DXZ_TOOL_LZMADEC=OFF -DXZ_TOOL_LZMAINFO=OFF
    -DXZ_TOOL_SCRIPTS=OFF -DXZ_DOC=OFF -DXZ_NLS=OFF)
dependency(libarchive URL https://github.com/libarchive/libarchive/releases/download/v3.8.11/libarchive-3.8.11.tar.xz
    https://www.libarchive.org/downloads/libarchive-3.8.11.tar.xz
    URL_HASH SHA256=a3dc0872b1b39da34dc18ef1b944f0f11ffd37425d70ae04be679279f1cf43d2
    CMAKE_ARGS
    -DENABLE_TAR=OFF -DENABLE_CPIO=OFF -DENABLE_CAT=OFF -DENABLE_UNZIP=OFF
    -DENABLE_TEST=OFF -DENABLE_OPENSSL=OFF -DENABLE_NETTLE=OFF -DENABLE_MBEDTLS=OFF
    -DENABLE_LIBB2=OFF -DENABLE_LZ4=OFF -DENABLE_LZO=OFF -DENABLE_ZSTD=OFF
    -DENABLE_BZip2=OFF -DENABLE_LIBXML2=OFF -DENABLE_EXPAT=OFF -DENABLE_ICONV=OFF
    -DENABLE_PCREPOSIX=OFF -DENABLE_PCRE2POSIX=OFF
    -DENABLE_ACL=OFF -DENABLE_XATTR=OFF -DENABLE_LZMA=ON)
ExternalProject_Add_StepDependencies(libarchive configure xz)
dependency(mbedtls
    URL https://github.com/Mbed-TLS/mbedtls/releases/download/mbedtls-3.6.3/mbedtls-3.6.3.tar.bz2
    URL_HASH SHA256=64cd73842cdc05e101172f7b437c65e7312e476206e1dbfd644433d11bc56327
    CMAKE_ARGS
    -DCMAKE_INSTALL_LIBDIR=lib
    -DENABLE_TESTING=OFF -DENABLE_PROGRAMS=OFF
    -DUSE_SHARED_MBEDTLS_LIBRARY=OFF -DUSE_STATIC_MBEDTLS_LIBRARY=ON
    -DMBEDTLS_FATAL_WARNINGS=OFF)
dependency(libsmb2
    URL https://github.com/sahlberg/libsmb2/archive/refs/tags/libsmb2-7.0.0.tar.gz
    URL_HASH SHA256=494c238c7b067781d5ceaa89bb588add88d3e6ad3733fb1f65d296ac23fc5590
    CMAKE_ARGS
    -DLIB_SUFFIX= -DENABLE_EXAMPLES=OFF -DENABLE_UTILS=OFF
    -DENABLE_LIBKRB5=OFF -DENABLE_GSSAPI=OFF -DENABLE_LIBDCERPC=OFF
    -DENABLE_LIBQUIC=OFF -DENABLE_RDMA=OFF -DENABLE_OPENSSL=OFF)
dependency(libnfs
    URL https://github.com/sahlberg/libnfs/archive/refs/tags/libnfs-8.0.1.tar.gz
    URL_HASH SHA256=03653086471ceddd846077151adc6fda9ebc47118010a196e27f4f2e3e5e32f0
    CMAKE_ARGS
    -DCMAKE_INSTALL_LIBDIR=lib -DENABLE_TESTS=OFF -DENABLE_DOCUMENTATION=OFF
    -DENABLE_UTILS=OFF -DENABLE_EXAMPLES=OFF -DENABLE_MULTITHREADING=OFF
    -DENABLE_NFS4_2=ON -DENABLE_TLS=OFF -DCMAKE_DISABLE_FIND_PACKAGE_GSSAPI=TRUE)
dependency(libssh2
    URL https://github.com/libssh2/libssh2/releases/download/libssh2-1.11.1/libssh2-1.11.1.tar.xz
    URL_HASH SHA256=9954cb54c4f548198a7cbebad248bdc87dd64bd26185708a294b2b50771e3769
    CMAKE_ARGS
    -DCMAKE_INSTALL_LIBDIR=lib -DBUILD_STATIC_LIBS=ON -DBUILD_EXAMPLES=OFF
    -DENABLE_ZLIB_COMPRESSION=OFF -DCRYPTO_BACKEND=mbedTLS
    -DMBEDTLS_INCLUDE_DIR=${EUSHULLY_STAGE}/include
    -DMBEDCRYPTO_LIBRARY=${EUSHULLY_STAGE}/lib/libmbedcrypto.a)
ExternalProject_Add_StepDependencies(libssh2 configure mbedtls)
ExternalProject_Add(alicehub_sync_transport
    SOURCE_DIR ${CMAKE_CURRENT_LIST_DIR}/../native/sync
    CMAKE_ARGS ${common}
        -DALICEHUB_SYNC_TLS_BACKEND=mbedTLS
        -DALICEHUB_SYNC_BUILD_SHARED=OFF
        -DALICEHUB_SYNC_INSTALL=ON
    BUILD_ALWAYS YES)
ExternalProject_Add_StepDependencies(alicehub_sync_transport configure mbedtls libsmb2 libnfs libssh2)

set(movie_source "${CMAKE_CURRENT_LIST_DIR}/../openmaid/native/ome_movie_ffmpeg")
file(READ "${movie_source}/ffmpeg-source.json" ffmpeg_pin)
string(JSON ffmpeg_url GET "${ffmpeg_pin}" url)
string(JSON ffmpeg_sha GET "${ffmpeg_pin}" sha256)
find_program(FFMPEG_MAKE make REQUIRED)
string(TOLOWER "${CMAKE_OSX_SYSROOT}" ffmpeg_sdk_path)
set(ffmpeg_target arm64-apple-ios${CMAKE_OSX_DEPLOYMENT_TARGET})
if(ffmpeg_sdk_path MATCHES "iphonesimulator")
    set(ffmpeg_sdk iphonesimulator)
    string(APPEND ffmpeg_target "-simulator")
else()
    set(ffmpeg_sdk iphoneos)
endif()
execute_process(COMMAND xcrun --sdk "${ffmpeg_sdk}" --show-sdk-path
    OUTPUT_VARIABLE ffmpeg_sysroot OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
ExternalProject_Add(ffmpeg
    URL "${ffmpeg_url}" URL_HASH "SHA256=${ffmpeg_sha}"
    CONFIGURE_COMMAND <SOURCE_DIR>/configure
        "--prefix=${EUSHULLY_STAGE}" --target-os=darwin --arch=aarch64 --enable-cross-compile
        "--cc=${CMAKE_C_COMPILER}" "--sysroot=${ffmpeg_sysroot}"
        "--extra-cflags=-target ${ffmpeg_target}" "--extra-ldflags=-target ${ffmpeg_target}"
        --disable-everything --disable-autodetect --disable-programs --disable-doc --disable-network
        --disable-avdevice --disable-avfilter --disable-debug --enable-static --disable-shared --enable-pic
        --enable-demuxer=mpegps,mpegvideo --enable-parser=mpegvideo,mpegaudio
        --enable-decoder=mpeg1video,mpeg2video,mp1,mp1float,mp2,mp2float,mp3,mp3float,wmav1,wmav2,wmapro
    BUILD_COMMAND "${FFMPEG_MAKE}" -j4
    INSTALL_COMMAND "${FFMPEG_MAKE}" install)
