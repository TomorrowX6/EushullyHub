cmake_minimum_required(VERSION 3.16)
project(ome_movie_ffmpeg C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)

set(OME_MOVIE_SOURCE_DIR "${CMAKE_CURRENT_LIST_DIR}/../../openmaid/native/ome_movie_ffmpeg")

find_library(AVFORMAT_LIB NAMES avformat PATHS "${CMAKE_FIND_ROOT_PATH}/lib" "${CMAKE_INSTALL_PREFIX}/lib" NO_DEFAULT_PATH REQUIRED)
find_library(AVCODEC_LIB NAMES avcodec PATHS "${CMAKE_FIND_ROOT_PATH}/lib" "${CMAKE_INSTALL_PREFIX}/lib" NO_DEFAULT_PATH REQUIRED)
find_library(SWSCALE_LIB NAMES swscale PATHS "${CMAKE_FIND_ROOT_PATH}/lib" "${CMAKE_INSTALL_PREFIX}/lib" NO_DEFAULT_PATH REQUIRED)
find_library(SWRESAMPLE_LIB NAMES swresample PATHS "${CMAKE_FIND_ROOT_PATH}/lib" "${CMAKE_INSTALL_PREFIX}/lib" NO_DEFAULT_PATH REQUIRED)
find_library(AVUTIL_LIB NAMES avutil PATHS "${CMAKE_FIND_ROOT_PATH}/lib" "${CMAKE_INSTALL_PREFIX}/lib" NO_DEFAULT_PATH REQUIRED)

add_library(ome_movie_ffmpeg SHARED
    "${OME_MOVIE_SOURCE_DIR}/ome_movie.c"
)

target_include_directories(ome_movie_ffmpeg PRIVATE
    "${OME_MOVIE_SOURCE_DIR}"
    "${CMAKE_FIND_ROOT_PATH}/include"
    "${CMAKE_INSTALL_PREFIX}/include"
)

target_compile_options(ome_movie_ffmpeg PRIVATE
    -O2
    -fvisibility=hidden
    -ffunction-sections
    -fdata-sections
)

if(ANDROID)
    target_link_options(ome_movie_ffmpeg PRIVATE
        "-Wl,-z,max-page-size=16384"
        "-Wl,-soname,libome_movie_ffmpeg.so"
        "-Wl,--exclude-libs,ALL"
        "-Wl,--gc-sections"
    )
else()
    target_link_options(ome_movie_ffmpeg PRIVATE
        "-Wl,--exclude-libs,ALL"
        "-Wl,--gc-sections"
    )
endif()

target_link_libraries(ome_movie_ffmpeg PRIVATE
    "${AVFORMAT_LIB}"
    "${AVCODEC_LIB}"
    "${SWSCALE_LIB}"
    "${SWRESAMPLE_LIB}"
    "${AVUTIL_LIB}"
    m
)

install(TARGETS ome_movie_ffmpeg LIBRARY DESTINATION lib)
