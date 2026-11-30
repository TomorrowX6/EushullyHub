cmake_minimum_required(VERSION 3.16)
project(eushully_sdl C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)

set(OME_ENGINE_LIB "" CACHE FILEPATH "Path to libome_engine.so")

set(EUSHULLY_SDL_SOURCES
    src/main_sdl.c
    src/audio_mixer.c
    src/font_ft.c
    src/gpu_gl.c
    src/keymap_vk.c
    src/android_bridge.c
)

if(ANDROID)
    add_library(eushully_sdl SHARED ${EUSHULLY_SDL_SOURCES})
    target_compile_definitions(eushully_sdl PRIVATE EUSHULLY_HAVE_FFMPEG=1)
    target_link_options(eushully_sdl PRIVATE
        "-Wl,-z,max-page-size=16384"
        "-Wl,--exclude-libs,libavcodec.a"
        "-Wl,--exclude-libs,libavutil.a"
    )

    find_library(LOG_LIB log)
    find_library(GLES3_LIB GLESv3 REQUIRED)
    find_package(SDL2 REQUIRED CONFIG)
    find_package(Freetype REQUIRED)

    target_include_directories(eushully_sdl PRIVATE
        ${CMAKE_PREFIX_PATH}/include
        ${CMAKE_FIND_ROOT_PATH}/include
        ${CMAKE_FIND_ROOT_PATH}/include/SDL2
        ${CMAKE_FIND_ROOT_PATH}/include/freetype2
    )

    find_library(VORBISFILE_LIB vorbisfile REQUIRED)
    find_library(VORBIS_LIB vorbis REQUIRED)
    find_library(OGG_LIB ogg REQUIRED)
    find_library(AVCODEC_LIB avcodec REQUIRED)
    find_library(AVUTIL_LIB avutil REQUIRED)

    target_link_libraries(eushully_sdl PRIVATE
        SDL2::SDL2
        Freetype::Freetype
        ${VORBISFILE_LIB}
        ${VORBIS_LIB}
        ${OGG_LIB}
        ${AVCODEC_LIB}
        ${AVUTIL_LIB}
        z
        ${OME_ENGINE_LIB}
        ${GLES3_LIB}
        ${LOG_LIB}
        m
    )

    install(TARGETS eushully_sdl LIBRARY DESTINATION lib)
else()
    find_package(PkgConfig REQUIRED)
    pkg_check_modules(SDL2 REQUIRED sdl2)
    pkg_check_modules(FREETYPE REQUIRED freetype2)
    pkg_check_modules(VORBISFILE REQUIRED vorbisfile)
    pkg_check_modules(AVCODEC libavcodec libavutil)

    add_executable(eushully-sdl ${EUSHULLY_SDL_SOURCES})
    target_include_directories(eushully-sdl PRIVATE
        ${SDL2_INCLUDE_DIRS}
        ${FREETYPE_INCLUDE_DIRS}
        ${VORBISFILE_INCLUDE_DIRS}
    )
    target_link_libraries(eushully-sdl PRIVATE
        ${SDL2_LIBRARIES}
        ${FREETYPE_LIBRARIES}
        ${VORBISFILE_LIBRARIES}
        ${OME_ENGINE_LIB}
        m
        pthread
        dl
    )
    if(AVCODEC_FOUND)
        target_compile_definitions(eushully-sdl PRIVATE EUSHULLY_HAVE_FFMPEG=1)
        target_include_directories(eushully-sdl PRIVATE ${AVCODEC_INCLUDE_DIRS})
        target_link_libraries(eushully-sdl PRIVATE ${AVCODEC_LIBRARIES})
    endif()
    if(OME_ENGINE_LIB)
        get_filename_component(OME_ENGINE_DIR "${OME_ENGINE_LIB}" DIRECTORY)
        set_target_properties(eushully-sdl PROPERTIES
            BUILD_RPATH "${OME_ENGINE_DIR}"
            INSTALL_RPATH "$ORIGIN"
        )
    endif()
endif()
