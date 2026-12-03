import json
import re
import sys
import textwrap
from pathlib import Path
from xml.etree import ElementTree

root = Path(sys.argv[1])
app = root / "project/app/src/main"
source = (app / "java/io/github/eushullyhub/GameCatalog.kt").read_text()
game_pattern = re.compile(
    r'id = (?:"([^"]+)"|(ID_BG0)),\s*titleZh = ("[^"]+"),\s*titleJa = ("[^"]+"),\s*titleEn = ("[^"]+"),'
)
games = list(game_pattern.finditer(source))
if len(games) != len(re.findall(r"\bGameDescriptor\(", source)) - 1:
    raise ValueError("Every Switch catalog game must have a title in EN, JA, and ZH")
with Path(sys.argv[2]).open("w") as output:
    print("#ifdef EUSHULLY_CATALOG_PRESETS", file=output)
    preset_pattern = re.compile(
        r'ModifierPreset\(("[^"]+"), ("[^"]+"), ("[^"]+"), (0x[0-9A-Fa-f]+), \d+, longArrayOf\(([^)]+)\)\)'
    )
    print("static const SwitchPreset presets[] = {", file=output)
    for i, game in enumerate(games):
        end = games[i + 1].start() if i + 1 < len(games) else len(source)
        id = json.dumps(game[1] or "bg0")
        game_source = source[game.end():end]
        presets = list(preset_pattern.finditer(game_source))
        if len(presets) != len(re.findall(r"\bModifierPreset\(", game_source)):
            raise ValueError(f"Every preset for {id} must have a label in EN, JA, and ZH")
        for preset in presets:
            values = preset[5].replace("_", "").split(",")
            if not 1 <= len(values) <= 3:
                raise ValueError(f"Expected one to three quick values for {id}")
            print(f"    {{{id}, {preset[1]}, {preset[2]}, {preset[3]}, {preset[4]}, {len(values)}, {{{','.join(values)}}}}},", file=output)
    print("};", file=output)

    party_source = (app / "java/io/github/eushullyhub/PartyModifierCatalog.kt").read_text()
    char_pattern = re.compile(r'CharacterEntry\((\d+), ("[^"]+"), ("[^"]+"), ("[^"]+")\)')
    stat_pattern = re.compile(
        r'CharacterStatTemplate\(("[^"]+"), ("[^"]+"), ("[^"]+"), (0x[0-9A-Fa-f]+), (\d+), \d+, longArrayOf\(([^)]+)\)\)'
    )
    party_blocks = re.findall(r"^ {8}CharacterModifierSpec\(\n(.*?)^ {8}\)", party_source, re.M | re.S)
    if len(party_blocks) != party_source.count("        CharacterModifierSpec("):
        raise ValueError("Unrecognized CharacterModifierSpec block in PartyModifierCatalog.kt")
    spec_rows = []
    for block in party_blocks:
        fields = dict(re.findall(r"^ {12}(\w+) = ([^(\n]+?)(?:,)?$", block, re.M))
        gid = json.loads(fields["gameId"])
        ident = re.sub(r"[^a-zA-Z0-9_]", "_", gid)
        chars = list(char_pattern.finditer(block))
        if len(chars) != block.count("CharacterEntry("):
            raise ValueError(f"Unrecognized CharacterEntry for {gid}")
        stats = list(stat_pattern.finditer(block))
        if len(stats) != block.count("CharacterStatTemplate("):
            raise ValueError(f"Unrecognized CharacterStatTemplate for {gid}")
        print(f"static const SwitchCharacter chars_{ident}[] = {{", file=output)
        for ch in chars:
            print(f"    {{{ch[1]}, {ch[2]}, {ch[3]}, {ch[4]}}},", file=output)
        print("};", file=output)
        print(f"static const SwitchCharStat stats_{ident}[] = {{", file=output)
        for st in stats:
            values = st[6].replace("_", "").split(",")
            if not 1 <= len(values) <= 3:
                raise ValueError(f"Expected one to three quick values for {gid} stat")
            print(f"    {{{st[1]}, {st[2]}, {st[3]}, {st[4]}, {st[5]}, {len(values)}, {{{','.join(values)}}}}},", file=output)
        print("};", file=output)
        spec_rows.append((
            json.dumps(gid),
            fields["minCharId"], fields["maxCharId"],
            fields["levelBase"], fields["flagBase"],
            fields["activeMask"], fields["activeValue"], fields["recruitedMask"],
            f"chars_{ident}", len(chars), f"stats_{ident}", len(stats),
        ))
    print("static const SwitchCharacterSpec char_specs[] = {", file=output)
    for row in spec_rows:
        print(f"    {{{row[0]}, {row[1]}, {row[2]}, {row[3]}, {row[4]}, {row[5]}, {row[6]}, {row[7]}, {row[8]}, {row[9]}, {row[10]}, {row[11]}}},", file=output)
    print("};\n#else", file=output)
    print("static const struct { const char *id, *titles[3]; int year; } catalog_order[] = {", file=output)
    for i, game in enumerate(games):
        end = games[i + 1].start() if i + 1 < len(games) else len(source)
        game_source = source[game.end():end]
        year = re.search(r"releaseYear = (\d+)", game_source)
        print(f"    {{{json.dumps(game[1] or 'bg0')}, {{{game[5]}, {game[4]}, {game[3]}}}, {year[1] if year else 0}}},", file=output)
    print("};", file=output)
    print("static const struct { const char *id, *zh, *ja, *en; } online_games[] = {", file=output)
    for i, game in enumerate(games):
        end = games[i + 1].start() if i + 1 < len(games) else len(source)
        if "supportsOnlineBaseInstall = true" in source[game.end():end]:
            id = json.dumps(game[1] or "bg0")
            print(f"    {{{id}, {game[3]}, {game[4]}, {game[5]}}},", file=output)
    print("};", file=output)
    for language, suffix, width in (("en", "", 91), ("ja", "-ja", 51), ("zh", "-zh", 51)):
        terms = ElementTree.parse(app / f"res/values{suffix}/strings.xml").find("string[@name='online_disclaimer_msg']").text
        if not terms or not terms.strip():
            raise ValueError(f"Missing Switch online terms for {language}")
        print(f"static const char *const online_terms_{language}[] = {{", file=output)
        for paragraph in terms.split(r"\n"):
            for line in textwrap.wrap(paragraph, width=width, break_long_words=suffix != "") or [""]:
                print("    " + json.dumps(line, ensure_ascii=False) + ",", file=output)
        print("    NULL,\n};", file=output)
    print("#endif", file=output)
