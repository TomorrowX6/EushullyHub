#pragma once

#include <stdint.h>

typedef int (*EushullyExtractCancelled)(void);

int eushully_extract_zip(const char *source, const char *destination, char *error, int error_capacity);
int eushully_extract_zip_bounded(const char *source, const char *destination, uint64_t max_bytes,
                                EushullyExtractCancelled cancelled, char *error, int error_capacity);
int eushully_extract_archive(const char *source, const char *destination, const char *password,
                            char *error, int error_capacity);
void *eushully_zip_open(const char *destination);
int eushully_zip_add(void *zip, const char *source, const char *name);
int eushully_zip_close(void *zip);
