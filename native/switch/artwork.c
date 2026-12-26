#include "artwork.h"

#include <SDL_image.h>
#include <limits.h>
#include <stdio.h>
#include <string.h>
#include <sys/stat.h>

static SDL_Surface *load(const char *path)
{
    struct stat info;
    if (stat(path, &info) || !S_ISREG(info.st_mode) || info.st_size <= 0 || info.st_size > 8 * 1024 * 1024)
        return NULL;
    SDL_Surface *surface = IMG_Load(path);
    if (surface && (surface->w <= 0 || surface->h <= 0 || surface->w > 4096 || surface->h > 4096)) {
        SDL_FreeSurface(surface);
        return NULL;
    }
    return surface;
}

SDL_Surface *switch_load_artwork(const char *game_path, const char *art_root, const char *id)
{
    char path[PATH_MAX];
    // Fast path: check bundled WebP artwork first (1 stat) before probing 30 custom cover filenames on SD.
    if (id && *id && art_root && *art_root) {
        char name[64];
        size_t length = strlen(id);
        if (length < sizeof(name) && strspn(id, "abcdefghijklmnopqrstuvwxyz0123456789-") == length) {
            for (size_t i = 0; i <= length; i++)
                name[i] = id[i] == '-' ? '_' : id[i];
            int count = snprintf(path, sizeof(path), "%s/ic_game_%s.webp", art_root, name);
            if (count > 0 && (size_t)count < sizeof(path)) {
                SDL_Surface *bundled = load(path);
                if (bundled)
                    return bundled;
            }
        }
    }
    static const char *const names[] = {"cover", "thumbnail", "folder", "poster", "banner", "icon"};
    static const char *const extensions[] = {"png", "jpg", "jpeg", "webp", "bmp"};
    if (game_path)
        for (size_t i = 0; i < SDL_arraysize(names); i++)
            for (size_t j = 0; j < SDL_arraysize(extensions); j++) {
                int length = snprintf(path, sizeof(path), "%s/%s.%s", game_path, names[i], extensions[j]);
                if (length > 0 && (size_t)length < sizeof(path)) {
                    SDL_Surface *surface = load(path);
                    if (surface)
                        return surface;
                }
            }
    return NULL;
}
