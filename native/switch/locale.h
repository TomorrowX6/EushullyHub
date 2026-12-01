#ifndef EUSHULLY_SWITCH_LOCALE_H
#define EUSHULLY_SWITCH_LOCALE_H

enum { UI_EN, UI_JA, UI_ZH, UI_LANGUAGES };
int switch_language(const char *root);
int switch_set_language(const char *root, int language);
const char *switch_tr(int language, const char *english);

#endif
