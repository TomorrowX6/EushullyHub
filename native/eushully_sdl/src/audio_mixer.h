#ifndef EUSHULLY_AUDIO_MIXER_H
#define EUSHULLY_AUDIO_MIXER_H

#include <stdint.h>
#include "ome_abi.h"

int  eushully_audio_init(void);
void eushully_audio_shutdown(void);

void eushully_audio_load(int channel, int bus, const uint8_t* data, int len, int encoding, const char* name);
void eushully_audio_play(int channel, int loop, float volume_db, int play_id);
void eushully_audio_stop(int channel);
void eushully_audio_unload(int channel);
void eushully_audio_set_paused(int channel, int paused);
void eushully_audio_set_global_paused(int paused);
void eushully_audio_set_volume(int channel, float volume_db);
void eushully_audio_set_bus_volume(int bus, float volume_db);
void eushully_audio_set_bus_muted(int bus, int muted);
void eushully_audio_set_user_bus_volume(int bus, float linear_gain);
void eushully_audio_set_user_bus_muted(int bus, int muted);
float eushully_audio_get_user_bus_volume(int bus);
int  eushully_audio_get_user_bus_muted(int bus);
int  eushully_audio_poll_ended(int* out_channel, int* out_play_id);
#ifdef EUSHULLY_IOS
extern const OmeMovieAudioCallbacks eushully_movie_audio;
#endif

#endif
