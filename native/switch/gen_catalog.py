import json
import re
import sys
import textwrap
from pathlib import Path
from xml.etree import ElementTree

INT32_MIN = -2147483648
INT32_MAX = 2147483647
STRING_RE = r'"(?:[^"\\]|\\.)*"'
FIXED_ENTRY_RE = re.compile(rf"FixedResourceEntry\((\d+), ({STRING_RE}), ({STRING_RE}), ({STRING_RE})\)")
ITEM_FIELDS = ("id", "cat", "aux", "aux2")
FIELD_ENUM = {"id": "SWITCH_FIELD_ID", "cat": "SWITCH_FIELD_CAT", "aux": "SWITCH_FIELD_AUX", "aux2": "SWITCH_FIELD_AUX2"}
BUCKET_ENUM = {
    "material": "SWITCH_BUCKET_MATERIAL",
    "consumable": "SWITCH_BUCKET_CONSUMABLE",
    "equipment": "SWITCH_BUCKET_EQUIPMENT",
    "key": "SWITCH_BUCKET_KEY",
    "other": "SWITCH_BUCKET_OTHER",
    "exclude": "SWITCH_BUCKET_EXCLUDE",
}
STORAGE_ENUM = {
    "DIRECT_1D": "SWITCH_ITEM_DIRECT_1D",
    "FACTION_2D": "SWITCH_ITEM_FACTION_2D",
    "RESOURCES_7": "SWITCH_ITEM_RESOURCES_7",
    "SLOT_WAREHOUSE": "SWITCH_ITEM_SLOT_WAREHOUSE",
    "CARD_DECK_UNLOCK": "SWITCH_ITEM_CARD_DECK_UNLOCK",
}
TOKEN_RE = re.compile(
    r"\s*(?:(0x[0-9a-fA-F]+|-?\d+)|([A-Za-z_][A-Za-z0-9_]*)|(&&|\|\||==|!=|<=|>=|\.\.|->|[<>(),{}.]))"
)


def _strip_comments(text):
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
                    return text[start_brace + 1:i]
    raise ValueError("Unbalanced braces in ItemModifierCatalog.kt")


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


def _merge_ranges(values):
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
                raise ValueError("Expected ')'")
            return sub, p + 1
        kind, name = tokens[p]
        if kind != "IDENT" or name not in param_map:
            raise ValueError(f"Unknown identifier: {tokens[p]!r}")
        field = param_map[name]
        p += 1
        tok = tokens[p]
        if tok[0] == "OP" and tok[1] in ("==", "!=", "<=", "<", ">=", ">"):
            op = tok[1]
            val = tokens[p + 1][1]
            p += 2
            if op == "==":
                atom = (field, False, val, val)
            elif op == "!=":
                atom = (field, True, val, val)
            elif op == "<=":
                atom = (field, False, INT32_MIN, val)
            elif op == "<":
                atom = (field, False, INT32_MIN, val - 1)
            elif op == ">=":
                atom = (field, False, val, INT32_MAX)
            else:
                atom = (field, False, val + 1, INT32_MAX)
            return [[atom]], p
        if tok == ("IDENT", "in"):
            p += 1
            if p < len(tokens) and tokens[p] == ("IDENT", "setOf"):
                p += 2
                vals = []
                while True:
                    vals.append(tokens[p][1])
                    p += 1
                    if tokens[p] == ("OP", ","):
                        p += 1
                        continue
                    if tokens[p] == ("OP", ")"):
                        p += 1
                        break
                    raise ValueError(f"Invalid setOf token: {tokens[p:]!r}")
                return [[(field, False, lo, hi)] for lo, hi in _merge_ranges(vals)], p
            if p + 2 < len(tokens) and tokens[p][0] == "INT" and tokens[p + 1] == ("OP", "..") and tokens[p + 2][0] == "INT":
                return [[(field, False, tokens[p][1], tokens[p + 2][1])]], p + 3
        raise ValueError(f"Unsupported rule operator: {tokens[p:p + 4]!r}")

    return parse_or(pos)


def _split_lambda(body):
    clean = _strip_comments(body).strip()
    arrow = clean.find("->")
    params = [p.strip() for p in clean[:arrow].split(",")]
    if len(params) != 4:
        raise ValueError(f"Expected 4 params in lambda: {params!r}")
    return {p: ITEM_FIELDS[i] for i, p in enumerate(params) if p != "_"}, clean[arrow + 2:].strip()


def _parse_bucket(tokens, pos):
    if (pos + 2 < len(tokens) and tokens[pos] == ("IDENT", "ItemBucket")
            and tokens[pos + 1] == ("OP", ".") and tokens[pos + 2][0] == "IDENT"):
        bucket = tokens[pos + 2][1].lower()
        if bucket not in BUCKET_ENUM:
            raise ValueError(f"Unknown ItemBucket: {bucket}")
        return bucket, pos + 3
    raise ValueError(f"Expected ItemBucket.<NAME> near {tokens[pos:pos + 3]!r}")


def _parse_classify(body):
    param_map, expr = _split_lambda(body)
    tokens = _tokenize_expr(expr)
    if tokens[0] == ("IDENT", "ItemBucket"):
        bucket, end = _parse_bucket(tokens, 0)
        assert end == len(tokens)
        return [], bucket
    if tokens[0] == ("IDENT", "if"):
        dnf, p = _parse_bool_expr(tokens, 2, param_map)
        assert tokens[p] == ("OP", ")")
        tb, p = _parse_bucket(tokens, p + 1)
        assert tokens[p] == ("IDENT", "else")
        fb, p = _parse_bucket(tokens, p + 1)
        assert p == len(tokens)
        return [(tb, atoms) for atoms in dnf], fb
    if tokens[0] == ("IDENT", "when"):
        p = 1
        subject = None
        if tokens[p] == ("OP", "("):
            subject = param_map[tokens[p + 1][1]]
            p += 3
        assert tokens[p] == ("OP", "{")
        p += 1
        clauses = []
        default_bucket = None
        while p < len(tokens) and tokens[p] != ("OP", "}"):
            if tokens[p] == ("IDENT", "else"):
                assert tokens[p + 1] == ("OP", "->")
                default_bucket, p = _parse_bucket(tokens, p + 2)
                continue
            if subject is not None:
                singletons, ranges = [], []
                while True:
                    if tokens[p] == ("IDENT", "in"):
                        ranges.append((tokens[p + 1][1], tokens[p + 3][1]))
                        p += 4
                    else:
                        singletons.append(tokens[p][1])
                        p += 1
                    if tokens[p] == ("OP", ","):
                        p += 1
                        continue
                    break
                assert tokens[p] == ("OP", "->")
                b, p = _parse_bucket(tokens, p + 1)
                for lo, hi in _merge_ranges(singletons) + ranges:
                    clauses.append((b, [(subject, False, lo, hi)]))
            else:
                dnf, p = _parse_bool_expr(tokens, p, param_map)
                assert tokens[p] == ("OP", "->")
                b, p = _parse_bucket(tokens, p + 1)
                for atoms in dnf:
                    clauses.append((b, atoms))
        assert default_bucket is not None
        return clauses, default_bucket
    raise ValueError(f"Unsupported classify expression: {expr!r}")


def _parse_cap(body, stock_cap):
    param_map, expr = _split_lambda(body)
    tokens = _tokenize_expr(expr)
    assert tokens[0] == ("IDENT", "if") and tokens[1] == ("OP", "(")
    dnf, p = _parse_bool_expr(tokens, 2, param_map)
    assert tokens[p] == ("OP", ")")
    true_cap = tokens[p + 1][1]
    assert tokens[p + 2] == ("IDENT", "else")
    false_cap = tokens[p + 3][1]
    clauses = [(true_cap, atoms) for atoms in dnf]
    if false_cap != stock_cap:
        clauses.append((false_cap, []))
    return clauses


def _c_int32(val):
    if val == INT32_MIN:
        return "INT32_MIN"
    if val == INT32_MAX:
        return "INT32_MAX"
    return str(val)


def _format_clause(result_expr, cap_val, atoms):
    if len(atoms) > 4:
        raise ValueError(f"Clause exceeds 4 atoms: {atoms!r}")
    atom_str = ", ".join(
        f"{{{FIELD_ENUM[f]}, {1 if neg else 0}, {_c_int32(lo)}, {_c_int32(hi)}}}"
        for f, neg, lo, hi in atoms
    ) or "{0}"
    return f"    {{{result_expr}, {len(atoms)}, {cap_val}, {{{atom_str}}}}},"


if len(sys.argv) >= 3:
    root = Path(sys.argv[1])
    out_path = Path(sys.argv[2])
else:
    root = Path(__file__).resolve().parents[2]
    out_path = root / "build/switch/online_catalog.h"
    out_path.parent.mkdir(parents=True, exist_ok=True)
app = root / "project/app/src/main"
source = (app / "java/io/github/eushullyhub/GameCatalog.kt").read_text()
game_pattern = re.compile(
    r'id = (?:"([^"]+)"|(ID_BG0)),\s*titleZh = ("[^"]+"),\s*titleJa = ("[^"]+"),\s*titleEn = ("[^"]+"),'
)
games = list(game_pattern.finditer(source))
if len(games) != len(re.findall(r"\bGameDescriptor\(", source)) - 1:
    raise ValueError("Every Switch catalog game must have a title in EN, JA, and ZH")
with out_path.open("w") as output:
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
    print("};", file=output)

    item_source = (app / "java/io/github/eushullyhub/ItemModifierCatalog.kt").read_text()
    item_game_blocks = re.findall(r"^ {8}GameItemModifierSpec\(\n(.*?)^ {8}\)", item_source, re.M | re.S)
    if len(item_game_blocks) != item_source.count("        GameItemModifierSpec("):
        raise ValueError("Unrecognized GameItemModifierSpec block in ItemModifierCatalog.kt")
    item_spec_rows = []
    for gblock in item_game_blocks:
        m_gid = re.search(rf"^ {{12}}gameId = ({STRING_RE}),?$", gblock, re.M)
        if not m_gid:
            raise ValueError("Missing gameId in ItemModifierCatalog.kt")
        gid = json.loads(m_gid.group(1))
        gident = re.sub(r"[^a-zA-Z0-9_]", "_", gid)
        bank_blocks = re.findall(r"^ {16}ItemBankSpec\(\n(.*?)^ {16}\)", gblock, re.M | re.S)
        if len(bank_blocks) != gblock.count("                ItemBankSpec("):
            raise ValueError(f"Unrecognized ItemBankSpec block in {gid}")
        bank_inits = []
        for bidx, bblock in enumerate(bank_blocks):
            fields = {}
            for key, raw in re.findall(r"^ {20}(\w+) = ([^\n]+)$", bblock, re.M):
                if key in ("fixedEntries", "classify", "capForItem"):
                    continue
                fields[key] = _strip_comments(raw).strip().rstrip(",").strip()
            bid = json.loads(fields["id"])
            storage_key = fields["storageMode"].removeprefix("ItemStorageMode.")
            storage_enum = STORAGE_ENUM[storage_key]
            stock_cap = int(fields["stockCap"], 0)

            def opt_int(k, default):
                return int(fields[k], 0) if k in fields else default

            prefix = f"item_{gident}_{bidx}"
            fixed = list(FIXED_ENTRY_RE.findall(bblock))
            if len(fixed) != bblock.count("FixedResourceEntry("):
                raise ValueError(f"Unrecognized FixedResourceEntry in {gid}/{bid}")
            if fixed:
                fixed_sym = f"{prefix}_fixed"
                print(f"static const SwitchFixedResource {fixed_sym}[] = {{", file=output)
                for fid, zh, ja, en in fixed:
                    print(f"    {{{fid}, {zh}, {ja}, {en}}},", file=output)
                print("};", file=output)
            else:
                fixed_sym = "NULL"

            m_cls = re.search(r"^\s+classify\s*=\s*\{", bblock, re.M)
            if not m_cls:
                raise ValueError(f"Missing classify in {gid}/{bid}")
            cls_clauses, default_bucket = _parse_classify(_extract_balanced(bblock, m_cls.end() - 1))
            if cls_clauses:
                cls_sym = f"{prefix}_cls"
                print(f"static const SwitchItemClause {cls_sym}[] = {{", file=output)
                for bkt, atoms in cls_clauses:
                    print(_format_clause(BUCKET_ENUM[bkt], 0, atoms), file=output)
                print("};", file=output)
            else:
                cls_sym = "NULL"

            cap_clauses = []
            m_cap = re.search(r"^\s+capForItem\s*=\s*\{", bblock, re.M)
            if m_cap:
                cap_clauses = _parse_cap(_extract_balanced(bblock, m_cap.end() - 1), stock_cap)
            if cap_clauses:
                cap_sym = f"{prefix}_cap"
                print(f"static const SwitchItemClause {cap_sym}[] = {{", file=output)
                for cap_val, atoms in cap_clauses:
                    print(_format_clause("0", cap_val, atoms), file=output)
                print("};", file=output)
            else:
                cap_sym = "NULL"

            bank_inits.append(
                f"    {{{fields['id']}, {fields['labelZh']}, {fields['labelJa']}, {fields['labelEn']}, "
                f"{storage_enum}, {int(fields['stockBase'], 0)}, {stock_cap}, {int(fields['minId'], 0)}, {int(fields['maxId'], 0)}, "
                f"{opt_int('nameBase', -1)}, {opt_int('nameStride', 1)}, {opt_int('nameOffset', 0)}, "
                f"{opt_int('catBase', -1)}, {opt_int('auxBase', -1)}, {opt_int('aux2Base', -1)}, "
                f"{opt_int('obtainedBase', -1)}, {opt_int('bookBase', -1)}, "
                f"{opt_int('factionAddr', -1)}, {opt_int('factionStride', 0)}, {opt_int('defaultFaction', 1)}, "
                f"{opt_int('slotCount', 0)}, {opt_int('slotRankBase', -1)}, {opt_int('slotFlagBase', -1)}, "
                f"{opt_int('slotDurBase', -1)}, {opt_int('defaultDurBase', -1)}, "
                f"{opt_int('weaponDeckBase', -1)}, {opt_int('actionDeckBase', -1)}, {opt_int('deckSlotCount', 0)}, "
                f"{fixed_sym}, {len(fixed)}, {cls_sym}, {len(cls_clauses)}, {BUCKET_ENUM[default_bucket]}, "
                f"{cap_sym}, {len(cap_clauses)}}},"
            )
        banks_sym = f"item_banks_{gident}"
        print(f"static const SwitchItemBankSpec {banks_sym}[] = {{", file=output)
        for init in bank_inits:
            print(init, file=output)
        print("};", file=output)
        item_spec_rows.append((json.dumps(gid), banks_sym, len(bank_inits)))
    print("static const SwitchGameItemSpec item_specs[] = {", file=output)
    for gid_lit, banks_sym, bcount in item_spec_rows:
        print(f"    {{{gid_lit}, {banks_sym}, {bcount}}},", file=output)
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
