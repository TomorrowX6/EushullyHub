#pragma once

int eushully_extract_zip(const char *source, const char *destination, char *error, int error_capacity);
int eushully_extract_archive(const char *source, const char *destination, const char *password,
                            char *error, int error_capacity);
