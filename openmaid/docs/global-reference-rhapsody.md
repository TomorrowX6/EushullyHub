<!-- DO NOT EDIT -- generated from vm-map/globals-rhapsody.toml by tools/globals_build.py --build -->
# Global Variable Reference — rhapsody (generated)

8083 globals (501 curated, 7582 auto shape-inferred). Source of truth: `vm-map/globals-rhapsody.toml`.

## Tables

Open Maid Script tables (design spec §5.3): `table[record].field` is the field's array element.

### scene[10000]

Built by: `boot`.

SCINIT scenes keyed by scene number, 0 to 6107 (554 base, 43 from $1$SCINIT, 6000 to 6053, 8 from $2$SCINIT, 6100 to 6107): SCJUMP's rules offer one in its context, SYSTEM4 plays its script. The played and seen cells are saved (scene_played_flags also holds the event flags of numbers that have no scene); SCINIT's own arrays are written at every boot, so a change reaches old saves.

| field | global | address | type | refers to |
|---|---|---|---|---|
| script | scene_script_ids | `0xb9066` | `int[10000]` | |
| offer_context | scene_offer_contexts | `0xbb776` | `int[10000]` | |
| visit_rank | scene_visit_ranks | `0xbde86` | `int[10000]` | |
| on_map | scene_on_map_flags | `0xc0596` | `int[10000]` | |
| characters | scene_characters | `0xc2ca6` | `int[10000][3]` | `character` |
| title | scene_titles | `GS 0x515` | `string[10000]` | |
| played | scene_played_flags | `0xee6` | `int[10000]` | |
| seen | scene_seen_flags | `0xa8e70` | `int[10000]` | |

### cg_gallery_entry[3000]

Built by: `boot`.

CGINIT gallery entries keyed by entry id, 1 to 1224 (1172 to 1205 from $1$CGINIT, 1206 to 1224 from $2$CGINIT): a CG, its thumbnail and save picture, and its tab, page and place; SETMEMOIR files the shown ones in cg_gallery_grid. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| pictures | cg_gallery_pictures | `0xca1d6` | `int[3000][3]` | pictures |
| tab | cg_gallery_tabs | `0xcc4fe` | `int[3000]` | |
| page | cg_gallery_pages | `0xcd0b6` | `int[3000]` | |
| slot | cg_gallery_slots | `0xcdc6e` | `int[3000]` | |
| view_offset_x | cg_view_offset_x | `0xce826` | `int[3000]` | |
| view_offset_y | cg_view_offset_y | `0xcf3de` | `int[3000]` | |
| alt_unlock | cg_gallery_alt_unlocks | `0xcff96` | `int[3000]` | pictures |

### replay[240]

Built by: `boot`.

SPINIT scene replays keyed by 6 x page + slot (40 pages of 6; 45 set, pages 0 to 6, 10 and 30): a replay script or a movie. replay_seen_flags is built by SETMEMOIR. Not saved.

| field | global | address | type |
|---|---|---|---|
| entry | replay_entries | `0xdcabb` | `int[240]` |
| kind | replay_kinds | `0xdcbab` | `int[240]` |
| seen | replay_seen_flags | `0xdccc6` | `int[240]` |

### music[100]

Built by: `boot`.

MUINIT music room tracks keyed by track id, 1 to 37. Not saved.

| field | global | address | type |
|---|---|---|---|
| title | music_titles | `GS 0x2c25` | `string[100]` |
| unlock_resource | music_unlock_resources | `0xdcdb6` | `int[100]` |
| bgm | music_bgm_numbers | `0xdce1a` | `int[100]` |

### extra[100]

Built by: `boot`.

EXINIT extras keyed by extra id; one, id 1 (EX0001). Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| script | extra_scripts | `0xdcf49` | `int[100]` | |
| thumbnail | extra_thumbnails | `0xdcfad` | `int[100]` | pictures |

### room_guide[10]

Built by: `boot`.

EUINIT guides of the extras room keyed by guide id, 1 to 3: a character, a chance, and a picture, a voice and three lines for each page. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| character | room_guide_character_ids | `0xdd011` | `int[10]` | `character` |
| weight | room_guide_weights | `0xdd01b` | `int[10]` | |
| pictures | room_guide_pictures | `0xdd025` | `int[10][10]` | pictures |
| voices | room_guide_voices | `0xdd089` | `int[10][10]` | |
| lines | room_guide_lines | `GS 0x2c89` | `string[10][30]` | |

### battle_info[100]

Built by: `boot`.

BIINIT battle topics of the information screen keyed by topic id, 1 to 34. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| sort_key | battle_info_sort_keys | `0xdd0ed` | `int[100]` | |
| name | battle_info_names | `GS 0x2db5` | `string[100]` | |
| picture | battle_info_pictures | `0xdd151` | `int[100]` | pictures |

### tutorial[100]

Built by: `boot`.

TUINIT tutorials keyed by tutorial id, 1 to 27: the kind, the screen and up to three animated parts; the scenes name the one to show. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| kind | tutorial_kinds | `0x188c33` | `int[100]` | |
| screen | tutorial_screens | `0x188c97` | `int[100]` | pictures |
| part_pictures | tutorial_part_pictures | `0x188cfb` | `int[100][3]` | pictures |
| part_widths | tutorial_part_widths | `0x188f53` | `int[100][3]` | |
| part_heights | tutorial_part_heights | `0x18907f` | `int[100][3]` | |
| part_columns | tutorial_part_columns | `0x1891ab` | `int[100][3]` | |
| part_frames | tutorial_part_frames | `0x189403` | `int[100][3]` | |
| part_loop_times | tutorial_part_loop_times | `0x18952f` | `int[100][3]` | |
| part_x | tutorial_part_x | `0x18965b` | `int[100][3]` | |
| part_y | tutorial_part_y | `0x189787` | `int[100][3]` | |

### character[4000]

Built by: `boot`.

CNINIT characters keyed by character id (1..108 the story and named people, 200 and up the monsters by families of a hundred; $1$CNINIT adds 22 ids, $2$CNINIT the four BugBug issues 2701 to 2704), with CVINIT's voice setting by character. Nothing of it is saved. At a character's first join UNITECH copies the base level and the innate skills into the saved state, so a later patch of those reaches only characters not yet joined; SETUN copies the element, aptitudes, stats, skills and pictures into the saved unit roster each time it builds a unit.

| field | global | address | type | refers to |
|---|---|---|---|---|
| base_character | character_base_characters | `0x18a854` | `int[4000]` | `character` |
| voice_setting | character_voice_settings | `0x18b7f4` | `int[4000]` | `voice_setting` |
| unit_book | character_unit_book_flags | `0x1915b5` | `int[4000]` | |
| sort_key | character_sort_keys | `0x192555` | `int[4000]` | |
| sex | character_sexes | `0x1934f5` | `int[4000]` | |
| faith | character_faiths | `0x194495` | `int[4000]` | |
| race | character_races | `0x195435` | `int[4000]` | |
| element | character_elements | `0x1963d5` | `int[4000]` | |
| link_kind | character_link_kinds | `0x197375` | `int[4000]` | |
| linked_character | character_linked_characters | `0x198315` | `int[4000]` | `character` |
| owner | character_owners | `0x1992b5` | `int[4000]` | `character` |
| large_unit | character_large_unit_flags | `0x19a255` | `int[4000]` | |
| base_level | character_base_levels | `0x19b1f5` | `int[4000]` | |
| terrain_aptitudes | character_terrain_aptitudes | `0x19c195` | `int[4000][6]` | |
| stats | character_stats | `0x1a1f55` | `int[4000][10]` | |
| slot_kind_counts | character_slot_kind_counts | `0x1abb95` | `int[4000][3]` | |
| innate_skills | character_innate_skills | `0x1aea75` | `int[4000][9]` | `skill` |
| routine | character_routines | `0x1b7715` | `int[4000]` | `routine` |
| hex_points | character_hex_points | `0x1b86b5` | `int[4000]` | |
| defeat_medal | character_defeat_medals | `0x1b9655` | `int[4000]` | `skill` |
| kill_rewards | character_kill_rewards | `0x1ba5f5` | `int[4000][4]` | |
| field_pictures | character_field_pictures | `0x1be475` | `int[4000][3]` | pictures |
| pictures | character_pictures | `0x1c1355` | `int[4000][7]` | pictures |
| brief_picture | character_brief_pictures | `0x1c80b5` | `int[4000]` | pictures |
| training_picture | character_training_pictures | `0x1c9055` | `int[4000]` | pictures |
| battle_voices | character_battle_voices | `0x1c9ff5` | `int[4000][40]` | |
| name_forms | character_name_forms | `GS 0xd229` | `string[4000][4]` | |
| name | character_names | `GS 0x13f89` | `string[4000]` | |
| full_name | character_full_names | `GS 0x14f29` | `string[4000]` | |
| description | character_description_lines | `GS 0x15ec9` | `string[4000][3]` | |

### voice_setting[4000]

Built by: `boot`.

CVINIT voice settings keyed by setting id, 0 ナレーション to 43 カーリアン ($1$CVINIT adds 43): the 設定 voice page's rows (CONFIG4), their order, labels, sample voice and pictures, and the default name colour. Not saved; INITCONFIG4 copies the name colours into voice_name_colors, which is kept in the shared profile, so a patched colour reaches only a profile whose colours are reset.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name_color | voice_setting_name_colors | `0x1898b3` | `int[4000]` | |
| character | voice_setting_characters | `0x18c794` | `int[4000]` | `character` |
| sort_key | voice_setting_sort_keys | `0x18d734` | `int[4000]` | |
| sample_voice | voice_setting_sample_voices | `0x18e6d4` | `int[4000]` | |
| pictures | voice_setting_pictures | `0x18f674` | `int[4000][2]` | pictures |
| labels | voice_setting_labels | `GS 0x110a9` | `string[4000][3]` | |

### glossary[1000]

Built by: `boot`.

VIINIT entries of the glossary (INFOVO, tab 4 of the book) keyed by entry id 1..205: the title with its category, ten lines and the scene-seen conditions of each line. Not saved.

| field | global | address | type |
|---|---|---|---|
| sort_key | glossary_sort_keys | `0xdd1b5` | `int[1000]` |
| line_conditions | glossary_line_conditions | `0xdd59d` | `int[1000][30]` |
| title | glossary_titles | `GS 0x2e19` | `string[1000]` |
| lines | glossary_lines | `GS 0x3201` | `string[1000][10]` |

### profile[1000]

Built by: `boot`.

CIINIT profiles of the 人物 book (INFOCH) and CFINIT's forms, both keyed by character id 1..85: the name, eight lines and their conditions, and up to 13 forms each with a costume number, a picture, a backdrop and up to 25 gallery pictures. Not saved; the book opens a profile once its character was heard.

| field | global | address | type | refers to |
|---|---|---|---|---|
| sort_key | profile_sort_keys | `0xe4acd` | `int[1000]` | |
| line_characters | profile_line_characters | `0xe4eb5` | `int[1000][8]` | `character` |
| line_conditions | profile_line_conditions | `0xe6df5` | `int[1000][24]` | |
| name | profile_names | `GS 0x5911` | `string[1000]` | |
| lines | profile_lines | `GS 0x5cf9` | `string[1000][8]` | |
| form_names | character_form_names | `GS 0x7c39` | `string[1000][20]` | |
| form_conditions | character_form_conditions | `0xecbb5` | `int[1000][60]` | |
| form_costumes | character_form_costumes | `0xfb615` | `int[1000][20]` | |
| form_pictures | character_form_pictures | `0x100435` | `int[1000][20]` | pictures |
| form_gallery_pictures | character_form_gallery_pictures | `0x105255` | `int[1000][500]` | pictures |
| form_backdrops | character_form_backdrops | `0x17f375` | `int[1000][20]` | pictures |

### fate[1000]

Built by: `boot`.

FTINIT fates (運命) keyed by fate id (1 to 542; $1$FTINIT adds 9): the text, the chapter, the order and the flags that reach a fate, and the four unwritten condition arrays of bits 1 and 2. Not saved; SETFATE works the saved fate_states out from them at every SYSTEM4 pass and every look at the book.

| field | global | address | type |
|---|---|---|---|
| sort_key | fate_sort_keys | `0x184196` | `int[1000]` |
| required_flags | fate_required_flags | `0x18457e` | `int[1000][3]` |
| forbidding_flags | fate_forbidding_flags | `0x185136` | `int[1000][3]` |
| bit2_required_flags | fate_bit2_required_flags | `0x185cee` | `int[1000][3]` |
| bit2_forbidding_flags | fate_bit2_forbidding_flags | `0x1868a6` | `int[1000][3]` |
| bit1_required_flags | fate_bit1_required_flags | `0x18745e` | `int[1000][3]` |
| bit1_forbidding_flags | fate_bit1_forbidding_flags | `0x188016` | `int[1000][3]` |
| text | fate_texts | `GS 0xca59` | `string[1000]` |
| chapter | fate_chapters | `GS 0xce41` | `string[1000]` |

### skill[4000]

Built by: `boot`.

SKINIT skills keyed by skill id, 11 to 3902 (857 records; the first append adds 38, the second 10): weapons 11.., special attacks 511.., magic 1011.., shields 1501.., triggered skills 1601.., supports 1911.., passives 2001.., field actions 2501.., healing items 2701.., enemy skills 3001.., the system commands 3901 and 3902. `skill[11].name` is ディー＝フラシュエット. Not saved: a character keeps the stock, the obtained and book flags, its equipped skills and its form skill (skill_stocks, skill_obtained_flags, skill_book_entries, character_equipped_skills, character_form_skills).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | skill_names | `GS 0x18da9` | `string[4000]` | |
| description_lines | skill_description_lines | `GS 0x19d49` | `string[4000][2]` | |
| in_book | skill_book_flags | `0x1f1abc` | `int[4000]` | |
| book_number | skill_book_numbers | `0x1f2a5c` | `int[4000]` | |
| enemy | skill_enemy_flags | `0x1f39fc` | `int[4000]` | |
| kind | skill_kinds | `0x1f499c` | `int[4000]` | |
| subkind | skill_subkinds | `0x1f593c` | `int[4000]` | |
| action | skill_actions | `0x1f68dc` | `int[4000]` | |
| form | skill_forms | `0x1f787c` | `int[4000]` | |
| form_silent | skill_form_silent_flags | `0x1f881c` | `int[4000]` | |
| exclusive_character | skill_exclusive_characters | `0x1f97bc` | `int[4000]` | `character` |
| unique | skill_unique_flags | `0x1fa75c` | `int[4000]` | |
| rarity | skill_rarities | `0x1fb6fc` | `int[4000]` | |
| character | skill_characters | `0x1fc69c` | `int[4000]` | `character` |
| race | skill_races | `0x1fd63c` | `int[4000]` | |
| terrain_element | skill_terrain_elements | `0x1fe5dc` | `int[4000]` | |
| cost | skill_costs | `0x1ff57c` | `int[4000]` | |
| uses_per_battle | skill_uses_per_battle | `0x20051c` | `int[4000]` | |
| divine_power_cost | skill_divine_power_costs | `0x2014bc` | `int[4000]` | |
| min_range | skill_min_ranges | `0x20245c` | `int[4000]` | |
| max_range | skill_max_ranges | `0x2033fc` | `int[4000]` | |
| reach_up | skill_reach_up | `0x20439c` | `int[4000]` | |
| reach_down | skill_reach_down | `0x20533c` | `int[4000]` | |
| moving_melee | skill_moving_melee_flags | `0x2062dc` | `int[4000]` | |
| knockback | skill_knockback_flags | `0x20727c` | `int[4000]` | |
| area_kind | skill_area_kinds | `0x20821c` | `int[4000]` | |
| area_mode | skill_area_modes | `0x2091bc` | `int[4000]` | |
| element | skill_elements | `0x20a15c` | `int[4000]` | |
| zoc_pattern | skill_zoc_patterns | `0x20b0fc` | `int[4000]` | |
| terrain_adaptations | skill_terrain_adaptations | `0x20c09c` | `int[4000][6]` | |
| stat_modifiers | skill_stat_modifiers | `0x211e5c` | `int[4000][10]` | |
| shield_open_sides | skill_shield_open_sides | `0x21ba9c` | `int[4000]` | |
| heal_amount | skill_heal_amounts | `0x21ca3c` | `int[4000]` | |
| shield_reduction | skill_shield_reductions | `0x21d9dc` | `int[4000]` | |
| hp_regen | skill_hp_regen | `0x21e97c` | `int[4000]` | |
| evasion_regen | skill_evasion_regen | `0x21f91c` | `int[4000]` | |
| voice_kind | skill_voice_kinds | `0x2208bc` | `int[4000]` | |
| animation | skill_animations | `0x22185c` | `int[4000]` | `battle_animation` |
| icon | skill_icons | `0x2227fc` | `int[4000]` | pictures |
| weapon_model | skill_weapon_models | `0x22379c` | `int[4000]` | |
| weapon_texture | skill_weapon_textures | `0x22473c` | `int[4000]` | pictures |
| cutin_pictures | skill_cutin_pictures | `0x2256dc` | `int[4000][2]` | pictures |
| cutin_x | skill_cutin_x | `0x22761c` | `int[4000]` | |
| cutin_y | skill_cutin_y | `0x2285bc` | `int[4000]` | |
| cutin_voice | skill_cutin_voices | `0x22955c` | `int[4000]` | |
| form_cp_pictures | skill_form_cp_pictures | `0x22a4fc` | `int[4000][3]` | pictures |
| form_cb_pictures | skill_form_cb_pictures | `0x22d3dc` | `int[4000][7]` | pictures |
| form_cf_picture | skill_form_cf_pictures | `0x23413c` | `int[4000]` | pictures |
| form_cs_picture | skill_form_cs_pictures | `0x2350dc` | `int[4000]` | pictures |

### character_board[3000]

Built by: `boot`.

CCINIT boards keyed by 30 × character + board: 27 characters 1..61, boards 1..12 (324 records; the first append adds board 12 and character 61's twelve). `character_board[31].diagonal_skills` holds character 1's board 1 skills, 疾風三連撃 on diagonal 1. The cells of each board come from ERINIT, on demand. Not saved: a character keeps its open cells, points and level (character_board_open_cells, character_board_points, character_levels).

| field | global | address | type | refers to |
|---|---|---|---|---|
| character | character_board_characters | `0x23607c` | `int[3000]` | `character` |
| board | character_board_boards | `0x236c34` | `int[3000]` | `board` |
| hp_gain | character_board_hp_gains | `0x2377ec` | `int[3000]` | |
| diagonal_skills | character_board_diagonal_skills | `0x2383a4` | `int[3000][2]` | `skill` |

### board[30]

Built by: `boot`.

BOINIT boards keyed by board id, 1 to 12 (the first append adds 12); id 0 holds only the starting training caps. `board[1].picture` is BK001.AGF. Not saved: the lock states and which boards are offered are (board_lock_states, board_offered_flags).

| field | global | address | type | refers to |
|---|---|---|---|---|
| picture | board_pictures | `0x239b49` | `int[30]` | pictures |
| lock_quests | board_lock_quests | `0x239b67` | `int[30][3]` | `quest` |
| training_cap_gains | board_training_cap_gains | `0x239bc1` | `int[30][3]` | |

### routine[1000]

Built by: `boot`.

RTINIT battle routines keyed by routine id (1 to 80; USINIT's G[0x360518] or CNINIT's G[0x1b7715] names a unit's), 50 steps each, id = 50 x routine + step; 748 steps: 743 in the base layer and routine 80's five in $2$RTINIT. Not saved.

| field | global | address | type |
|---|---|---|---|
| step_kind | routine_step_kinds | `0x239c1e` | `int[1000][50]` |
| step_chance | routine_step_chances | `0x245f6e` | `int[1000][50]` |
| step_first_arg | routine_step_first_args | `0x2522be` | `int[1000][50]` |
| step_second_arg | routine_step_second_args | `0x25e60e` | `int[1000][50]` |
| step_third_arg | routine_step_third_args | `0x26a95e` | `int[1000][50]` |
| step_fourth_arg | routine_step_fourth_args | `0x276cae` | `int[1000][50]` |
| step_fifth_arg | routine_step_fifth_args | `0x282ffe` | `int[1000][50]` |
| step_limit | routine_step_limits | `0x28f34e` | `int[1000][50]` |
| step_required_flags | routine_step_required_flags | `0x29b69e` | `int[1000][150]` |
| step_forbidding_flags | routine_step_forbidding_flags | `0x2c008e` | `int[1000][150]` |

### battle_animation[2000]

Built by: `boot`.

BTANINIT2 battle animations keyed by animation id (1 to 1523; SKINIT's G[0x22185c] names an action's), nine effect slots each. 343 animations; the first append adds 585, the second 587, 588, 860 and 861. Not saved.

| field | global | address | type |
|---|---|---|---|
| effects | battle_animation_effects | `0x2e4c13` | `int[2000][9]` |
| effect_starts | battle_animation_effect_starts | `0x2e9263` | `int[2000][9]` |
| depth_flags | battle_animation_depth_flags | `0x2ed8b3` | `int[2000][2]` |
| length | battle_animation_lengths | `0x2ee853` | `int[2000]` |
| attack_frame_times | battle_animation_attack_frame_times | `0x2ef023` | `int[2000][2]` |

### battle_effect[9]

Built by: `animation`.

BTANINIT's effects of the animation in play, keyed by effect slot 0 to 8 (FIELD walks the BTANINIT chain G[0x37bf84] for each slot with an effect, FIELD@0x12668..0x126ee). Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| picture | battle_effect_pictures | `0x2effc3` | `int[9]` | pictures |
| kind | battle_effect_kinds | `0x2effcc` | `int[9]` | |
| width | battle_effect_widths | `0x2effde` | `int[9]` | |
| height | battle_effect_heights | `0x2effe7` | `int[9]` | |
| sheet_columns | battle_effect_sheet_columns | `0x2efff0` | `int[9]` | |
| sheet_rows | battle_effect_sheet_rows | `0x2efff9` | `int[9]` | |
| frame_count | battle_effect_frame_counts | `0x2f0002` | `int[9]` | |
| length | battle_effect_lengths | `0x2f000b` | `int[9]` | |
| x_offset | battle_effect_x_offsets | `0x2f0014` | `int[9]` | |
| y_offset | battle_effect_y_offsets | `0x2f001d` | `int[9]` | |
| scale_change | battle_effect_scale_changes | `0x2f0026` | `int[9]` | |
| mirrored | battle_effect_mirrored_flags | `0x2f002f` | `int[9]` | |
| sound | battle_effect_sounds | `0x2f0038` | `int[9]` | |
| sound_delay | battle_effect_sound_delays | `0x2f0041` | `int[9]` | |

### battle_unit[50]

Built by: `setun`.

The battle's units keyed by unit slot 0 to 49; FIELD places them from the stage (FIELD@0x363e..0x36d9) and SETUN fills them from the character. Saved, below the prefix, so a battle in progress is saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| flags | battle_unit_flags | `0x988c8` | `int[50]` | |
| side | battle_unit_sides | `0x988fa` | `int[50]` | |
| x | battle_unit_xs | `0x98990` | `int[50]` | |
| y | battle_unit_ys | `0x989c2` | `int[50]` | |
| facing | battle_unit_facings | `0x989f4` | `int[50]` | |
| chosen_action | battle_unit_chosen_actions | `0x98a58` | `int[50]` | `skill` |
| character | battle_unit_characters | `0x98aee` | `int[50]` | `character` |
| terrain_aptitudes | battle_unit_terrain_aptitudes | `0x98b52` | `int[50][6]` | |
| stats | battle_unit_stats | `0x98c7e` | `int[50][10]` | |
| actions | battle_unit_actions | `0x98e72` | `int[50][10]` | `skill` |
| hp | battle_unit_hp | `0x9925a` | `int[50]` | |
| max_hp | battle_unit_max_hp | `0x9928c` | `int[50]` | |
| routine | battle_unit_routines | `0x99548` | `int[50]` | `routine` |
| routine_step_counts | battle_unit_routine_step_counts | `0x9957a` | `int[50][50]` | |

### world_place[1000]

Built by: `boot`.

ZOINIT's places keyed by place id: zones (kind 1, ids 1..51) and their hexes (kind 2, ids 121..731). AMINIT's world grid holds these ids. Nothing of it is saved; the saved progress is world_place_states.

| field | global | address | type | refers to |
|---|---|---|---|---|
| kind | world_place_kinds | `0x2f028b` | `int[1000]` | |
| zone | world_place_zones | `0x2f0673` | `int[1000]` | `world_place` |
| required_flags | world_place_required_flags | `0x2f0e43` | `int[1000][3]` | |
| forbidding_flags | world_place_forbidding_flags | `0x2f19fb` | `int[1000][3]` | |
| picture | world_place_pictures | `0x2f299b` | `int[1000]` | pictures |
| name_picture | world_place_name_pictures | `0x2f2d83` | `int[1000]` | pictures |
| name | world_place_names | `GS 0x1bdbf` | `string[1000]` | |

### town_site[30]

Built by: `boot`.

SIINIT's town sites keyed by site id 1..12, 21, 22; TOWN and SETTOWNTEX read them. Not saved: the saved cells are town_site_states, town_site_scenes and town_site_characters.

| field | global | address | type | refers to |
|---|---|---|---|---|
| kind | town_site_kinds | `0x2f7ba5` | `int[30]` | |
| picture | town_site_pictures | `0x2f7bc3` | `int[30]` | pictures |
| x | town_site_xs | `0x2f7be1` | `int[30]` | |
| y | town_site_ys | `0x2f7bff` | `int[30]` | |
| name | town_site_names | `GS 0x1c977` | `string[30]` | |

### quest[1000]

Built by: `boot`.

QUINIT's quests keyed by quest id 1..642, each on a hex and in a stage. Nothing of it is saved; the saved progress is quest_states and quest_progress. A target's table depends on the kind (quest_targets).

| field | global | address | type | refers to |
|---|---|---|---|---|
| exists | quest_exists | `0x2f3554` | `int[1000]` | |
| sort_key | quest_sort_keys | `0x2f393c` | `int[1000]` | |
| hex | quest_hexes | `0x2f3d24` | `int[1000]` | `world_place` |
| stage | quest_stages | `0x2f410c` | `int[1000]` | `stage` |
| required_flags | quest_required_flags | `0x2f44f4` | `int[1000][3]` | |
| forbidding_flags | quest_forbidding_flags | `0x2f50ac` | `int[1000][3]` | |
| kind | quest_kinds | `0x2f5c64` | `int[1000]` | |
| target | quest_targets | `0x2f604c` | `int[1000]` | |
| count | quest_counts | `0x2f6434` | `int[1000]` | |
| achieve_flags | quest_achieve_flags | `0x2f681c` | `int[1000][3]` | |
| reward_skill | quest_reward_skills | `0x2f73d4` | `int[1000]` | `skill` |
| reward_count | quest_reward_counts | `0x2f77bc` | `int[1000]` | |
| title | quest_titles | `GS 0x1c1a7` | `string[1000]` | |
| description | quest_descriptions | `GS 0x1c58f` | `string[1000]` | |

### land[100]

Built by: `boot`.

LAINIT's lands keyed by land id 0..91, the terrain of a map cell. Not saved.

| field | global | address | type |
|---|---|---|---|
| colour | land_colours | `0x35bfc0` | `int[100]` |
| always_revealed | land_always_revealed | `0x35c024` | `int[100]` |
| class | land_classes | `0x35c088` | `int[100]` |
| effect | land_effects | `0x35c0ec` | `int[100]` |
| name | land_names | `GS 0x1c99b` | `string[100]` |

### object_kind[1000]

Built by: `boot`.

OBINIT's object kinds keyed by kind id 1..917, the things a map cell may hold (start points, 神力石, chests, rocks, doors …). Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| picture | object_kind_pictures | `0x35c152` | `int[1000]` | pictures |
| sounds | object_kind_sounds | `0x35c53a` | `int[1000][2]` | |
| width | object_kind_widths | `0x35cd0a` | `int[1000]` | |
| frame_height | object_kind_frame_heights | `0x35d0f2` | `int[1000]` | |
| frame_count | object_kind_frame_counts | `0x35d4da` | `int[1000]` | |
| frame_time | object_kind_frame_times | `0x35d8c2` | `int[1000]` | |
| class | object_kind_classes | `0x35e862` | `int[1000]` | |
| passable | object_kind_passable | `0x35ec4a` | `int[1000]` | |
| blocks_attacks | object_kind_blocks_attacks | `0x35f032` | `int[1000]` | |
| skill | object_kind_skills | `0x35fbea` | `int[1000]` | `skill` |
| has_info | object_kind_has_info | `0x35ffd2` | `int[1000]` | |
| name | object_kind_names | `GS 0x1c9ff` | `string[1000]` | |
| description | object_kind_descriptions | `GS 0x1cde7` | `string[1000][3]` | |

### stage[1000]

Built by: `boot`.

STINIT's stages keyed by stage id 11..512, each in a zone and played on an MPINIT map. Nothing of it is saved; the saved progress is stage_cleared, stage_states and stage_revealed_rows.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | stage_names | `GS 0x1d9d1` | `string[1000]` | |
| name_picture | stage_name_pictures | `0x360806` | `int[1000]` | pictures |
| frame_picture | stage_frame_pictures | `0x360bee` | `int[1000]` | pictures |
| overlay_pictures | stage_overlay_pictures | `0x360fd6` | `int[1000][2]` | pictures |
| revealed | stage_revealed | `0x3617a6` | `int[1000]` | |
| leave_any_time | stage_leave_any_time | `0x361b8e` | `int[1000]` | |
| overlay_draw_modes | stage_overlay_draw_modes | `0x361f76` | `int[1000][2]` | |
| overlay_pulse_from_opaque | stage_overlay_pulse_from_opaque | `0x362746` | `int[1000][2]` | |
| overlay_pulse_periods | stage_overlay_pulse_periods | `0x362f16` | `int[1000][2]` | |
| overlay_scroll_distances | stage_overlay_scroll_distances | `0x3636e6` | `int[1000][2]` | |
| overlay_scroll_periods | stage_overlay_scroll_periods | `0x363eb6` | `int[1000][2]` | |
| weather_kind | stage_weather_kinds | `0x364686` | `int[1000]` | |
| weather_amount | stage_weather_amounts | `0x364a6e` | `int[1000]` | |
| weather_resources | stage_weather_resources | `0x364e56` | `int[1000][2]` | |
| zone | stage_zones | `0x365626` | `int[1000]` | `world_place` |
| map | stage_maps | `0x365a0e` | `int[1000]` | |
| deployment_set | stage_deployment_sets | `0x365df6` | `int[1000]` | |
| characters | stage_characters | `0x3661de` | `int[1000][6]` | `character` |
| bgm | stage_bgm | `0x36811e` | `int[1000][2]` | |
| orientation | stage_orientations | `0x3688ee` | `int[1000]` | |
| start_column | stage_start_columns | `0x368cd6` | `int[1000]` | |
| start_row | stage_start_rows | `0x3690be` | `int[1000]` | |
| prerequisite | stage_prerequisites | `0x3694a6` | `int[1000]` | `stage` |
| required_flags | stage_required_flags | `0x36988e` | `int[1000][7]` | |
| forbidding_flags | stage_forbidding_flags | `0x36b3e6` | `int[1000][7]` | |
| level | stage_levels | `0x36cf3e` | `int[1000]` | |
| conditions | stage_conditions | `0x36d70e` | `int[1000][4]` | |
| turn_limit_wins | stage_turn_limit_wins | `0x36e6ae` | `int[1000][2]` | |
| turn_limits | stage_turn_limits | `0x36ee7e` | `int[1000][2]` | |
| light_colour | stage_light_colours | `0x3709d6` | `int[1000]` | |
| first_clear_bonuses | stage_first_clear_bonuses | `0x370dbe` | `int[1000][4]` | |
| entry_speaker | stage_entry_speakers | `0x371d5e` | `int[1000]` | |
| entry_voice | stage_entry_voices | `0x372146` | `int[1000]` | |

### board_cell[25]

Built by: `enroll`.

ERINIT's cells of the board grid in work (board_grid_character, board_grid_number), keyed by cell 5 x row + column. ENROLL, UNITECH and SETUN each load a board before reading it. Not saved.

| field | global | address | type |
|---|---|---|---|
| kind | board_grid_cell_kinds | `0x239b16` | `int[25]` |
| lock | board_grid_cell_locks | `0x239b2f` | `int[25]` |

### growth_level[100]

Built by: `setun`.

GRINIT's growth rows of growth_character, keyed by level 0 to 99 (rows on levels 4 to 50), which SETUN adds up to the owner's level. Not saved: SETUN loads them on every set-up.

| field | global | address | type | refers to |
|---|---|---|---|---|
| terrain_aptitude_gains | growth_terrain_aptitude_gains | `0x1f10f6` | `int[100][6]` | |
| stat_gains | growth_stat_gains | `0x1f134e` | `int[100][10]` | |
| medals | growth_medals | `0x1f1736` | `int[100][9]` | `skill` |

### shop_offer[4000]

Built by: `shop`.

SHINIT's offers of the shop in play, keyed by item (the SKINIT id). Not saved: SHOP loads them each time it opens; the counts traded are saved in G[0xa3a0e].

| field | global | address | type |
|---|---|---|---|
| offered | shop_offer_flags | `0x2f7c24` | `int[4000]` |
| price | shop_offer_prices | `0x2f8bc4` | `int[4000]` |
| stock | shop_offer_stock | `0x2f9b64` | `int[4000][100]` |

### battle_map_cell[484]

Built by: `stage`.

MPINIT's cells of the map field_map, keyed by 22 x row + column, rows and columns 1 to the map's size. Not saved: FIELD and BRIEF load the map, and FIELD copies the layers below the prefix for the battle.

| field | global | address | type | refers to |
|---|---|---|---|---|
| land | battle_map_lands | `0x35b5e6` | `int[484]` | `land` |
| tile_texture | battle_map_tile_textures | `0x35b7ca` | `int[484]` | |
| height | battle_map_heights | `0x35b9ae` | `int[484]` | |
| object_kind | battle_map_object_kinds | `0x35bb92` | `int[484]` | `object_kind` |
| object_argument | battle_map_object_arguments | `0x35bd76` | `int[484]` | |

### deployment_slot[50]

Built by: `stage`.

USINIT's deployment of the battle (field_map, deployment_set), keyed by slot 1 to 49, the battle unit's slot. Not saved: FIELD and BRIEF load it; FIELD copies a placed slot into the battle unit's cells, which are saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| start_kind | deployment_start_kinds | `0x3603ba` | `int[50]` | `object_kind` |
| start_number | deployment_start_numbers | `0x3603ec` | `int[50]` | |
| cover_object | deployment_cover_objects | `0x36041e` | `int[50]` | `object_kind` |
| side | deployment_sides | `0x360450` | `int[50]` | |
| facing | deployment_facings | `0x360482` | `int[50]` | |
| character | deployment_characters | `0x3604b4` | `int[50]` | `character` |
| extra_skill | deployment_extra_skills | `0x3604e6` | `int[50]` | `skill` |
| routine | deployment_routines | `0x360518` | `int[50]` | `routine` |
| spared_sides | deployment_spared_sides | `0x36054a` | `int[50]` | |
| leader | deployment_leader_flags | `0x36057c` | `int[50]` | |
| absent_modes | deployment_absent_modes | `0x3605ae` | `int[50]` | |
| pass_kind | deployment_pass_kinds | `0x3605e0` | `int[50]` | |
| required_flags | deployment_required_flags | `0x360612` | `int[50][2]` | |
| barring_flags | deployment_barring_flags | `0x360676` | `int[50][2]` | |
| arrival | deployment_arrivals | `0x3606da` | `int[50]` | |
| arrival_turn | deployment_arrival_turns | `0x36070c` | `int[50]` | |
| late_required_flags | deployment_late_required_flags | `0x36073e` | `int[50][2]` | |
| late_barring_flags | deployment_late_barring_flags | `0x3607a2` | `int[50][2]` | |
| unit_name | deployment_names | `GS 0x1d99f` | `string[50]` | |

### Scope battle

Ids 11 to 512. A data file reaches each table below as `battle.<id>.<name>.<record>` and not by its own name (data patches spec §6.2).

A stage, by current_stage (STINIT's stages 11..512; 511 and 512 are the second append's). FIELD, BRIEF and INIT2 (on a load in a scene over the stage) clear the map's cells and the deployment, then walk the MPINIT and USINIT chains together for the stage's field_map and deployment_set, which FIELD and BRIEF copy from STINIT (FIELD@0x1584b..0x15922, BRIEF@0xcbb..0xd92, INIT2@0x396..0x46d). A branch writes each cell of its map's rectangle and each slot of its deployment.

| name | table |
|---|---|
| cell | battle_map_cell |
| deployment | deployment_slot |

## choice-output

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x4602` | current_scene_id | high | investigation | The scene to play, an SCINIT scene number: a turn rule of SCJUMP sets it, and so do a town visit (TOWN@0x6d1..0x6d8) and SELSTAGE's pick (SELSTAGE@0x503..0x516). The scene pass plays scene_script_ids[current_scene_id] (SYSTEM4@0x327) and marks it seen (SYSTEM4@0x5e8..0x64f). Saved. |
| `0x46d9` | town_site_scenes | high | investigation | The scene on offer at each town site (SIINIT site ids), 1 to 29, or -1: SETADVFLAG resets them for context 4 (SETADVFLAG@0x16..0x32) and SCJUMP's visit rules fill them (SCJUMP@0x1e67..0x1ed9; base rules sites 1 to 12, $1$ 3 and 4; $2$SCJUMP has no visit rule). TOWN marks each filled site in G[0x66d3 + site] (TOWN@0x8a1..0x8f0) and plays the slot's scene when the player picks the site (TOWN@0x6d1). TOWN@0x8a1..0x8dd copies the scene's three characters G[0xc2ca6][scene] into town_site_characters; a click sets G[0x0] = 1, G[0x4602] = the scene and G[0x4603] = G[0xbb776][scene] (TOWN@0x69a..0x6e4). Saved. |
| `0x46f7` | town_site_scene_marks | high | investigation | The mark of each town site's scene, 1 to 4, set with town_site_scenes by a visit rule; TOWN draws town_site_mark_pictures[mark] on the site (TOWN@0xc1e..0xc62, SETTOWNTEX@0x1ec..0x253). 147 base rules set 1, 39 set 2, 25 set 3 and $1$SCJUMP's six set 4. Saved. |
| `0xb3ed3` | scjump_listed_scenes | high | investigation | The visit list SELSTAGE offers: a list rule of context 3 appends its scene (SCJUMP@0x15e6..0x1644), and SELSTAGE lists the scenes in scjump_listed_scene_sort_keys order (SELSTAGE@0x733..0x76e). Not saved. |
| `0xb65e3` | scjump_listed_scene_sort_keys | med | investigation | The sort key of each scjump_listed_scenes entry; the list rules set 0 (SCJUMP@0x15e6..0x1644), so SELSTAGE keeps the rules' order (sort-indices-by-key-sum, SELSTAGE@0x73a). Not saved. |
| `0xb8cf5` | scjump_chain_pending | high | investigation | Open (0x7fffffff) while the scene dispatch has not picked a scene: a screen opens it before it walks the chain (TOWN, ALLMAP, FIELD, SELSTAGE), and the first turn rule whose condition holds sets 0 (SCJUMP@0xab..0xd1). Not saved. |

## counter

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x4f42` | clear_count | med | investigation | How many times the game was cleared: GAMECLEAR adds 1 and stores it with the carry-over (GAMECLEAR@0x18e..0x3c3); SAVE shows it (SAVE@0xe91) and ALLMAP copies it into a slot's cells (ALLMAP@0x61b). Saved, and kept in the shared profile. |
| `0x96943` | battle_turn | high | investigation | Saved. The battle's turn: FIELD sets 1 as a battle starts (FIELD@0x9dd) and adds 1 at each new turn (FIELD@0x3cda), and draws it (FIELD@0x11942); the battle snapshot keeps it (FIELD@0xd2f7, 0xd5e1). SCJUMP and STANDFIELD (with their $1$ layers) and $2$SCJUMP test it. |
| `0x978ea` | battle_character_unit_counts | med | investigation | How many units of a character are on the field, by character id: SALLYUN adds 1 (SALLYUN@0x6e..0x8a), RETREATUN takes 1 (RETREATUN@0x36..0x52); the snapshot copies 4000 cells (FIELD@0xd3fa). Saved. |
| `0x9957a` | battle_unit_routine_step_counts | high | investigation | How many times a unit has taken each step of its routine: a rule adds 1 (RTN_M001@0x0..0x16), MVRTN tests it against routine_step_limits (MVRTN@0x265), RETREATUN clears the unit's 50 (RETREATUN@0x192..0x1a2). Saved, so a use limit holds across a save. |
| `0x9a1fb` | battle_side_unit_counts | high | investigation | How many units a side has on the field: SALLYUN adds 1 (SALLYUN@0xc..0x26), RETREATUN takes 1 (RETREATUN@0x15..0x2f). Saved. |
| `0x9a200` | battle_side_pools | med | investigation | A side's pool, kept at most its battle_side_pool_caps (RETREATUN@0x277..0x2a1); rules need routine_step_first_args of it (RTN_M011@0x27..0x35). What it buys is not read. Saved. |
| `0x9a205` | battle_side_pool_caps | med | investigation | A side's cap: the sum of column 8 of battle_unit_stats over its units on the field, at most 40 (SALLYUN@0x2d..0x69, RETREATUN@0x1bc..0x272). Saved. |
| `0xb3e6c` | chain_slot | high | investigation | The slot the chain walkers are at, 0 to 31: the scenes (SC0000@0x1692), SETUN, UNITECH, ENROLL, SHOP, FIELD@0x158d2, BRIEF@0xd42 and INIT2 count it up and index the chains by it. FIELD also uses it as a loop counter (FIELD@0x3556). Not saved. |
| `0xb8cf3` | scjump_listed_scene_count | high | investigation | How many scenes scjump_listed_scenes holds: SETADVFLAG clears it for context 3 (SETADVFLAG@0xe), each list rule adds one (SCJUMP@0x15e6..0x1644), and SELSTAGE and ALLMAP read it (SELSTAGE@0x4d3, ALLMAP@0x12a9). Not saved. |
| `0xd0b76` | cg_seen_percent | high | investigation | cg_seen_count x 100 / cg_entry_count (SETMEMOIR@0x165..0x173), drawn by CGMODE@0xee9. Not saved. |
| `0xd0b77` | cg_seen_count | high | investigation | The gallery entries whose CG or alternative the catalog marks shown (SETMEMOIR@0x122), drawn by CGMODE@0xef8. Not saved. |
| `0xd0b78` | cg_entry_count | high | investigation | The gallery entries with a place (SETMEMOIR@0x15b), drawn by CGMODE@0xf18. Not saved. |
| `0xdccc3` | replay_seen_percent | high | investigation | replay_seen_count x 100 / replay_entry_count (SETMEMOIR@0x21c..0x22a), drawn by HMODE@0x11d7. Not saved. |
| `0xdccc4` | replay_seen_count | high | investigation | The replay entries the catalog marks shown (SETMEMOIR@0x208). Not saved. |
| `0xdccc5` | replay_entry_count | high | investigation | The replay entries that are set (SETMEMOIR@0x20f). Not saved. |
| `0xdce7e` | music_unlocked_percent | high | investigation | music_unlocked_count x 100 / music_track_count (SETMEMOIR@0x2a0..0x2ae). Not saved. |
| `0xdce7f` | music_unlocked_count | high | investigation | The tracks the catalog marks unlocked (SETMEMOIR@0x28f). Not saved. |
| `0xdce80` | music_track_count | high | investigation | The tracks with an unlock resource (SETMEMOIR@0x296); MMODE pages through the list by it (MMODE@0x11a, @0x6db..0x6f7). Not saved. |
| `0x1f1abb` | skill_count_change | high | investigation | ADDMEDAL's count argument: added to skill_stocks[current_skill], which is then kept at 1 for a unique skill (skill_unique_flags) or at 99 (ADDMEDAL@0x1..0x4d). SETUN passes 0 to mark a skill obtained without stock (SETUN@0x705). Not saved. |
| `0x239c1b` | routine_step_result | high | investigation | A rule script's answer, a set of bits: MVRTN clears it (MVRTN@0xbe), stops at the first step that leaves it nonzero (MVRTN@0x2d7) and sets 1 if none does (MVRTN@0x2e1..0x2ef). FIELD then moves the unit on 2, uses its action on 4 and runs label_88a7 on 8 (FIELD@0x48b5..0x4926); 1 alone ends the turn. Not saved. |
| `0x3777e8` | briefing_advisor_count | med | investigation | How many briefing_advisors there are; INIT2 sets 3 (INIT2@0x263, @0x268). Not saved. |
| `0x377809` | stage_quest_percents | high | investigation | By stage: 100 × achieved / count (ALLMAP@0x1302..0x14b0), drawn by BRIEF@0x5f4..0x628 and SELSTAGE@0x12b8. Not saved. |
| `0x377bf1` | stage_quests_achieved | high | investigation | By stage: how many of its quests are achieved (ALLMAP@0x1302..0x14b0). Not saved. |
| `0x377fd9` | stage_quest_counts | high | investigation | By stage: how many quests it has, counted by ALLMAP@0x1302..0x14b0 from quest_stages; SELSTAGE@0x126f shows the percentage only when it is nonzero. Not saved. |

## data-table

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x4715` | town_site_characters | med | investigation | Saved, by site: the three characters of the scene waiting there, copied from SCINIT's G[0xc2ca6] (TOWN@0x8a1..0x8dd). |
| `0x4770` | fate_states | high | investigation | Saved, by fate id. SETFATE recomputes bit 0 while bits 1 and 2 are clear: set when fate_required_flags hold and no fate_forbidding_flags (SETFATE@0x32..0x4e); while only bit 0 is set it sets bit 1 or bit 2 from fate_bit1_* or fate_bit2_*, which no record fills in this version (SETFATE@0x184, @0x25b). INFOFT@0x7e1 lists the fates with bit 0 and greys those with bit 1 or 2 (@0xc43). SYSTEM4@0x653 and INFO@0x20 run SETFATE. |
| `0x5f01` | world_place_states | med | investigation | Saved, by ZOINIT id: bit 0 open (ALLMAP@0x173b); bit 1 the hex has a quest available and not achieved, bit 2 achieved, bit 3 its reward collected (from quest_states, ALLMAP@0x1375..0x13be); the hex's zone gets bit 2 when the quest is achieved, else bit 1 (ALLMAP@0x13c3..0x1408); ALLMAP@0x468..0x4b0 sets bit 3 of a zone whose state & 0xf is 5 after GETPOINT. SELSTAGE@0xa8a marks a hex whose state & 7 is 3. |
| `0x62e9` | world_place_quests | med | investigation | By hex: the quest (QUINIT id) on it, cleared and rebuilt by ALLMAP from quest_hexes (ALLMAP@0x1302..0x134d). Saved, but rebuilt whenever ALLMAP runs. |
| `0x66d3` | town_site_states | med | investigation | Saved, by site: bit 0 shown, bit 1 has an event. TOWN clears it (TOWN@0x86e) and sets it again (TOWN@0x8eb, @0x9a1); site 1 is added when G[0x66d4] & 2 is 0, G[0xa4a13] is 0 and G[0xb004e] is 0 (TOWN@0x8f6..0x92c). Clicking a site with bit 1 plays town_site_scenes (TOWN@0x69a..0x6e4). |
| `0x6701` | stage_revealed_rows | med | investigation | Saved, by stage: the fog of the stage's map, one 32-bit mask of revealed columns a row (rows 0..21 used). FIELD@0x24b..0x269 sets every row to 0x7fffffff on a stage_revealed stage; DELLAND@0x97..0xa2 resets a cell's bit; BRIEF@0x9de colours the minimap by it (indexed by field_map, which equals the stage id on most stages). |
| `0x95047` | field_orientation | med | investigation | The map's facing in play, copied from stage_orientations; SETHEX and BRIEF read it. Saved. |
| `0x95048` | field_bgm | high | investigation | The field's music in play, copied from stage_bgm (FIELD@0xd2..0xe4) and played at FIELD@0x9ae. Saved. |
| `0x95049` | field_conditions | med | investigation | The conditions in play, copied from stage_conditions on the first play (FIELD@0x10d..0x156): the enemy, the object kind, the victory flag and the defeat flag. FIELD@0x28fb..0x2b12 tests them each turn. Saved. |
| `0x959c2` | battle_cell_units | med | investigation | The unit on each cell, G[0x959c2 + 22y + x]: FIELD writes the acting unit at a cell (FIELD@0x2123..0x212e, @0x21a1..0x21ac) and a placed unit at its cell (FIELD@0x344f..0x345a). Saved. |
| `0x9655a` | stage_cleared | high | investigation | Saved, by stage: 1 once cleared; RESULT@0x480..0x4af sets it on a victory (G[0x96942] = 1) of an uncleared stage. It picks the column of stage_bgm, stage_turn_limits, stage_turn_limit_wins and the set of stage_characters; CHECKCONTRACT@0x1c0 achieves a kind-1 quest by it; ALLMAP@0x1756 tests prerequisites with it; AIINIT reads it. |
| `0x96945` | field_start_column | high | investigation | The start cell's column, copied from stage_start_columns (FIELD@0xfc); FIELD@0x1c5d puts it in local 0xbf4, the column index of the 22-column map grids. Saved. |
| `0x96946` | field_start_row | high | investigation | The start cell's row, copied from stage_start_rows (FIELD@0x108; FIELD@0x1c62, local 0xbf5). Saved. |
| `0x988c8` | battle_unit_flags | med | investigation | A unit's flags. Bit 1 (2) marks a unit on the field: SALLYUN sets it (SALLYUN@0x0..0x7), RETREATUN tests it and clears all the flags (RETREATUN@0x0..0xe, @0x156); SKACT gives a unit it creates 0x10003 (SKACT@0x593..0x59a). Saved. |
| `0x988fa` | battle_unit_sides | high | investigation | A unit's side, 0..4; side 1 is the player's (FIELD@0x4848). SALLYUN and RETREATUN count it in battle_side_unit_counts. Saved. |
| `0x98990` | battle_unit_xs | high | investigation | A unit's cell x on the 22-wide map grids (SKACT@0x2a7..0x2bf, MVRTN@0xe0). Saved. |
| `0x989c2` | battle_unit_ys | high | investigation | A unit's cell y on the map grids (SKACT@0x2b3..0x2bf, MVRTN@0xec). Saved. |
| `0x989f4` | battle_unit_facings | high | investigation | A unit's facing, 0..5 on the hex map; SKACT turns a unit round with (facing + 3) mod 6 (SKACT@0xfa..0x10f), and FIELD derives battle_animation_direction from it. Saved. |
| `0x98a58` | battle_unit_chosen_actions | high | investigation | The SKINIT action a unit will use; a rule writes the action in play G[0x1f1aba] (RTN_M011@0x2d9..0x2e0), FIELD reads it (FIELD@0x1fb6). Saved. |
| `0x98aee` | battle_unit_characters | high | investigation | A unit's character, a CNINIT id; SETUN copies the character's CNINIT arrays into the unit by it (SETUN@0x1..0x154), FIELD reads CNINIT G[0x19a255] by it (FIELD@0x133d5). Saved. |
| `0x98b52` | battle_unit_terrain_aptitudes | med | investigation | Six values a unit takes from its character's CNINIT G[0x19c195 + 6 x char] (SETUN@0xd..0x2d), each action of SKINIT kind G[0x1f68dc] 0 adding its SKINIT G[0x20c09c + 6 x action] (SETUN@0x803..0x8ae). The columns are the terrain aptitudes: CNINIT's character_terrain_aptitudes, SKINIT's skill_terrain_adaptations and GRINIT's growth_terrain_aptitude_gains, added column by column. Saved. Columns: 0=sky, 1=ground, 2=water, 3=snow, 4=lava, 5=wasteland. |
| `0x98c7e` | battle_unit_stats | med | investigation | Ten values from the character's CNINIT G[0x1a1f55 + 10 x char] (SETUN@0x34..0x54), the same actions adding SKINIT G[0x211e5c + 10 x action] (SETUN@0x828..0x86d). Column 8 adds into the side's battle_side_pool_caps (SALLYUN@0x2d..0x69). The columns are the stats: CNINIT's character_stats, SKINIT's skill_stat_modifiers and GRINIT's growth_stat_gains, added column by column; a completed board cell adds its gain to column 6, 7, 4 or 5 by its kind 1..4 (SETUN@0x354..0x42e). Saved. Columns: 0=move, 1=jump, 2=search, 3=max_hp, 4=hit, 5=max_evasion, 6=attack, 7=magic, 8=divine_power_capacity, 9=sortie_cost. |
| `0x98e72` | battle_unit_actions | high | investigation | A unit's actions, SKINIT ids: the character's nonzero CNINIT G[0x1aea75 + 9 x char + i], then the placement's extra action (USINIT's G[0x3604e6 + placement]) in column 9 (SETUN@0x5b..0xd4, FIELD@0x36cd..0x36d4). Saved. |
| `0x9925a` | battle_unit_hp | high | investigation | A unit's HP; RTN_M011 takes 100 x HP / battle_unit_max_hp as its HP percent (RTN_M011@0x1c9..0x216), SKACT halves it (SKACT@0x561..0x56f). Saved. |
| `0x9928c` | battle_unit_max_hp | high | investigation | A unit's maximum HP (RTN_M011@0x1c9..0x216). Saved. |
| `0x99548` | battle_unit_routines | high | investigation | A unit's RTINIT routine: USINIT's G[0x360518 + placement], or the character's CNINIT G[0x1b7715 + character] when that is 0 (FIELD@0x3696..0x36c8); SKACT copies it to a unit it creates (SKACT@0x5f7..0x605). MVRTN runs it (MVRTN@0xc3). Saved. |
| `0x9a214` | battle_snapshot_story_flags | high | investigation | The battle snapshot's copy of the 10000 story flags from G[0xee6] (FIELD@0xd36e), taken before a unit acts (FIELD@0x13d3, @0x25e3, @0x2704) unless the play style G[0xb23bb] is 1; the restore at FIELD@0xd1d1 (label_d5e1) puts it back. Saved. |
| `0xa211f` | character_recruited_flags | med | investigation | Saved. 1 once the character has joined (UNITECH@0x42e). GAMECLEAR@0x3a0 stores it in the shared profile, and GAMESTART@0x7cf..0x876 rejoins those characters in a new game while option bit G[0x4f45] & 2 is set. |
| `0xa2183` | character_flags | med | investigation | Saved. Bit 0 joined once, bit 1 in the party, bit 2 away (LEAVECH sets it; EDUCATE, ENROLL, EQUIP and ORGANIZE test it), bit 16 active, bit 17 cleared on join (UNITECH@0x4d2..0x61f); a member in play is flags & 0x10007 (ALLMAP, FIELD, SELSTAGE). INIT2@0x322..0x387 clears bits 0 and 1 of a character with bit 1, level 0 and no link on every load. |
| `0xa21e7` | skill_stocks | high | investigation | The stock of each skill. ADDMEDAL adds G[0x1f1abb] to it, capped at 1 or 99 (ADDMEDAL@0x16); ENROLL takes back the skills a session gave (ENROLL@0x10ea); EQUIP, SHOP, STACKMEDAL and FIELD read it. Saved, and carried to a new game: GAMECLEAR stores it in the shared profile, GAMESTART loads it when the profile's G[0x4f43] is set (GAMESTART@0x53e). |
| `0xa3187` | board_offered_flags | high | investigation | 1 when the board is offered. The scenes set them board by board (SC0000@0x20da8 board 1, SC0010@0x13571 board 2 … $1$SC6010@0x104fb board 12); DEBUGAM@0x289 sets all; DEAL@0xc9 lists the boards by it. Saved, and carried to a new game like skill_stocks. |
| `0xa31a5` | board_lock_states | high | investigation | A board lock's state, G[0xa31a5 + 5 × board + lock] (locks 0..2): bit 0 known, bit 1 open (ENROLL@0x1698, @0x16ee); ENROLL@0x9f7 refuses a cell whose lock is known and not open. Saved; not carried to a new game. |
| `0xa323e` | quest_states | high | investigation | Saved, by quest: bit 0 available (CHECKCONTRACT@0x18d, when its hex is open, its stage's state & 3 is 3, its required flags are set and no forbidding flag is), bit 1 not available now (set for every unachieved quest at CHECKCONTRACT@0x7b, reset when it opens at @0x199), bit 2 achieved (CHECKCONTRACT@0x257), bit 3 its reward collected (ALLMAP@0x10a4). FIELD and GETMEDAL count progress only on a quest whose state & 7 is 1. |
| `0xa3626` | quest_progress | high | investigation | Saved, by quest: the count toward quest_counts. FIELD adds 1 (kind 6 FIELD@0x287d, kind 4 @0x8cd2 and @0xc559, kind 2 @0xb356, kind 7 @0xb3fb); GETMEDAL@0xccc adds the reward count for kind 3. |
| `0xa4a14` | character_battle_states | low | investigation | Saved. The character's state in the battle in play, cleared at a map's start (FIELD@0x310): bit 0 in the roster ORGANIZE lists (ORGANIZE@0xdcf), bit 1 placed (FIELD@0x35cd), bit 3 defeated (DEFEATCH@0x33d..0x3ed), bit 17 set for a linked character (ORGANIZE@0x1467); RETREATUN@0xa4 tests bit 16. GAMECLEAR@0x18e keeps it in the shared profile. |
| `0xa4a78` | character_board_points | med | investigation | The character's points for opening board cells, by cell kind 1..4 (column kind - 1), the kinds by which SETUN adds a completed cell's gain (SETUN@0x354..0x42e). ENROLL refuses a cell without a point (ENROLL@0xa32) and spends one (@0xa89); DEBUGAM sets them. A kill adds the enemy's character_kill_rewards to them, each kept within 0 and 999 (FIELD@0xb1ee..0xb27d); A stage's first clear adds its bonuses to the joined characters' (RESULT@0xbae..0xc8f). DRAWUNPARAM@0xea5 draws them. Saved, and carried to a new game like skill_stocks. Columns: 0=attack, 1=magic, 2=hit, 3=evasion. |
| `0xa4c08` | character_board_open_cells | high | investigation | The board's open cells, bit 5 × row + column of G[0xa4c08 + 30 × char + board]. ENROLL sets a bit when the player opens a cell (ENROLL@0xa7d); UNITECH opens the cells with a negative lock (UNITECH@0x16a); SETUN counts them (SETUN@0x326). Saved, and carried to a new game like skill_stocks. |
| `0xa57c0` | character_equipped_skills | high | investigation | A character's nine equipped skills. EQUIP writes them; UNITECH fills a new character's by skill kind (UNITECH@0x3b5); SETUN copies them into the unit's skills G[0x98e72 + 10 × unit] (SETUN@0x1d1). Saved, and carried to a new game like skill_stocks. |
| `0xa5b44` | character_skill_slot_sets | med | investigation | Saved. Five stored sets of the nine skill slots at 9 × set + slot: STACKMEDAL stores character_equipped_skills into a set (STACKMEDAL@0x366..0x38d) and loads one back (@0x40f..0x438). |
| `0xa6cd8` | character_levels | high | investigation | The character's level: its base level G[0x19b1f5 + char] plus the completed rows and columns of its boards. SETUN writes it for a joined character (SETUN@0x160, @0x79d); UNITECH sets it up (UNITECH@0x32, @0x1d2); EQUIP's cost limit (EQUIP@0x1401). Saved, and carried to a new game like skill_stocks. |
| `0xa6d3c` | character_kill_counts | med | investigation | Saved. Kills, one added per defeated enemy (FIELD@0xb285); DRAWUNPARAM@0xfc9 draws it; SETUN@0x97f derives skills 0x97a..0x97c from it divided by 8 and by 25. |
| `0xa6da0` | character_training_values | high | investigation | The character's three training values, which EDUCATE raises up to G[0x37a508 + k] × the cap G[0x37a50b + k] (EDUCATE@0x83b); SETUN adds each divided by its step G[0x37a508 + k] to max HP, attack and magic (SETUN@0xc0f..@0xc95). Saved, and carried to a new game like skill_stocks. Columns: 0=hp, 1=attack, 2=magic. |
| `0xa6ecc` | character_form_skills | med | investigation | The character's form skill, a skill with skill_forms (EQUIP@0x16a0, STACKMEDAL@0x627); SETUN@0xa96 and FELLOW read it. The forms are costumes: the first append's 裸鎧エルバラード (0x992) and 裸鎧ラヴィリエ (0x993) among them. UNITECH@0x337 takes it from an innate skill with skill_forms > 0 at a join; SETUN@0xabb gives it to the unit (G[0x99f70]), and $1$CSINIT and $1$CAINIT swap a scene's pictures and faces by it. Saved, and carried to a new game like skill_stocks. |
| `0xa6f30` | skill_obtained_flags | med | investigation | 1 once the skill has been obtained; ADDMEDAL sets it. EQUIP, SHOP, GETMEDAL, FIELD and UNITECH read it. Saved, and carried to a new game like skill_stocks. |
| `0xa7ed0` | speaker_heard_flags | high | investigation | By character id: set once the character spoke a page under its name, name form 0 (SC0000@0x22ccc..0x22d02, unless the debug flags G[0x37bfa4..0x37bfa6] are set), and stored in the shared profile. The 設定 voice page (CONFIG4@0x12f8) and the 人物 book (INFO@0x414) require it. Saved, and kept in the shared profile. |
| `0xa8e70` | scene_seen_flags | high | investigation | Scenes this player has seen, by scene number: set at the scene's end and stored in the shared profile, by SYSTEM4@0x5e8..0x64f, by each scene script (SC0010@0xbe5..0xc37) and by EXTRA (EXTRA@0xeb9..0xecc), unless scene_run_mode, debug_play_active, G[0x37bfa5] or extras_room_active is set. INFO@0xde loads all of them; INFOCH and INFOVO unlock entries by scene number + 1 (INFOCH@0x1015..0x1038, INFOVO@0xd83..0xda6). Saved, and kept in the shared profile. |
| `0xab580` | skill_book_entries | med | investigation | 1 when the skill book shows the skill. ADDMEDAL sets it and stores it in the shared profile, unless G[0x37bfa4], G[0x37bfa5], G[0x37bfa6] or G[0xb3e5c] is set; INFO@0x17d loads it from the profile for each skill with skill_book_flags, and INFOSK lists by it. Saved, and kept in the shared profile. |
| `0xac520` | character_met_flags | high | investigation | By character id: set at a join and stored in the shared profile unless a debug flag is set (UNITECH@0x472..0x485); the unit book opens an entry only with it (INFOUN@0x909; INFO@0x116). Saved, and kept in the shared profile. |
| `0xad4c0` | quest_rewards_collected | med | investigation | By quest: 1 once ALLMAP has handed its reward over (ALLMAP@0x1087..0x109a), stored with store-shared-profile-int. Saved, and kept in the shared profile. |
| `0xb2a71` | stage_states | high | investigation | By stage: bit 0 available (prerequisite cleared, flags met, ALLMAP label_1748), bit 1 its characters ready (ALLMAP@0x185e..0x18d1). Cleared and rebuilt by ALLMAP@0x12b6; SELSTAGE@0x7d0 lists a zone's stages with bit 0; CHECKCONTRACT@0xb5 needs & 3 == 3. Saved, but rebuilt whenever ALLMAP runs. |
| `0xb3e62` | sound_channels | high | investigation | 0, 4, 5, 7, copied by SYSTEM4@0x208: the channels the scenes and the extras release sound on (sfx-release (global-int 0xb3e62), in 173 scenes, EXTRA, HMODE, SYSTEM4@0x4e0). Not saved. |
| `0xb3e76` | scene_graphic_element_numbers | high | investigation | 221000, 221020, 221100, ..., 221260, 222000 (INIT2@0x16e..0x1a5): the graphic element numbers of a scene's layers, which the scenes draw and erase through (177 scripts). Not saved. |
| `0xb9066` | scene_script_ids | high | investigation | SCINIT: the script that plays each scene, a packed script id (126 is SC0000.BIN; an append's scenes carry its selector in the top byte, $1$SC6000). 605 scenes, 0 to 6107: 554 base, 43 from $1$SCINIT (6000 to 6053) and 8 from $2$SCINIT (6100 to 6107); one script holds several numbers (122 base scripts, 6 $1$, 1 $2$: $2$SC6100). The scene pass copies it into current_scene_script_id (SYSTEM4@0x327). Not saved. |
| `0xbb776` | scene_offer_contexts | high | investigation | SCINIT: the SCJUMP context, 1 to 12, whose rules offer the scene; every scene has one, and it lines up with the scene's comment kind (1 週送りＡＤＶイベント … 4 親睦イベント … 12 行動後イベント). 662 of SCJUMP's 677 rules offer a scene in the context its cell gives. A handover copies it into scjump_context_id (TOWN@0x6dd, SELSTAGE@0x50f). Not saved. |
| `0xbde86` | scene_visit_ranks | med | investigation | SCINIT, not written: a visit rule compares it, the scene in a town site's slot against the new one, and replaces the old when its rank is higher (SCJUMP@0x1ebf, $1$SCJUMP@0x147); with every cell 0 a slot keeps the first scene a rule puts in it. Not saved. |
| `0xc0596` | scene_on_map_flags | high | investigation | SCINIT: 1 on a scene played over the map (254 scenes, 217 base, 29 $1$ and 8 $2$). ALLMAP, FIELD and TOWN copy it into scene_over_map (ALLMAP@0x2eab, FIELD@0x156c8, TOWN@0x108d); SELSTAGE tests it (SELSTAGE@0x1a4a). Not saved. |
| `0xc2ca6` | scene_characters | high | investigation | SCINIT: up to three characters the scene features, CNINIT ids 1 to 99 (220 scenes). SELSTAGE draws each one's icon, CNINIT's G[0x1c80b5 + id] (SELSTAGE@0xf96, @0x1408); TOWN copies the three into its site's G[0x4715 + 3 x site] when the scene takes a visit slot (TOWN@0x8b6..0x8dd), which SETTOWNTEX draws (SETTOWNTEX@0x135). Not saved. |
| `0xca1d6` | cg_gallery_pictures | high | investigation | CGINIT, three pictures an entry: 0 the CG (EVnnnn), 1 its thumbnail (EVTnnnn), which CGVIEWER draws at 128 x 72 (CGVIEWER@0x1c52..0x1c72) beside the CG (CGVIEWER@0x104f, @0x1085); 2 (EVMnnnn, 600 entries) the picture SAVE puts in a slot's thumbnail when that CG is on screen (SAVE@0xc7d..0xcba). 1224 entries, ids 1 to 1224 (34 from $1$CGINIT, 19 from $2$CGINIT). Not saved. |
| `0xcc4fe` | cg_gallery_tabs | high | investigation | CGINIT: the entry's tab, 1 to 12, 21 for the first append's and 22 for the second's; SETMEMOIR files it in tab - 1 (SETMEMOIR@0x5e). Not saved. |
| `0xcd0b6` | cg_gallery_pages | high | investigation | CGINIT: the entry's page in its tab, 1 to 12 (SETMEMOIR@0x6c). Not saved. |
| `0xcdc6e` | cg_gallery_slots | high | investigation | CGINIT: the entry's place on its page, 1 to 27; SETMEMOIR skips an entry with none (SETMEMOIR@0x50, @0x81). No two entries share a place. Not saved. |
| `0xce826` | cg_view_offset_x | med | investigation | CGINIT, 14 entries: for a CG larger than the screen, CGVIEWER places it at minus this x (CGVIEWER@0x19ec..0x1a12). Not saved. |
| `0xcf3de` | cg_view_offset_y | med | investigation | CGINIT, 14 entries: the y of cg_view_offset_x (CGVIEWER@0x19ff..0x1a12). Not saved. |
| `0xcff96` | cg_gallery_alt_unlocks | high | investigation | CGINIT, 155 entries: a second picture (a CInnnn picture) that unlocks the entry when the CG itself has not been shown (is-catalog-resource-unlocked, SETMEMOIR@0xaf..0xe9). Not saved. |
| `0xd0b4e` | cg_tab_sheets | high | investigation | The CG gallery's tab pictures: SO050A to SO050L for tabs 0 to 11 (INIT2@0xfb..0x132), $1$SO050A for tab 20 ($1$AUTORUN@0xb5), $2$SO050A for tab 21 ($2$AUTORUN@0xb0). CGMODE shows a tab for each one set (CGMODE@0xba7, @0xd18). Not saved. |
| `0xd0b79` | cg_gallery_grid | med | investigation | Built by SETMEMOIR (SETMEMOIR@0x7a..0x137): for tab t and cell 100 x (page - 1) + place - 1, the entry's id when shown, -1 when not, 0 where no entry is. CGMODE and CGVIEWER draw from it. Not saved. |
| `0xdc6f9` | cg_page_seen_counts | high | investigation | Built by SETMEMOIR: the shown entries of each tab's page (SETMEMOIR@0x105..0x11b). CGMODE opens a page only when its count is above 0 (CGMODE@0x928). Not saved. |
| `0xdc8d9` | cg_page_entry_counts | high | investigation | Built by SETMEMOIR: the entries of each tab's page (SETMEMOIR@0x13e..0x154). CGMODE lists a page only when its count is above 0 (CGMODE@0xbfa). Not saved. |
| `0xdcabb` | replay_entries | high | investigation | SPINIT, keyed by 6 x page + slot (40 pages of 6): the replay script (SP0104.BIN …) or the movie (OP.MPG, ED.MPG) the entry plays. 45 entries: pages 0 to 6 and 30 (the movies) from the base, page 10 slot 0 from $1$SPINIT ($1$SP6012); $2$SPINIT is empty. Not saved. |
| `0xdcbab` | replay_kinds | high | investigation | SPINIT: 2 runs the entry as a scene (call-script, HMODE@0xd77..0xd82), 1 plays it as a movie (play-modal-movie-to-surface, HMODE@0xfe4..0xfef) (HMODE@0x930..0x94f). Not saved. |
| `0xdcc9b` | replay_page_sheets | high | investigation | The replay room's page pictures: SO051A to SO051G for pages 0 to 6 and SO051Z for page 30 (INIT2@0x137..0x15a), $1$SO051A for page 10 ($1$AUTORUN@0xba); the second append adds none. HMODE shows a page for each one set (HMODE@0xa2a..0xa44, @0x13d4). Not saved. |
| `0xdccc6` | replay_seen_flags | high | investigation | Built by SETMEMOIR: 1 for each replay entry the catalog marks shown (SETMEMOIR@0x1cf..0x203). HMODE offers a slot only when it is set (HMODE@0x907..0x92f). Not saved. |
| `0xdcdb6` | music_unlock_resources | high | investigation | MUINIT: what the catalog must mark shown for the track (SETMEMOIR@0x262..0x277): the track's BGMnnn.OGG, or the script that plays the song (tracks 1 and 37 ED.BIN, 2 OP.BIN). 37 tracks, ids 1 to 37. Not saved. |
| `0xdce1a` | music_bgm_numbers | high | investigation | MUINIT: the BGM number play-bgm plays for the track (MMODE@0x670..0x677, @0x718, @0x785). Not saved. |
| `0xdce81` | music_unlocked_tracks | high | investigation | Built by SETMEMOIR: the music room's list in track order, the track id when unlocked and 0 when not (SETMEMOIR@0x231..0x28a). MMODE plays music_bgm_numbers of the entry (MMODE@0x669..0x677). Not saved. |
| `0xdcf49` | extra_scripts | high | investigation | EXINIT: the extra's script, EX0001.BIN for id 1 (EXINIT@0x5). EXTRA lists every id with one (EXTRA@0xa02) and runs it with scene_run_mode 0 (EXTRA@0xd40..0xd4c). Not saved. |
| `0xdcfad` | extra_thumbnails | high | investigation | EXINIT: the picture EXTRA shows for the extra, EXT0001.AGF for id 1 (EXINIT@0xa; EXTRA@0x1267..0x128a). Not saved. |
| `0xdd011` | room_guide_character_ids | high | investigation | EUINIT: the extras room guide's character (39, 40, 40 for guides 1 to 3), whose voice setting gives its voice's mute switch and the text colour (ROOM@0x61c..0x68b, @0x83e..0x8be). ROOM picks only a guide that has one (ROOM@0x22). Not saved. |
| `0xdd01b` | room_guide_weights | high | investigation | EUINIT: the chance of each guide (50, 40, 10): ROOM picks one at random by these weights (random-modulo, ROOM@0x22..0xb4). Not saved. |
| `0xdd025` | room_guide_pictures | high | investigation | EUINIT: the guide's picture on page k, 1 the greeting and 2 to 6 the CG, replay, music, extra and information pages (CS0039AAA.AGF …; ROOM@0x760..0x7a7). Not saved. |
| `0xdd089` | room_guide_voices | high | investigation | EUINIT: the voice the guide says on page k (EUA0074.OGG …; ROOM@0x60a, @0x6a6..0x6b1). Not saved. |
| `0xdd0ed` | battle_info_sort_keys | high | investigation | BIINIT: the topic's place in INFOBA's list, 10, 20, 30 … (1 to 330, 34 distinct) (sort-indices-by-key-sum, INFOBA@0x9e0). 34 topics, ids 1 to 34. Not saved. |
| `0xdd151` | battle_info_pictures | high | investigation | BIINIT: the page INFOBA shows for the topic, BI001.AGF to BI034.AGF (INFOBA@0xdec). Not saved. |
| `0xdd1b5` | glossary_sort_keys | high | investigation | VIINIT: the glossary's order, 10, 20 … (INFOVO@0x85a). The table's leader. Not saved. |
| `0xdd59d` | glossary_line_conditions | high | investigation | VIINIT: three conditions per line of the ten at 3 × line + k, scene_seen_flags[n − 1]; a line shows when its first is 0 or any is set (INFOVO@0xd09..0xdb5); line 0's open the entry (INFO@0x257..0x2e6). Not saved. |
| `0xe4acd` | profile_sort_keys | high | investigation | CIINIT: the 人物 book's order, 10, 20 … (INFOCH@0xd30). The table's leader. Not saved. |
| `0xe4eb5` | profile_line_characters | high | investigation | CIINIT: per line, a character, in the data the profile's own id (profile 4 ニック: 5, its base character). Only column 0 is read: INFO@0x3f2..0x433 opens the profile only while speaker_heard_flags has that character. Not saved. |
| `0xe6df5` | profile_line_conditions | high | investigation | CIINIT: three conditions per line of the eight at 3 × line + k, scene_seen_flags[n − 1]. A line shows when its first is 0 or any of its three is set (INFOCH@0x1551..0x1602); line 0's decide whether the book opens the profile at all (INFO@0x359..0x3ef). 10 profiles have any. Not saved. |
| `0xecbb5` | character_form_conditions | high | investigation | CFINIT: three conditions per form at 3 × form + k, scene_seen_flags[n − 1] as for profile_line_conditions; a form shows when its first is 0 or any is set (INFOCH@0xf96..0x1047). Only character 12's forms 2..4 have any. Not saved. |
| `0xfb615` | character_form_costumes | med | investigation | CFINIT: the costume number the form shows, 14 on most; FELLOW draws the form whose costume equals SKINIT's G[0x1f787c] of the character's character_form_skills skill, else form 1 (FELLOW@0xde7..0xe43). Not saved. |
| `0x100435` | character_form_pictures | high | investigation | CFINIT: the form's picture, which INFOCH@0x169d draws on element 0xc4 centred on x 1000 and standing on y 720, and FELLOW@0xe4b draws for the chosen form. Not saved. |
| `0x105255` | character_form_gallery_pictures | med | investigation | CFINIT: up to 25 pictures per form at 25 × form + k; INFOCH@0x10a4..0x10d7 counts them, and the book steps through them (INFOCH@0x1137..0x119b) on element 0xc6, centred on x 714 and standing on y 640 (INFOCH@0x1952). Not saved. |
| `0x17f375` | character_form_backdrops | med | investigation | CFINIT: per form, a 1280 × 720 picture INFOCH@0x1628..0x1682 draws on element 0xc3 at (552, 146), scaled to 57%. Not saved. |
| `0x184196` | fate_sort_keys | high | investigation | FTINIT: the fate book's order, 10..5420; INFOFT@0x7af sorts by it and lists from the highest key down. The table's leader. Not saved. |
| `0x18457e` | fate_required_flags | high | investigation | FTINIT: up to three story flags n, each requiring G[0xee6][n − 1] == 1 for bit 0 of fate_states (SETFATE@0xbe..0xf7). Not saved. |
| `0x185136` | fate_forbidding_flags | high | investigation | FTINIT: up to three story flags n, any set keeping bit 0 of fate_states clear (SETFATE@0x118..0x151). Only fates 254..504 have one. Not saved. |
| `0x185cee` | fate_bit2_required_flags | high | investigation | FTINIT's block: the story flags bit 2 of fate_states requires (SETFATE@0x25b..0x292). No record writes it in this version. Not saved. |
| `0x1868a6` | fate_bit2_forbidding_flags | high | investigation | FTINIT's block: the story flags that keep bit 2 of fate_states clear (SETFATE@0x2ba..0x2f1). No record writes it. Not saved. |
| `0x18745e` | fate_bit1_required_flags | high | investigation | FTINIT's block: the story flags bit 1 of fate_states requires (SETFATE@0x184..0x1bb). No record writes it. Not saved. |
| `0x188016` | fate_bit1_forbidding_flags | high | investigation | FTINIT's block: the story flags that keep bit 1 of fate_states clear (SETFATE@0x1e3..0x21a). No record writes it. Not saved. |
| `0x188c33` | tutorial_kinds | high | investigation | TUINIT: the tutorial's kind, 1 to 3 (17, 7 and 3 of 27): TUTORIAL shows nothing for kind 0 or when bit kind - 1 of tutorial_kinds_off is set (TUTORIAL@0x26..0x50). Not saved. |
| `0x188c97` | tutorial_screens | high | investigation | TUINIT: the tutorial's full-screen picture (TU001.AGF …; TUTORIAL@0x5f..0x74). Not saved. |
| `0x188cfb` | tutorial_part_pictures | high | investigation | TUINIT: up to three animated parts drawn over the screen (TS001A.AGF …; TUTORIAL@0xbd..0xe8). Not saved. |
| `0x188f53` | tutorial_part_widths | high | investigation | TUINIT: a part's frame width, 80 or 100 (draw-texture, TUTORIAL@0x104..0x130). Not saved. |
| `0x18907f` | tutorial_part_heights | high | investigation | TUINIT: a part's frame height, 80 or 100 (TUTORIAL@0x10f..0x130). Not saved. |
| `0x1891ab` | tutorial_part_columns | med | investigation | TUINIT: the frames a row of the part's sheet, 1 or 6 (animate-gfx-srcrect-loop's column count, TUTORIAL@0x177..0x182). Not saved. |
| `0x189403` | tutorial_part_frames | high | investigation | TUINIT: the part's frame count, 6 (TUTORIAL@0x15a..0x182). Not saved. |
| `0x18952f` | tutorial_part_loop_times | high | investigation | TUINIT: the part's loop in ms, 480; TUTORIAL divides it by tutorial_part_frames for a frame's time (TUTORIAL@0x14f..0x165). Not saved. |
| `0x18965b` | tutorial_part_x | high | investigation | TUINIT: the part's x on the screen (TUTORIAL@0x11a..0x130). Not saved. |
| `0x189787` | tutorial_part_y | high | investigation | TUINIT: the part's y on the screen (TUTORIAL@0x125..0x130). Not saved. |
| `0x1898b3` | voice_setting_name_colors | high | investigation | CVINIT: the default name colour, 0x3a3a3a for narration; the table's leader. INITCONFIG4@0x2c..0x65 copies it into voice_name_colors, −1 where it is 0; INIT2@0x28b..0x2cf fills a −1 again; CONFIG4@0xb8e resets a setting to it. Not saved. |
| `0x18a854` | character_base_characters | high | investigation | CNINIT: the base character, its own id for most; a story character met as an enemy, or another form of it, names the person (ニック 4, 6, 7 → 5; 81 → 22; 551..555 → 11..19). The table's leader. The page reads the voice setting through it (SC0000@0xec4..0xee7; RESULT@0xdf); SETUN gives a character below 100 the costume G[0xa6ecc][base] (SETUN@0xabb). 192 scripts read it. Not saved. |
| `0x18b7f4` | character_voice_settings | high | investigation | CVINIT, keyed by character id 1..61: the character's voice setting 3..43, 0 for none (CVINIT@0x87: character 1 → 3). The page reads it through character_base_characters (SC0000@0xecb). Not saved. |
| `0x18c794` | voice_setting_characters | high | investigation | CVINIT: the setting's character (CVINIT@0x82). The 設定 voice page shows the row's name and picture once that character is in speaker_heard_flags, and the column-1 label and picture before (CONFIG4@0x12e3..0x1317). Not saved. |
| `0x18d734` | voice_setting_sort_keys | high | investigation | CVINIT: the voice page's order, 1000 narration, 980 and 990 the generic voices, 30, 40 … the characters; CONFIG4@0x128c sorts by it. Not saved. |
| `0x18e6d4` | voice_setting_sample_voices | high | investigation | CVINIT: the sample voice the 設定 voice page plays (CONFIG4@0xd6a). Not saved. |
| `0x18f674` | voice_setting_pictures | high | investigation | CVINIT: two pictures, column 0 once the setting's character is heard, column 1 before; the page lists only settings with a column-0 picture (CONFIG4@0x12be) and draws the one in play on element 0xc2 (CONFIG4@0x1671). Not saved. |
| `0x1915b5` | character_unit_book_flags | high | investigation | CNINIT: 1 on the 326 characters the 図鑑's unit book lists. INFO counts them and those character_met_flags marks (INFO@0x108..0x148); INFOUN lists them (INFOUN@0xa56). Not saved. |
| `0x192555` | character_sort_keys | high | investigation | CNINIT: the sort key, 10..33510. DEAL@0xa, INFOUN@0xa24, FELLOW@0xa42 and ORGANIZE@0x1066 sort by it. Not saved. |
| `0x1934f5` | character_sexes | high | investigation | CNINIT: 1×123, 2×116, 3×109. A speaker with no voice setting speaks with setting 2 一般女性 when it is 2 and setting 1 一般男性 otherwise (SC0000@0xeef..0xf0c); DRAWUNPARAM@0x6ce draws a mark for 1 and 2 only, so 3 has none. 188 scripts read it. Not saved. Values: 1 Male, 2 Female. |
| `0x194495` | character_faiths | med | investigation | CNINIT: on 24 story characters, 1..17, AFINIT's god names GS[0x1bc94 + v − 1] (バリハルト 1 … 神の戒土 17); each agrees with the profile's 信仰 line, profile_lines column 1. No script reads it. Not saved. Names: `god_names`, element 0 naming 0. |
| `0x195435` | character_races | high | investigation | CNINIT: the race, 1..15, AFINIT's names GS[0x1bcf8 + race − 1] (人間 1 … 幻獣 9 … 一般 15). DRAWUNPARAM@0x662 draws its icon; FIELD@0x955c applies a kind-9 skill to a unit whose race equals SKINIT's G[0x1fd63c][skill]. Not saved. Values: 1 Human, 2 Demi-human, 3 Oni, 4 Giant, 5 Spirit, 6 Angel, 7 Demon, 8 Magic beast, 9 Phantom beast, 10 Undead, 11 Spectre, 12 Construct, 13 Divine, 14 Demon god, 15 Common. |
| `0x1963d5` | character_elements | high | investigation | CNINIT: the element, AFINIT's names GS[0x1bc89 + v] (無 0, 地 1, 水 2, 風 3, 火 4). SETUN@0xe03 copies it to the unit's G[0x99480]; DRAWUNPARAM@0x627 draws it; CALCDAMAGE@0x701 uses the attacker's when the skill has none. Not saved. Values: 0 None, 1 Earth, 2 Water, 3 Wind, 4 Fire. |
| `0x197375` | character_link_kinds | med | investigation | CNINIT: on 9 characters, a link to character_linked_characters. With 1, UNITECH@0x1ed copies the linked one's level, FIELD@0xb18f credits it with the kill and GAMESTART@0x803 takes the higher level; with 2 (81 ノエリア（竜化）), a defeat also marks the linked character defeated (DEFEATCH@0x3d1..0x3ed). ORGANIZE, ADDMEDAL, RETREATUN and INIT2@0x34c read it too. Not saved. |
| `0x198315` | character_linked_characters | high | investigation | CNINIT: the character a character_link_kinds entry links to: 1 for ニック 5..7, 17 for 82 and 83, 23 for 84 and 85, 22 for 81, 2351 for 2352. Not saved. |
| `0x1992b5` | character_owners | med | investigation | CNINIT: on 82..85, the character that brings them: 17 ツムギ the shikigami 82 and 83, 23 メザルボ 84 and 85. UNITECH@0x539..0x547 joins such a linked character with its owner when a skill the owner holds (saved G[0xa6f30]) names it in SKINIT's G[0x1fc69c]. Not saved. |
| `0x19a255` | character_large_unit_flags | high | investigation | CNINIT: 1 on 27 big monsters (dragons, greater demons, ガリニスの守護樹, 魔神ウァピュラ): the unit also covers the six hexes around its own (FIELD@0x213a; CHECKSTAY@0x43). FIELD reads it 48 times. Not saved. |
| `0x19b1f5` | character_base_levels | high | investigation | CNINIT: the base level, 2..50. UNITECH@0x39 sets character_levels from it while that is 0; SETUN@0x159 sets the unit's level from it, which a named character's unit replaces with the saved level (SETUN@0x79d); GAMESTART@0x7e7 rejoins a carried-over character only when it is not 0. Not saved. |
| `0x19c195` | character_terrain_aptitudes | med | investigation | CNINIT: six terrain aptitudes 0..2, copied to the unit's G[0x98b52][6] (SETUN@0xd) and clamped (SETUN@0xd96). MVSEEK reads column G[0x35c088][tile] − 1 of the hex: 0 blocks the step, else it costs 3 − aptitude (MVSEEK@0x51d..0x586); FIELD@0x66d1 the same for a defender; DRAWUNPARAM@0x757 draws six icons. The columns are skill_terrain_adaptations', which SETUN adds to the unit's column by column (SETUN@0x88d..0x8ae). Not saved. Columns: 0=sky, 1=ground, 2=water, 3=snow, 4=lava, 5=wasteland. |
| `0x1a1f55` | character_stats | med | investigation | CNINIT: ten stats, copied to the unit's G[0x98c7e][10] and to its cells (SETUN@0x34, @0xe0f..0xee8): 0 and 1 read by MVSEEK and SETROUTE; 2 by SETPASS@0x2b; 3 the HP maximum and start; 4 added to the skill's and held against the defender's current gauge 5 (CALCDAMAGE@0x51e); 5 a second gauge; 6 and 7 the damage stat for a skill of other kinds and of kind 3 (CALCDAMAGE@0x675, @0x691); 8 added to the side's pool cap (SALLYUN@0x2d); 9 taken off the side's pool when the unit acts (FIELD@0x724, @0x20a6). The columns are skill_stat_modifiers', which SKINIT's passives 2311..2401 name (移動 跳躍 探索 … 神力容量 出撃コスト) and SETUN adds to the unit's (SETUN@0x845). Not saved. Columns: 0=move, 1=jump, 2=search, 3=max_hp, 4=hit, 5=max_evasion, 6=attack, 7=magic, 8=divine_power_capacity, 9=sortie_cost. |
| `0x1abb95` | character_slot_kind_counts | med | investigation | CNINIT: on the 27 party characters, the counts of skill slots of kinds 2, 3 and 4 (slot 0 is kind 1); UNITECH@0x29d..0x317 builds the slot kinds G[0x37a52d][9] from them; EQUIP@0xe97. Not saved. |
| `0x1aea75` | character_innate_skills | high | investigation | CNINIT: nine innate skills, SKINIT ids. SETUN@0x92 packs them into the unit's G[0x98e72][10]; at a join UNITECH@0x337 puts them into character_equipped_skills by SKINIT's slot kind G[0x1f499c] (kind 5 fits any), takes the costume from one with G[0x1f787c] > 0 and runs ADDMEDAL on each (UNITECH@0x4a5). Not saved. |
| `0x1b7715` | character_routines | high | investigation | CNINIT: an enemy's battle routine, an RTINIT record 1..66 (ids 200 and up). FIELD@0x36c1 puts it into the unit's G[0x99548] unless the map object gives one (G[0x360518]); MVRTN@0xc3 runs it. Not saved. |
| `0x1b86b5` | character_hex_points | low | investigation | CNINIT: points 1..9 an enemy leaves on its hex when defeated, added to the cell G[0x95ba6][y][x] (FIELD@0xb147..0xb15d). A unit of side s on the hex adds the cell to the side's pool G[0x9a200][s], at most G[0x9a205][s], and empties it (FIELD@0x8485..0x84df, @0x14044..0x140bc). Not saved. |
| `0x1b9655` | character_defeat_medals | med | investigation | CNINIT: a medal, a SKINIT id, that an enemy gives when defeated: FIELD@0xb1a9 adds it to the battle's drop list and later runs GETMEDAL on it (FIELD@0xb8ab..0xb8bc). Not saved. |
| `0x1ba5f5` | character_kill_rewards | med | investigation | CNINIT: four amounts 1..5 an enemy gives its killer, added to the killer's character_board_points within 0..999 (FIELD@0xb1ee..0xb27d); DRAWUNPARAM@0xeb8 draws an enemy's. The four are board points by cell kind, as in character_board_points. Not saved. Columns: 0=attack, 1=magic, 2=hit, 3=evasion. |
| `0x1be475` | character_field_pictures | med | investigation | CNINIT: three pictures, copied to the unit's G[0x99fa2][3] (SETUN@0xe5): column 0 the unit on the map (FIELD@0x4608; SETMAPTEX@0x16b), 1 on element 0x15e (FIELD@0x1339c), 2 read by EQUIP@0x1d2b, SETTOWNTEX@0x181 and STACKMEDAL@0x7c5. Not saved. |
| `0x1c1355` | character_pictures | med | investigation | CNINIT: seven pictures, copied to the unit's G[0x9a038][7] (SETUN@0x10c). Readers: 0 FIELD@0x10f57; 1 EDUCATE@0xf37, ENROLL@0x1bb4, EQUIP, FELLOW, STACKMEDAL; 2 SHOP@0x13f8, FIELD@0x1231c, ORGANIZE@0x1ef9; 3 EQUIP, STACKMEDAL; 4 ENROLL@0x1d7e; 5 DEFEATCH@0x0; 6 FIELD@0x14a74. Not saved. |
| `0x1c80b5` | character_brief_pictures | med | investigation | CNINIT: a picture on 49 of ids 1..85, copied to the unit's G[0x9a196] (SETUN@0x13a); BRIEF@0x6da and SELSTAGE@0x1408 draw it. Not saved. |
| `0x1c9055` | character_training_pictures | med | investigation | CNINIT: a picture of the 27 party characters, copied to the unit's G[0x9a1c8] (SETUN@0x14d); EDUCATE@0xfc5 draws it on element 0x66. Not saved. |
| `0x1c9ff5` | character_battle_voices | med | investigation | CNINIT: battle voice clips by situation, columns 1..20 used, the column in G[0xb3e6c]: FIELD@0x21df plays column 4, RESULT@0x39 7 + G[0x96942]. The voice setting is chosen as on the ADV page (RESULT@0xc4); a costume skill with SKINIT's G[0x1f881c] set mutes it. Not saved. |
| `0x1f10f6` | growth_terrain_aptitude_gains | high | investigation | GRINIT, by level: what each level adds to battle_unit_terrain_aptitudes, 1 to 5, rarely written. For a linked character in the party, SETUN adds the rows from character_base_levels while below the character_levels of its character_linked_characters (SETUN@0x538..0x660); SETUN clears it (SETUN@0x5a3). Not saved. Columns: 0=sky, 1=ground, 2=water, 3=snow, 4=lava, 5=wasteland. |
| `0x1f134e` | growth_stat_gains | high | investigation | GRINIT, by level: what each level adds to battle_unit_stats, 1 to 5; columns 3 and 6 on every level written (SETUN@0x663..0x6a8). Levels 4 to 50 at most. Not saved. Columns: 0=move, 1=jump, 2=search, 3=max_hp, 4=hit, 5=max_evasion, 6=attack, 7=magic, 8=divine_power_capacity, 9=sortie_cost. |
| `0x1f1736` | growth_medals | med | investigation | GRINIT, by level: skills (SKINIT ids, as 51 小さな鈎爪, 542 木の実投げ, 2092 応援) the level teaches; SETUN copies them to character_equipped_skills G[0xa57c0 + 9 x character + k] and calls ADDMEDAL with count 0 (SETUN@0x6ab..0x70d). Not saved itself; the copies are. |
| `0x1f1abc` | skill_book_flags | high | investigation | SKINIT: 1 when the skill has an entry in the skill book (845 records, all but 3901 and 3902). INFOSK lists only these (INFOSK@0xb26, @0xdf6, @0x10a7); for each, INFO loads the book flag G[0xab580 + skill] from the shared profile, all set while G[0x37bfa6] is (INFO@0x16f..@0x195). Not saved. |
| `0x1f2a5c` | skill_book_numbers | high | investigation | SKINIT: the book number within the skill's group, 1..336. INFOSK sorts by 10 × 1000 + number for an enemy skill, else by G[0x37a4e1 + kind] × 1000 + number (INFOSK@0xa9c), and draws it (@0x19c1); EQUIP@0x1225 and SHOP@0x10d2 sort by it. Not saved. |
| `0x1f39fc` | skill_enemy_flags | high | investigation | SKINIT: 1 on an enemy skill (336 records: 3001.., 1523..1525, the race supports, 2901..). INFOSK shows these on tab 15 and the others on tabs 9..14 (INFOSK@0xb42..@0xd86). Not saved. |
| `0x1f499c` | skill_kinds | high | investigation | SKINIT: the kind. 1 the weapons, 2 items and field actions, 3 always-on passives, 4 triggered skills (shields, counters, support), 5 special attacks and magic, 7 the system commands, which CHECKACT lets act at once (CHECKACT@0x5). ATSEEK@0x4c, DRAWSKTIP@0x707 (1, 2 and 5 show a range), INFOSK's tabs and EQUIP test it; UNITECH fills a new character's slots by it (UNITECH@0x384). Not saved. Values: 1 Basic attack, 2 Item or field action, 3 Passive, 4 Triggered, 5 Special attack or magic, 7 System command. |
| `0x1f593c` | skill_subkinds | med | investigation | SKINIT: the subkind. 2 疾風三連撃, 5 貫通 and 奇襲, 7 ＺＯＣ無効, 8 根性, 9 the 援護 supports. CALCDAMAGE rolls no damage for 8 (CALCDAMAGE@0x39) and uses the magic stat for 3 (CALCDAMAGE@0x655, DRAWSKTIP@0x1e8); FIELD finds a unit's support by 9 (FIELD@0x9539); CHECKACT@0xc2. The words for 1, 4, 6, 7 and 8 come from the records' names. Not saved. Values: 1 Basic attack, 2 Technique, 3 Magic, 4 Healing item, 5 Trigger on attack, 6 Shield, 7 Passive trait, 8 Other, 9 Support. |
| `0x1f68dc` | skill_actions | high | investigation | SKINIT: what the skill does to its target. 3 acts on the user's own cell (休息); 4 opens a field object (木箱解錠; ATSEEK@0x545 checks OBINIT's kind G[0x35fbea + obj]); 5 takes an empty cell (a summon or a split, ATSEEK@0x61c); 6 支援突風; 7 転送. 0 is a passive: SETUN adds its stat columns to the unit (SETUN@0x813). CALCDAMAGE heals for 2, 3, 6 and 7 (CALCDAMAGE@0x56). Not saved. Values: 1 Attack, 2 Heal, 3 Own cell, 4 Open an object, 5 Empty cell, 6 Support, 7 Transfer. |
| `0x1f787c` | skill_forms | med | investigation | SKINIT: the form the skill gives its holder: 1 on 幻蟹貝の真珠 (121), 2 on its two later pearls, 14 on the nine 裸鎧 records. SETUN makes a party unit's first equipped skill with a form its form skill G[0x99f70 + unit] (SETUN@0xa96); EQUIP@0x16a0 and STACKMEDAL@0x627 keep the character's in G[0xa6ecc + char]; FELLOW@0xdf3 compares it with G[0xfb615 + 20 × char + k]. Not saved. |
| `0x1f881c` | skill_form_silent_flags | med | investigation | SKINIT: 1 on 121 only. A unit whose form skill has it plays none of its character's voices G[0x1c9ff5 + 40 × char + k]: FIELD (eight places), DEFEATCH@0xb8, ENROLL@0xf48 and RESULT@0xa8 test it before each play-voice. Not saved. |
| `0x1f97bc` | skill_exclusive_characters | high | investigation | SKINIT: the one character who may hold the skill (258 records, characters 1..85). EQUIP refuses it to another (EQUIP@0x134d); ORGANIZE@0x1511 compares it with G[0x198315 + char]; SHOP@0x118a; SKACT@0xab and RTN_M038@0x7d test it for character 13. Not saved. |
| `0x1fa75c` | skill_unique_flags | high | investigation | SKINIT: 1 when a character holds at most one: ADDMEDAL caps the stock G[0xa21e7 + skill] at 1, else at 99 (ADDMEDAL@0x16). Not saved. |
| `0x1fb6fc` | skill_rarities | high | investigation | SKINIT: the rarity, one to three stars. INFOSK@0x1c1b and EQUIP@0x2614 draw the stars; GETMEDAL@0x4ae plays another effect from 2; EQUIP and SHOP sort by it in mode 3. Not saved. |
| `0x1fc69c` | skill_characters | high | investigation | SKINIT: a character the skill names (38 records): the partner of a support (1911..1952, characters 1..45), the summoned character (2201..2203 ニック 5..7, 2211 and 2212 characters 82 and 83, 2221 and 2222 characters 84 and 85), 竜化 2651 character 81 and 竜化解除 2652 character 22. Obtaining it makes the character join when its character_link_kinds is set (ADDMEDAL@0xd6), the first time at the higher of its base level and its linked character's level; EQUIP@0x1378 and SHOP@0x11b5 refuse the skill to that character; FIELD matches it for support (FIELD@0x9547). Not saved. |
| `0x1fd63c` | skill_races | high | investigation | SKINIT: the race a race support stands by, an AFINIT race (1981..1996: 人間援護 1 … 一般 15). FIELD compares it with the ally's race G[0x195435 + char] (FIELD@0x9555). Not saved. Names: `race_names`, element 0 naming 0. |
| `0x1fe5dc` | skill_terrain_elements | high | investigation | SKINIT: the element the unit's cell must have, 1..4 (1462..1465, 2033..2036). CHECKACT refuses the skill elsewhere, by LAINIT's G[0x35c0ec + terrain] of the cell G[0x9504e + 22y + x] (CHECKACT@0x68); FIELD's regeneration checks it the same way (FIELD@0x38c7). Not saved. Names: `element_names`, element 0 naming 0. |
| `0x1ff57c` | skill_costs | high | investigation | SKINIT: the equip cost, 1..20. EQUIP sums a character's nine slots into G[0x37a548] (EQUIP@0xf2a) and refuses a total above its level G[0xa6cd8 + char] (EQUIP@0x1401); SHOP, DRAWEQUIP and DRAWUNPARAM draw it. Not saved. |
| `0x20051c` | skill_uses_per_battle | high | investigation | SKINIT: the uses a battle, 1..9 (for a shield, its blocks). DRAWSKTIP shows it less the uses made G[0x37a4c4] (DRAWSKTIP@0x5ba); SKACT@0xb9, RTN_M038@0x8b and FIELD@0x4988, @0x957f compare it with the unit's count G[0x99066 + 10 × unit + slot]. Not saved. |
| `0x2014bc` | skill_divine_power_costs | high | investigation | SKINIT: the divine power (神力) cost, 1..30. CHECKACT takes the unit's reduction G[0xb001c + unit] from it and checks the side's pool G[0x9a200 + G[0x9a1fa]] (CHECKACT@0x36); FIELD@0x85f9, @0x116fb the same; DRAWSKTIP@0x46d and GETMEDAL@0x78d draw it. Not saved. |
| `0x20245c` | skill_min_ranges | high | investigation | SKINIT: the minimum range, 1..3 (ATSEEK@0x61; DRAWSKTIP@0x818). Not saved. |
| `0x2033fc` | skill_max_ranges | high | investigation | SKINIT: the maximum range, 1..8 (ATSEEK@0x145, @0x9a3; DRAWSKTIP@0x843). Not saved. |
| `0x20439c` | skill_reach_up | high | investigation | SKINIT: how far above the user a target may stand, 2..9. ATSEEK keeps a target when -down <= its height - the user's G[0x95416] <= up (ATSEEK@0xc24..@0xc40); FIELD@0x6c46, RTN_M031@0x21d and DRAWSKTIP@0x8cb read it too. Not saved. |
| `0x20533c` | skill_reach_down | high | investigation | SKINIT: how far below the user a target may stand, 2..9: the down of skill_reach_up's test (ATSEEK@0xc24..@0xc40). Not saved. |
| `0x2062dc` | skill_moving_melee_flags | high | investigation | SKINIT: 1 on a moving melee attack (移動近接攻撃): ATSEEK works out the cells the unit can move to first (ATSEEK@0x51f); DRAWSKTIP@0x77d draws its mark. Not saved. |
| `0x20727c` | skill_knockback_flags | high | investigation | SKINIT: 1 when the attack pushes its targets back (塵旋風, 薙ぎ払い, 津波): after the attack FIELD moves each hit unit one cell away from the attacker (FIELD@0x12417..@0x124a9, @0x143ff), unless its kind G[0x19a255] resists, it holds 2081 不動, or the cell is higher, occupied, blocked by an object or a terrain it has no adaptation for. Not saved. |
| `0x20821c` | skill_area_kinds | med | investigation | SKINIT: the area kind, 1..6. 1 and 2 are bursts of that radius: BOMBSEEK marks the target cell and one or two rings of its neighbours (BOMBSEEK@0x55..@0x382), and ATSEEK widens the range by the radius on both sides (ATSEEK@0x9f..@0xea). 3..6 are other shapes BOMBSEEK works out (not read in detail). DRAWSKTIP@0x746 marks it; an attack that is neither an area nor melee takes the terrain's hit modifiers (CALCDAMAGE@0x56a..@0x602). Not saved. |
| `0x2091bc` | skill_area_modes | low | investigation | SKINIT: how an area marks its neighbour cells, 1..4 (BOMBSEEK only): 1 marks a cell 1, 3 and 4 mark it 2 plus a direction that turns with the facing G[0x95047], 2 marks it 2 (BOMBSEEK@0x109..@0x1ba). What the marks do is not read. Not saved. |
| `0x20a15c` | skill_elements | high | investigation | SKINIT: the attack element, 1..4 (地 水 風 火). CALCDAMAGE uses it, or the unit's element G[0x99480 + unit] where it is 0, as the row of element_affinities (CALCDAMAGE@0x6e4). Not saved. Names: `element_names`, element 0 naming 0. |
| `0x20b0fc` | skill_zoc_patterns | high | investigation | SKINIT: the ZOC pattern the skill gives its holder, an AFINIT pattern 1..11 (ディー＝フラシュエット 1 『周囲』, 幻蟹貝の強化真珠 6 『防衛』). SETUN sets the unit's G[0x994b2 + unit] from it (SETUN@0x8fc); INFOUN reads it. Not saved. |
| `0x20c09c` | skill_terrain_adaptations | high | investigation | SKINIT: adds to the unit's terrain adaptations G[0x98b52 + 6 × unit + k], clamped to 0..2 (SETUN@0x88d, @0xd8f). The passives 2301..2306 name the columns: 空 地上 水 雪 溶岩 荒地 (飛行能力 [2, 0, 2, 0, 0, 1]; 気だるい -1 on five). Not saved. Columns: 0=sky, 1=ground, 2=water, 3=snow, 4=lava, 5=wasteland. |
| `0x211e5c` | skill_stat_modifiers | high | investigation | SKINIT: the stat modifiers, -99..100; the passives 2311..2401 name the columns (移動 跳躍 探索 … 神力容量 出撃コスト). SETUN adds a passive's to the unit (SETUN@0x845). On an attack, column 4 adds to the hit (CALCDAMAGE@0x529) and columns 6 and 7 to the damage (CALCDAMAGE@0x66a, @0x686; DRAWSKTIP). バックラー's column 5 is -99. Not saved. Columns: 0=move, 1=jump, 2=search, 3=max_hp, 4=hit, 5=max_evasion, 6=attack, 7=magic, 8=divine_power_capacity, 9=sortie_cost. |
| `0x21ba9c` | skill_shield_open_sides | med | investigation | SKINIT: the sides a shield leaves open, bit 0 front, bit 1 side, bit 2 back (6 on 13 shields, guarding the front; 3 on 漆黒の傘 and 漆黒の鉄傘). The shield blocks when the attack's side G[0x3783c4] has its bit clear: the hit is result 3 and the damage less skill_shield_reductions (CALCDAMAGE@0x820..@0x854). Declared in the leader: 15 records. Not saved. |
| `0x21ca3c` | skill_heal_amounts | high | investigation | SKINIT: the heal amount, 5..999. CALCDAMAGE negates it, and for magic also takes away the user's magic G[0x99354] (CALCDAMAGE@0xaf). Not saved. |
| `0x21d9dc` | skill_shield_reductions | high | investigation | SKINIT: a shield's damage reduction, 3..999 (バックラー 3). SETUN makes the first equipped skill with it the unit's shield G[0x993b8 + unit] (SETUN@0x8c6); CALCDAMAGE@0x854 takes it from a blocked hit. Not saved. |
| `0x21e97c` | skill_hp_regen | high | investigation | SKINIT: HP regained each turn, 10 or 50 (ＨＰ再生 10). FIELD sums it over the unit's skills whose element condition holds (FIELD@0x38f8). Not saved. |
| `0x21f91c` | skill_evasion_regen | high | investigation | SKINIT: evasion regained each turn (集中 10, 極集中 20; FIELD@0x390b). Not saved. |
| `0x2208bc` | skill_voice_kinds | med | investigation | SKINIT: the kind of voice the user says, 1..9: FIELD plays the character's voice G[0x1c9ff5 + 40 × char + 11 + kind] (FIELD@0x139c7, @0x13ad7). Not saved. |
| `0x22185c` | skill_animations | med | investigation | SKINIT: the battle animation, a BTANINIT2 id 1..1523. FIELD puts it in G[0x2e4c10] (FIELD@0x1258d), which indexes BTANINIT2's nine-cell rows G[0x2e4c13] and G[0x2e9263] (FIELD@0x12685, @0x12702). Not saved. |
| `0x2227fc` | skill_icons | high | investigation | SKINIT: the icon, SK####.AGF (the appends' from A1 and A2). INFOSK, EQUIP, SHOP, DRAWSKTIP and FIELD draw it. Not saved. |
| `0x22379c` | skill_weapon_models | med | investigation | SKINIT: the weapon's 3D model, WP####.X (56 records); EDUCATE and ENROLL show it. Not saved. |
| `0x22473c` | skill_weapon_textures | med | investigation | SKINIT: the weapon model's texture, AR####.AGF, beside skill_weapon_models (EDUCATE, ENROLL). Not saved. |
| `0x2256dc` | skill_cutin_pictures | high | investigation | SKINIT: the two cut-in pictures, CI####.AGF (FIELD@0x145c7, @0x146b2, @0x1498c). A unit's form skill's cut-in comes before the skill's own (FIELD@0x145d9). Not saved. |
| `0x22761c` | skill_cutin_x | high | investigation | SKINIT: the cut-in's x, 360..1030 (set-gfx-geom3, FIELD@0x149be). Not saved. |
| `0x2285bc` | skill_cutin_y | high | investigation | SKINIT: the cut-in's y, 137..410 (FIELD@0x149be). Not saved. |
| `0x22955c` | skill_cutin_voices | high | investigation | SKINIT: the cut-in's voice, an OGG (play-voice, FIELD@0x146a4). Not saved. |
| `0x22a4fc` | skill_form_cp_pictures | med | investigation | SKINIT: a form's CP pictures, CP####AA..AC.AGF (12 records). SETUN copies them to the unit's G[0x99fa2 + 3 × unit] in place of the character's G[0x1be475] (SETUN@0xb2d); SETMAPTEX sets column 0 as a texture (SETMAPTEX@0x16b): the map picture, by the script's name. Not saved. |
| `0x22d3dc` | skill_form_cb_pictures | med | investigation | SKINIT: a form's CB pictures, CB####AA..AG.AGF, copied to the unit's G[0x9a038 + 7 × unit] in place of the character's G[0x1c1355] (SETUN@0xb2d..@0xbe7); ORGANIZE, DEFEATCH and FIELD draw them. Not saved. |
| `0x23413c` | skill_form_cf_pictures | med | investigation | SKINIT: a form's CF picture, copied to the unit's G[0x9a196 + unit] in place of the character's G[0x1c80b5] (SETUN@0xb2d..@0xbe7). Not saved. |
| `0x2350dc` | skill_form_cs_pictures | med | investigation | SKINIT: a form's CS picture, copied to the unit's G[0x9a1c8 + unit] in place of the character's G[0x1c9055] (SETUN@0xbe7). Not saved. |
| `0x23607c` | character_board_characters | high | investigation | CCINIT: the character whose board cells ERINIT loads, put in G[0x239b14] (SETUN@0x246, UNITECH@0x89, ENROLL@0x1316); on every record the row's own character. A character has boards when its board 1 has one: SETUN@0x173, RESULT@0xbf2 and UNITECH@0x45 test G[0x23607c + 30 × char + 1]. Not saved. |
| `0x236c34` | character_board_boards | high | investigation | CCINIT: the board ERINIT loads, 1..12, put in G[0x239b15] (SETUN@0x256, UNITECH@0x99, ENROLL@0x1326); on every record the record's own board. Not saved. |
| `0x2377ec` | character_board_hp_gains | high | investigation | CCINIT: the max HP each completed row or column of the board adds, 2..7. SETUN adds it to the unit's stat 3 (SETUN@0x49b..@0x4bc); ENROLL shows it as ＬＶＵＰ（ＨＰ＋n）(ENROLL@0x2466). Not saved. |
| `0x2383a4` | character_board_diagonal_skills | high | investigation | CCINIT: the skills the board's two diagonals give, G[0x2383a4 + 60 × char + 2 × board + d]; diagonal 0 is the mask G[0x37a4df] (cells 4, 8, 12, 16, 20), diagonal 1 G[0x37a4e0] (cells 0, 6, 12, 18, 24). When a diagonal is completed, ENROLL gives its skill through GETMEDAL (ENROLL@0x1016..@0x107b) and draws the names (ENROLL@0x2447). Not saved: the stock and flags of the skill it gives are (skill_stocks). Columns: 0=from_top_right, 1=from_top_left. |
| `0x239b16` | board_grid_cell_kinds | high | investigation | ERINIT: the board's 5 x 5 cells, 5 x row + column, by kind: 0 no cell, 1 attack, 2 magic, 3 hit, 4 evasion. SETUN adds an open cell to stat 6, 7, 4 or 5 (SETUN@0x354..0x42e); ENROLL spends a point of the kind to open it (ENROLL@0xa20..0xa53). Written by copy-inline-int-array in each of 324 branches; cleared by the walkers (SETUN@0x266, UNITECH@0xa9, ENROLL@0x1336). Not saved. Values: 0 None, 1 Attack, 2 Magic, 3 Hit, 4 Evasion. |
| `0x239b2f` | board_grid_cell_locks | high | investigation | ERINIT: each cell's lock, 0 none or 1 to 3, one of the board's three locks; ENROLL refuses a locked cell while G[0xa31a5 + 5 x board + lock - 1] & 3 is 1 (ENROLL@0x9b7..0xa1f). No board has a negative lock. Not saved. |
| `0x239b49` | board_pictures | high | investigation | BOINIT: the board's picture, BK001.AGF..BK011.AGF, board 12 the first append's (ENROLL@0x1c54). The scripts walk boards 1..29 and skip those without one (SETUN@0x231, UNITECH@0x74, DEAL@0xbb); DEAL lists those whose saved G[0xa3187 + board] is 1 into G[0x37b553]. Not saved. |
| `0x239b67` | board_lock_quests | high | investigation | BOINIT: the QUINIT quest that opens each of the board's three locks (boards 1..8). ENROLL marks lock k known, bit 0 of the saved G[0xa31a5 + 5 × board + k], and open, bit 1, once the quest's saved G[0xa323e + quest] has bit 2; a lock with no quest opens at once (ENROLL@0x165a..@0x16f3). A locked cell is refused while its lock is known but not open (ENROLL@0x9b7..@0xa1f). SELSTAGE@0xa60 and ALLMAP@0x232a find the quest's zone through G[0x2f3d24 + quest]. Not saved. Columns: 0=lock_1, 1=lock_2, 2=lock_3. |
| `0x239bc1` | board_training_cap_gains | high | investigation | BOINIT: what a completed board adds to the caps on the three training values G[0xa6da0 + 3 × char + k]: (10, 2, 2), boards 9..11 (20, 4, 4). Id 0 holds the starting caps (30, 10, 10), which SETUN copies into G[0x37a50b..d] (SETUN@0x208) before adding a complete board's (SETUN@0x50f). EDUCATE stops value k at G[0x37a508 + k] × G[0x37a50b + k] (EDUCATE@0x83b). Not saved. Columns: 0=hp, 1=attack, 2=magic. |
| `0x239c1e` | routine_step_kinds | high | investigation | RTINIT: each step's rule; rule n runs RTN_M0nn (MVRTN sets locals 7 + n to the scripts 0x4955..0x497a at MVRTN@0x0..0xb9 and runs local 7 + rule at MVRTN@0x2b6). 0 ends the routine. The table's leader. Not saved. |
| `0x245f6e` | routine_step_chances | high | investigation | RTINIT: the percent chance the step runs, against random-modulo 100 (MVRTN@0x291..0x2a8). Not saved. |
| `0x2522be` | routine_step_first_args | med | investigation | RTINIT: the rule's first argument, 1..80. In RTN_M011 the least the side's pool battle_side_pools must hold, checked while the difficulty G[0x4f40] is below 2 (RTN_M011@0x0..0x43); other rules read it their own way. Not saved. |
| `0x25e60e` | routine_step_second_args | med | investigation | RTINIT: the rule's second argument. For RTN_M011..M013 an HP percent, 0 for any hurt unit (RTN_M011@0x1c9..0x216); for RTN_M021..M025, M031..M035 and M041 the SKINIT action the step must use, 0 for any (RTN_M021@0x4a..0xa2). Not saved. |
| `0x26a95e` | routine_step_third_args | med | investigation | RTINIT: the rule's third argument. In RTN_M024, M031, M032 and M061 the side the target must be on, -1 for any (RTN_M031@0x16d..0x17b); in RTN_M022, M023, M025, M026 and M036 a mode 0..2. Not saved. |
| `0x276cae` | routine_step_fourth_args | med | investigation | RTINIT: the rule's fourth argument. In RTN_M026, M033 and M036 the target's side, -1 for any (RTN_M026@0x252..0x259); in RTN_M024, M032 and M061 the value the target's CNINIT G[0x18a854 + character] must have (RTN_M024@0x1d7..0x1de); in RTN_M051 a cell's x, into G[0x37685f]. Not saved. |
| `0x282ffe` | routine_step_fifth_args | med | investigation | RTINIT: the rule's fifth argument, read only by RTN_M051: the cell's y, into G[0x376860], with the fourth argument as x. Not saved. |
| `0x28f34e` | routine_step_limits | high | investigation | RTINIT: how many times the step may run; MVRTN skips it once the unit's battle_unit_routine_step_counts has reached it, and 0 means no limit (MVRTN@0x248..0x285). Not saved. |
| `0x29b69e` | routine_step_required_flags | high | investigation | RTINIT: up to three story flags a step needs, three cells a step (cell 150 x routine + 3 x step + k); each nonzero flag must be 1 in G[0xee6 + flag - 1] (MVRTN@0x163..0x1cb). Not saved. |
| `0x2c008e` | routine_step_forbidding_flags | high | investigation | RTINIT: up to three story flags that skip the step while one is 1 in G[0xee6 + flag - 1], three cells a step (MVRTN@0x1dd..0x245). Not saved. |
| `0x2e4a7e` | zoc_pattern_pictures | high | investigation | AFINIT: each ZOC pattern's three pictures, ZO###A..C.AGF, patterns 1..11; DRAWUNPARAM@0x4e3, @0x4fc draw them. Not saved. |
| `0x2e4baa` | element_affinities | high | investigation | AFINIT: the damage percent by attack element (row) and defence element (column), rows 1..4 (AFINIT@0x195..@0x1a4): 120 for 地 on 水, 水 on 風, 風 on 火 and 火 on 地, 100 for the other elements, 0 for 無. CALCDAMAGE reads the row of the skill's or attacker's element at the defender's G[0x99480 + unit] (CALCDAMAGE@0x719); a 0 counts as 100, as does every cell while G[0x379b47] is set, and a defender on a cell of its own element takes 20 less (@0x754..@0x780). Not saved. Column names: `element_names`, element 0 naming column 0. |
| `0x2e4c13` | battle_animation_effects | high | investigation | BTANINIT2: the BTANINIT effect each of the animation's nine slots plays, 0 for none; FIELD loads it into battle_effect_in_play (FIELD@0x12668..0x12697). Not saved. |
| `0x2e9263` | battle_animation_effect_starts | high | investigation | BTANINIT2: when each slot's effect starts, in ms (slot 0 at once): the delay of the slot's animation (FIELD@0x128b5) and, with the effect's length, its end (FIELD@0x12702..0x12729). Not saved. |
| `0x2ed8b3` | battle_animation_depth_flags | med | investigation | BTANINIT2: never written. For slots 0 and 1, a nonzero cell would draw the effect at the map cell's depth, element 0x226 + G[0x3762b1 + 22y + x] + slot, not at 0x2e630 + slot (FIELD@0x12786..0x127ca). Not saved. |
| `0x2ee853` | battle_animation_lengths | high | investigation | BTANINIT2: the animation's length in ms; the animation lasts until its slots have ended and at least the length + 500, and the length counts as 0 while G[0x4f55] bit 1 is set (FIELD@0x13536..0x13557). Not saved. |
| `0x2ef023` | battle_animation_attack_frame_times | high | investigation | BTANINIT2: when the attacker's sprite switches to its first and second attack frames, in ms (texture 0x15e, a third of its width a column, the row by direction; FIELD@0x141b4..0x142d3). The table's leader. Not saved. |
| `0x2effc3` | battle_effect_pictures | high | investigation | BTANINIT: the slot's picture, an AMnnnA/B/C.AGF sheet, loaded as texture 0x84 + slot; 0 leaves the slot empty (FIELD@0x1274e..0x12771). Not saved. |
| `0x2effcc` | battle_effect_kinds | low | investigation | BTANINIT: 2 on every effect; no script reads it (FIELD@0x125f9 only clears it). Not saved. |
| `0x2effde` | battle_effect_widths | high | investigation | BTANINIT: the frame's width, 20..680, drawn centred on the point (FIELD@0x12868..0x12899). Not saved. |
| `0x2effe7` | battle_effect_heights | high | investigation | BTANINIT: the frame's height, 32..400, drawn up from the point (FIELD@0x12868..0x12899). Not saved. |
| `0x2efff0` | battle_effect_sheet_columns | high | investigation | BTANINIT: the sheet's columns, 1..10 (FIELD@0x128d5). Not saved. |
| `0x2efff9` | battle_effect_sheet_rows | med | investigation | BTANINIT: the sheet's rows, 1..11; no script reads it. Not saved. |
| `0x2f0002` | battle_effect_frame_counts | high | investigation | BTANINIT: the frame count, 5..48 (FIELD@0x128ce). Not saved. |
| `0x2f000b` | battle_effect_lengths | high | investigation | BTANINIT: the effect's length in ms, 165..1650 (FIELD@0x128c7, @0x126f4). Not saved. |
| `0x2f0014` | battle_effect_x_offsets | high | investigation | BTANINIT: an x offset, -520..520 (FIELD@0x1283f..0x1284d). Not saved. |
| `0x2f001d` | battle_effect_y_offsets | high | investigation | BTANINIT: a y offset, -100..765 (FIELD@0x1283f..0x1284d). Not saved. |
| `0x2f0026` | battle_effect_scale_changes | high | investigation | BTANINIT: a change of scale; the slot is drawn at 100 + the value percent on both axes (FIELD@0x127e5..0x1282b). Not saved. |
| `0x2f002f` | battle_effect_mirrored_flags | high | investigation | BTANINIT: 1 mirrors the slot, its x scale negated (FIELD@0x1280b..0x12819); the blocks of directions 3..5 set it. Not saved. |
| `0x2f0038` | battle_effect_sounds | high | investigation | BTANINIT: a sound effect, BTSEnnn.WAV (FIELD@0x13318). Not saved. |
| `0x2f0041` | battle_effect_sound_delays | high | investigation | BTANINIT: the sound's delay in ms after the slot starts, 50..700 (FIELD@0x13324..0x1333d). Not saved. |
| `0x2f004a` | world_map_zones | high | investigation | AMINIT: the world map, 18 rows of 32 cells, each a ZOINIT zone id or 0 (444 zones, each once, 1..736). Zones 1..52 take a 2 × 2 block from its top left cell; from 101 a zone is 101 + 20 × column + row. ALLMAP walks it (ALLMAP@0x14c9..@0x1617, @0x1e87), skipping zones whose saved G[0x5f01 + zone] lacks bit 0, and keeps each zone's column and row in G[0x37252f + zone] and G[0x372917 + zone]. Not saved. |
| `0x2f028b` | world_place_kinds | high | investigation | ZOINIT: 1 a zone (ids 1..31, 40..42 from the first append and 51 from the second), 2 a hex of a zone (ids 121..731). SETWORLDTEX@0xa2 loads the pictures of kind 1; ALLMAP label_1622 (ALLMAP@0x1622..0x1747) opens a zone with a picture, or a hex whose zone is open. Not saved. |
| `0x2f0673` | world_place_zones | high | investigation | ZOINIT: a hex's zone, a ZOINIT id 1..42. SELSTAGE@0x612 and @0xa7c list the hexes of the current zone G[0x5f00]; ALLMAP@0x13c3 marks the hex's zone from its quest. Not saved. |
| `0x2f0e43` | world_place_required_flags | high | investigation | ZOINIT: story flags (G[0xee6 + flag - 1]) that must all be set before the place opens; zones 2..42 write column 0 (flags 8103..8135). ALLMAP label_1622. Not saved. |
| `0x2f19fb` | world_place_forbidding_flags | med | investigation | ZOINIT: story flags of which none may be set for the place to open (ALLMAP@0x16fe). No record writes it. Not saved. |
| `0x2f299b` | world_place_pictures | high | investigation | ZOINIT: a zone's world map picture (ZI001.AGF …), loaded on texture 0x12c + id by SETWORLDTEX@0xa2..0xcc; ALLMAP opens a zone only when it has one. Not saved. |
| `0x2f2d83` | world_place_name_pictures | high | investigation | ZOINIT: a zone's name picture (ZN001.AGF …): SETTOWNTEX@0x9c (zone 1 on texture 0x52), BRIEF@0x506 (texture 0x2d), SELSTAGE@0x8a4 (texture 0x67). Not saved. |
| `0x2f3554` | quest_exists | med | investigation | QUINIT: 1 on every quest, written last in each record; INFO@0x1d6 reads it. Not saved. |
| `0x2f393c` | quest_sort_keys | high | investigation | QUINIT: the list order, 10..6270; AIM@0x16b, INFOQU@0x7b2 and RESULT@0x4c8 sort by it. Not saved. |
| `0x2f3d24` | quest_hexes | high | investigation | QUINIT: the hex the quest is posted on, a ZOINIT id 121..731. ALLMAP@0x1333 builds world_place_quests from it; CHECKCONTRACT@0x80 opens a quest only on an open hex; SELSTAGE@0xa70. Not saved. |
| `0x2f410c` | quest_stages | high | investigation | QUINIT: the stage (STINIT id 11..512) the quest is done in. CHECKCONTRACT@0xa9 opens it only when stage_states & 3 is 3; FIELD@0x281b counts progress only in it; RESULT@0x508 and ALLMAP@0x12d8 count a stage's quests by it. Not saved. |
| `0x2f44f4` | quest_required_flags | high | investigation | QUINIT: story flags that must all be set before the quest opens (CHECKCONTRACT@0xef..0x128); 33 quests write column 0. Not saved. |
| `0x2f50ac` | quest_forbidding_flags | med | investigation | QUINIT: story flags of which none may be set for the quest to open (CHECKCONTRACT@0x149..0x182). No record writes it. Not saved. |
| `0x2f5c64` | quest_kinds | med | investigation | QUINIT: how the quest is achieved. 1 clear its stage (CHECKCONTRACT@0x19f..0x1d6); otherwise quest_progress must reach quest_counts (CHECKCONTRACT@0x1d9): 2 defeat a unit (FIELD@0xb317), 3 obtain a skill (GETMEDAL@0xc8d), 4 deal with an object kind (FIELD@0x8c93, @0xc51a), 6 defeat every enemy (FIELD@0x283e), 7 a count of G[0xa6d3c] (FIELD@0xb3bc); 5 has no counter and is achieved by quest_achieve_flags alone. Not saved. Values: 1 clear the stage, 2 defeat a unit, 3 obtain a skill, 4 deal with an object kind, 5 story flags, 6 defeat every enemy, 7 a counted kind. |
| `0x2f604c` | quest_targets | med | investigation | QUINIT: what the kind counts. Kind 2: a unit's id, matched with FIELD's local 0xc02 (FIELD@0xb32c), likely a CNINIT character; kind 3: a SKINIT id (2512 is 伐採), matched with the skill GETMEDAL gives (GETMEDAL@0xca2); kind 4: an OBINIT kind (12 財宝, 301 木の宝箱), matched with FIELD's local 0xbfe (FIELD@0x8ca8, @0xc52f); kind 7: 1..3, matched with FIELD's local 0xc01 (FIELD@0xb3d1); kind 6: 0. Not saved. |
| `0x2f6434` | quest_counts | high | investigation | QUINIT: how many the quest needs, 1..30; achieved when quest_progress reaches it (CHECKCONTRACT@0x1e0). AIM, RESULT, SELSTAGE and ALLMAP@0x29d3 show it. Not saved. |
| `0x2f681c` | quest_achieve_flags | high | investigation | QUINIT: story flags that must all be set for the quest to be achieved, after its kind's test (CHECKCONTRACT@0x213..0x24c); 89 quests write column 0 (flags 8204..8305), all of them of kind 5. Not saved. |
| `0x2f73d4` | quest_reward_skills | high | investigation | QUINIT: the reward, a SKINIT id 901..2724 (薙ぎ払い …). ALLMAP@0x1015..0x102d hands it to GETMEDAL in G[0x1f1aba], which shows the skill's name GS[0x18da9][id] (GETMEDAL@0x285); INFOQU@0xbaa, SELSTAGE@0x18cf. Not saved. |
| `0x2f77bc` | quest_reward_counts | high | investigation | QUINIT: how many of the reward, 1 on every quest; ALLMAP@0x1021 hands it to GETMEDAL in G[0x1f1abb], which adds it to a kind-3 quest's progress (GETMEDAL@0xcc5). Not saved. |
| `0x2f7ba5` | town_site_kinds | med | investigation | SIINIT: 1 for sites 2..12, 2 for site 1 (終の御祠を出る), 3 for sites 21 and 22. No script reads it. Not saved. |
| `0x2f7bc3` | town_site_pictures | high | investigation | SIINIT: the site's picture (TN001.AGF … TN012.AGF), loaded on texture 0x12c + site by SETTOWNTEX@0xfc. Not saved. |
| `0x2f7be1` | town_site_xs | high | investigation | SIINIT: the site's x on the town screen, 220..950 (TOWN@0x9ad, label_99a). Not saved. |
| `0x2f7bff` | town_site_ys | high | investigation | SIINIT: the site's y on the town screen, 200..585 (TOWN@0x9c0). Not saved. |
| `0x2f7c1e` | shop_background_picture | high | investigation | SHINIT: the shop's background, 0xa15 (BG0008AA.AGF) for both shops, shown as texture 0x4a (SHOP@0x1386). Cleared by SHINIT@0x668. Not saved. |
| `0x2f7c1f` | shop_keeper_picture | high | investigation | SHINIT: the keeper's picture, 0x5a1 (CS0053AAA.AGF) or 0x4b54 (CS0027AAG.AGF), shown as texture 0x49 (SHOP@0x1371). Not saved. |
| `0x2f7c20` | shop_keeper_character | med | investigation | SHINIT: the keeper, 53 or 27 (SHINIT@0x17, @0x3ec); SHOP reads it (SHOP@0x12c3, @0x181f). Not saved. |
| `0x2f7c21` | shop_keeper_voices | high | investigation | SHINIT: the keeper's three voices, resource ids (GAI0090..0092.OGG, COR0345..0347.OGG): 0 on opening (SHOP@0x14e), 1 on a trade (SHOP@0x11fc), 2 on leaving (SHOP@0x2d65). Not saved. |
| `0x2f7c24` | shop_offer_flags | high | investigation | SHINIT, by item (SKINIT id): 1 when the shop offers it; 59 items for shop 1 (1501..2724), 39 for shop 2 (1721..2512). SHOP clears it when no stock is left (SHOP@0xb7d). Cleared by SHINIT@0x69a. Not saved. |
| `0x2f8bc4` | shop_offer_prices | high | investigation | SHINIT, by item: the value the player must present for one, 2 to 40 (SHOP@0x8f1); a trade needs the presented items' values G[0x1ff57c + item] to reach it (SHOP@0x78c..0x7b6). Not saved. |
| `0x2f9b64` | shop_offer_stock | high | investigation | SHINIT, by item: column 0 the base stock and column k what world place k adds once world_place_states G[0x5f01 + k] & 4; SHOP sums them and takes away the count already traded, G[0xa3a0e + item] (SHOP@0xac3..0xb84). Columns 0 to 50 written, 0 to 30 nonzero. Not saved. |
| `0x35b5e4` | battle_map_width | high | investigation | MPINIT: the map's columns, 5 to 20 (MPINIT@0xe). FIELD copies it to the saved G[0x95045] (FIELD@0x209..0x304), BRIEF too (BRIEF@0x7c). Not saved itself. |
| `0x35b5e5` | battle_map_height | high | investigation | MPINIT: the map's rows, 5 to 20 (MPINIT@0x13); copied to the saved G[0x95046] (FIELD@0x209..0x304, BRIEF@0x81). Not saved itself. |
| `0x35b5e6` | battle_map_lands | high | investigation | MPINIT, by cell 22 x row + column (rows and columns 1 to the map's size): the land, a LAINIT id 1 to 91 (1 断崖, 22 平地), 0 no cell. Copied to the saved G[0x9504e] (FIELD@0x209..0x304, BRIEF@0x8d); RESETLAND restores from it (RESETLAND@0x3b..0xe4). Cleared by the walkers (FIELD@0x15857, BRIEF@0xcc7). Not saved itself. |
| `0x35b7ca` | battle_map_tile_textures | high | investigation | MPINIT, by cell: the tile, texture 400 to 417 (0x190 + k of battle_map_tile_pictures), 0 no cell. Copied to the saved G[0x95232], which STATUS draws (STATUS@0x51a). Not cleared by the walkers. Not saved itself. |
| `0x35b9ae` | battle_map_heights | high | investigation | MPINIT, by cell: the height, 0 to 9. Copied to the saved G[0x95416], which MVSEEK compares with a battler's climb G[0x9941c + battler] (MVSEEK@0x41c..0x453); CALCDAMAGE reads it (CALCDAMAGE@0x5c1..0x602). Not saved itself. |
| `0x35bb92` | battle_map_object_kinds | high | investigation | MPINIT, by cell: the object, an OBINIT kind 1 to 916 (2 スタート地点②, 11 神力石, 401 木), 0 none; 183 kinds used. Copied to the saved G[0x955fa] (FIELD@0x209..0x304); SETOBJ places them (SETOBJ@0x0..0x104); kinds 1 to 5 are where deployment slots start (FIELD@0x456..0x5ca). Not saved itself. |
| `0x35bd76` | battle_map_object_arguments | med | investigation | MPINIT, by cell: the object's number, 0 to 2724. A start point's number, which deployment_start_numbers names (FIELD@0x5d1..0x5e3); for 神力石 0 to 5, copied to the saved G[0x95ba6] (FIELD@0x503..0x527); for 財宝 and 木の宝箱 an id such as 903 or 1502, likely an item (no consumer read). Copied to the saved G[0x957de]. Not saved itself. |
| `0x35bf5a` | battle_map_tile_pictures | high | investigation | MPINIT: the map's tile pictures, k = 0 to 17 (LA002_07.AGF), one to 18 a map; SETMAPTEX loads picture k as texture 0x190 + k (SETMAPTEX@0x19d..0x1d8). Cleared by the walkers (FIELD@0x1584b, BRIEF@0xcbb). Not saved. |
| `0x35bfc0` | land_colours | high | investigation | LAINIT: an RGB colour (0x9e9e9e, 0xffffff, 0xacffff …), the briefing minimap's cell colour once revealed, else 0x202020 (BRIEF@0xa02); FIELD@0xec85. Not saved. |
| `0x35c024` | land_always_revealed | med | investigation | LAINIT: 1 on land 91 (テーマパーク) only; FIELD@0x2c6 and @0xdb68 keep such cells revealed in stage_revealed_rows. Not saved. |
| `0x35c088` | land_classes | med | investigation | LAINIT: a class 1..6; STATUS@0x5e7..0x618 draws its icon (row (class - 1) × 31 of texture 0x8e), and ATSEEK@0xbab stops an attack range on a cell whose land has none. MVSEEK, SETROUTE, SETPASS, SETRANGE, BOMBSEEK, CHECKSS2, ORGANIZE and SKACTCHECK read it too: likely how units move over it, not read. Not saved. |
| `0x35c0ec` | land_effects | med | investigation | LAINIT: a value 1..4; STATUS@0x629..0x653 draws its icon (column (value - 1) × 45 of texture 0x8f); CALCDAMAGE@0x764 and CHECKACT@0xa5 read it, likely a terrain effect on combat, not read. Not saved. |
| `0x35c152` | object_kind_pictures | high | investigation | OBINIT: the object's picture sheet; SETMAPTEX@0x1e7..0x218 loads it on texture G[0x95d8a][kind] for the kinds on the map, and object 11's and 866's on textures 0x56 and 0x57 (SETMAPTEX@0x101..0x116); SETOBJ@0x92. Not saved. |
| `0x35c53a` | object_kind_sounds | med | investigation | OBINIT: two sound effects (SES001.WAV …). FIELD@0x8b4d..0x8b6f plays column 1 when an object of kind 0 or 2 is dealt with; FIELD@0x84e7 plays object 11's column 0. Not saved. |
| `0x35cd0a` | object_kind_widths | high | investigation | OBINIT: a frame's width in pixels, 80..260 (FIELD@0xdfbe..0xdfd3 centres the frame on the cell; STATUS@0x784). Not saved. |
| `0x35d0f2` | object_kind_frame_heights | high | investigation | OBINIT: a frame's height in pixels, 80..2000; frame k of the sheet starts at y = height × k (FIELD@0xdf9b..0xdfd3; STATUS@0x776). Not saved. |
| `0x35d4da` | object_kind_frame_counts | med | investigation | OBINIT: how many frames the sheet animates, 1..25 (animate-gfx-srcrect-loop at FIELD@0xe00b, and FIELD@0xdcc4..0xdcfc). Not saved. |
| `0x35d8c2` | object_kind_frame_times | med | investigation | OBINIT: the animation's frame time, 60..160 (FIELD@0xdcee, the first operand of animate-gfx-srcrect-loop at FIELD@0xe00b). Not saved. |
| `0x35e862` | object_kind_classes | low | investigation | OBINIT: 1 (木の宝箱 …), 2 (神力石, 財宝 …) or 4, else 0. FIELD@0xc484 clears the cell's object of class 2 when it is used; FIELD@0x8b23 plays the sound of class 0 or 2; MVSEEK@0x185. Not read further. Not saved. |
| `0x35ec4a` | object_kind_passable | med | investigation | OBINIT: 1 when units may enter the object's cell (神力石, 財宝, 帰還の門; 岩 and 鉄扉 have 0): MVSEEK@0x148 treats an object with 0 as an obstacle; STATUS@0x84f draws a mark for it; SETROUTE, ORGANIZE and SKACTCHECK read it. Not saved. |
| `0x35f032` | object_kind_blocks_attacks | med | investigation | OBINIT: 1 when the object stops an attack range (鉄扉 has it): ATSEEK@0xbd1 ends the range at its cell; BOMBSEEK@0x90b, SETPASS@0x1c8; STATUS@0x80e draws a mark for it. Not saved. |
| `0x35fbea` | object_kind_skills | med | investigation | OBINIT: a SKINIT id 2501..2512 (2512 is 伐採), the action that deals with the object; STATUS@0x8ad shows its name GS[0x18da9][id]; MVSEEK@0x170 and ATSEEK@0x5c4 read it. Not saved. |
| `0x35ffd2` | object_kind_has_info | high | investigation | OBINIT: 1 on 209 kinds; STATUS@0x6b1 shows the object's panel (name, skill, description) only when it is set. Not saved. |
| `0x3603ba` | deployment_start_kinds | high | investigation | USINIT, by slot 1 to 49: the start point the unit stands on, an OBINIT kind 1 to 5 (スタート地点① to ⑤), matched with the cell's battle_map_object_kinds (FIELD@0x5c3..0x5ca). Cleared by the walkers (FIELD@0x1585c, BRIEF@0xccc, INIT2@0x3a7). Not saved. |
| `0x3603ec` | deployment_start_numbers | high | investigation | USINIT, by slot: the start point's number, 1 to 27, matched with the cell's battle_map_object_arguments (FIELD@0x5d1..0x5e3). Not saved. |
| `0x36041e` | deployment_cover_objects | med | investigation | USINIT, by slot: an object kind (443 茂み, 591 岩, 805 石像; 44 kinds on 174 slots) put on the unit's cell in the saved object layer G[0x955fa]; the unit is placed without SALLYUN (FIELD@0x340c..0x3431). 0 none. Not saved. |
| `0x360450` | deployment_sides | high | investigation | USINIT, by slot: the side, into battle_unit_sides (FIELD@0x3381, @0x364a): 1 the player's (slots 1 to 5), 2 the enemy (slots 11 to 45), 3 and 4 others; 0 on map 52's slots on start kind 5. Reinforcements arrive on their side's phase, battle_side_in_turn (FIELD@0x4160). Not saved. |
| `0x360482` | deployment_facings | high | investigation | USINIT, by slot: 0 to 5, into battle_unit_facings (FIELD@0x33f6..0x3404). Not saved. |
| `0x3604b4` | deployment_characters | high | investigation | USINIT, by slot: the unit's character, a CNINIT id (310 used; 1, 2 and 3 in nearly every battle), into current_character for SETUN (FIELD@0x3325..0x332c, @0xcd00); 0 leaves the slot empty (FIELD@0x3163..0x3178). Not saved. |
| `0x3604e6` | deployment_extra_skills | high | investigation | USINIT, by slot: a skill (SKINIT id) SETUN puts in the unit's tenth action, battle_unit_actions G[0x98e72 + 10 x slot + 9] (FIELD@0x36cd..0x36d4, SETUN@0xc9..0xd4): 1655 無双 on 222 enemy slots (47 of $2$USINIT's), the 裸鎧 forms 2450..2452 in $1$USINIT. Not saved. |
| `0x360518` | deployment_routines | high | investigation | USINIT, by slot: the unit's routine, an RTINIT id 1 to 79, into battle_unit_routines (MVRTN@0xc3 reads it); 0 takes character_routines (FIELD@0x3696..0x36c8). Not saved. |
| `0x36054a` | deployment_spared_sides | med | investigation | USINIT, by slot: bits by side (2, 8, 16 on 20 slots); while G[0x37685d] is 2 (ATRTN@0xe3) ATSEEK skips a target whose side's bit is set (ATSEEK@0xc9c..0xce3). Not saved. |
| `0x36057c` | deployment_leader_flags | high | investigation | USINIT, by slot: 1 for the side's leader (180 slots), into G[0x9892c + slot] (FIELD@0x3656..0x3664). An ally leader among slots 1 to 10 off the map loses the battle (FIELD@0x288c..0x28fb, 味方リーダー撤退). Not saved. |
| `0x3605ae` | deployment_absent_modes | high | investigation | USINIT, by slot: bits by stage_cleared. While bit G[0x9655a + stage] is set, slot 1 becomes character 1 with no extra skill and no leader flag and any other slot is left out (FIELD@0x3331..0x337b, @0x3238..0x3254): 2 (not on a replay) on every player slot and 154 others, 1 (only on a replay) on 50. Not saved. |
| `0x3605e0` | deployment_pass_kinds | low | investigation | USINIT, by slot: 1 or 2 (71 slots), into G[0x9895e + slot] (FIELD@0x3669..0x3677), forced to 2 for a large unit, character_large_unit_flags (FIELD@0x367c..0x3691). Above 0 makes FIELD run SETPASS for the unit (FIELD@0x35e5..0x363a); 2 treats it as the player's there (FIELD@0x75df..0x7602, SETPASS@0x3c). What SETPASS does with it is not read. Not saved. |
| `0x360612` | deployment_required_flags | high | investigation | USINIT, by slot: two scene flags that must be on, G[0xee6 + flag - 1] == 1, for the slot to be placed (FIELD@0x3179..0x31d0); 0 none. 3201 and 3202 on four slots. Not saved. |
| `0x360676` | deployment_barring_flags | high | investigation | USINIT, by slot: two scene flags that keep the slot off when on (FIELD@0x31d3..0x322d); 92 flags (8210, 8502) on 97 slots, all in column 0. Not saved. |
| `0x3606da` | deployment_arrivals | high | investigation | USINIT, by slot: 0 on the map at the start; 1 left out at the start (FIELD@0x5f1..0x5ff) and arriving later on its side's phase (FIELD@0x412e..0x41ba); 2 on the map and retreating (RETREATUN) once the later checks pass (FIELD@0xc9b8..0xca46). SKACTCHECK@0x35d reads it. Not saved. |
| `0x36070c` | deployment_arrival_turns | high | investigation | USINIT, by slot: the turn G[0x96943] from which the later checks pass, 3 to 30 (FIELD@0x3255..0x326a). Not saved. |
| `0x36073e` | deployment_late_required_flags | high | investigation | USINIT, by slot: two scene flags that must be on for the later checks (FIELD@0x326b..0x32c2); 5053 to 5056 and 8333 on six slots. Not saved. |
| `0x3607a2` | deployment_late_barring_flags | high | investigation | USINIT, by slot: two scene flags that fail the later checks when on (FIELD@0x32c5..0x331f). No record writes one. Not saved. |
| `0x360806` | stage_name_pictures | high | investigation | STINIT: the stage's name picture (SN011.AGF …), BRIEF@0x51b on texture 0x2e. Not saved. |
| `0x360bee` | stage_frame_pictures | low | investigation | STINIT: a picture (SO023U.AGF …, 23 distinct) SETMAPTEX@0x8c loads on texture 0x52 for the field; where FIELD draws it is not read. Not saved. |
| `0x360fd6` | stage_overlay_pictures | high | investigation | STINIT: two overlay layers (SO032AA.AGF, SO032AB.AGF …) on textures 0x53 + k (SETMAPTEX@0xcc); FIELD label_e015 draws layer 0 at the left and layer 1 at the right edge as elements 0x30958 + k (FIELD@0xe046..0xe09d), unless option G[0x4f55] bit 3 is set. Not saved. |
| `0x3617a6` | stage_revealed | high | investigation | STINIT: 1 when the map starts revealed: FIELD@0x24b..0x269 sets every row of stage_revealed_rows, and DELLAND@0x82 then leaves it alone. Not saved. |
| `0x361b8e` | stage_leave_any_time | med | investigation | STINIT: 1 (66 stages) when the exploration may be ended before the stage is cleared: FIELD@0x19e7..0x1a19 refuses 探索を終了 on an uncleared stage without it, and FIELD@0x10c1b greys the command; SELSTAGE@0x105d and @0x10ba draw its mark; AIM@0x2ae. Not saved. |
| `0x361f76` | stage_overlay_draw_modes | low | investigation | STINIT: by overlay layer, 1 or 3: the draw mode FIELD@0xe0b5..0xe0c0 gives gfx-draw-color. Not saved. |
| `0x362746` | stage_overlay_pulse_from_opaque | med | investigation | STINIT: by overlay layer, 100 on column 1 where written: nonzero, the layer's alpha pulse starts opaque (FIELD@0xe0db..0xe131); 0, transparent (FIELD@0xe134..0xe16f). Only read when stage_overlay_pulse_periods is set. Not saved. |
| `0x362f16` | stage_overlay_pulse_periods | med | investigation | STINIT: by overlay layer, the alpha pulse's period, 1000..10000 (animate-gfx-color-loop, FIELD@0xe116..0xe16f); 0 for none. Not saved. |
| `0x3636e6` | stage_overlay_scroll_distances | med | investigation | STINIT: by overlay layer, how far it drifts, 40 or 60, leftward for layer 0 and rightward for layer 1 (set-translation-cycle, FIELD@0xe19c..0xe1ae). Not saved. |
| `0x363eb6` | stage_overlay_scroll_periods | med | investigation | STINIT: by overlay layer, the drift's period, 6000 where written; 0 for no drift (FIELD@0xe178..0xe1ae). Not saved. |
| `0x364686` | stage_weather_kinds | high | investigation | STINIT: the 3D weather effect (SETMAPTEX@0x222..0x3f7): 2 snow (set-3d-effect-snow), 3 leaves with a warm light (FIRE.X, set-light 0xcc9966), 4 leaves without one ($1$SAKURA1.X), any other nonzero value rain (set-3d-effect-rain); option G[0x4f55] bit 3 turns it off. Not saved. Values: 1 rain, 2 snow, 3 leaves with light, 4 leaves. |
| `0x364a6e` | stage_weather_amounts | med | investigation | STINIT: the weather effect's first operand, 100..4000 (SETMAPTEX@0x2c3, @0x349, @0x3c6, @0x3f0). Not saved. |
| `0x364e56` | stage_weather_resources | high | investigation | STINIT: the weather's picture or meshes: snow's flake picture in column 0 (EF0001.AGF …; a white 10 × 10 square when 0, SETMAPTEX@0x278..0x2af), the leaves' two meshes (FIRE.X, $1$SAKURA1.X; load-mesh at SETMAPTEX@0x328, @0x338). Not saved. |
| `0x365626` | stage_zones | high | investigation | STINIT: the zone the stage belongs to, a ZOINIT id 1..42: SELSTAGE@0x7c2 lists the current zone's available stages; ALLMAP@0x12d8; BRIEF@0x41b; scenes SC2050, SC2200, SC2400, SC3300, SC3450. Not saved. |
| `0x365a0e` | stage_maps | high | investigation | STINIT: the map the stage is played on, an MPINIT id 11..512 (120 distinct over 123 stages), copied into field_map (BRIEF@0x3d, FIELD@0xba). Not saved. |
| `0x365df6` | stage_deployment_sets | high | investigation | STINIT: the stage's deployment set, USINIT's second selector beside the map (1 on 120 stages, 2 on two, 3 on one), copied into deployment_set (BRIEF@0x49..0x50, FIELD@0xc6..0xcd). Not saved. |
| `0x3661de` | stage_characters | high | investigation | STINIT: two sets of three characters (CNINIT ids), set stage_cleared[stage] (0 first play, 1 replay; only set 0 is written). BRIEF@0x6b5..0x728 draws their faces; ALLMAP label_1748 (ALLMAP@0x185e..0x18d1) makes the stage ready only when each has G[0xa2183] & 0x10007 == 0x10003; SELSTAGE@0x137a. Not saved. |
| `0x36811e` | stage_bgm | high | investigation | STINIT: the field's music, 16..34, column stage_cleared[stage]: FIELD@0xd2..0xe4 copies it into field_bgm, played at FIELD@0x9ae. Not saved. |
| `0x3688ee` | stage_orientations | med | investigation | STINIT: 0..5, the map's facing, copied into field_orientation; SETHEX lays the hexes by it and BRIEF@0x8f4 rotates the minimap by it. Not saved. |
| `0x368cd6` | stage_start_columns | high | investigation | STINIT: the start cell's column, 3..10, copied into field_start_column (FIELD@0xfc); SETHEX@0x8a fills from it to find the scroll limits. Not saved. |
| `0x3690be` | stage_start_rows | high | investigation | STINIT: the start cell's row, 3..10, copied into field_start_row (FIELD@0x108; SETHEX@0x8f). Not saved. |
| `0x3694a6` | stage_prerequisites | high | investigation | STINIT: a stage that must be cleared first (ALLMAP@0x1756: the stage stays unavailable while stage_cleared[prerequisite] is 0); 53 stages. Not saved. |
| `0x36988e` | stage_required_flags | high | investigation | STINIT: story flags that must all be set for the stage to be available (ALLMAP@0x179e..0x17c2, bit 0 of stage_states); columns 0..3 written. Not saved. |
| `0x36b3e6` | stage_forbidding_flags | high | investigation | STINIT: story flags of which none may be set for the stage to be available (ALLMAP@0x17f8..0x181c); 10 stages write column 0. Not saved. |
| `0x36cf3e` | stage_levels | high | investigation | STINIT: the stage's level, 2..50, drawn as digits by BRIEF@0x5de and SELSTAGE@0x1252. Not saved. |
| `0x36d70e` | stage_conditions | med | investigation | STINIT: the victory and defeat conditions, copied into field_conditions on the first play only (FIELD@0x10d..0x156). Column 0 the enemy to defeat: -1 every enemy, -2 a variant over units 1..49 (not read), else the unit whose G[0x98aee] matches (FIELD@0x295d..0x2abb); column 1 an OBINIT kind, of which none may be left (G[0x96172][kind] counts them); column 2 a story flag that must be set (勝利条件達成, FIELD@0x2b04); column 3 a story flag that means defeat (敗北条件達成, FIELD@0x28fb). Not saved. Columns: 0=enemy, 1=object_kind, 2=victory_flag, 3=defeat_flag. |
| `0x36e6ae` | stage_turn_limit_wins | high | investigation | STINIT: column stage_cleared[stage]; nonzero, reaching the turn limit is a victory, else a defeat (制限時間経過, FIELD@0x3d04..0x3d34). Every stage writes column 1 = 1. Not saved. |
| `0x36ee7e` | stage_turn_limits | high | investigation | STINIT: column stage_cleared[stage]; the turn at which the limit falls, 16..51, compared with the turn counter G[0x96943] (FIELD@0x3ce4..0x3cfd). Not saved. |
| `0x3709d6` | stage_light_colours | med | investigation | STINIT: the field's light colour, copied into G[0x9a20f] (FIELD@0x15d..0x186; 0 means 0xffffff); 50 stages. Not saved. |
| `0x370dbe` | stage_first_clear_bonuses | med | investigation | STINIT: four bonuses, 1..5, for the first clear, one of each kind of board point. RESULT@0x278..0x31a shows the nonzero ones (pictures SO031E..H.AGF) and RESULT@0xa89 their numbers; on a first victory RESULT@0xbae..0xc8f adds column k to character_board_points[character][k], clamped to 0..999, for characters 1..99 with G[0xa2183] bit 1 set and G[0x23607c][character][1] nonzero. Not saved. Columns: 0=attack, 1=magic, 2=hit, 3=evasion. |
| `0x371d5e` | stage_entry_speakers | med | investigation | STINIT: a character 1..52 whose line plays when an uncleared stage is entered; FIELD@0xdcf..0xdd6 copies it into G[0xb8d00]. 54 stages. Not saved. |
| `0x372146` | stage_entry_voices | med | investigation | STINIT: the voice of that line (ELD0043.OGG …); FIELD@0xda5..0xdc8 takes the branch only on an uncleared stage that has one. Not saved. |
| `0x37252f` | world_place_grid_columns | high | investigation | By ZOINIT id: its column in AMINIT's 18 × 32 world grid G[0x2f004a], filled by ALLMAP@0x15dd..0x15f0 after clearing it (ALLMAP@0x14ba). The camera (ALLMAP@0x26d..0x2ba) and SELSTAGE@0x63a place things 60 pixels a column. Not saved. |
| `0x372917` | world_place_grid_rows | high | investigation | By ZOINIT id: its row in AMINIT's world grid, filled with world_place_grid_columns (ALLMAP@0x15dd..0x15f0); SELSTAGE@0x664 places by it. Not saved. |
| `0x372d00` | town_site_mark_pictures | high | investigation | The picture of each town visit mark: 1 SO022A, 2 SO022B, 3 SO022C (INIT2@0xec..0xf6), 4 $1$SO022D ($1$AUTORUN@0xb0); the second append adds none. SETTOWNTEX loads the picture of each mark a visit slot holds as texture 500 + n (SETTOWNTEX@0x1ec..0x253), and TOWN draws it (TOWN@0xc1e..0xc62). Not saved. |
| `0x373d69` | town_screen_script_ids | high | investigation | The town's facility screens by kind: 1 ENROLL, 2 EDUCATE, 3 EQUIP, 4 SHOP (INIT2@0xd8..0xe7). DEAL runs G[0x373d69 + G[0x66f1]] (DEAL@0x10a..0x122), and TOWN offers the kinds 0 to 9 that have a script (TOWN@0x73a). Not saved. |
| `0x376293` | hex_direction_angles | med | investigation | An angle per hex direction, 0, 306, 234, 180, 126, 54 (INIT2@0x254): read by BRIEF@0x8f4 and by FIELD@0xe97b with the direction G[0x95047]. Not saved. |
| `0x376299` | hex_neighbour_dx | med | investigation | The column step to each of a hex's six neighbours, six for an even column and six for an odd one: -1, -1, -1, 0, 1, 0 and 0, -1, 0, 1, 1, 1, read as G[0x376299 + 6 x parity + direction] (INIT2@0x240..0x24f; MVSEEK@0x399..0x3d0; 29 scripts). Not saved. |
| `0x3762a5` | hex_neighbour_dy | med | investigation | The row step to each of a hex's six neighbours, 1, 0, -1, -1, 0, 1 for both parities (INIT2@0x240..0x24f; MVSEEK@0x399..0x3d0). Not saved. |
| `0x377784` | briefing_advisors | med | investigation | The advisors BRIEF cycles through, briefing_advisor_count of them (BRIEF@0xc9..0x11c, @0x43d..0x46e). Not saved. |
| `0x37a314` | skact_chain_script_ids | high | investigation | SKACTCHECK and SKACT in slot 0 (INIT2@0xab..0xb0); no append sets a slot. Column 0 is walked by CHECKACT@0x102, column 1 by FIELD@0xa3d0. Not saved. |
| `0x37a354` | checkss_chain_script_ids | high | investigation | CHECKSS1 to CHECKSS4 in slot 0 (INIT2@0xb5..0xc4); no append sets a slot. Walked by CALCDAMAGE@0x23f. Not saved. |
| `0x37a3d4` | setss_chain_script_ids | high | investigation | SETSSBONUS, SETSSDAMAGE and SETSSABSORB in slot 0 (INIT2@0xc9..0xd3); no append sets a slot. CALCDAMAGE walks column 0 at @0x282, 1 at @0x8ba, 2 at @0x96b. Not saved. |
| `0x37a536` | equip_ring_x | med | investigation | Nine x positions, a centre and eight on a ring of radius 170 (INIT2@0x231): DRAWEQUIP and EQUIP place the equipment slots by them (DRAWEQUIP@0x5b). Not saved. |
| `0x37a53f` | equip_ring_y | med | investigation | The nine y positions matching equip_ring_x (INIT2@0x236; DRAWEQUIP@0x70). Not saved. |
| `0x37b572` | glossary_unlocked_flags | high | investigation | The glossary entries INFO has found open, rebuilt each time it runs (INFO@0x220 zeroes them; @0x257..0x2fe); INFOVO@0xba8 lists them. Not saved. |
| `0x37b95a` | profile_unlocked_flags | high | investigation | The profiles INFO has found open, rebuilt each time it runs (INFO@0x322 zeroes them; @0x359..0x44d); INFOCH@0xbdc lists them. Not saved. |
| `0x37bd42` | installed_appends_mask | high | investigation | A bit per mounted append: $1$AUTORUN sets bit 0 (bit-set (global-int 0x37bd42) 0x1, $1$AUTORUN@0xc4) and $2$AUTORUN bit 1 (0x2, $2$AUTORUN@0xb5). GAMESTART compares it with the shared profile's copy (GAMESTART@0x12..0x7b); a scene's quick save stores it as G[0xb3e46] (SC0010@0x320..0x325), and GAMECLEAR stores it with the carry-over (GAMECLEAR@0x357). Not saved (above the prefix; the drivers set it on every boot and load). |
| `0x37bd44` | title_picture_chain | high | investigation | Pictures drawn on the title: slot 0 none, slot 1 $1$SO024.AGF ($1$AUTORUN@0xab), slot 2 $2$SO024.AGF ($2$AUTORUN@0xab). TITLE sets each set slot's picture as texture 0x34 + slot and draws it (TITLE@0x8d3..0x919, @0xc06). Not saved. |
| `0x37bd64` | ready_chain_script_ids | high | investigation | Eight hooks a slot: READY, READYWORLD, READYTOWN, READYFIELD, CLOSE, OPEN, START, STANDFIELD (INIT2@0x83..0xa6), the $1$ ones in slot 1 ($1$AUTORUN@0x83..0xa6) and the $2$ ones in slot 2 ($2$AUTORUN@0x83..0xa6). By column: 0 TOWN@0xd6, ALLMAP@0x147, FIELD@0x82f; 1 ALLMAP@0x107; 2 TOWN@0x96; 3 FIELD@0x7ef; 4 TOWN@0x4c (a stage's end), ALLMAP@0xb8; 5 FIELD@0x7af; 6 no walker (START.BIN is a comment and exit); 7 FIELD@0xc901. Not saved. |
| `0x37be64` | scjump_chain_script_ids | high | investigation | The scene dispatch's chain: slot 0 SCJUMP (INIT2@0x51), slot 1 $1$SCJUMP ($1$AUTORUN@0x51), slot 2 $2$SCJUMP ($2$AUTORUN@0x51). TOWN, ALLMAP, FIELD and SELSTAGE walk it with the index scjump_chain_index (TOWN@0x152, ALLMAP@0x1c3, FIELD@0x8c, SELSTAGE@0x718). Not saved. |
| `0x37be84` | csinit_chain_script_ids | high | investigation | CSINIT's chain: slot 0 CSINIT, slot 1 $1$CSINIT, slot 2 the empty $2$CSINIT (INIT2@0x56, $1$AUTORUN@0x56, $2$AUTORUN@0x56). 159 scripts walk it with the index G[0xb3e6c]: the scenes, the replays, EX0001 and $2$EX0002 (SC0000@0xd7e). Not saved. |
| `0x37bea4` | cainit_chain_script_ids | high | investigation | CAINIT's chain: slot 0 CAINIT, slot 1 $1$CAINIT, slot 2 the empty $2$CAINIT (INIT2@0x5b, $1$AUTORUN@0x5b, $2$AUTORUN@0x5b). 171 scripts walk it, the scenes among them (SC0000@0x42bf). Not saved. |
| `0x37bec4` | erinit_chain_script_ids | high | investigation | ERINIT's chain: slot 0 ERINIT, slot 1 $1$ERINIT, slot 2 the empty $2$ERINIT (INIT2@0x60, $1$AUTORUN@0x60, $2$AUTORUN@0x60), walked by ENROLL@0x136b, SETUN@0x29b and UNITECH@0xde. Not saved. |
| `0x37bee4` | grinit_chain_script_ids | high | investigation | GRINIT's chain: slot 0 GRINIT, slots 1 and 2 the empty $1$GRINIT and $2$GRINIT (INIT2@0x65, $1$AUTORUN@0x65, $2$AUTORUN@0x65), walked by SETUN@0x5e4. Not saved. |
| `0x37bf04` | shinit_chain_script_ids | high | investigation | SHINIT's chain: slot 0 SHINIT, slots 1 and 2 the empty $1$SHINIT and $2$SHINIT (INIT2@0x6a, $1$AUTORUN@0x6a, $2$AUTORUN@0x6a), walked by SHOP@0x112. Not saved. |
| `0x37bf24` | mpinit_chain_script_ids | high | investigation | MPINIT's chain: slot 0 MPINIT, slot 1 $1$MPINIT, slot 2 $2$MPINIT (INIT2@0x6f, $1$AUTORUN@0x6f, $2$AUTORUN@0x6f), walked by BRIEF@0xd5f, FIELD@0x158ef and INIT2@0x43a (a load inside a scene over the stage). Not saved. |
| `0x37bf44` | usinit_chain_script_ids | high | investigation | USINIT's chain: slot 0 USINIT, slot 1 $1$USINIT, slot 2 $2$USINIT (INIT2@0x74, $1$AUTORUN@0x74, $2$AUTORUN@0x74), walked by BRIEF@0xd77, FIELD@0x15907 and INIT2@0x452. Not saved. |
| `0x37bf64` | aiinit_chain_script_ids | high | investigation | AIINIT's chain: slot 0 AIINIT, slot 1 $1$AIINIT, slot 2 $2$AIINIT (INIT2@0x79, $1$AUTORUN@0x79, $2$AUTORUN@0x79), walked by BRIEF@0x4ce and FIELD@0x1aa. Not saved. |
| `0x37bf84` | btaninit_chain_script_ids | high | investigation | BTANINIT's chain: slot 0 BTANINIT, slot 1 $1$BTANINIT, slot 2 $2$BTANINIT (INIT2@0x7e, $1$AUTORUN@0x7e, $2$AUTORUN@0x7e), walked by FIELD@0x126d9. Not saved. |
| `GS 0xd2` | — | low | auto-shape | array |
| `GS 0x1a4` | — | low | auto-shape | array |
| `GS 0x276` | — | low | auto-shape | array |
| `GS 0x35b` | — | low | auto-shape | array |
| `GS 0x36f` | — | low | auto-shape | array |
| `GS 0x438` | — | low | auto-shape | array |
| `GS 0x44c` | — | low | auto-shape | array |
| `0xd26` | — | low | auto-shape | array |
| `0xdf8` | — | low | auto-shape | array |
| `0x4604` | — | low | auto-shape | array |
| `0x4657` | — | low | auto-shape | array |
| `0x466b` | — | low | auto-shape | array |
| `0x467f` | — | low | auto-shape | array |
| `0x4693` | — | low | auto-shape | array |
| `0x46a7` | — | low | auto-shape | array |
| `0x46bb` | — | low | auto-shape | array |
| `0x66f2` | — | low | auto-shape | array |
| `0x95d8a` | — | low | auto-shape | array |
| `0x96172` | — | low | auto-shape | array |
| `0x9694a` | — | low | auto-shape | array |
| `0x98890` | — | low | auto-shape | array |
| `0x9892c` | — | low | auto-shape | array |
| `0x9895e` | — | low | auto-shape | array |
| `0x98a26` | — | low | auto-shape | array |
| `0x98a8a` | — | low | auto-shape | array |
| `0x98abc` | — | low | auto-shape | array |
| `0x98b20` | — | low | auto-shape | array |
| `0x992be` | — | low | auto-shape | array |
| `0x992f0` | — | low | auto-shape | array |
| `0x99322` | — | low | auto-shape | array |
| `0x99354` | — | low | auto-shape | array |
| `0x99386` | — | low | auto-shape | array |
| `0x993b8` | — | low | auto-shape | array |
| `0x993ea` | — | low | auto-shape | array |
| `0x9941c` | — | low | auto-shape | array |
| `0x9944e` | — | low | auto-shape | array |
| `0x99480` | — | low | auto-shape | array |
| `0x994b2` | — | low | auto-shape | array |
| `0x99f3e` | — | low | auto-shape | array |
| `0x99f70` | — | low | auto-shape | array |
| `0x9a196` | — | low | auto-shape | array |
| `0x9a1c8` | — | low | auto-shape | array |
| `0x9a20a` | — | low | auto-shape | array |
| `0x9a20f` | — | low | auto-shape | array |
| `0xa3a0e` | — | low | auto-shape | array |
| `0xa49af` | — | low | auto-shape | array |
| `0xaffb8` | — | low | auto-shape | array |
| `0xb001c` | — | low | auto-shape | array |
| `0xb004f` | — | low | auto-shape | array |
| `0xb2357` | — | low | auto-shape | array |
| `0xb23bd` | — | low | auto-shape | array |
| `0xb23d1` | — | low | auto-shape | array |
| `0xb23e5` | — | low | auto-shape | array |
| `0xb23f9` | — | low | auto-shape | array |
| `0xb245f` | — | low | auto-shape | array |
| `0xb2e5a` | — | low | auto-shape | array |
| `0xb3289` | — | low | auto-shape | array |
| `0xb3e9c` | — | low | auto-shape | array |
| `0xb3eb0` | — | low | auto-shape | array |
| `0xb8d10` | — | low | auto-shape | array |
| `0xb8d25` | — | low | auto-shape | array |
| `0xb8ded` | — | low | auto-shape | array |
| `0xb8ebc` | — | low | auto-shape | array |
| `0xb8ed1` | — | low | auto-shape | array |
| `0xb8f99` | — | low | auto-shape | array |
| `0x35dcaa` | — | low | auto-shape | array |
| `0x35e092` | — | low | auto-shape | array |
| `0x35e47a` | — | low | auto-shape | array |
| `0x35f41a` | — | low | auto-shape | array |
| `0x35f802` | — | low | auto-shape | array |
| `0x36d326` | — | low | auto-shape | array |
| `0x372d64` | — | low | auto-shape | array |
| `0x372dc8` | — | low | auto-shape | array |
| `0x373d73` | — | low | auto-shape | array |
| `0x3777e9` | — | low | auto-shape | array |
| `0x3777f5` | — | low | auto-shape | array |
| `0x3783ca` | — | low | auto-shape | array |
| `0x37a30e` | — | low | auto-shape | array |
| `0x37a437` | — | low | auto-shape | array |
| `0x37a441` | — | low | auto-shape | array |
| `0x37a4c0` | — | low | auto-shape | array |
| `0x37a4d5` | — | low | auto-shape | array |
| `0x37a4e1` | — | low | auto-shape | array |
| `0x37a4f0` | — | low | auto-shape | array |
| `0x37a4f8` | — | low | auto-shape | array |
| `0x37a500` | — | low | auto-shape | array |
| `0x37a508` | — | low | auto-shape | array |
| `0x37a50b` | — | low | auto-shape | array |
| `0x37a50e` | — | low | auto-shape | array |
| `0x37a52d` | — | low | auto-shape | array |
| `0x37a54b` | — | low | auto-shape | array |
| `0x37b4eb` | — | low | auto-shape | array |
| `0x37b553` | — | low | auto-shape | array |

## index-pointer

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x0` | system_mode | high | investigation | The mode SYSTEM4 loops on (SYSTEM4@0x304..0x6be): 1 a scene, 2 FIELD (the stage), 3 ALLMAP (the world map), 4 TOWN, 5 DEAL (the town's facilities); any other shows 不正な実行モード. A turn rule of SCJUMP sets 1. Saved. |
| `0x1` | system_next_mode | high | investigation | The mode after a scene: SYSTEM4 copies it into system_mode when set (SYSTEM4@0x656..0x65d). After a scene played over the map ALLMAP sets 3 (ALLMAP@0x2ea6), FIELD 2 (FIELD@0x156c3) and TOWN 4 (TOWN@0x1088); a visit's handover clears it (TOWN@0x6c7). Saved. |
| `0x2` | system_base_mode | med | investigation | The screen a scene was handed over from: a handover copies system_mode into it unless it is 1 (TOWN@0x6af..0x6bd), and so does a screen before it walks the scene chain. Saved. |
| `0xecf` | current_scene_script_id | high | investigation | The script the scene pass calls (SYSTEM4@0x4d0): scene_script_ids[current_scene_id], or SC0000 (0x7e) where that is 0 (SYSTEM4@0x319..0x341); kept as it is while scene_run_mode is set. TITLE's debug scene jump loads it from the shared profile (TITLE@0x63f..0x64b). Saved, and kept in the shared profile. |
| `0x45fd` | adv_speaker_id | high | investigation | Saved. The page's speaker, a character id, or −1 for narration (SC0000@0x45e8, @0x22a9d); the name, the voice setting and the heard flag follow it. History metadata 2 (SC0000@0x22c98). |
| `0x45fe` | adv_page_has_text | high | investigation | Saved. 1 once a page has text: every page template sets it first (SC0000@0xe1f, @0x45df). |
| `0x45ff` | adv_speaker_name_width | med | investigation | Saved. The drawn name's length in half-width characters, which CONFIG sets from adv_speaker_name (CONFIG@0x706). |
| `0x4600` | adv_speaker_name_form | high | investigation | Saved. The column of character_name_forms the page draws (SC0000@0x45ed; CONFIG@0x6d2..0x701); outside 0..3 it draws ？？？？. A page in form 0 sets speaker_heard_flags (SC0000@0x22cda). History metadata 3. |
| `0x4601` | adv_face_shown | high | investigation | Saved. The face picture shown on element 0xd, a cache the page keeps (SC0000@0x22c75..0x22c8f); −1 for none, which releases the element (SC0000@0x22a83). |
| `0x4603` | scjump_context_id | high | investigation | The SCJUMP context, 1 to 12: SCJUMP@0x0..0xa8 jumps on it to its rule list. A screen sets it before it walks the chain; a handover sets the scene's scene_offer_contexts cell (TOWN@0x6dd..0x6e4, SELSTAGE@0x50f). Saved. |
| `0x46d4` | adv_background_voice_speaker | med | investigation | Saved. The speaker of the background voice; CALLBACK_LOAD@0x2cf and CONFIG4@0xdcf choose its voice setting from it as the page does. The page clears it (SC0000@0xae2). |
| `0x46d5` | adv_background_voice_clip | med | investigation | Saved. The voice a scene keeps playing on channel 2 across pages ($1$SP6012@0xa50c, unless its setting's mute switch is set); while it is set a page does not stop channel 2 (SC0000@0xe56, @0x22a6f). The page clears it (SC0000@0xae7). |
| `0x46d8` | chapter_number | high | investigation | The chapter's number, set with chapter_label: 0 序章 (SC0000@0xcde), 1 第一章 (SC0010@0xd29) …; GAMESTART@0xf4c sets 0. Saved. |
| `0x4f40` | game_difficulty | high | investigation | The difficulty: 0 簡単, 1 普通, 2 難しい (INFOFT@0x9ff..0xa41). INIT sets 1 on every root run (INIT@0x5); GAMESTART sets it on its first page (GAMESTART@0x43d); RTN_M011@0x20 reads it. RTN_M011 checks the side's pool only below 2 (RTN_M011@0x20..0x43). Saved. |
| `0x5efc` | current_stage | high | investigation | The STINIT stage in play: SELSTAGE@0x571 sets it (and SC2050@0x1438f, debug screens); FIELD, BRIEF, RESULT, SETMAPTEX and DELLAND index the stage arrays by it. AIINIT's blocks test it (AIINIT@0x0), and it indexes the stage state G[0x9655a + stage] (AIINIT@0xe, BRIEF@0x6b5). Saved. |
| `0x5efd` | briefing_advisor | high | investigation | The advisor, 1..3, a character id (BRIEF reads CNINIT G[0x18a854 + advisor] at BRIEF@0xb0b): BRIEF takes the first of briefing_advisors unless one is set (BRIEF@0xc9..0x11c), its button 2 moves to the next (BRIEF@0x43d..0x46e), and AIINIT picks the advice by it (AIINIT@0x62). Saved, below the prefix. |
| `0x5f00` | current_world_place | high | investigation | The ZOINIT place the party is at: TOWN@0x4 and ALLMAP@0x25a set 1 (終の御祠), ALLMAP@0x4a1 and @0xc59 the chosen place, BRIEF@0x430 the stage's zone; SELSTAGE lists the hexes and stages of this zone (SELSTAGE@0x619, @0x7c9). Saved. |
| `0x66fd` | field_map | high | investigation | The MPINIT map in play, copied from stage_maps (BRIEF@0x44, FIELD@0xc1). Saved. |
| `0x96942` | battle_result | high | investigation | Saved. The stage's result: 0 while it runs (FIELD@0x3c), 1 won (勝利条件達成, FIELD@0x2b08; the turn limit of a stage whose flag says so, FIELD@0x3d1d), 2 lost (味方リーダー撤退 FIELD@0x28eb, 敗北条件達成 FIELD@0x2922, the turn limit FIELD@0x3d2a), 3 the player left by 戦場から撤退 (探索を終了しますか？, FIELD@0x1aa1), which a cleared stage offers, and one with stage_leave_any_time before it is cleared (FIELD@0x19e7..0x1a19). Once it is set FIELD runs SCJUMP's context 6, then RESULT (FIELD@0x1562d..0x156b2), and its opening goes back there on a load (FIELD@0x857). RESULT marks stage_cleared on a first victory (RESULT@0x480..0x4af); SCJUMP and $1$SCJUMP test it. |
| `0x9888a` | battle_move_cell | med | investigation | The cell, x then y, a rule sends the unit to; FIELD moves it there on the result bit 2 (FIELD@0x48c3..0x48c8). Saved. |
| `0x9888c` | battle_action_cell | med | investigation | The cell, x then y, the unit's action is aimed at; SKACT and FIELD's label_88a7 read it (SKACT@0x265..0x26a, FIELD@0x88bf..0x88e0). Saved. |
| `0x988c6` | battle_unit_in_turn | high | investigation | The unit taking its turn; MVRTN takes its routine (MVRTN@0xc3) and the rules act for it (RTN_M011@0x2d9). Saved. |
| `0x988c7` | battle_unit_target | med | investigation | The unit an action is aimed at; SKACT works on it (SKACT@0x11e, @0x58e). Saved. |
| `0x9a1fa` | battle_side_in_turn | med | investigation | The side whose turn it is; on 1 FIELD takes the player's input, otherwise it runs MVRTN (FIELD@0x4848..0x48b2). Saved. |
| `0xb24c3` | deployment_set | high | investigation | USINIT's second selector, with field_map: the stage's deployment, 1 to 3, from STINIT's G[0x365df6 + current_stage] (FIELD@0xc6..0xcd, BRIEF@0x49..0x50). Maps 217 (sets 1, 2) and 304 (1 to 3) have more than one. Saved, below the prefix. |
| `0xb3e59` | scene_picture_id | high | investigation | The picture a scene is about to show, in and out of CSINIT and CAINIT: a scene sets it, the chain may replace it by the costume's picture ($1$CSINIT, $1$CAINIT test character_form_skills G[0xa6ecc + character]; $2$CSINIT and $2$CAINIT are empty), then SC0000@0x229d2 sets it as the layer's texture or label_22c53 copies a face into adv_face_shown (SC0000@0x22c8f). -1 is no face (SC0000@0x4286). Not saved. |
| `0xb3e5a` | adv_voice_clip | high | investigation | The page's voice (SC0000@0xf16, played at @0xf73); muted and cleared when voice_mute_switches[voice_setting_in_play] is not 0, or under skip or read skip (@0xf33..0xf67); history metadata 7 (@0xf2e). Not saved. |
| `0xb3e70` | scene_picture_layer | med | investigation | The scene layer a character picture goes on: its texture is G[0x461a + 3 x layer] and its object G[0xb3e76 + layer] (SC0000@0x22909..0x22943, INIT2@0x16e..0x1a5). The scenes run CSINIT's chain only for layers 2 to 10 (SC0000@0x1676..0x168b). Not saved. |
| `0xb3ed0` | adv_voice_setting | high | investigation | The page's voice setting, copied from voice_setting_in_play (SC0000@0xf11); history metadata 4 (@0xf22). Not saved. |
| `0xb3ed2` | scjump_chain_index | high | investigation | The slot the screens' walk of scjump_chain_script_ids is at (TOWN@0x152, ALLMAP@0x72, FIELD@0x8c, SELSTAGE@0x718). Not saved. |
| `0x188bce` | tutorial_current | high | investigation | The tutorial TUTORIAL shows: a scene sets it before it calls TUTORIAL (SC0500@0xe7e; ten scenes). Saved. |
| `0x18a853` | voice_setting_in_play | high | investigation | The voice setting the page chose: 0 for narration, else character_voice_settings through character_base_characters, else 2 or 1 by character_sexes (SC0000@0xeae..0xf0c; CONFIG@0x614..0x672). CONFIG4 and CALLBACK_LOAD choose it the same way for the background voice. The cell between CVINIT's first array and CNINIT's leader. Not saved. |
| `0x1915b4` | current_character | high | investigation | The character the party scripts act on: SETUN, UNITECH, INFOUN, ENROLL, EQUIP, STACKMEDAL, EDUCATE and GAMESTART (@0x7b2) set or read it; their 0..99 loops over it bound the saved per-character arrays. A work cell between CVINIT's arrays and CNINIT's. Not saved. |
| `0x1f10f5` | growth_character | high | investigation | GRINIT's selector: the character SETUN is building, from current_character (SETUN@0x59e). GRINIT has rows for characters 5, 6, 7, 81, 82, 83, 84 and 85. Not saved. |
| `0x1f1aba` | current_skill | high | investigation | The skill a script works on: ADDMEDAL's skill argument (ADDMEDAL@0x1..0xd6), set by its callers (GETMEDAL, SHOP, ENROLL, SETUN, UNITECH and DEBUGAM; 17 scenes set it with skill_count_change before GETMEDAL, which runs ADDMEDAL at GETMEDAL@0xc12), and the skill EQUIP, INFOSK, STATUS, ATSEEK's callers and the routines look at. Not saved. |
| `0x239b14` | board_grid_character | high | investigation | ERINIT's selector, with board_grid_number: the character whose board grid it loads, from CCINIT's G[0x23607c + 30 x character + board] (SETUN@0x246, UNITECH@0x89, ENROLL@0x1316). 26 base characters and 61 from the first append. Not saved. |
| `0x239b15` | board_grid_number | high | investigation | ERINIT's selector, with board_grid_character: the board, 1 to 12, from CCINIT's G[0x236c34 + 30 x character + board] (SETUN@0x256). Board 12 and character 61's boards are in $1$ERINIT. Not saved. |
| `0x239c1c` | routine_in_play | high | investigation | The routine MVRTN runs, the acting unit's battle_unit_routines G[0x99548 + unit] (MVRTN@0xc3..0xca). Not saved. |
| `0x239c1d` | routine_step_in_play | high | investigation | The step MVRTN walks, 0..49 (MVRTN@0x106..0x115); the rule scripts index the step arrays by it (RTN_M011@0x0). Not saved. |
| `0x2e4c0e` | battle_effect_in_play | high | investigation | The BTANINIT effect id FIELD is loading, from battle_animation_effects (FIELD@0x12685..0x12697); BTANINIT branches on it. Not saved. |
| `0x2e4c0f` | battle_effect_slot_in_play | high | investigation | The effect slot, 0..8, FIELD is filling (FIELD@0x12668..0x12677); BTANINIT writes the battle_effect arrays at it. Not saved. |
| `0x2e4c10` | battle_animation_in_play | high | investigation | The BTANINIT2 animation FIELD plays: SKINIT's G[0x22185c + action] for the action in play G[0x1f1aba] (FIELD@0x1258d..0x12594). Not saved. |
| `0x2e4c11` | battle_animation_direction | high | investigation | The attacker's facing on screen, (G[0x989f4 + unit] - the view rotation G[0x95047] + 6) mod 6 (FIELD@0x12599..0x125ae); 56 BTANINIT effects pick one of six blocks by it. Not saved. |
| `0x2e4c12` | battle_animation_steep_flag | high | investigation | 1 when the target is more above or below the attacker than beside it (FIELD@0x125b5..0x125e3); slot 2's beam reads it (FIELD@0x128fa, @0x14346) and 12 BTANINIT effects pick one of two blocks by it (BTANINIT@0x73d8, @0x747f). Not saved. |
| `0x2f3553` | quest_cursor | high | investigation | The quest a loop is at: CHECKCONTRACT@0x0, FIELD@0x27e2 and GETMEDAL@0xc39 walk the quests with it. Not saved. |
| `0x2f7c1d` | shop_in_play | high | investigation | The shop SHINIT wrote: 0 cleared, 1 the first shop (SHINIT@0x8), 2 the second when G[0x2e2d] is 1 (SHINIT@0x3cc..0x3dd). Each branch's offers test it (SHINIT@0x49, @0x40f). Not saved. |
| `0x37252e` | briefing_advisor_picture | high | investigation | AIINIT: the advisor's picture, a CN000kXXX.AGF, loaded as texture 0x33 (BRIEF@0xa4f) and drawn (BRIEF@0xa79). Not saved. |
| `0x37a435` | battle_unit_being_built | high | investigation | The unit SETUN fills, SALLYUN puts on the field and RETREATUN takes off (SETUN@0x1, SALLYUN@0x0, RETREATUN@0x0); SKACT sets it before calling SETUN (SKACT@0x58e), and FIELD's placement code indexes by it (FIELD@0x363e). Not saved. |
| `0x37bfa4` | scene_run_mode | high | investigation | How a scene is run: 1 from TITLE's debug scene jump (TITLE@0x630), which makes the scene loop on a label it picks (SC0000@0x8e8..0x926); -1 from TITLE for DEBUGADV and DEBUGADV2 (TITLE@0x65b, @0x679) and from HMODE and EXTRA for a replay's setup (HMODE@0xbe1, EXTRA@0xbaf), 0 for the call (HMODE@0xd72, EXTRA@0xd40). While it is set the scene pass keeps current_scene_script_id and marks nothing seen (SYSTEM4@0x319, @0x5e8), and GAMECLEAR exits (GAMECLEAR@0x0). Not saved. |

## story-flag

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0xee6` | scene_played_flags | high | investigation | Played scenes and the game's other event flags, by number: each scene's branch sets its cell to 1 as it starts (SC0010@0xccf sets G[0xef0] for scene 10, SC1000@0xccf G[0x12ce] for 1000). SCJUMP's rules test them most (1897 of 3076 tests). Numbers SCINIT has no scene for are event flags: 1044 are written, over every thousand, by the scenes, the CLOSE hook (7001 to 7052), STANDFIELD and $1$STANDFIELD (8137 to 8562) and $2$READYWORLD (8138); SETFATE and CHECKCONTRACT name a flag by its number + 1 (SETFATE@0xbe..0xe9, @0x118..0x143). Saved. |

## string-table

| address | name | conf | source | usage |
|---|---|---|---|---|
| `GS 0x348` | chapter_label | high | investigation | The chapter's label, set by its opening scene: 序章 (SC0000@0xcd4), 第一章 (SC0010@0xd1f) … (11 writes, SC0000 to SC0450). Saved. |
| `GS 0x349` | chapter_title | high | investigation | The chapter's title, set with chapter_label (SC0000@0xcd9: 開かれた扉; SC0010@0xd24: 集いし者). Saved. |
| `GS 0x34a` | current_place_name | med | investigation | The place's name: FIELD@0x0 copies the stage's name into it, TOWN@0x10 zone 1's name. Saved. |
| `GS 0x34d` | battle_condition_lines | high | investigation | The battle's condition lines: FIELD copies briefing_condition_lines here when a battle starts (FIELD@0x1e2..0x1f0), SC2050 writes them directly (SC2050@0x88e2..0x88fb); AIM@0x39b and RESULT@0x695 read them. Saved, below the string prefix. |
| `GS 0x353` | battle_snapshot_condition_lines | high | investigation | The copy of battle_condition_lines in the battle snapshot (FIELD@0xd323..0xd331), put back by the restore (FIELD@0xd60d). Saved, below the string prefix. |
| `GS 0x35a` | adv_speaker_name | high | investigation | The name the page draws: CONFIG copies the name form character_name_forms[adv_speaker_id][adv_speaker_name_form] into it, or ？？？？ (CONFIG@0x6ee..0x701), and shows it in text box 2 (@0x70b). The first string above the saved prefix. Not saved. |
| `GS 0x515` | scene_titles | high | investigation | SCINIT: the scene's title (プロローグ, 初日終了、二日目開始, 継授の譜 …), the same as in its comment; SELSTAGE shows it in its list (SELSTAGE@0xfba). Not saved (above the string prefix, 0x35a). |
| `GS 0x2c25` | music_titles | high | investigation | MUINIT: the track's title (『神託のConductor』 …). No script reads it by a base. Not saved. |
| `GS 0x2c89` | room_guide_lines | high | investigation | EUINIT: three lines a page, GS[0x2c89 + 30 x guide + 3 x page + line] (ＥＵ－ＲＯＯＭへ, ……いらっしゃい。, ……暑い。 …); ROOM draws the three when the first is not empty (ROOM@0x7b8..0x917). Not saved. |
| `GS 0x2db5` | battle_info_names | high | investigation | BIINIT: the topic's name (ユニットの移動, 近接攻撃, クエスト報酬 …); INFOBA lists each topic with a name (INFOBA@0xa12..0xa33, @0xd44). Not saved. |
| `GS 0x2e19` | glossary_titles | high | investigation | VIINIT: the entry's title with its category in brackets, 【用語】二つの回廊の終わり, 【神名】 …, 【種族】 …, 【地名】 …, 【情報】 …; the glossary lists an entry with one (INFO@0x242; INFOVO@0x88c) and shows ？？？？ for a closed one (INFOVO@0xc03). Not saved. |
| `GS 0x3201` | glossary_lines | high | investigation | VIINIT: the entry's ten lines, line 0 the heading (『ディル＝リフィーナ』); INFOVO@0xdca draws a line whose conditions hold. Not saved. |
| `GS 0x5911` | profile_names | high | investigation | CIINIT: the full name, エルバラード・ハイオン …; the book lists a profile whose name is not empty (INFO@0x344; INFOCH@0xd62). Not saved. |
| `GS 0x5cf9` | profile_lines | high | investigation | CIINIT: the profile's eight lines (INFOCH@0x1609), each behind profile_line_conditions: line 0 the race (種族：人間), line 1 the faith (信仰：バリハルト), line 2 empty, lines 3..7 the description. Not saved. |
| `GS 0x7c39` | character_form_names | high | investigation | CFINIT, keyed by character id: the names of the forms in columns 1..13, 通常Ａ, 通常Ｂ, 裸 …; the 人物 book offers forms 1..13 whose name is not empty (INFOCH@0xf4a..0xf80). $1$CFINIT adds タオル to character 1 in column 9 and two forms to 61. The table's leader, 20 a character. Not saved. |
| `GS 0xca59` | fate_texts | high | investigation | FTINIT: the fate's text, 神の戒土の後継者候補となった …; SETFATE works only on fates with one (SETFATE@0x1d), and INFOFT lists and draws it (INFOFT@0x7f6, @0xca4). Not saved. |
| `GS 0xce41` | fate_chapters | high | investigation | FTINIT: the chapter the book files the fate under, 序章 … 九章, 終章, 親睦, ＥＸ, ＡＰ１ (INFOFT@0xc5e). Not saved. |
| `GS 0xd229` | character_name_forms | high | investigation | CNINIT: the speaker's name forms; form 0 the name, forms 1..3 what the page calls the speaker before (ラヴィリエ's 1 is 赤い髪の女性). The page draws column adv_speaker_name_form (CONFIG@0x6ee); HISTORY@0x13aa. 171 scripts read it. Not saved. |
| `GS 0x110a9` | voice_setting_labels | high | investigation | CVINIT: the name, the epithet shown before the character is heard (故郷を飛び出した研究者, or ？？？？) and the voice actor (CONFIG4@0x1894, @0x1b1a, @0x1b64). Not saved. Columns: 0=name, 1=label_before_heard, 2=voice_actor. |
| `GS 0x13f89` | character_names | high | investigation | CNINIT: the name the lists and screens draw (DRAWUNPARAM@0xf36, EQUIP@0x1dbd, FELLOW@0x1267, INFOUN@0x15a4, ORGANIZE@0x20af). Not saved. |
| `GS 0x14f29` | character_full_names | high | investigation | CNINIT: the full name; it differs from character_names on 4 ids (40 ブラックエウシュリーちゃん, 81 ノエリア（竜化）). EDUCATE@0x1144 and ENROLL@0x1e25 draw it. Not saved. |
| `GS 0x15ec9` | character_description_lines | high | investigation | CNINIT: three description lines (DRAWUNPARAM@0xf74). Not saved. |
| `GS 0x18da9` | skill_names | high | investigation | SKINIT: the skill's name, each record's first write (ディー＝フラシュエット, ロゼ＝キャヴァリエル改, 疾風三連撃). INFOSK, EQUIP, SHOP, DRAWSKTIP, ENROLL (@0x2457) and FIELD draw it. Not saved. |
| `GS 0x19d49` | skill_description_lines | high | investigation | SKINIT: two description lines a skill (『突剣』による移動近接攻撃 …), GS[0x19d49 + 2 × skill + line]; DRAWSKTIP@0x170. The second often names the ZOC the skill gives. Not saved. |
| `GS 0x1bc89` | element_names | high | investigation | AFINIT: the element names 0..4: 無 地 水 風 火. A skill's attack element, a terrain's element (LAINIT's G[0x35c0ec]) and a unit's G[0x99480] are these ids. No script reads the names. Not saved. |
| `GS 0x1bc93` | god_names | high | investigation | AFINIT: the god names 1..17: バリハルト, マーズテリア, アーライナ … デルシナス, and 神の戒土 (17). No script reads them. Not saved. |
| `GS 0x1bcf7` | race_names | high | investigation | AFINIT: the race names 1..15: 人間, 亜人, 鬼族 … 魔神, 一般; the race supports 1981..1996 match them in order. No script reads the names. Not saved. |
| `GS 0x1bd5b` | zoc_pattern_texts | high | investigation | AFINIT: the ZOC patterns' texts 1..11 (周囲1周分6マスにＺＯＣ発生 for pattern 1). No script reads them. Not saved. |
| `GS 0x1bdbf` | world_place_names | high | investigation | ZOINIT: the place's name (終の御祠, デナスの森, ネリオス山岳地帯 …); the zones have one, and so do hex 281 and the first append's hexes (the second append's two have none). TOWN@0x4..0x10 copies zone 1's into current_place_name; INFOLG@0x6f1 shows it. Not saved. |
| `GS 0x1c1a7` | quest_titles | high | investigation | QUINIT: the title (初回クリア …); a quest exists when it has one (CHECKCONTRACT@0x1d). Not saved. |
| `GS 0x1c58f` | quest_descriptions | high | investigation | QUINIT: the description line (適性試験区域Ａの勝利条件を達成 …), shown by INFOQU@0xb9a, SELSTAGE@0x18bf and ALLMAP@0x297a. Not saved. |
| `GS 0x1c977` | town_site_names | med | investigation | SIINIT: the site's name (終の御祠を出る, 神の戒土の部屋, 教室; 21 神玉交換所). No script reads it. Not saved. |
| `GS 0x1c995` | shop_keeper_lines | high | investigation | SHINIT: the keeper's two messages of three lines, drawn as GS[0x1c995 + 3 x message + line] (SHOP@0x179b, @0x18ab); shop 2 leaves two lines empty. Cleared by SHINIT@0x677..0x690. Not saved. |
| `GS 0x1c99b` | land_names | high | investigation | LAINIT: the land's name (断崖, 絶壁, 橋; the first append adds 26 温泉), shown by STATUS@0x667. Not saved. |
| `GS 0x1c9ff` | object_kind_names | high | investigation | OBINIT: the object's name (スタート地点①, 神力石, 木の宝箱 …), shown by STATUS@0x89a. Not saved. |
| `GS 0x1cde7` | object_kind_descriptions | high | investigation | OBINIT: three description lines (神力を回復する石 …), shown by STATUS@0x8c4..0x8f7. Not saved. |
| `GS 0x1d99f` | deployment_names | med | investigation | USINIT, by slot: the unit's name (エルバラード, 罪深いゴブリン, コリドーラ; 280 names). No script reads the array. Not saved. |
| `GS 0x1d9d1` | stage_names | high | investigation | STINIT: the stage's name (適性試験区域Ａ …): FIELD@0x0 copies it into current_place_name; AIM, INFOLG, INFOQU and SELSTAGE show it. Not saved. |
| `GS 0x1ddb9` | briefing_advice_lines | high | investigation | AIINIT: the advisor's four lines of advice, drawn 0x21 apart from y 0x13 (BRIEF@0xb97). Above the string prefix, so not saved. |
| `GS 0x1ddbd` | briefing_condition_lines | high | investigation | AIINIT: the stage's condition lines, two blocks of three drawn as GS[0x1ddbd + 3 x block + line] (BRIEF@0x7b8..0x84d): block 0 how it is won (全てのユニットの撃破), block 1 how it is lost (５０ターン経過). The stage state picks one of two sets (AIINIT@0x0..0x5d). Above the string prefix, so not saved; FIELD copies it into battle_condition_lines. |
| `GS 0x34e` | — | med | auto-shape | string-table (written by SC2050) |
| `GS 0x34f` | — | med | auto-shape | string-table (written by SC2050) |
| `GS 0x350` | — | med | auto-shape | string-table (written by SC2050) |
| `GS 0x351` | — | med | auto-shape | string-table (written by SC2050) |
| `GS 0x352` | — | med | auto-shape | string-table (written by SC2050) |
| `GS 0x437` | — | med | auto-shape | string-table (written by SC0450) |
| `GS 0x514` | — | med | auto-shape | string-table (written by SAVE) |
| `GS 0x516` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x517` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x51f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x520` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x521` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x522` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x547` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x548` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x549` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x54a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x579` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x57a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x57b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x57c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x57d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x5ab` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x5ac` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x5ad` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x5dd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x5de` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x60f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x610` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x611` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x641` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x642` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x643` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x644` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x673` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6a5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6a6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6a7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6d7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6d8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6d9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6da` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6db` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6dc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6dd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6de` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6df` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6e1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6e2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6e3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6e4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x6e5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x709` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x70f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x710` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x713` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x714` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x8fd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x92f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x961` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x993` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x9f7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x9f8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x9f9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa29` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa2a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa2b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa2c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa2d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa2e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa5b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xa5c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xabf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xac9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaf6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xafa` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xafb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xafc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xafd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xafe` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xaff` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb00` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb01` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb02` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb03` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb04` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb05` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb06` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb07` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb08` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb09` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb23` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb24` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb25` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb26` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb27` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb28` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb29` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb2f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb30` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb31` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb32` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb33` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb34` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb35` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb55` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb56` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb57` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb58` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb59` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb5f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb60` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb61` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb62` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb63` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb64` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb65` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb66` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb67` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb68` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb69` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb6f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb87` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb88` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb89` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb8f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb90` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb91` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb92` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb93` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb94` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb95` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb96` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb97` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb98` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb99` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xb9f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xba0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xba1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xba2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xba3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xba4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbb9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbba` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbbb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbbc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbbd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbbe` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbbf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbc9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbca` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbcb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbcc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbeb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbec` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbed` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbee` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbef` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbf9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbfa` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbfb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbfc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbfd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xbfe` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc1d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc1e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc1f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc20` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc21` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc22` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc23` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc24` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc25` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc26` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc27` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc28` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc29` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc2f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc30` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc4f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc50` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc51` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc52` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc53` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc54` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc55` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc56` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc57` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc58` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc59` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc5f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc60` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc61` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc62` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc81` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc82` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc83` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc84` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc85` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc86` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc87` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc88` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc89` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc8f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xc90` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcb8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcbd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcbe` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcbf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcc9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcca` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xccb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xce5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xce6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xce7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xce8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xce9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcef` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcf0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xcf1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd17` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd18` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd19` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd1a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd1b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd1c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd49` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd4a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd4b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd7b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd7c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xd7d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xdad` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xdae` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xdaf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xddf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xde0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe11` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe12` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe43` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe75` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe76` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xe77` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xea7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xea8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xeb1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xeb2` | — | med | auto-shape | string-table (written by SCINIT) |
| `0xed9` | — | med | auto-shape | string-table (written by SCINIT) |
| `0xeda` | — | med | auto-shape | string-table (written by SCINIT) |
| `0xee3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xf0b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xf0c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xf6f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xf70` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0xf71` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1005` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10a5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10a6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10a7` | — | med | auto-shape | string-table (written by SCINIT) |
| `0x10a8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10cd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10ce` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10cf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10d9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x10ff` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1100` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1101` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1102` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1103` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1104` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1131` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1132` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1133` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1163` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1164` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1165` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1195` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1196` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1197` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1198` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1199` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11c7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11c8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11c9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11ca` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11f9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11fa` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11fb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x11fc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x122b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x125d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x125e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x125f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x128f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1290` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1291` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1292` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1299` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x129a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12c1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12c2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12c3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12c4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12c5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12cb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12cc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x12f9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1325` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1326` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1327` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1328` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1329` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x132a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x132b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1357` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1358` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1359` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x135a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x135b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1389` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x138a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x138b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x138c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13bb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13bc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13bd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13be` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13bf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13ed` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13ee` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x13ef` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x141f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1451` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1452` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1453` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1483` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1484` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1485` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1486` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1487` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1488` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1489` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x148a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x148b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x148d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x148e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x148f` | — | med | auto-shape | string-table (written by SCINIT) |
| `0x1490` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1497` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1498` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1499` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14b5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14b6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14b7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14b8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14b9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14ba` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14bb` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14bf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14c0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14c1` | — | med | auto-shape | string-table (written by SCINIT) |
| `0x14c2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14e7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14e8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14e9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x14ea` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x154b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x154c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x154d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x154e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15af` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15b0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15b1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15b2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15b3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15e1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15e2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15e3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15e4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x15e5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1613` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1645` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1646` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1647` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1677` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1678` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1679` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x167a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x167b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x167c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x167d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x167e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x168b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x168c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16a9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16aa` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16b3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16b4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16b5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16db` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16dc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16dd` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16de` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16df` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16e0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16e1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16e2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16e3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x16e4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x170d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x170e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x173f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1740` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1741` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1742` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1743` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17a9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17aa` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17d5` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17d6` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17d7` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17d8` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17d9` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17da` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17db` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x17dc` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1807` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1839` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x183a` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x183b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x186b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x186c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x186d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x186e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x186f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1870` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1871` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1872` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x187f` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1880` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x189d` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x189e` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18cf` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18d0` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18d1` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18d2` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18d3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x18d4` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1901` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1902` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1903` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1904` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1933` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1965` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1997` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1a73` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1a74` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1a75` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1a91` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1a92` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1ac3` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1b27` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1b8b` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x1b8c` | — | med | auto-shape | string-table (written by SCINIT) |
| `GS 0x2c26` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c27` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c28` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c29` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2a` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2b` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2c` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2d` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2e` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c2f` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c30` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c31` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c32` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c33` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c34` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c35` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c36` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c37` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c38` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c39` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3a` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3b` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3c` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3d` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3e` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c3f` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c40` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c41` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c42` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c43` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c44` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c45` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c46` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c47` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c48` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c49` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2c4a` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2caa` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cab` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cad` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cae` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2caf` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb0` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb1` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb2` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb3` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb4` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb5` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb6` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb7` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb8` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cb9` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cba` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cbb` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cc8` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ccb` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ccc` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ccd` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cce` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ccf` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd0` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd1` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd2` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd3` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd4` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd5` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd6` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd7` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd8` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cd9` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ce6` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ce9` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cea` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ceb` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cec` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2ced` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cee` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cef` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf0` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf1` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf2` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf3` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf4` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf5` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf6` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2cf7` | — | med | auto-shape | string-table (written by EUINIT) |
| `GS 0x2db6` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2db7` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2db8` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2db9` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dba` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dbb` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dbc` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dbd` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dbe` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dbf` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc0` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc1` | — | med | auto-shape | string-table (written by BIINIT) |
| `0x2dc2` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc3` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc4` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc5` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc6` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc7` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc8` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dc9` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dca` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dcb` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dcc` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dcd` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dce` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dcf` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd0` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd1` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd2` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd3` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd4` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd5` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd6` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2dd7` | — | med | auto-shape | string-table (written by BIINIT) |
| `GS 0x2e1a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e1b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e1c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e1d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e1e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e1f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e20` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e21` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e22` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e23` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e24` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e25` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e26` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e27` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e28` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e29` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e2f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e30` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e31` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e32` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e33` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e34` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e35` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e36` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e37` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e38` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e4c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e4d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e4e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e4f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e50` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e51` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e52` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e53` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e54` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e55` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e56` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e57` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e58` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e59` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e5a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e5b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e5c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e5d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e7e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e7f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e80` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e81` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e82` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e83` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e84` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e85` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e86` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e87` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e88` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e89` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e8a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2e8b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2eb7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2ee2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2ee3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2ee4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2ee5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x2ee6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x320b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x320c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x320d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x320e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x320f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3211` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3212` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3213` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3215` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3216` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3217` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3218` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3219` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x321f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3220` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3221` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3222` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3224` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3225` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3226` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3227` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3229` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x322a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x322b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x322d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x322e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x322f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3231` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3232` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3233` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3234` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3235` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3236` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3238` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3239` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x323f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3240` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3241` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3243` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3244` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3245` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3247` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3248` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3249` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x324a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x324b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x324d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x324e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x324f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3251` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3252` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3253` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3254` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3256` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3257` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3258` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x325b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x325c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x325d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x325e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3260` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3261` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3262` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3263` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3265` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3266` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3267` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3268` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3269` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x326b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x326c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x326d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x326f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3270` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3271` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3272` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3273` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3274` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3276` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3277` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3278` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3279` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x327a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x327b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x327d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x327e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x327f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3280` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3281` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3282` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3283` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3284` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3286` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3287` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3289` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x328f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3290` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3292` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3293` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3294` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3295` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3296` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3297` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3298` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3299` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x329a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x329c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x329d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32a9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ab` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ac` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ad` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32af` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32b8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ba` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32bb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32bc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32bd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32bf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32c9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ca` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32cb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32cc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32cd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32cf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32d9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32da` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32dd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32de` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32df` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32e9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ea` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32eb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32ef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32fa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32fc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32fd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x32fe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3300` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3301` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3302` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3305` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3306` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3307` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3309` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x330a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x330b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x330d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x330e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x330f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3310` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3311` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3312` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3313` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3315` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3316` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3317` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3319` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x331a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x331b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x331c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x331e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x331f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3320` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3323` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3324` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3326` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3327` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3329` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x332a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x332b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x332d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x332e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x332f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3330` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3332` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3333` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3334` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3335` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3336` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3337` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3338` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3339` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x333a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x333c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x333d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x333e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x333f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3340` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x33ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3400` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3402` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3403` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3404` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3405` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3406` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3407` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3408` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3409` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x340a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x340c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x340d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x340e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x340f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3410` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3411` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3412` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3413` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3414` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3416` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3417` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3418` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3419` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x341a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x341b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x341c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x341d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x341e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3420` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3421` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3422` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3423` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3424` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3425` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3426` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3427` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3428` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x342f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3430` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3431` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3432` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3434` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3435` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3436` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3437` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3438` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3439` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x343a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x343b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x343c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x343e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x343f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3440` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3441` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3442` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3443` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3444` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3445` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3446` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3448` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3449` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x344a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x344b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x344c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x344d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x344f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3450` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3452` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3453` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3454` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3455` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3456` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3457` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3458` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3459` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x345a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x345c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x345d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x345e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x345f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3460` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3461` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3463` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3464` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3466` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3467` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3468` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3469` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x346a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x346b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x346c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x346d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x346e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3470` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3471` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3472` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3473` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3474` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3475` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3476` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3477` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3478` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x347f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3480` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3481` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3482` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3484` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3485` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3486` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3487` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3488` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3489` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x348a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x348b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x348c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x348e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x348f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3490` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3491` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3492` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3493` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3494` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3495` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3496` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3498` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3499` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x349f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34a9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34aa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34ac` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34ad` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34af` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34b0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34b1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x34b2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35fa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35fc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35fd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35fe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x35ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3600` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3602` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3603` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3604` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3605` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3607` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3608` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3609` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x360a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x360c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x360d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x360e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x360f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3611` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3612` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3613` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3615` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3616` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3617` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3618` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3619` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x361a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x361b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x361c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x361d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x361e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3620` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3621` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3622` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3623` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3624` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3625` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3626` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3627` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3629` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x362f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3630` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3631` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3632` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3634` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3635` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3636` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3637` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3638` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3639` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x363a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x363b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x363c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x363e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x363f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3640` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3641` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3642` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3643` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3644` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3645` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3647` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3648` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3649` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x364a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x364b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x364c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x364d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x364e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3650` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3651` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3652` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3653` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3654` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3655` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3657` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3658` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x365f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3661` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3662` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3663` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3664` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3666` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3667` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3668` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x366b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x366c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x366d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x366f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3670` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3671` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3672` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3673` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3675` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3676` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3677` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3678` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x367a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x367b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x367c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x367e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37e7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37e8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ea` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37eb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ec` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37fa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37fc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37fd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x37ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3800` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3801` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3805` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3806` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3807` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3809` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x380f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3810` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3811` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3813` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3814` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3815` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3816` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3817` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3818` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3819` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x381a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x381b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x381c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x381e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x381f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3820` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3823` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3824` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3825` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3827` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3828` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3829` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x382a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x382b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x382c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x382d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x382e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3830` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3831` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3832` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3833` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3834` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3835` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3836` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39db` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39dc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39dd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39de` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39e9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ea` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39eb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ec` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39fa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39fc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39fe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x39ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a00` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a03` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a05` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a06` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a07` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a08` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a0a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a0b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x3a0c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5912` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5913` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5914` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5915` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5916` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5917` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5918` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x591c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x591d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x591e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x591f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5920` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5921` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5922` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5923` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5924` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5925` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5926` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5927` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5928` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5929` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x592f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5930` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5931` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5932` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5938` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5939` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x593f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5940` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5941` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5942` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5944` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5945` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5946` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x594e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d01` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d02` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d04` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d05` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d06` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d07` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d08` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d09` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d0a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d0c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d0d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d0e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d0f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d10` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d11` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d12` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d14` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d15` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d16` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d17` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d19` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d1a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d1c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d1d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d1e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d1f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d20` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d21` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d22` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d24` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d25` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d26` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d27` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d28` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d29` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d2a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d2c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d2d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d2e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d2f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d31` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d32` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d34` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d35` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d36` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d37` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d51` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d52` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d54` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d55` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d56` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d57` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d58` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d59` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d5a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d5c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d5d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d5e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d5f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d60` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d61` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d62` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d64` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d65` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d66` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d67` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d68` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d69` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d6a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d6c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d6d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d6e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d6f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d70` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d71` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d72` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d74` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d75` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d76` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d77` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d78` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d79` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d7a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d7c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d7d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d7e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d7f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d80` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d81` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d82` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d84` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d85` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d86` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d87` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d88` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d89` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d8a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d8c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d8d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d8e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d8f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d90` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d91` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d92` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d94` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d95` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d96` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d97` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d98` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d99` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d9a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d9c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d9d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d9e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5d9f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5da9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5daa` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dac` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dad` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dae` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5daf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5db9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dba` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dbc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dbd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dbe` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dbf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dc9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dca` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dcc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dcd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dce` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dcf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dd9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dda` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ddc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ddd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dde` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ddf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5de9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dea` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dec` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ded` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dee` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5def` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5df9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dfa` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dfc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dfd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dfe` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5dff` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e00` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e01` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e02` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e04` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e05` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e06` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e07` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e08` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e31` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e32` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e34` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e35` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e36` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e37` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e38` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e39` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e3a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e3c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e3d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e3e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e3f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e40` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e41` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e42` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e44` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e45` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e46` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e47` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e48` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e49` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e4a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e4c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e4d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e4e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e4f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e50` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e51` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e52` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e54` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e55` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e56` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e57` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e58` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e59` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e5a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e5c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e5d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e5e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e5f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e61` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e62` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e64` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e65` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e66` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e67` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e69` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e6a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e6c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e6d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e6e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e6f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e70` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e71` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e72` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e74` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e75` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e76` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e77` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e78` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e79` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e7a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e7c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e7d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e7e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e7f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e80` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e81` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e82` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e84` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e85` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e86` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e87` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e88` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e91` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e92` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e94` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e95` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e96` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e97` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e98` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e99` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e9a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e9c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e9d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e9e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5e9f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ea7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x5ee8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c4e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c4f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c50` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c51` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c52` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c53` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c54` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c55` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c62` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c63` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c64` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c65` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c66` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c67` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c68` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c69` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c6a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c6b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c6c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c6d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c6e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c76` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c77` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c78` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c79` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c8a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7c9e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7cb2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7cc6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7cc7` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d16` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d17` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d18` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d2a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d2b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d2c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d2d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d3e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d3f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d40` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d52` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d53` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d54` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d66` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d67` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d7a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d7b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d8e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d8f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7d90` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7da2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7da3` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7da4` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7db6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7db7` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dca` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dcb` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dcc` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dcd` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dce` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7dde` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ddf` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7df2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7df3` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7df4` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7df5` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e06` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e07` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e08` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e1a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e1b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e1c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e2e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e2f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e30` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e31` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e42` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e43` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e44` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e56` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e57` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e58` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e6a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e7e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e7f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e92` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e93` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7e94` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ea6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7eba` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ebb` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ece` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ecf` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f46` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f5a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f5b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f6e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f6f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f82` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f83` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f84` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f85` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f86` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f87` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f88` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f89` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f8a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f96` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7f97` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7faa` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fbe` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fbf` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fd2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fd3` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fe6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fe7` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7fe8` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x7ffa` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x800e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x800f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x8036` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x8037` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x8038` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x804a` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x804b` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x805e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x805f` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x8060` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x8061` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x828e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x82a2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x82b6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x82ca` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x82de` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0xca5a` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca5b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca8b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca8c` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca8d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca8e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xca8f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcabd` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcabf` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcac0` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcac1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcac2` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcac3` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcad1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcad2` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcae5` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcae6` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcae7` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcae8` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcae9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaef` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf0` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf2` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf3` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf4` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf5` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcaf6` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb03` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb04` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb05` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb17` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb21` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb22` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb23` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb24` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb25` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb26` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb27` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb53` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb54` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb55` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb56` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb57` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb58` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb59` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb5a` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb5b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb85` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb86` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb87` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb88` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb89` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb99` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9a` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9c` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcb9f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcba0` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbb7` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbb8` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbb9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbba` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbbb` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbcb` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbcc` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbe9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbea` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbfd` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbfe` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcbff` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc00` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc1b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc1c` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc1d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc1e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc2f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc4d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc4e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc4f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc50` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc51` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc52` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc75` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc76` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcc77` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce42` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce43` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce73` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce74` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce75` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce76` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xce77` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcea5` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcea7` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcea8` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcea9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceaa` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceab` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceb9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceba` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcecd` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcece` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcecf` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xced0` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xced1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xced7` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xced8` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xced9` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceda` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcedb` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcedc` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcedd` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcede` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceeb` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceec` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceed` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xceff` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf09` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0a` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0c` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf0f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf3b` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf3c` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf3d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf3e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf3f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf40` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf41` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf42` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf43` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf6d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf6e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf6f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf70` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf71` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf81` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf82` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf83` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf84` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf85` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf86` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf87` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf88` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcf9f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfa0` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfa1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfa2` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfa3` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfb3` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfb4` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfd1` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfd2` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfe5` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfe6` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfe7` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xcfe8` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd003` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd004` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd005` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd006` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd017` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd035` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd036` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd037` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd038` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd039` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd03a` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd05d` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd05e` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd05f` | — | med | auto-shape | string-table (written by FTINIT) |
| `GS 0xd22d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd22e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd231` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd232` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd235` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd236` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd237` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd239` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd23d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd241` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd245` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd255` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd256` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd259` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd25a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd25b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd25c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd25d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd25e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd261` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd265` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd266` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd269` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd26a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd26b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd26d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd271` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd272` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd275` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd276` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd277` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd279` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd27a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd27d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd27e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd281` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd282` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd285` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd286` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd289` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd28d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd28e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd291` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd295` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd296` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd299` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd29d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd29e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2a2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2c6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2c9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2ca` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2ce` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2cf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2d2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2d6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2d9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2da` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2dd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2de` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2f9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2fa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2fd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd2fe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd3b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd3bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd3d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd3d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd3d9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd79d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7ad` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xd7b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdac5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdac6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdac9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdacd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdad1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdad5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdad9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdadd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdaed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdd1d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdd1e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdd21` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdd25` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdde5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdde9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xdded` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xddf1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xe105` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xe106` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xe425` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xe429` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xe431` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xea65` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xea6d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed85` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed89` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed8d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed91` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed95` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed99` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xed9d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xeda1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xeda5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xeda9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xedad` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xedb1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xedb5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xf3c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xf6e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xf6e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xfded` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0xfdf1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10109` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1010d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10365` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10369` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10685` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x110ab` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ac` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ae` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110af` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110b9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ba` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110bb` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110bc` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110bd` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110be` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110bf` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c0` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110c9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ca` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110cb` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110cc` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110cd` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ce` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110cf` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d0` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110d9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110da` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110db` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110dc` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110dd` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110de` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110df` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e0` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110e9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ea` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110eb` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ec` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ed` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ee` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ef` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f0` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110f9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110fa` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110fb` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110fc` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110fd` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110fe` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x110ff` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11100` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11101` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11102` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11103` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11104` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11105` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11106` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11107` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11108` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11109` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110b` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110e` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1110f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11110` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11111` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11112` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11113` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11114` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11115` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11116` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11117` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11118` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11119` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111b` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111e` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x1111f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11120` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11121` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11122` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11123` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11124` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11125` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11126` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11127` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11128` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11129` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x13f8a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f8b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f8c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f8d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f8e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f8f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f90` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f94` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f95` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f96` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f97` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f98` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f99` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13f9f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fa9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13faa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fb9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fbc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fbd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fbe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fda` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fdb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fdc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fdd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fde` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13fee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13ff3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13ff4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x13ff5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14051` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14052` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1405b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1405c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1405d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140e8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x140ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14119` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1411a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1411b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14123` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14124` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14125` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14126` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14128` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1412d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1412e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1412f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14137` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14138` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14141` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14142` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1414b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1414c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1414d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1414e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14155` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14156` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14157` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1415f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14160` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14161` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14169` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1416a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1416b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1416c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1416e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14173` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14174` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14178` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1417d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1417e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1417f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14182` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14183` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141ee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x141f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14246` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14247` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14248` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14278` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14279` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1427a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1427b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142ac` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142b3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142b4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142be` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142c7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x142d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14340` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14341` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14371` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14372` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14373` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14374` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14375` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1437b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1437c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1437d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14385` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14386` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14387` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14388` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14389` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1438a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1438b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1438f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14390` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14399` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1439a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143a3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143a4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143ad` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x143ae` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14408` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14409` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1440b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14501` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1450b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1450c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14515` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14516` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14517` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14518` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1451f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14520` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14529` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14598` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1459a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145c9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145ca` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145cb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145cc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145ce` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145d3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145d4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145dd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145de` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145df` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145e0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145e8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145fb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x145fc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14605` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14606` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14660` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14661` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14662` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14663` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14664` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14665` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14666` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14667` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14668` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14669` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1466a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1466b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1466c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14691` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14692` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14693` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14694` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1469b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1469c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1469d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146af` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146b0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x146f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14759` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1475a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1475b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1475c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14763` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14764` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1476d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14777` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14778` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14781` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14782` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14783` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14784` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14785` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x147f0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14821` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14822` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1482b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14835` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14836` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1483f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14849` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1484a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1484b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1484c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1484d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14853` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x148b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x148b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x148e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x148f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x148fd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14907` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14908` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14909` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1490a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1490b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14911` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1491b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1491c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1491d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1491e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149b2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149b3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149b4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149cf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149d0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149d2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149d9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149da` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149db` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x149e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14a7a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14a7b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14b41` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14b42` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14bd8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14bd9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c09` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c0a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c0b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c0c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c13` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c14` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c18` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c1d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c27` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c28` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c31` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c32` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c3b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c3c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c45` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c46` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c47` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c4f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14c6e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ca0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f2f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f30` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f34` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f35` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f36` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f37` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f38` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f39` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f3f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f40` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f41` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f42` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f43` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f44` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f45` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f46` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f47` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f48` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f49` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f4a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f50` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f51` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f52` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f53` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f54` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f55` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f56` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f57` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f58` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f59` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f5a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f5c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f5d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f5e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f7a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f7b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f7c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f7d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f7e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f8c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f8d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f8e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f93` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f94` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14f95` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ff1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ff2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ffb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ffc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x14ffd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15086` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15087` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15088` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15089` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1508a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1508b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1508c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1508d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150c3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150c4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150c6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150c8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ce` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150cf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150d7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150d8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150f7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x150ff` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15100` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15101` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15109` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1510a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1510b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1510c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1510e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15113` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15114` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15118` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1511d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1511e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1511f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15122` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15123` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15150` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15151` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15152` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15153` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15154` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15155` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15156` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1515a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15181` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15182` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15183` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15184` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15185` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15186` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15187` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1518b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1518c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1518d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1518e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15195` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15196` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x151e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x151e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x151e8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15218` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15219` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1521a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1521b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15249` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1524a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1524b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1524c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15253` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15254` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15255` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1525d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1525e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15267` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15271` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x152e0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x152e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15311` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15312` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15313` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15314` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15315` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1531b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1531c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1531d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15325` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15326` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15327` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15328` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15329` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1532a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1532b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1532f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15330` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15339` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1533a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15343` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15344` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15345` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15346` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1534d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1534e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x153a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x153a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x153ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154ac` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154bf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154c0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x154c9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15538` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1553a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15569` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1556a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1556b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1556c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1556d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1556e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15573` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15574` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15575` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1557d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1557e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1557f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15580` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15581` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15587` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15588` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15589` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1558a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15591` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15592` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1559b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1559c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x155a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x155a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15600` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15601` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15602` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15603` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15604` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15605` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15606` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15607` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15608` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15609` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1560a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1560b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1560c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15631` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15632` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15633` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15634` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1563b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1563c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1563d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15645` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15646` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15647` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1564a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1564b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1564f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15650` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15659` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1565a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1565b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15696` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x156f9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x156fa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x156fb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x156fc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15703` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15704` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1570d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15717` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15718` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15721` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15722` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15723` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15724` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15725` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15790` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157c1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157c2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157cb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157d6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157df` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x157f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15858` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15859` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15889` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15893` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1589d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158bc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x158be` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15951` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15952` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15953` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15954` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1595b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15965` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1596f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15970` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15971` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15972` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15979` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1597a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1597b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15983` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15984` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15985` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15a1a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15a1b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ae1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ae2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15b78` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15b79` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ba9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15baa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bac` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bb3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bb4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bb8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bbd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bc7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bc8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bd1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bd2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bdb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bdc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15be5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15be6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15be7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15bef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15c0e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15c40` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ecc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ecd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ece` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ecf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ed9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eda` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15edb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15edc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15edd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ede` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15edf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ee0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eeb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15ef9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15efa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15efb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15efc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15efd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15efe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15eff` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f00` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f01` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f02` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f03` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f04` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f05` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f06` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f07` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f08` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f09` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f0f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f10` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f11` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f12` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f13` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f14` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f15` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f16` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f17` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f18` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f19` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f1f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f20` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f21` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f22` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f23` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f24` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f25` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f29` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f2a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f2b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f3e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f3f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f40` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f41` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f42` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15f43` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fbc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fbd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fbe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fbf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fc9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x15fca` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16121` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16122` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16123` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16124` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16125` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16126` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1613f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16140` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16141` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16142` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16143` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16144` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16145` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16146` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16147` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162ee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162ef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x162f7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16379` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1637f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16380` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16381` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16397` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16398` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16399` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1639f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163bc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163d8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x163f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1640f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16410` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16411` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16412` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16413` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16414` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16415` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16416` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16417` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16418` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16419` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1641a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1642d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1642e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1642f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16430` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16431` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16432` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16433` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16434` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16435` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1644b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1644c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1644d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1644e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1644f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16450` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16451` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16452` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16453` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16469` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1646f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16470` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16471` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16472` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16473` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16474` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16478` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16479` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1647a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16487` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16488` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16489` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1648a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1648b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1648c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16496` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16497` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16498` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164ac` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164ad` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x164b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1653e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1653f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16540` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16541` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16542` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16543` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16544` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16545` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16546` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16547` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16548` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16549` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1654f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16550` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16551` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16552` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1655c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1655d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1655e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165d9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165da` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165db` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165dc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165dd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165de` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165df` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165ef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165f9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x165fa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1660d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1660e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1660f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16610` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16611` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16612` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16700` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16701` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16702` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16703` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16704` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16705` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16706` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16707` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16708` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16796` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16797` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16798` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16799` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1679f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x167a0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x167a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16829` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1682f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16830` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16831` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16832` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16833` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16834` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16847` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16848` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16849` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1684f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16865` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16866` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16867` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16868` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16869` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1686a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16883` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16884` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16885` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x168a1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x168a2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x168a3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169ee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169ef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169f0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x169f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a81` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a82` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a83` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a84` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a85` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a86` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a87` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a88` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a89` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a8f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16a9f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aa7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16abd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16abe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16abf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ac9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16aca` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16acc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16acd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16acf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ad0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16adb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16adc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16add` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ade` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16adf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16ae0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16af9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16afa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16afb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16afc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16afd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16afe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b17` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b18` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b19` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b1f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b20` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b21` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b22` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b35` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b36` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b37` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b38` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b39` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16b3a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c46` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c47` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c48` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c49` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c4a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c4b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c4f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c50` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16c51` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f31` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f32` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f33` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f4f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f50` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f51` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f52` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f53` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f54` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f6d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f6e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f6f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f70` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f71` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f72` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f73` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f74` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f75` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f76` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f77` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f78` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f8b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f8c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f8d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f8e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f8f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16f90` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16fa9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16faa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x16fab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170f7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170f8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170fc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170fd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x170fe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17189` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1718f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17190` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17191` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17192` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17193` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17194` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17195` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17196` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17197` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17198` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17199` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1719a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171aa` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ac` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ad` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ae` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171af` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171c6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171c7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171c8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171c9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ca` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171cb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171cc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ce` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171cf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171d0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171d2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171d3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x171ee` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17201` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17202` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17203` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17204` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17205` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17206` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1721f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17220` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17221` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17222` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17223` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17224` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1723d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1723e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1723f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17240` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17241` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17242` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1734e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1734f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17350` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17351` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17352` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17353` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17354` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17355` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17356` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17357` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17358` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17359` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1735f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17360` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17361` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17362` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17363` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17364` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17365` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17366` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17367` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17368` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17369` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1736f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17370` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17371` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17372` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17373` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17374` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173ea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x173ff` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17400` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17401` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17402` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17403` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17404` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17405` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17406` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17407` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1741d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1741e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1741f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17420` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17421` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17422` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17423` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17424` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17425` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1742c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1742d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1742e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1742f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17430` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17431` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1743b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1743c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1743d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1743e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1743f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17440` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17459` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1745f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17460` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17461` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17510` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17511` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17512` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17639` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1763f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17640` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17641` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17642` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17643` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17644` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17657` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17658` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17659` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1765a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1765b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1765c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17675` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17676` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17677` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17693` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17694` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17695` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17696` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17697` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17698` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176bc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176be` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x176bf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x177fe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x177ff` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17800` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17891` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17892` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17893` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17894` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17895` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17896` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178af` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178b0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178ce` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178cf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178d0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178d1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178d2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178ec` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x178ed` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17909` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1790f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17910` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17911` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17912` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17913` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17914` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17915` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17916` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17917` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17927` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17928` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17929` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a56` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a57` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a58` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a59` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a5a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17a5b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17ae9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17aea` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b07` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b08` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b09` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b25` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b26` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b27` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b43` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b44` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b45` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b46` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b47` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b48` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b49` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b4f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b50` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b51` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b61` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b62` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b63` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b7f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b80` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b81` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b82` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b83` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b84` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b85` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b86` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b87` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b88` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b89` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17b8a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d41` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d42` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d43` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d44` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d45` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d46` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d47` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d48` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d49` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d4a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d4b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d4c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d5f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d60` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d61` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d7d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d7e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d7f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d9b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d9c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d9d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d9e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17d9f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17da6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17db9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dbb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dbc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dbd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dbe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dbf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dc0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dc1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dd7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dd8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dd9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dda` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17ddb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17ddc` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17ddd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17dde` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17ddf` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17f9c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17f9d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17f9e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17f9f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17fa0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x17fa1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x181f6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183b6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183b8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183b9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183ba` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x183bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18449` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1844f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18450` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18451` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18452` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18453` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18454` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18467` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18468` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18469` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1846a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1846b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1846c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18476` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18477` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18478` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18485` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18486` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18487` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184a8` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184c6` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184df` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184e0` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184e1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184e2` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184e4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184fd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184fe` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x184ff` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18500` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18501` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18502` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18503` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18504` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18505` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1851b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1851c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1851d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18578` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18579` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1857a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1860e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1860f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18610` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x18db4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18db5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18dbe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18dbf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18dc8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18dc9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ddc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18de6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18de7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18df0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18df1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e18` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e19` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e22` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e23` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e24` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e2c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e2d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e36` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e37` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e40` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e41` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e4a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e4b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e54` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e55` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e5e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e5f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e68` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e69` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e72` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e73` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e7c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e7d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e86` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e87` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e90` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e91` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e9a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18e9b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ea4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ea5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eaf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eb8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eb9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ec2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ecc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ecd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ee0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ee1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eea` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18eeb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f30` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f31` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f32` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f3a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f3b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f3c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f44` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f45` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f46` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f47` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18f48` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fa8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fa9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18faa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fb7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fbc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fbd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fbe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fbf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fc6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fc7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fc8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fc9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fcb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fd0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fd1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fd2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fd3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fda` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fdb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fdc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fdd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fe4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fe5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fe6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18fe7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ff8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ff9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ffa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x18ffb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19002` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19003` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19004` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19005` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1900c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1900d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19016` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19017` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19018` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19019` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19020` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19021` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19022` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19023` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19034` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19035` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19036` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19037` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19038` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1903e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1903f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19040` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19041` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19048` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19049` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1904a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19066` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19067` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19068` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1907a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1907b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1907c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19084` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19085` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19086` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19098` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19099` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1909a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1909b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190a2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190a4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190ae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x190b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1912e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1912f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19130` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19133` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19134` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19135` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19138` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19139` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1913a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1913d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1913e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1913f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19142` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19143` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19144` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19147` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19148` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19149` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1914c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19151` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19152` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19153` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19156` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19157` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19158` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1919c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1919d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191b0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191ba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191ce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191cf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191e2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191e4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191ec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191f6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x191f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19200` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19201` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19202` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19214` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19215` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19216` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1921e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1921f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19220` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19221` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19232` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19233` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19234` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1923c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1923d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19246` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19247` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19248` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19249` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19250` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19251` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19252` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19253` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1925a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1925b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1925c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19264` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19265` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19266` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19267` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19268` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19269` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19278` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19279` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1928c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1928d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19296` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19297` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x192a0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x192a1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x192a2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x192a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19322` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19323` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19324` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19325` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19327` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19328` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19329` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1932a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1932c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1932d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1932e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1932f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19330` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19331` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19332` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19333` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19334` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19335` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19336` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19337` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19338` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19339` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1933f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19340` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19341` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19342` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19343` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19344` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19345` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19346` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19347` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19348` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19349` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1934f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19350` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19351` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19352` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19353` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19354` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1935e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1935f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19360` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19361` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19362` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19386` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19387` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19388` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19389` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1938f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19390` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19391` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19392` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19393` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19394` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19395` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19396` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19397` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19398` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19399` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1939a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1939b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1939c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1939d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1939e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x193ea` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x193fe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19408` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19409` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19412` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19413` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1941c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1941d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1941e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1941f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19420` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19426` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19444` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1944e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19462` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19463` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19467` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19468` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19520` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19521` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19522` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19523` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19524` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19525` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19526` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19527` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19528` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19529` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1952f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19530` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19531` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19532` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19533` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19534` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19535` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19536` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19537` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19538` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19539` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1953a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19548` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19549` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19566` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19567` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19568` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19569` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1956a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1956c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1956d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1956e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1956f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19570` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19571` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19572` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19573` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19574` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19575` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1957a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1957b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19584` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1958e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1958f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19590` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19591` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19592` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19593` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19598` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19599` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1959a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1959b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1959c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1959d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195a2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195c0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195d4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195de` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195e4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195e8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ea` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195eb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195f2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x195f4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19606` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19642` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19643` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19644` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1964c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1964d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19656` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19657` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196aa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196b0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196b2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196c4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196cf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196d0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196d1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196d2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196d8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196d9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196da` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196db` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196dc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196e2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196e4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196e6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196f0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196f6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196f8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196f9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x196fa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19700` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19701` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19702` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1970a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1970b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1970c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1971e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1971f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19720` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19721` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19722` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19723` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19724` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19725` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19728` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19729` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1976e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1976f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19770` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19771` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19773` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19778` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19779` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19783` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19787` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1978c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19791` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197a0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197a1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197b4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x197b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19804` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19805` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19818` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1981d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19836` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19837` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19838` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19839` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1983a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19840` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19841` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19842` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19843` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19844` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1984a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1984b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1984c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1984d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x198fe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x198ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19900` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19901` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19903` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19904` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19905` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19906` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19962` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19963` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19964` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19965` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19966` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1996c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1996d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1996e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1996f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19970` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19976` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19977` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19978` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19979` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1997f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19980` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19981` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19982` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19983` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19984` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19985` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19986` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19987` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19988` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19989` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1998f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19990` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19991` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19992` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19993` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19994` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19995` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19996` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19997` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19998` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19999` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1999f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199aa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199b2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199be` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199d9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199da` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199db` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199dc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199dd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199de` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199df` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199ee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x199f8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a02` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a03` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a04` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a05` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a06` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a07` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a08` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a09` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a0f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a10` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a11` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a12` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a13` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a14` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a15` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a16` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a17` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a18` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a19` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a1b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a1c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a1d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a20` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a21` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a22` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a23` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a24` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a25` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a26` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a27` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a28` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a29` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a2f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a30` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a34` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a35` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a36` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a37` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a38` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a39` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a3f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a40` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a41` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a46` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a48` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a49` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a4f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a50` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a51` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a52` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a53` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a5c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a5d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a5e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a5f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a60` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a61` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a62` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a63` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a64` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a65` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a66` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a67` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a68` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a7f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a80` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a81` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a82` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a83` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a84` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a85` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a86` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a87` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a88` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a89` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a8e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a93` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a94` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a98` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a99` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19a9f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19aa9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ac0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b56` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b57` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b58` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b59` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b5a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b60` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b61` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b62` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b6a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b6b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b74` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b75` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b76` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b77` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b7e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b88` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b89` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b8a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b8b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b92` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b97` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b9c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19b9d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ba1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ba2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ba6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bb0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bb5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bbb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bbc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bbf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bc4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bc5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bc6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bc9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bd3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bd8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bd9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bda` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bdb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bdc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bdd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bde` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19bdf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19be0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19be1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ce6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ce7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d5f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d60` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d61` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d62` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d73` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d74` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d75` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d76` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d87` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d88` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d89` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19d8a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19daf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dc3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dc4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dc5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dc6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dd7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dd8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dd9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19dda` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e27` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e28` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e29` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e2a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e3b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e3d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e3e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e3f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e40` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e4f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e50` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e51` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e52` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e63` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e64` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e65` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e66` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e77` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e78` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e79` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e7a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e8b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e8c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e8d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e8e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19e9f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ea0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ea1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ea2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eb3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eb4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eb5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eb6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ec7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ec8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ec9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19edb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19edc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19edd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ede` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19eef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ef0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ef1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19ef2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f03` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f04` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f05` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f06` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f17` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f18` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f19` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f1a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f2b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f2c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f2d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f2e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f3f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f40` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f41` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f42` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f53` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f54` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f55` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f56` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f67` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f68` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f69` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f6a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f7b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f7c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f8f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f90` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f91` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19f92` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fb7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fb8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fb9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fcb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fcc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fcd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x19fce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a057` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a058` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a059` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a05a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a05b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a05c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a06b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a06d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a06e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a06f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a070` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a07f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a080` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a081` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a082` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a083` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a084` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a085` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a086` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a087` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a088` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a147` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a149` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a14b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a14c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a14d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a15b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a15c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a15d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a15f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a160` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a161` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a163` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a164` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a165` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a166` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a16f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a170` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a171` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a173` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a174` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a175` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a176` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a183` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a185` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a187` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a188` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a189` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a18b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a18d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a197` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a199` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a19b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a19c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a19d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1b0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1b2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1c4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1eb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1fb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1fc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a1ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a200` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a201` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a20f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a210` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a211` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a212` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a223` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a225` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a227` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a228` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a229` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a237` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a238` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a239` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a23b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a23c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a23d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a25f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a261` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a262` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a263` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a264` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a265` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a267` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a268` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a273` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a274` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a275` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a277` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a278` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a279` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a27a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a287` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a288` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a289` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a28b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a28c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2c8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2eb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2ec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2ee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2f0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a2ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a301` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a302` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a303` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a304` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a327` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a329` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a32a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a32b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a32d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a33b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a33d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a33f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a340` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a341` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a34f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a351` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a352` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a353` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a354` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a363` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a364` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a365` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a366` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a453` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a454` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a455` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a456` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a457` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a458` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a45d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a45e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a45f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a460` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a461` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a462` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a467` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a469` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a46b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a471` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a473` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a475` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a47b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a47d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a47f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a485` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a486` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a487` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a488` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a489` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a48a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a48f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a490` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a499` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a49a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a49b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a49c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a49d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a49e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a4a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a52f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a530` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a531` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a557` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a558` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a559` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a55a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a56b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a56d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a56e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a56f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a571` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a572` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a593` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a595` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a596` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5be` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5c0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5c2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5cf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5d1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5e4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5e6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5f8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5f9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5fb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a5fc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a61f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a621` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a622` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a623` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a624` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a633` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a635` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a636` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a637` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a638` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a639` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a65b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a65d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a65f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a660` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a66f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a670` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a671` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a672` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a683` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a685` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a686` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a687` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a689` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a68a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a697` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a699` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a69a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a69b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a69c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a69d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a69e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6ae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6b0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6c9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6ca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6e8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a6e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a70f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a710` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a711` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a712` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a723` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a725` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a726` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a737` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a739` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a73a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a73b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a73d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a73e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a83b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a83d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a83f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a841` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a845` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a846` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a847` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a848` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a849` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a84a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a84b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a84c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a84f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a851` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a853` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a855` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a856` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a857` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a858` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a859` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a85b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a85d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a85f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a860` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a861` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a862` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a863` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a864` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a865` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a866` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a867` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a869` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a86a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a86b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a86c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a86d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a86f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a870` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a871` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a872` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a873` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a874` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a875` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a876` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a877` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a879` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a87b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a87d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a87e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a87f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a880` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a881` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a883` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a884` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a885` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a887` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a888` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a889` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a88f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a890` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a891` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a892` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a893` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a894` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a895` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a897` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a899` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a89a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a89b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a89c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a89d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a89f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8a0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8ba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a8bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a903` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a904` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a905` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a906` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a907` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a908` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a909` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a90f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a910` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a911` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a912` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a913` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a914` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a915` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a916` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a917` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a918` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a919` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a91f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a920` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a921` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a922` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a923` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a924` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a925` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a926` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a927` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a928` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a929` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a92f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a930` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a931` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a932` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a933` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a934` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a9cb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a9cc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a9f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1a9f4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa07` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa08` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa09` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa0a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa1b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa1c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa1d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa1e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa2f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa30` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa31` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa32` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa33` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa34` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa35` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa36` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa37` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa38` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa43` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa44` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa7f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa80` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa93` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aa94` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aabb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aabc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aabd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aabe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aac5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aac6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aac7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aac8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac37` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac38` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac39` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac3f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac40` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac41` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac42` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac43` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac44` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac45` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac46` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac47` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac48` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac49` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac4f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac50` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac51` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac52` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac53` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac54` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac55` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac56` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac57` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac58` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac59` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac5f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac60` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac61` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac62` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac63` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac64` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac65` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac66` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac67` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac68` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac69` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac6a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac6b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac6c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac87` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac88` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac89` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ac8a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acc9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1accb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1accc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1accf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acd9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acda` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acdb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acdc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acdd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acde` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acdf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ace0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ace1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ace2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aceb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aced` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acee` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1acff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad00` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad13` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad14` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad15` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad16` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad17` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad18` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad19` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad1a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad1b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad1c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad1d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad1e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad27` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad28` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad29` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad2f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad30` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad31` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad32` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad3b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad3c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad3d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad3e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad45` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad46` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad4f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad50` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad51` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad52` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad53` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad54` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad63` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad64` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad77` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad78` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad8b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ad9f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ada0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ada1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ada2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adb3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adb4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adbd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adbe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adbf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adc9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adcb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adcc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adcd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1adcf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1add6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1addb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1addc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1addf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ade0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae03` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae04` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae7b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae7c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae7d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae7e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae7f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae80` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae8f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae90` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae91` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1ae92` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aea3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aea4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aea5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aea6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af43` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af44` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af45` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af46` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af47` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af48` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af49` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af4f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af50` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af57` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af58` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af59` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af5a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af5b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af5c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af6b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af6c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af6d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af6e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af6f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af70` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af7f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af80` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af81` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af82` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af83` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af84` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af93` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af94` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af95` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af96` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af97` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af98` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af99` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af9a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af9b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1af9c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afa7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afa8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afa9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afaa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afaf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afb0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afbb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afbc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afbd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afbe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afbf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afc0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afc1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afc2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afc3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afc4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afcf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afd8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afe9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afea` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afeb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1afec` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aff7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aff8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1aff9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1affa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1affb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1affc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b00b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b00c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b00d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b00e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b00f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b010` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b033` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b034` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b035` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b036` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b037` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b038` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b039` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b03a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b03b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b03c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b03d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b03f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b041` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b047` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b048` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b049` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b04a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0d9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0da` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0dd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0de` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0e8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0ea` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b0fe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b105` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b106` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b10f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b110` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b119` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b11a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b137` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b138` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b139` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b13a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b141` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b142` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b143` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b144` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b15f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b160` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b161` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b162` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b163` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b165` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b1ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b200` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b201` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b227` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b228` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b231` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b232` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b263` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b265` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b267` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b269` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b26b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b277` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b278` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b279` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b27f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b280` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b28b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b28d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b28f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b291` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3f9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3fa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3fe` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b3ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b400` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b401` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b402` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b403` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b404` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4cf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4d1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4d3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4d7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4e9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4eb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4f1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4f5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4f9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4fb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b4ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b501` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b503` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b505` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b507` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b509` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b50b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b50d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b50f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b511` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b513` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b515` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b517` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b519` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b51b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b51d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b51f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b521` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b523` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b525` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b527` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b529` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b52b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b52d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b52f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b531` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b533` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b535` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b537` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b539` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b53b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b53d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b53f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b541` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b543` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b545` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b547` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b549` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b54b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b55b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b56f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b571` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b573` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b575` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b577` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b579` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b57b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b57d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b57f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b581` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b583` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b585` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b597` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b599` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b59b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b59d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b59f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5a1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5b3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5c9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5ca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5d3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5d7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5d9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5db` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5dd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5df` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5e1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5e7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5fb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b5ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b601` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b603` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b605` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b607` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b609` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b60b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b60d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b60f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b611` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b613` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b615` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b617` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b619` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b61b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b61d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b61f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b621` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b623` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b625` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b627` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b629` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b62d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b62f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b631` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b637` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b639` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b63b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b63d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b63f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b641` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b643` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b645` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b647` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b649` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b64b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b64d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b64f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b651` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b653` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b655` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b657` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b65f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b661` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b663` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b665` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b667` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b669` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b66b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b66d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b66f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b671` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b673` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b675` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b677` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b679` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b683` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b687` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b689` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b68b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b68d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b68f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b691` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b693` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b695` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b697` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b699` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b69b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b69d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6b3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6eb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6ed` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6ef` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6f1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6f5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6f7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6f9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6fb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6fd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b6ff` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b701` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b703` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b705` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b707` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b709` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b713` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b71d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b71e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b71f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b727` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b729` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b72b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b72d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b72f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b731` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b733` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b735` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b737` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b739` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b73b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b73d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b73f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b741` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b743` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b745` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b747` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b749` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b777` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8aa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8ba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8cb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8cc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8cd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8ce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8df` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8e1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8e3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8e5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8f3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b8f4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b907` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b908` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b909` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b90a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b90b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b90c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b90d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b90e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b91b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b925` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b92f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b931` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b932` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b939` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b93b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b93c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b943` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b944` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b94d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b957` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b961` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b962` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b96b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b96d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b96e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b96f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b975` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b976` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b97f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b981` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b982` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b983` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b984` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b989` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b98a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b99d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9aa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1b9b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1bbc3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1bbc4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1bbc5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1bbc6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1bc8a` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc8b` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc8c` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc8d` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc94` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc95` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc96` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc97` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc98` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc99` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9a` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9b` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9c` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9d` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9e` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bc9f` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bca0` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bca1` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bca2` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bca3` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bca4` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcf8` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcf9` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcfa` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcfb` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcfc` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcfd` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcfe` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bcff` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd00` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd01` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd02` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd03` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd04` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd05` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd06` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd5c` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd5d` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd5e` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd5f` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd60` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd61` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd62` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd63` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd64` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd65` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bd66` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x1bdc0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdc9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdca` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdcb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdcc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdcd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdce` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdcf` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdd9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdda` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bddb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bddc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bddd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bdde` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1bed8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x1c1a8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1a9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1aa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1ab` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1ac` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1bc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1bd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1be` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1bf` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1c5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1d9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1e9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1ea` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1f8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1f9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1fa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1fb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1fc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1fd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1fe` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c1ff` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c200` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c20c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c20d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c20e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c20f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c210` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c211` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c212` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c213` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c214` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c220` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c221` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c222` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c223` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c224` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c225` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c226` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c227` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c228` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c229` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c22a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c22b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c234` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c235` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c236` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c237` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c238` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c239` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c23a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c23b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c23c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c23d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c248` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c249` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c24f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c250` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c251` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c252` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c253` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c25c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c25d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c25e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c25f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c260` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c261` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c262` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c263` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c264` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c265` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c266` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c270` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c271` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c272` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c273` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c274` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c275` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c276` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c277` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c278` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c279` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c27a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c284` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c285` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c286` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c287` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c288` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c289` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c28a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c28b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c28c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c298` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c299` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c29f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2a0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2a1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2a2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2a3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ac` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ad` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ae` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2af` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2b5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2c9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2d4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2d5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2d6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2d7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2d9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2e8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2e9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ea` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2eb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ec` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ed` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ee` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2fc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2fd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2fe` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c2ff` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c300` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c301` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c302` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c303` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c304` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c305` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c306` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c310` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c311` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c312` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c313` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c314` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c315` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c316` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c317` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c318` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c319` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c31a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c31b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c324` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c325` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c326` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c327` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c328` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c329` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c32a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c32b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c338` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c339` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c33f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c340` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c341` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c34c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c34d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c34e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c34f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c350` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c351` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c352` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c353` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c354` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c355` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c356` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c357` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c360` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c361` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c362` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c363` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c364` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c365` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c366` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c367` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c368` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c369` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c36a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c374` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c375` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c376` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c377` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c378` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c379` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c37f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c388` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c389` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c38f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c390` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c391` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c39c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c39d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c39e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c39f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3a0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3a1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3a2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3a3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3b9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3c9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3ca` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3cb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3cc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3cd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3ce` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3d8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3d9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3da` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3db` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3dc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3dd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3de` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3df` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c3e9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c590` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c591` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c592` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c593` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c594` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5a9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5aa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5ab` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5ac` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5ad` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5b8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5b9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5ba` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5bb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5bc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5bd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5be` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5bf` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5c0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5c1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5cc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5cd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5ce` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5cf` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5d0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5d1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5d2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5e8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5f9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5fa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5fb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c5fc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c608` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c609` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c60f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c610` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c611` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c612` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c613` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c61c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c61d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c61e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c61f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c620` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c621` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c622` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c623` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c624` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c625` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c630` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c631` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c632` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c633` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c634` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c635` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c636` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c637` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c638` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c639` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c63a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c63b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c644` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c645` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c646` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c647` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c648` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c649` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c64a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c64b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c64c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c64d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c64e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c658` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c659` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c65f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c660` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c661` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c662` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c66c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c66d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c66e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c66f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c670` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c671` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c672` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c673` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c674` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c680` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c681` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c682` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c683` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c684` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c685` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c686` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c687` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c688` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c689` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c68a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c68b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c694` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c695` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c696` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c697` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c698` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c699` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c69a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c69b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c69c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c69d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6a8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6a9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6aa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ab` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ac` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ad` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ae` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6af` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6b0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6b1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6bc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6bd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6be` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6bf` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6c1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6d6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6e9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ea` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6eb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ec` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ed` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ee` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6f8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6f9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6fa` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6fb` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6fc` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6fd` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6fe` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c6ff` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c700` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c701` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c702` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c703` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c70c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c70d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c70e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c70f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c710` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c711` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c712` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c713` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c720` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c721` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c722` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c723` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c724` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c725` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c726` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c727` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c728` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c729` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c734` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c735` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c736` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c737` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c738` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c739` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c73f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c748` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c749` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c74f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c750` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c751` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c752` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c75c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c75d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c75e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c75f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c760` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c761` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c762` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c763` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c764` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c765` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c766` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c767` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c770` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c771` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c772` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c773` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c774` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c775` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c776` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c777` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c778` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c779` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c784` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c785` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c786` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c787` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c788` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c789` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c78a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c78b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c798` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c799` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79a` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79b` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79c` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79d` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79e` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c79f` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7a0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7a1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7ac` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7ad` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7ae` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7af` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7b6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c2` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c3` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c4` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c5` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c6` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c7` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c8` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7c9` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7ca` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7cf` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7d0` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c7d1` | — | med | auto-shape | string-table (written by QUINIT) |
| `GS 0x1c978` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c979` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97a` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97b` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97c` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97d` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97e` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c97f` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c980` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c981` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c982` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c983` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c98c` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c98d` | — | med | auto-shape | string-table (written by SIINIT) |
| `GS 0x1c996` | — | med | auto-shape | string-table (written by SHINIT) |
| `GS 0x1c997` | — | med | auto-shape | string-table (written by SHINIT) |
| `GS 0x1c998` | — | med | auto-shape | string-table (written by SHINIT) |
| `GS 0x1c999` | — | med | auto-shape | string-table (written by SHINIT) |
| `GS 0x1c99a` | — | med | auto-shape | string-table (written by SHINIT) |
| `GS 0x1c99c` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c99d` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9a6` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9b0` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9b1` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9b2` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9b3` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9b4` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9ba` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9bb` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9bc` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9bd` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9c4` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9c5` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9ce` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9cf` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9d8` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9d9` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9da` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9e2` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1c9f6` | — | med | auto-shape | string-table (written by LAINIT) |
| `GS 0x1ca00` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca01` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca02` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca03` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca04` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca0a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca0b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca64` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ca6e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cac8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb2c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb2d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb2e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb36` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb37` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb38` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb39` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb3f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb40` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb41` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb90` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb91` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb92` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb93` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb94` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb95` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb96` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb97` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb98` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb99` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cb9f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cba9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbae` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbb8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbb9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbba` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbbb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbbc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbbd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbbe` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbce` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbd6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbd7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbd8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbd9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbda` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbdb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbdc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbe0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbe1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbe2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbea` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbeb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbec` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbf9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbfa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbfb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbfc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbfd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbfe` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cbff` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc00` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc01` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc02` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc03` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc04` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc05` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc06` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc07` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc08` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc09` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc0f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc10` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc11` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc12` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc13` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc14` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc15` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc16` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc17` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc18` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc19` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc1f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc20` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc21` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc22` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc23` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc24` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc25` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc26` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc27` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc28` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc29` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc2a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc2b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc2c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc2d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc2e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc30` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc31` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc32` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc33` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc34` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc35` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc36` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc37` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc38` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc39` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc3f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc40` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc41` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc42` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc43` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc44` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc45` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc46` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc47` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc4e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc4f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc58` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc59` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc5f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc60` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc62` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc63` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc6c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc6d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc76` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc77` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc78` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc79` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc7a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc7b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc80` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc81` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc82` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc84` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc85` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc86` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc8f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc90` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc91` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc92` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc93` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc94` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc95` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc96` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc97` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cc98` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd20` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd21` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd22` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd23` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd24` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd25` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd52` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd53` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd54` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd55` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd56` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd57` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd58` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd59` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd5f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd60` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd61` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd62` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd63` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd64` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd65` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd66` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd67` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd68` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd69` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cd6f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ce08` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ce09` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ce0b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1ce0c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cf16` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cf17` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cf34` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cf35` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1cf36` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d042` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d043` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d16e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d16f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d171` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d172` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d174` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d175` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d18c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d18d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d18f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d190` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d192` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d193` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d195` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d196` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d198` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d199` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d19b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d19c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d19e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d19f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1a8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1aa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1ab` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1ad` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d1ae` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d29a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d29b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d29d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d29e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2a9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2aa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2ac` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2ad` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2af` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2b9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2bb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2bc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2be` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2bf` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2c8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2ca` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2cb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2cd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2ce` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2d9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2da` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2dc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2dd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2df` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2e0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2e2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2e3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2e5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2e6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2f4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d2f5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d312` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d313` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d315` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d316` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d318` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d319` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d31b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d31c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d31e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d31f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d321` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d322` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d324` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d325` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d354` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d355` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d36c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d36d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d36f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d370` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d372` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d373` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d375` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d376` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d378` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d379` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d37b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d37c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d37e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d37f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d38a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d38b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d38d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d38e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d390` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d391` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3a8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3a9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ab` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ac` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ae` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3af` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3c6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3c7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3c9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ca` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3cc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3cd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3cf` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3d9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3db` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3dc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3de` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3df` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3e8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ea` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3eb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ed` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ee` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3f9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3fa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3fc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3fd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d3ff` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d400` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d402` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d403` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d405` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d406` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d408` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d409` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d40b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d40c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d40e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d40f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d411` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d412` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d414` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d415` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d417` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d418` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d41a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d41b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d41d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d41e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d420` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d421` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d423` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d424` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d426` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d427` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d429` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d42a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d42c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d42d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d42f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d430` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d432` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d433` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d435` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d436` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d438` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d439` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d43b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d43c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d43e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d43f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d441` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d442` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d444` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d445` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d447` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d448` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d44a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d44b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d44d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d44e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d450` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d451` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d453` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d454` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d456` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d457` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d459` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d45a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d45c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d45d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d45f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d460` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d462` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d463` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d465` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d466` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d468` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d469` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d46b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d46c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d46e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d46f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d471` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d472` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d474` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d475` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d47a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d47b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d47d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d47e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d480` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d481` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d483` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d484` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d486` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d487` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d489` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d48a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d48c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d48d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d48f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d490` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d492` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d493` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d495` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d496` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d498` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d499` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d49b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d49c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d49e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d49f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4a8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4aa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4ab` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4ad` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4ae` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4b9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4ba` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4bc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4bd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4bf` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4c0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4d4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4d5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4d7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4d8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4f9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4fb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4fc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4fe` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d4ff` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d501` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d502` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d504` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d505` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d507` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d508` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d50a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d50b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d510` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d511` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d52e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d52f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d531` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d532` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d54f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d550` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d552` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d553` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d555` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d556` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d558` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d559` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d59a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d59b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d59d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d59e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5a9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d5aa` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d74a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d74b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d74d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d74e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d750` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d751` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d753` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d754` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d756` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d757` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d759` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d75a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7e9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7ea` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7ec` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7ed` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7ef` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7f0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7f2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7f3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7fb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7fc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7fe` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d7ff` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d810` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d811` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d813` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d814` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d816` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d817` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d819` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d81a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d81c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d81d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d81f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d820` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d822` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d823` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d825` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d826` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d828` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d829` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d82b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d82c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d82e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d82f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d831` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d832` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d834` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d835` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d837` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d838` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1d9a0` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9a1` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9a2` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9a3` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9a4` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9aa` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ab` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ac` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ad` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ae` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9af` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b0` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b1` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b2` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b3` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b4` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b5` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b6` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b7` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b8` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9b9` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ba` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9bb` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9bc` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9bd` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9be` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9bf` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c0` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c1` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c2` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c3` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c4` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c5` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c6` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c7` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c8` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9c9` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9ca` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9cb` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9cc` | — | med | auto-shape | string-table (written by USINIT) |
| `GS 0x1d9dc` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9dd` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9de` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9df` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9e0` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9e6` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9e7` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9e8` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9e9` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9f0` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9f1` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9f2` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9fa` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9fb` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9fc` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1d9fd` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da04` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da05` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da06` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da0e` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da0f` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da18` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da19` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da1a` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da1b` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da1c` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da22` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da23` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da24` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da25` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da26` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da2c` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da2d` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da2e` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da2f` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da30` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da36` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da37` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da40` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da41` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da42` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da4a` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da4b` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da4c` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da54` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da55` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da56` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da5e` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da5f` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da64` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da68` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da69` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da6a` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da72` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da73` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da7c` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da7d` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da7e` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da7f` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da81` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da86` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da87` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da90` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da91` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da92` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da9a` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da9b` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1da9c` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daa4` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daa5` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daa6` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daa7` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daa8` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daaa` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daab` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daae` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daaf` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dab0` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dab8` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dab9` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daba` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dabb` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dac2` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dac3` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dac4` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dacc` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dacd` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dace` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dad6` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dad7` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dae0` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dae1` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dae2` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daea` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daeb` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daec` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daf4` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daf5` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daf6` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1dafe` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1daff` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db00` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db01` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db02` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db03` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db08` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db09` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1db0a` | — | med | auto-shape | string-table (written by STINIT) |
| `GS 0x1ddba` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddbb` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddbc` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddbe` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddbf` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddc0` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddc1` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddc2` | — | med | auto-shape | string-table (written by AIINIT) |
| `GS 0x1ddc4` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x1ddc5` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x1ddc6` | — | med | auto-shape | string-table (written by INIT2) |

## ui-toggle

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x5` | options_stored | high | investigation | Set once the options are in the shared profile: SYSTEM4 loads it (SYSTEM4@0x1ea) and runs LOADCONFIG when it is set, else INITCONFIG, then sets it to 1 and stores it (SYSTEM4@0x1f4..0x202). Saved, and kept in the shared profile. |
| `GS 0x34b` | message_font_name | high | investigation | The message font, ＭＳ 明朝 by default (INITCONFIG2). SYSTEM4 sets it with set-font (SYSTEM4@0x2af..0x2eb); CHECKCONFIG puts the default back when the saved one is not installed. Saved, and kept in the shared profile. |
| `GS 0x34c` | ui_font_name | high | investigation | The screens' font, ＭＳ ゴシック by default (INITCONFIG2; ROOM@0x81a sets it). CHECKCONFIG puts the default back when the saved one is not installed. Saved, and kept in the shared profile. |
| `0x365c` | voice_mute_switches | high | investigation | A mute switch per voice setting, 4000 cells cleared at once and stored (INITCONFIG4@0x0..). A page plays the speaker's voice only while its cell is 0 (ROOM@0x68b..0x6b1 for the extras room's guide). Saved, and kept in the shared profile. |
| `0x46d7` | scene_over_map | high | investigation | 1 while a scene plays over the map: ALLMAP, FIELD and TOWN copy the scene's scene_on_map_flags cell into it (ALLMAP@0x2eab, FIELD@0x156c8, TOWN@0x108d). The scene pass then erases only the ADV range (SYSTEM4@0x373), and INIT2 rebuilds the map under it on a load (INIT2@0x2d5..0x302). Saved. |
| `0x4f43` | carry_over_saved | med | investigation | 1 once GAMECLEAR has stored a carry-over in the shared profile; GAMESTART tests it before it offers the carry-over (GAMESTART@0xec, @0x46d, @0x53e, @0x9e6; INFOFT@0xa84) and clears it when an append the profile saw is no longer mounted (GAMESTART@0x12..0x7b). Saved, and kept in the shared profile. |
| `0x4f46` | tutorial_kinds_off | med | investigation | A bit per tutorial kind, 0 by default (INITCONFIG1): TUTORIAL shows nothing when bit tutorial_kinds - 1 is set (check-bit, TUTORIAL@0x3b..0x50). CONFIG1 sets 0 or 7, all on or all off. Saved, and kept in the shared profile. |
| `0x4f47` | joystick_buttons | high | investigation | The eight joystick buttons SYSTEM4 maps (map-joystick-button, SYSTEM4@0x24c..0x26f), copied from an inline array 0, 3, 2, 1, 4, 5, 6, 7 on every root run (SYSTEM4@0x247). Only SYSTEM4 reads them. Saved, but rewritten on every root run. |
| `0x4f51` | confirm_save_load | high | investigation | 3 by default (INITCONFIG1): bit 1 asks ロードしますか？ before a load (SAVE@0xa94), bit 0 セーブしますか？ before a save (SAVE@0xb78); above 0, 削除しますか？ before a delete (SAVE@0xee0, @0x137b). Saved, and kept in the shared profile. |
| `0x4f52` | confirm_commands | high | investigation | 7 by default (INITCONFIG1): bit 0 asks タイトル画面に戻りますか？ (MENU@0x664, CONFIG2@0xedc), bit 1 探索を終了しますか？ (FIELD@0x1a25), bit 2 帰還しますか？ (FIELD@0xbf1d). Saved, and kept in the shared profile. |
| `0x4f54` | autosave_off | high | investigation | 0 by default (INITCONFIG1). ALLMAP autosaves (its comment オートセーブ実行, ALLMAP@0x4ff) only while it is 0 (ALLMAP@0x4ea). Saved, and kept in the shared profile. |
| `0x4f59` | message_window_colour | med | investigation | 0 by default (INITCONFIG2): the message window's colour (SYSTEM4@0x7ae). Saved, and kept in the shared profile. |
| `0x4f5a` | voice_continues_past_page | high | investigation | 1 by default (INITCONFIG3). While it is 0, a page's end stops voices 0 and 1 (SYSTEM4@0xaec, EXTRA@0x1764..0x1775). Saved, and kept in the shared profile. |
| `0x4f5b` | speaker_text_colour_mode | high | investigation | 1 by default (INITCONFIG2). 1: the text's effect colour is the speaker's voice_name_colors cell, by the speaker's voice setting or by sex (CHECKCONFIG@0x43..0x116, ROOM@0x830..0x8be); -1: white text with render mode 1 and offset 0; any other value keeps the default 0x3a3a3a. Saved, and kept in the shared profile. |
| `0x4f5c` | voice_name_colors | high | investigation | A text colour per voice setting: CVINIT's G[0x1898b3 + i], or -1 where that is 0, each stored (INITCONFIG4@0x0..0x68); INIT2 fills a -1 again when CVINIT has a colour (INIT2@0x26e..0x2d2). CHECKCONFIG and ROOM set the text colour from it (ROOM@0x8ad..0x8be). Saved, and kept in the shared profile. |
| `0xb23bb` | play_style | high | investigation | The play style: 0 スタンダード, 1 マニア (INFOFT@0xa5a); GAMESTART sets it (GAMESTART@0x455, @0x538). On 1 FIELD takes no battle snapshot (FIELD@0xd2e8..0xd2f6). Saved. |
| `0xb3e5c` | extras_room_active | high | investigation | Set by ROOM@0x0, the title's extras room: while it is set the scene pass and the scenes mark nothing seen (SYSTEM4@0x5e8..0x64f, SC0010@0xbf3), and the scenes test it ($1$SC6000@0x122, @0x280). Not saved. |
| `0x37a4eb` | skill_grant_stock_only | high | investigation | 1 while ENROLL (ENROLL@0x2d..0x32ad) or GAMESTART's carry-over (GAMESTART@0x545..0x756) runs: ADDMEDAL then only changes the stock, and neither marks the skill obtained or in the book nor has a linked character join (ADDMEDAL@0x52). Not saved. |
| `0x37bfa6` | debug_play_active | high | investigation | Set by DEBUGAM, DEBUGFIELD and DEBUGFIELD2 (@0x0), which TITLE runs (TITLE@0x69a, @0x6ad, @0x6c0): TOWN and ALLMAP skip the scene chain (TOWN@0x127, ALLMAP@0x47) and nothing is marked seen (SYSTEM4@0x5e8). Not saved. |

## unknown

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x6` | — | med | auto-shape | record-table[stride 5] |
| `0x420` | — | med | auto-shape | record-table[stride 5] |
| `0x83a` | — | med | auto-shape | record-table[stride 5] |
| `0x461a` | — | med | auto-shape | record-table[stride 3] |
| `0x1eda1` | — | med | auto-shape | record-table[stride 484] |
| `0x9504e` | — | med | auto-shape | record-table[stride 22] |
| `0x95232` | — | med | auto-shape | record-table[stride 22] |
| `0x95416` | — | med | auto-shape | record-table[stride 22] |
| `0x955fa` | — | med | auto-shape | record-table[stride 22] |
| `0x957de` | — | med | auto-shape | record-table[stride 22] |
| `0x95ba6` | — | med | auto-shape | record-table[stride 22] |
| `0x96944` | — | low | auto-shape | index/counter? |
| `0x9888b` | — | low | auto-shape | index/counter? |
| `0x9888d` | — | med | auto-shape | current-entity-index? |
| `0x9888f` | — | low | auto-shape | index/counter? |
| `0x99066` | — | med | auto-shape | record-table[stride 10] |
| `0x99fa2` | — | med | auto-shape | record-table[stride 3] |
| `0x9a038` | — | med | auto-shape | record-table[stride 7] |
| `0xb1f8f` | — | med | auto-shape | record-table[stride 22] |
| `0xb24c5` | — | med | auto-shape | record-table[stride 22] |
| `0xb26a9` | — | med | auto-shape | record-table[stride 22] |
| `0xb2ebf` | — | med | auto-shape | record-table[stride 22] |
| `0xb8cf6` | — | low | auto-shape | index/counter? |
| `0xb8d00` | — | low | auto-shape | index/counter? |
| `0xdcab9` | — | low | auto-shape | index/counter? |
| `0x188e27` | — | med | auto-shape | record-table[stride 3] |
| `0x239b48` | — | med | auto-shape | current-entity-index? |
| `0x36794e` | — | med | auto-shape | record-table[stride 2] |
| `0x373dd7` | — | med | auto-shape | record-table[stride 60] |
| `0x375547` | — | med | auto-shape | record-table[stride 30] |
| `0x3760ff` | — | med | auto-shape | record-table[stride 4] |
| `0x3762b1` | — | med | auto-shape | record-table[stride 22] |
| `0x376495` | — | med | auto-shape | record-table[stride 22] |
| `0x376679` | — | med | auto-shape | record-table[stride 22] |
| `0x376860` | — | low | auto-shape | index/counter? |
| `0x376861` | — | med | auto-shape | record-table[stride 22] |
| `0x376a45` | — | med | auto-shape | record-table[stride 22] |
| `0x376c29` | — | med | auto-shape | record-table[stride 22] |
| `0x376e0d` | — | med | auto-shape | record-table[stride 22] |
| `0x376ff1` | — | med | auto-shape | record-table[stride 22] |
| `0x3771d5` | — | med | auto-shape | record-table[stride 22] |
| `0x3773bb` | — | med | auto-shape | record-table[stride 22] |
| `0x37759f` | — | med | auto-shape | record-table[stride 22] |
| `0x377802` | — | low | auto-shape | index/counter? |
| `0x377806` | — | med | auto-shape | current-entity-index? |
| `0x3783cc` | — | med | auto-shape | record-table[stride 4000] |
| `0x37a434` | — | low | auto-shape | index/counter? |
