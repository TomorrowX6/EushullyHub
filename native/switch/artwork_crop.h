#ifndef EUSHULLY_SWITCH_ARTWORK_CROP_H
#define EUSHULLY_SWITCH_ARTWORK_CROP_H

#include <stdint.h>

typedef struct { int x, y, w, h; } SwitchCrop;

static inline SwitchCrop switch_artwork_crop(int source_width, int source_height, int width, int height)
{
    SwitchCrop crop = {0, 0, source_width, source_height};
    if ((int64_t)source_width * height > (int64_t)source_height * width) {
        int scaled = (int)((int64_t)source_height * width / height);
        crop.w = scaled > 0 ? scaled : 1;
        crop.x = (source_width - crop.w) / 2;
    } else {
        int scaled = (int)((int64_t)source_width * height / width);
        crop.h = scaled > 0 ? scaled : 1;
        crop.y = (source_height - crop.h) / 2;
    }
    return crop;
}

#endif
