cmake_minimum_required(VERSION 3.22)
project(sync_jni C)

set(ALICEHUB_SYNC_TLS_BACKEND "mbedTLS" CACHE STRING "" FORCE)
set(ALICEHUB_SYNC_BUILD_SHARED OFF CACHE BOOL "" FORCE)
set(ALICEHUB_SYNC_INSTALL OFF CACHE BOOL "" FORCE)

add_subdirectory("${CMAKE_CURRENT_LIST_DIR}/../sync" "${CMAKE_CURRENT_BINARY_DIR}/sync_transport")

add_library(sync_jni SHARED sync_jni.c)
set_target_properties(sync_jni PROPERTIES
  C_STANDARD 11
  C_EXTENSIONS ON
)
target_link_libraries(sync_jni PRIVATE alicehub_sync_transport)
if(ANDROID)
  target_link_libraries(sync_jni PRIVATE log)
  target_link_options(sync_jni PRIVATE "LINKER:-z,max-page-size=16384")
endif()
target_link_options(sync_jni PRIVATE "-Wl,--gc-sections" "-Wl,--exclude-libs,ALL")

install(TARGETS sync_jni LIBRARY DESTINATION lib)
