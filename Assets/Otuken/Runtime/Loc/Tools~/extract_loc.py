"""Export the Godot string tables (and the old Unity hero texts) to one CSV: key,en,tr.

Usage: python extract_loc.py <godot_root> <old_unity_root> <extra_csv> <out_csv>
SPEC 10.2: export by script, never retype. Placeholders %s/%d/%.1f become {0},{1} (10.4); tk_multi is split (10.5).
"""
import ast, csv, re, sys, io

godot, old_unity, extra_csv, out_csv = sys.argv[1:5]


def read(p):
    with open(p, encoding="utf-8") as f:
        return f.read()


def strip_comments(src):
    out = []
    for line in src.split("\n"):
        s, q, i = [], None, 0
        while i < len(line):
            c = line[i]
            if q:
                s.append(c)
                if c == "\\":
                    i += 1
                    if i < len(line):
                        s.append(line[i])
                elif c == q:
                    q = None
            elif c in "\"'":
                q = c; s.append(c)
            elif c == "#":
                break
            else:
                s.append(c)
            i += 1
        out.append("".join(s))
    return "\n".join(out)


def block(src, start):
    """The balanced {...} literal starting at the first '{' after `start`."""
    i = src.index(start)
    i = src.index("{", i)
    depth, q, j = 0, None, i
    while j < len(src):
        c = src[j]
        if q:
            if c == "\\":
                j += 1
            elif c == q:
                q = None
        elif c in "\"'":
            q = c
        elif c in "{[":
            depth += 1
        elif c in "}]":
            depth -= 1
            if depth == 0:
                return src[i:j + 1]
        j += 1
    raise ValueError("unbalanced " + start)


def gd_eval(lit):
    # GDScript `{ key = value }` -> Python `{ "key": value }` (only after { or , so strings stay intact)
    lit = re.sub(r'([{,]\s*)([A-Za-z_]\w*)\s*=\s*', r'\1"\2": ', lit)
    return eval(lit, {"__builtins__": {}}, {"Kit": type("K", (), {"TANK": 0, "WOLF": 1, "ARCHER": 2, "HEALER": 3}),
                                            "M": 1.85, "Color": lambda *a: a, "Vector3": lambda *a: a})


FMT = re.compile(r"%(\.\d+)?[sdif]")


def convert(s):
    if FMT.search(s) is None:
        return s
    n = [0]

    def rep(m):
        # %.1f keeps its precision as a .NET format ("{0:0.0}"); %s and %d become plain {n}
        prec = m.group(1)
        fmt = (":0." + "0" * int(prec[1:])) if prec and m.group(0).endswith("f") and int(prec[1:]) > 0 else ""
        r = "{%d%s}" % (n[0], fmt); n[0] += 1; return r
    s = FMT.sub(rep, s)
    return s.replace("%%", "%")


rows = {}   # key -> [en, tr]


def put(key, en, tr):
    rows[key] = [en or "", tr or ""]


# ---- interface strings (scripts/loc.gd) ------------------------------------------------------------------
loc = gd_eval(block(strip_comments(read(godot + "/scripts/loc.gd")), "const S :="))
en, tr = loc["en"], loc["tr"]
for k in list(en.keys()) + [k for k in tr.keys() if k not in en]:
    e, t = en.get(k, ""), tr.get(k, "")
    if k == "tk_multi":
        for i, (pe, pt) in enumerate(zip(e.split("|"), t.split("|")), 1):
            put("tk_multi_%d" % i, pe, pt)
        continue
    put(k, convert(e), convert(t))

# ---- team, difficulty (scripts/data.gd) --------------------------------------------------------------------
put("team_tengri", "Tengri's Host", "Tengri'nin Ordusu")
put("team_erlik", "Erlik's Horde", "Erlik'in Ordası")
put("side.tengri", "Tengri's Host", "Tengri'nin Ordusu")
put("side.erlik", "Erlik's Horde", "Erlik'in Ordası")

# ---- hero titles and lore (old Unity HeroDb.cs covers all 12 heroes with the current names) ----------------
herodb = read(old_unity + "/Assets/Otuken/Scripts/HeroDb.cs")
for m in re.finditer(r'new Hero \{ Key = "(\w+)".*?Lore = "((?:[^"\\]|\\.)*)",\s*LoreTr = "((?:[^"\\]|\\.)*)"', herodb, re.S):
    key, body = m.group(1), m.group(0)
    title = re.search(r'Title = "((?:[^"\\]|\\.)*)"', body).group(1)
    title_tr = re.search(r'TitleTr = "((?:[^"\\]|\\.)*)"', body).group(1)
    put("hero.%s.title" % key, title, title_tr)
    put("hero.%s.lore" % key, m.group(2).replace('\\"', '"'), m.group(3).replace('\\"', '"'))

# ---- ability texts (abilities_data.gd for 8, old Unity Heroes/*.cs for 4) ----------------------------------
ab = gd_eval(block(strip_comments(read(godot + "/scripts/abilities_data.gd")), "const TEXT :="))
for hero, slots in ab.items():
    for slot, v in slots.items():
        put("ability.%s.%s.name" % (hero, slot), v[0], v[2])
        put("ability.%s.%s.desc" % (hero, slot), v[1], v[3])

S = r'"((?:[^"\\]|\\.)*)"'
for hero, fname in (("bozkurt", "Bozkurt"), ("ulgen", "Ulgen"), ("sahmaran", "Sahmaran"), ("kam", "Kam")):
    src = read(old_unity + "/Assets/Otuken/Scripts/Heroes/%s.cs" % fname)
    for m in re.finditer(r'\["(\w+)"\] = new\[\] \{\s*' + S + r',\s*' + S + r',\s*' + S + r',\s*' + S, src):
        slot, n_en, d_en, n_tr, d_tr = m.groups()
        put("ability.%s.%s.name" % (hero, slot), n_en, n_tr)
        put("ability.%s.%s.desc" % (hero, slot), d_en, d_tr)
    story_en = re.search(r'StoryEn = ' + S, src).group(1)
    story_tr = re.search(r'StoryTr = ' + S, src).group(1)
    put("hero.%s.story" % hero, story_en, story_tr)
    tips_en = re.findall(S, re.search(r'TipsEn = new\[\]\s*\{(.*?)\}', src, re.S).group(1))
    tips_tr = re.findall(S, re.search(r'TipsTr = new\[\]\s*\{(.*?)\}', src, re.S).group(1))
    for i, (a, b) in enumerate(zip(tips_en, tips_tr)):
        put("hero.%s.tip%d" % (hero, i), a, b)

# ---- stories and tips (hero_story.gd) ------------------------------------------------------------------------
st = gd_eval(block(strip_comments(read(godot + "/scripts/hero_story.gd")), "const DATA :="))
for hero, d in st.items():
    put("hero.%s.story" % hero, d["en"][0], d["tr"][0])
    for i, (a, b) in enumerate(zip(d["en"][1], d["tr"][1])):
        put("hero.%s.tip%d" % (hero, i), a, b)

# ---- voice lines (voice_lines.gd): voice.<hero>.<event> -----------------------------------------------------
vl = gd_eval(block(strip_comments(read(godot + "/scripts/voice_lines.gd")), "const TEXT :="))
for hero, evs in vl.items():
    for ev, (e, t) in evs.items():
        put("voice.%s.%s" % (hero, ev), e, t)

# ---- maps and modes (maps.gd) ----------------------------------------------------------------------------------
maps_src = strip_comments(read(godot + "/scripts/maps.gd"))
mode_of = {"control": "control", "ctf": "ctf", "escort": "escort", "deathmatch": "deathmatch", "ffa": "ffa"}
for m in re.finditer(r'key = "(\w+)", mode = "(\w+)",\s*name = \{ tr = ' + S + ', en = ' + S + r' \},\s*mode_name = \{ tr = '
                     + S + ', en = ' + S + r' \},\s*desc = \{\s*tr = ' + S + r',\s*en = ' + S, maps_src):
    key, mode, n_tr, n_en, mn_tr, mn_en, d_tr, d_en = m.groups()
    put("map." + key, n_en, n_tr)
    put("map.%s.desc" % key, d_en, d_tr)
    put("mode." + mode_of.get(mode, mode), mn_en, mn_tr)
# Deathmatch and FFA maps are Ötüken merged with a new key, mode and text (they keep its name).
for m in re.finditer(r'merged\(\{\s*key = "(\w+)", mode = "(\w+)",\s*mode_name = \{ tr = ' + S + ', en = ' + S
                     + r' \},\s*desc = \{\s*tr = ' + S + r',\s*en = ' + S, maps_src):
    key, mode, mn_tr, mn_en, d_tr, d_en = m.groups()
    put("map." + key, rows["map.otuken"][0], rows["map.otuken"][1])
    put("map.%s.desc" % key, d_en, d_tr)
    put("mode." + mode_of.get(mode, mode), mn_en, mn_tr)

# ---- additions for the rebuild (hand-written, reviewed) ----------------------------------------------------------
with open(extra_csv, encoding="utf-8", newline="") as f:
    for r in csv.reader(f):
        if not r or r[0].startswith("#") or r[0] == "key":
            continue
        put(r[0], r[1], r[2] if len(r) > 2 else "")

with open(out_csv, "w", encoding="utf-8", newline="") as f:
    w = csv.writer(f, lineterminator="\n")
    w.writerow(["key", "en", "tr"])
    for k in sorted(rows):
        w.writerow([k] + rows[k])
print(len(rows), "keys")
