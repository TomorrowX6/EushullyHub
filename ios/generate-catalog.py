import argparse
import json
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET


STRING = r'"(?:[^"\\]|\\.)*"'
PRESET = re.compile(
    rf"ModifierPreset\(({STRING}), ({STRING}), ({STRING}), (0x[0-9a-fA-F]+), (\d+), longArrayOf\(([^)]*)\)\)")


def catalog(source):
    entries = []
    for block in re.findall(r"^ {8}GameDescriptor\(\n(.*?)^ {8}\)", source, re.M | re.S):
        fields = dict(re.findall(r"^ {12}(\w+) = (.*?)(?:,)?$", block, re.M))
        game_id = fields["id"]
        if not game_id.startswith('"'):
            game_id = re.search(rf"const val {re.escape(game_id)} = ({STRING})", source)[1]
        entry = {key: json.loads(fields[key]) for key in ("titleZh", "titleJa", "titleEn", "engineBuild", "catalogTitle")}
        entry["id"] = json.loads(game_id)
        entry["year"] = int(fields.get("releaseYear", "2008"))
        entry["artwork"] = fields["iconRes"].removeprefix("R.drawable.") + ".webp"
        for key in ("supportsOnlineBaseInstall", "hasOnlineChinesePack", "hasChinese"):
            entry[key] = json.loads(fields.get(key, "false"))
        entry["modifierPresets"] = [
            {"labelZh": json.loads(zh), "labelJa": json.loads(ja), "labelEn": json.loads(en),
             "address": int(address, 16), "scale": int(scale), "quickValues": [int(value) for value in values.split(",")]}
            for zh, ja, en, address, scale, values in PRESET.findall(block)
        ]
        if len(entry["modifierPresets"]) != block.count("ModifierPreset("):
            raise ValueError(f"Unrecognized modifier preset in {entry['id']}")
        entries.append(entry)
    if not entries or len({entry["id"] for entry in entries}) != len(entries):
        raise ValueError("Missing or duplicate Android catalog entries")
    return entries


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output", type=Path)
    options = parser.parse_args()
    android = Path(__file__).resolve().parents[1] / "project/app/src/main"
    source = android / "java/io/github/eushullyhub/GameCatalog.kt"
    entries = catalog(source.read_text(encoding="utf-8"))
    options.output.mkdir(parents=True, exist_ok=True)
    for entry in entries:
        name = entry["artwork"]
        shutil.copyfile(android / "res/drawable-nodpi" / name, options.output / name)
    (options.output / "catalog.json").write_text(
        json.dumps(entries, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    terms = {}
    for language, resource in (("en", "values"), ("ja", "values-ja"), ("zh-Hans", "values-zh")):
        strings = ET.parse(android / "res" / resource / "strings.xml")
        terms[language] = {
            key: strings.find(f".//string[@name='online_disclaimer_{key}']").text.replace("\\n", "\n")
            for key in ("title", "msg", "agree")
        }
    (options.output / "online-terms.json").write_text(
        json.dumps(terms, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
