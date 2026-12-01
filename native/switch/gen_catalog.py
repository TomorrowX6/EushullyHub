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
with Path(sys.argv[2]).open("w") as output:
    print("#ifdef EUSHULLY_CATALOG_PRESETS", file=output)
    preset_pattern = re.compile(
        r'ModifierPreset\(("[^"]+"), ("[^"]+"), ("[^"]+"), (0x[0-9A-Fa-f]+), \d+, longArrayOf\(([^)]+)\)\)'
    )
    print("static const SwitchPreset presets[] = {", file=output)
    for i, game in enumerate(games):
        end = games[i + 1].start() if i + 1 < len(games) else len(source)
        id = json.dumps(game[1] or "bg0")
        for preset in preset_pattern.finditer(source[game.end():end]):
            values = preset[5].replace("_", "")
            print(f"    {{{id}, {preset[1]}, {preset[2]}, {preset[3]}, {preset[4]}, {{{values}}}}},", file=output)
    print("};\n#else", file=output)
    print("static const struct { const char *id, *zh, *ja, *en; } online_games[] = {", file=output)
    for i, game in enumerate(games):
        end = games[i + 1].start() if i + 1 < len(games) else len(source)
        if "supportsOnlineBaseInstall = true" in source[game.end():end]:
            id = json.dumps(game[1] or "bg0")
            print(f"    {{{id}, {game[3]}, {game[4]}, {game[5]}}},", file=output)
    print("};", file=output)
    for language, suffix, width in (("en", "", 91), ("ja", "-ja", 51), ("zh", "-zh", 51)):
        terms = ElementTree.parse(app / f"res/values{suffix}/strings.xml").find("string[@name='online_disclaimer_msg']").text
        print(f"static const char *const online_terms_{language}[] = {{", file=output)
        for paragraph in terms.split(r"\n"):
            for line in textwrap.wrap(paragraph, width=width, break_long_words=suffix != "") or [""]:
                print("    " + json.dumps(line, ensure_ascii=False) + ",", file=output)
        print("    NULL,\n};", file=output)
    print("#endif", file=output)
