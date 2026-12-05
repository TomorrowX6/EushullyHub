import argparse
import json
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET


STRING = r'"(?:[^"\\]|\\.)*"'
PRESET = re.compile(
    rf"ModifierPreset\(({STRING}), ({STRING}), ({STRING}), (0x[0-9a-fA-F]+), (\d+), longArrayOf\(([^)]*)\)\)")
CHAR_ENTRY = re.compile(
    rf"CharacterEntry\((\d+), ({STRING}), ({STRING}), ({STRING})\)")
CHAR_STAT = re.compile(
    rf"CharacterStatTemplate\(({STRING}), ({STRING}), ({STRING}), (0x[0-9a-fA-F]+), (\d+), (\d+), longArrayOf\(([^)]*)\)\)")
FIXED_ENTRY = re.compile(
    rf"FixedResourceEntry\((\d+), ({STRING}), ({STRING}), ({STRING})\)")

INT32_MIN = -2147483648
INT32_MAX = 2147483647
ITEM_FIELDS = ("id", "cat", "aux", "aux2")
ITEM_BUCKETS = {"material", "consumable", "equipment", "key", "other", "exclude"}
TOKEN_RE = re.compile(
    r"\s*(?:(0x[0-9a-fA-F]+|-?\d+)|([A-Za-z_][A-Za-z0-9_]*)|(&&|\|\||==|!=|<=|>=|\.\.|->|[<>(),{}.]))"
)


def _strip_line_comments(text):
    out = []
    for line in text.splitlines():
        in_str = False
        esc = False
        cut = len(line)
        for i, ch in enumerate(line):
            if in_str:
                if esc:
                    esc = False
                elif ch == "\\":
                    esc = True
                elif ch == '"':
                    in_str = False
            else:
                if ch == '"':
                    in_str = True
                elif ch == "/" and i + 1 < len(line) and line[i + 1] == "/":
                    cut = i
                    break
        out.append(line[:cut])
    return "\n".join(out)


def _extract_balanced(text, start_brace):
    assert text[start_brace] == "{"
    depth = 0
    in_str = False
    esc = False
    for i in range(start_brace, len(text)):
        ch = text[i]
        if in_str:
            if esc:
                esc = False
            elif ch == "\\":
                esc = True
            elif ch == '"':
                in_str = False
        else:
            if ch == '"':
                in_str = True
            elif ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    return text[start_brace + 1:i], i + 1
    raise ValueError("Unbalanced braces in Kotlin block")


def _tokenize_expr(text):
    tokens = []
    pos = 0
    n = len(text)
    while pos < n:
        if text[pos].isspace():
            pos += 1
            continue
        m = TOKEN_RE.match(text, pos)
        if not m:
            raise ValueError(f"Unexpected token near: {text[pos:pos + 32]!r}")
        num, ident, op = m.groups()
        if num is not None:
            tokens.append(("INT", int(num, 0)))
        elif ident is not None:
            tokens.append(("IDENT", ident))
        else:
            tokens.append(("OP", op))
        pos = m.end()
    return tokens


def _merge_int_ranges(values):
    nums = sorted(set(values))
    ranges = []
    for v in nums:
        if ranges and ranges[-1][1] + 1 == v:
            ranges[-1] = (ranges[-1][0], v)
        else:
            ranges.append((v, v))
    return ranges


def _parse_bool_expr(tokens, pos, param_map):
    def parse_or(p):
        clauses, p = parse_and(p)
        while p < len(tokens) and tokens[p] == ("OP", "||"):
            rhs, p = parse_and(p + 1)
            clauses = clauses + rhs
        return clauses, p

    def parse_and(p):
        clauses, p = parse_primary(p)
        while p < len(tokens) and tokens[p] == ("OP", "&&"):
            rhs, p = parse_primary(p + 1)
            clauses = [a + b for a in clauses for b in rhs]
        return clauses, p

    def parse_primary(p):
        if p >= len(tokens):
            raise ValueError("Unexpected end of expression")
        if tokens[p] == ("OP", "("):
            sub, p = parse_or(p + 1)
            if p >= len(tokens) or tokens[p] != ("OP", ")"):
                raise ValueError("Expected ')' in expression")
            return sub, p + 1
        kind, name = tokens[p]
        if kind != "IDENT" or name not in param_map:
            raise ValueError(f"Unknown identifier in rule expression: {tokens[p]!r}")
        field = param_map[name]
        p += 1
        if p >= len(tokens):
            raise ValueError(f"Expected operator after {name}")
        tok = tokens[p]
        if tok[0] == "OP" and tok[1] in ("==", "!=", "<=", "<", ">=", ">"):
            op = tok[1]
            p += 1
            if p >= len(tokens) or tokens[p][0] != "INT":
                raise ValueError(f"Expected integer after {op}")
            val = tokens[p][1]
            p += 1
            if op == "==":
                atom = {"field": field, "lo": val, "hi": val, "neg": False}
            elif op == "!=":
                atom = {"field": field, "lo": val, "hi": val, "neg": True}
            elif op == "<=":
                atom = {"field": field, "lo": INT32_MIN, "hi": val, "neg": False}
            elif op == "<":
                atom = {"field": field, "lo": INT32_MIN, "hi": val - 1, "neg": False}
            elif op == ">=":
                atom = {"field": field, "lo": val, "hi": INT32_MAX, "neg": False}
            else:
                atom = {"field": field, "lo": val + 1, "hi": INT32_MAX, "neg": False}
            return [[atom]], p
        if tok == ("IDENT", "in"):
            p += 1
            if p < len(tokens) and tokens[p] == ("IDENT", "setOf"):
                p += 1
                if p >= len(tokens) or tokens[p] != ("OP", "("):
                    raise ValueError("Expected '(' after setOf")
                p += 1
                vals = []
                while True:
                    if p >= len(tokens) or tokens[p][0] != "INT":
                        raise ValueError("Expected integer in setOf(...)")
                    vals.append(tokens[p][1])
                    p += 1
                    if p < len(tokens) and tokens[p] == ("OP", ","):
                        p += 1
                        continue
                    if p < len(tokens) and tokens[p] == ("OP", ")"):
                        p += 1
                        break
                    raise ValueError(f"Expected ',' or ')' in setOf, got {tokens[p:]!r}")
                return [[{"field": field, "lo": lo, "hi": hi, "neg": False}]
                        for lo, hi in _merge_int_ranges(vals)], p
            if p + 2 < len(tokens) and tokens[p][0] == "INT" and tokens[p + 1] == ("OP", "..") and tokens[p + 2][0] == "INT":
                lo, hi = tokens[p][1], tokens[p + 2][1]
                return [[{"field": field, "lo": lo, "hi": hi, "neg": False}]], p + 3
            raise ValueError(f"Unsupported 'in' operand: {tokens[p:p + 4]!r}")
        raise ValueError(f"Unsupported operator after {name}: {tok!r}")

    return parse_or(pos)


def _split_lambda(lambda_body):
    clean = _strip_line_comments(lambda_body).strip()
    arrow = clean.find("->")
    if arrow < 0:
        raise ValueError(f"Missing '->' in lambda: {clean!r}")
    params = [p.strip() for p in clean[:arrow].split(",")]
    if len(params) != 4:
        raise ValueError(f"Expected 4 lambda parameters, got {params!r}")
    param_map = {p: ITEM_FIELDS[i] for i, p in enumerate(params) if p != "_"}
    return param_map, clean[arrow + 2:].strip()


def _parse_bucket(tokens, pos):
    if (pos + 2 < len(tokens)
            and tokens[pos] == ("IDENT", "ItemBucket")
            and tokens[pos + 1] == ("OP", ".")
            and tokens[pos + 2][0] == "IDENT"):
        bucket = tokens[pos + 2][1].lower()
        if bucket not in ITEM_BUCKETS:
            raise ValueError(f"Unknown ItemBucket: {bucket}")
        return bucket, pos + 3
    raise ValueError(f"Expected ItemBucket.<NAME>, got {tokens[pos:pos + 3]!r}")


def _parse_classify_lambda(lambda_body):
    param_map, body = _split_lambda(lambda_body)
    tokens = _tokenize_expr(body)
    if not tokens:
        raise ValueError("Empty classify lambda")

    # Constant: ItemBucket.MATERIAL
    if tokens[0] == ("IDENT", "ItemBucket"):
        bucket, end = _parse_bucket(tokens, 0)
        if end != len(tokens):
            raise ValueError(f"Trailing tokens in constant classify: {tokens[end:]!r}")
        return [], bucket

    # Conditional: if (<expr>) ItemBucket.X else ItemBucket.Y
    if tokens[0] == ("IDENT", "if"):
        if tokens[1] != ("OP", "("):
            raise ValueError("Expected '(' after if")
        dnf, p = _parse_bool_expr(tokens, 2, param_map)
        if p >= len(tokens) or tokens[p] != ("OP", ")"):
            raise ValueError("Expected ')' after if condition")
        true_bucket, p = _parse_bucket(tokens, p + 1)
        if p >= len(tokens) or tokens[p] != ("IDENT", "else"):
            raise ValueError("Expected 'else' in classify if-expression")
        false_bucket, p = _parse_bucket(tokens, p + 1)
        if p != len(tokens):
            raise ValueError(f"Trailing tokens in classify if: {tokens[p:]!r}")
        return [{"bucket": true_bucket, "atoms": atoms} for atoms in dnf], false_bucket

    # when (var) { ... } or when { ... }
    if tokens[0] == ("IDENT", "when"):
        p = 1
        subject = None
        if p < len(tokens) and tokens[p] == ("OP", "("):
            if p + 2 >= len(tokens) or tokens[p + 1][0] != "IDENT" or tokens[p + 2] != ("OP", ")"):
                raise ValueError(f"Invalid when subject: {tokens[p:p + 4]!r}")
            var_name = tokens[p + 1][1]
            if var_name not in param_map:
                raise ValueError(f"Unknown when subject: {var_name}")
            subject = param_map[var_name]
            p += 3
        if p >= len(tokens) or tokens[p] != ("OP", "{"):
            raise ValueError("Expected '{' in when expression")
        p += 1
        clauses = []
        default_bucket = None
        while p < len(tokens) and tokens[p] != ("OP", "}"):
            if tokens[p] == ("IDENT", "else"):
                p += 1
                if p >= len(tokens) or tokens[p] != ("OP", "->"):
                    raise ValueError("Expected '->' after else")
                default_bucket, p = _parse_bucket(tokens, p + 1)
                continue
            if subject is not None:
                # Comma-separated integer constants and 'in lo..hi' ranges
                singletons = []
                ranges = []
                while True:
                    if tokens[p] == ("IDENT", "in"):
                        if (p + 3 >= len(tokens) or tokens[p + 1][0] != "INT"
                                or tokens[p + 2] != ("OP", "..") or tokens[p + 3][0] != "INT"):
                            raise ValueError(f"Invalid range in when({subject}): {tokens[p:p + 4]!r}")
                        ranges.append((tokens[p + 1][1], tokens[p + 3][1]))
                        p += 4
                    elif tokens[p][0] == "INT":
                        singletons.append(tokens[p][1])
                        p += 1
                    else:
                        raise ValueError(f"Unexpected pattern in when({subject}): {tokens[p]!r}")
                    if p < len(tokens) and tokens[p] == ("OP", ","):
                        p += 1
                        continue
                    break
                if p >= len(tokens) or tokens[p] != ("OP", "->"):
                    raise ValueError(f"Expected '->' in when({subject}), got {tokens[p:p + 2]!r}")
                bucket, p = _parse_bucket(tokens, p + 1)
                for lo, hi in _merge_int_ranges(singletons) + ranges:
                    clauses.append({"bucket": bucket, "atoms": [{"field": subject, "lo": lo, "hi": hi, "neg": False}]})
            else:
                dnf, p = _parse_bool_expr(tokens, p, param_map)
                if p >= len(tokens) or tokens[p] != ("OP", "->"):
                    raise ValueError(f"Expected '->' in when branch, got {tokens[p:p + 2]!r}")
                bucket, p = _parse_bucket(tokens, p + 1)
                for atoms in dnf:
                    clauses.append({"bucket": bucket, "atoms": atoms})
        if p >= len(tokens) or tokens[p] != ("OP", "}") or p + 1 != len(tokens):
            raise ValueError("Unclosed or trailing tokens after when block")
        if default_bucket is None:
            raise ValueError("Missing 'else' branch in when classify expression")
        return clauses, default_bucket

    raise ValueError(f"Unsupported classify expression: {body!r}")


def _parse_cap_lambda(lambda_body, stock_cap):
    param_map, body = _split_lambda(lambda_body)
    tokens = _tokenize_expr(body)
    if not tokens:
        raise ValueError("Empty capForItem lambda")
    if tokens[0] == ("IDENT", "if") and tokens[1] == ("OP", "("):
        dnf, p = _parse_bool_expr(tokens, 2, param_map)
        if p >= len(tokens) or tokens[p] != ("OP", ")"):
            raise ValueError("Expected ')' in capForItem")
        if p + 1 >= len(tokens) or tokens[p + 1][0] != "INT":
            raise ValueError("Expected integer in capForItem true branch")
        true_cap = tokens[p + 1][1]
        p += 2
        if p >= len(tokens) or tokens[p] != ("IDENT", "else"):
            raise ValueError("Expected 'else' in capForItem")
        p += 1
        if p >= len(tokens) or tokens[p][0] != "INT":
            raise ValueError("Expected integer in capForItem false branch")
        false_cap = tokens[p][1]
        if p + 1 != len(tokens):
            raise ValueError(f"Trailing tokens in capForItem: {tokens[p + 1:]!r}")
        clauses = [{"cap": true_cap, "atoms": atoms} for atoms in dnf]
        if false_cap != stock_cap:
            clauses.append({"cap": false_cap, "atoms": []})
        return clauses
    raise ValueError(f"Unsupported capForItem expression: {body!r}")


def parse_item_modifiers(source):
    specs = {}
    game_blocks = re.findall(r"^ {8}GameItemModifierSpec\(\n(.*?)^ {8}\)", source, re.M | re.S)
    if len(game_blocks) != source.count("        GameItemModifierSpec("):
        raise ValueError("Unrecognized GameItemModifierSpec block in ItemModifierCatalog.kt")
    for gblock in game_blocks:
        m_gid = re.search(rf"^ {{12}}gameId = ({STRING}),?$", gblock, re.M)
        if not m_gid:
            raise ValueError("Missing gameId in GameItemModifierSpec")
        game_id = json.loads(m_gid.group(1))
        bank_blocks = re.findall(r"^ {16}ItemBankSpec\(\n(.*?)^ {16}\)", gblock, re.M | re.S)
        if len(bank_blocks) != gblock.count("                ItemBankSpec("):
            raise ValueError(f"Unrecognized ItemBankSpec block in {game_id}")
        banks = []
        for bblock in bank_blocks:
            fields = {}
            for key, raw in re.findall(r"^ {20}(\w+) = ([^\n]+)$", bblock, re.M):
                if key in ("fixedEntries", "classify", "capForItem"):
                    continue
                val = _strip_line_comments(raw).strip().rstrip(",").strip()
                fields[key] = val

            def req_str(k):
                return json.loads(fields[k])

            def opt_int(k, default):
                return int(fields[k], 0) if k in fields else default

            storage_mode = fields["storageMode"]
            if not storage_mode.startswith("ItemStorageMode."):
                raise ValueError(f"Invalid storageMode {storage_mode!r} in {game_id}")
            storage_mode = storage_mode.removeprefix("ItemStorageMode.")
            stock_cap = int(fields["stockCap"], 0)

            fixed_entries = [
                {"id": int(fid), "nameZh": json.loads(zh), "nameJa": json.loads(ja), "nameEn": json.loads(en)}
                for fid, zh, ja, en in FIXED_ENTRY.findall(bblock)
            ]
            if len(fixed_entries) != bblock.count("FixedResourceEntry("):
                raise ValueError(f"Unrecognized FixedResourceEntry in {game_id}")

            m_cls = re.search(r"^\s+classify\s*=\s*\{", bblock, re.M)
            if not m_cls:
                raise ValueError(f"Missing classify lambda in {game_id}/{fields.get('id')}")
            cls_body, _ = _extract_balanced(bblock, m_cls.end() - 1)
            classify_clauses, default_bucket = _parse_classify_lambda(cls_body)

            cap_clauses = []
            m_cap = re.search(r"^\s+capForItem\s*=\s*\{", bblock, re.M)
            if m_cap:
                cap_body, _ = _extract_balanced(bblock, m_cap.end() - 1)
                cap_clauses = _parse_cap_lambda(cap_body, stock_cap)

            banks.append({
                "id": req_str("id"),
                "labelZh": req_str("labelZh"),
                "labelJa": req_str("labelJa"),
                "labelEn": req_str("labelEn"),
                "storageMode": storage_mode,
                "stockBase": int(fields["stockBase"], 0),
                "stockCap": stock_cap,
                "minId": int(fields["minId"], 0),
                "maxId": int(fields["maxId"], 0),
                "nameBase": opt_int("nameBase", -1),
                "nameStride": opt_int("nameStride", 1),
                "nameOffset": opt_int("nameOffset", 0),
                "catBase": opt_int("catBase", -1),
                "auxBase": opt_int("auxBase", -1),
                "aux2Base": opt_int("aux2Base", -1),
                "obtainedBase": opt_int("obtainedBase", -1),
                "bookBase": opt_int("bookBase", -1),
                "factionAddr": opt_int("factionAddr", -1),
                "factionStride": opt_int("factionStride", 0),
                "defaultFaction": opt_int("defaultFaction", 1),
                "slotCount": opt_int("slotCount", 0),
                "slotRankBase": opt_int("slotRankBase", -1),
                "slotFlagBase": opt_int("slotFlagBase", -1),
                "slotDurBase": opt_int("slotDurBase", -1),
                "defaultDurBase": opt_int("defaultDurBase", -1),
                "weaponDeckBase": opt_int("weaponDeckBase", -1),
                "actionDeckBase": opt_int("actionDeckBase", -1),
                "deckSlotCount": opt_int("deckSlotCount", 0),
                "fixedEntries": fixed_entries,
                "classifyClauses": classify_clauses,
                "defaultBucket": default_bucket,
                "capClauses": cap_clauses,
            })
        specs[game_id] = banks
    return specs


def parse_party_modifiers(source):
    specs = {}
    for block in re.findall(r"^ {8}CharacterModifierSpec\(\n(.*?)^ {8}\)", source, re.M | re.S):
        fields = dict(re.findall(r"^ {12}(\w+) = ([^(\n]+?)(?:,)?$", block, re.M))
        game_id = json.loads(fields["gameId"])
        characters = [
            {"id": int(cid), "nameZh": json.loads(zh), "nameJa": json.loads(ja), "nameEn": json.loads(en)}
            for cid, zh, ja, en in CHAR_ENTRY.findall(block)
        ]
        if len(characters) != block.count("CharacterEntry("):
            raise ValueError(f"Unrecognized character entry in {game_id}")
        stats = [
            {
                "labelZh": json.loads(zh),
                "labelJa": json.loads(ja),
                "labelEn": json.loads(en),
                "baseAddress": int(base, 16),
                "stride": int(stride),
                "scale": int(scale),
                "quickValues": [int(v.strip().replace("_", "")) for v in values.split(",")],
            }
            for zh, ja, en, base, stride, scale, values in CHAR_STAT.findall(block)
        ]
        if len(stats) != block.count("CharacterStatTemplate("):
            raise ValueError(f"Unrecognized character stat template in {game_id}")
        specs[game_id] = {
            "minCharId": int(fields["minCharId"], 0),
            "maxCharId": int(fields["maxCharId"], 0),
            "levelBase": int(fields["levelBase"], 0),
            "flagBase": int(fields["flagBase"], 0),
            "activeMask": int(fields["activeMask"], 0),
            "activeValue": int(fields["activeValue"], 0),
            "recruitedMask": int(fields["recruitedMask"], 0),
            "characters": characters,
            "stats": stats,
        }
    if len(specs) != source.count("        CharacterModifierSpec("):
        raise ValueError("Unrecognized CharacterModifierSpec block in PartyModifierCatalog.kt")
    return specs


def catalog(source, party_source="", item_source=""):
    party_specs = parse_party_modifiers(party_source) if party_source else {}
    item_specs = parse_item_modifiers(item_source) if item_source else {}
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
        if entry["id"] in party_specs:
            entry["characterModifier"] = party_specs[entry["id"]]
        if entry["id"] in item_specs:
            entry["itemModifier"] = {"gameId": entry["id"], "banks": item_specs[entry["id"]]}
        entries.append(entry)
    if not entries or len({entry["id"] for entry in entries}) != len(entries):
        raise ValueError("Missing or duplicate Android catalog entries")
    known_ids = {entry["id"] for entry in entries}
    orphan_items = set(item_specs) - known_ids
    if orphan_items:
        raise ValueError(f"ItemModifierCatalog references unknown game IDs: {sorted(orphan_items)}")
    return entries


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output", nargs="?", type=Path,
                        default=Path(__file__).resolve().parent / "build/Catalog")
    options = parser.parse_args()
    android = Path(__file__).resolve().parents[1] / "project/app/src/main"
    source = android / "java/io/github/eushullyhub/GameCatalog.kt"
    party_source = android / "java/io/github/eushullyhub/PartyModifierCatalog.kt"
    item_source = android / "java/io/github/eushullyhub/ItemModifierCatalog.kt"
    entries = catalog(
        source.read_text(encoding="utf-8"),
        party_source.read_text(encoding="utf-8"),
        item_source.read_text(encoding="utf-8"),
    )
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
