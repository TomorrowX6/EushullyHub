#ifndef EUSHULLY_FONT_FT_H
#define EUSHULLY_FONT_FT_H

#include <stdint.h>

int  eushully_font_init(const char* font_dirs_colon);
void eushully_font_shutdown(void);

int  eushully_font_register_memory(const char* face_name, const uint8_t* data, int len);
int  eushully_font_rasterize(
    int font_id,
    const char* font_face_utf8,
    int pixel_height,
    int weight,
    int unicode_scalar,
    int antialias,
    int* out_width,
    int* out_height,
    int* out_origin_x,
    int* out_origin_y,
    int* out_advance_x,
    int* out_ascent,
    int* out_descent,
    uint8_t* out_cov,
    int out_cov_cap
);

#endif
