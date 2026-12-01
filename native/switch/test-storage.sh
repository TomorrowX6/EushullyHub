#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname -- "$0")"
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
${CC:-cc} -std=c11 -D_GNU_SOURCE -Wall -Wextra -Werror rename_replace.c -x c -o "$tmp/test" - <<'EOF'
#include <assert.h>
#include <errno.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>

int32_t __wrap_SystemNative_Rename(const char *, const char *);
static int fail_replace;

int32_t __real_SystemNative_Rename(const char *source, const char *destination)
{
    if (access(destination, F_OK) == 0) {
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
    return 0;
}
EOF
"$tmp/test" "$tmp"
test "$(find "$tmp" -name '.eushully-rename.*' -print -quit)" = ""
dotnet run --project tests/StorageTests.csproj --artifacts-path "$tmp/artifacts" -- "$tmp"
