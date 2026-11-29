<!-- DO NOT EDIT -- generated from vm-map/globals-sankai.toml by tools/globals_build.py --build -->
# Global Variable Reference — sankai (generated)

5095 globals (717 curated, 4378 auto shape-inferred). Source of truth: `vm-map/globals-sankai.toml`.

## Tables

Open Maid Script tables (design spec §5.3): `table[record].field` is the field's array element.

### scene[10000]

Built by: `boot`.

SCINIT scenes keyed by scene number, 0 to 5734 (570 base, 16 from $1$SCINIT, 720 to 5725, 16 from $3$SCINIT, 730 to 5734): SCJUMP's rules queue one, SYSTEM4 plays its script. The played and seen cells are saved (scene_seen_flags also in the shared profile); the table itself is not.

| field | global | address | type |
|---|---|---|---|
| script | scene_script_ids | `0x351c14` | `int[10000]` |
| offer_context | scene_offer_contexts | `0x354324` | `int[10000]` |
| on_map | scene_on_map_flags | `0x359144` | `int[10000]` |
| played | scene_played_flags | `0x13b9` | `int[10000]` |
| seen | scene_seen_flags | `0x346e06` | `int[10000]` |

### cg_gallery_entry[3000]

Built by: `boot`.

CGINIT gallery entries keyed by entry id, 1 to 1120 (1109 to 1120 from $1$CGINIT): a CG, its thumbnail and save picture, its tab, page and place, and CGVIEWER's offsets; SETMEMOIR files the shown ones in cg_gallery_grid. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| pictures | cg_gallery_pictures | `0x362d84` | `int[3000][3]` | pictures |
| tab | cg_gallery_tabs | `0x3650ac` | `int[3000]` | |
| page | cg_gallery_pages | `0x365c64` | `int[3000]` | |
| slot | cg_gallery_slots | `0x36681c` | `int[3000]` | |
| view_offset_x | cg_view_offset_x | `0x3673d4` | `int[3000]` | |
| view_offset_y | cg_view_offset_y | `0x367f8c` | `int[3000]` | |
| alt_unlock | cg_gallery_alt_unlocks | `0x368b44` | `int[3000]` | |

### replay[360]

Built by: `boot`.

SPINIT scene replays keyed by 9 x page + slot (40 pages of 9; 48 set, pages 0 to 5 and 30): a replay script or a movie. replay_seen_flags is built by SETMEMOIR. Not saved.

| field | global | address | type |
|---|---|---|---|
| entry | replay_entries | `0x375669` | `int[360]` |
| kind | replay_kinds | `0x3757d1` | `int[360]` |
| seen | replay_seen_flags | `0x375964` | `int[360]` |

### music[100]

Built by: `boot`.

MUINIT music room tracks keyed by track id, 1 to 31: the resource that unlocks it, the BGM it plays, its title. Not saved.

| field | global | address | type |
|---|---|---|---|
| unlock | music_unlock_resources | `0x375acc` | `int[100]` |
| bgm | music_bgm_numbers | `0x375b30` | `int[100]` |
| title | music_titles | `GS 0x2cbb` | `string[100]` |

### option_item[4000]

Built by: `boot`.

OPINIT1 options screen items keyed by 100 x page + item (40 pages of 100; 57 set, pages 1 to 4, 6 to 13 and 31): the tab it shows on, its order, name and two help lines. The control and the slider's range are keyed 200 x page + item, in option_control. Which cell an item changes is CONFIG1's code, not the table's. Not saved.

| field | global | address | type |
|---|---|---|---|
| tab | option_item_tabs | `0x375c0a` | `int[4000]` |
| sort_code | option_item_sort_codes | `0x376baa` | `int[4000]` |
| name | option_item_names | `GS 0x2d1f` | `string[4000]` |
| descriptions | option_item_descriptions | `GS 0x3cbf` | `string[4000][2]` |

### option_control[8000]

Built by: `boot`.

OPINIT1's controls keyed by 200 x page + item (an option_item's page and item, the stride-200 half of the table): the control kind, the slider's picture row, lowest and highest value and step. Not saved.

| field | global | address | type |
|---|---|---|---|
| control | option_item_controls | `0x377b4a` | `int[8000]` |
| gauge_style | option_item_gauge_styles | `0x379a8a` | `int[8000]` |
| minimum | option_item_minimums | `0x37b9ca` | `int[8000]` |
| maximum | option_item_maximums | `0x37d90a` | `int[8000]` |
| step | option_item_steps | `0x37f84a` | `int[8000]` |

### option_page[40]

Built by: `boot`.

OPINIT2 options screen pages keyed by page, 1 to 13: the order CONFIG1 sorts the pages in. Not saved.

| field | global | address | type |
|---|---|---|---|
| order | option_page_orders | `0x38178a` | `int[40]` |

### tutorial[1000]

Built by: `boot`.

TUINIT tutorials keyed by tutorial id, 1 to 45: the text box's position. The text is TUMES's (tumes_chain_script_ids), the shown flag is saved and kept in the shared profile; the table itself is not saved.

| field | global | address | type |
|---|---|---|---|
| box_x | tutorial_box_x | `0x429b1c` | `int[1000]` |
| box_y | tutorial_box_y | `0x429f04` | `int[1000]` |
| shown | tutorial_shown_flags | `0x34c586` | `int[1000]` |

### tip[1000]

Built by: `boot`.

TIINIT tips keyed by tip id, 1 to 64, which INFOTU lists: sort key, picture, title and six text lines. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| sort_key | tip_sort_keys | `0x42934c` | `int[1000]` | |
| picture | tip_pictures | `0x429734` | `int[1000]` | pictures |
| title | tip_titles | `GS 0xe4b7` | `string[1000]` | |
| lines | tip_lines | `GS 0xe89f` | `string[1000][6]` | |

### character[1000]

Built by: `boot`.

CHINIT characters and CNINIT speakers keyed by character id (1..61 the story people and their other appearances 81..126, 220..921 monster and troop kinds; $1$ adds 41, $2$ 42 and 914..916, $3$ 40 and 43..49), with CVINIT's voice setting by character. Nothing of it is saved; the ADV page, the voice page and the strategy screens read it again each time.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | character_names | `GS 0x12b07` | `string[1000]` | |
| sort_key | character_sort_keys | `0x42cffd` | `int[1000]` | |
| sex | character_sexes | `0x42d3e5` | `int[1000]` | |
| full_name | character_full_names | `GS 0x1000f` | `string[1000]` | |
| name_forms | character_name_forms | `GS 0x103f7` | `string[1000][6]` | |
| history_pictures | character_history_pictures | `0x42a501` | `int[1000][2]` | pictures |
| base_character | character_base_characters | `0x42b0bc` | `int[1000]` | `character` |
| voice_setting | character_voice_settings | `0x42b4a4` | `int[1000]` | `voice_setting` |

### voice_setting[1000]

Built by: `boot`.

CVINIT voice settings keyed by setting id, 0 ナレーション to 24 アムドシアス ($1$CVINIT adds 24): the 設定 voice page's rows, their order, labels, sample voice and pictures, and the default name colour. Not saved; INITCONFIG4 copies the colours into voice_name_colors, kept in the shared profile, so a patched colour reaches a profile only where its colour is −1 or reset.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name_color | voice_setting_name_colors | `0x42acd1` | `int[1000]` | |
| character | voice_setting_characters | `0x42b88c` | `int[1000]` | `character` |
| sort_key | voice_setting_sort_keys | `0x42bc74` | `int[1000]` | |
| sample_voice | voice_setting_sample_voices | `0x42c05c` | `int[1000]` | |
| pictures | voice_setting_pictures | `0x42c444` | `int[1000][2]` | pictures |
| labels | voice_setting_labels | `GS 0x11b67` | `string[1000][3]` | |
| description | voice_setting_descriptions | `GS 0x1271f` | `string[1000]` | |

### class[10000]

Built by: `boot`.

CLINIT classes keyed by class id, 10 × character + k (11..9998; $1$ adds 10, $2$ 9, $3$ 24): the name, the character, the class change, the stats and their growth, the skill, the personality, pictures and voices. Not saved; SETUN works a unit out from it each time it builds one from the saved legion arrays, so a patch reaches saved legions.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | class_names | `GS 0x12eef` | `string[10000]` | |
| in_book | class_book_flags | `0x42d7ce` | `int[10000]` | |
| sort_key | class_sort_keys | `0x42fede` | `int[10000]` | |
| character | class_characters | `0x4325ee` | `int[10000]` | `character` |
| offer_requirement | class_offer_requirements | `0x434cfe` | `int[10000]` | |
| change_level | class_change_levels | `0x43740e` | `int[10000]` | |
| change_requirement | class_change_requirements | `0x439b1e` | `int[10000]` | |
| from_class | class_from_classes | `0x43c22e` | `int[10000]` | `class` |
| boss_number | class_boss_numbers | `0x43e93e` | `int[10000]` | |
| flag_1 | class_flags_1 | `0x44104e` | `int[10000]` | |
| flag_2 | class_flags_2 | `0x44375e` | `int[10000]` | |
| attack_type | class_attack_types | `0x445e6e` | `int[10000]` | |
| domain | class_domains | `0x44857e` | `int[10000]` | |
| panel_number | class_panel_numbers | `0x44ac8e` | `int[10000]` | |
| race | class_races | `0x44d39e` | `int[10000]` | |
| personality | class_personalities | `0x44faae` | `int[10000]` | `personality` |
| max_troops | class_max_troops | `0x4521be` | `int[10000]` | |
| battle_value | class_battle_values | `0x4548ce` | `int[10000]` | |
| min_level | class_min_levels | `0x456fde` | `int[10000]` | |
| base_level | class_base_levels | `0x4596ee` | `int[10000]` | |
| max_level | class_max_levels | `0x45bdfe` | `int[10000]` | |
| base_stats | class_base_stats | `0x45e50e` | `int[10000][9]` | |
| stat_growths | class_stat_growths | `0x47449e` | `int[10000][9]` | |
| edit_values | class_edit_values | `0x48a42e` | `int[10000][7]` | |
| recovery_values | class_recovery_values | `0x49b59e` | `int[10000][7]` | |
| party_cost | class_party_costs | `0x4ac70e` | `int[10000]` | |
| unread_flag | class_unread_flags | `0x4aee1e` | `int[10000]` | |
| skill | class_skills | `0x4b152e` | `int[10000]` | `skill` |
| skill_levels | class_skill_levels | `0x4b3c3e` | `int[10000][5]` | |
| boss_picture | class_boss_pictures | `0x4c4dae` | `int[10000]` | pictures |
| portraits | class_portraits | `0x4c74be` | `int[10000][6]` | pictures |
| battle_pictures | class_battle_pictures | `0x4d5f1e` | `int[10000][4]` | pictures |
| voices | class_voices | `0x4dfb5e` | `int[10000][19]` | |

### personality[100]

Built by: `boot`.

MNINIT personalities keyed by personality id (1..7, 13..18, 99), a class's personality: the name, the retreat threshold and values FIELD, UNRTN and SETPREY read. Not saved.

| field | global | address | type |
|---|---|---|---|
| name | personality_names | `GS 0x16a4f` | `string[100]` |
| side_values | personality_side_values | `0x515f64` | `int[100][6]` |
| gauge_threshold | personality_gauge_thresholds | `0x5161bc` | `int[100]` |
| retreat_thresholds | personality_retreat_thresholds | `0x516220` | `int[100][2]` |
| prey_values | personality_prey_values | `0x5162e8` | `int[100][3]` |
| prey_weights | personality_prey_weights | `0x516414` | `int[100][12]` |

### ship_type[100]

Built by: `boot`.

SBINIT ship types keyed by ship type id (1..96; $1$ adds 51, $2$ 52, $3$ 21 more): the name, the stats, the facilities it comes with, pictures and the battle map. Not saved; SETSHIP copies the stats and facilities into the saved ship and fleet cells, so a patch reaches a saved ship only when SETSHIP runs for it again.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | ship_type_names | `GS 0x18703` | `string[100]` | |
| sort_key | ship_type_sort_keys | `0x78f122` | `int[100]` | |
| value | ship_type_values | `0x78f1ea` | `int[100]` | |
| stats | ship_type_stats | `0x78f24e` | `int[100][8]` | |
| facility_kinds | ship_type_facility_kinds | `0x78f56e` | `int[100][8]` | `device` |
| facility_levels | ship_type_facility_levels | `0x78f88e` | `int[100][8]` | |
| resource_amounts | ship_type_resource_amounts | `0x78fbae` | `int[100][7]` | |
| kind | ship_type_kinds | `0x78fe6a` | `int[100]` | |
| routine_value | ship_type_routine_values | `0x78fece` | `int[100]` | |
| flag | ship_type_flags | `0x78ff32` | `int[100]` | |
| routine_params | ship_type_routine_params | `0x78ff96` | `int[100][20]` | |
| picture | ship_type_pictures | `0x790766` | `int[100]` | pictures |
| dock_picture | ship_type_dock_pictures | `0x7907ca` | `int[100]` | pictures |
| battle_pictures | ship_type_battle_pictures | `0x79082e` | `int[100][3]` | pictures |
| battle_map | ship_type_battle_maps | `0x79095a` | `int[100]` | |

### glossary[1000]

Built by: `boot`.

VIINIT entries of the glossary (INFOVO) keyed by entry id 1..107 ($1$ adds 103..106): the 海洋侯's requests and the terms, with a title, six lines, a picture and the scene-seen conditions of each line. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| sort_key | glossary_sort_keys | `0x3817b2` | `int[1000]` | |
| line_conditions | glossary_line_conditions | `0x381b9a` | `int[1000][36]` | |
| picture | glossary_pictures | `0x38a83a` | `int[1000]` | pictures |
| title | glossary_titles | `GS 0x5bff` | `string[1000]` | |
| lines | glossary_lines | `GS 0x5fe7` | `string[1000][6]` | |

### profile[1000]

Built by: `boot`.

CIINIT profiles of the 人物 book (INFOCH) and CFINIT's forms, both keyed by character id 1..61 ($1$ adds 41): the name, seven lines and their conditions, and up to 7 forms each with a book picture, a figure and up to 25 gallery pictures. Not saved; the book opens a profile once its character was heard.

| field | global | address | type | refers to |
|---|---|---|---|---|
| sort_key | profile_sort_keys | `0x38ac23` | `int[1000]` | |
| line_characters | profile_line_characters | `0x38b00b` | `int[1000][7]` | `character` |
| line_conditions | profile_line_conditions | `0x38cb63` | `int[1000][21]` | |
| name | profile_names | `GS 0x7757` | `string[1000]` | |
| lines | profile_lines | `GS 0x7b3f` | `string[1000][7]` | |
| form_names | character_form_names | `GS 0x9697` | `string[1000][20]` | |
| form_conditions | character_form_conditions | `0x391d6c` | `int[1000][60]` | |
| form_picture_offsets | character_form_picture_offsets | `0x3a07cc` | `int[1000][20]` | |
| form_pictures | character_form_pictures | `0x3a55ec` | `int[1000][20]` | pictures |
| form_gallery_pictures | character_form_gallery_pictures | `0x3aa40c` | `int[1000][500]` | pictures |
| form_figures | character_form_figures | `0x42452c` | `int[1000][20]` | pictures |

### map_event[1000]

Built by: `boot`.

CAINIT events of the world map's turn keyed by event id 1..806 ($1$ adds 31): the conditions MAP tests (side, fleet and class, chance, count, interval, turn, story flags), the effects (支配力, resources, an item, a joining class, a flag), and the picture, sound and message. Not saved; the counts and last turns are saved per event id in G[0x1fc723] and G[0x1fcb0b].

| field | global | address | type | refers to |
|---|---|---|---|---|
| title | map_event_titles | `GS 0x16e9b` | `string[1000]` | |
| messages | map_event_messages | `GS 0x17283` | `string[1000][3]` | |
| sort_key | map_event_sort_keys | `0x5f5354` | `int[1000]` | |
| side | map_event_sides | `0x5f573c` | `int[1000]` | |
| fleet_value | map_event_fleet_values | `0x5f5b24` | `int[1000]` | |
| class | map_event_classes | `0x5f5f0c` | `int[1000]` | `class` |
| fleet_condition | map_event_fleet_conditions | `0x5f62f4` | `int[1000]` | |
| control_change | map_event_control_changes | `0x5f66dc` | `int[1000]` | |
| resource_changes | map_event_resource_changes | `0x5f6ac4` | `int[1000][7]` | |
| item | map_event_items | `0x5f861c` | `int[1000]` | `item` |
| joining_class | map_event_joining_classes | `0x5f8a04` | `int[1000]` | `class` |
| set_flag | map_event_set_flags | `0x5f8dec` | `int[1000]` | |
| chance | map_event_chances | `0x5f91d4` | `int[1000]` | |
| max_count | map_event_max_counts | `0x5f95bc` | `int[1000]` | |
| interval | map_event_intervals | `0x5f99a4` | `int[1000]` | |
| place | map_event_places | `0x5f9d8c` | `int[1000]` | |
| first_turn | map_event_first_turns | `0x5fa174` | `int[1000]` | |
| flag_condition | map_event_flag_conditions | `0x5fa55c` | `int[1000]` | |
| min_value_1 | map_event_min_values_1 | `0x5fa944` | `int[1000]` | |
| min_value_2 | map_event_min_values_2 | `0x5fad2c` | `int[1000]` | |
| min_value_3 | map_event_min_values_3 | `0x5fb114` | `int[1000]` | |
| min_resources | map_event_min_resources | `0x5fb4fc` | `int[1000][7]` | |
| required_flags | map_event_required_flags | `0x5fd054` | `int[1000][3]` | |
| forbidding_flags | map_event_forbidding_flags | `0x5fdc0c` | `int[1000][3]` | |
| picture | map_event_pictures | `0x5fe7c4` | `int[1000]` | pictures |
| unread_value_1 | map_event_unread_values_1 | `0x5febac` | `int[1000]` | |
| draw_mode | map_event_draw_modes | `0x5fef94` | `int[1000]` | |
| picture_width | map_event_picture_widths | `0x5ff37c` | `int[1000]` | |
| picture_height | map_event_picture_heights | `0x5ff764` | `int[1000]` | |
| animation_arg3 | map_event_animation_arg3 | `0x5ffb4c` | `int[1000]` | |
| unread_value_2 | map_event_unread_values_2 | `0x5fff34` | `int[1000]` | |
| animation_arg2 | map_event_animation_arg2 | `0x60031c` | `int[1000]` | |
| animation_arg1 | map_event_animation_arg1 | `0x600704` | `int[1000]` | |
| picture_offset_x | map_event_picture_offsets_x | `0x600aec` | `int[1000]` | |
| picture_offset_y | map_event_picture_offsets_y | `0x600ed4` | `int[1000]` | |
| picture_scale | map_event_picture_scales | `0x6012bc` | `int[1000]` | |
| sound | map_event_sounds | `0x6016a4` | `int[1000]` | |
| sound_delay | map_event_sound_delays | `0x601a8c` | `int[1000]` | |

### skill[100]

Built by: `boot`.

SKINIT unit skills keyed by skill id, 1 to 34 (23 in the base layer, 24..34 from $3$SKINIT); a class's skill, which works on every unit of its side through the SETSSBONUS chain. `skill[1].name` is 韋駄天の掛け声. Not saved; INFO keeps the seen flags (skill_seen_flags).

| field | global | address | type |
|---|---|---|---|
| name | skill_names | `GS 0x155ff` | `string[100]` |
| level_descriptions | skill_level_descriptions | `GS 0x15663` | `string[100][5]` |
| bonus_slot | skill_bonus_slots | `0x50e198` | `int[100]` |
| in_book | skill_book_flags | `0x50e1fc` | `int[100]` |
| book_order | skill_book_orders | `0x50e260` | `int[100]` |
| kind | skill_kinds | `0x50e2c4` | `int[100]` |
| level_values | skill_level_values | `0x50e328` | `int[100][5]` |

### device[100]

Built by: `boot`.

DVINIT ship devices keyed by device id, 1 to 18, three levels each; a force's levels are force_device_levels. `device[1].name` is 操船技術. Not saved.

| field | global | address | type |
|---|---|---|---|
| name | device_names | `GS 0x15857` | `string[100]` |
| level_descriptions | device_level_descriptions | `GS 0x158bb` | `string[100][5]` |
| in_book | device_book_flags | `0x50e581` | `int[100]` |
| order | device_orders | `0x50e5e5` | `int[100]` |

### item[2000]

Built by: `boot`.

ITINIT items keyed by item id, 1 to 1707 (171): kind 1 the rings 1..6 and other unique items, kind 2 equipment and orbs 101..265, kind 3 ruse cards 401..447, kind 5 materials 1001..1707; $1$ITINIT adds 249..256 and 1701..1707, $2$ITINIT 35..37, $3$ITINIT 261..265. `item[1].name` is フォルティスの環. Not saved: a force keeps the stock and resources (force_item_stocks, force_resources).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | item_names | `GS 0x15aaf` | `string[2000]` | |
| description | item_descriptions | `GS 0x1627f` | `string[2000]` | |
| in_book | item_book_flags | `0x50f203` | `int[2000]` | |
| carry_over | item_carry_over_flags | `0x50f9d3` | `int[2000]` | |
| order | item_orders | `0x5101a3` | `int[2000]` | |
| kind | item_kinds | `0x510973` | `int[2000]` | |
| material_grade | item_material_grades | `0x511143` | `int[2000]` | |
| resource_yields | item_resource_yields | `0x511913` | `int[2000][7]` | |
| magic | item_magics | `0x514fc3` | `int[2000]` | `magic` |
| picture | item_pictures | `0x515793` | `int[2000]` | pictures |

### magic[100]

Built by: `boot`.

MAINIT magics keyed by magic id, 1 to 99 (64: 54 in the base layer, 81 from $1$MAINIT, 82 and 83 from $2$MAINIT, 84..90 from $3$MAINIT). EXECMAGIC casts one (magic_in_play) and MAGICACT does its own work. `magic[1].name` is フォルティスの転移. Not saved: a force keeps what it has learned (force_learned_magics).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | magic_names | `GS 0x18771` | `string[100]` | |
| description | magic_descriptions | `GS 0x187d5` | `string[100]` | |
| append | magic_appends | `0x7958c9` | `int[100]` | |
| in_book | magic_book_flags | `0x79592d` | `int[100]` | |
| book_order | magic_book_orders | `0x795991` | `int[100]` | |
| kind | magic_kinds | `0x7959f5` | `int[100]` | |
| target_side | magic_target_sides | `0x795a59` | `int[100]` | |
| aim_mode | magic_aim_modes | `0x795b21` | `int[100]` | |
| area | magic_areas | `0x795b85` | `int[100]` | |
| cost | magic_costs | `0x795abd` | `int[100]` | |
| area_size | magic_area_sizes | `0x795be9` | `int[100]` | |
| stage_values | magic_stage_values | `0x795c4d` | `int[100][6]` | |
| stage_effects | magic_stage_effects | `0x795ea5` | `int[100][6]` | |
| stage_durations | magic_stage_durations | `0x7960fd` | `int[100][6]` | |
| fixed_value | magic_fixed_values | `0x7963b9` | `int[100]` | |
| battle_animation | magic_battle_animations | `0x7967a1` | `int[100]` | `battle_animation` |
| field_picture | magic_field_pictures | `0x796805` | `int[100]` | pictures |
| cutin_pictures | magic_cutin_pictures | `0x796b25` | `int[100][2]` | pictures |

### ruse[100]

Built by: `boot`.

RSINIT ruses keyed by ruse id, 1 to 47 (23, all in the base layer), each played from an ITINIT card. `ruse[1].name` is 砲撃戦. Not saved: a force keeps the turns left (force_ruse_turns).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | ruse_names | `GS 0x1bbfc` | `string[100]` | |
| description_lines | ruse_description_lines | `GS 0x1bc60` | `string[100][4]` | |
| in_book | ruse_book_flags | `0x7bce1e` | `int[100]` | |
| target_bits | ruse_target_bits | `0x7bce82` | `int[100]` | |
| zone_percent | ruse_zone_percents | `0x7bcf4a` | `int[100]` | |
| turns | ruse_turns | `0x7bcfae` | `int[100]` | |
| costs | ruse_costs | `0x7bd0da` | `int[100][7]` | |
| card | ruse_cards | `0x7bd396` | `int[100]` | `item` |
| required_flags | ruse_required_flags | `0x7bd3fa` | `int[100][3]` | |
| forbidding_flags | ruse_forbidding_flags | `0x7bd526` | `int[100][3]` | |
| animation_picture | ruse_animation_pictures | `0x7bd652` | `int[100]` | pictures |
| animation_draw_mode | ruse_animation_draw_modes | `0x7bd71a` | `int[100]` | |
| animation_width | ruse_animation_widths | `0x7bd77e` | `int[100]` | |
| animation_height | ruse_animation_heights | `0x7bd7e2` | `int[100]` | |
| animation_sheet_columns | ruse_animation_sheet_columns | `0x7bd846` | `int[100]` | |
| animation_sheet_rows | ruse_animation_sheet_rows | `0x7bd8aa` | `int[100]` | |
| animation_frame_count | ruse_animation_frame_counts | `0x7bd90e` | `int[100]` | |
| animation_length | ruse_animation_lengths | `0x7bd972` | `int[100]` | |
| animation_x_offset | ruse_animation_x_offsets | `0x7bd9d6` | `int[100]` | |
| animation_y_offset | ruse_animation_y_offsets | `0x7bda3a` | `int[100]` | |
| animation_scale_change | ruse_animation_scale_changes | `0x7bda9e` | `int[100]` | |
| sound | ruse_sounds | `0x7bdb02` | `int[100]` | |
| sound_delay | ruse_sound_delays | `0x7bdb66` | `int[100]` | |
| world_value | ruse_world_values | `0x7bdbca` | `int[100]` | |
| card_picture | ruse_card_pictures | `0x7bdc2e` | `int[100]` | pictures |

### formation[10]

Built by: `boot`.

FOINIT formations keyed by formation id, 0 to 6: 1..6 named in the base layer, 0 written alike by the three fragments (the slots of 6). Each places six units a side; AFINIT writes the two grids (formation_matchups, formation_stat_percents). `formation[1].name` is 基本陣形. Not saved.

| field | global | address | type |
|---|---|---|---|
| name | formation_names | `GS 0x18767` | `string[10]` |
| slot_columns | formation_slot_columns | `0x79569f` | `int[10][12]` |
| slot_rows | formation_slot_rows | `0x795717` | `int[10][12]` |
| slot_facings | formation_slot_facings | `0x79578f` | `int[10][6]` |
| slot_idle_motions | formation_slot_idle_motions | `0x7957cb` | `int[10][6]` |
| matchups | formation_matchups | `0x795807` | `int[10][10]` |
| stat_percents | formation_stat_percents | `0x79586b` | `int[10][9]` |

### encounter[100]

Built by: `boot`.

ELINIT encounters keyed by encounter id, 1 to 51 (31; 51 from $3$ELINIT): a chance that an EBINIT special fleet breaks into a battle; SENSEEVIL picks the first whose conditions hold (encounter_in_play). Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| fleet | encounter_fleets | `0x7909be` | `int[100]` | `special_fleet` |
| world | encounter_worlds | `0x790a22` | `int[100]` | |
| zone | encounter_zones | `0x790a86` | `int[100]` | |
| arrival_time | encounter_arrival_times | `0x790aea` | `int[100]` | |
| entry_x | encounter_entry_xs | `0x790b4e` | `int[100]` | |
| entry_y | encounter_entry_ys | `0x790bb2` | `int[100]` | |
| facing | encounter_facings | `0x790c16` | `int[100]` | |
| chance | encounter_chances | `0x790c7a` | `int[100]` | |
| force_mask | encounter_force_masks | `0x790cde` | `int[100]` | |
| required_flags | encounter_required_flags | `0x790d42` | `int[100][3]` | |
| forbidding_flags | encounter_forbidding_flags | `0x790e6e` | `int[100][3]` | |
| max_ring_count | encounter_max_ring_counts | `0x7910c6` | `int[100]` | |

### special_fleet[100]

Built by: `boot`.

EBINIT special fleets keyed by fleet id, 1 to 43 (42; 36 from $1$EBINIT, 37..43 from $3$EBINIT): the unit, the music, where it appears and the item won. Not saved; special_fleet_states keeps its state.

| field | global | address | type | refers to |
|---|---|---|---|---|
| unit | special_fleet_units | `0x79112b` | `int[100]` | |
| lbinit_record | special_fleet_lbinit_records | `0x79118f` | `int[100]` | |
| reward_item | special_fleet_reward_items | `0x7911f3` | `int[100]` | `item` |
| bgm | special_fleet_bgms | `0x791257` | `int[100]` | |
| entry_x | special_fleet_entry_xs | `0x7912bb` | `int[100]` | |
| entry_y | special_fleet_entry_ys | `0x79131f` | `int[100]` | |

### battle_result[50]

Built by: `boot`.

ESINIT battle results keyed by result id, 1 to 17, all in the base layer: the points CALCEST gives each side for a win, a loss and the conditions 5, 6 and 11..17. `battle_result[1].name` is 軍団戦勝利. Not saved.

| field | global | address | type |
|---|---|---|---|
| name | battle_result_names | `GS 0x18839` | `string[50]` |
| order | battle_result_orders | `0x79768c` | `int[50]` |
| points | battle_result_points | `0x7976be` | `int[50][8]` |

### routine[1000]

Built by: `boot`.

RTINIT battle routines keyed by routine id (1 to 9; MNINIT's G[0x515f64] names a unit's), 100 steps each, id = 100 x routine + step; 32 steps, all in the base layer. Not saved.

| field | global | address | type |
|---|---|---|---|
| step_order | routine_step_orders | `0x5168c8` | `int[1000][100]` |
| step_rule | routine_step_rules | `0x52ef68` | `int[1000][100]` |

### battle_animation[1000]

Built by: `boot`.

BTANINIT2 battle animations keyed by animation id (11 to 701; MAINIT's magic_battle_animations names a cast's), seven effect slots each. 63 animations; 501 from $1$, 601 and 602 from $2$, 701 from $3$. Not saved.

| field | global | address | type |
|---|---|---|---|
| effects | battle_animation_effects | `0x601edd` | `int[1000][7]` |
| effect_starts | battle_animation_effect_starts | `0x603a35` | `int[1000][7]` |
| length | battle_animation_lengths | `0x60558d` | `int[1000]` |

### battle_effect[7]

Built by: `btaninit`.

BTANINIT's effects of the animation in play, keyed by effect slot 0 to 6 (DRAWEFFECT walks the BTANINIT chain G[0x7d1a62] for each slot with an effect, DRAWEFFECT@0xf8..0x164). Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| picture | battle_effect_pictures | `0x605975` | `int[7]` | pictures |
| kind | battle_effect_kinds | `0x60597c` | `int[7]` | |
| draw_mode | battle_effect_draw_modes | `0x605983` | `int[7]` | |
| width | battle_effect_widths | `0x60598a` | `int[7]` | |
| height | battle_effect_heights | `0x605991` | `int[7]` | |
| sheet_columns | battle_effect_sheet_columns | `0x605998` | `int[7]` | |
| sheet_rows | battle_effect_sheet_rows | `0x60599f` | `int[7]` | |
| frame_count | battle_effect_frame_counts | `0x6059a6` | `int[7]` | |
| length | battle_effect_lengths | `0x6059ad` | `int[7]` | |
| x_offset | battle_effect_x_offsets | `0x6059b4` | `int[7]` | |
| y_offset | battle_effect_y_offsets | `0x6059bb` | `int[7]` | |
| scale_change | battle_effect_scale_changes | `0x6059c2` | `int[7]` | |
| sound | battle_effect_sounds | `0x6059c9` | `int[7]` | |
| sound_delay | battle_effect_sound_delays | `0x6059d0` | `int[7]` | |

### battle_unit[40]

Built by: `setun`.

The battle's units keyed by unit slot 1 to 39; SETUN fills them and FIELD places them by the formation (FIELD@0x2180..0x2215). Not saved: above the prefix, so a save keeps no battle in progress.

| field | global | address | type | refers to |
|---|---|---|---|---|
| side | battle_unit_sides | `0x79f3b8` | `int[40]` | |
| id | battle_unit_ids | `0x79f3e0` | `int[40]` | |
| skill | battle_unit_skills | `0x79f610` | `int[40]` | `skill` |
| skill_level | battle_unit_skill_levels | `0x79f638` | `int[40]` | |
| stats | battle_unit_stats | `0x79eeca` | `int[40][9]` | |
| routine | battle_unit_routines | `0x79f660` | `int[40]` | `routine` |
| idle_motion | battle_unit_idle_motions | `0x79f688` | `int[40]` | |
| x | battle_unit_xs | `0x79f7a0` | `int[40]` | |
| y | battle_unit_ys | `0x79f7c8` | `int[40]` | |
| facing | battle_unit_facings | `0x79f7f0` | `int[40]` | |
| flags | battle_unit_flags | `0x79f368` | `int[40]` | |
| status_flags | battle_unit_status_flags | `0x79f778` | `int[40]` | |
| magic | battle_unit_magics | `0x7a0c68` | `int[40]` | `magic` |
| effect_mark | battle_unit_effect_marks | `0x6059d7` | `int[40]` | |

### faction[200]

Built by: `boot`.

FBINIT's factions (勢力), keyed by faction id 0..103 (100 records: 70 in the base, 2 from $1$, 1 from $2$, 27 from $3$). Not saved: rebuilt at every boot. SETFORCE copies the starting fields into a force's saved cells when SETWORLD sets the force up (a new game or a world change); the other fields are read where used.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | faction_names | `GS 0x1863b` | `string[200]` | |
| sort_key | faction_sort_keys | `0x7815fb` | `int[200]` | |
| leader | faction_leaders | `0x7816c3` | `int[200]` | `character` |
| start_rank | faction_start_ranks | `0x78178b` | `int[200]` | |
| rank_period | faction_rank_periods | `0x781853` | `int[200]` | |
| unit_level | faction_unit_levels | `0x78191b` | `int[200]` | |
| level_period | faction_level_periods | `0x7819e3` | `int[200]` | |
| ai_policy | faction_ai_policies | `0x781aab` | `int[200]` | |
| colour | faction_colours | `0x781b73` | `int[200]` | |
| flagship_kind | faction_flagship_kinds | `0x781c3b` | `int[200]` | `ship_type` |
| start_resources | faction_start_resources | `0x781d03` | `int[200][7]` | |
| legion_sets | faction_legion_sets | `0x78227b` | `int[200][11]` | `legion_set` |
| start_units | faction_start_units | `0x782b13` | `int[200][10]` | |
| start_items | faction_start_items | `0x7832e3` | `int[200][20]` | `item` |
| deck | faction_decks | `0x784283` | `int[200][10]` | `magic` |
| cutin_x | faction_cutin_xs | `0x784a53` | `int[200]` | |
| cutin_y | faction_cutin_ys | `0x784b1b` | `int[200]` | |
| cutin_draw_mode | faction_cutin_draw_modes | `0x784be3` | `int[200]` | |
| grouped_legions | faction_grouped_legions | `0x784cab` | `int[200]` | |
| ai_skip | faction_ai_skip_flags | `0x784d73` | `int[200]` | |
| pictures | faction_pictures | `0x784e3b` | `int[200][15]` | pictures |
| voices | faction_voices | `0x7859f3` | `int[200][21]` | |

### legion_set[2000]

Built by: `boot`.

LBINIT's legion sets (軍団セット), keyed by set id 1..1247 (581 records: 439 in the base, 12 from $1$, 3 from $2$, 127 from $3$): the classes of a legion's six units, the rank that opens each slot, the formation, an AI role. Not saved: rebuilt at every boot; SETLEG copies a set into a legion's saved cells when SETFORCE builds the legion.

| field | global | address | type | refers to |
|---|---|---|---|---|
| marker | legion_set_markers | `0x787421` | `int[2000]` | |
| classes | legion_set_classes | `0x787bf1` | `int[2000][6]` | `class` |
| slot_ranks | legion_set_slot_ranks | `0x78aad1` | `int[2000][6]` | |
| formation | legion_set_formations | `0x78d9b1` | `int[2000]` | `formation` |
| ai_role | legion_set_ai_roles | `0x78e951` | `int[2000]` | |

### field_setting[1]

Built by: `field`.

FIINIT's settings of the field field_id: one branch per field writes every cell. Not saved: FIELD, BRIEF and MAP walk the chain G[0x7d1962] for the field in play.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | field_name | `GS 0x18cb7` | `string` | |
| bgm | field_bgm | `0x79d28c` | `int` | |
| speed_percents | field_speed_percents | `0x79d28d` | `int[3]` | |
| drift_x | field_drift_x | `0x79d290` | `int` | |
| drift_y | field_drift_y | `0x79d291` | `int` | |
| pictures | field_pictures | `0x79d292` | `int[2]` | pictures |
| scroll_picture | field_scroll_picture | `0x79d294` | `int` | pictures |
| scroll_settings | field_scroll_settings | `0x79d295` | `int[7]` | |
| weather_kind | field_weather_kind | `0x79d29c` | `int` | |
| weather_amount | field_weather_amount | `0x79d29d` | `int` | |
| weather_resources | field_weather_resources | `0x79d29e` | `int[2]` | |

### field_wall[10]

Built by: `field`.

FMINIT's wall polylines of the field field_id, keyed by polyline 0..9 (the data uses 0 and 1; 9 is MAGICACT's). Not saved: FIELD clears the counts and walks the chain G[0x7d1982].

| field | global | address | type |
|---|---|---|---|
| point_count | field_wall_point_counts | `0x79d2a0` | `int[10]` |
| xs | field_wall_xs | `0x79d2aa` | `int[10][100]` |
| ys | field_wall_ys | `0x79d692` | `int[10][100]` |

### field_exit_area[10]

Built by: `field`.

FMINIT's exit areas of the field field_id, keyed by area 0..9 (the data uses 0 and 1): a polygon and the sides it lets out. Not saved.

| field | global | address | type |
|---|---|---|---|
| point_count | field_exit_area_point_counts | `0x79da7a` | `int[10]` |
| xs | field_exit_area_xs | `0x79da84` | `int[10][100]` |
| ys | field_exit_area_ys | `0x79de6c` | `int[10][100]` |
| sides | field_exit_area_sides | `0x79e254` | `int[10]` |

### field_object[10]

Built by: `field`.

FMINIT's objects on the field field_id, keyed by slot 0..9: an OBINIT kind at a cell centre. Not saved: FIELD and BRIEF clear the kinds and walk the chain.

| field | global | address | type | refers to |
|---|---|---|---|---|
| kind | field_object_kinds | `0x79e25e` | `int[10]` | `object_kind` |
| x | field_object_xs | `0x79e268` | `int[10]` | |
| y | field_object_ys | `0x79e272` | `int[10]` | |

### field_cell[380]

Built by: `field`.

FMINIT's grid of the field field_id, keyed by 20 × row + column, rows 1..17 and columns 1..18. Not saved: BRIEF and MAP clear 19 × 20 cells and walk the chain.

| field | global | address | type |
|---|---|---|---|
| blocked | field_cells | `0x79e27c` | `int[380]` |

### scenario[30]

Built by: `boot`.

STINIT scenarios keyed by scenario id, 1 to 29 (1 to 10 in the base, 21 from $1$STINIT, 26 to 29 from $3$STINIT): the world it starts in, its menu pictures and voices; GAMESTART offers those with a starting world whose conditions hold and sets current_scenario. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| picture | scenario_pictures | `0x42a303` | `int[30]` | pictures |
| menu_pictures | scenario_menu_pictures | `0x42a321` | `int[30][3]` | pictures |
| start_world | scenario_start_worlds | `0x42a37b` | `int[30]` | |
| voices | scenario_voices | `0x42a411` | `int[30][2]` | |
| unlock_profile_cells | scenario_unlock_profile_cells | `0x42a44d` | `int[30][5]` | |

### world_map[1]

Built by: `world`.

WRINIT's settings of the world in play (current_world; 13 worlds: 1 to 6, 15 and 16 in the base, 21 in $1$WRINIT, 26 to 29 in $3$WRINIT): the name, the tiles and their layout. SETWORLD walks the WRINIT chain for a new world and on a load (a fresh boot has no world yet); the sea map's prompt for another world and two debug screens walk it too. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | world_map_name | `GS 0x17e6a` | `string` | |
| tile_columns | world_map_tile_columns | `0x605ba4` | `int` | |
| tile_rows | world_map_tile_rows | `0x605ba5` | `int` | |
| tiles | world_map_tiles | `0x605ba6` | `int[12]` | pictures |
| atlas_pictures | world_map_atlas_pictures | `0x605bb2` | `int[2]` | pictures |

### zone[1000]

Built by: `world`.

ZOINIT's zones of the world in play, keyed by zone id (792 over 13 worlds, up to 218 in world 1): the land territories, towns and islands of the sea map. SETZONE clears the arrays and walks the ZOINIT chain when SETWORLD builds the world, for a new world and on a load, and DEBUGFIELD walks it again. Not saved; the zone polygons are the WORLDxx scripts'.

| field | global | address | type |
|---|---|---|---|
| name | zone_names | `GS 0x17e6b` | `string[1000]` |
| order_key | zone_order_keys | `0x605bc2` | `int[1000]` |
| group | zone_groups | `0x605faa` | `int[1000]` |
| battle_field | zone_battle_fields | `0x606392` | `int[1000]` |
| start_legion_set | zone_start_legion_sets | `0x60677a` | `int[1000]` |
| start_legion_side | zone_start_legion_sides | `0x606b62` | `int[1000]` |
| polygon_point_count | zone_polygon_point_counts | `0x60c53a` | `int[1000]` |
| polygon_x | zone_polygon_x | `0x60c922` | `int[1000][100]` |
| polygon_y | zone_polygon_y | `0x624fc2` | `int[1000][100]` |

### sea_area[1000]

Built by: `world`.

MOINIT's sea areas of the world in play, keyed by area id (773 over 13 worlds): crossing needs, battle fields, starting fleets, markers, blockade pictures and links, and ways to other worlds. SETMOOR clears the arrays and walks the MOINIT chain (modes 0 and 3) when SETWORLD builds the world, for a new world and on a load, and DEBUGFIELD walks it again. Not saved; the open blockades and the obstacles on each area are (blockade_open_flags, sea_area_obstacle_kinds).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | sea_area_names | `GS 0x18253` | `string[1000]` | |
| order_key | sea_area_order_keys | `0x7629ca` | `int[1000]` | |
| crossing_need | sea_area_crossing_needs | `0x762db2` | `int[1000]` | |
| crossing_level | sea_area_crossing_levels | `0x76319a` | `int[1000]` | |
| battle_field | sea_area_battle_fields | `0x763582` | `int[1000]` | |
| start_fleet | sea_area_start_fleets | `0x76396a` | `int[1000]` | |
| start_fleet_side | sea_area_start_fleet_sides | `0x763d52` | `int[1000]` | |
| marker_need | sea_area_marker_needs | `0x76413a` | `int[1000]` | |
| marker_level | sea_area_marker_levels | `0x764522` | `int[1000]` | |
| entry_cost | sea_area_entry_costs | `0x76490a` | `int[1000]` | |
| marker | sea_area_markers | `0x76684a` | `int[1000]` | |
| marker_frame_count | sea_area_marker_frame_counts | `0x766c32` | `int[1000]` | |
| marker_loop_time | sea_area_marker_loop_times | `0x767fba` | `int[1000]` | |
| blockade_picture | sea_area_blockade_pictures | `0x7683a2` | `int[1000]` | pictures |
| blockade_offset_x | sea_area_blockade_offsets_x | `0x76878a` | `int[1000]` | |
| blockade_offset_y | sea_area_blockade_offsets_y | `0x768b72` | `int[1000]` | |
| blockade_link | sea_area_blockade_links | `0x768f5a` | `int[1000]` | `sea_area` |
| world_exit | sea_area_world_exits | `0x769342` | `int[1000][2]` | |
| map_x | sea_area_map_x | `0x769b12` | `int[1000]` | |
| map_y | sea_area_map_y | `0x769efa` | `int[1000]` | |
| blockade_open | blockade_open_flags | `0x1fbf53` | `int[1000]` | |
| obstacle_kind | sea_area_obstacle_kinds | `0x1fc33b` | `int[1000]` | `obstacle_marker` |

### blockade[1000]

Built by: `boot`.

BLINIT blockades keyed by blockade id, 1 to 4 (1 to 3 in the base, 4 from $3$BLINIT): the conditions under which a shut sea area of a world opens. SETMOOR opens them for a new world (mode 0) and checks one for MAP (mode 1); the open state is saved in blockade_open_flags, BLINIT's own arrays are written at every boot.

| field | global | address | type | refers to |
|---|---|---|---|---|
| world | blockade_worlds | `0x7c855e` | `int[1000]` | |
| area | blockade_areas | `0x7c8946` | `int[1000]` | `sea_area` |
| scenario | blockade_scenarios | `0x7c9116` | `int[1000]` | `scenario` |
| first_turn | blockade_first_turns | `0x7c94fe` | `int[1000]` | |
| required_flags | blockade_required_flags | `0x7ca49e` | `int[1000][3]` | |
| barring_flags | blockade_barring_flags | `0x7cb056` | `int[1000][3]` | |

### sea_obstacle[1000]

Built by: `boot`.

RFINIT obstacles keyed by obstacle id, 1 to 18 (1 to 6 in the base, world 2; 7 to 18 from $3$RFINIT, world 27): an obstacle of a DBINIT kind that comes to a sea area and ends by flags or turns. SETREEF runs them for MAP; their state is saved (sea_obstacle_active, sea_obstacle_counts, sea_obstacle_start_turns, sea_obstacle_end_turns).

| field | global | address | type | refers to |
|---|---|---|---|---|
| kind | sea_obstacle_kinds | `0x7cbc0f` | `int[1000]` | `obstacle_marker` |
| world | sea_obstacle_worlds | `0x7cbff7` | `int[1000]` | |
| area | sea_obstacle_areas | `0x7cc3df` | `int[1000]` | `sea_area` |
| max_count | sea_obstacle_max_counts | `0x7cc7c7` | `int[1000]` | |
| cooldown | sea_obstacle_cooldowns | `0x7ccbaf` | `int[1000]` | |
| first_turn | sea_obstacle_first_turns | `0x7ccf97` | `int[1000]` | |
| start_flags | sea_obstacle_start_flags | `0x7cd767` | `int[1000][3]` | |
| start_barring_flags | sea_obstacle_start_barring_flags | `0x7ce31f` | `int[1000][3]` | |
| duration | sea_obstacle_durations | `0x7ceed7` | `int[1000]` | |
| end_flags | sea_obstacle_end_flags | `0x7cf2bf` | `int[1000][3]` | |
| active | sea_obstacle_active | `0x1fde93` | `int[1000]` | |
| count | sea_obstacle_counts | `0x1fe27b` | `int[1000]` | |
| start_turn | sea_obstacle_start_turns | `0x1fe663` | `int[1000]` | |
| end_turn | sea_obstacle_end_turns | `0x1fea4b` | `int[1000]` | |

### obstacle_marker[100]

Built by: `boot`.

DBINIT markers keyed by obstacle kind, 1 to 4, all in the base: the animation MAP draws for an obstacle of the kind, row kind - 1 of texture 0x91. Not saved.

| field | global | address | type |
|---|---|---|---|
| frame_count | obstacle_marker_frame_counts | `0x7d0a30` | `int[100]` |
| scale | obstacle_marker_scales | `0x7d0bc0` | `int[100]` |
| loop_time | obstacle_marker_loop_times | `0x7d0c24` | `int[100]` |

### ruin[1000]

Built by: `boot`.

RUINIT ruins keyed by ruin id, 1 to 141 (126 records: 83 in the base, 42 from $1$RUINIT, 1 from $2$RUINIT): the dungeon on the world map, its name, picture and the conditions under which SETRUIN places it in a zone. Placed ruins and their zones are saved (ruin_states, ruin_zones), and cleared for a new world; RUINIT's own arrays are written at every boot.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | ruin_names | `GS 0x1b42c` | `string[1000]` | |
| order_key | ruin_order_keys | `0x7b77c9` | `int[1000]` | |
| dungeon | ruin_dungeons | `0x7b7bb1` | `int[1000]` | |
| side_mask | ruin_side_masks | `0x7b7f99` | `int[1000]` | |
| required_zone | ruin_required_zones | `0x7b8381` | `int[1000]` | `zone` |
| first_turn | ruin_first_turns | `0x7b8769` | `int[1000]` | |
| required_flags | ruin_required_flags | `0x7bb261` | `int[1000][3]` | |
| barring_flags | ruin_barring_flags | `0x7bbe19` | `int[1000][3]` | |
| picture | ruin_pictures | `0x7bc9d1` | `int[1000]` | pictures |
| discovery_line | ruin_discovery_lines | `GS 0x1b814` | `string[1000]` | |
| map_x | ruin_map_x | `0x7b6ff9` | `int[1000]` | |
| map_y | ruin_map_y | `0x7b73e1` | `int[1000]` | |
| state | ruin_states | `0x34624e` | `int[1000]` | |
| zone | ruin_zones | `0x346636` | `int[1000]` | `zone` |

### ruin_floor[10000]

Built by: `boot`.

DUINIT floors keyed by 100 x dungeon row + floor (274 records, rows 1 to 99, floors 0 to 9: 259 in the base, 13 from $1$DUINIT, 2 from $2$DUINIT): each a battle, with its field, enemy legion and reward item. Not saved; the floor in play is (ruin_dungeon_in_play, ruin_floor_in_play).

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | ruin_floor_names | `GS 0x18d1c` | `string[10000]` | |
| battle_field | ruin_floor_battle_fields | `0x7aaca9` | `int[10000]` | |
| legion_set | ruin_floor_legion_sets | `0x7ad3b9` | `int[10000]` | `legion_set` |
| unit_level | ruin_floor_unit_levels | `0x7afac9` | `int[10000]` | |
| reward_item | ruin_floor_reward_items | `0x7b21d9` | `int[10000]` | `item` |

### reinforcement[1000]

Built by: `boot`.

REINIT reinforcements keyed by id, 1 to 251 (206 records: 173 in the base, 1 each from $1$REINIT and $2$REINIT, 31 from $3$REINIT): a fleet landing in a sea area or a legion landing in a zone, for a side, under conditions of world, turn, chance and flags. SETREIN runs them for SETWORLD and MAP; their state is saved (reinforcement_active, reinforcement_counts, reinforcement_start_turns, reinforcement_last_turns).

| field | global | address | type | refers to |
|---|---|---|---|---|
| side | reinforcement_sides | `0x7bed06` | `int[1000]` | |
| fleet | reinforcement_fleets | `0x7bf0ee` | `int[1000]` | |
| legion_set | reinforcement_legion_sets | `0x7bf4d6` | `int[1000]` | `legion_set` |
| unit_level | reinforcement_unit_levels | `0x7bf8be` | `int[1000]` | |
| world | reinforcement_worlds | `0x7bfca6` | `int[1000]` | |
| zone | reinforcement_zones | `0x7c008e` | `int[1000]` | `zone` |
| area | reinforcement_areas | `0x7c0476` | `int[1000]` | `sea_area` |
| zone_group | reinforcement_zone_groups | `0x7c085e` | `int[1000]` | |
| chance | reinforcement_chances | `0x7c1416` | `int[1000]` | |
| max_count | reinforcement_max_counts | `0x7c17fe` | `int[1000]` | |
| cooldown | reinforcement_cooldowns | `0x7c1be6` | `int[1000]` | |
| first_turn | reinforcement_first_turns | `0x7c1fce` | `int[1000]` | |
| required_flags | reinforcement_required_flags | `0x7c4eae` | `int[1000][3]` | |
| barring_flags | reinforcement_barring_flags | `0x7c5a66` | `int[1000][3]` | |
| duration | reinforcement_durations | `0x7c661e` | `int[1000]` | |
| battle_end | reinforcement_battle_end_flags | `0x7c6a06` | `int[1000]` | |
| end_flags | reinforcement_end_flags | `0x7c6dee` | `int[1000][3]` | |
| active | reinforcement_active | `0x1fcef3` | `int[1000]` | |
| count | reinforcement_counts | `0x1fd2db` | `int[1000]` | |
| start_turn | reinforcement_start_turns | `0x1fd6c3` | `int[1000]` | |
| last_turn | reinforcement_last_turns | `0x1fdaab` | `int[1000]` | |

### object_kind[1000]

Built by: `boot`.

OBINIT object kinds keyed by object id, 1 to 141 (103 records, all in the base): what a battle field may hold (魔力柱, 棘 …), with its picture and frames. Not saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | object_kind_names | `GS 0x188cf` | `string[1000]` | |
| picture | object_kind_pictures | `0x79cea4` | `int[1000]` | pictures |
| frame_width | object_kind_frame_widths | `0x79a3ac` | `int[1000]` | |
| frame_height | object_kind_frame_heights | `0x79a794` | `int[1000]` | |
| sheet_columns | object_kind_sheet_columns | `0x79af64` | `int[1000]` | |

### duel[100]

Built by: `boot`.

DLINIT duels keyed by id, 1 to 6, all in the base: SETDUEL lists the ones whose kind matches duel_context and whose sides and flags allow it, and SYSTEM4's mode loop plays each one's opening scene, battle and result scene. The state duel_states is saved; DLINIT's own arrays are written at every boot, so a change reaches old saves.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | duel_names | `GS 0x1886b` | `string[100]` | |
| kind | duel_kinds | `0x79784e` | `int[100]` | |
| factions | duel_factions | `0x7978b2` | `int[100][2]` | `faction` |
| legion_sets | duel_legion_sets | `0x79797a` | `int[100][2]` | `legion_set` |
| formations | duel_formations | `0x797a42` | `int[100][2]` | `formation` |
| voice | duel_voices | `0x797b0a` | `int[100]` | |
| field | duel_fields | `0x797bd2` | `int[100]` | |
| bgm | duel_bgms | `0x797c36` | `int[100]` | |
| scenes | duel_scenes | `0x797c9a` | `int[100][4]` | `scene` |
| required_flags | duel_required_flags | `0x797e2a` | `int[100][3]` | |
| barring_flags | duel_barring_flags | `0x797f56` | `int[100][3]` | |
| state | duel_states | `0x34617e` | `int[100]` | |

### dock_investment[100]

Built by: `setdock`.

DCINIT's investments of the ship kind in dock_ship_kind, keyed by record id (1 to 98): DOCK lists them and marks one invested when the force's deposit reaches its costs; SETSHIP applies an AI owner's by rank and a player owner's as invested. Not saved: SETDOCK loads them each time; force_dock_investments, keyed by force and record id, is saved.

| field | global | address | type | refers to |
|---|---|---|---|---|
| name | dock_investment_names | `GS 0x18cb8` | `string[100]` | |
| sort_key | dock_investment_sort_keys | `0x7a9d6d` | `int[100]` | |
| rank | dock_investment_ranks | `0x7a9dd1` | `int[100]` | |
| ship_level_gain | dock_investment_ship_level_gains | `0x7a9e35` | `int[100]` | |
| stat_gains | dock_investment_stat_gains | `0x7a9e99` | `int[100][8]` | |
| item | dock_investment_items | `0x7aa1b9` | `int[100]` | `item` |
| device | dock_investment_devices | `0x7aa21d` | `int[100]` | `device` |
| costs | dock_investment_costs | `0x7aa2e5` | `int[100][7]` | |
| required_flags | dock_investment_required_flags | `0x7aa5a1` | `int[100][3]` | |
| barring_flags | dock_investment_barring_flags | `0x7aa6cd` | `int[100][3]` | |
| minimum_turn | dock_investment_minimum_turns | `0x7aa7f9` | `int[100]` | |
| minimum_first_deed_score | dock_investment_minimum_first_deed_scores | `0x7aa85d` | `int[100]` | |
| minimum_second_deed_score | dock_investment_minimum_second_deed_scores | `0x7aa8c1` | `int[100]` | |
| rings | dock_investment_rings | `0x7aa925` | `int[100]` | |
| prerequisite | dock_investment_prerequisites | `0x7aa989` | `int[100]` | `dock_investment` |
| required_item | dock_investment_required_items | `0x7aa9ed` | `int[100]` | `item` |
| listing_required_flags | dock_investment_listing_required_flags | `0x7aaa51` | `int[100][3]` | |
| listing_barring_flags | dock_investment_listing_barring_flags | `0x7aab7d` | `int[100][3]` | |

### force_growth[100]

Built by: `setforce`.

FRINIT's row for a force, keyed by force (force_chain_force), chosen by the force's faction and rank: the unit level bonus, the legion sets, the recovery allowance and the spoils. SETFORCE, ADDUN and MAP walk it, each clearing only the arrays it uses. Not saved: what is copied from it (legion_sets, force_recovery_allowances, unit levels) is.

| field | global | address | type | refers to |
|---|---|---|---|---|
| unit_level_bonus | force_growth_unit_level_bonuses | `0x786a5c` | `int[100]` | |
| legion_sets | force_growth_legion_sets | `0x786ac0` | `int[100][10]` | `legion_set` |
| recovery_allowances | force_growth_recovery_allowances | `0x786ea8` | `int[100][7]` | |
| spoils | force_growth_spoils | `0x787164` | `int[100][7]` | |

### shop_offer[1000]

Built by: `deal`.

SHINIT's offers of the shop in play (shop_in_play, shops 1 to 4), keyed by slot, ids 1 to 155: an item, a unit of a class, or an amount of a resource, with up to six ways to pay. Not saved: DEAL loads them before each visit, and SHOP keeps no record of a purchase.

| field | global | address | type |
|---|---|---|---|
| sort_key | shop_offer_sort_keys | `0x7a0ce4` | `int[1000]` |
| kind | shop_offer_kinds | `0x7a10cc` | `int[1000]` |
| thing | shop_offer_things | `0x7a14b4` | `int[1000]` |
| amount | shop_offer_amounts | `0x7a189c` | `int[1000]` |
| price_resources | shop_offer_price_resources | `0x7a1c84` | `int[1000][7]` |
| price_amounts | shop_offer_price_amounts | `0x7a37dc` | `int[1000][7]` |
| price_options | shop_offer_price_options | `0x7a5334` | `int[1000][7]` |
| force_mask | shop_offer_force_masks | `0x7a6e8c` | `int[1000]` |
| required_flags | shop_offer_required_flags | `0x7a7274` | `int[1000][3]` |
| barring_flags | shop_offer_barring_flags | `0x7a7e2c` | `int[1000][3]` |
| minimum_turn | shop_offer_minimum_turns | `0x7a89e4` | `int[1000]` |
| minimum_first_deed_score | shop_offer_minimum_first_deed_scores | `0x7a8dcc` | `int[1000]` |
| minimum_second_deed_score | shop_offer_minimum_second_deed_scores | `0x7a91b4` | `int[1000]` |
| rings | shop_offer_rings | `0x7a959c` | `int[1000]` |
| minimum_resources | shop_offer_minimum_resources | `0x7a9984` | `int[1000]` |

### deed[1000]

Built by: `setdeed`.

DDINIT's deeds of the player's force (player_force, branches 1 to 6), keyed by id, 1 to 11: SETDEED marks one done when its conditions hold and sums the done deeds' two scores. The done order and turn are saved, keyed by id alone; DDINIT's arrays are loaded each time SETDEED runs.

| field | global | address | type |
|---|---|---|---|
| name | deed_names | `GS 0x16ab3` | `string[1000]` |
| first_score | deed_first_scores | `0x5f2473` | `int[1000]` |
| second_score | deed_second_scores | `0x5f285b` | `int[1000]` |
| required_bits | deed_required_bits | `0x5f2c43` | `int[1000][2]` |
| minimum_count | deed_minimum_counts | `0x5f3413` | `int[1000]` |
| required_cell | deed_required_cells | `0x5f37fb` | `int[1000]` |
| required_flags | deed_required_flags | `0x5f3be3` | `int[1000][3]` |
| barring_flags | deed_barring_flags | `0x5f479b` | `int[1000][3]` |
| done_order | deed_done_orders | `0x10027` | `int[1000]` |
| done_turn | deed_done_turns | `0x1040f` | `int[1000]` |

### Scope battle_field

Ids 0 to 373. A data file reaches each table below as `battle_field.<id>.<name>.<record>` and not by its own name (data patches spec §6.2).

A battle field, by field_id (FIINIT's 1..331, 351..353 from $1$, 191, 192 and 371..373 from $3$; FMINIT's 0 writes only the grid). FIELD, BRIEF and MAP clear the counts or the grid and walk the FIINIT and FMINIT chains for the field in play (FIELD@0x216..0x72b, BRIEF@0x1e02..0x1e76, MAP@0x12f79..0x12fe3); a branch writes each cell it uses.

| name | table |
|---|---|
| setting | field_setting |
| wall | field_wall |
| exit_area | field_exit_area |
| object | field_object |
| cell | field_cell |

### Scope world

Ids 1 to 29. A data file reaches each table below as `world.<id>.<name>.<record>` and not by its own name (data patches spec §6.2).

A world, by current_world (WRINIT's branches: 1 to 6, 15 and 16 in the base, 21 in $1$, 26 to 29 in $3$). SETWORLD clears the world's arrays and walks the WORLDxx, WRINIT, ZOINIT and MOINIT chains for the world in play: for a new world (INITGAME, CHANGEWORLD) and while a load restores one (INIT2@0x309; at a fresh boot current_world is 0 and SETWORLD returns at once, SETWORLD@0x4e6..0x4f4).

| name | table |
|---|---|
| world_map | world_map |
| zone | zone |
| sea_area | sea_area |

## choice-output

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x3f1d` | current_scene_id | high | investigation | The scene being played: SYSTEM4 takes it from scene_queue (SYSTEM4@0x431..0x438); the scene scripts branch on it, and the pass marks it seen (SYSTEM4@0x82c..0x85b). Saved. |

## counter

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x76cc` | scene_queue_count | high | investigation | The number of scenes in scene_queue: SETADVFLAG and the first rule that holds clear it, a rule adds 1 (below 10000), SYSTEM4 clears it at the queue's end (SYSTEM4@0x440). Saved. |
| `0x76cd` | scene_queue_index | high | investigation | The queued scene being played: SYSTEM4 moves it on after each scene (SYSTEM4@0x85f..0x866) and clears it at the queue's end (SYSTEM4@0x445). Saved. |
| `0xb19d` | deed_first_score_total | high | investigation | The sum of deed_first_scores over the done deeds: SETDEED zeroes and sums it (SETDEED@0x0, @0xc4..0xd2); DEED draws it (DEED@0x871..0x911); DCINIT, SHINIT and the world's tables have minimums on it. Saved. |
| `0xb19e` | deed_second_score_total | high | investigation | The sum of deed_second_scores over the done deeds (SETDEED@0x5, @0xd7..0xe5); DEED draws it and the ratio of the two. Saved. |
| `0xb19f` | map_turn | high | investigation | The sea map's turn: INITGAME@0x138 sets 0 and MAP@0xd0a1 adds 1. BLINIT, RFINIT, RUINIT and REINIT compare their earliest turns with it (SETRUIN@0x1a8..0x1cb), and SETREEF and SETREIN keep start and last turns against it. Saved. |
| `0x1fd2db` | reinforcement_counts | med | investigation | By REINIT id, how many times the reinforcement has come, against reinforcement_max_counts (SETREIN@0x509). Saved. |
| `0x1fe27b` | sea_obstacle_counts | med | investigation | By RFINIT id, how many times the obstacle has come, against sea_obstacle_max_counts (SETREEF). Saved. |
| `0x1fefc4` | force_ring_counts | high | investigation | How many of the rings 1..6 a force holds (item 25 counts on its own): ADDITEM recounts it (ADDITEM@0x1f7..0x27f) and lowers another force's when it takes a ring away (ADDITEM@0x2cf..0x2dd); SENSEEVIL compares it (SENSEEVIL@0x169). Saved, below the prefix. |
| `0x1ff348` | force_legion_counts | med | investigation | The number of a force's legions, one added for each legion SETFORCE@0x3d6..0x4c1 builds. Saved. |
| `0x310d04` | force_ruse_turns | med | investigation | A force's turns left of each RSINIT ruse, 100 x force + ruse: RUSEACT adds ruse_turns, or sets 1 (RUSEACT@0x94f..0x96c, @0x976..0x981); MAP counts it down (MAP@0x12b73..0x12bcd); RUSE does not offer a ruse that has turns left (RUSE@0x857..0x870); SENSEEVIL skips an encounter's chance while ruse 10 has turns (SENSEEVIL@0xc1). Saved, below the prefix. |
| `0x344798` | legion_unit_experience | high | investigation | The experience of each of a legion's six units, 0..99, after legion_unit_levels: AFTERMATH adds the battle's battle_unit_experience_gains, raises the level by each 100 up to the class's class_max_levels, and keeps the rest, or 0 at the highest level (AFTERMATH@0x84..0x105). BRIEF, CLASSCHANGE, GAMECLEAR, GAMESTART and LEGEDIT read and copy it. Saved. |
| `0x346246` | duel_list_count | high | investigation | How many duels duel_list holds; SETDUEL clears and counts it (SETDUEL@0x5, @0x185), MAP starts the duel sequence when it is above 0 (MAP@0x5a10). Saved. |
| `0x346247` | duel_list_position | high | investigation | The next duel_list entry SYSTEM4 plays (SYSTEM4@0x2b1, @0x3cb); SETDUEL resets it (SETDUEL@0x0). Saved. |
| `0x369724` | cg_seen_percent | high | investigation | SETMEMOIR: 100 x cg_seen_count / cg_entry_count (SETMEMOIR@0x173); drawn by CGMODE@0xdf0 and ROOM@0x8fc. Not saved. |
| `0x369725` | cg_seen_count | med | investigation | SETMEMOIR: the entries the catalog marks seen (SETMEMOIR@0x0..0x173). Not saved. |
| `0x369726` | cg_entry_count | med | investigation | SETMEMOIR: all the entries, the divisor of cg_seen_percent (SETMEMOIR@0x173). Not saved. |
| `0x3752a7` | cg_page_seen_counts | med | investigation | SETMEMOIR: the seen entries of each page, G[0x3752a7 + 12 x (tab - 1) + page - 1]; CGMODE reads it by the open tab and page (CGMODE@0x889). Not saved. |
| `0x375487` | cg_page_entry_counts | med | investigation | SETMEMOIR: all the entries of each page, keyed like cg_page_seen_counts. Not saved. |
| `0x375961` | replay_seen_percent | high | investigation | SETMEMOIR: 100 x replay_seen_count / replay_entry_count; HMODE and ROOM draw it. Not saved. |
| `0x375962` | replay_seen_count | med | investigation | SETMEMOIR: the entries the catalog marks seen (SETMEMOIR@0x17a..0x22a). Not saved. |
| `0x375963` | replay_entry_count | med | investigation | SETMEMOIR: all the entries (SETMEMOIR@0x17a..0x22a). Not saved. |
| `0x375b9e` | music_unlocked_percent | high | investigation | SETMEMOIR: 100 x music_unlocked_count / music_track_count (SETMEMOIR@0x2a7..0x2ae). Not saved. |
| `0x375b9f` | music_unlocked_count | high | investigation | SETMEMOIR: the unlocked tracks (SETMEMOIR@0x28f). Not saved. |
| `0x375ba0` | music_track_count | high | investigation | SETMEMOIR: the tracks with an unlock resource, the length of music_unlocked_tracks (SETMEMOIR@0x296); MMODE cycles through it (10 reads). Not saved. |
| `0x42a300` | scenario_menu_count | med | investigation | How many scenarios scenario_menu_ids holds (GAMESTART label_89d). Not saved. |
| `0x50f202` | item_count_in_work | high | investigation | ADDITEM's count, added to the stock or multiplied into the resources (ADDITEM@0x63, @0x106). Not saved. |
| `0x5168c7` | routine_step_result | med | investigation | A rule script's answer, a set of bits: UNRTN clears the high bits before each rule (UNRTN@0x2b1) and acts on the step unless the rule set bit 16 (UNRTN@0x2d0..0x2de); bits 0 and 1 mark what the unit has done (UNRTN@0x3d9, @0x474). Not saved. |
| `0x605ba0` | tutorial_page | med | investigation | The tutorial's page: TUTORIAL clears it (TUTORIAL@0xfb) and moves it back and on (TUTORIAL@0x379, @0x39c); TUMES writes the page it names (TUMES@0xe, @0x1de ..). Saved. |
| `0x79e41d` | battle_unit_experience_gains | high | investigation | The experience each legion's unit earns in the battle in play, by legion and slot: FIELD clears all 1,200 as it starts a battle (FIELD@0x54..0x5b), COMMITPARTY sets each from the battle, at most 500 (COMMITPARTY@0x54f..0x58c), and AFTERMATH adds it to legion_unit_experience (AFTERMATH@0x84..0x9a). Not saved. |
| `0x79f333` | battle_side_legion_counts | med | investigation | How many legions each side of the battle in play has in battle_side_legions (FIELD@0x631, COMMITPARTY@0x176, AFTERMATH@0x20). Not saved. |
| `0x79f33c` | battle_result_totals | high | investigation | Each side's sum of battle_result_points (CALCEST@0xfd..0x10b); RESULT draws it (RESULT@0x6ea) and MAP reads it (MAP@0x14686). Not saved. |
| `0x79f33e` | battle_result_counts | high | investigation | How many entries each side has (CALCEST@0x13a..0x141). Not saved. |

## data-table

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x4fbc` | scene_queue | high | investigation | The scenes to play, in order: each SCJUMP rule that holds appends its scene (SCJUMP@0x81..0x126); SYSTEM4 plays them one by one (SYSTEM4@0x417..0x438). Ends right before scene_queue_count. Saved. |
| `0x9ddf` | material_top_grades | med | investigation | The highest item_material_grades seen in a zone's harvest for each resource (MAP@0x154a7..0x154d1). Saved, below the prefix. |
| `0xa9a9` | joystick_buttons | high | investigation | The joystick's button order 0, 3, 2, 1, 4, 5, 6, 7, copied from an inline array (SYSTEM4@0x1e7) and mapped (SYSTEM4@0x1ec..0x20f); only SYSTEM4 reads them. Saved, but rewritten on every root run. |
| `0x10027` | deed_done_orders | high | investigation | By DDINIT deed: the order it was done in, 1 up; SETDEED sets it when the deed's conditions hold (SETDEED@0x23f..0x24d) and sorts the ids by it (SETDEED@0x18). Saved. |
| `0x1040f` | deed_done_turns | high | investigation | By DDINIT deed: map_turn when it was done (SETDEED@0x252..0x259). Saved. |
| `0x1fc33b` | sea_area_obstacle_kinds | high | investigation | By MOINIT sea area, the kind of the RFINIT obstacle on it, or 0: SETREEF sets it when one comes (SETREEF@0x524..0x532) and clears it when it ends (SETREEF@0x579); LANESEEK@0x1fd..0x227 refuses such an area unless bit 2 of G[0x7923c9] is set; MAP draws the kind's DBINIT marker. Saved. |
| `0x1fcef3` | reinforcement_active | med | investigation | By REINIT id, set while the reinforcement is on the map; its end check needs it (SETREIN@0x748). Cleared for a new world (SETWORLD label_56b). Saved. |
| `0x1fd6c3` | reinforcement_start_turns | med | investigation | By REINIT id, the map_turn it came, against reinforcement_durations (SETREIN@0x790..0x7c1). Saved. |
| `0x1fdaab` | reinforcement_last_turns | med | investigation | By REINIT id, a turn against which reinforcement_cooldowns counts (SETREIN@0x534..0x565). Saved. |
| `0x1fde93` | sea_obstacle_active | med | investigation | By RFINIT id, set while the obstacle is on its area (SETREEF). Cleared for a new world (SETWORLD label_56b). Saved. |
| `0x1fe663` | sea_obstacle_start_turns | med | investigation | By RFINIT id, the map_turn the obstacle came (SETREEF). Saved. |
| `0x1fea4b` | sea_obstacle_end_turns | med | investigation | By RFINIT id, the map_turn the obstacle ended, against sea_obstacle_cooldowns (SETREEF). Saved. |
| `0x1fee97` | special_fleet_states | low | investigation | Bits of an EBINIT fleet's state: COMMITPARTY sets bits 0 and 1 (COMMITPARTY@0x9b..0xa2, @0xe9..0xf0), what they mean is not read; SENSEEVIL skips a fleet with both set (SENSEEVIL@0x4e..0x63); AFTERMATH gives the reward when & 7 is 3 and then sets bit 2 (AFTERMATH@0x1ef..0x204, @0x293..0x29a). Saved, below the prefix. |
| `0x1fef60` | force_factions | high | investigation | A force's faction, an FBINIT id; SETWORLD@0x232..0x239 sets it to the force's own number, SETFORCE mode 1 clears it. Every reader of FBINIT goes through it. Saved. |
| `0x1ff028` | force_ranks | med | investigation | A force's rank: faction_start_ranks (SETFORCE@0x7b), one more every faction_rank_periods turns up to 10 (MAP@0x11e47..0x11eb0); it opens legion slots (SETLEG@0x170). Saved. |
| `0x1ff08c` | force_resources | high | investigation | A force's seven resources, 0..999999, 7 x force + k: ADDITEM adds a material's item_resource_yields (ADDITEM@0x29..0xdc). GAMECLEAR stores them in the shared profile and GAMESTART loads them (GAMECLEAR@0x14b3, GAMESTART@0xe11). SETFORCE fills them from faction_start_resources (SETFORCE@0x119..0x13d), and SETFORCE mode 1 clears them. Saved, below the prefix. |
| `0x2f36b4` | force_item_stocks | high | investigation | A force's stock of each item below 1000, 0..999, 1000 x force + item: ADDITEM adds to it (ADDITEM@0xe2..0x15d) and takes the rings 1..6 and item 25 from every other force (ADDITEM@0x282..0x2e9); RUSE@0x742, SETCC@0x7e read it. GAMECLEAR stores it in the shared profile (GAMECLEAR@0x14e1). Saved, below the prefix. |
| `0x30be1c` | force_flagships | med | investigation | A force's flagship, a ship slot whose ship_kinds is faction_flagship_kinds (SETFORCE@0x9a..0x102). Saved. |
| `0x313414` | force_ai_policies | low | investigation | A force's AI policy, faction_ai_policies (SETFORCE@0x8e); SMVRTN, MVRTN, SATRTN, SORTN, RSRTN and DPINIT read it. Saved. |
| `0x313478` | force_recovery_allowances | med | investigation | By force and resource: CALCRECOVERY pays an AI force's recovery cost from it first and the rest from force_resources (CALCRECOVERY@0x84a..0x8de); the player's force pays from force_resources alone (CALCRECOVERY@0x815..0x847). Refilled from FRINIT's force_growth_recovery_allowances each turn (MAP@0x1297a..0x12a12). Saved. |
| `0x315e44` | force_policy_rule_flags | med | investigation | By force and DPINIT rule k: bit 0 set each time the rule sets force_ai_policies (DPINIT@0x2f..0x3a is the first). No script reads it. Saved. |
| `0x33b451` | force_learned_magics | high | investigation | 1 when a force has learned a MAINIT magic, 100 x force + magic: AFTERMATH and GAMESTART set it from item_magics (AFTERMATH@0x27b..0x286, GAMESTART@0x11cd..0x11d8), MAP and many scenes set it too (MAP@0xf988, SC2100@0xfa19); MAGICEDIT reads it (MAGICEDIT@0xcbd). GAMECLEAR stores it in the shared profile and GAMESTART loads it (GAMECLEAR@0x150f, GAMESTART@0xed1). Saved, below the prefix, and kept in the shared profile. |
| `0x33db61` | force_dock_investments | high | investigation | By force and DCINIT record id: 1 once invested. DOCK sets it for each listed record whose conditions hold (DOCK@0x3291..0x329c) and restores it on cancel (DOCK@0x1744..0x17f8); SETSHIP applies a player owner's investments through it (G[0x33db61 + 100 x G[0x3405f6 + ship] + id]). Keyed by record id, not ship kind. Saved. |
| `0x340271` | force_dock_deposits | high | investigation | By force and resource: what the force has put into its dock. DOCK moves 100 at a time from force_resources (DOCK@0x9d3..0xa22) or fills it up to a record's cost (DOCK@0xa6d..0xb7e); dock_investment_costs are thresholds of it (DOCK@0x154e..0x15a4). Saved. |
| `0x340592` | ship_kinds | med | investigation | A ship slot's kind, an SBINIT id: FIELD@0x5ee and BRIEF@0x1dbc take the field from SBINIT's G[0x79095a][kind], SETFORCE@0xc5 matches it with faction_flagship_kinds. Saved. |
| `0x3408b2` | force_device_levels | high | investigation | A force's level of each DVINIT device, 0..3, 100 x force + device: SETSHIP raises it by 1 for each device of the ship, up to 3 (SETSHIP@0x47b..0x4cb). Read where the device acts: CALCEST@0x22f (device 4), ADDLEGSTOCK@0x7e (6), AFTERMATH@0x497 (15). Saved, below the prefix. |
| `0x3434d8` | legion_sets | high | investigation | A legion's LBINIT set (SETFORCE@0x3d6..0x4c1), which SETLEG mode 1 builds it from. Saved. |
| `0x3435a0` | legion_forces | high | investigation | A legion's force (SETFORCE@0x3d6..0x4c1). Saved. |
| `0x343988` | legion_unit_classes | high | investigation | The CLINIT class of each of a legion's six units, from legion_set_classes (SETLEG label_21a). Saved. |
| `0x3442e8` | legion_unit_levels | med | investigation | The level of each of a legion's six units, from faction_unit_levels and faction_level_periods within the class's bounds (SETLEG@0x31d..0x3f6). Saved. |
| `0x345670` | legion_formations | med | investigation | A legion's formation, a FOINIT id, from legion_set_formations (SETLEG@0xde..0xfa); BRIEF@0x13ac copies it into battle_side_formations, BRIEF@0x1240 and LEGEDIT change it. Saved. |
| `0x34617e` | duel_states | high | investigation | By duel (DLINIT id): bit 0 available (SETDUEL@0x2cd), bit 1 opening scene played (SYSTEM4@0x323), bit 2 battle fought (SYSTEM4@0x361), bit 4 + G[0x346160] the result (SYSTEM4@0x3ba), bit 3 finished (SYSTEM4@0x3c6). SETDUEL keeps a state with bit 4, a duel the first side won, and clears any other before testing again (SETDUEL@0x116..0x13e). Saved. |
| `0x3461e2` | duel_list | high | investigation | The duels SETDUEL found available for duel_context, in id order (SETDUEL@0x179..0x185); SYSTEM4 plays them in turn (SYSTEM4@0x2cd). Saved. |
| `0x34624e` | ruin_states | high | investigation | By RUINIT id: bit 0 set once SETRUIN has placed the ruin on the map (SETRUIN@0x408..0x40f); mode 0 skips placed ruins (SETRUIN@0x9c..0xb1). Cleared for a new world (SETWORLD label_56b). Saved. |
| `0x346636` | ruin_zones | high | investigation | By RUINIT id, the ZOINIT zone the ruin was placed in (SETRUIN@0x3f4..0x3fb); SETRUIN mode 0 clears it first (SETRUIN@0x7a), and so does a new world (SETWORLD label_56b). Saved. |
| `0x346a1e` | speaker_heard_flags | high | investigation | By character id: 1 once the character spoke a line in name form 0 (SC0000@0x18737..0x18797, unless the debug flags G[0x7d1b22..0x7d1b24] are set), stored in the shared profile. The voice page (CONFIG2@0xfa4) and the 人物 book (INFO@0x2a5..0x2e6) require it. Saved, and kept in the shared profile. |
| `0x346e06` | scene_seen_flags | high | investigation | Seen scenes by number, kept in the shared profile: set and stored after a scene by the pass (SYSTEM4@0x7f4..0x85b) and by the scene script (SC0000@0x13a0..0x13b3), NOVEL (@0x38f) and HMODE (@0xe54). 391 reads in 158 scripts, GAMESTART (@0xa66), INFO (@0xc6), INFOCH and INFOVO among them. Saved. |
| `0x349516` | class_seen_flags | low | investigation | By class id: the class book counts a class as seen with it, loading it from the shared profile (INFO@0x33c); LEGEDIT, CLASSCHANGE and others read it. Its writer and size were not read. Saved, and kept in the shared profile. |
| `0x34bc26` | item_seen_flags | high | investigation | 1 when an item has been seen: ADDITEM sets it when G[0x30be80 + force] is set and stores it in the shared profile (ADDITEM@0x2ec..0x30d); INFO loads it from there (INFO@0x3b1..0x3b8); INFOIT reads it (INFOIT@0x88d). Saved, below the prefix, and kept in the shared profile. |
| `0x34c3f6` | ruse_seen_flags | med | investigation | 1 when a ruse counts as seen in the book: INFO sets it on every ruse with ruse_book_flags (INFO@0x418..0x432). Saved, below the prefix. |
| `0x34c45a` | skill_seen_flags | med | investigation | 1 when a skill counts as seen in the book: INFO sets it on every skill with skill_book_flags (INFO@0x4ea..0x504) and counts them. Saved, below the prefix. |
| `0x34c4be` | device_seen_flags | med | investigation | 1 when a device counts as seen in the book: INFO sets it on every device with device_book_flags (INFO@0x481..0x49b). Saved, below the prefix. |
| `0x34c522` | magic_seen_flags | med | investigation | 1 when a magic counts as seen in the book: INFO sets it on every magic with magic_book_flags (INFO@0x553..0x56d). Saved, below the prefix. |
| `0x34c586` | tutorial_shown_flags | med | investigation | 1 for each tutorial shown: TUTORIAL sets and stores it in the shared profile at the end (TUTORIAL@0x846..0x859) and shows nothing while it is set (TUTORIAL@0x2d..0x40); with tutorial_repeat_off it loads it from the profile first. Its extent past tutorial 45 is not read. Saved, and kept in the shared profile. |
| `0x34f121` | sound_channels | high | investigation | The sound channels released after a scene, 0, 4, 5, 7: SYSTEM4 copies them from an inline array (SYSTEM4@0x1a8) and releases them (SYSTEM4@0x6ec..0x6f5); 201 scripts release them. Not saved, set at every boot and load. |
| `0x34f135` | scene_graphic_element_numbers | med | investigation | The graphic element numbers of a scene's layers, 201000, 201020, 201100 .. 201260, 202000 (INIT2@0x0..0x37); SN0000 draws through G[0x34f13c]. Not saved, set at every boot and load. |
| `0x34f196` | scjump_group_taken | high | investigation | A flag per SCJUMP rule group K: a rule of group K > 0 queues its scene only while its cell is 0, and sets it (SCJUMP@0x4d77..0x4de4). SETADVFLAG clears all 10000 (SETADVFLAG@0x0..0x42). Groups 1 to 4 are used. Not saved. |
| `0x3518b3` | quad_alphas | high | investigation | A quad's four vertex alphas, 255 (INIT2@0x78), with GF[0x11]..GF[0x1c] the vertices' z, u and v (INIT2@0x3c..0x73); 240 scripts draw through them (create-polygon, SYSTEM4@0x59f, @0x9e6). Not saved. |
| `0x3518b7` | quad_colours | high | investigation | A quad's four vertex colours, 0xffffff (INIT2@0x7d), beside quad_alphas. Not saved. |
| `0x351c14` | scene_script_ids | high | investigation | SCINIT: the script that plays each scene, a packed script id (124 is SC0000.BIN; an append's scenes carry its selector in the top byte, $1$SC0720 is 0x1000001). 602 scenes, 0 to 5734: 570 base, 16 from $1$SCINIT (720 to 5725), 16 from $3$SCINIT (730 to 5734); 148 scripts. Only the scene pass reads it (SYSTEM4@0x508). Not saved. |
| `0x354324` | scene_offer_contexts | high | investigation | SCINIT: the SCJUMP context whose rules offer the scene, 1 to 6 by the thousand (0xxx 1 .. 5xxx 6) and 9 for 2107, 2208, 2307, 2406, 2506, 2606. Only SN0000 reads it, for scene 0, as scjump_context_id (SN0000@0x5300..0x5311). Not saved. |
| `0x359144` | scene_on_map_flags | high | investigation | SCINIT: 1 on a scene played over the sea map, 106 scenes (99 base, 3 $1$, 4 $3$). MAP copies the first queued scene's into scene_over_map (MAP@0x2c9c6) and reads it at 34 sites; SYSTEM4 runs MAP between two queued scenes whose cells differ (SYSTEM4@0x46b..0x4f7). Not saved. |
| `0x362d84` | cg_gallery_pictures | high | investigation | CGINIT, 3 cells an entry: column 0 the CG (EV..), column 1 its thumbnail (EVT..), column 2 the picture SAVE and SC0010 put in a slot's thumbnail when that CG is on screen, as texture 0x2a (EVM.., 626 entries; SAVE@0xfee..0x102b, SC0010@0x7ae7..0x7b24). 1120 entries, 1 to 1120: 1108 base, 12 from $1$CGINIT. Not saved. |
| `0x3650ac` | cg_gallery_tabs | high | investigation | CGINIT: the entry's tab, 1 to 12 (51 to 132 entries each) and 21 for $1$CGINIT's twelve; SETMEMOIR files the entry by it (SETMEMOIR@0x0..0x173). Not saved. |
| `0x365c64` | cg_gallery_pages | high | investigation | CGINIT: the entry's page within its tab, 1 to 12 (SETMEMOIR). Not saved. |
| `0x36681c` | cg_gallery_slots | high | investigation | CGINIT: the entry's place on its page, 1 to 26 (SETMEMOIR). Not saved. |
| `0x3673d4` | cg_view_offset_x | med | investigation | CGINIT: the CG's x offset in CGVIEWER, 320 on entries 3 and 4 (CGVIEWER@0x1967..0x1ac7). Not saved. |
| `0x367f8c` | cg_view_offset_y | med | investigation | CGINIT: the CG's y offset in CGVIEWER, 810 on entries 3 and 4 (CGVIEWER@0x1967..0x1ac7). Not saved. |
| `0x368b44` | cg_gallery_alt_unlocks | low | investigation | CGINIT: not written; SETMEMOIR reads it (SETMEMOIR@0xc6), by rhapsody's layout another resource that unlocks the entry. Not saved. |
| `0x3696fc` | cg_tab_sheets | high | investigation | The CG gallery's tab pictures by tab - 1: SO040A .. SO040L for tabs 1 to 12 (INIT2@0x1c0..0x1f7), $1$SO040A for tab 21 at G[0x369710] ($1$AUTORUN). Read by CGMODE@0xa5e, @0xf10. Not saved. |
| `0x369727` | cg_gallery_grid | high | investigation | SETMEMOIR's grid, G[0x369727 + 1200 x (tab - 1) + 100 x (page - 1) + slot - 1]: the entry id shown there, or -1 (SETMEMOIR@0x0..0x173). Not saved, rebuilt by SETMEMOIR. |
| `0x375669` | replay_entries | high | investigation | SPINIT, keyed 9 x page + slot (40 pages of 9): what the entry plays, a replay script (SP2126.BIN ..) or a movie (OP.MPG, ED.MPG at 270 and 271). 48 entries, pages 0 to 5 and 30, base only (HMODE@0x9b7, @0xcdc, @0xf36; SETMEMOIR@0x17a..0x22a). Not saved. |
| `0x3757d1` | replay_kinds | high | investigation | SPINIT: 1 plays the entry as a movie (play-modal-movie-to-surface, HMODE@0xf41), 2 runs it as a scene (call-script HMODE@0xce7, with scene_run_mode -1 for the setup and 0 for the call); HMODE@0x892..0x8b1. 46 of kind 2, 2 of kind 1. Not saved. |
| `0x375939` | replay_page_sheets | high | investigation | The replay room's page pictures: SO041A .. SO041F for pages 0 to 5 and SO041Z for page 30 (INIT2@0x1fc..0x21a); HMODE offers a page for each one set (HMODE@0x956..0x985, @0x1339). Not saved. |
| `0x375964` | replay_seen_flags | high | investigation | SETMEMOIR: 1 for each entry the catalog marks seen, keyed like replay_entries; HMODE offers a slot only when it is set (HMODE@0x870..0x889). Ends right before MUINIT's first array. Not saved, rebuilt by SETMEMOIR. |
| `0x375acc` | music_unlock_resources | high | investigation | MUINIT: what the catalog must mark seen for the track (SETMEMOIR@0x262..0x277), the track's BGMnnn.OGG or the script that plays the song (OP.BIN for track 2, ED.BIN for 31). 31 tracks, 1 to 31, base only. Not saved. |
| `0x375b30` | music_bgm_numbers | high | investigation | MUINIT: the BGM number play-bgm plays, 2 to 42 (MMODE@0xa06, @0xa78, @0xb41, @0xc21). Not saved. |
| `0x375b94` | music_page_sheets | high | investigation | The music room's page pictures, SO042A and SO042B (INIT2@0x21f, @0x224); MMODE loops ten (MMODE@0xd04..0xd47, @0x11d5). Not saved. |
| `0x375ba1` | music_unlocked_tracks | high | investigation | SETMEMOIR: the track id, or 0 for a locked one, in id order (SETMEMOIR@0x231..0x296); MMODE plays from it. Not saved, rebuilt by SETMEMOIR. |
| `0x375c0a` | option_item_tabs | high | investigation | OPINIT1, keyed 100 x page + item: the tab the item shows on (CONFIG1@0x1130): 1 pages 1 to 4 (21 items), 2 pages 6 to 9 (22), 3 pages 10 to 12 (8), 4 page 31 (4, CONFIGCV's character items), 5 page 13 (2). 57 items on pages 1 to 4, 6 to 13 and 31, base only. Not saved. |
| `0x376baa` | option_item_sort_codes | high | investigation | OPINIT1: the item's order on its page, 1 to 70; CONFIG1 sorts the open tab's items by option_page_orders[page] x 65536 + this (CONFIG1@0x10ea..0x1199). Not saved. |
| `0x377b4a` | option_item_controls | med | investigation | OPINIT1, keyed 200 x page + item: the item's control, 5 an ON/OFF switch (33 items), 1 a slider (11), 2 the master volume, 3 a volume (3), 4 a font choice (4), 6 a choice of two (戦闘ＦＰＳ); page 31 writes none. 19 reads in CONFIG1 (CONFIG1@0x12d5 ..). Not saved. |
| `0x379a8a` | option_item_gauge_styles | med | investigation | OPINIT1, keyed 200 x page + item: a slider's picture row, 1 to 4, drawn at (style - 1) x 16 (CONFIG1@0x27a8..0x2815, CONFIGCV@0xc66). 19 items. Not saved. |
| `0x37b9ca` | option_item_minimums | med | investigation | OPINIT1, keyed 200 x page + item: a slider's lowest value; not written, so 0 (CONFIG1@0xe18, @0x1088). Not saved. |
| `0x37d90a` | option_item_maximums | high | investigation | OPINIT1, keyed 200 x page + item: a slider's highest value, 100, 255, 1000 or 10000 (CONFIG1@0xe90, @0x275e). 19 items. Not saved. |
| `0x37f84a` | option_item_steps | high | investigation | OPINIT1, keyed 200 x page + item: a slider's step, 1, 10 or 100; the value is kept a multiple of it (CONFIG1@0xe39..0xe56, @0xeaa..0xed9). 19 items. Not saved. |
| `0x38178a` | option_page_orders | high | investigation | OPINIT2: each option page's order, 10 x page for pages 1 to 13 except page 7, 91 (OPINIT2@0x0..0x3c); CONFIG1 sorts by it (CONFIG1@0x115e). Ends right before VIINIT's first array. Not saved. |
| `0x3817b2` | glossary_sort_keys | high | investigation | VIINIT: the order, 10..1060 (VIINIT@0x0: entry 1 → 10); the table's leader; INFOVO sorts by it (INFOVO@0x910). Not saved. |
| `0x381b9a` | glossary_line_conditions | high | investigation | VIINIT: six conditions for each of six lines at 6 × line + k, each n the scene-seen flag G[0x346e06][n − 1]; a line shows when its first is 0 or any of its six is set (INFOVO@0xfb9..0x102c); line 0's open the entry (INFO@0x10a..0x199). Not saved. |
| `0x38a83a` | glossary_pictures | high | investigation | VIINIT: the entry's picture (VI001 …; INFOVO@0xd51), on 58 entries. Not saved. |
| `0x38ac23` | profile_sort_keys | high | investigation | CIINIT: the book's order, 10..350 (CIINIT@0x0); the table's leader; INFOCH sorts by it (INFOCH@0xbe3). Not saved. |
| `0x38b00b` | profile_line_characters | high | investigation | CIINIT: a character per line, 1..61; only column 0 is read: the profile opens once that character is in speaker_heard_flags (INFO@0x2a5..0x2e6). Not saved. |
| `0x38cb63` | profile_line_conditions | high | investigation | CIINIT: three conditions per line at 3 × line + k, scene-seen flags G[0x346e06][n − 1]; a line shows when its first is 0 or any is set (INFOCH@0x157e..0x161b); line 0's decide whether the profile opens (INFO@0x20c..0x29b). Not saved. |
| `0x391d6c` | character_form_conditions | high | investigation | CFINIT: three conditions per form at 3 × form + k, scene-seen flags; a form shows when its first is 0 or any is set (INFOCH@0xe5f..0xefc). Forms 2..7 of 8 characters have any. Not saved. |
| `0x3a07cc` | character_form_picture_offsets | high | investigation | CFINIT: a y offset for the book picture, −106 or −100 on 3 characters (INFOCH@0x166d..0x16d4). Not saved. |
| `0x3a55ec` | character_form_pictures | high | investigation | CFINIT: the form's picture in the book (VIC001AB …), drawn on element 0xc4 centred on x 0x395 at y 0x168 plus character_form_picture_offsets (INFOCH@0x166d..0x16d4). Not saved. |
| `0x3aa40c` | character_form_gallery_pictures | high | investigation | CFINIT: up to 25 pictures per form at 25 × form + k (CA faces), counted at INFOCH@0xf61..0xf94 and drawn on element 0xc6 centred on x 0x29d, standing on y 0x253 (INFOCH@0x1931..0x197f). Not saved. |
| `0x42452c` | character_form_figures | high | investigation | CFINIT: the form's figure picture (VIC001AA …), which FIGVIEWER sets as texture 0xc9 from figure_viewer_character and figure_viewer_form (FIGVIEWER@0x73d); INFOCH enables its button (INFOCH@0xfdc, @0x16ec). Not saved. |
| `0x42934c` | tip_sort_keys | high | investigation | TIINIT: the tip's sort key, 10 to 800; INFOTU sorts all 1000 by it (sort-indices-by-key-sum, INFOTU@0x910). 64 tips, 1 to 64, base only. Not saved. |
| `0x429734` | tip_pictures | high | investigation | TIINIT: the tip's picture, TI001.AGF .. TI062.AGF (INFOTU@0xd51, @0xd5f). Not saved. |
| `0x429b1c` | tutorial_box_x | high | investigation | TUINIT: the x of the tutorial's text box, 176 to 476 (TUTORIAL@0x41). 45 tutorials, 1 to 45, base only. Not saved. |
| `0x429f04` | tutorial_box_y | high | investigation | TUINIT: the y of the tutorial's text box, 50 to 566; TUTORIAL lays text layout 9 out there, 452 x 102 (TUTORIAL@0x4d..0x59). Not saved. |
| `0x42a2ec` | scenario_menu_ids | med | investigation | GAMESTART label_89d lists here the STINIT scenarios the start menu offers: those with a starting world whose conditions hold (GAMESTART@0x8bf..0xa3b); the count is scenario_menu_count. Not saved. |
| `0x42a303` | scenario_pictures | med | investigation | STINIT: a picture of the scenario (SO017H.AGF, $1$SO017O.AGF, $3$SO017P.AGF …) that SAVE shows (SAVE@0x2221, @0x2236). Not saved. |
| `0x42a321` | scenario_menu_pictures | med | investigation | STINIT: the start menu's three pictures of the scenario (SO021H.AGF, SO022H.AGF, SO023H.AGF …): GAMESTART@0x15f0 reads column 0, @0x1476 column 1, @0x169e column 2. Not saved. |
| `0x42a37b` | scenario_start_worlds | high | investigation | STINIT: the world the scenario starts in, a WRINIT branch: scenario 1 world 3, 2..7 world 1, 8 world 6, 9 world 15, 10 world 16, and 21, 26..29 their own number. GAMESTART lists the scenarios that have one (GAMESTART@0x8bf) and reads it again at @0xbca. Not saved. |
| `0x42a411` | scenario_voices | med | investigation | STINIT: two voices of the scenario (SON0916.OGG, DAM0554.OGG …), six scenarios have them; GAMESTART@0x1551 plays them. Not saved. |
| `0x42a44d` | scenario_unlock_profile_cells | med | investigation | STINIT: up to five shared-profile cells that must be nonzero for the scenario to be offered: GAMESTART@0xa3b loads G[0x346e06 + cell - 1] from the shared profile. Never written by STINIT or its fragments. Not saved. |
| `0x42a501` | character_history_pictures | high | investigation | CNINIT: the speaker's pictures in the text history (CF001A, CF001B …), column 0 for a line in name form 0 and column 1 for another form, drawn 0xcc × 0xa4 (HISTORY@0x1acf..0x1b1d). Nothing else reads them. Not saved. Columns: 0=name_form_0, 1=other_name_forms. |
| `0x42acd1` | voice_setting_name_colors | high | investigation | CVINIT: the default name colour, 0xffffff for settings 0..3; the table's leader. INITCONFIG4 copies it into voice_name_colors, −1 where it is 0 (INITCONFIG4@0x3d..0x76); INIT2 fills a −1 again (INIT2@0x2bf..0x303); CONFIGCV resets a setting to it (CONFIGCV@0x5b8). Not saved. |
| `0x42b0bc` | character_base_characters | high | investigation | CNINIT: the character whose voice the speaker has, its own id for most, the person for another appearance (8 → 7, 14 → 13, 34 → 21, 81..87 → 2, 3, 4, 6, 6, 18, 19). Every voiced page reads the voice setting through it, character_voice_settings[character_base_characters[adv_speaker_id]] (SC2100@0x1856..0x1879); 221 scripts read it. Not saved. |
| `0x42b4a4` | character_voice_settings | high | investigation | CVINIT, keyed by character id: the character's voice setting 4..24, 0 for none (CVINIT@0xb9: character 1 → 4; $1$CVINIT: 41 → 24). The page reads it through character_base_characters (SC2100@0x185d). Not saved. |
| `0x42b88c` | voice_setting_characters | high | investigation | CVINIT: the setting's character, 1..50 (CVINIT@0xb4: setting 4 → 1). The 設定 voice page shows column 0 of the labels and pictures once speaker_heard_flags has it, column 1 before (CONFIG2@0xf8f..0xfc3; CONFIGCV@0x7c6). Not saved. |
| `0x42bc74` | voice_setting_sort_keys | high | investigation | CVINIT: the voice page's order, 1000 narration, 980, 990 and 991 the generic voices, 40, 50 … the characters (CONFIG2@0xf38). Not saved. |
| `0x42c05c` | voice_setting_sample_voices | high | investigation | CVINIT: the sample voice the voice page plays (GAU0071.OGG …; CONFIG2@0xef7, CONFIGCV@0x605). Not saved. |
| `0x42c444` | voice_setting_pictures | high | investigation | CVINIT: two pictures (CV0000A, CV0000B …), column 0 once the setting's character is heard, column 1 before; the page lists only settings with a column-0 picture (CONFIG2@0xf6a) and draws the chosen one (CONFIG2@0x12d1..0x12ea). Not saved. Columns: 0=heard, 1=before_heard. |
| `0x42cffd` | character_sort_keys | high | investigation | CHINIT: the order, 10..9210 (CHINIT@0x5: character 1 → 10); MATTER sorts fleets by their leader's key (MATTER@0x1055). Not saved. |
| `0x42d3e5` | character_sexes | high | investigation | CHINIT: 1 male, 2 female, 3 neither, the generic voice settings 1..3 a speaker with no voice setting speaks with (SC2100@0x184a..0x18ad). SETUN copies the class character's into the unit G[0x79f728] (SETUN@0x2d9); FIELD@0x1e5c and TUMES read it. Not saved. Values: 1 Male, 2 Female, 3 Neither. |
| `0x42d7ce` | class_book_flags | high | investigation | CLINIT: 1 on 223 classes, those the class book counts with class_seen_flags (INFO@0x33c) and lists (INFOCL@0xa51). Not saved. |
| `0x42fede` | class_sort_keys | high | investigation | CLINIT: the order, 110..99980 (INFOCL@0xa1f, LEGEDIT@0x4e31, SETLEG@0x22a). Not saved. |
| `0x4325ee` | class_characters | high | investigation | CLINIT: the class's character, a CHINIT id 1..921: SETUN gives the unit its sex (SETUN@0x2d9), the class voices are recorded under it (CLASSCHANGE@0x120c, MAP@0x6565); MAP, FIELD, COMMITPARTY, AFTERMATH, RESULT, SETDUEL and TOURNEY read it. Not saved. |
| `0x434cfe` | class_offer_requirements | med | investigation | CLINIT: 101..263 on 55 classes (the の影 classes among them): LEGEDIT offers the class only while G[0x2f36b4][G[0xb19a]][1000][id] > 0 (LEGEDIT@0x4e6d..0x4e92). What that array counts is not tied (an item, probably). Not saved. |
| `0x43740e` | class_change_levels | high | investigation | CLINIT: the level a class change into the class needs, 10..30 (SETCC@0x9c..0xc6). Not saved. |
| `0x439b1e` | class_change_requirements | med | investigation | CLINIT: 103..265 on 24 classes: the class change needs G[0x2f36b4][G[0x50e190]][1000][id] > 0 (SETCC@0x5d..0x97), as class_offer_requirements. Not saved. |
| `0x43c22e` | class_from_classes | high | investigation | CLINIT: the class it changes from (12 ← 11). SETCC offers up to four classes whose from-class is its argument and whose level and requirement hold (SETCC@0x21..0xfd); MAP's events follow it back two steps (MAP@0x15f82..0x15fb8); ADDUN, REMOVEUN, COUNTFORCE, LEGEDIT, INFOCL, SETLEG and DRAWUNITINFO read it. Not saved. |
| `0x43e93e` | class_boss_numbers | low | investigation | CLINIT: 1..43 on 42 classes, bosses; MAP reads it 49 times, FIELD, BRIEF, DRAWLEGINFO and SETUN too. Not decoded. Not saved. |
| `0x44104e` | class_flags_1 | low | investigation | CLINIT: 1 on 29 classes; INFOCL, FIELD and EXECMAGIC read it. Not decoded. Not saved. |
| `0x44375e` | class_flags_2 | low | investigation | CLINIT: 1 on 91 classes; LEGEDIT@0x4e99, ADDUN and RUSESEEK read it. Not decoded. Not saved. |
| `0x445e6e` | class_attack_types | high | investigation | CLINIT: the attack type, named by AFINIT's GS[0x17e3b + v]: 1 近接, 2 間接, 3 魔術 (DRAWUNITINFO@0xb4c..0xb77; FIELD, RTN_U022). Not saved. Values: 1 Melee, 2 Ranged, 3 Magic. |
| `0x44857e` | class_domains | high | investigation | CLINIT: the domain, named by INIT2's GS[0x17e59 + v]: 1 陸, 2 海, 3 空, drawn when not 0 (DRAWUNITINFO@0xb80..0xbb4; SETLEG, FIELD@0x6584, SETSSBONUS). Not saved. Values: 1 Land, 2 Sea, 3 Air. |
| `0x44ac8e` | class_panel_numbers | low | investigation | CLINIT: 2..6, a number the unit panel draws in 2 digits at (0xe9, 0x7b) (DRAWUNITINFO@0xbbd); SETLEG reads it 6 times. Not decoded. Not saved. |
| `0x44d39e` | class_races | high | investigation | CLINIT: the race 1..15, named by AFINIT's GS[0x17e45 + v] (1 人間 … 6 天使, 7 魔族, 10 不死, 12 創造, 13 神格, 15 一般; DRAWUNITINFO@0xcd7); SETSSBONUS and COMMITPARTY read it. Not saved. Names: `race_names`, element 0 naming 0. |
| `0x44faae` | class_personalities | high | investigation | CLINIT: the personality, an MNINIT id 1..7, drawn with its name (DRAWUNITINFO@0xca8); FIELD copies it into field_personality_argument and the unit's G[0x7a0380] (FIELD@0x1e9a); EXECMAGIC, MAGICACT and TACTICS read it. Not saved. |
| `0x4521be` | class_max_troops | high | investigation | CLINIT: the most troops a unit of the class has, 1, 3 or 9 (SETUN@0xb6), drawn as troops / most (DRAWUNITINFO@0xc10..0xc5f); 15 scripts read it. Not saved. |
| `0x4548ce` | class_battle_values | low | investigation | CLINIT: 50..100; FIELD reads it 16 times, EXECMAGIC too. Not decoded. Not saved. |
| `0x456fde` | class_min_levels | med | investigation | CLINIT: the lowest level, 1..70; DRAWUNITINFO clamps the level between it and class_max_levels (DRAWUNITINFO@0xc8..0x28b). Not saved. |
| `0x4596ee` | class_base_levels | high | investigation | CLINIT: the level the stats start from, 1..70: SETUN computes level − it (SETUN@0x5f). Not saved. |
| `0x45bdfe` | class_max_levels | med | investigation | CLINIT: the highest level, 15..99 (DRAWUNITINFO@0xc8..0x28b); 12 scripts read it. Not saved. |
| `0x45e50e` | class_base_stats | high | investigation | CLINIT: the nine base stats. SETUN computes stat k = base + (level − class_base_levels) × growth / 100 into the unit (SETUN@0xc2..0x2cb): column 0 times the troops is the HP G[0x79f480], times class_max_troops the most HP G[0x79f4a8]; columns 1..8 go to G[0x79f4d0] … G[0x79f5e8], 0x28 apart. Column 4 is the speed (RTN_U011@0x63, FIELD@0x148c); column 7 is 999 on all. The others are not decoded. Not saved. |
| `0x47449e` | class_stat_growths | high | investigation | CLINIT: the growth per level of each base stat, in hundredths (SETUN@0xc2..0x2cb); columns 5, 7 and 8 are not written. Not saved. Shown as the value × 0.01. |
| `0x48a42e` | class_edit_values | low | investigation | CLINIT: 2..999 on 104 classes; LEGEDIT reads it 24 times, MAP too. Not decoded. Not saved. |
| `0x49b59e` | class_recovery_values | low | investigation | CLINIT: 1..135 on 148 classes; CALCRECOVERY and INFOCL read it. Not decoded. Not saved. |
| `0x4ac70e` | class_party_costs | low | investigation | CLINIT: 100..7777; COMMITPARTY adds it into G[0x79e41c] for each unit committed (COMMITPARTY@0xf5..0x103). A cost probably; not decoded. Not saved. |
| `0x4aee1e` | class_unread_flags | low | investigation | CLINIT: 1 on 217 classes; no script reads it. Not saved. |
| `0x4b152e` | class_skills | high | investigation | CLINIT: the class skill, a SKINIT id 1..34: SETUN gives it to the unit G[0x79f610] (SETUN@0x2f3); the unit panel draws its name GS[0x155ff + v] and level Ⅰ..Ⅴ, or なし (DRAWUNITINFO@0xd14..0xd6b). Not saved. |
| `0x4b3c3e` | class_skill_levels | high | investigation | CLINIT: the unit levels at which the class skill's level rises, 1, 10, 20, 30, 40 for most; SETUN counts them into the unit's skill level G[0x79f638] (SETUN@0x333). Not saved. |
| `0x4c4dae` | class_boss_pictures | med | investigation | CLINIT: CP999AA on 38 boss classes; DRAWLEGINFO and DRAWUNITINFO read it. Not saved. |
| `0x4c74be` | class_portraits | med | investigation | CLINIT: six portraits (CP001AB …); MAP reads them 192 times, FIELD, LEGEDIT and others too. Not saved. |
| `0x4d5f1e` | class_battle_pictures | med | investigation | CLINIT: four battle pictures (BU001D, BU002A …); FIELD reads them. Not saved. |
| `0x4dfb5e` | class_voices | high | investigation | CLINIT: the class's voices by situation, columns 3..18 written (MWP0001.OGG, ANA0123.OGG …): column 3 at a class change (CLASSCHANGE@0x12c2), 5 on the map (MAP@0x6553), 18 at the result (RESULT@0x1a7b), FIELD's situation in battle (FIELD@0x7911). Not saved. |
| `0x50e198` | skill_bonus_slots | high | investigation | SKINIT: the slot of the SETSSBONUS chain G[0x7d1aa2] that applies the skill (FIELD@0x27fc..0x2824): 0 (SETSSBONUS) on the base skills, 3 ($3$SETSSBONUS) on $3$SKINIT's 24..34. Not saved. |
| `0x50e1fc` | skill_book_flags | high | investigation | SKINIT: 1 when the skill has a book entry, all 34. INFO counts these and marks each seen in skill_seen_flags (INFO@0x4dc..0x51e); INFOSK lists only these (INFOSK@0x942). Not saved. |
| `0x50e260` | skill_book_orders | high | investigation | SKINIT: the book order, 10..340; INFOSK sorts the 100 ids by it (INFOSK@0x910). Not saved. |
| `0x50e2c4` | skill_kinds | low | investigation | SKINIT: a kind, 1, 2, 4, 5 or 7; no script reads it. Not saved. |
| `0x50e328` | skill_level_values | high | investigation | SKINIT: the skill's value at levels 1..5 (5, 10, 15, 20, 25 on 1..3). SETSSBONUS adds it to a stat of every unit on the holder's side or takes it from the other side's (SETSSBONUS@0xb2..0xda, @0x24b..0x26c). Not saved. |
| `0x50e581` | device_book_flags | high | investigation | DVINIT: 1 when the device has a book entry, 1..17. INFO counts these and marks each seen in device_seen_flags (INFO@0x473..0x4b5); INFODV lists them (INFODV@0x942). Not saved. |
| `0x50e5e5` | device_orders | high | investigation | DVINIT: the order, 10..180; DOCK, INFODV, MAP and MATTER sort the 100 ids by it (INFODV@0x910, DOCK@0x1412). SETSHIP raises only a device with one (SETSHIP@0x495..0x49c). Not saved. |
| `0x50f203` | item_book_flags | high | investigation | ITINIT: 1 when the item has a book entry, 170 items (not 99). INFO counts these with item_seen_flags (INFO@0x3a3..0x3e3); INFOIT lists only these (INFOIT@0x942). Not saved. |
| `0x50f9d3` | item_carry_over_flags | high | investigation | ITINIT: 1 when a new game takes the item over: GAMESTART loads the stock of these items from the shared profile (GAMESTART@0xe3f..0xe58), which GAMECLEAR stored (GAMECLEAR@0x14e1). On all of kinds 2 and 3 and 14 of kind 1. Not saved. |
| `0x5101a3` | item_orders | high | investigation | ITINIT: the order, 10..17070; INFOIT sorts 2000 ids by it (INFOIT@0x910), ITEM 1000 (ITEM@0x7c1). Not saved. |
| `0x510973` | item_kinds | high | investigation | ITINIT: the kind, 1 the rings and other unique items (1..37, 99), 2 equipment and orbs (101..265), 3 ruse cards (401..447), 5 materials (1001..1707). ADDITEM ignores kind 0, turns kind 5 into force_resources and stocks the rest (ADDITEM@0x6..0x22); ITEM, MAP, SHOP and SHOWDIALOG read it. Not saved. Values: 1 Special item, 2 Equipment, 3 Ruse card, 5 Material. |
| `0x511143` | item_material_grades | high | investigation | ITINIT: a material's grade, 1..3: MAP raises material_top_grades of each resource the zone's harvest yields to it (MAP@0x1544c..0x154d1); ATLAS draws marks for 2 and 3 (ATLAS@0x1267..0x128a). Not saved. |
| `0x511913` | item_resource_yields | high | investigation | ITINIT: what a material yields of each of the seven resources (column k the k-th of INIT2's resource names, 鉱物 0 … 水 6). ADDITEM adds column k x count to force_resources (ADDITEM@0x29..0xdc); ADDLEGSTOCK, MAP, ATLAS, SHOWDIALOG read it. Not saved. |
| `0x514fc3` | item_magics | high | investigation | ITINIT: the MAINIT magic the item teaches, on 14 items (the rings 1..6 teach 1, 4, 7, 10, 13, 16). AFTERMATH and GAMESTART set force_learned_magics for it when they give the item (AFTERMATH@0x23a..0x25b, GAMESTART@0x11b3..0x11d8); MAP reads it too (MAP@0xf967, @0x1407d, @0x163f6). Not saved. |
| `0x515793` | item_pictures | high | investigation | ITINIT: the item's picture, IT0001.AGF on item 1; the appends' are packed ids. INFOIT, ITEM, SHOP, DOCK, BRIEF and SHOWDIALOG draw it. Not saved. |
| `0x515f64` | personality_side_values | low | investigation | MNINIT: 0..9, a row indexed by G[0x798082] = G[0x79e3fe][side]; FIELD copies the cell into the unit's G[0x79f660] (FIELD@0x1f08..0x1f3a); EXECMAGIC, MAGICACT and TACTICS read it. Not decoded further. Not saved. |
| `0x5161bc` | personality_gauge_thresholds | low | investigation | MNINIT: 18000..30000, 1800 for 99; compared with the unit's gauge G[0x7a0600], clearing flag bit 8 (FIELD@0xc5f2). Not decoded further. Not saved. |
| `0x516220` | personality_retreat_thresholds | med | investigation | MNINIT: column 0 the HP percentage below which UNRTN calls the unit's retreat script (普通 5, 気弱 20; UNRTN@0x144..0x1bc); column 1 (10..50) has no reader found. Not saved. Columns: 0=retreat_hp_percent. |
| `0x5162e8` | personality_prey_values | low | investigation | MNINIT: 1..2; SETPREY reads it (SETPREY@0x525). Not decoded. Not saved. |
| `0x516414` | personality_prey_weights | low | investigation | MNINIT: 1..3; SETPREY reads it (SETPREY@0x2b..0x94). Not decoded. Not saved. |
| `0x5168c8` | routine_step_orders | high | investigation | RTINIT: the step's order, 10..60, the table's leader; UNRTN sorts the routine's 100 steps by it (UNRTN@0x253..0x263). Not saved. |
| `0x52ef68` | routine_step_rules | high | investigation | RTINIT: the step's rule; rule n runs the script UNRTN keeps in local 0xd8 + n, RTN_U001 … RTN_U092 (UNRTN@0x0..0x50, @0x2b8..0x2cd); rule 31 has none; 0 skips the step (UNRTN@0x2a5). Not saved. |
| `0x5f2473` | deed_first_scores | high | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): the score a done deed adds to deed_first_score_total (5 or 10; SETDEED@0xc4..0xd2). Not saved. |
| `0x5f285b` | deed_second_scores | high | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): the score a done deed adds to deed_second_score_total (5 or 10; SETDEED@0xd7..0xe5). Not saved. |
| `0x5f2c43` | deed_required_bits | med | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): column k names a cell: bit k of G[0xd8b2 + value] must be set (SETDEED@0x123..0x15c). Never written. Not saved. |
| `0x5f3413` | deed_minimum_counts | med | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): the least G[0xffc2], a count LEGEDIT raises (SETDEED@0xf0..0x105). Never written. Not saved. |
| `0x5f37fb` | deed_required_cells | med | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): G[0xffc3 + value] must be nonzero (SETDEED@0x160..0x18a). Never written. Not saved. |
| `0x5f3be3` | deed_required_flags | high | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): flag numbers that must be true (7001..7060, one each on ids 2..11; SETDEED@0x1a8..0x1e1). Not saved. |
| `0x5f479b` | deed_barring_flags | med | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): flag numbers that must be false (SETDEED@0x202..0x23b). Never written. Not saved. |
| `0x5f5354` | map_event_sort_keys | high | investigation | CAINIT: the order, 1..7020; MAP's turn tries the events by it and fires the first whose conditions hold; 0 never fires (MAP@0x15d65..0x15dcf). Not saved. |
| `0x5f573c` | map_event_sides | med | investigation | CAINIT: when set, the player's force G[0xb19a] must be this one, 1..11 (MAP@0x15df6..0x15e19). Not saved. |
| `0x5f5b24` | map_event_fleet_values | low | investigation | CAINIT: when set, the side needs a fleet whose G[0x344c48] equals it (MAP@0x15e28..0x15eb6). No layer writes it. Not saved. |
| `0x5f5f0c` | map_event_classes | med | investigation | CAINIT: with map_event_fleet_conditions, the side needs a fleet with a unit of this class or of one up to two steps from it by class_from_classes (11, 21, 31; MAP@0x15ec6..0x15fe5). Not saved. |
| `0x5f62f4` | map_event_fleet_conditions | med | investigation | CAINIT: 1 when the event needs a fleet; the effect then clears the fleet's G[0x3437f8] (MAP@0x15e1a, @0x1624b..0x1626e). Not saved. |
| `0x5f66dc` | map_event_control_changes | med | investigation | CAINIT: 支配力 gained or lost, −10..20, through G[0x3518b0] (MAP@0x16273..0x16288). Not saved. |
| `0x5f6ac4` | map_event_resource_changes | med | investigation | CAINIT: resources gained or lost, seven kinds, −120..1000 (MAP@0x16333, @0x16345). Not saved. |
| `0x5f861c` | map_event_items | med | investigation | CAINIT: an item given to the side through ADDITEM, 1..1205 (MAP@0x163ca..0x163f3). Not saved. |
| `0x5f8a04` | map_event_joining_classes | med | investigation | CAINIT: a class that joins through ADDUN (303, 2551; MAP@0x16447..0x16470). Not saved. |
| `0x5f8dec` | map_event_set_flags | high | investigation | CAINIT: a story flag the event sets, G[0x13b9][n − 1] = 1 (8202..8207; MAP@0x16473..0x16496). Not saved. |
| `0x5f91d4` | map_event_chances | high | investigation | CAINIT: the chance in percent, 1..100 (MAP@0x16018..0x16040). Not saved. |
| `0x5f95bc` | map_event_max_counts | high | investigation | CAINIT: the most times the event fires, 1 or 5, against the saved count G[0x1fc723][event] (MAP@0x16041..0x1606b). Not saved. |
| `0x5f99a4` | map_event_intervals | high | investigation | CAINIT: the turns between two firings, 3..10, against the saved last turn G[0x1fcb0b][event] (MAP@0x1606c..0x160b9). Not saved. |
| `0x5f9d8c` | map_event_places | med | investigation | CAINIT: when set, G[0x9df0] must be this, 1 or 7 (MAP@0x160ba..0x160dd). Not saved. |
| `0x5fa174` | map_event_first_turns | med | investigation | CAINIT: the event waits while it is above the turn G[0xb19f] (MAP@0x160de); on ids 701 and 702. Not saved. |
| `0x5fa55c` | map_event_flag_conditions | med | investigation | CAINIT: when set, G[0xb19b] & 1 is needed (MAP@0x15ff4..0x16017); on event 1. Not saved. |
| `0x5fa944` | map_event_min_values_1 | low | investigation | CAINIT: the event waits while it is above G[0xb19d] (MAP@0x160f4). No layer writes it. Not saved. |
| `0x5fad2c` | map_event_min_values_2 | low | investigation | CAINIT: the event waits while it is above G[0xb19e] (MAP@0x1610a). No layer writes it. Not saved. |
| `0x5fb114` | map_event_min_values_3 | low | investigation | CAINIT: 2..6; the event waits while it is above the side's G[0x1fefc4] (MAP@0x16120..0x1613c). Not saved. |
| `0x5fb4fc` | map_event_min_resources | med | investigation | CAINIT: lower bounds on the side's seven resources G[0x1ff08c][side][7] (MAP@0x1615a..0x1617e). No layer writes it. Not saved. |
| `0x5fd054` | map_event_required_flags | high | investigation | CAINIT: up to three story flags n, each requiring G[0x13b9][n − 1] == 1 (MAP@0x1619f..0x161d8). Not saved. |
| `0x5fdc0c` | map_event_forbidding_flags | high | investigation | CAINIT: up to three story flags n, any of them set keeping the event back (MAP@0x161f9..0x16232). Not saved. |
| `0x5fe7c4` | map_event_pictures | high | investigation | CAINIT: the event's picture (AM904A …), set as texture 0xa3 and drawn centred on the fleet's place unless option bit G[0xa9bd] & 1 is set (MAP@0x24100..0x241ea). Not saved. |
| `0x5febac` | map_event_unread_values_1 | low | investigation | CAINIT: 2 on 73 events; no script reads it. Not saved. |
| `0x5fef94` | map_event_draw_modes | low | investigation | CAINIT: 1 on 53 events, gfx-draw-color's mode for the picture (MAP@0x2422f). Not saved. |
| `0x5ff37c` | map_event_picture_widths | med | investigation | CAINIT: the picture's width, 56..256 (MAP@0x241a1..0x241d9). Not saved. |
| `0x5ff764` | map_event_picture_heights | med | investigation | CAINIT: the picture's height, 128..640 (MAP@0x241a8..0x241d9). Not saved. |
| `0x5ffb4c` | map_event_animation_arg3 | low | investigation | CAINIT: 3..20, the third argument of the picture's animate-gfx-srcrect-target (MAP@0x2424d). Not saved. |
| `0x5fff34` | map_event_unread_values_2 | low | investigation | CAINIT: 1..5 on 73 events; no script reads it. Not saved. |
| `0x60031c` | map_event_animation_arg2 | low | investigation | CAINIT: 9..30, the second argument of the picture's animate-gfx-srcrect-target (MAP@0x24246). Not saved. |
| `0x600704` | map_event_animation_arg1 | low | investigation | CAINIT: 270..1200, the first argument of the picture's animate-gfx-srcrect-target (MAP@0x2423f). Not saved. |
| `0x600aec` | map_event_picture_offsets_x | low | investigation | CAINIT: 30 on 24 events, set-gfx-geom3-c's first argument for the picture (MAP@0x24218..0x24226). Not saved. |
| `0x600ed4` | map_event_picture_offsets_y | low | investigation | CAINIT: −250..20, set-gfx-geom3-c's second argument for the picture (MAP@0x2421f..0x24226). Not saved. |
| `0x6012bc` | map_event_picture_scales | med | investigation | CAINIT: the picture is scaled to 100 + it percent (MAP@0x241f3..0x2420f). No layer writes it. Not saved. |
| `0x6016a4` | map_event_sounds | high | investigation | CAINIT: a sound effect the event plays (SE072.WAV …; MAP@0x240d8..0x240ed). Not saved. |
| `0x601a8c` | map_event_sound_delays | med | investigation | CAINIT: 200 or 1000, schedule-sfx-start's time for the sound (MAP@0x240f2..0x240f9). Not saved. |
| `0x601e74` | attack_type_affinities | low | investigation | AFINIT: a percent per pair of attack types, 10 x type + other type: 近接 100/120/80, 間接 80/100/120, 魔術 120/80/100 against types 1/2/3, copied from inline arrays of 11 cells (AFINIT@0x5, @0xf, @0x19). No script reads these cells. Not saved. |
| `0x601edd` | battle_animation_effects | high | investigation | BTANINIT2: the BTANINIT effect in each slot 0..6, the table's leader; 0 leaves the slot empty. DRAWEFFECT copies it to battle_effect_in_play and walks the BTANINIT chain (DRAWEFFECT@0xf8..0x164). Not saved. |
| `0x603a35` | battle_animation_effect_starts | high | investigation | BTANINIT2: the slot's start in ms, the first operand of animate-gfx-srcrect-target (DRAWEFFECT@0x285..0x2ac) and the base of the sound's delay (DRAWEFFECT@0x57e..0x597). Not saved. |
| `0x60558d` | battle_animation_lengths | high | investigation | BTANINIT2: the animation's length, 200..1250: DRAWEFFECT@0x61 (0 when G[0xa9bd] bit 2 is set) and EXECMAGIC's fades (EXECMAGIC@0x1023, @0x1193). Not saved. |
| `0x605975` | battle_effect_pictures | high | investigation | BTANINIT: the slot's picture, loaded as texture 0xb6 + slot (DRAWEFFECT@0x1a1..0x1c4); 0 leaves the slot empty. Not saved. |
| `0x60597c` | battle_effect_kinds | low | investigation | BTANINIT: 2 on every effect; no script reads it (DRAWEFFECT@0x5 only clears it). Not saved. |
| `0x605983` | battle_effect_draw_modes | med | investigation | BTANINIT: the first operand of gfx-draw-color (DRAWEFFECT@0x275), 1 on 28 effects. Not saved. |
| `0x60598a` | battle_effect_widths | high | investigation | BTANINIT: the frame's width, drawn centred (DRAWEFFECT@0x1e7..0x21f). Not saved. |
| `0x605991` | battle_effect_heights | high | investigation | BTANINIT: the frame's height, drawn centred (DRAWEFFECT@0x1ee..0x21f). Not saved. |
| `0x605998` | battle_effect_sheet_columns | high | investigation | BTANINIT: the sheet's columns, an operand of animate-gfx-srcrect-target (DRAWEFFECT@0x2a5). Not saved. |
| `0x60599f` | battle_effect_sheet_rows | med | investigation | BTANINIT: the sheet's rows; no script reads it (DRAWEFFECT@0x1e only clears it). Not saved. |
| `0x6059a6` | battle_effect_frame_counts | high | investigation | BTANINIT: the frame count (DRAWEFFECT@0x29e). Not saved. |
| `0x6059ad` | battle_effect_lengths | high | investigation | BTANINIT: the effect's length in ms (DRAWEFFECT@0x297; with the slot's start it sets the end, @0x167..0x19c). Not saved. |
| `0x6059b4` | battle_effect_x_offsets | high | investigation | BTANINIT: the centre's x offset (DRAWEFFECT@0x25e..0x26c). Not saved. |
| `0x6059bb` | battle_effect_y_offsets | high | investigation | BTANINIT: the centre's y offset (DRAWEFFECT@0x265..0x26c). Not saved. |
| `0x6059c2` | battle_effect_scale_changes | high | investigation | BTANINIT: the scale change, drawn at 100 + it percent (DRAWEFFECT@0x239..0x255). Not saved. |
| `0x6059c9` | battle_effect_sounds | high | investigation | BTANINIT: the sound (DRAWEFFECT@0x54f..0x579). Not saved. |
| `0x6059d0` | battle_effect_sound_delays | high | investigation | BTANINIT: the sound's delay after the slot's start (DRAWEFFECT@0x589..0x597). Not saved. |
| `0x6059d7` | battle_unit_effect_marks | med | investigation | The cast's mark on each battle unit, cleared by EXECMAGIC (EXECMAGIC@0x2f): DRAWEFFECT draws slots 4 and 5 on each unit marked 1 or more and slot 6 on each marked 2 or more, and plays slot 6 only when some unit is marked 3 or more (DRAWEFFECT@0x91..0xa6, @0x3ca..0x3fb); MAGICACT moves the target only when its mark is 2 or more (MAGICACT@0x33..0x41). Not saved. |
| `0x605ba4` | world_map_tile_columns | med | investigation | WRINIT: the world map's columns of tiles, 1 to 3 (MAP@0x1b8, INITGAME@0x18f, ATLAS@0x0, LEGEDIT@0x8ddb). Not saved. |
| `0x605ba5` | world_map_tile_rows | med | investigation | WRINIT: the world map's rows of tiles, 2 to 4 (MAP@0x1bf, INITGAME@0x196, ATLAS@0x7). Not saved. |
| `0x605ba6` | world_map_tiles | med | investigation | WRINIT: the world map's tile pictures (AL001A.AGF … AL001L.AGF), 0 past the map's size; SETMAPTEX@0x58 loads them. Not saved. |
| `0x605bb2` | world_map_atlas_pictures | low | investigation | WRINIT: two pictures of the world (AT001A.AGF, AT001B.AGF …): ATLAS@0x771 reads the first, SETMAPTEX@0x687 and LEGEDIT@0x651d the second. Not saved. |
| `0x605bc2` | zone_order_keys | med | investigation | ZOINIT: 10 x n in listing order; above 0 marks a zone of the world (SETRUIN@0x35a, SETREIN@0x1f1, SETADJOIN, SORTN, ROADSEEK, DRAWZONEPOLY@0x51, RUSESEEK@0x518). Not saved. |
| `0x605faa` | zone_groups | med | investigation | ZOINIT: the zone's group, 1 to 50: SETHARVEST counts per group, and a REINIT legion of reinforcement_zone_groups lands in the first zone of its group with no legion (SETREIN@0x264..0x2a1). Not saved. |
| `0x606392` | zone_battle_fields | med | investigation | ZOINIT: the battle field of a battle in the zone, the FIINIT and FMINIT selector G[0x10805] (BRIEF@0x1df6, MAP@0x12f6d); 1 to 373. Not saved. |
| `0x60677a` | zone_start_legion_sets | med | investigation | ZOINIT: the set of a legion the zone starts with (only world 3, zones 3 and 6: 104, 103); for a new world SETWORLD gives a free legion this set G[0x3434d8], runs SETLEG and puts it in the zone G[0x7923d1] (SETWORLD@0x366..0x3b3). Not saved; the legion's cells are. |
| `0x606b62` | zone_start_legion_sides | low | investigation | ZOINIT: the side of the zone's starting legion (12 for both; SETWORLD@0x29a..0x2e5). Not saved. |
| `0x60c53a` | zone_polygon_point_counts | med | investigation | WORLDxx: the number of points of the zone's polygon (SETRUIN@0x34c..0x38c, @0x3d9). SETWORLD label_641 clears it before the walk. Not saved. |
| `0x60c922` | zone_polygon_x | med | investigation | WORLDxx: the x of each point of the zone's polygon (SETRUIN@0x39a; point-in-polygon at SETRUIN@0x3e0). Not saved. |
| `0x624fc2` | zone_polygon_y | med | investigation | WORLDxx: the y of each point of the zone's polygon (SETRUIN@0x3b1). Not saved. |
| `0x7629ca` | sea_area_order_keys | med | investigation | MOINIT: 10 x n in listing order; above 0 marks an area of the world (MAP@0x1da1, SETMAPTEX@0x1bb, SETWORLD@0x13f, SETREIN@0x140, LANESEEK@0x92, the RTN_S routines). Not saved. |
| `0x762db2` | sea_area_crossing_needs | low | investigation | MOINIT: where above 0 (always 1, 68 areas), an index into the fleet's G[0x3408b2 + 100 x fleet + k] that LANESEEK compares with sea_area_crossing_levels (LANESEEK@0x16..0x3e, @0x175..0x1fc). Not saved. |
| `0x76319a` | sea_area_crossing_levels | low | investigation | MOINIT: the level of the area's crossing need, 1 to 3 (LANESEEK@0x37, @0x1ad, @0x1d7); DVINIT's devices speak of crossing 潮流, then 無風, then 岩礁, which fits three levels (not checked). Not saved. |
| `0x763582` | sea_area_battle_fields | med | investigation | MOINIT: the battle field of a battle in the area (81, 82 or 79), the FIINIT and FMINIT selector G[0x10805] when the fleet's ship names none (BRIEF@0x1dd9, FIELD@0x5f6). Not saved. |
| `0x76396a` | sea_area_start_fleets | med | investigation | MOINIT: a fleet the area starts with: for a new world SETWORLD takes a free fleet slot and sets its G[0x340592] to this value (1..6 in most worlds, 15, 16, 38, 39), runs SETSHIP mode 1 and puts the fleet in the area (SETWORLD@0x107..0x1f3). Not saved; the fleet's cells are. |
| `0x763d52` | sea_area_start_fleet_sides | med | investigation | MOINIT: the side of the area's starting fleet, the fleet's G[0x3405f6] (SETWORLD@0x1c0..0x1ce); 1..6 in most worlds, 11, 12, 14, 47. Not saved. |
| `0x76413a` | sea_area_marker_needs | low | investigation | MOINIT: an index into the fleet's G[0x3408b2][fleet] (18 or 2); when the fleet's value falls short of sea_area_marker_levels, MAP plays a sound and draws the area's marker (MAP@0x26d2f..0x26e63). Not saved. |
| `0x764522` | sea_area_marker_levels | low | investigation | MOINIT: the level the marker test asks for, 1 to 3 (MAP@0x26d54). Not saved. |
| `0x76490a` | sea_area_entry_costs | low | investigation | MOINIT: an amount MAP takes from the side's G[0x30bd54][side], not below 1, for the area (1 or 5; MAP@0x168e7..0x16934). What G[0x30bd54] holds is not read. Not saved. |
| `0x76684a` | sea_area_markers | med | investigation | MOINIT: the area's marker, a 160 x 160 row of texture 0x66 (1 on 88 areas); 0 is none (MAP@0x26d19, @0x26dc9..0x26dde). Not saved. |
| `0x766c32` | sea_area_marker_frame_counts | med | investigation | MOINIT: the frames of the marker's animation (12; MAP@0x26e55..0x26e63). Not saved. |
| `0x767fba` | sea_area_marker_loop_times | med | investigation | MOINIT: the marker's animation time (360; MAP@0x26e44). Not saved. |
| `0x7683a2` | sea_area_blockade_pictures | high | investigation | MOINIT: the picture drawn over the area while it is shut (BL01_213.AGF, BL02_047.AGF, $3$BL29_043.AGF); an area with one is shut while blockade_open_flags is 0: LANESEEK@0x10a and MAP@0x1db6 refuse it, SETMAPTEX@0x1d0..0x216 loads the picture, MAP@0x17376..0x173f4 draws it. Not saved. |
| `0x76878a` | sea_area_blockade_offsets_x | med | investigation | MOINIT: an x offset of the blockade picture (MAP@0x173ca). Never written. Not saved. |
| `0x768b72` | sea_area_blockade_offsets_y | med | investigation | MOINIT: a y offset of the blockade picture (-160 on one area; MAP@0x173e6). Not saved. |
| `0x768f5a` | sea_area_blockade_links | med | investigation | MOINIT: a sea area whose blockade must be open before this area is passable (47 or 43; LANESEEK@0x135..0x14a, MAP@0x1de0..0x1dfc, SETREIN@0xb1c). Not saved. |
| `0x769342` | sea_area_world_exits | high | investigation | MOINIT: a way to another world: column 0 the world, column 1 the area of arrival (area 213 of worlds 1 and 6: world 2, area 1). MAP offers the move when a fleet reaches it and sets world_destination and world_destination_area (MAP@0x16cca..0x16e37). Not saved. |
| `0x769b12` | sea_area_map_x | med | investigation | WORLDxx: the sea area's x on the world map (WORLD01 writes it; MAP@0x1735e, @0x26d98; above 0 marks a placed area, SETWORLD@0x12a, SETREIN@0x132). Not saved. |
| `0x769efa` | sea_area_map_y | med | investigation | WORLDxx: the sea area's y on the world map (MAP@0x1736a, @0x26dad). Not saved. |
| `0x7815fb` | faction_sort_keys | med | investigation | FBINIT: a faction's sort key (10..1030; faction 0 is 990). MAP@0x4eb1, @0xc864, @0xce80 and @0xd1d2 sort the forces on it with sort-indices-by-key-sum; MATTER@0xff5 reads it. Not saved. |
| `0x7816c3` | faction_leaders | med | investigation | FBINIT: a faction's leader, a character id (1..796, 98 factions). GAMESTART@0x1248 makes it the speaker G[0x3518b1] for the faction's voices, its voice setting found through CHINIT's G[0x42d3e5]; FIELD@0x41a, SETDUEL@0x8f..0xad and AFTERMATH@0x10a..0x118 find the leader's legion by comparing it with CLINIT's G[0x4325ee][class]. Not saved. |
| `0x78178b` | faction_start_ranks | med | investigation | FBINIT: a faction's starting rank (always 1, 34 factions). SETFORCE@0x7b copies it into force_ranks. Not saved: the copy is. |
| `0x781853` | faction_rank_periods | med | investigation | FBINIT: turns per rank gained (always 30, 33 factions). MAP@0x11e47..0x11eb0 adds one to the force in turn's force_ranks whenever the turn count G[0xb19f] is a multiple of it, up to 10. Not saved. |
| `0x78191b` | faction_unit_levels | med | investigation | FBINIT: the base level of the faction's units (5..70). SETLEG@0x31d, ADDUN@0x310 and MAP@0x12491 start a unit at the larger of it and the class's own. Not saved: the levels SETLEG writes are. |
| `0x7819e3` | faction_level_periods | med | investigation | FBINIT: turns per level gained (5..14). SETLEG@0x3a3..0x3f6, ADDUN@0x36f and MAP@0x12517 add G[0xb19f] / it to a new unit's level. Not saved. |
| `0x781aab` | faction_ai_policies | low | investigation | FBINIT: a faction's AI policy (1..6, 85 factions). SETFORCE@0x8e copies it into force_ai_policies, which the AI routines SMVRTN, MVRTN, SATRTN, SORTN and RSRTN branch on; what each value does is not read. Not saved: the copy is. |
| `0x781b73` | faction_colours | high | investigation | FBINIT: a faction's colour, 0xRRGGBB (0xff0000, 0xffffff, 0xff). ATLAS@0x999 (gfx-draw-color), ATLAS@0xa79, MAP@0x22f73 and MAP@0x26bc4. Not saved. |
| `0x781c3b` | faction_flagship_kinds | med | investigation | FBINIT: the ship kind (an SBINIT id, 1..95) of the faction's flagship. SETFORCE@0x9a..0x102 finds the ship slot k whose ship_kinds[k] equals it and puts k in force_flagships. Not saved: the copy is. |
| `0x781d03` | faction_start_resources | med | investigation | FBINIT: a faction's seven starting resources (20..5000). SETFORCE@0x119..0x13d copies them into force_resources. The seven are likely INIT2's 鉱物, 植物, 財宝, 家畜, 魔品, 木材 and 水 (GS[0x17e5a]..), an inference. Not saved: the copy is. |
| `0x78227b` | faction_legion_sets | high | investigation | FBINIT: the LBINIT legion sets of a faction's legions, columns 0..9 (column 10 never written). SETFORCE@0x2a8..0x4c1 gives each nonzero set a free legion and runs SETLEG mode 1 on it; with force_ranks above 0 it takes FRINIT's G[0x786ac0] instead. Not saved: the legions built are. |
| `0x7832e3` | faction_start_items | high | investigation | FBINIT: a faction's starting items (1..446; columns 0..4, 10..12 and 17..19). SETFORCE@0x1b2..0x1e3 calls ADDITEM for each with G[0x3518a6] = force, G[0x50f201] = item, G[0x50f202] = 1. Not saved: the items given are. |
| `0x784283` | faction_decks | med | investigation | FBINIT: a faction's deck, MAINIT card ids (1..90; columns 0..4). FIELD@0x23b..0x253 (and @0x31c, @0xae5) and MAP@0x11c51..0x11c7a copy the five cards into BtDeck G[0x79e401] for a side that is not the player's; INITGAME@0x71..0xc3 marks the first three owned in G[0x33b451] and puts them in G[0x33a899]. Not saved: INITGAME's copies are. |
| `0x784a53` | faction_cutin_xs | med | investigation | FBINIT: the x of a faction's magic cut-in (210..1005). EXECMAGIC@0x82f takes it into local 0x19 (drawn at EXECMAGIC@0xc76) when the card has no cut-in of its own (EXECMAGIC@0x6e2). Not saved. |
| `0x784b1b` | faction_cutin_ys | med | investigation | FBINIT: the y of a faction's magic cut-in (70..370). EXECMAGIC@0x83b, local 0x1a, as faction_cutin_xs. Not saved. |
| `0x784be3` | faction_cutin_draw_modes | low | investigation | FBINIT: always 1 (51 factions). EXECMAGIC@0x823 takes it into local 0x18, the second operand of gfx-draw-color at EXECMAGIC@0xa10; what the value selects is not read. Not saved. |
| `0x784cab` | faction_grouped_legions | med | investigation | FBINIT: 1 for 36 factions. SETFORCE@0x2a8: the force's ten legions take consecutive legion slots from the first free one; otherwise each takes any free slot. DEBUGMAP reads it. Not saved. |
| `0x784d73` | faction_ai_skip_flags | low | investigation | FBINIT: 1 for 38 factions (ids 21..97). SORTN@0x39, RTN_S007@0x244, RTN_M004@0x232 and RUSESEEK@0xb25 return early for its forces, and BRIEF@0x1d79..0x1da4 and FIELD@0x596..0x5fd take the field from the second ship; what it means in the game is not read. Not saved. |
| `0x784e3b` | faction_pictures | high | investigation | FBINIT: a faction's pictures, packed resource ids by column: 0 FL (SETMAPTEX@0xfc), 1 FE (GAMESTART@0x165b, OUTBREAK@0x35f), 2 BG (CLASSCHANGE@0x1594, SHOP@0x128b), 3 and 4 FB..AA/AB (OUTBREAK@0x386), 5 CT..A (DRAWLEGINFO@0x4ff, SETMAPTEX@0x44c), 6 CT..B (GAMESTART@0x133a), 7 CT..C (FIELD@0x7c61), 8 CB..AA (BRIEF@0x19c0, SETMAPTEX@0x65c), 9 and 10 CB..AB/AC (RESULT@0x956), 11 to 13 CI..A/B/C (EXECMAGIC@0x847, @0x860, @0xab3), 14 CI..D (EXECSLUG@0x83). Not saved. |
| `0x7859f3` | faction_voices | high | investigation | FBINIT: a faction's voices, packed resource ids by column (21 a faction, lookup-array-2d … 0x15), spoken by faction_leaders: 0 GAMESTART@0x1236, 1 MAP@0xbc7, 2 MAP@0x260cf, 3 and 4 RUSE@0x185 and @0x525, 5 DOCK@0x2c7 (never written), 6 DOCK@0x3a62, 7 and 8 BRIEF@0x4f2..0x883, 9 to 13 EXECMAGIC@0x88c by the card's kind, 14 to 19 FIELD@0x22b3 by situation, 20 EXECSLUG@0x9c. Not saved. |
| `0x786a5c` | force_growth_unit_level_bonuses | high | investigation | FRINIT, by force (force_chain_force), from the branch of its faction and force_ranks: rank - 1 in every branch (0..9); added to a new unit's level (ADDUN@0x347..0x36a), and MAP adds the change to the force's units when the rank changes (MAP@0x11efe, @0x12046..0x12078). Not saved. |
| `0x786ac0` | force_growth_legion_sets | high | investigation | FRINIT, by force (force_chain_force), from the branch of its faction and force_ranks: LBINIT legion sets for the force's legions, 3 to 10 a row (1..1243): MAP and SETFORCE copy them to legion_sets G[0x3434d8 + legion] and run SETLEG in mode 1 (MAP@0x12276..0x122cc, SETFORCE@0x377..0x3cb). Not saved. |
| `0x786ea8` | force_growth_recovery_allowances | med | investigation | FRINIT, by force (force_chain_force), from the branch of its faction and force_ranks: per resource (25..950), copied to force_recovery_allowances by MAP for the force in turn (MAP@0x129fc..0x12a12) and by SETFORCE for an AI force (SETFORCE@0x258..0x2a5). Not saved. |
| `0x787164` | force_growth_spoils | high | investigation | FRINIT, by force (force_chain_force), from the branch of its faction and force_ranks: per resource (300..900): what the force yields when defeated, added to the winner's force_resources (MAP@0x167dc..0x16819, @0x16843..). Not saved. |
| `0x787421` | legion_set_markers | high | investigation | LBINIT: id × 10 for each legion set 1..1247 (581 sets), written after the set's classes and ranks. SETLEG@0xc2..0xd7 tests it to find a set (else 軍団セットがありませんエラー). Not saved. |
| `0x787bf1` | legion_set_classes | high | investigation | LBINIT: the CLINIT class of each of a legion's six unit slots (11..9211). SETLEG label_21a checks it against CLINIT's G[0x42fede] and puts it in legion_unit_classes; MAP@0x123fc..0x12469 upgrades a unit to it once its force's rank reaches the slot's. Not saved: the copy is. |
| `0x78aad1` | legion_set_slot_ranks | high | investigation | LBINIT: the force rank that opens each slot (1 in slots 0..2, 1..9 in 3..5). SETLEG@0x170..0x1b6 builds a slot only when it is at most force_ranks; MAP@0x123fc..0x12469 fills it later. Not saved. |
| `0x78d9b1` | legion_set_formations | med | investigation | LBINIT: a legion set's formation, 1..6, FOINIT's 陣形 (基本陣形, 突撃陣形, …). SETLEG@0xde..0xfa copies it into legion_formations when nonzero. Not saved: the copy is. |
| `0x78e951` | legion_set_ai_roles | low | investigation | LBINIT: 1..3 for 237 sets. SORTN@0x4a..0x66 passes over a legion whose set's role is 3; RSRTN@0x31d..0x365 picks one whose role is 2; RTN_S008@0x6f and SMVRTN@0xc48 read it too. What each role means is not read. Not saved. |
| `0x78f122` | ship_type_sort_keys | high | investigation | SBINIT: the order, 10..950; MATTER sorts ships by it (MATTER@0x1025); 0 is no ship, which SETSHIP reports (SETSHIP@0x54). Not saved. |
| `0x78f1ea` | ship_type_values | low | investigation | SBINIT: 1..99 on 43 types; SETSHIP copies it into the saved G[0x342fc2][ship] (SETSHIP@0xc5), DOCK draws it (DOCK@0x1d86). Not decoded. Not saved. |
| `0x78f24e` | ship_type_stats | med | investigation | SBINIT: the stats, named by DOCK's facility bonus labels (DOCK@0x1d92..0x1e7a, @0x2a39..0x2c77); SETSHIP copies them into saved cells (SETSHIP@0xd1..0x184): 0 → G[0x30bdb8][fleet], 1 → G[0x343026][ship], 2 → G[0x1ff3ac], 3 → G[0x318554], 4 → G[0x3407ea], 5 → G[0x34084e], 6 → G[0x343152], 7 → G[0x34321a]. Not saved. Columns: 0=control_cap, 1=movement, 2=legions, 3=reserve_units, 4=bombardment, 5=charge, 6=plunder, 7=durability. |
| `0x78f56e` | ship_type_facility_kinds | med | investigation | SBINIT: up to five facility kinds the type comes with, 1..18; SETSHIP adds each one's level into the saved G[0x3408b2][ship][100][kind], capped at 3 (SETSHIP@0x1a6..0x234). Not saved. |
| `0x78f88e` | ship_type_facility_levels | med | investigation | SBINIT: the level, 1..3, of each of ship_type_facility_kinds (SETSHIP@0x1a6..0x234). Not saved. |
| `0x78fbae` | ship_type_resource_amounts | low | investigation | SBINIT: seven amounts by resource, 100..5000; RESULT copies the row (RESULT@0x1cb, @0x1f1b). Not decoded further. Not saved. |
| `0x78fe6a` | ship_type_kinds | low | investigation | SBINIT: 1..4 on 4 types; MAP and the routines read it (9 scripts). Not decoded. Not saved. |
| `0x78fece` | ship_type_routine_values | low | investigation | SBINIT: 21..23, 99; MAP and the routines read it (24 scripts). Not decoded. Not saved. |
| `0x78ff32` | ship_type_flags | low | investigation | SBINIT: 1 on 56 types; SATRTN and SMVRTN read it. Not decoded. Not saved. |
| `0x78ff96` | ship_type_routine_params | low | investigation | SBINIT: 1..202 on 10 types; RTN_S006 and SMVRTN read it. Not decoded. Not saved. |
| `0x790766` | ship_type_pictures | high | investigation | SBINIT: the ship's picture (SH001A …): DOCK sets it as texture 0x7b; MAP and SETMAPTEX read it. Not saved. |
| `0x7907ca` | ship_type_dock_pictures | med | investigation | SBINIT: a picture on 7 types (SI001A …) DOCK sets as texture 0x7a. Not saved. |
| `0x79082e` | ship_type_battle_pictures | med | investigation | SBINIT: three pictures (SM001A, SM001B, SM001C …) FIELD reads (FIELD@0x7d4b). Not saved. |
| `0x79095a` | ship_type_battle_maps | med | investigation | SBINIT: a battle map number 191..198; FIELD copies the first fleet ship's into G[0x10805] (FIELD@0x5c6..0x5ee), which FIINIT and FMINIT branch on; BRIEF and MAP read it. Not saved. |
| `0x7909be` | encounter_fleets | high | investigation | ELINIT: the EBINIT special fleet, the table's leader (9, 10, 17, 37). SENSEEVIL skips an id with none and one whose special_fleet_states has bits 0 and 1 set (SENSEEVIL@0x30..0x6a); FIELD sets special_fleet_in_play to it (FIELD@0xb3e..0xb45). Not saved. |
| `0x790a22` | encounter_worlds | med | investigation | ELINIT: must equal the world G[0x107f7] (SENSEEVIL@0x6b..0x8e), which INIT sets to 1 (INIT@0x5) and CHANGEWORLD changes (CHANGEWORLD@0x167); 1 on 30 encounters, 26 on one. Not saved. |
| `0x790a86` | encounter_zones | med | investigation | ELINIT: must equal G[0x10807] (SENSEEVIL@0x8f..0xb2), the zone MAP indexes the harvest by (MAP@0x1544c); 64..173. Not saved. |
| `0x790aea` | encounter_arrival_times | med | investigation | ELINIT: the time the fleet takes, 4..10: FIELD compares its count (local 0xa / 1000) with it; at half G[0x79edc0] goes to 1, at all of it to 2 and the fleet enters (FIELD@0xb6b, @0x2fbe..0x3058). Not saved. |
| `0x790b4e` | encounter_entry_xs | high | investigation | ELINIT: the screen x where the fleet enters, 640; FIELD copies it to G[0x3518ae] and checks it against 0..1280 (FIELD@0x307e..0x30a4). Not saved. |
| `0x790bb2` | encounter_entry_ys | high | investigation | ELINIT: the screen y where the fleet enters, 290, 291 or 390 (FIELD@0x308a..0x3091). Not saved. |
| `0x790c16` | encounter_facings | med | investigation | ELINIT: the facing given to the fleet's unit, 1 (FIELD@0x382a..0x3838). Not saved. |
| `0x790c7a` | encounter_chances | high | investigation | ELINIT: the chance in percent, 3..25: SENSEEVIL skips the id when random-modulo 100 is at least it, unless force_ruse_turns of G[0xb19a] for ruse 10 is nonzero (SENSEEVIL@0xb3..0xf4). Not saved. |
| `0x790cde` | encounter_force_masks | high | investigation | ELINIT: the forces that may meet the encounter as bits, 118 on 21..30; SENSEEVIL needs bit G[0xb19a] set when it is nonzero (SENSEEVIL@0xf5..0x11f). Not saved. |
| `0x790d42` | encounter_required_flags | med | investigation | ELINIT: three flags that must be set, G[0x13b9 + value - 1] = 1 (SENSEEVIL@0x17f..0x1d6). No encounter writes them. Not saved. |
| `0x790e6e` | encounter_forbidding_flags | med | investigation | ELINIT: three flags that must be clear (SENSEEVIL@0x1d9..0x230). No encounter writes them. Not saved. |
| `0x7910c6` | encounter_max_ring_counts | med | investigation | ELINIT: the most rings the player's force may hold, against force_ring_counts (SENSEEVIL@0x162..0x17e). No encounter writes it. Not saved. |
| `0x79112b` | special_fleet_units | med | investigation | EBINIT: the fleet's unit, 14..103, the table's leader: the id a battle unit keeps in battle_unit_ids (SETUN@0x71f..0x739); FIELD copies five cells of G[0x784283 + 10 x it] (FBINIT's) to G[0x79e406] (FIELD@0xacd..0xaf5). $3$READY sets 37's to 90 + G[0xb19a] ($3$READY@0x1c). Not saved. |
| `0x79118f` | special_fleet_lbinit_records | med | investigation | EBINIT: an LBINIT record, 111..1247: FIELD copies G[0x787bf1 + 6 x it] to G[0x79edbf] (FIELD@0xb54..0xb66). Not saved. |
| `0x7911f3` | special_fleet_reward_items | high | investigation | EBINIT: the item won from 9, 10, 15 and 37: AFTERMATH gives it once, when special_fleet_states & 7 is 3, with the magic it teaches (AFTERMATH@0x20b..0x286). Not saved. |
| `0x791257` | special_fleet_bgms | high | investigation | EBINIT: the music of a battle with the fleet, 20, 21 or 23: FIELD copies it to field_bgm (FIELD@0xac1..0xac8). Not saved. |
| `0x7912bb` | special_fleet_entry_xs | high | investigation | EBINIT: the screen x where the fleet appears, turned into the unit's position (FIELD@0x9e2..0xaba). Not saved. |
| `0x79131f` | special_fleet_entry_ys | high | investigation | EBINIT: the screen y where the fleet appears (FIELD@0x9ee..0xaba). Not saved. |
| `0x79569f` | formation_slot_columns | high | investigation | FOINIT: a slot's column, 12 x formation + 6 x side + slot: FIELD sets the unit's x to it x 1000 + 500 (FIELD@0x2180..0x21a7). Inline copies (FOINIT@0x5). Not saved. |
| `0x795717` | formation_slot_rows | high | investigation | FOINIT: a slot's row, the unit's y the same way (FIELD@0x21ae..0x21d5). Not saved. |
| `0x79578f` | formation_slot_facings | high | investigation | FOINIT: a slot's facing; FIELD sets battle_unit_facings to it + 2 x side, mod 4 (FIELD@0x21dc..0x21fc). Not saved. |
| `0x7957cb` | formation_slot_idle_motions | med | investigation | FOINIT: 1 or 2, copied to battle_unit_idle_motions (FIELD@0x2203..0x2215). Not saved. |
| `0x795807` | formation_matchups | high | investigation | AFINIT: a formation's percent against another, 10 x own + other, 110 on nine pairs. FIELD compares the sides' entries (100 when empty) into G[0x79ed7d] (FIELD@0x7ec..0x857) and adds the entry less 100 to three stats of each unit (FIELD@0x2961..0x29c0); BRIEF@0x4424, TOURNEY@0x39c. Not saved. Column k is record k of `formation`. |
| `0x79586b` | formation_stat_percents | high | investigation | AFINIT: a formation's percent on each of the nine unit stats, 9 x formation + stat: FIELD adds it less 100 to the unit's stat (FIELD@0x29c7..0x2a16); TOURNEY@0x3f2. 突撃陣形 2 has attack 110 and defence 90. Not saved. |
| `0x7958c9` | magic_appends | med | investigation | MAINIT: the append that adds the magic, 1 on 81, 2 on 82 and 83, 3 on 84..90, written by each fragment before the name ($1$MAINIT@0x0, $2$MAINIT@0x0, $3$MAINIT@0x0); FIELD@0x8009 and MAGICEDIT@0x1353 read it, what for is not read. Not saved. |
| `0x79592d` | magic_book_flags | high | investigation | MAINIT: 1 when the magic has a book entry, 62 magics. INFO counts these and marks each seen in magic_seen_flags (INFO@0x545..0x56d); INFOMA lists them (INFOMA@0x988). Not saved. |
| `0x795991` | magic_book_orders | high | investigation | MAINIT: the book order, 10..990 (INFOMA@0x956). Not saved. |
| `0x7959f5` | magic_kinds | high | investigation | MAINIT: the kind, 1 攻撃 attack, 2 回復 healing, 3 補助 support, 4 移動 movement, 5 the summons 98 and 99 (no label): INFOMA@0xe15 labels it; EXECMAGIC ends at once on 0 (EXECMAGIC@0x13..0x28). Not saved. Values: 1 Attack, 2 Healing, 3 Support, 4 Movement, 5 Summon. |
| `0x795a59` | magic_target_sides | high | investigation | MAINIT: the side the magic acts on, 1 敵 enemy, 2 味方 ally, 3 全体 all, 4 特殊 special (INFOMA@0xe81); EXECMAGIC, COUNTMAGTARGET, FIELD read it. Not saved. Values: 1 Enemy, 2 Ally, 3 All, 4 Special. |
| `0x795abd` | magic_costs | med | investigation | MAINIT: the cost, 1..8: FIELD offers the magic only while it is at most the pool G[0x79e413] (FIELD@0xfd7..0xfe5); INFOMA draws as many marks (INFOMA@0xf7b..0xfbd); DRAWCMD@0x21e. Not saved. |
| `0x795b21` | magic_aim_modes | high | investigation | MAINIT: how the magic is aimed, 1 チャージ charge, 2 ドラッグ drag, 3 ライン line (INFOMA@0xe2c); EXECMAGIC picks the units near the dragged point on 2 (EXECMAGIC@0xe4..0x19c). Not saved. Values: 1 Charge, 2 Drag, 3 Line. |
| `0x795b85` | magic_areas | high | investigation | MAINIT: the area, 1 円 circle, 2 全体 all, 5 追尾 homing (INFOMA@0xe98); 3 and 4 have no label. On 5 EXECMAGIC takes the point from the unit G[0x79edbe] (EXECMAGIC@0x6b..0xdf); the RTN_A rules test it (RTN_A008@0x0). Not saved. Values: 1 Circle, 2 All, 5 Homing. |
| `0x795be9` | magic_area_sizes | low | investigation | MAINIT: a size, 100..900; EXECMAGIC takes plus and minus 5 x it around the point (EXECMAGIC@0x40..0x66); COUNTMAGTARGET@0x1e. Not saved. |
| `0x795c4d` | magic_stage_values | low | investigation | MAINIT: a value per stage, stages 1..5 in columns 0..4 (200..5500): FIELD counts the stages by the nonzero columns (FIELD@0x10e8..0x1109) and reads them in the cast (FIELD@0x3142, @0x32a2); INFOMA draws a stage's line only where it is nonzero (INFOMA@0xecc). What the value measures is not read. Not saved. |
| `0x795ea5` | magic_stage_effects | med | investigation | MAINIT: the stage's effect value, column = stage 1..5, drawn as four digits (INFOMA@0xef3); EXECMAGIC@0x3b6, FIELD@0x2add. Not saved. |
| `0x7960fd` | magic_stage_durations | med | investigation | MAINIT: the stage's duration, column = stage 1..5, 3000..20000: INFOMA says 継続 when stage 1 has one and 瞬時 when not (INFOMA@0xe59..0xe73) and draws it as five digits (INFOMA@0xf20); FIELD@0x3a7b, @0x99a6. Not saved. |
| `0x7963b9` | magic_fixed_values | low | investigation | MAINIT: 20..60 on 18 magics; INFOMA says 一定 when it is set (INFOMA@0xe43..0xe51); FIELD@0x43d9..0x4416. Not saved. |
| `0x7967a1` | magic_battle_animations | high | investigation | MAINIT: the BTANINIT2 battle animation of the cast; EXECMAGIC copies it to battle_animation_in_play before DRAWEFFECT (EXECMAGIC@0xd36..0xd3d). Not saved. |
| `0x796805` | magic_field_pictures | low | investigation | MAINIT: a picture (AM043B.AGF..) on 8 magics, loaded at EXECMAGIC@0x19f and FIELD@0xc349; its frame size, sheet and frame count are in the five arrays after it, which FIELD reads to play it (FIELD@0x9610..0x9722). Not saved. |
| `0x796b25` | magic_cutin_pictures | low | investigation | MAINIT: two cut-in pictures (CI029A.AGF..) on 4 magics, with an x G[0x796bed] and a y G[0x796c51], read at EXECMAGIC@0x6e2..0x758. Not saved. |
| `0x79768c` | battle_result_orders | high | investigation | ESINIT: the order CALCEST sorts the 50 ids by, 10..170 (CALCEST@0x22). Not saved. |
| `0x7976be` | battle_result_points | high | investigation | ESINIT: the points, column 2 x battle kind + 1 for the side that is not G[0x346160] (the winner, by the values); kind G[0x346168], or 3 when G[0x346248] is set (CALCEST@0x5b..0xbf). 0 leaves the entry out. Not saved. |
| `0x79784e` | duel_kinds | high | investigation | DLINIT, by duel: where it is offered, a mask of duel_context: 1 the map, 2 shop 1 (3 each). SETDUEL lists a duel only when kind & duel_context is nonzero (SETDUEL@0x156..0x172). Not saved. Values: 1 The map, 2 Shop 1. |
| `0x7978b2` | duel_factions | med | investigation | DLINIT, by duel: the faction of side 0 and 1 (9, 19, 102); 0 is the player's, force_factions of player_force (SETDUEL@0x1c8..0x1f4). A side without a legion set needs its faction's leader serving in a legion (SETDUEL@0x18..0xe8, @0x1af..0x20e). FIELD copies it to the battle side's faction G[0x79e3f8 + side] (FIELD@0x2af..0x2c6). Not saved. |
| `0x79797a` | duel_legion_sets | high | investigation | DLINIT, by duel: each side's LBINIT legion set (301..307), put in legion_sets G[0x3434d8 + 0xc6 + side] by FIELD@0x2de..0x2f0; 0 means the faction's own legion (SETDUEL@0x1af). Not saved. |
| `0x797a42` | duel_formations | med | investigation | DLINIT, by duel: each side's formation (1 on all 12 cells), copied to battle_side_formations G[0x79e3fb + side] (FIELD@0x4a5..0x4b7). Not saved. |
| `0x797b0a` | duel_voices | low | investigation | DLINIT, by duel: a voice resource id, SON1029.OGG.. (14219..14224). No reader was found. Not saved. |
| `0x797bd2` | duel_fields | high | investigation | DLINIT, by duel: the battle field (151..154), copied to field_id G[0x10805] (FIELD@0x4bf..0x4c6), the value FIINIT and FMINIT select on. SYSTEM4 starts the battle only when it is nonzero (SYSTEM4@0x347). Not saved. |
| `0x797c36` | duel_bgms | med | investigation | DLINIT, by duel: the battle's music (19 for all six), copied over field_bgm G[0x79d28c] in a duel (FIELD@0x72e..0x73c). Not saved. |
| `0x797c9a` | duel_scenes | high | investigation | DLINIT, by duel: scene numbers (1320..5000). Column 0 plays before the battle (SYSTEM4@0x2f5..0x317), column 1 + G[0x346160] after it (SYSTEM4@0x377..0x3a7), through current_scene_id G[0x3f1d] with system_mode 1. Not saved. |
| `0x797e2a` | duel_required_flags | high | investigation | DLINIT, by duel: flag numbers that must all be true (column 0 written: 2122, 2341, 3101, 3401, 3501, 7063); SETDUEL@0x22f..0x268 tests G[0x13b9 + n - 1]. Not saved. |
| `0x797f56` | duel_barring_flags | high | investigation | DLINIT, by duel: flag numbers that must all be false (column 0 written: 21 to 25); SETDUEL@0x289..0x2c2. Not saved. |
| `0x79a3ac` | object_kind_frame_widths | med | investigation | OBINIT: the width of a frame in the object's picture (40..384): FIELD takes a frame's x as (frame mod object_kind_sheet_columns) x this (FIELD@0x8962..0x8970). Not saved. |
| `0x79a794` | object_kind_frame_heights | med | investigation | OBINIT: the height of a frame (44..640): a frame's y is (frame div object_kind_sheet_columns) x this (FIELD@0x8977..0x898c). Not saved. |
| `0x79af64` | object_kind_sheet_columns | med | investigation | OBINIT: the frames in a row of the object's picture (4 on 13 objects, 16 on one; FIELD@0x8962, @0x8977). Not saved. |
| `0x79cea4` | object_kind_pictures | high | investigation | OBINIT: the object's picture (MO001A.AGF …; FIELD@0x7f6f, @0x87c4). Not saved. |
| `0x79d28c` | field_bgm | high | investigation | FIINIT: the field's BGM (18..22 in 19 fields), played at FIELD@0xc59; 0 becomes 0x11 or 0x12 (FIELD@0xc2c..0xc50). FIELD@0x73c overrides it from DLINIT and FIELD@0xac8 from G[0x791257]. Not saved. |
| `0x79d28d` | field_speed_percents | med | investigation | FIINIT: a unit's speed in percent on this field by its class's kind (column G[0x44857e][class] - 1, CLINIT's 1..3, likely 陸, 海, 空); 0 leaves it unchanged (50 and 60; 50; 200 in 13 fields). FIELD@0x657d..0x6688. Not saved. |
| `0x79d290` | field_drift_x | med | investigation | FIINIT: the x of a drift added to each unit's velocity, scaled by (100 - G[0x79f570][unit]) / 100 (-20..12, 38 fields). FIELD@0x66c0..0x675b, @0xbb49..0xbd83; MAGICACT@0x142 writes it. Not saved. |
| `0x79d291` | field_drift_y | med | investigation | FIINIT: the y of the drift, as field_drift_x (-20..12, 44 fields); MAGICACT@0x147 writes it. Not saved. |
| `0x79d292` | field_pictures | high | investigation | FIINIT: the field's ground and overlay pictures, packed resource ids (FM001A.AGF, FM001B.AGF), loaded on textures 0x66 and 0x67 (FIELD@0x7d02..0x7d33) and drawn at FIELD@0x8233 and @0x829d. Not saved. |
| `0x79d294` | field_scroll_picture | med | investigation | FIINIT: a third picture (texture 0x68), drawn scrolling only when set (FIELD@0xa1d5); no field sets it. Not saved. |
| `0x79d295` | field_scroll_settings | low | investigation | FIINIT: field_scroll_picture's settings, all 0 in the data: element 3 (G[0x79d298]) its direction 1..4 (FIELD@0xa1dc..0xa31f), elements 4..6 a periodic change and its mode 1..4 (FIELD@0xa33a..0xa3c9), element 2 read at FIELD@0xa3ce; elements 0 and 1 not read. Not saved. |
| `0x79d29c` | field_weather_kind | med | investigation | FIINIT: the weather, run when option G[0xa9bd] has bit 3 (FIELD@0x7dcf): 2 snow, 3 and 4 leaves, any other nonzero rain (FIELD@0x7e1e..0x7f31); no field sets it. Not saved. |
| `0x79d29d` | field_weather_amount | low | investigation | FIINIT: likely the weather's amount; read with field_weather_kind, never set. Not saved. |
| `0x79d29e` | field_weather_resources | low | investigation | FIINIT: the weather's flake picture (snow, FIELD@0x7e1e..0x7e4e) or its two leaf meshes (FIELD@0x7e5f..0x7eb5); never set. Not saved. |
| `0x79d2a0` | field_wall_point_counts | high | investigation | FMINIT: the point count of wall polyline k (5..30; polyline 0 in 231 fields, 1 in four; 9 is MAGICACT's, MAGICACT@0x376). FIELD@0x216 clears it. Not saved. |
| `0x79d2aa` | field_wall_xs | high | investigation | FMINIT: the x of each point of wall polyline k (900..21000, 1000 to a grid cell). FIELD label_5b75 keeps units off the segments (FIELD@0x6b8d); FIELD@0x82cf draws them with option G[0xa9be] bit 0. Not saved. |
| `0x79d692` | field_wall_ys | high | investigation | FMINIT: the y of each point of wall polyline k (1000..20500), as field_wall_xs. Not saved. |
| `0x79da7a` | field_exit_area_point_counts | high | investigation | FMINIT: the point count of exit area k, a polygon (4 or 5; areas 0 and 1 in 227 fields). FIELD@0x216 clears it. Not saved. |
| `0x79da84` | field_exit_area_xs | high | investigation | FMINIT: the x of each point of exit area k (900..20900); FIELD@0x6c2a..0x6e0b tests a unit against it with point-in-polygon. Not saved. |
| `0x79de6c` | field_exit_area_ys | high | investigation | FMINIT: the y of each point of exit area k (900..20400), as field_exit_area_xs. Not saved. |
| `0x79e254` | field_exit_area_sides | med | investigation | FMINIT: exit area k's mask of the sides it lets out (area 0 always 1; area 1 is 2, 0x10003 or 0x10001); a unit of such a side inside it for 5400 points of G[0x79f890] leaves the field (FIELD@0x6c2a..0x6e0b). Bit 16 makes it test unit flag 0x8000 instead of 0x40 and set bit 20; its meaning is not read. Not saved. |
| `0x79e25e` | field_object_kinds | high | investigation | FMINIT: the OBINIT kind of object k on the field (1..141; 585 objects in 111 fields). FIELD@0x7f68 loads its picture G[0x79cea4][kind]; BRIEF@0x1ef1 and MAP@0x13068 test G[0x79846c][kind] and G[0x799fc4][kind]. FIELD@0x216 and BRIEF@0x1e1a clear it. Not saved. |
| `0x79e268` | field_object_xs | high | investigation | FMINIT: object k's x, a cell centre (-500..22500); its grid column is x / 1000 (BRIEF@0x1f27..0x1f3c). Not saved. |
| `0x79e272` | field_object_ys | high | investigation | FMINIT: object k's y, a cell centre (-500..21500); its grid row is y / 1000 (BRIEF@0x1f43..0x1f58). Not saved. |
| `0x79e27c` | field_cells | med | investigation | FMINIT: the field's grid by 20 × row + column (rows 1..17, columns 1..18): 1 a cell a unit cannot stand on (the edges mostly), 0 open. MAP@0x11b43..0x11baa drops a side to formation 1 when a slot lands on a 1; BRIEF@0x1e79..0x1ed1 and MAP@0x12f79..0x13048 copy it. Not saved. |
| `0x79e3fe` | battle_gambits | low | investigation | BtGambit in MAP's debug labels; not read. Not saved. |
| `0x79e401` | battle_decks | med | investigation | BtDeck in MAP's debug labels: each side's five MAINIT cards; FIELD@0x23b..0x253 fills side 1's from faction_decks, MAP@0x11c33..0x11c7a both; DRAWCMD@0x133 reads a card's kind. Not saved. |
| `0x79e8cd` | battle_legion_unit_flags | med | investigation | Bit flags of each legion's unit in the battle in play, by legion and slot: FIELD clears them as it starts a battle (FIELD@0x60..0x67). COMMITPARTY and AFTERMATH act only on a unit with the flag 0x10000 set (COMMITPARTY@0x1b1..0x1c3, AFTERMATH@0x5b..0x6d), and COMMITPARTY halves a unit's experience when the flag 0x2 is set and keeps three quarters of it when 0x4 is (COMMITPARTY@0x4fb..0x53e). What each bit stands for is not read. Not saved. |
| `0x79eeca` | battle_unit_stats | med | investigation | The battle units, 40 slots, 1..39 used: nine stats, 9 x unit + k: 1 attack, 2 defence, 4 move speed by SETSSBONUS's skills 1..3 (SETSSBONUS@0xb9, @0x13f, @0x1c5); how they are filled is not read. Not saved. |
| `0x79f0db` | battle_side_legions | med | investigation | The legions on each side of the battle in play, side × 200 + n, battle_side_legion_counts of them: FIELD, COMMITPARTY and AFTERMATH walk them (FIELD@0x631..0x646, COMMITPARTY@0x184, AFTERMATH@0x2e). Not saved. |
| `0x79f340` | battle_result_side_points | high | investigation | Each side's points, entry by entry (CALCEST@0xd7..0xed). Not saved. |
| `0x79f34e` | battle_result_side_entries | high | investigation | Each side's ESINIT ids, entry by entry (CALCEST@0x120..0x12b). Not saved. |
| `0x79f368` | battle_unit_flags | med | investigation | The battle units, 40 slots, 1..39 used: a word of flags: UNRTN clears bits 1, 2, 6, 11 and 15 as it starts (UNRTN@0x5f..0x96) and sets bits 1, 2, 10 and 11 by what the unit does (UNRTN@0x3de..0x4d8); what each bit means is not read. Not saved. |
| `0x79f3b8` | battle_unit_sides | high | investigation | The battle units, 40 slots, 1..39 used: the unit's side, 0 or 1; SETSSBONUS matches it (SETSSBONUS@0x96..0xa4), UNRTN, FIELD@0x294c. Not saved. |
| `0x79f3e0` | battle_unit_ids | med | investigation | The battle units, 40 slots, 1..39 used: the unit's id: SETUN copies G[0x7923cd] (SETUN@0x80..0x87), or special_fleet_units for a fleet (SETUN@0x72b..0x739); DRAWUNITINFO@0xa0e, MAP@0x22602. Not saved. |
| `0x79f610` | battle_unit_skills | high | investigation | The battle units, 40 slots, 1..39 used: the unit's SKINIT skill, CLINIT's G[0x4b152e + class] (SETUN@0x2ec); FIELD@0x279e, BRIEF@0x6965, CLASSCHANGE@0x1dc7. Not saved. |
| `0x79f638` | battle_unit_skill_levels | high | investigation | The battle units, 40 slots, 1..39 used: the skill's level, 1..5, from CLINIT's thresholds (SETUN@0x30b..0x37a); FIELD@0x27ac, DRAWUNITINFO@0xd06. Not saved. |
| `0x79f660` | battle_unit_routines | high | investigation | The battle units, 40 slots, 1..39 used: the unit's RTINIT routine, MNINIT's G[0x515f64 + 6 x G[0x515f63] + order] (FIELD@0x1f08..0x1f3a); UNRTN@0x247. Not saved. |
| `0x79f688` | battle_unit_idle_motions | med | investigation | The battle units, 40 slots, 1..39 used: 1 or 2 from formation_slot_idle_motions (FIELD@0x2215); the idle step takes one of two motions by it (FIELD@0x69a1..0x69f5). Not saved. |
| `0x79f778` | battle_unit_status_flags | low | investigation | The battle units, 40 slots, 1..39 used: a word of flags: bit 2 skips the skill bonus (FIELD@0x27c1..0x27cf); $3$MAGICACT sets bits 0 and 1 ($3$MAGICACT@0x42, @0x86). Not saved. |
| `0x79f7a0` | battle_unit_xs | high | investigation | The battle units, 40 slots, 1..39 used: x in thousandths of a cell (FIELD@0x21a7); DRAWEFFECT@0x423, MAGICACT@0x53. Not saved. |
| `0x79f7c8` | battle_unit_ys | high | investigation | The battle units, 40 slots, 1..39 used: y in thousandths of a cell (FIELD@0x21d5); DRAWEFFECT@0x42f, MAGICACT@0x6a. Not saved. |
| `0x79f7f0` | battle_unit_facings | high | investigation | The battle units, 40 slots, 1..39 used: the facing, 0..3 (FIELD@0x21fc, @0x3838). Not saved. |
| `0x7a0c68` | battle_unit_magics | med | investigation | The battle units, 40 slots, 1..39 used: the magic acting on the unit: MAGICACT and $3$MAGICACT find the units of a magic by it (MAGICACT@0x16c, $3$MAGICACT@0x2d); UNRTN@0x3b3. Not saved. |
| `0x7a0ce0` | shop_keeper_picture | high | investigation | SHINIT, the shop in play: the keeper's picture, texture 0x4b (SHOP@0x12e7): CS019BA.AGF (15401) for shops 1 and 4, 3261 for shop 2, an append-2 picture for shop 3. Not saved. |
| `0x7a0ce1` | shop_keeper_character | high | investigation | SHINIT, the shop in play: the keeper, character 19 (shops 1, 2, 4) or 42 (shop 3) (SHOP@0xd9, @0x2478). Not saved. |
| `0x7a0ce2` | shop_keeper_voices | high | investigation | SHINIT, the shop in play: the keeper's two voices, 0 on opening (SHOP@0x188), 1 on leaving (SHOP@0x2527); LOU0229.OGG and LOU0230.OGG for shop 1. Not saved. |
| `0x7a0ce4` | shop_offer_sort_keys | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the list order (10..1460; SHOP@0xae0). DEAL does not clear it. Not saved. |
| `0x7a10cc` | shop_offer_kinds | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): what is bought: 1 an ITINIT item (ADDITEM, SHOP@0x7ea..0x815), 2 a unit (ADDUN, SHOP@0x81b..0x84d), 3..9 resource kind - 3 (SHOP@0x1195..0x11cd); it also picks the tab (SHOP@0xb23..0xb87). 70, 139 and 35 records. Not saved. |
| `0x7a14b4` | shop_offer_things | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the item (kind 1, 24..447; refused while the force holds it, SHOP@0x76e) or the unit's CLINIT class (kind 2, 2201..9161, passed to ADDUN in G[0x7923ca]). Not saved. |
| `0x7a189c` | shop_offer_amounts | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the unit's level (kind 2, 3..22, passed in G[0x7923cb]; SHOP@0x841) or the amount of resource (100; SHOP@0x11c6). Not saved. |
| `0x7a1c84` | shop_offer_price_resources | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): for each price column, the resource + 1 (1..7; SHOP@0xef1..0xfdf). Not saved. |
| `0x7a37dc` | shop_offer_price_amounts | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): for each price column, the amount (40..8880), times the shop's percent / 100, paid from force_resources; the percent is 100 - 10 x the flagship's device-17 level (SHOP@0x96f..0x9a4). Not saved. |
| `0x7a5334` | shop_offer_price_options | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): for each price column, its option number (1..6): the columns that share one are one way to pay. Not saved. |
| `0x7a6e8c` | shop_offer_force_masks | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): a mask of player forces: bit player_force must be set (SHOP@0xbe5); 28 records, one bit each, 2..64. Not saved. |
| `0x7a7274` | shop_offer_required_flags | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): flag numbers that must be true (2442..9186; SHOP@0xcec). Not saved. |
| `0x7a7e2c` | shop_offer_barring_flags | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): flag numbers that must be false (8003 on 62, 8052..8057; SHOP@0xd46). Not saved. |
| `0x7a89e4` | shop_offer_minimum_turns | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the least map_turn (10, 20, 30 on 9 records; SHOP@0xc10). Not saved. |
| `0x7a8dcc` | shop_offer_minimum_first_deed_scores | med | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the least deed_first_score_total (SHOP@0xc26). Never written. Not saved. |
| `0x7a91b4` | shop_offer_minimum_second_deed_scores | med | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the least deed_second_score_total (SHOP@0xc3c). Never written. Not saved. |
| `0x7a959c` | shop_offer_rings | high | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the rings needed, G[0x1fefc4 + force] >= value (2, 3, 6 on 27 records; SHOP@0xc52..0xc67). Not saved. |
| `0x7a9984` | shop_offer_minimum_resources | med | investigation | SHINIT, by offer of the shop in play (cleared by DEAL@0x78..0xdc unless noted): the least sum of force_resources (SHOP@0xc6f..0xcb9). Never written. Not saved. |
| `0x7a9d6d` | dock_investment_sort_keys | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the list order (10..1750; DOCK@0xbff sorts by it); nonzero marks a record (DOCK@0x1060, SETSHIP@0x266). Not saved. |
| `0x7a9dd1` | dock_investment_ranks | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): a force rank, 1..10 (385 of 604 records): an AI owner (G[0x30be80] = 0) gets the record when 0 < value <= its force_ranks (SETSHIP@0x29a..0x2c4). Not saved. |
| `0x7a9e35` | dock_investment_ship_level_gains | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): added to the ship's level G[0x342fc2 + ship], which SBINIT's G[0x78f1ea + kind] starts (SETSHIP@0xbe, @0x36d); 1 on 574 records, 3, 5 or 6 on the rest. Not saved. |
| `0x7a9e99` | dock_investment_stat_gains | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): gains 1..100: 0 移動 to the ship's G[0x343026], 1 軍団数 to the owner's G[0x1ff3ac], 2 予備部隊数 to the owner's G[0x318554], 3 支配力上限 to the owner's G[0x30bdb8], 4 砲撃 G[0x3407ea], 5 充填 G[0x34084e], 6 収奪 G[0x343152], 7 耐久 G[0x34321a] of the ship (SETSHIP@0x37b..0x474; labels DOCK@0x29f1..0x2c77). Not saved. |
| `0x7aa1b9` | dock_investment_items | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): an ITINIT item given on investing (7, 8, 9, 26, 174 投石機設計図 on records 90..94), with ADDITEM (DOCK@0x37da..0x37e9); DOCK draws G[0x515793 + item] and GS[0x15aaf + item]. Not saved. |
| `0x7aa21d` | dock_investment_devices | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): a DVINIT id (1..17, 112 records): DOCK shows GS[0x15857 + id] and LV＋1; SETSHIP adds 1 to G[0x3408b2 + 100 x ship + id], at most 3, when G[0x50e5e5 + id] is set (SETSHIP@0x47b..0x4cb). Not saved. |
| `0x7aa2e5` | dock_investment_costs | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): per resource, what the force's deposit force_dock_deposits must reach (100..126500; DOCK@0x154e..0x15a4); the deposit is not used up. Not saved. |
| `0x7aa5a1` | dock_investment_required_flags | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): flag numbers needed to invest (7 records, 2152..7050; DOCK@0x16ab). Not saved. |
| `0x7aa6cd` | dock_investment_barring_flags | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): flag numbers that bar investing (DOCK@0x16ef). Never written. Not saved. |
| `0x7aa7f9` | dock_investment_minimum_turns | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the least map_turn G[0xb19f] (DOCK@0x15a8..). Never written. Not saved. |
| `0x7aa85d` | dock_investment_minimum_first_deed_scores | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the least deed_first_score_total G[0xb19d] (DOCK@0x15a8..0x1646). Never written. Not saved. |
| `0x7aa8c1` | dock_investment_minimum_second_deed_scores | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the least deed_second_score_total G[0xb19e] (..DOCK@0x1646). Never written. Not saved. |
| `0x7aa925` | dock_investment_rings | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the rings needed, G[0x1fefc4 + force] >= value (2..6 on records 89..97, named 所持円環N個; DOCK@0x1647). Not saved. |
| `0x7aa989` | dock_investment_prerequisites | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): a record that must be invested first; until then this one is not listed (DOCK@0x1095..0x10c8). 555 records. Not saved. |
| `0x7aa9ed` | dock_investment_required_items | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): an item the force must hold, G[0x2f36b4 + 1000 x force + item] > 0, for the record to be listed (DOCK@0x10c9). Never written. Not saved. |
| `0x7aaa51` | dock_investment_listing_required_flags | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): flag numbers needed for the record to be listed (DOCK@0x111a): 8001 on 218 records (GAMESTART@0x1224 sets it), 2152, 2217, 2318, 2415, 2616 on one each. Not saved. |
| `0x7aab7d` | dock_investment_listing_barring_flags | med | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): flag numbers that hide the record (DOCK@0x1174). Never written. Not saved. |
| `0x7aaca9` | ruin_floor_battle_fields | high | investigation | DUINIT: the floor's battle field, the FIINIT and FMINIT selector G[0x10805] (201..353): BRIEF@0x133f..0x134a sets it; MAP@0x12ec3 and AFTERMATH@0x38e read it. Not saved. |
| `0x7ad3b9` | ruin_floor_legion_sets | high | investigation | DUINIT: the set of the floor's enemy legion (211..1113): BRIEF puts it in legion 0xc7's G[0x3434d8] and runs SETLEG mode 1 (BRIEF@0x1369..0x139d); SETLEG reads the set's LBINIT arrays (SETLEG@0xc2). Not saved. |
| `0x7afac9` | ruin_floor_unit_levels | low | investigation | DUINIT: copied into each enemy unit's G[0x3442e8][0xc7][k] (1..60; BRIEF@0x13da..0x1417), likely the level; MAP reads it too (MAP@0xc7f0, @0x16fd5). Not saved. |
| `0x7b21d9` | ruin_floor_reward_items | high | investigation | DUINIT: the item a cleared floor gives, an ITINIT id (29..1707): AFTERMATH runs ADDITEM with it, count 1, for player_force (AFTERMATH@0x2df..0x30b); BRIEF reads it too (BRIEF@0x134f, @0x1986). Not saved. |
| `0x7b6ff9` | ruin_map_x | med | investigation | WORLDxx: the ruin's x on the world map (WORLD01@0x6676 …); SETRUIN needs it above 0 and places the ruin in the zone whose polygon holds it (SETRUIN@0xec, @0x3cb..0x3e0). Not saved. |
| `0x7b73e1` | ruin_map_y | med | investigation | WORLDxx: the ruin's y on the world map (WORLD01@0x667b …; SETRUIN@0x102, @0x3d2). Not saved. |
| `0x7b77c9` | ruin_order_keys | med | investigation | RUINIT: 10 x n in listing order; above 0 marks a ruin (SETRUIN@0x118, MAP@0x1faf, SETMAPTEX@0x5c8). Not saved. |
| `0x7b7bb1` | ruin_dungeons | high | investigation | RUINIT: the ruin's dungeon, a DUINIT row 1 to 99 (the floors are ids 100 x row + floor): BRIEF@0x194f and MAP@0x18f23..0x18f41 read the floors through it. Not saved. |
| `0x7b7f99` | ruin_side_masks | med | investigation | RUINIT: the sides the ruin appears for, bit player_force (2, 4, 8, 16, 32, 64 on 81 ruins); 0 is every side (SETRUIN@0x17d..0x1a0). Not saved. |
| `0x7b8381` | ruin_required_zones | med | investigation | RUINIT: a ZOINIT zone the side must hold, G[0x1fabcb][zone] = player_force, and the check must be called with bit 1 of its mode (SETRUIN@0x12e..0x175); 10 ruins, zones 8..197. Not saved. |
| `0x7b8769` | ruin_first_turns | med | investigation | RUINIT: the earliest turn: the value - 1 must not exceed map_turn (SETRUIN@0x1a8..0x1cb); two ruins, 15 and 30. Not saved. |
| `0x7bb261` | ruin_required_flags | high | investigation | RUINIT: story flags that must all be set for the ruin to appear (SETRUIN@0x27e..0x2b7); 93 ruins, 1133..9038. Not saved. |
| `0x7bbe19` | ruin_barring_flags | high | investigation | RUINIT: story flags none of which may be set for the ruin to appear (SETRUIN@0x2d8..0x311); 9 ruins, 8008..8057. Not saved. |
| `0x7bc9d1` | ruin_pictures | high | investigation | RUINIT: the ruin's picture on the map (DI001A.AGF, DI002A.AGF, $2$DI099A.AGF …; SETMAPTEX@0x607, MAP@0x22a73, BRIEF@0x3d19). Not saved. |
| `0x7bce1e` | ruse_book_flags | high | investigation | RSINIT: 1 when the ruse has a book entry, all 23. INFO counts these and marks each seen in ruse_seen_flags (INFO@0x40a..0x44c); INFORS lists them (INFORS@0x92d). Not saved. |
| `0x7bce82` | ruse_target_bits | med | investigation | RSINIT: bits of what the ruse picks, 1, 2, 4, 5 or 8: RUSE masks 0xc, 0x2 and 0x1 into G[0x7bdc92] (RUSE@0x628..0x66d); MAP@0x12bd2.. and RSRTN@0x21e.. read it. The bits' meanings are not read. Not saved. |
| `0x7bcf4a` | ruse_zone_percents | low | investigation | RSINIT: a percent on 27, 31 and 42 (10, 20, 30): RUSEACT takes that share of the zone's G[0x34321a + zone] from its G[0x34327e + zone], not below 0 (RUSEACT@0x52d..0x57a). Not saved. |
| `0x7bcfae` | ruse_turns | high | investigation | RSINIT: the turns the ruse lasts, 1 or 3 on 8 ruses: RUSEACT adds it to force_ruse_turns (RUSEACT@0x89b, @0x965..0x96c); a ruse with none gets 1 turn (RUSEACT@0x976..0x981). Not saved. |
| `0x7bd0da` | ruse_costs | high | investigation | RSINIT: the cost in each of the seven resources; RUSE@0x88e, INFORS@0xd82 (drawn), RSRTN@0x18c, RUSEACT@0x2e. Not saved. |
| `0x7bd396` | ruse_cards | high | investigation | RSINIT: the ruse's card, an ITINIT item 401..447: RUSE offers the ruse only while the player's force holds one, force_item_stocks of G[0xb19a] (RUSE@0x72d..0x762); INFORS draws its name (INFORS@0xe71). Not saved. |
| `0x7bd3fa` | ruse_required_flags | med | investigation | RSINIT: three flags that must be set, G[0x13b9 + value - 1] = 1 (RUSE@0x780..0x7b9). No ruse writes them. Not saved. |
| `0x7bd526` | ruse_forbidding_flags | med | investigation | RSINIT: three flags that must be clear, G[0x13b9 + value - 1] (RUSE@0x7da..0x80b). No ruse writes them. Not saved. |
| `0x7bd652` | ruse_animation_pictures | high | investigation | RSINIT: the picture of the ruse's animation (AM804A.AGF on 1), loaded as texture 0xa3 (MAP@0x246b0..0x246be; MAP@0x243f4). Not saved. |
| `0x7bd71a` | ruse_animation_draw_modes | med | investigation | RSINIT: the first operand of gfx-draw-color, 1 on 31 and 32 (MAP@0x24753..0x2475a). Not saved. |
| `0x7bd77e` | ruse_animation_widths | high | investigation | RSINIT: the frame's width, drawn centred (MAP@0x246c5..0x246e1). Not saved. |
| `0x7bd7e2` | ruse_animation_heights | high | investigation | RSINIT: the frame's height, drawn centred (MAP@0x246cc..0x246ef). Not saved. |
| `0x7bd846` | ruse_animation_sheet_columns | high | investigation | RSINIT: the sheet's columns, an operand of animate-gfx-srcrect-target (MAP@0x24771..0x24778). Not saved. |
| `0x7bd8aa` | ruse_animation_sheet_rows | med | investigation | RSINIT: the sheet's rows (columns x rows = the frame count on every ruse); no script reads it. Not saved. |
| `0x7bd90e` | ruse_animation_frame_counts | high | investigation | RSINIT: the frame count (MAP@0x2476a). Not saved. |
| `0x7bd972` | ruse_animation_lengths | high | investigation | RSINIT: the animation's length, 300..900 (MAP@0x24763). Not saved. |
| `0x7bd9d6` | ruse_animation_x_offsets | high | investigation | RSINIT: the centre's x offset, 30 on 32 only (MAP@0x2473c..0x2474a). Not saved. |
| `0x7bda3a` | ruse_animation_y_offsets | high | investigation | RSINIT: the centre's y offset, -290..20 (MAP@0x24743..0x2474a). Not saved. |
| `0x7bda9e` | ruse_animation_scale_changes | med | investigation | RSINIT: the scale change, drawn at 100 + it percent (MAP@0x24717..0x24733); no ruse writes it. Not saved. |
| `0x7bdb02` | ruse_sounds | high | investigation | RSINIT: the sound played with the animation (SE075.WAV on 1; MAP@0x244d7..0x244ec). Not saved. |
| `0x7bdb66` | ruse_sound_delays | high | investigation | RSINIT: the sound's delay, 200 (MAP@0x244f1..0x244f8). Not saved. |
| `0x7bdbca` | ruse_world_values | low | investigation | RSINIT: 2 on 3 巨大岩配置 and 1 on 36; RUSEACT puts it in the world cell G[0x1fc33b + G[0x7bdc93]] (RUSEACT@0x92e..0x94a), whose meaning is not read. Not saved. |
| `0x7bdc2e` | ruse_card_pictures | high | investigation | RSINIT: the card's picture, RS001.AGF..RS047.AGF: RUSE lists only ruses with one (RUSE@0x6f9) and draws it (RUSE@0xf22). Not saved. |
| `0x7bed06` | reinforcement_sides | med | investigation | REINIT: the side the reinforcement joins (7..97): a new fleet's G[0x3405f6] (SETREIN@0x961, @0x9e8..0x9ef); SETREIN also indexes G[0x30bdb8] and G[0x1ff348] with it. Not saved. |
| `0x7bf0ee` | reinforcement_fleets | med | investigation | REINIT: above 0, a sea reinforcement: SETREIN takes a free fleet slot and sets its G[0x340592] to this value (7..96; SETREIN@0x96d..0x9e3), as sea_area_start_fleets does; MAP reads it (MAP@0x15798 …). Not saved. |
| `0x7bf4d6` | reinforcement_legion_sets | med | investigation | REINIT: above 0, a land reinforcement: the new legion's set G[0x3434d8] (132..1247; SETREIN@0xc45, @0xd39..0xd47); MAP reads it (MAP@0x1585a …). Not saved. |
| `0x7bf8be` | reinforcement_unit_levels | low | investigation | REINIT: the least G[0x3442e8][legion][k] of each of the new legion's units (2..70; SETREIN@0xd89..0xe19), likely the level, as ruin_floor_unit_levels. Not saved. |
| `0x7bfca6` | reinforcement_worlds | high | investigation | REINIT: the world, which must be current_world to come and to stay (SETREIN@0x574..0x589, @0x75e..0x773). Not saved. |
| `0x7c008e` | reinforcement_zones | med | investigation | REINIT: the ZOINIT zone a legion lands in, which must be of the world (1..182; SETREIN@0x198..0x1ff). Not saved. |
| `0x7c0476` | reinforcement_areas | med | investigation | REINIT: the MOINIT sea area a fleet lands in, which must be of the world and open (1..209; SETREIN@0x10a..0x178). Not saved. |
| `0x7c085e` | reinforcement_zone_groups | med | investigation | REINIT: a zone_groups value: the legion lands in the first zone of the group that has no legion G[0x7923d1] (1..20; SETREIN@0x211..0x2a1). Not saved. |
| `0x7c1416` | reinforcement_chances | high | investigation | REINIT: the chance in percent that the reinforcement comes when its conditions hold (5, 15 or 100; random-modulo 100 at SETREIN@0x4d2..0x4ec). Not saved. |
| `0x7c17fe` | reinforcement_max_counts | med | investigation | REINIT: how many times the reinforcement may come, against reinforcement_counts (1; SETREIN@0x4fb..0x517). Not saved. |
| `0x7c1be6` | reinforcement_cooldowns | med | investigation | REINIT: the turns that must pass since reinforcement_last_turns (1..5; SETREIN@0x526..0x565); MAP reads it (MAP@0xf6ea, @0xfaa5, @0x103f0). Not saved. |
| `0x7c1fce` | reinforcement_first_turns | med | investigation | REINIT: the earliest turn: the value - 1 must not exceed map_turn (3, 5; SETREIN@0x598..0x5b4). Not saved. |
| `0x7c4eae` | reinforcement_required_flags | high | investigation | REINIT: story flags that must all be set for the reinforcement to come (2162..8320, 8334..8336; SETREIN@0x692..0x6bd). Not saved. |
| `0x7c5a66` | reinforcement_barring_flags | high | investigation | REINIT: story flags none of which may be set for the reinforcement to come (SETREIN@0x6ec..0x717). Not saved. |
| `0x7c661e` | reinforcement_durations | med | investigation | REINIT: the turns after reinforcement_start_turns at which the reinforcement ends (SETREIN@0x782..0x7c1). Never written. Not saved. |
| `0x7c6a06` | reinforcement_battle_end_flags | low | investigation | REINIT: when set (174 records), the reinforcement ends with a battle it is in, by the battle's parties G[0x346178], G[0x346179], their G[0x3431b6] and the result G[0x346160] (SETREIN@0x7d5..0x88d). Not saved. |
| `0x7c6dee` | reinforcement_end_flags | med | investigation | REINIT: story flags any of which ends the reinforcement (2518..8238, 3312; SETREIN@0x8ab..0x8e4). Not saved. |
| `0x7c855e` | blockade_worlds | high | investigation | BLINIT: the world of the blockade, which must be current_world (SETMOOR label_114): 1, 2, 2 and, from $3$, 29. Not saved. |
| `0x7c8946` | blockade_areas | high | investigation | BLINIT: the MOINIT sea area the blockade opens (213, 47, 47, 43); SETMOOR mode 0 sets its blockade_open_flags to 1 when the blockade's conditions hold (SETMOOR@0xbc..0xcf). Not saved. |
| `0x7c9116` | blockade_scenarios | med | investigation | BLINIT: a scenario the blockade is for, compared with current_scenario (SETMOOR label_114). Never written. Not saved. |
| `0x7c94fe` | blockade_first_turns | med | investigation | BLINIT: the earliest turn: the value - 1 must not exceed map_turn (SETMOOR label_114). Never written. Not saved. |
| `0x7ca49e` | blockade_required_flags | high | investigation | BLINIT: story flags that must all be set for the blockade to open (8004, 8005, 8008, 8167 in column 0; SETMOOR label_114). Not saved. |
| `0x7cb056` | blockade_barring_flags | med | investigation | BLINIT: story flags none of which may be set for the blockade to open (SETMOOR label_114). Never written. Not saved. |
| `0x7cbc0f` | sea_obstacle_kinds | high | investigation | RFINIT: the obstacle's kind, a DBINIT marker id (2 x12, 3, 4 x5); SETREEF puts it in the area's sea_area_obstacle_kinds when the obstacle comes (SETREEF@0x524..0x532). Not saved. |
| `0x7cbff7` | sea_obstacle_worlds | high | investigation | RFINIT: the world of the obstacle, which must be current_world (world 2 for the base's 6, 27 for $3$'s 12). Not saved. |
| `0x7cc3df` | sea_obstacle_areas | high | investigation | RFINIT: the MOINIT sea area the obstacle comes to (2..60). Not saved. |
| `0x7cc7c7` | sea_obstacle_max_counts | med | investigation | RFINIT: how many times the obstacle may come, against sea_obstacle_counts (1 on every record; SETREEF label_9c). Not saved. |
| `0x7ccbaf` | sea_obstacle_cooldowns | med | investigation | RFINIT: the turns between two comings (SETREEF label_9c). Never written. Not saved. |
| `0x7ccf97` | sea_obstacle_first_turns | med | investigation | RFINIT: the earliest turn the obstacle may come (SETREEF label_9c). Never written. Not saved. |
| `0x7cd767` | sea_obstacle_start_flags | med | investigation | RFINIT: story flags that must all be set for the obstacle to come (only id 6: 8009; SETREEF label_9c). Not saved. |
| `0x7ce31f` | sea_obstacle_start_barring_flags | med | investigation | RFINIT: story flags none of which may be set for the obstacle to come (8008 on the base's six; SETREEF label_9c). Not saved. |
| `0x7ceed7` | sea_obstacle_durations | med | investigation | RFINIT: how many turns the obstacle stays (SETREEF label_308). Never written. Not saved. |
| `0x7cf2bf` | sea_obstacle_end_flags | med | investigation | RFINIT: story flags that end the obstacle (8030..8166, one per record; SETREEF label_308). Not saved. |
| `0x7d0a30` | obstacle_marker_frame_counts | high | investigation | DBINIT: the frames of an obstacle kind's marker (8 for kinds 1 to 4); MAP animates it when 2 or more and bit 1 of G[0xa9bd] is clear (MAP@0x17593). The marker is row kind - 1 of texture 0x91 (MAP@0x17489..0x174e0). Not saved. |
| `0x7d0bc0` | obstacle_marker_scales | med | investigation | DBINIT: a scale of the marker, 100 + value percent (MAP@0x1752b). Never written. Not saved. |
| `0x7d0c24` | obstacle_marker_loop_times | high | investigation | DBINIT: the marker's animation time (360); a frame lasts the time over obstacle_marker_frame_counts (MAP@0x175b6). Not saved. |
| `0x7d1840` | installed_appends_mask | high | investigation | A bit per mounted append: $1$AUTORUN sets bit 1 ($1$AUTORUN@0xf8), $2$AUTORUN bit 2 (@0xd5), $3$AUTORUN bit 3 (@0xf8). 205 scripts test it, the scenes at @0x7e9 (SC0000@0x7e9), GAMESTART (@0x6..0x69), SAVE and GAMECLEAR. Not saved, set at every boot and load. |
| `0x7d1842` | title_append_pictures | high | investigation | A picture per append, slots 1 to 3 $1$SO057, $2$SO057, $3$SO057.AGF ($1$AUTORUN@0xdf, $2$AUTORUN@0xc6, $3$AUTORUN@0xdf); TITLE draws each set slot from 1 to 31 (TITLE@0x913, @0xab8). Slot 0 is not written. Not saved, rebuilt at every boot and load. |
| `0x7d1882` | ready_chain_script_ids | high | investigation | The ready hook's chain: slot 0 READY (INIT2@0x1a7), slots 1 to 3 $1$READY, $2$READY (empty), $3$READY ($n$AUTORUN@0xc1). SETADVFLAG walks it before every SCJUMP walk (SETADVFLAG@0x1d). Not saved, rebuilt at every boot and load. |
| `0x7d18a2` | scjump_chain_script_ids | high | investigation | The scene dispatch's chain: slot 0 SCJUMP (INIT2@0x161), slots 1 to 3 $1$SCJUMP, $2$SCJUMP (the dispatch only), $3$SCJUMP ($n$AUTORUN@0x7b). MAP (31 sites, MAP@0x4f6 ..) and DEAL (DEAL@0x46) walk it with the index scjump_chain_index after setting scjump_context_id. Not saved, rebuilt at every boot and load. |
| `0x7d1902` | wrinit_chain_script_ids | high | investigation | WRINIT's chain: slot 0 WRINIT (INIT2@0x166), slots 1 to 3 ($n$AUTORUN@0x80; $2$WRINIT empty). Walked by SETWORLD (@0x4b7, @0x535), MAP (@0x16d3b, @0x16d84) and DEBUGMAP (@0x89, @0x138). Not saved, rebuilt at every boot and load. |
| `0x7d1922` | zoinit_chain_script_ids | high | investigation | ZOINIT's chain: slot 0 ZOINIT (INIT2@0x16b), slots 1 to 3 ($n$AUTORUN@0x85; $2$ZOINIT empty). Walked by SETZONE@0x61 and DEBUGFIELD@0x27. Not saved, rebuilt at every boot and load. |
| `0x7d1942` | moinit_chain_script_ids | high | investigation | MOINIT's chain: slot 0 MOINIT (INIT2@0x170), slots 1 to 3 ($n$AUTORUN@0x8a; $2$MOINIT empty). Walked by SETMOOR (@0x75, @0xf8) and DEBUGFIELD@0x5f. Not saved, rebuilt at every boot and load. |
| `0x7d1962` | fiinit_chain_script_ids | high | investigation | FIINIT's chain: slot 0 FIINIT (INIT2@0x175), slots 1 to 3 ($n$AUTORUN@0x8f; $2$FIINIT empty). Walked by FIELD@0x6db, BRIEF@0x1e46 and MAP@0x12fbd. Not saved, rebuilt at every boot and load. |
| `0x7d1982` | fminit_chain_script_ids | high | investigation | FMINIT's chain: slot 0 FMINIT (INIT2@0x17a), slots 1 to 3 ($n$AUTORUN@0x94; $2$FMINIT empty). Walked by FIELD@0x713, BRIEF@0x1e5e and MAP@0x12fd5. Not saved, rebuilt at every boot and load. |
| `0x7d19a2` | shinit_chain_script_ids | high | investigation | SHINIT's chain: slot 0 SHINIT (INIT2@0x17f), slots 1 to 3 ($n$AUTORUN@0x99; $1$SHINIT empty). DEAL walks it before SHOP, with the index G[0x34f12b] (DEAL@0xfe). Not saved, rebuilt at every boot and load. |
| `0x7d19c2` | ddinit_chain_script_ids | high | investigation | DDINIT's chain: slot 0 DDINIT (INIT2@0x184), slots 1 to 3 ($n$AUTORUN@0x9e; all three empty). Walked by SETDEED@0x4a. Not saved, rebuilt at every boot and load. |
| `0x7d19e2` | dcinit_chain_script_ids | high | investigation | DCINIT's chain: slot 0 DCINIT (INIT2@0x189), slots 1 to 3 ($n$AUTORUN@0xa3; $2$ and $3$ empty). Walked by SETDOCK@0x61. Not saved, rebuilt at every boot and load. |
| `0x7d1a02` | frinit_chain_script_ids | high | investigation | FRINIT's chain: slot 0 FRINIT (INIT2@0x18e), slots 1 to 3 ($n$AUTORUN@0xa8; $2$FRINIT empty). Walked by SETFORCE@0x238, ADDUN@0x2f0 and MAP (@0x11e27, @0x121d5, @0x129bf, @0x12a81). Not saved, rebuilt at every boot and load. |
| `0x7d1a22` | evinit_chain_script_ids | high | investigation | EVINIT's chain: slot 0 EVINIT (INIT2@0x193), slots 1 to 3 ($n$AUTORUN@0xad; $2$EVINIT empty). Walked by MAP (@0xd318, @0x11d98). Not saved, rebuilt at every boot and load. |
| `0x7d1a42` | dpinit_chain_script_ids | high | investigation | DPINIT's chain: slot 0 DPINIT (INIT2@0x198), slots 1 to 3 ($n$AUTORUN@0xb2; $2$DPINIT empty). Walked by MAP@0x12b18. Not saved, rebuilt at every boot and load. |
| `0x7d1a62` | btaninit_chain_script_ids | high | investigation | BTANINIT's chain: slot 0 BTANINIT (INIT2@0x19d), slots 1 to 3 ($n$AUTORUN@0xb7). Walked by DRAWEFFECT@0x14c. Not saved, rebuilt at every boot and load. |
| `0x7d1a82` | tumes_chain_script_ids | high | investigation | The tutorials' text chain: slot 0 TUMES (INIT2@0x1a2), slots 1 to 3 ($n$AUTORUN@0xbc; all three empty). TUTORIAL walks it until G[0x605ba1] is set (TUTORIAL@0x3fa..0x42b); TUMES writes the page of tutorial_current. Not saved, rebuilt at every boot and load. |
| `0x7d1aa2` | setssbonus_chain_script_ids | high | investigation | SETSSBONUS's chain: slot 0 SETSSBONUS (INIT2@0x1ac), slots 1 and 3 ($1$AUTORUN@0xc6 empty, $3$AUTORUN@0xc6); the second append puts none. Walked by FIELD@0x2803. Not saved, rebuilt at every boot and load. |
| `0x7d1ac2` | magicact_chain_script_ids | high | investigation | MAGICACT's chain: slot 0 MAGICACT (INIT2@0x1b1), slots 1 and 3 ($n$AUTORUN@0xcb). Walked by EXECMAGIC@0x11ea. Not saved, rebuilt at every boot and load. |
| `0x7d1ae2` | ruse_chain_script_ids | high | investigation | The ruses' chain, two scripts a slot: slot 0 RUSESEEK, RUSEACT (INIT2@0x1b6, @0x1bb), slots 1 and 3 ($1$AUTORUN@0xd0, @0xd5 at G[0x7d1ae4]; $3$AUTORUN@0xd0, @0xd5 at G[0x7d1ae8]). Column 0 is walked by RSRTN@0x1fb and RUSE (@0x8e4, @0x9cc); no script reads column 1 by a base. Not saved, rebuilt at every boot and load. |
| `0x6` | — | low | auto-shape | array |
| `GS 0x3f1` | — | low | auto-shape | array |
| `GS 0x405` | — | low | auto-shape | array |
| `GS 0x4ce` | — | low | auto-shape | array |
| `GS 0x4e2` | — | low | auto-shape | array |
| `0x7d6` | — | low | auto-shape | array |
| `0xbbe` | — | low | auto-shape | array |
| `0xfa6` | — | low | auto-shape | array |
| `0x3f72` | — | low | auto-shape | array |
| `0x3f86` | — | low | auto-shape | array |
| `0x3f9a` | — | low | auto-shape | array |
| `0x3fae` | — | low | auto-shape | array |
| `0x3fc2` | — | low | auto-shape | array |
| `0x3fd6` | — | low | auto-shape | array |
| `0x4f9e` | — | low | auto-shape | array |
| `0x76ce` | — | low | auto-shape | array |
| `0xb1a2` | — | low | auto-shape | array |
| `0xd8b2` | — | low | auto-shape | array |
| `0xffc3` | — | low | auto-shape | array |
| `GS 0x17e59` | — | low | auto-shape | array |
| `GS 0x17e64` | — | low | auto-shape | array |
| `0x1f8c8b` | — | low | auto-shape | array |
| `0x1f9073` | — | low | auto-shape | array |
| `0x1fabcb` | — | low | auto-shape | array |
| `0x1fafb3` | — | low | auto-shape | array |
| `0x1fb39b` | — | low | auto-shape | array |
| `0x1fb783` | — | low | auto-shape | array |
| `0x1fbb6b` | — | low | auto-shape | array |
| `0x1fc723` | — | low | auto-shape | array |
| `0x1fcb0b` | — | low | auto-shape | array |
| `0x1fee33` | — | low | auto-shape | array |
| `0x1feefc` | — | low | auto-shape | array |
| `0x1ff3ac` | — | low | auto-shape | array |
| `0x1ff410` | — | low | auto-shape | array |
| `0x30bd54` | — | low | auto-shape | array |
| `0x30bdb8` | — | low | auto-shape | array |
| `0x30be80` | — | low | auto-shape | array |
| `0x318554` | — | low | auto-shape | array |
| `0x34052e` | — | low | auto-shape | array |
| `0x3405f6` | — | low | auto-shape | array |
| `0x34065a` | — | low | auto-shape | array |
| `0x3406be` | — | low | auto-shape | array |
| `0x340722` | — | low | auto-shape | array |
| `0x340786` | — | low | auto-shape | array |
| `0x3407ea` | — | low | auto-shape | array |
| `0x34084e` | — | low | auto-shape | array |
| `0x342fc2` | — | low | auto-shape | array |
| `0x343026` | — | low | auto-shape | array |
| `0x343152` | — | low | auto-shape | array |
| `0x3431b6` | — | low | auto-shape | array |
| `0x34321a` | — | low | auto-shape | array |
| `0x34327e` | — | low | auto-shape | array |
| `0x3432e2` | — | low | auto-shape | array |
| `0x343346` | — | low | auto-shape | array |
| `0x3433aa` | — | low | auto-shape | array |
| `0x343410` | — | low | auto-shape | array |
| `0x343668` | — | low | auto-shape | array |
| `0x343730` | — | low | auto-shape | array |
| `0x3437f8` | — | low | auto-shape | array |
| `0x3438c0` | — | low | auto-shape | array |
| `0x344c48` | — | low | auto-shape | array |
| `0x344d10` | — | low | auto-shape | array |
| `0x344dd8` | — | low | auto-shape | array |
| `0x3454e0` | — | low | auto-shape | array |
| `0x3455a8` | — | low | auto-shape | array |
| `0x345738` | — | low | auto-shape | array |
| `0x345800` | — | low | auto-shape | array |
| `0x345990` | — | low | auto-shape | array |
| `0x345a58` | — | low | auto-shape | array |
| `0x345b20` | — | low | auto-shape | array |
| `0x345be8` | — | low | auto-shape | array |
| `0x346169` | — | low | auto-shape | array |
| `0x34616c` | — | low | auto-shape | array |
| `0x34616f` | — | low | auto-shape | array |
| `0x346172` | — | low | auto-shape | array |
| `0x346175` | — | low | auto-shape | array |
| `0x34f07f` | — | low | auto-shape | array |
| `0x34f0e3` | — | low | auto-shape | array |
| `0x34f15b` | — | low | auto-shape | array |
| `0x34f16f` | — | low | auto-shape | array |
| `0x3518be` | — | low | auto-shape | array |
| `0x3518d3` | — | low | auto-shape | array |
| `0x35199b` | — | low | auto-shape | array |
| `0x351a6a` | — | low | auto-shape | array |
| `0x351a7f` | — | low | auto-shape | array |
| `0x351b47` | — | low | auto-shape | array |
| `0x42a399` | — | low | auto-shape | array |
| `0x42a3b7` | — | low | auto-shape | array |
| `0x42a3d5` | — | low | auto-shape | array |
| `0x42a3f3` | — | low | auto-shape | array |
| `0x42a4e3` | — | low | auto-shape | array |
| `0x4bff8e` | — | low | auto-shape | array |
| `0x4c269e` | — | low | auto-shape | array |
| `0x50e191` | — | low | auto-shape | array |
| `0x5f2468` | — | low | auto-shape | array |
| `0x605b6c` | — | low | auto-shape | array |
| `0x605b83` | — | low | auto-shape | array |
| `0x605b8c` | — | low | auto-shape | array |
| `0x605b95` | — | low | auto-shape | array |
| `0x606f4a` | — | low | auto-shape | array |
| `0x607332` | — | low | auto-shape | array |
| `0x60bd6a` | — | low | auto-shape | array |
| `0x60c152` | — | low | auto-shape | array |
| `0x63d662` | — | low | auto-shape | array |
| `0x76701a` | — | low | auto-shape | array |
| `0x767402` | — | low | auto-shape | array |
| `0x7677ea` | — | low | auto-shape | array |
| `0x767bd2` | — | low | auto-shape | array |
| `0x776e02` | — | low | auto-shape | array |
| `0x790f9a` | — | low | auto-shape | array |
| `0x790ffe` | — | low | auto-shape | array |
| `0x791062` | — | low | auto-shape | array |
| `0x791748` | — | low | auto-shape | array |
| `0x791b31` | — | low | auto-shape | array |
| `0x791b95` | — | low | auto-shape | array |
| `0x791bf9` | — | low | auto-shape | array |
| `0x791fe1` | — | low | auto-shape | array |
| `0x7923d1` | — | low | auto-shape | array |
| `0x7927b9` | — | low | auto-shape | array |
| `0x792ba1` | — | low | auto-shape | array |
| `0x796355` | — | low | auto-shape | array |
| `0x796869` | — | low | auto-shape | array |
| `0x7968cd` | — | low | auto-shape | array |
| `0x796931` | — | low | auto-shape | array |
| `0x7969f9` | — | low | auto-shape | array |
| `0x796a5d` | — | low | auto-shape | array |
| `0x796ac1` | — | low | auto-shape | array |
| `0x796bed` | — | low | auto-shape | array |
| `0x796c51` | — | low | auto-shape | array |
| `0x796cb5` | — | low | auto-shape | array |
| `0x796d19` | — | low | auto-shape | array |
| `0x796d7d` | — | low | auto-shape | array |
| `0x796de1` | — | low | auto-shape | array |
| `0x796e45` | — | low | auto-shape | array |
| `0x796ea9` | — | low | auto-shape | array |
| `0x797615` | — | low | auto-shape | array |
| `0x797684` | — | low | auto-shape | array |
| `0x797686` | — | low | auto-shape | array |
| `0x79846c` | — | low | auto-shape | array |
| `0x798854` | — | low | auto-shape | array |
| `0x7997f4` | — | low | auto-shape | array |
| `0x799fc4` | — | low | auto-shape | array |
| `0x79ab7c` | — | low | auto-shape | array |
| `0x79b34c` | — | low | auto-shape | array |
| `0x79b734` | — | low | auto-shape | array |
| `0x79bb1c` | — | low | auto-shape | array |
| `0x79bf04` | — | low | auto-shape | array |
| `0x79e3f8` | — | low | auto-shape | array |
| `0x79e410` | — | low | auto-shape | array |
| `0x79e413` | — | low | auto-shape | array |
| `0x79e416` | — | low | auto-shape | array |
| `0x79e419` | — | low | auto-shape | array |
| `0x79ed80` | — | low | auto-shape | array |
| `0x79ed83` | — | low | auto-shape | array |
| `0x79ed86` | — | low | auto-shape | array |
| `0x79ee61` | — | low | auto-shape | array |
| `0x79ee65` | — | low | auto-shape | array |
| `0x79ee8d` | — | low | auto-shape | array |
| `0x79ee90` | — | low | auto-shape | array |
| `0x79ee93` | — | low | auto-shape | array |
| `0x79ee96` | — | low | auto-shape | array |
| `0x79ee99` | — | low | auto-shape | array |
| `0x79ee9c` | — | low | auto-shape | array |
| `0x79ee9f` | — | low | auto-shape | array |
| `0x79eea2` | — | low | auto-shape | array |
| `0x79f032` | — | low | auto-shape | array |
| `0x79f05a` | — | low | auto-shape | array |
| `0x79f082` | — | low | auto-shape | array |
| `0x79f0aa` | — | low | auto-shape | array |
| `0x79f0d2` | — | low | auto-shape | array |
| `0x79f0d4` | — | low | auto-shape | array |
| `0x79f0d6` | — | low | auto-shape | array |
| `0x79f0d8` | — | low | auto-shape | array |
| `0x79f336` | — | low | auto-shape | array |
| `0x79f35d` | — | low | auto-shape | array |
| `0x79f390` | — | low | auto-shape | array |
| `0x79f408` | — | low | auto-shape | array |
| `0x79f430` | — | low | auto-shape | array |
| `0x79f458` | — | low | auto-shape | array |
| `0x79f480` | — | low | auto-shape | array |
| `0x79f4a8` | — | low | auto-shape | array |
| `0x79f4d0` | — | low | auto-shape | array |
| `0x79f4f8` | — | low | auto-shape | array |
| `0x79f520` | — | low | auto-shape | array |
| `0x79f548` | — | low | auto-shape | array |
| `0x79f570` | — | low | auto-shape | array |
| `0x79f598` | — | low | auto-shape | array |
| `0x79f5c0` | — | low | auto-shape | array |
| `0x79f5e8` | — | low | auto-shape | array |
| `0x79f700` | — | low | auto-shape | array |
| `0x79f728` | — | low | auto-shape | array |
| `0x79f750` | — | low | auto-shape | array |
| `0x79f818` | — | low | auto-shape | array |
| `0x79f840` | — | low | auto-shape | array |
| `0x79f868` | — | low | auto-shape | array |
| `0x79f890` | — | low | auto-shape | array |
| `0x79f8b8` | — | low | auto-shape | array |
| `0x79f8e0` | — | low | auto-shape | array |
| `0x79f908` | — | low | auto-shape | array |
| `0x79f930` | — | low | auto-shape | array |
| `0x79f958` | — | low | auto-shape | array |
| `0x79f980` | — | low | auto-shape | array |
| `0x79f9a8` | — | low | auto-shape | array |
| `0x79f9d0` | — | low | auto-shape | array |
| `0x79f9f8` | — | low | auto-shape | array |
| `0x79fb88` | — | low | auto-shape | array |
| `0x79fbb0` | — | low | auto-shape | array |
| `0x79fbd8` | — | low | auto-shape | array |
| `0x79fc00` | — | low | auto-shape | array |
| `0x7a0308` | — | low | auto-shape | array |
| `0x7a0330` | — | low | auto-shape | array |
| `0x7a0358` | — | low | auto-shape | array |
| `0x7a0380` | — | low | auto-shape | array |
| `0x7a03a8` | — | low | auto-shape | array |
| `0x7a03d0` | — | low | auto-shape | array |
| `0x7a03f8` | — | low | auto-shape | array |
| `0x7a0420` | — | low | auto-shape | array |
| `0x7a0448` | — | low | auto-shape | array |
| `0x7a0600` | — | low | auto-shape | array |
| `0x7a0628` | — | low | auto-shape | array |
| `0x7a0650` | — | low | auto-shape | array |
| `0x7a0ab0` | — | low | auto-shape | array |
| `0x7a0c40` | — | low | auto-shape | array |
| `0x7a0c90` | — | low | auto-shape | array |
| `0x7a0cb8` | — | low | auto-shape | array |
| `0x7b8b51` | — | low | auto-shape | array |
| `0x7b8f39` | — | low | auto-shape | array |
| `0x7b9321` | — | low | auto-shape | array |
| `0x7bec37` | — | low | auto-shape | array |
| `0x7bec3b` | — | low | auto-shape | array |
| `0x7bec9f` | — | low | auto-shape | array |
| `0x7c0c46` | — | low | auto-shape | array |
| `0x7c102e` | — | low | auto-shape | array |
| `0x7c23b6` | — | low | auto-shape | array |
| `0x7c279e` | — | low | auto-shape | array |
| `0x7c2b86` | — | low | auto-shape | array |
| `0x7c2f6e` | — | low | auto-shape | array |
| `0x7c8d2e` | — | low | auto-shape | array |
| `0x7c98e6` | — | low | auto-shape | array |
| `0x7c9cce` | — | low | auto-shape | array |
| `0x7ca0b6` | — | low | auto-shape | array |
| `0x7cd37f` | — | low | auto-shape | array |
| `0x7d0a94` | — | low | auto-shape | array |
| `0x7d0af8` | — | low | auto-shape | array |
| `0x7d0b5c` | — | low | auto-shape | array |
| `0x7d0c88` | — | low | auto-shape | array |
| `0x7d1070` | — | low | auto-shape | array |
| `0x7d1458` | — | low | auto-shape | array |
| `0x7d1862` | — | low | auto-shape | array |
| `0x7d18c2` | — | low | auto-shape | array |
| `0x7d18e2` | — | low | auto-shape | array |

## index-pointer

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x0` | system_mode | high | investigation | SYSTEM4's mode (SYSTEM4@0x29e..0x8df): 1 a scene, 2 FIELD, 3 MAP, 4 NOVEL, 5 DEAL; another value is an error. Saved. |
| `0x1` | system_next_mode | high | investigation | The mode after the scene queue: SYSTEM4 takes it at the queue's end (SYSTEM4@0x44a..0x458, @0x870..0x87e); MAP sets 3 (MAP@0x2c7fd), DEAL 5 when the queue is not empty. Saved. |
| `0x2` | system_base_mode | med | investigation | The mode a SCJUMP walker copies in before it walks the chain (MAP, DEAL@0x0..). Its readers are not traced. Saved. |
| `0x1394` | current_scene_script_id | high | investigation | The script the scene pass calls (SYSTEM4@0x6dc): scene_script_ids[current_scene_id] unless scene_run_mode is set (SYSTEM4@0x4fa..0x50f), SC0000 (0x7c) when 0 (@0x514..0x522). Also written by GAMESTART@0x1e16, SC0010@0x147e, SC0710, SC5710, TITLE; NOVEL calls it (NOVEL@0x223). Saved. |
| `0x3f18` | adv_speaker_id | high | investigation | The page's speaker, a character id, or −1 for narration (SC2100@0x1515); the name, the voice setting and the heard flag follow it. History metadata 2 (SC0000 label_1872d) and 4 (SC2100@0x18c3). Saved, below the prefix. |
| `0x3f1a` | adv_speaker_name_width | med | investigation | The name plate's length, which CONFIG sets with adv_speaker_name (CONFIG@0x65d..0x6dc). Saved, below the prefix. |
| `0x3f1b` | adv_speaker_name_form | high | investigation | The name form the scene sets for the line, 0..5 (character_name_forms); history metadata 3; a line in form 0 sets the heard flag (SC0000@0x18737..0x18797). Saved, below the prefix. |
| `0x3f1c` | adv_face_shown | med | investigation | The face on element 0xd, which SC0000's label_186e8 keeps after showing scene_face_picture; a negative face or G[0x1398] = 1 releases it (label_1883f). Saved, below the prefix. |
| `0x3f1e` | scjump_context_id | high | investigation | The SCJUMP context, 1 to 9: MAP sets 1 to 6, 8 and 9 before its walks, DEAL 7 (DEAL@0x0); SCJUMP dispatches on it (SCJUMP@0x0..0x7e); SN0000 sets it from scene_offer_contexts for scene 0 (SN0000@0x5300..0x5311). Saved. |
| `0x4fb8` | adv_background_voice_clip | med | investigation | A voice clip the scenes set and clear (0x2124, 0x2127 …); while it is set, skipping a page does not stop voice channel 2 (SC2100@0x1807..0x1815). Saved, below the prefix. |
| `0x9df0` | current_scenario | high | investigation | The STINIT scenario in play: GAMESTART label_89d sets it from the scenario menu, DEBUGMAP@0x649 sets it to player_force + 1; SCJUMP, DPINIT and EVINIT branch on it, and BLINIT names one (blockade_scenarios). Saved. |
| `0xb19a` | player_force | med | investigation | The player's force, by GAMESTART's writes (GAMESTART@0xc0f..0xc77) and INITGAME's copy into G[0x1feefb]; INIT sets 1. 2105 reads; SCJUMP tests it in 555 rules. MAP sets it when the player's force changes: to G[0x1feefb] while that force is in play, else to the first force in play by its sort (MAP@0xd1ba..0xd2a0), and copies it back into G[0x1feefb] (MAP@0xd2f1). DRAWZONEPOLY@0x379 compares a fleet's side G[0x3405f6] with it, and SETRUIN tests a ruin's ruin_side_masks bit for it (SETRUIN@0x18b). Saved. |
| `0x107f7` | current_world | high | investigation | The world in play, a WRINIT branch (1..6, 15, 16, 21, 26..29) and the selector of WRINIT, ZOINIT and MOINIT. INITGAME@0x0 builds it (SETWORLD mode 0), CHANGEWORLD@0x167 sets it from world_destination, and INIT2@0x309 rebuilds the world's tables from it on every boot and load (SETWORLD mode 1, which returns when it is 0, SETWORLD@0x4e6). INIT sets 1 (INIT@0x0..), GAMESTART sets it from STINIT's G[0x42a37b + scenario] (GAMESTART@0xbca..0xbd1), and DEBUGMAP sets it; SCJUMP tests it in 86 rules. Saved. |
| `0x10802` | world_destination | high | investigation | The world a fleet goes to: MAP@0x16e27 sets it from column 0 of the area's sea_area_world_exits, and CHANGEWORLD@0x167 makes it current_world. Saved. |
| `0x10803` | world_destination_area | high | investigation | The sea area of arrival in world_destination: MAP@0x16e37 sets it from column 1 of sea_area_world_exits, and CHANGEWORLD@0x16c copies it into current_sea_area. Saved. |
| `0x10805` | field_id | high | investigation | The battle field in play (FieldNo in MAP's debug labels, MAP@0x2c876..), the selector of FIINIT's and FMINIT's branches. Set by FIELD@0x4c6..0x5fd (DLINIT's, 199 for BtMode 2, the ship's SBINIT field, the moor's), BRIEF@0x1d45..0x1dfd and MAP@0x12ece and @0x12f74 (a ruin floor, the zone's). Saved. |
| `0x10806` | encounter_in_play | high | investigation | The ELINIT encounter on its way: SENSEEVIL stores the first id whose conditions hold (SENSEEVIL@0x233) and FIELD sets the fleet up from it (FIELD@0xb37..0xb72) and clears it when the count runs back to 0 (FIELD@0x303d). Saved, below the prefix. |
| `0x10807` | current_zone | med | investigation | A ZOINIT zone in play: when it is above 0, BRIEF@0x1de8..0x1df6 takes the battle field G[0x10805] from its zone_battle_fields. Who sets it is not read. MAP's debug labels call it ZoneNo; MAP@0x12f74 takes the field from it too (SETZONE@0xbe). Saved. |
| `0x10808` | current_sea_area | med | investigation | A MOINIT sea area in play: CHANGEWORLD@0x16c sets it on arrival, and BRIEF@0x1dd9 and FIELD@0x5f6 take the battle field G[0x10805] from its sea_area_battle_fields. MAP's debug labels call it MoorNo (SETMOOR@0x345). Saved. |
| `0x346160` | battle_winner | med | investigation | The battle's result: FIELD sets -1 as it starts the battle (FIELD@0x84..0x93), and the winning side once it has one, 0 the first or 1 the second, or 2 when neither wins (FIELD@0x53d0..0x5496). COMMITPARTY and AFTERMATH read it: a won battle's rewards need 0 (AFTERMATH@0x1da). SCJUMP tests it in 189 places, MAP and RESULT read and set it. Saved. |
| `0x346161` | battle_forces | med | investigation | BtForce in MAP's debug labels: the force of each battle side; BRIEF@0x1d6d and MAP@0x11c51 take its faction. Saved. |
| `0x346164` | battle_legions | med | investigation | BtLeg in MAP's debug labels: the legion of each battle side (BRIEF@0x1240). Saved. |
| `0x346168` | battle_mode | med | investigation | BtMode in MAP's debug labels: the battle's mode; with 2 FIELD@0x540 plays field 199 (総力戦), with 1 BRIEF@0x1d5f picks the field from a ship. Saved. |
| `0x346178` | battle_ships | med | investigation | BtShip in MAP's debug labels: the ship of each battle side; FIELD@0x5ee and BRIEF@0x1da9..0x1dd1 take field_id from SBINIT's G[0x79095a][ship_kinds[ship]]. Saved. |
| `0x34617c` | duel_in_play | high | investigation | The duel SYSTEM4's mode loop is playing, taken from duel_list (SYSTEM4@0x2cd..0x2d4); FIELD reads DLINIT's arrays by it (FIELD@0x29d, @0x4bf, @0x735). Saved. |
| `0x34617d` | duel_context | high | investigation | Which duels SETDUEL lists, matched against duel_kinds: 1 set by MAP before its duel check (MAP@0x5a08), 2 by SHOP for shop 1 (SHOP@0x65), 0 otherwise (SHOP@0x6d, @0x75; MAP@0x5a4e; SYSTEM4@0x3e3). FIELD and RESULT test it for a duel battle (FIELD@0x72e, RESULT@0x121). Saved. |
| `0x346249` | shop_in_play | high | investigation | SHINIT's selector, the shop: 1 and 2 in the base, 3 in $2$SHINIT, 4 in $3$SHINIT. MAP@0x71b7 and TITLE@0x77e set it, SCJUMP tests it, SHOP lists duels for shop 1 (SHOP@0x57). Saved. |
| `0x34624a` | ruin_dungeon_in_play | med | investigation | The DUINIT row of the floor in play (MAP@0x12ec3, AFTERMATH@0x2df, @0x38e). Saved. |
| `0x34624b` | ruin_floor_in_play | med | investigation | The floor in play, 0 to 9, of ruin_dungeon_in_play: BRIEF@0x1338 sets it, BRIEF, MAP@0x12ec3 and AFTERMATH@0x2df read the floor 100 x row + floor. Saved. |
| `0x34624d` | ruin_in_play | med | investigation | The RUINIT ruin in play: BRIEF@0x194f reads its ruin_dungeons. Saved. |
| `0x34f118` | scene_face_picture | med | investigation | The face the scene sets for the line, a CA picture (0x27e CA001AB); the page walks the hook chain G[0x7d18e2] while it is unchanged, which nothing fills in this game. Not saved. |
| `0x34f119` | adv_voice_clip | high | investigation | The line's voice (SC2100@0x18b7), played at @0x1964; cleared when voice_muted is set, or under skip or read skip (@0x1918..0x1945); history metadata 7 (@0x18cf). Not saved. |
| `0x34f191` | adv_voice_setting | high | investigation | The line's voice setting, copied from voice_setting_in_play (SC2100@0x18b2); it picks voice_volumes for op 0x2ff (@0x1951). Not saved. |
| `0x34f193` | scjump_chain_index | high | investigation | The slot index MAP and DEAL walk scjump_chain_script_ids with (DEAL@0x46, MAP@0x4f6 ..). Not saved. |
| `0x3518a6` | item_force_in_work | high | investigation | ADDITEM's force (ADDITEM@0x1); AFTERMATH sets it to G[0xb19a] (AFTERMATH@0x219), GAMESTART to each force it fills (GAMESTART@0x11a1). Not saved. |
| `0x375667` | cg_open_tab | med | investigation | The CG gallery's open tab, kept by CGMODE and CGVIEWER (CGMODE@0x878, CGVIEWER@0x0, @0x1e01). Not saved. |
| `0x375668` | cg_open_page | med | investigation | The CG gallery's open page (CGMODE@0x884, CGVIEWER@0x5, @0x1e06). Not saved. |
| `0x375c08` | config_open_tab | med | investigation | The options screen's open tab, 0 to 4 (CONFIG@0xac, @0xc1; CONFIG1@0xcd8): CONFIG1 lists the items whose option_item_tabs cell is this + 1 (CONFIG1@0x1129..0x113b) and resets by it (CONFIG1@0xcfb..0xd56). Not saved. |
| `0x38ac22` | figure_viewer_character | high | investigation | FIGVIEWER's character, set by INFOCH (INFOCH@0xaf8); the cell between VIINIT and CIINIT. Not saved. |
| `0x391d6b` | figure_viewer_form | high | investigation | FIGVIEWER's form, set by INFOCH (INFOCH@0xafd); the cell between CIINIT and CFINIT. Not saved. |
| `0x42b0ba` | voice_setting_in_play | high | investigation | The voice setting the page chose: 0 for narration, else character_voice_settings through character_base_characters, else 1, 2 or 3 by character_sexes (SC2100@0x182f..0x18ad; SC0000@0x187b5..0x18818); the voice page sets it to the row it shows (CONFIG2@0x14d4). Not saved. |
| `0x42b0bb` | voice_speaker_sex | high | investigation | The speaker's sex, character_sexes[adv_speaker_id], or 0 for narration (SC2100@0x183d, @0x1851); the voice choice and voice_muted read it. Not saved. |
| `0x42d7cd` | class_argument | med | investigation | A class id the scenes and AFTERMATH set before calling a unit script (AFTERMATH@0x517, DEBUGFIELD@0x13e, $1$SC5720@0x664f); the cell before CLINIT. Not saved. |
| `0x50e196` | skill_in_work | high | investigation | The skill whose side bonus is applied: FIELD copies the unit's battle_unit_skills here (FIELD@0x27e4..0x27eb) and calls its chain slot; SETSSBONUS branches on it (SETSSBONUS@0x74). Not saved. |
| `0x50e197` | skill_level_in_work | high | investigation | The level, 1..5, of skill_in_work: FIELD copies battle_unit_skill_levels (FIELD@0x27f0..0x27f7); SETSSBONUS takes skill_level_values at it less 1 (SETSSBONUS@0xb2). Not saved. |
| `0x50f201` | item_in_work | high | investigation | ADDITEM's item (ADDITEM@0x6); AFTERMATH sets it to the special fleet's reward (AFTERMATH@0x225), GAMESTART to a starting item (GAMESTART@0x11a6). Not saved. |
| `0x515f63` | field_personality_argument | med | investigation | The personality FIELD copies from class_personalities before reading MNINIT (FIELD@0x1e9a); the cell before MNINIT. Not saved. |
| `0x5168c5` | routine_in_play | high | investigation | The routine UNRTN runs, the unit's battle_unit_routines (UNRTN@0x247..0x24e). Not saved. |
| `0x5168c6` | routine_step_in_play | high | investigation | The step UNRTN runs, in routine_step_orders' order (UNRTN@0x289..0x290). Not saved. |
| `0x5f5353` | map_event_argument | high | investigation | The event MAP fired, which DRAWMESBOX draws (MAP@0x243d0; DRAWMESBOX@0xcce); the cell before CAINIT. Not saved. |
| `0x601ed8` | battle_effect_in_play | high | investigation | The BTANINIT effect id DRAWEFFECT is loading, from battle_animation_effects (DRAWEFFECT@0x10a..0x115); BTANINIT and its fragments test it (BTANINIT@0x0). Not saved. |
| `0x601ed9` | battle_effect_slot_in_play | high | investigation | The effect slot, 0..6, DRAWEFFECT is filling (DRAWEFFECT@0xdb..0xea); BTANINIT writes the battle_effect arrays at it. Not saved. |
| `0x601eda` | battle_animation_in_play | high | investigation | The BTANINIT2 animation DRAWEFFECT plays: EXECMAGIC sets it from magic_battle_animations (EXECMAGIC@0xd36..0xd3d). Not saved. |
| `0x601edb` | battle_effect_point | med | investigation | The screen x and y where slots 2 and 3 are drawn (DRAWEFFECT@0x2f4..0x321); EXECMAGIC sets them (EXECMAGIC@0xd57). Not saved. |
| `0x605b9f` | tutorial_current | high | investigation | The tutorial to show: MAP (MAP@0xf14 12, @0xfb9 26, @0x105e 37), FIELD, BRIEF, DOCK, LEGEDIT, MAGICEDIT, RUSE and SHOP set it before TUTORIAL; TUMES writes the page by it (TUMES@0x0); TUTORIAL clears it when it shows nothing (TUTORIAL@0x3b). Saved. |
| `0x786a5b` | force_chain_force | high | investigation | The force the FRINIT, EVINIT and DPINIT chains are run for: SETFORCE (SETFORCE@0x1fe..0x253), ADDUN (ADDUN@0x2c9..0x30b) and MAP (MAP@0xd2f6, @0x11d76, @0x11e00, @0x12af6) set it and set it back to 0 after the walk. Not saved. |
| `0x79112a` | special_fleet_in_play | high | investigation | The EBINIT fleet in the battle: FIELD sets it from encounter_fleets (FIELD@0xb3e..0xb45); FIELD, AFTERMATH, COMMITPARTY and TOURNEY read it (AFTERMATH@0x1e8). Not saved. |
| `0x791383` | world_geometry_script_ids | med | investigation | By chain slot and world (slot x 30 + world), the WORLDxx script that writes the world's geometry (zone polygons, sea area and ruin positions); INIT2 lists WORLD01..06 and 11..16 in slot 0 (G[0x791384]..). SETWORLD runs each nonzero one before the WRINIT slot (SETWORLD@0x497..0x4cc, @0x515..0x54a). Slot 1 holds $1$WORLD01 and $1$WORLD21, slot 2 $2$WORLD01, slot 3 $3$WORLD26 to 29 (the appends' AUTORUNs). Not saved. |
| `0x79569e` | formation_in_work | high | investigation | The formation FIELD places a side by, copied from battle_side_formations (FIELD@0x1c01..0x1c08, @0x3c47); FIELD indexes the slot arrays by it (FIELD@0x218e). Not saved. |
| `0x7958c5` | magic_in_play | high | investigation | The magic EXECMAGIC casts (its comment names it, EXECMAGIC@0x9); MAGICACT and its fragments branch on it (MAGICACT@0x2e); AFTERMATH and the scenes set it to a magic they have just taught, for SHOWDIALOG to announce (AFTERMATH@0x24f, SC2100@0xfa29). Not saved. |
| `0x7958c6` | magic_stage_in_play | high | investigation | The stage, 1..5, of the cast: FIELD sets it (FIELD@0x3782); EXECMAGIC and FIELD index magic_stage_effects and magic_stage_durations by it (EXECMAGIC@0x3b6, FIELD@0x3a7b). Not saved. |
| `0x7958c7` | magic_side_in_play | med | investigation | The side casting magic_in_play; FIELD sets it (FIELD@0x2fb3); EXECMAGIC and MAGICACT index the drag points G[0x79ed89 + 2 x side + 1] by it (EXECMAGIC@0x80, MAGICACT@0x48). Not saved. |
| `0x7958c8` | magic_target_unit | high | investigation | The unit the cast works on, set by FIELD (FIELD@0x18f0); MAGICACT moves it (MAGICACT@0x33..0x71) and EXECMAGIC reads its mark battle_unit_effect_marks (EXECMAGIC@0x105d). Not saved. |
| `0x79e3fb` | battle_side_formations | high | investigation | Each side's FOINIT formation: FIELD sets both to 1 (FIELD@0x22c, @0x231) and reads them for the matchup (FIELD@0x7ec, @0x2968); MAP, BRIEF and TOURNEY index them too (MAP@0x112d5, TOURNEY@0x37d), whether to set them is not read. MAP's debug labels call it BtForm; BRIEF@0x13b3 sets side 1's from legion_formations, and MAP@0x11ba3 resets it to 1. Not saved. |
| `0x79f367` | battle_unit_in_work | high | investigation | The battle unit in work: FIELD sets it before the skill bonus (FIELD@0x2811) and UNRTN runs for it (UNRTN@0x5a); SETUN fills it, SETSSBONUS takes its side (SETSSBONUS@0x0). Not saved. |
| `0x7a9d6c` | dock_ship_kind | high | investigation | DCINIT's selector, a ship kind (SBINIT id): SETDOCK sets it from G[0x7923ca] and walks the chain (SETDOCK@0x2d..0x81); callers pass ship_kinds G[0x340592 + ship] (SETSHIP@0x23c..0x246, DOCK@0x191c..0x1932, DEBUGMAP@0xbe9). The base has kinds 1..7, 15 and 38, $1$DCINIT kind 51. Not saved. |
| `0x7bcdb9` | ruse_in_work | high | investigation | The ruse RUSE works on (RUSE@0x6a8, @0x846); RUSE indexes ruse_target_bits and ruse_costs by it (RUSE@0x628, @0x88e), RUSEACT ruse_zone_percents (RUSEACT@0x534). Not saved. |
| `0x7d1b22` | scene_run_mode | high | investigation | 1 for TITLE's debug scene jump (TITLE@0x6ec, script from the shared profile @0x6fb..0x707); -1 for DEBUGADV and DEBUGADV2 (TITLE@0x717, @0x735) and a replay's setup (HMODE@0xb1b), 0 for its call (HMODE@0xcd7). While set, the pass keeps current_scene_script_id and marks nothing seen (SYSTEM4@0x4fa, @0x7f4). Not saved. |

## story-flag

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x13b9` | scene_played_flags | high | investigation | Played scenes and the game's other event flags, by number: each scene's branch sets its cell as it starts (SC0000@0x144b G[0x13b9] for scene 0, @0x14a5 G[0x13ba] for 1). SCJUMP tests them in 2048 of the base rules' 4616 tests. Cell 7103 (G[0x2f78]) is the extra mode's: the extra-mode scenes set it (SC0710@0x145e, $1$SC0720, $3$SC0730, SN0718) and 535 base rules require it to be other than 1. Also read by ADDITEM, DOCK, GAMESTART, MAP, READY, RUSE, SENSEEVIL, SETDEED, SETDUEL, SETMOOR, SETREEF, SETREIN, SETRUIN, SHOP. Saved. |
| `0x1fbf53` | blockade_open_flags | high | investigation | By MOINIT sea area, 1 once its blockade is open: SETMOOR mode 0 sets it for each BLINIT blockade that passes (SETMOOR@0xc8..0xcf); an area with a sea_area_blockade_picture is shut while it is 0 (LANESEEK@0x118, MAP@0x1dc4, MAP@0x17384). Cleared for a new world (SETWORLD label_56b). Saved. |
| `0x313734` | force_rank_rule_flags | high | investigation | By force and EVINIT step k: bit 0 set once the step has added its 1 to force_ranks (EVINIT@0x0..0x71 is the first rule). Nothing clears it, so each step fires once. Saved. |

## string-table

| address | name | conf | source | usage |
|---|---|---|---|---|
| `GS 0x3f0` | adv_speaker_name | high | investigation | The name the page draws: CONFIG copies character_full_names[adv_speaker_id] into it in form 0 while speaker_full_name_option & 1 is set, else character_name_forms[adv_speaker_id][form], else ？？？？ (CONFIG@0x65d..0x6dc), and shows it in text box 2. The first string above the saved prefix. Not saved. |
| `GS 0x2cbb` | music_titles | high | investigation | MUINIT: the track's title (『desire hexagram』, 『exceed way』 ..). No script reads it by a base. Ends right before option_item_names. Not saved. |
| `GS 0x2d1f` | option_item_names | high | investigation | OPINIT1: the item's name (ウィンドウ表示, オートセーブの実行, 戦闘ＦＰＳ ..), keyed 100 x page + item (CONFIG1@0x2c5f, CONFIGCV@0xd1f). Not saved. |
| `GS 0x3cbf` | option_item_descriptions | high | investigation | OPINIT1: the item's two help lines, keyed 200 x page + 2 x item + line (CONFIG1@0x323e, @0x3260; CONFIGCV@0xf9a). Ends right before VIINIT's strings. Not saved. |
| `GS 0x5bff` | glossary_titles | high | investigation | VIINIT: the title: 13 requests of the 海洋侯 (海洋侯の依頼Ⅰ・アリツ …), then terms (二つの回廊の終わり, 三神戦争 …); the book lists an entry that has one (INFO@0xf5; INFOVO@0x942, @0xc6b). Not saved. |
| `GS 0x5fe7` | glossary_lines | high | investigation | VIINIT: the entry's six lines (INFOVO@0x1073). Not saved. |
| `GS 0x7757` | profile_names | high | investigation | CIINIT: the name (アリツ・グラナドス, ソーニャ, アニエス; INFO@0x1f7; INFOCH@0xc15, @0x13c1). Not saved. |
| `GS 0x7b3f` | profile_lines | high | investigation | CIINIT: the profile's seven lines, drawn at x 0xc8, 0x1b apart (INFOCH@0x162a). Not saved. |
| `GS 0x9697` | character_form_names | high | investigation | CFINIT: the name of form 1..7 (通常Ａ, 通常, 吸血鬼 …); column 0 unused; the table's leader; drawn at INFOCH@0x1876, ？？？？ while closed. Not saved. |
| `GS 0xe4b7` | tip_titles | high | investigation | TIINIT: the tip's title with its section (【全体】　ゲームの流れ, 【戦闘】　陣形, 【周回】　引継ぎ); INFOTU@0x942, @0xc6b, INFO@0x5b3. Not saved. |
| `GS 0xe89f` | tip_lines | high | investigation | TIINIT: the tip's six text lines (INFOTU@0xfac). Ends right before CNINIT's first string. Not saved. |
| `GS 0x1000f` | character_full_names | high | investigation | CNINIT: the full name (アリツ・グラナドス, 魔術師ソーニャ, 天使アニエス); the table's leader. The name plate shows it in name form 0 while option bit speaker_full_name_option & 1 is set (CONFIG@0x65d..0x686; HISTORY@0x1b51). Not saved. |
| `GS 0x103f7` | character_name_forms | high | investigation | CNINIT: the name forms 0..5, form 0 the short name, form 1 on 10 records (魔鎌, 危険種); the name plate shows [adv_speaker_id][adv_speaker_name_form], or ？？？？ outside 0..5 (CONFIG@0x6b1; HISTORY@0x1b7c). Not saved. |
| `GS 0x11b67` | voice_setting_labels | high | investigation | CVINIT: the name (ナレーション, 一般男性 …), the epithet shown before the character is heard (21 settings), and the voice actor, ？？？？ for the generic settings (CONFIG2@0x14f1, @0x189b; CONFIGCV@0xb42). Not saved. Columns: 0=name, 1=label_before_heard, 2=voice_actor. |
| `GS 0x1271f` | voice_setting_descriptions | high | investigation | CVINIT, settings 1..3 only: what the generic voice covers (male, female and sexless mob characters), drawn under the actor (CONFIG2@0x18af). Not saved. |
| `GS 0x12b07` | character_names | high | investigation | CHINIT: the short name (アリツ, ソーニャ, アニエス; 161 of the 197 ids); the table's leader. MAP reports a fleet's fall with its leader's name (MAP@0x26b42, @0x26bb1), MATTER draws it (MATTER@0x1ba4, @0x1f93). Not saved. |
| `GS 0x12eef` | class_names | high | investigation | CLINIT: the name (海賊アリツ, 海賊王アリツ, 海賊王の影); the table's leader (DRAWUNITINFO@0xac7, INFOCL@0xfe2; SHOWDIALOG, CLASSCHANGE, LEGEDIT, RESULT, SHOP). Not saved. |
| `GS 0x155ff` | skill_names | high | investigation | SKINIT: the skill's name, the table's leader (韋駄天の掛け声 1, 戦いの女神 2, 天の守護 3); DRAWUNITINFO@0xd37, INFOCL@0xe1e, INFOSK@0xc64. Not saved. |
| `GS 0x15663` | skill_level_descriptions | high | investigation | SKINIT: one line per level 1..5 (INFOSK@0xdaf, @0xf4c; INFOCL, CLASSCHANGE, BRIEF, SHOP, MAP, LEGEDIT, SHOWDETAIL). Not saved. |
| `GS 0x15857` | device_names | high | investigation | DVINIT: the ship device's name, the table's leader (操船技術 1, 異常耐性 2, 治療室 3); DOCK, INFODV, MAP, MATTER. Not saved. |
| `GS 0x158bb` | device_level_descriptions | high | investigation | DVINIT: one line per level 1..3 in columns 0..2 (18 has one); DOCK, INFODV, MAP and MATTER draw them. Not saved. |
| `GS 0x15aaf` | item_names | high | investigation | ITINIT: the item's name, the table's leader (フォルティスの環 1, コメーテースの環 2, テンプルムの環 3); INFOIT, ITEM, SHOP, DOCK, BRIEF, SHOWDIALOG, MAP, INFORS@0xe78. Not saved. |
| `GS 0x1627f` | item_descriptions | high | investigation | ITINIT: the description (INFOIT@0xed8, ITEM@0x10b0, SHOP@0x215f). Not saved. |
| `GS 0x16a4f` | personality_names | high | investigation | MNINIT: the name (好戦, 普通, 気弱 …; 99 激怒); the table's leader; the unit panel draws it (DRAWUNITINFO@0xcaf). Not saved. |
| `GS 0x16ab3` | deed_names | high | investigation | DDINIT, by deed (ids 1..11 in each of the six player_force branches): the name (アリツを主人公で開始した, ボルハを解放した, アルヴィドの鎌を手に入れた), drawn by DEED@0xaf2. Not saved. |
| `GS 0x16e9b` | map_event_titles | high | investigation | CAINIT: the title (『紅き月』, 『光珊瑚の森』); the table's leader; DRAWMESBOX draws it (DRAWMESBOX@0xd07). Not saved. |
| `GS 0x17283` | map_event_messages | high | investigation | CAINIT: three short message lines under the title (DRAWMESBOX@0xd58, @0xd9d). Not saved. |
| `GS 0x17e3b` | attack_type_names | high | investigation | AFINIT: the attack type's name, 1 近接, 2 間接, 3 魔術 (AFINIT@0x0..0x14). DRAWUNITINFO draws the unit's, CLINIT's G[0x445e6e + class] (DRAWUNITINFO@0xb4c..0xb58). Not saved. |
| `GS 0x17e45` | race_names | med | investigation | AFINIT: the race's name, 1..15, 人間 1 … 一般 15 (AFINIT@0x1e..0x64); the capacity is a guess up to INIT2's strings at GS[0x17e5a]. DRAWUNITINFO draws the class's race, CLINIT's G[0x44d39e + class] (DRAWUNITINFO@0xcd7..0xcde). Not saved. |
| `GS 0x17e6a` | world_map_name | high | investigation | WRINIT: the world's name (ルノーシュ地方, 渦の先, ナス島 …); MAP@0x16d56 asks 「…に移動しますか？」 with it after walking the WRINIT chain for another world. Not saved. |
| `GS 0x17e6b` | zone_names | high | investigation | ZOINIT: the zone's name (ロヘル海岸領１, ロヘルの街, 角笛の島 …); MAP@0x2044e and RUSE@0x173d show it. Not saved. |
| `GS 0x18253` | sea_area_names | high | investigation | MOINIT: the sea area's name (ノポラ螺旋湖１, 鯨潮川３, 絹の海航路１ …); MAP@0x205c3 and RUSE@0x1753 show it. Not saved. |
| `GS 0x1863b` | faction_names | high | investigation | FBINIT: a faction's name, by faction id 0..103 (100 records: その他, 水の谷海賊団, ダモン海賊団); the table's leader. Not saved. |
| `GS 0x18703` | ship_type_names | high | investigation | SBINIT: the name (ディベード・コンパニロ, シレナ・ファーシル, エスペランサ); the table's leader (MATTER, MAP@0x1fe46, RUSE@0x17d2). Not saved. |
| `GS 0x18767` | formation_names | high | investigation | FOINIT: the formation's name, the table's leader, 1..6 (基本陣形 1, 突撃陣形 2, 包囲陣形 3); formation 0 has none. Not saved. |
| `GS 0x18771` | magic_names | high | investigation | MAINIT: the magic's name, the table's leader (フォルティスの転移 1, 風変の帆走 2, 霞隠れの隠密 3); INFOMA, EXECMAGIC@0xb92, FIELD, MAGICEDIT, SHOWDIALOG, TACTICS. Not saved. |
| `GS 0x187d5` | magic_descriptions | high | investigation | MAINIT: the one-line description (INFOMA@0x10fb, EXECMAGIC@0xba2, FIELD, MAGICEDIT, TACTICS). Not saved. |
| `GS 0x18839` | battle_result_names | high | investigation | ESINIT: the result's name, the table's leader (軍団戦勝利 1, 甲板戦勝利 2, 砲撃戦勝利 3); RESULT@0x14df. Not saved. |
| `GS 0x1886b` | duel_names | high | investigation | DLINIT, by duel (ids 1..6): the name (魔術師と見張り, ルェアイを襲う, 魔術師の反乱). No reader was found. Not saved. |
| `GS 0x188cf` | object_kind_names | high | investigation | OBINIT: the object's name (魔力柱, 棘, 水溜り …); no script reads it. Not saved. |
| `GS 0x18cb7` | field_name | high | investigation | FIINIT: the field's name (十二宮, 紅狼の里, 彷徨いの廊墓). Not saved. |
| `GS 0x18cb8` | dock_investment_names | high | investigation | DCINIT, by investment of the ship kind in dock_ship_kind (cleared by SETDOCK@0x82..0x132): the name (鉱石2000投資, 鉱石4000投資, 敵専用成長), drawn by DOCK@0x2f58, @0x38d6. Not saved. |
| `GS 0x18d1c` | ruin_floor_names | high | investigation | DUINIT, by 100 x row + floor: the floor's name (廊墓入口, 廊墓内部, 廊墓最奥 …; BRIEF@0x653e, @0x656a). Not saved. |
| `GS 0x1b42c` | ruin_names | high | investigation | RUINIT: the ruin's name (彷徨いの廊墓, 汚染された谷, 紅狼の里 …); MAP@0x20956 shows it. Not saved. |
| `GS 0x1b814` | ruin_discovery_lines | med | investigation | RUINIT: the line shown when the ruin is found (カーリンの導きにより遺跡発見！ …; MAP@0x22caf). Not saved. |
| `GS 0x1bbfc` | ruse_names | high | investigation | RSINIT: the ruse's name, the table's leader (砲撃戦 1, 動静偵察 2, 巨大岩配置 3); INFORS@0xc4f, @0xe4d. Not saved. |
| `GS 0x1bc60` | ruse_description_lines | high | investigation | RSINIT: four description lines (INFORS@0xe5d.., RUSE@0x10ff..). Not saved. |
| `0x3ee` | — | med | auto-shape | string-table (written by SN0000) |
| `GS 0x4cd` | — | med | auto-shape | string-table (written by SC5100) |
| `GS 0x5aa` | — | med | auto-shape | string-table (written by DEBUGMAP) |
| `GS 0x2cbc` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cbd` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cbe` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cbf` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc0` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc1` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc2` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc3` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc4` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc5` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc6` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc7` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc8` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cc9` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cca` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2ccb` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2ccc` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2ccd` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cce` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2ccf` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd0` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd1` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd2` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd3` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd4` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd5` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd6` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd7` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd8` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cd9` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2cda` | — | med | auto-shape | string-table (written by MUINIT) |
| `GS 0x2d84` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2d85` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2d86` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2d87` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2d88` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2de8` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2de9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2dea` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2deb` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2e4c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2e4d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2e4e` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2e4f` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2e50` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb0` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb1` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb2` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb3` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb4` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb5` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2eb6` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x2f78` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2f79` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2f7a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2f7b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2fdc` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2fdd` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2fde` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2fdf` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x2fe0` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3040` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3041` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3042` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3043` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3044` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3045` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3046` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a4` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a5` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a6` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a7` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a8` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x30a9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3108` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3109` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x310a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x310b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x316c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x316d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x31d0` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x31d1` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3234` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3235` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x393c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x393d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x393e` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x393f` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d89` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8e` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d8f` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d90` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d91` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3d92` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e51` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e52` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e53` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e54` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e55` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e56` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e57` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3e58` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3f19` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3f1f` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3f20` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3f21` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3f22` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe1` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe2` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe3` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe4` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe5` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe6` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe7` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe8` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x3fe9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3fea` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3feb` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3fec` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3fed` | — | med | auto-shape | string-table (written by OPINIT1) |
| `0x3fee` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4171` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4173` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4174` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4175` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4176` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4177` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4178` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4239` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423e` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x423f` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4240` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4241` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4242` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4301` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4303` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4305` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4307` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4309` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x430a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x430b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x430c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x430d` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x430e` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43c9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43cb` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43cd` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43ce` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43cf` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43d0` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43d1` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43d2` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x43d3` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4491` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4493` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4495` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4497` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4559` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x455a` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x455b` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x455c` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4621` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4622` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4623` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x4624` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x46e9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x46ea` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x46eb` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x46ec` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x54f9` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x54fb` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x54fd` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x54ff` | — | med | auto-shape | string-table (written by OPINIT1) |
| `GS 0x5c00` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c01` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c02` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c03` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c04` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c05` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c06` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c07` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c08` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c09` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c0a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c0b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c0c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c1e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c1f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c20` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c21` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c22` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c23` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c24` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c25` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c26` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c27` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c28` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c29` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c2f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c30` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c31` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c32` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c33` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c34` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c35` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c36` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c37` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c38` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c39` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c3f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c40` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c41` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c42` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c43` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c44` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c45` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c46` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c47` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c48` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c49` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c4f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c50` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c51` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c52` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c53` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c54` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c55` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c56` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c57` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c58` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c59` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c5f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c60` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c61` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c62` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c63` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c64` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c65` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5c6a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5fed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5fee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5fef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ff9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ffa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ffb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ffc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ffd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5ffe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x5fff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6000` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6001` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6002` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6005` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6006` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6007` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x600b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x600c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x600d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x600e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x600f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6011` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6012` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6013` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6014` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6017` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6018` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6019` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x601a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x601b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x601d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x601e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x601f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6020` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6021` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6022` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6023` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6024` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6025` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6026` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6027` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6028` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6029` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x602a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x602b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x602c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x602d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x602f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6030` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6031` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6032` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6033` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6034` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6035` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6036` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6037` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6038` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6039` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60a9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60aa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ad` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ae` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60af` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60b9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ba` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60bb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60bc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60bd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60be` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60bf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60c9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ca` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60cb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60cc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60cd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ce` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60cf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60d9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60da` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60db` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60dc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60dd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60de` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60df` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60e9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ea` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60eb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ec` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60fc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60fd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60fe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x60ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6101` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6102` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6103` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6104` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6105` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6106` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6107` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6108` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6109` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x610a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x610b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x610d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x610e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x610f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6110` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6111` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6113` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6114` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6115` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6116` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6117` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6118` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6119` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x611f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6120` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6121` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6122` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6123` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6125` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6126` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6127` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6128` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6129` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x612f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6130` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6131` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6132` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6133` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6134` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6135` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6137` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6138` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6139` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x613a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x613b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x613d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x613e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x613f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6140` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6141` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6142` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6143` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6144` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6145` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6146` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6147` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6149` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x614f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6150` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6151` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6152` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6153` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6154` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6155` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6156` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6157` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6158` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6159` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x615f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6160` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6161` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6162` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6163` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6164` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6165` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6166` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6167` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6168` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6169` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x616f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6170` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6171` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6172` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6173` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6174` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6175` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6176` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6177` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6179` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x617a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x617b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x617c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x617d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x617f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6180` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6181` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6182` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6183` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6184` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6185` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6186` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6187` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6188` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6189` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x618b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x618c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x618d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x618e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x618f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6190` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6191` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6192` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6193` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6194` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6195` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6196` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6197` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6198` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6199` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x619a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x619b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x619d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x619e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x619f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61a9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61aa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ab` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ac` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ad` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ae` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61af` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61b9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ba` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61bb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61bc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61bd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61be` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61bf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61c9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ca` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61cb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61cc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61cd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ce` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61cf` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61d9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61da` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61db` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61dc` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61dd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61de` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61df` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61e9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ea` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61eb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ec` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ed` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ee` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ef` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f0` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f1` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f2` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f3` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f4` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f5` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f6` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f7` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f8` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61f9` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61fa` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61fb` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61fd` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61fe` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x61ff` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6200` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6201` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6203` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6204` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6205` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6206` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6207` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6208` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6209` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x620f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6210` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6211` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6212` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6213` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6215` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6216` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6217` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6218` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6219` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x621b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x621c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x621d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x621e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x621f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6221` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6222` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6223` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6224` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6225` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6226` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6227` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6228` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6229` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x622f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6230` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6231` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6232` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6233` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6234` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6235` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6236` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6237` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6238` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6239` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x623f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6240` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6241` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6242` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6243` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6244` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6245` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6246` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6247` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6248` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6249` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x624f` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6250` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x6269` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x626a` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x626b` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x626c` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x626d` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x626e` | — | med | auto-shape | string-table (written by VIINIT) |
| `GS 0x7758` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7759` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x775a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x775b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x775c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x775d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x775e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7762` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7763` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7764` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7765` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7766` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7767` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7768` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7769` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x776f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7770` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7771` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7775` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7776` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7777` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7789` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x778a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x778b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x778f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7790` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7791` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7793` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7794` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b46` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b47` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b48` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b49` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b4b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b4c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b4d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b4e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b4f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b50` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b51` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b53` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b54` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b55` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b56` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b57` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b59` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b5a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b5b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b5c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b5d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b5e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b60` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b61` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b62` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b63` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b64` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b65` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b67` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b68` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b69` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b6a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b6b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b6c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b6e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b6f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b70` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b71` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b72` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b73` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b74` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b75` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b8c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b8d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b8e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b90` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b91` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b92` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b93` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b94` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b95` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b96` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b97` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b98` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b9a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b9b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b9c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b9d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7b9f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ba9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7baa` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bac` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bad` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bae` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7baf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bb9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bbb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bbc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bbd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bbe` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bbf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bc9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bca` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bcb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bcc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bcd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bce` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bcf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bd9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bda` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bdb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bdc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bdd` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7be9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bea` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7beb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bee` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bef` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7bf9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c11` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c12` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c13` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c14` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c15` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c18` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c19` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c1a` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c1b` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c1c` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c1f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c20` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c21` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c22` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c23` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c24` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c9d` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c9e` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7c9f` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ca8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cab` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cac` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cad` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cae` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7caf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cb0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cc7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cc8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cc9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cca` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ccb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ccc` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cce` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ccf` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd0` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd1` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd2` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd7` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd8` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cd9` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ce3` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ce4` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ce5` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ce6` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cea` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ceb` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7cec` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x7ced` | — | med | auto-shape | string-table (written by CIINIT) |
| `GS 0x96ac` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ad` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ae` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96c0` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96c1` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96d4` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96d5` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96d6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96d7` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96e8` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96e9` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ea` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96eb` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ec` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ed` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ee` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96fc` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96fd` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96fe` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x96ff` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9700` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9701` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9710` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9711` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9712` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9713` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9724` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9725` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9726` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9727` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9774` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9788` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9789` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x979c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97b0` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97b1` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97b2` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97c4` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97c5` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97c6` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97d8` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97ec` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x97ed` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9800` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9801` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9802` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9814` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9815` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9816` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9817` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9828` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x983c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x983d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x983e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9850` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9851` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9864` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9878` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9879` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x988c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x988d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x988e` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x98a0` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x98f0` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9904` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9918` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9a80` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9a81` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9a94` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9a95` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9aa8` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9aa9` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9af8` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9af9` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b0c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b0d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b20` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b21` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b48` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b49` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b5c` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0x9b5d` | — | med | auto-shape | string-table (written by CFINIT) |
| `GS 0xe4b8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4b9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ba` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4bb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4bc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4bd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4be` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4bf` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4c9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ca` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4cb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4cc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4cd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ce` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4cf` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4d9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4da` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4db` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4dc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4dd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4de` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4df` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4e9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ea` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4eb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ec` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ed` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ee` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4ef` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe4f7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8a5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8a6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8a7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8a8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8a9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8aa` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ab` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ac` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ad` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ae` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8af` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8b9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ba` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8bb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8bc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8bd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8be` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8bf` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8c9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ca` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8cb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8cc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8cd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ce` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8cf` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8d8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8db` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8dc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8dd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8de` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8df` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8e8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ed` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ee` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ef` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8f9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8fa` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8fb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8fc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe8ff` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe900` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe901` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe902` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe903` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe905` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe906` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe907` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe908` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe909` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe90a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe90b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe90c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe90d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe911` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe912` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe914` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe915` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe917` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe918` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe919` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe91f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe920` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe921` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe922` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe923` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe924` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe925` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe926` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe927` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe928` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe929` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe92a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe92b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe92c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe92f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe930` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe932` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe935` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe936` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe93b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe93c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe941` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe942` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe943` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe947` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe948` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe949` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe94a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe94d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe94e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe94f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe950` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe951` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe953` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe954` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe955` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe957` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe958` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe959` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe95a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe95b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe95d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe95e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe95f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe960` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe962` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe965` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe966` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe967` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe968` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe96b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe96c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe96d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe96e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe96f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe971` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe972` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe973` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe974` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe975` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe976` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe977` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe978` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe979` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe97a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe97b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe97d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe97e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe97f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe983` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe984` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe985` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe986` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe987` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe988` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe989` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe98f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe990` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe991` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe995` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe996` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe997` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe998` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe99b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe99c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe99d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe99e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe99f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9a9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9aa` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ab` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ad` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ae` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9af` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9b9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ba` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9bb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9bc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9bd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9bf` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9c9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9cb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9cc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9d9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9da` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9db` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9dc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9dd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9de` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9df` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e3` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e4` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9e9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ea` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9eb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ec` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ef` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f0` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f1` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f2` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f5` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f6` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f7` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f8` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9f9` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9fa` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9fb` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9fc` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9fd` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9fe` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xe9ff` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea00` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea01` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea02` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea03` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea04` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea05` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea06` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea07` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea08` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea09` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea0a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea0d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea0e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea0f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea10` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea11` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea12` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea13` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea14` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea15` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea16` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea17` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea18` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea19` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1a` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1b` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1c` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1d` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1e` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea1f` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea20` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea21` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea22` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0xea23` | — | med | auto-shape | string-table (written by TIINIT) |
| `GS 0x10010` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10011` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10012` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10013` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10014` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10015` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10016` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10017` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1001f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10020` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10021` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10022` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10023` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10024` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10025` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10026` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10028` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10029` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1002d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1002e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1002f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10030` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10031` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10041` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10042` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10043` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10047` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10048` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1004b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1004c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10060` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10061` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10062` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10063` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10064` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10065` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10066` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10074` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10075` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10076` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10077` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10078` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10079` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1007f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10080` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10081` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10082` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10083` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10084` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10085` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10086` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10087` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10088` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10089` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1008a` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1008b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1008c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1008d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x103fd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10403` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10409` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10415` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1041b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10421` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10427` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10439` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1043f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10445` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1044b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10451` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10457` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10458` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1045d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10463` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10469` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1046f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10470` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10475` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10476` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1047b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1047c` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10481` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10482` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10487` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10488` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1048d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1048e` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10493` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10494` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104ab` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104b1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104b7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104bd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104be` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104c3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x104c4` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10523` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10529` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1052f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10547` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1054d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1055f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10565` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105dd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105e3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105e9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105ef` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105f5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x105fb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10601` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10655` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1065b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10661` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10667` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1066d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10673` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10679` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1067f` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10685` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1068b` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10691` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x10697` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x1069d` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106a3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106a9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106af` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106b5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106bb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106c1` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106c7` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106cd` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106d3` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106d9` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106df` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106e5` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x106eb` | — | med | auto-shape | string-table (written by CNINIT) |
| `GS 0x11b69` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b6a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b6c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b6d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b6f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b70` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b72` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b73` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b74` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b75` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b76` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b77` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b78` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b79` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7b` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7e` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b7f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b80` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b81` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b82` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b83` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b84` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b85` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b86` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b87` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b88` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b89` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8b` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8e` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b8f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b90` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b91` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b92` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b93` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b94` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b95` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b96` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b97` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b98` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b99` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9a` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9b` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9c` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9d` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9e` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11b9f` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba0` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba1` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba2` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba3` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba4` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba5` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba6` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba7` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba8` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11ba9` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11baa` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11bab` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11bac` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11bad` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x11bae` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x12720` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x12721` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x12722` | — | med | auto-shape | string-table (written by CVINIT) |
| `GS 0x12b08` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b09` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0e` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b0f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b12` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b13` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b14` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b15` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b16` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b17` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b18` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b19` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1e` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b1f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b20` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b21` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b22` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b23` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b24` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b25` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b26` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b27` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b28` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b29` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b3a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b81` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b82` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12b83` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12be3` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12be4` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12be7` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12be8` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12bed` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12bee` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12bef` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c06` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c07` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c08` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c09` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c38` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c39` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3e` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c3f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c40` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c43` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c44` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c45` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c47` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c48` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c51` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c52` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c53` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c54` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c5b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c5c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c5d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c5e` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c97` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c98` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c99` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c9a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c9b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12c9c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ca1` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ca2` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ca3` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ca4` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ca5` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cab` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cac` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cad` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cae` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cb5` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cb6` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cb7` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cbf` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cc0` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12cc1` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d0f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d10` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d11` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d12` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d19` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d1a` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d4b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d4c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d4d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d55` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d56` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12d57` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dc3` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dc4` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dc5` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dce` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dfa` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dfb` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dfc` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dfd` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12dff` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e00` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e01` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e1d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e1f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e20` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e21` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e24` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e27` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e31` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e32` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e33` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e34` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e35` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e59` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e5b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e5c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e8b` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e8c` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e8d` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e90` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e91` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e92` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e93` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e94` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e95` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e96` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e97` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e98` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12e9f` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12ea0` | — | med | auto-shape | string-table (written by CHINIT) |
| `GS 0x12efa` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12efb` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12efc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f04` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f05` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f06` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f07` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f08` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f09` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f0e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f0f` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f10` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f11` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f12` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f18` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f19` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f1a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f1b` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f1c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f22` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f23` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f24` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f2c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f2d` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f2e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f2f` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f30` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f36` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f37` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f38` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f39` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f68` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f72` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f86` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f87` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12f9a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fae` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12faf` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fb0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fb8` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fb9` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fc2` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fc3` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fc4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fc5` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fc6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fcc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fcd` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fce` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fd6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fd7` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fe0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fea` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12feb` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12ff4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12ff5` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12ff6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12ffe` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x12fff` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13000` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13001` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13002` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13003` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13008` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13012` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13013` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13014` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13015` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1301c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1301d` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13026` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13027` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13030` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x130e4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13788` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13792` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x137b0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x137ba` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x137ec` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x137f6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13800` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x138e6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x138f0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x138fa` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13904` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13ada` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13ae4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13aee` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13af8` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b02` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b0c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b16` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b20` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b2a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b48` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b52` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b5c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b70` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13b7a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13bd4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13bde` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13be8` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13bf2` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13c38` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13c42` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13c4c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13c56` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13e90` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13e9a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13ea4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13eae` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13eb8` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13ec2` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13ef4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13efe` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f08` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f12` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f1c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f3a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f58` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f62` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f6c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13f76` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13fbc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13fc6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x13fd0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14020` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1402a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14034` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14340` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1434a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14354` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1435e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x143a4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x143ae` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14598` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x145a2` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x145ac` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x145fc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14606` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14610` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14a48` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14a52` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14a5c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14ab6` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14c6e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14c78` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14c82` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14c8c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14ca0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14caa` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14cb4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14dcc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14de0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14dea` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14df4` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14e12` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14e30` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14e94` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14e9e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14ea8` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14eb2` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x14ebc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15024` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15038` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15042` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15218` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15222` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1522c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1524a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15254` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1525e` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15268` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15272` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1527c` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15286` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15290` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x1529a` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x152e0` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x152ea` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x155fc` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x155fd` | — | med | auto-shape | string-table (written by CLINIT) |
| `GS 0x15600` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15601` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15602` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15603` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15604` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15605` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15606` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15607` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15608` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15609` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1560f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15610` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15611` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15612` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15613` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15614` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15615` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15616` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15668` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15669` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1566f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15670` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15671` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15672` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15673` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15674` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15675` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15676` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15677` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15678` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15679` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1567f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15680` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15681` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15682` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15683` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15684` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15685` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15686` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15687` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15688` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15689` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1568f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15690` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15691` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15692` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15693` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15694` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15695` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15696` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15697` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15698` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15699` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569a` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569b` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569c` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569d` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569e` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x1569f` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156a9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156aa` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ab` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ac` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ad` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ae` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156af` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156b9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ba` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156bb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156bc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156bd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156be` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156bf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156c9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ca` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156cb` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156cc` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156cd` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156ce` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156cf` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d0` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d1` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d2` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d3` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d4` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d5` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d6` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d7` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d8` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156d9` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x156da` | — | med | auto-shape | string-table (written by SKINIT) |
| `GS 0x15858` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15859` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585a` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585b` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585c` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585d` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585e` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1585f` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15860` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15861` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15862` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15863` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15864` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15865` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15866` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15867` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15868` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15869` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c0` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c1` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c2` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c5` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c6` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158c7` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158ca` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158cb` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158cc` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158cf` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d0` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d1` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d4` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d5` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d6` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158d9` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158da` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158db` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158de` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158df` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e0` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e3` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e4` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e5` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e8` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158e9` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158ea` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158ed` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158ee` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158ef` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f2` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f3` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f4` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f7` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f8` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158f9` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158fc` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158fd` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x158fe` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15901` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15902` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15903` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15906` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15907` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15908` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1590b` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1590c` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x1590d` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15910` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15911` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15912` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15915` | — | med | auto-shape | string-table (written by DVINIT) |
| `GS 0x15ab0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab1` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab3` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab5` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab7` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ab8` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15aba` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15abc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15abe` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac5` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac7` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac8` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ac9` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15aca` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15acb` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15acc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15acd` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ace` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15acf` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ad0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ad1` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b12` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b14` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b16` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b18` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b1b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b1d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b1e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b21` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b24` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b26` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b29` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b2b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b2c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b2e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b2f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b32` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b35` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b38` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b3b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b3e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b41` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b44` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b47` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b49` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b4c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b4d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b4f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b50` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b51` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b54` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b55` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b59` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b5c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b5d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b61` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b62` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b63` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b67` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b68` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b6e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b6f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b70` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b71` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b79` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b7e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b83` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b88` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b8d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15b92` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c40` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c41` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c42` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c43` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c44` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c45` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c46` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c47` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c48` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c49` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c4a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c54` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c55` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c59` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c5a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c5e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c5f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c63` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c64` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c68` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c69` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c6d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15c6e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15e98` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15e9a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15e9c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ea2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ea3` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15ea4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15efc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15efe` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f00` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f06` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f07` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f60` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f62` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f64` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15f6f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15fc4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15fc6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15fc8` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15fce` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x15fcf` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16028` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1602a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1602c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16032` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16033` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16034` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1608c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1608e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16090` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16096` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16097` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x160f0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x160f2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x160f4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x160fa` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x160fb` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16280` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16281` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16282` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16283` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16284` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16285` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16286` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16287` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16288` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1628a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1628c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1628e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16290` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16292` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16294` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16295` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16296` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16297` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16298` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16299` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1629f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162a0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162a1` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162e2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162e4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162e6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162e8` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162eb` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162ed` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162ee` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162f1` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162f4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162f6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162f9` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162fb` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162fc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162fe` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x162ff` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16302` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16305` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16308` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1630b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1630e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16311` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16314` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16317` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16319` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1631c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1631d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1631f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16320` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16321` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16324` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16325` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16329` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1632c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1632d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16331` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16332` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16333` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16337` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16338` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1633e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1633f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16340` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16341` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16349` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1634e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16353` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16358` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1635d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16362` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16410` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16411` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16412` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16413` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16414` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16415` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16416` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16417` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16418` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16419` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1641a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16424` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16425` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16429` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1642a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1642e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1642f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16433` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16434` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16438` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16439` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1643d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1643e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16668` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1666a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1666c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16672` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16673` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16674` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x166cc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x166ce` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x166d0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x166d6` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x166d7` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16730` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16732` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16734` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673a` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673b` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673d` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1673f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16794` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16796` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16798` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1679e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1679f` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x167f8` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x167fa` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x167fc` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16802` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16803` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16804` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1685c` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x1685e` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16860` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16866` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16867` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x168c0` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x168c2` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x168c4` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x168ca` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x168cb` | — | med | auto-shape | string-table (written by ITINIT) |
| `GS 0x16a50` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a51` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a52` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a53` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a54` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a55` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a56` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a5c` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a5d` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a5e` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a5f` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a60` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16a61` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16ab2` | — | med | auto-shape | string-table (written by MNINIT) |
| `GS 0x16ab4` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16ab5` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16ab6` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16ab7` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16ab8` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16ab9` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16aba` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16abb` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16abc` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16abd` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16abe` | — | med | auto-shape | string-table (written by DDINIT) |
| `GS 0x16e9c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16e9d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16e9e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16e9f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea8` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ea9` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16eaa` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16eab` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16eac` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ead` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16eae` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16eaf` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ece` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ecf` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ed0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ed1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ed2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16ed3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f00` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f01` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f64` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f65` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f66` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f67` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f68` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f69` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f6a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f6b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f6c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f6d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16f6e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fc8` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fc9` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fca` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fcb` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fcc` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fcd` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fce` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fcf` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x16fd8` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1702c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1702d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1702e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1702f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17090` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x170f4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x170f5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x170f6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x170fe` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17158` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17159` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17286` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17287` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17289` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1728a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1728c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1728d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1728f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17290` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17292` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17293` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17295` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17296` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17298` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17299` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1729b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1729c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1729e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1729f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172a8` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172aa` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172ab` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172ad` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172ae` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172b9` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172ba` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172bc` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172bd` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172bf` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x172c0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1731c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1731d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1731f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17320` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17322` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17323` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17325` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17326` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17328` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17329` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1732b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1732c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x173b2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x173b3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x173b5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x173b6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174de` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174df` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e2` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e5` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174e8` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174ea` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174eb` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174ed` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174ee` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f0` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f1` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f3` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f4` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f6` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f7` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174f9` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174fa` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174fc` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x174fd` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1760a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1760b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1760d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1760e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17610` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17611` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17613` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17614` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17616` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17617` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17619` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1761a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1761c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1761d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1761f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17620` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17622` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17623` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17625` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17626` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17628` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17629` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1762b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1762c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1762e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1762f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17630` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17631` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17632` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17633` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17634` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17635` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17637` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17638` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1763a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1763b` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17736` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17737` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17739` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1773a` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1773c` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1773d` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1773f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17740` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17862` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17863` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1798e` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x1798f` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17991` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17992` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17993` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17994` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17995` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x179ac` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x179ad` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17aba` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17abb` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17abc` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17abd` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17abe` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17abf` | — | med | auto-shape | string-table (written by CAINIT) |
| `GS 0x17e3c` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e3d` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e3e` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e46` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e47` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e48` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e49` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4a` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4b` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4c` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4d` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4e` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e4f` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e50` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e51` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e52` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e53` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e54` | — | med | auto-shape | string-table (written by AFINIT) |
| `GS 0x17e5a` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e5b` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e5c` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e5d` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e5e` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e5f` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e60` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e61` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e62` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e63` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e65` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e66` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e67` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e68` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e69` | — | med | auto-shape | string-table (written by INIT2) |
| `GS 0x17e6c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e6d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e6e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e6f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e70` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e71` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e72` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e73` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e74` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e75` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e76` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e77` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e78` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e79` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e7f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e80` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e81` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e82` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e83` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e84` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e85` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e86` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e87` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e88` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e89` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e8f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e90` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e91` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e92` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e93` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e94` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e95` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e96` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e97` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e98` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e99` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17e9f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ea9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eaa` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eab` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eac` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ead` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eae` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eaf` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eb9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eba` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ebb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ebc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ebd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ebe` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ebf` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ec9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eca` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ecb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ecc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ecd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ece` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ecf` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed7` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ed9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eda` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17edb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17edc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17edd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ede` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17edf` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ee9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eeb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eec` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eed` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eee` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef0` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef1` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef2` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef3` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef4` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef5` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef6` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef8` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17ef9` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17efa` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17efb` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17efc` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17efd` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17efe` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17eff` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f00` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f01` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f02` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f03` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f04` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f05` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f06` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f07` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f08` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f0f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f10` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f11` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f12` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f14` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f15` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f16` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f18` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f19` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f1f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f20` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f21` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f22` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f23` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f24` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f25` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f26` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f27` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f28` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f29` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2a` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2d` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f2f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f30` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f31` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f32` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f33` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f34` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f35` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f36` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f37` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f38` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f39` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f3b` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f3c` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f3e` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f3f` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f40` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f41` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f42` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f43` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f44` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x17f45` | — | med | auto-shape | string-table (written by ZOINIT) |
| `GS 0x18254` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18255` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18256` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18257` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18258` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18259` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825e` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1825f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18260` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18261` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18262` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18263` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18264` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18265` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18266` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18267` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18268` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18269` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826e` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1826f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18270` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18271` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18272` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18273` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18274` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18275` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18276` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18277` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18278` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18279` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827e` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1827f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18280` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18281` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18282` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18283` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18284` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18285` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18286` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18287` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18288` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18289` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828e` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1828f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18290` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18291` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18292` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18293` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18294` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18295` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18296` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18297` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18298` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18299` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1829a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1829b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1829c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1829f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a0` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a2` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a4` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a5` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a6` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a8` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182a9` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182aa` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ab` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ac` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ad` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ae` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182af` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182b2` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182b3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182b4` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182b7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182b8` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182bc` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182bd` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182be` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c2` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c4` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c5` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c6` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182c9` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ca` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182cc` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182cd` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ce` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182cf` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d2` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d5` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d6` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d8` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182d9` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182da` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182db` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182dd` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182de` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182df` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e0` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e4` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e8` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182e9` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ea` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ed` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f2` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f3` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f4` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f5` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f7` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182f8` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182fb` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182fc` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182fd` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x182ff` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18300` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18301` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18302` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18303` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18305` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18306` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18307` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18308` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18309` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830e` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1830f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18310` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18311` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18312` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18313` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18314` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18315` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18316` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18317` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18318` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18319` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1831a` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1831b` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1831c` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1831d` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1831f` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18320` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18322` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18323` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18324` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18327` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18328` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x18329` | — | med | auto-shape | string-table (written by MOINIT) |
| `GS 0x1863c` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1863d` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1863e` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1863f` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18640` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18641` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18642` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18643` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18644` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18645` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18646` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18647` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18648` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18649` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864a` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864b` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864c` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864d` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864e` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1864f` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18650` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18651` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18652` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18653` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18655` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18656` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18657` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18658` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18659` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865a` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865b` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865c` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865d` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865e` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1865f` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18660` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18661` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18662` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18663` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18664` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18665` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18666` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18667` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18668` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1866a` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18678` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18679` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867a` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867b` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867c` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867d` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867e` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1867f` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18680` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18681` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18682` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1868c` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1868d` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1868e` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x1868f` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18690` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18691` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18692` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18693` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18694` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18695` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18696` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x186a0` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x186a1` | — | med | auto-shape | string-table (written by FBINIT) |
| `GS 0x18704` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18705` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18706` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18707` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18708` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18709` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870a` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870b` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870c` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870d` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870e` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1870f` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18710` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18711` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18712` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18713` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18714` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18715` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18716` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18717` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18718` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18719` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871a` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871b` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871c` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871d` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871e` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1871f` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18720` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18721` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18722` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18723` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18724` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18725` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18726` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18727` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18728` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18729` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1872a` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1872c` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1872d` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1872e` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1872f` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18730` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18731` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18732` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18733` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18734` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1873b` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1873c` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1873d` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18740` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18741` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18742` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18743` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18744` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18745` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18746` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18747` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18748` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18749` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x1874a` | — | med | auto-shape | string-table (written by SBINIT) |
| `GS 0x18768` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x18769` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x1876a` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x1876b` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x1876c` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x1876d` | — | med | auto-shape | string-table (written by FOINIT) |
| `GS 0x18772` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18773` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18774` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18775` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18776` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18777` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18778` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18779` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877a` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877b` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877c` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877d` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877e` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1877f` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18780` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18781` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18782` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18783` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18784` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18785` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18786` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18787` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18788` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18789` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1878a` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1878b` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187a4` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187a5` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187a6` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187a9` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187aa` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ab` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ac` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ad` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ae` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187af` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b0` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b1` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b2` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b3` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b4` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b5` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b6` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b7` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b8` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187b9` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ba` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187bb` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187bc` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187bd` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187bf` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187c0` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d3` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d4` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d6` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d7` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d8` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187d9` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187da` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187db` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187dc` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187dd` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187de` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187df` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e0` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e1` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e2` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e3` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e4` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e5` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e6` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e7` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e8` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187e9` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ea` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187eb` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ec` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ed` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ee` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x187ef` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18808` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18809` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1880a` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1880d` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1880e` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1880f` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18810` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18811` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18812` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18813` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18814` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18815` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18816` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18817` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18818` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18819` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881a` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881b` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881c` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881d` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881e` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1881f` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18820` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18821` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18823` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x18824` | — | med | auto-shape | string-table (written by MAINIT) |
| `GS 0x1883a` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1883b` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1883c` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1883d` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1883e` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1883f` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18840` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18841` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18842` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18843` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18844` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18845` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18846` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18847` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18848` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x18849` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1884a` | — | med | auto-shape | string-table (written by ESINIT) |
| `GS 0x1886c` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x1886d` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x1886e` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x1886f` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x18870` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x18871` | — | med | auto-shape | string-table (written by DLINIT) |
| `GS 0x188d0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188d9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188da` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188db` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188dc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188dd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188de` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188df` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188e9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ea` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188eb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ec` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ed` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ee` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ef` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f0` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f1` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f2` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f3` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f4` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f5` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f6` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f7` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f8` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188f9` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188fb` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188fc` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188fd` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188fe` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x188ff` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18900` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18901` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18902` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18903` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18904` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18905` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18906` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18907` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18908` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18909` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1890f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18910` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18911` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18912` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18913` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18914` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18915` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18916` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18917` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18918` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18919` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1891a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1891b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1891c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1891d` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18920` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18921` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18922` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18923` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18924` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18925` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1892a` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1892b` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18934` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18935` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18936` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1893e` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1893f` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18940` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18941` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18942` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18943` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18944` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18945` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18948` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18949` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18952` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18953` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18954` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18955` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x1895c` | — | med | auto-shape | string-table (written by OBINIT) |
| `GS 0x18cb9` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cba` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cbb` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cbc` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cbd` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cbe` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cbf` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc0` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc1` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc2` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc3` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc4` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc5` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc6` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc7` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc8` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cc9` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cca` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ccb` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ccc` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ccd` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cce` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ccf` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd0` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd1` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd2` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd3` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd4` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd5` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd6` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd7` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd8` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cd9` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cda` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cdb` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cdc` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cdd` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cde` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cdf` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce0` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce1` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce2` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce3` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce4` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce5` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce6` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce7` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce8` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ce9` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cea` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ceb` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cec` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18ced` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cee` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cef` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf0` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf1` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf2` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf3` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf4` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf5` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf6` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf7` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf8` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cf9` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cfa` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cfb` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cfc` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cfd` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cfe` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18cff` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d00` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d01` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d02` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d03` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d04` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d05` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d06` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d07` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d08` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d09` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0a` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0b` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0c` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0d` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0e` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d0f` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d10` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d11` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d12` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d13` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d14` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d15` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d16` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d17` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d18` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d19` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d1a` | — | med | auto-shape | string-table (written by DCINIT) |
| `GS 0x18d80` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18d81` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18d82` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18de4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18de5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18de6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18de7` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18e48` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18eac` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18ead` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18eae` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18eaf` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18eb0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f10` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f11` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f12` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f13` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f14` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f15` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f74` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f75` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18f76` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18fd8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18fd9` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18fda` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x18fdb` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1903c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1903d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1903e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1903f` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19040` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19041` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19042` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a3` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x190a6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19104` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19105` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19106` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19107` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19108` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19109` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1910a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1910b` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1910c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1910d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19168` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19169` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916b` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1916f` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19170` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19171` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x191cc` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x191cd` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x191ce` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x191cf` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x191d0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19230` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19231` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19232` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19233` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19294` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19295` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19296` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19297` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19298` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19299` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1929a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x192f8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x192f9` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x192fa` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x192fb` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x192fc` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1935c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1935d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1935e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1935f` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19360` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x193c0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x193c1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x193c2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19424` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19425` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19426` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19488` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19489` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1948a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x194ec` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x194ed` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x194ee` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19550` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19551` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19552` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x195b4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x195b5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x195b6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19618` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19619` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1961a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1961b` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1961c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1961d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1961e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1967c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1967d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1967e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1967f` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19680` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19681` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19682` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e3` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x196e6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19744` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19745` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19746` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19747` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19748` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19749` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1974a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197a8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197a9` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197aa` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197ab` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197ac` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197ad` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x197ae` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1980c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1980d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1980e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1980f` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19810` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19811` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19812` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19870` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19871` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19872` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19873` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19874` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19875` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19876` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x198d4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x198d5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x198d6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19938` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19939` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1993a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1999c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1999d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1999e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a00` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a01` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a02` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a64` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a65` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19a66` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19ac8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19ac9` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19aca` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19cbc` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d20` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d21` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d22` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d84` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d85` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19d86` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19de8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19de9` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19dea` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19e4c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19e4d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19e4e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19eb0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19eb1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19eb2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f14` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f15` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f16` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f78` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f79` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19f7a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19fdc` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19fdd` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x19fde` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a040` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a041` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a042` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a0a4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a0a5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a0a6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a108` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a109` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a10a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a16c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a16d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a16e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a1d0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a1d1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a1d2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a234` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a235` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a236` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a4f0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a554` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a5b8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a61c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a680` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a6e4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a748` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a7ac` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a810` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a874` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a8d8` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1a93c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1acc0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1acc1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1acc2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad24` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad25` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad26` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad88` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad89` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ad8a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1adec` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1aded` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1adee` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ae50` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ae51` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1ae52` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1aeb4` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1aeb5` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1aeb6` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af18` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af19` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af1a` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af7c` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af7d` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1af7e` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1afe0` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1afe1` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1afe2` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b044` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b045` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b046` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b364` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b365` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b366` | — | med | auto-shape | string-table (written by DUINIT) |
| `GS 0x1b42d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b42e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b42f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b430` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b431` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b432` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b433` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b434` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b435` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b436` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b437` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b438` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b439` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b43f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b440` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b441` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b442` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b443` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b444` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b445` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b446` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b447` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b448` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b449` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b44f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b450` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b451` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b452` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b453` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b454` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b459` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b45a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b45b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b45c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b45d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b45f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b460` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b461` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b462` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b463` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b464` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b465` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b466` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b467` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b468` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b469` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b46f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b470` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b471` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b472` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b473` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b474` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b475` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b476` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b477` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b478` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b479` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b47f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b480` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b481` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b482` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b483` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b484` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b815` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b816` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b817` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b818` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b819` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b81f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b820` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b821` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b822` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b823` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b824` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b825` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b826` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b827` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b828` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b829` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b82a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b82b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b82d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b82e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b82f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b830` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b831` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b832` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b833` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b834` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b835` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b836` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b841` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b842` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b843` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b844` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b845` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b848` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b849` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b84a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b84b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b850` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b85c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b85d` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b85e` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b85f` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b860` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b861` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b862` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b863` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b864` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b865` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b866` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b867` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b868` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b869` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b86a` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b86b` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1b86c` | — | med | auto-shape | string-table (written by RUINIT) |
| `GS 0x1bbfd` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bbfe` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bbff` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc00` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc01` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc02` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc03` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc04` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc05` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc06` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc07` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc11` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc12` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc16` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc17` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc1b` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc1c` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc20` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc21` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc25` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc26` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc2a` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc2b` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc64` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc65` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc66` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc67` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc68` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc6c` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc6d` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc6e` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc70` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc71` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc72` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc74` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc78` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc7c` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc80` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc84` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc88` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc89` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc8a` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc8c` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc8d` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bc8f` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcb4` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcb8` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcc8` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcc9` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bccc` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bccd` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcdc` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bce0` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bce1` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bce3` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf0` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf1` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf2` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf4` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf5` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bcf7` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd04` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd05` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd07` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd08` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd09` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd0a` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd0b` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd18` | — | med | auto-shape | string-table (written by RSINIT) |
| `GS 0x1bd1c` | — | med | auto-shape | string-table (written by RSINIT) |

## ui-toggle

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x5` | options_stored | high | investigation | 1 once the options have been stored in the shared profile: SYSTEM4 loads it (SYSTEM4@0x184) and runs LOADCONFIG and LOADCHARM when it is set, else INITCONFIG and INITCHARM, then sets it and stores it (SYSTEM4@0x18e..0x1a2). Saved, and kept in the shared profile. |
| `GS 0x3ea` | message_font_name | high | investigation | Option page 8 item 4, ＡＤＶメッセージ: the message font (SYSTEM4@0x262, CONFIG1@0x24a2, @0x2514). INITCONFIG2 sets メイリオ; CHECKCONFIG puts a default back when it is not installed. Saved, and kept in the shared profile. |
| `GS 0x3eb` | ruby_font_name | med | investigation | Option page 8 item 3, ＡＤＶルビ: op 0x2fe's font, set before the ruby size (SYSTEM4@0x268; CONFIG1@0x248c, @0x24f6). INITCONFIG2 sets ＭＳ ゴシック. Saved, and kept in the shared profile. |
| `GS 0x3ec` | parameter_font_name | med | investigation | Option page 8 item 1, パラメータ: the parameter panels' font (CONFIG1@0x2460, @0x24c4). INITCONFIG2 sets ＭＳ ゴシック. Saved, and kept in the shared profile. |
| `GS 0x3ed` | description_font_name | med | investigation | Option page 8 item 2, 説明文: the descriptions' font (CONFIG1@0x2476, @0x24dd). INITCONFIG2 sets メイリオ. Saved, and kept in the shared profile. |
| `0x139b` | system_effects_off | med | investigation | Option page 3 item 1, システムエフェクト (ON while 0; CONFIG1@0x1851, @0x1c66). 88 reads in 26 scripts. INITCONFIG1 sets 0. Saved, and kept in the shared profile. |
| `0x3b2f` | voice_mute_switches | high | investigation | A mute switch per voice setting, cleared at once and stored (INITCONFIG4@0x0, @0x29); 1 mutes the setting's voice (SC2100@0x18d9). LOADCONFIG loads them (LOADCONFIG@0x68); INITREGSOUND reads the cell of the speaker's setting G[0x42b0ba] (INITREGSOUND@0xee). Saved, and kept in the shared profile. |
| `0x4fba` | scene_over_map | high | investigation | 1 while the queued scenes play over the sea map: MAP sets it from the first queued scene's scene_on_map_flags cell (MAP@0x2c9c6, @0x2c9ce) and clears it (MAP@0x12d4), TITLE clears it (TITLE@0x6f6). The pass then erases only 0x31128..0x493e0 (SYSTEM4@0x554..0x562); on a load INIT2 redraws the map (INIT2@0x311..0x31e). Saved. |
| `0xa9b3` | confirm_save_load | high | investigation | Option page 4 items 1 and 2 (CONFIG1@0x189d, @0x18b5): bit 0 asks セーブしますか？ (SAVE@0xe27), bit 1 ロードしますか？ (SAVE@0xd35); above 0, 削除しますか？ (SAVE@0x12a0, @0x1635). INITCONFIG1 sets 3. Saved, and kept in the shared profile. |
| `0xa9b4` | confirm_commands | high | investigation | Option page 4 items 3 to 7, bits 0 to 4: the confirmations タイトルへ戻る, ゲームを終了, その他資源消費, 部隊解雇, 部隊雇用 (CONFIG1@0x18cd..0x192d). 440 reads in 209 scripts. INITCONFIG1 sets 31. Saved, and kept in the shared profile. |
| `0xa9b5` | choice_cursor_follow | high | investigation | Option page 1 item 3, 選択肢カーソル自動追尾 (bit 0; CONFIG1@0x17a8, @0x1b87): while bit 0 is set a choice menu puts the cursor on its first row (BUNKI@0x26c, SBUNKI@0x229). INITCONFIG1 sets 1. Saved, and kept in the shared profile. |
| `0xa9b6` | autosave_off | high | investigation | Option page 1 item 2, オートセーブの実行 (ON while 0; CONFIG1@0x1790, @0x1b65): MAP autosaves at a turn's start (オートセーブ実行, MAP@0xe56) only while it is 0 (MAP@0xe41, @0xd558). INITCONFIG1 sets 0. Saved, and kept in the shared profile, which a load reloads it from. |
| `0xa9ba` | tutorial_repeat_off | high | investigation | Option page 1 item 5, 本編チュートリアル再表示 (ON while 0; CONFIG1@0x17d8, @0x1bc3): while 1, and STINIT's G[0x42a3d5 + G[0x9df0]] is set, TUTORIAL loads the tutorial's tutorial_shown_flags cell from the shared profile first, so a tutorial shown in any game is skipped (TUTORIAL@0x0..0x40). INITCONFIG1 sets 1. Saved, and kept in the shared profile. |
| `0xa9bb` | male_voice_off | med | investigation | Option page 11 item 2, Ｈシーン時の男性ボイス (ON while 0; CONFIG1@0x1a9a): bit 0 is tested by INITREGSOUND@0x111; 9840 reads, in the scenes' voice lines. INITCONFIG3 sets 0. Saved, and kept in the shared profile. |
| `0xa9bc` | save_comment_kept | med | investigation | Option page 1 item 4, 上書きセーブ時のコメント削除 (ON while 0; CONFIG1@0x17c0, @0x1ba8): while 0 an overwrite clears and stores the slot's caption GS[0x0 + slot] (SAVE@0x1198); SAVE@0xee5 tests it for 1. INITCONFIG1 sets 0. Saved, and kept in the shared profile. |
| `0xa9bd` | effects_off_bits | high | investigation | Option page 3 items 2 to 5, bit item - 2 set turns off マップエフェクト, マップアニメ, 戦闘エフェクト, 戦闘アニメ (CONFIG1@0x1870, @0x1c8f). Read by MAP, FIELD, DOCK, DRAWEFFECT, DRAWMESBOX, EXECMAGIC, EXECSLUG and LEGEDIT. INITCONFIG1 sets 0. Saved, and kept in the shared profile. |
| `0xa9be` | battle_switches | med | investigation | Option page 2 items 1 to 3, bits 0 to 2: 壁ライン表示, 戦闘魔法選択解除, 戦闘早送り解除 (CONFIG1@0x1813, @0x1c08); FIELD tests the bits (FIELD@0x82cf, @0x3855, @0x54db). INITCONFIG1 sets 1. Saved, and kept in the shared profile. |
| `0xa9bf` | battle_fps | high | investigation | Option page 2 item 4, 戦闘ＦＰＳ: 30 or 60 (CONFIG1@0x182b, @0x1c37, @0x1c3f). FIELD divides 1000 by it (FIELD@0x11cf) and puts 30 back when it is not above 0 (FIELD@0x28..0x36). INITCONFIG1 sets 30. Saved, and kept in the shared profile. |
| `0xa9c0` | background_voice_off | high | investigation | Option page 12 item 2, the CG part's background loop voice (ON while 0; CONFIG1@0x1ad8; INITREGSOUND@0x58). INITCONFIG3 sets 0. Saved, and kept in the shared profile. |
| `0xa9c1` | background_sound_off | high | investigation | Option page 12 item 1, the CG part's background loop sound (ON while 0; CONFIG1@0x1ac0, @0x2082): while it is set channel 9 is released instead of looping the page's sound G[0x4fb9] (INITREGSOUND@0x34). INITCONFIG3 sets 0. Saved, and kept in the shared profile. |
| `0xa9c2` | message_window_colour | high | investigation | Option page 9 items 3 to 5, 色変更 Ｒ, Ｇ, Ｂ: the message window's colour 0xRRGGBB, split and joined by CONFIG1 (CONFIG1@0x223b..0x2283); gfx-draw-color paints the window with it (SYSTEM4@0xa1f, @0xb33). 868 reads. INITCONFIG2 sets 0. Saved, and kept in the shared profile. |
| `0xa9c3` | voice_continues_past_page | high | investigation | Option page 11 item 1, 文章切替時の音声継続 (CONFIG1@0x1a84, @0x2040): while it is 0 a page's end stops voices 0 and 1 (SYSTEM4@0xba9..0xbcb); TUMES reads it 178 times. INITCONFIG3 sets 1. Saved, and kept in the shared profile. |
| `0xa9c4` | speaker_colour_bits | high | investigation | Option page 8 items 6 and 7 (CONFIG1@0x19f5, @0x1a0d): bit 0 puts the speaker's voice_name_colors cell (by G[0x42b0ba]) into the text's effect colour, bit 1 into the text colour (CHECKCONFIG@0x83..0xd5). INITCONFIG2 sets 2. Saved, and kept in the shared profile. |
| `0xa9c5` | text_edge_on | high | investigation | Option page 8 item 5, ＡＤＶ文字効果／縁表示 (CONFIG1@0x19df, @0x1ea6): set gives the text render mode 3 and offset 1, clear mode 1, offset 0 and the effect colour equal to the text colour (CHECKCONFIG label_79). INITCONFIG2 sets 1. Saved, and kept in the shared profile. |
| `0xa9c6` | message_window_alpha | high | investigation | Option page 9 item 1, 透明度【通常】: copied into the window's alpha G[0x34f18f] before a page (SYSTEM4@0xbda; CONFIG1@0x220f, @0x2373). INITCONFIG2 sets 0xc0. Saved, and kept in the shared profile. |
| `0xa9c7` | message_window_alpha_cg | high | investigation | Option page 9 item 2, 透明度【ＣＧ表示時】: the window's alpha in a scene while a CG is on screen (SYSTEM4@0xbed..0xc0c; CONFIG1@0x2225). INITCONFIG2 sets 0xa0. Saved, and kept in the shared profile. |
| `0xa9c8` | novel_background_alpha | high | investigation | Option page 9 item 6, 透明度【ノベルモード時】: the window's alpha in mode 4, NOVEL (SYSTEM4@0xc14..0xc22; CONFIG1@0x22a0). INITCONFIG2 sets 0x80. Saved, and kept in the shared profile. |
| `0xa9c9` | speaker_full_name_option | med | investigation | Option page 6 item 2, フルネーム表記 (bit 0; CONFIG1@0x1953, @0x1df2). Its readers are not traced. INITCONFIG2 sets 0. Saved, and kept in the shared profile. |
| `0xa9ca` | voice_volumes | med | investigation | One voice volume per CVINIT voice setting, option page 31 item 4 ボイス音量 (CONFIGCV): INITCONFIG4 sets 10000 and stores each, LOADCONFIG loads them (LOADCONFIG@0x72); INITREGSOUND hands the speaker's to op 0x2ff (INITREGSOUND@0x142). CONFIG2@0xeeb and the scenes (SC2100@0x1951) pass it to op 0x2ff before a voice plays, and CONFIGCV@0x5cb resets it to 10000 with the colour. Saved, and kept in the shared profile. |
| `0xadb2` | voice_name_colors | high | investigation | One text colour per CVINIT voice setting, option page 31 items 1 to 3 (CONFIGCV): CVINIT's G[0x42acd1 + i], or -1 where that is 0, each stored (INITCONFIG4@0x0..0x7c); INIT2 fills a -1 again once CVINIT has a colour and stores it (INIT2@0x2a2..0x306); CHECKCONFIG reads the speaker's (CHECKCONFIG@0x83..0xd5). CONFIG sets the text colour from it under option bit G[0xa9c4] & 2. Saved, and kept in the shared profile. |
| `0x34f11b` | extras_room_active | high | investigation | ROOM sets 1 (ROOM@0x0): while set the pass marks nothing seen (SYSTEM4@0x817). Not saved. |
| `0x34f18b` | message_text_render_mode | med | investigation | The message text's render mode CHECKCONFIG picks from text_edge_on, 3 or 1 (CHECKCONFIG label_79); SYSTEM4 sets it (SYSTEM4@0x271, @0x6b7). Not saved. |
| `0x34f18c` | message_text_effect_offset | med | investigation | The message text effect's offset CHECKCONFIG picks from text_edge_on, 1 or 0 (CHECKCONFIG label_79; SYSTEM4@0x274). Not saved. |
| `0x34f18d` | message_text_colour | med | investigation | The message text colour: CHECKCONFIG sets it, the scene pass sets 0xffffff before a scene (SYSTEM4@0x687), SYSTEM4 applies it (set-text-color, SYSTEM4@0x24e, @0x694). Not saved. |
| `0x34f18e` | message_text_effect_colour | med | investigation | The message text's effect colour: CHECKCONFIG sets it, the scene pass sets 0 before a scene (SYSTEM4@0x68c), SYSTEM4 applies it (set-text-effect-color, SYSTEM4@0x251, @0x697). Not saved. |
| `0x34f18f` | message_window_alpha_current | high | investigation | The message window's alpha for the page: message_window_alpha, message_window_alpha_cg in a scene with a CG on screen, or novel_background_alpha in NOVEL (SYSTEM4@0xbda..0xc22); drawn with message_window_colour (SYSTEM4@0xa1f). Not saved. |
| `0x34f195` | scjump_queue_reset | high | investigation | SETADVFLAG sets 0x7fffffff before a walk (SETADVFLAG@0x0..0x42); the first SCJUMP rule that holds sees it above 0, clears the queue and scjump_group_taken and sets it to 0; a rule queues only while it is not below 0 (SCJUMP@0x81..0x126). Not saved. |
| `0x42b0b9` | voice_muted | high | investigation | 1 when voice_mute_switches[setting] is 1, or when adv_sp_scene_flag is 1, the sex is 1 and option bit G[0xa9bb] & 1 is set (SC2100@0x18d9..0x1911); the page then mutes the next voice and clears adv_voice_clip. Not saved. |
| `0x605ba1` | tutorial_page_marks | high | investigation | TUMES's answer to TUTORIAL: bit 0 a page was drawn, which stops the chain walk (TUTORIAL@0x3eb..0x42e; TUMES sets it on all 178 pages), bit 1 the tutorial's last page, which stops paging forward (TUTORIAL@0x387, @0x43b; 45 pages). TUTORIAL clears it before each walk (TUTORIAL@0x3e6). Not saved. |
| `0x7d1b23` | debug_field_active | high | investigation | Set by DEBUGFIELD and DEBUGFIELD2 (@0x0); while set the pass marks nothing seen (SYSTEM4@0x809). Not saved. |
| `0x7d1b24` | debug_map_active | high | investigation | Set by DEBUGMAP (@0x0); while set DEAL and MAP skip the SCJUMP walk (DEAL@0x1b) and the pass marks nothing seen (SYSTEM4@0x7fb). Not saved. |

## unknown

| address | name | conf | source | usage |
|---|---|---|---|---|
| `0x13b0` | charm_settings | low | investigation | Nine cells INITCHARM sets to 1, 2, 5, 4, 7, 10, 13, 16, 0 and stores, LOADCHARM loads; CHARMEDIT changes them and calls INITCHARM to reset; SETCHARM (SYSTEM4@0x5eb, before each scene) and DRAWCHARM read them, 4503 reads. Not decoded. Saved, and kept in the shared profile. |
| `0x4fbb` | adv_sp_scene_flag | low | investigation | 1 inside the 46 SP scripts that set it and clear it again; with it, option bit G[0xa9bb] & 1 mutes a male speaker (SC2100@0x18e7..0x1911); history metadata 0xa (@0x18d4). What the SP scenes are is the boot-scenes group's. Saved, below the prefix. |
| `0x782b13` | faction_start_units | low | investigation | FBINIT: never written by any layer. SETFORCE@0x16e would hand a nonzero column to ADDUN; the name is a guess. Not saved. |
| `0x3f35` | — | med | auto-shape | record-table[stride 3] |
| `0x3ffe` | — | med | auto-shape | record-table[stride 100] |
| `0x47ce` | — | med | auto-shape | record-table[stride 100] |
| `0x9df1` | — | med | auto-shape | record-table[stride 100] |
| `0x107fe` | — | med | auto-shape | current-entity-index? |
| `0x10800` | — | low | auto-shape | index/counter? |
| `0x1080b` | — | med | auto-shape | record-table[stride 1000] |
| `0x104a4b` | — | med | auto-shape | record-table[stride 1000] |
| `0x1f945b` | — | med | auto-shape | record-table[stride 3] |
| `0x1fa013` | — | med | auto-shape | record-table[stride 3] |
| `0x1feefb` | — | low | auto-shape | index/counter? |
| `0x1ff474` | — | med | auto-shape | record-table[stride 10000] |
| `0x30bee4` | — | med | auto-shape | record-table[stride 100] |
| `0x30e5f4` | — | med | auto-shape | record-table[stride 100] |
| `0x3185b8` | — | med | auto-shape | record-table[stride 200] |
| `0x31d3d8` | — | med | auto-shape | record-table[stride 200] |
| `0x3221f8` | — | med | auto-shape | record-table[stride 200] |
| `0x327018` | — | med | auto-shape | record-table[stride 200] |
| `0x32be38` | — | med | auto-shape | record-table[stride 200] |
| `0x335a78` | — | med | auto-shape | record-table[stride 200] |
| `0x33a899` | — | med | auto-shape | record-table[stride 25] |
| `0x33b25d` | — | med | auto-shape | record-table[stride 5] |
| `0x34052d` | — | low | auto-shape | index/counter? |
| `0x34340e` | — | low | auto-shape | index/counter? |
| `0x343e38` | — | med | auto-shape | record-table[stride 6] |
| `0x344ea0` | — | med | auto-shape | record-table[stride 7] |
| `0x345cb0` | — | med | auto-shape | record-table[stride 6] |
| `0x346165` | — | low | auto-shape | index/counter? |
| `0x34f12f` | — | low | auto-shape | index/counter? |
| `0x50e190` | — | low | auto-shape | index/counter? |
| `0x6059ff` | — | med | auto-shape | record-table[stride 9] |
| `0x60771a` | — | med | auto-shape | record-table[stride 3] |
| `0x6082d2` | — | med | auto-shape | record-table[stride 3] |
| `0x608e8a` | — | med | auto-shape | record-table[stride 3] |
| `0x609a42` | — | med | auto-shape | record-table[stride 3] |
| `0x60a5fa` | — | med | auto-shape | record-table[stride 3] |
| `0x60b1b2` | — | med | auto-shape | record-table[stride 3] |
| `0x63da4a` | — | med | auto-shape | record-table[stride 600] |
| `0x6d020a` | — | med | auto-shape | record-table[stride 600] |
| `0x764cf2` | — | med | auto-shape | record-table[stride 7] |
| `0x76a2e2` | — | med | auto-shape | record-table[stride 10] |
| `0x76c9f2` | — | med | auto-shape | record-table[stride 2] |
| `0x76d1c2` | — | med | auto-shape | record-table[stride 20] |
| `0x771fe2` | — | med | auto-shape | record-table[stride 20] |
| `0x7771ea` | — | med | auto-shape | record-table[stride 2] |
| `0x7779ba` | — | med | auto-shape | record-table[stride 20] |
| `0x77c7da` | — | med | auto-shape | record-table[stride 20] |
| `0x791745` | — | low | auto-shape | index/counter? |
| `0x791746` | — | low | auto-shape | index/counter? |
| `0x791b30` | — | med | auto-shape | current-entity-index? |
| `0x7923cd` | — | low | auto-shape | index/counter? |
| `0x792f89` | — | med | auto-shape | record-table[stride 100] |
| `0x79641d` | — | med | auto-shape | record-table[stride 9] |
| `0x796f0d` | — | med | auto-shape | record-table[stride 2] |
| `0x796fd5` | — | med | auto-shape | record-table[stride 2] |
| `0x79709d` | — | med | auto-shape | record-table[stride 2] |
| `0x797165` | — | med | auto-shape | record-table[stride 2] |
| `0x79722d` | — | med | auto-shape | record-table[stride 2] |
| `0x7972f5` | — | med | auto-shape | record-table[stride 2] |
| `0x7973bd` | — | med | auto-shape | record-table[stride 2] |
| `0x797485` | — | med | auto-shape | record-table[stride 2] |
| `0x79754d` | — | med | auto-shape | record-table[stride 2] |
| `0x79ed89` | — | med | auto-shape | record-table[stride 2] |
| `0x79ed8f` | — | med | auto-shape | record-table[stride 2] |
| `0x79ed95` | — | med | auto-shape | record-table[stride 10] |
| `0x79eda9` | — | med | auto-shape | record-table[stride 10] |
| `0x79edbf` | — | low | auto-shape | index/counter? |
| `0x79edc1` | — | med | auto-shape | record-table[stride 40] |
| `0x79fa20` | — | med | auto-shape | record-table[stride 9] |
| `0x79fc28` | — | med | auto-shape | record-table[stride 9] |
| `0x79fd90` | — | med | auto-shape | record-table[stride 9] |
| `0x79fef8` | — | med | auto-shape | record-table[stride 9] |
| `0x7a0060` | — | med | auto-shape | record-table[stride 9] |
| `0x7a01c8` | — | med | auto-shape | record-table[stride 4] |
| `0x7a0268` | — | med | auto-shape | record-table[stride 4] |
| `0x7a0470` | — | med | auto-shape | record-table[stride 10] |
| `0x7a0678` | — | med | auto-shape | record-table[stride 9] |
| `0x7a07e0` | — | med | auto-shape | record-table[stride 9] |
| `0x7a0948` | — | med | auto-shape | record-table[stride 9] |
| `0x7a0ad8` | — | med | auto-shape | record-table[stride 9] |
| `0x7b48e9` | — | med | auto-shape | record-table[stride 100] |
| `0x7b9709` | — | med | auto-shape | record-table[stride 7] |
| `0x7bdc96` | — | low | auto-shape | index/counter? |
| `0x7bdc97` | — | med | auto-shape | record-table[stride 1000] |
| `0x7c3356` | — | med | auto-shape | record-table[stride 7] |
| `0x7c79a6` | — | med | auto-shape | record-table[stride 3] |
| `0x7cfe77` | — | med | auto-shape | record-table[stride 3] |
