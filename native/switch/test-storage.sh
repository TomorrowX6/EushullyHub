#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname -- "$0")"
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
${CC:-cc} -std=c11 -D_GNU_SOURCE -Wall -Wextra -Werror -I. rename_replace.c diagnostics.c -x c -o "$tmp/test" - <<'EOF'
#include "diagnostics.h"
#include <assert.h>
#include <errno.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

int32_t __wrap_SystemNative_Rename(const char *, const char *);
static int fail_replace;
static int existing_destination_attempts;

int32_t __real_SystemNative_Rename(const char *source, const char *destination)
{
    if (access(destination, F_OK) == 0) {
        ++existing_destination_attempts;
        errno = EEXIST;
        return -1;
    }
    if (fail_replace && strcmp(source, "new.sav") == 0) {
        errno = EIO;
        return -1;
    }
    return rename(source, destination);
}

static void write_save(const char *path, int value)
{
    FILE *file = fopen(path, "wb");
    assert(file && fputc(value, file) == value && fclose(file) == 0);
}

static void check_save(const char *path, int value)
{
    FILE *file = fopen(path, "rb");
    assert(file && fgetc(file) == value && fclose(file) == 0);
}

static size_t fit_four(const char *text, void *context)
{
    (void)context;
    return strnlen(text, 4);
}

int main(int argc, char **argv)
{
    assert(argc == 2 && chdir(argv[1]) == 0 && mkdir("saves", 0755) == 0);
    write_save("new.sav", 1);
    assert(__wrap_SystemNative_Rename("new.sav", "saves/slot.sav") == 0);
    write_save("new.sav", 2);
    assert(__wrap_SystemNative_Rename("new.sav", "saves/slot.sav") == 0);
    check_save("saves/slot.sav", 2);

    write_save("new.sav", 3);
    fail_replace = 1;
    assert(__wrap_SystemNative_Rename("new.sav", "saves/slot.sav") == -1 && errno == EIO);
    check_save("saves/slot.sav", 2);
    check_save("new.sav", 3);
    assert(__wrap_SystemNative_Rename("new.sav", "saves") == -1 && errno == EEXIST);
    assert(__wrap_SystemNative_Rename("saves/slot.sav", "saves/slot.sav") == 0);
    assert(existing_destination_attempts == 1); // Only the non-regular destination used the native fallback.
    assert(mkdir("downloads", 0755) == 0);
    FILE *log = fopen("downloads/sample.txt", "w");
    assert(log && fputs("first\nsecond\n", log) >= 0 && !fclose(log));
    char lines[2][161];
    assert(switch_read_document("downloads/sample.txt", lines, 2, 0) == 2);
    assert(!strcmp(lines[0], "first") && !strcmp(lines[1], "second"));
    FILE *license = fopen("license.txt", "w");
    assert(license);
    for (int i = 1; i <= 1396; ++i)
        assert(fprintf(license, "Line %d\n", i) > 0);
    assert(fclose(license) == 0);
    char (*license_lines)[161];
    size_t license_count;
    assert(switch_read_license("license.txt", &license_lines, &license_count, NULL, NULL));
    assert(license_count == 1396 && !strcmp(license_lines[1395], "Line 1396"));
    free(license_lines);
    assert(switch_read_license("downloads/sample.txt", &license_lines, &license_count, fit_four, NULL));
    assert(license_count == 4 && !strcmp(license_lines[0], "firs") && !strcmp(license_lines[3], "nd"));
    free(license_lines);
    assert(symlink("../saves", "downloads/link") == 0);
    uint64_t size;
    assert(switch_folder_size("downloads", &size) && size == 13);
    assert(switch_clear_downloads(".") && access("downloads", F_OK) != 0);
    check_save("saves/slot.sav", 2);
    assert(mkdir("uninstall", 0755) == 0 && mkdir("uninstall/fixture", 0755) == 0);
    assert(symlink("../../saves", "uninstall/fixture/link") == 0);
    assert(symlink("../saves", "uninstall/shortcut") == 0);
    write_save("uninstall/fixture/game.bin", 4);
    assert(!switch_remove_game("uninstall", "../saves") && !switch_remove_game("uninstall", "shortcut"));
    assert(switch_remove_game("uninstall", "fixture") && access("uninstall/fixture", F_OK) != 0);
    check_save("saves/slot.sav", 2);
    return 0;
}
EOF
"$tmp/test" "$tmp"
test "$(find "$tmp" -name '.eushully-rename.*' -print -quit)" = ""
(
    cd ../../openmaid
    metadata=build/opcodes.json
    for input in vm-map/opcodes.toml tools/{opcodes_build,opcodes_model,paths,sys4load}.py \
        engine/Ome.Engine/Profiles engine/Ome.Engine/Profiles/*.json; do
        if [[ ! -s "$metadata" || "$input" -nt "$metadata" ]]; then
            python3 -X utf8 tools/opcodes_build.py --build
            break
        fi
    done
)
dotnet run --project tests/StorageTests.csproj --artifacts-path "$tmp/artifacts" -p:EushullySwitch=true -- "$tmp"
