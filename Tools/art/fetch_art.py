#!/usr/bin/env python3
"""Fetches Ironclad's free source models into art-src/free (ignored by git); Tools/art/models.py converts them.

  python3 -I Tools/art/fetch_art.py            # everything missing
  python3 -I Tools/art/fetch_art.py credits    # the poly.pizza authors and licences, for CREDITS.md

Two Kenney kits (CC0, kenney.nl) are used only by this game: the train kit and the tower-defence kit. Everything else
is a single model from poly.pizza, CC0 or CC BY only (anything NC, SA or ND is refused), recorded with its author and
licence in art-src/free/props/manifest.json. No model here is shared with another Rushing Technologies game.
"""
import http.cookiejar
import json
import os
import re
import sys
import time
import urllib.request
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FREE = os.path.join(ROOT, "art-src", "free")
PROPS = os.path.join(FREE, "props")
MANIFEST = os.path.join(PROPS, "manifest.json")
AGENT = {"User-Agent": "Mozilla/5.0 (ironclad art fetch)"}

KITS = ["train-kit", "tower-defense-kit"]

# name in art-src/free/props: poly.pizza model id
POLY = {
    # The west: horses, wagons, buildings, the big guns (various authors).
    "horse_a": "5ocnVSh_ZF-", "horse_b": "qvTrSG9pZF", "horse_c": "f0_m8hH9BI9", "horse_d": "2csviMCmO46",
    "horse_e": "F8HAAcLeBL", "horse_f": "2lIMvzwQBV3", "horse_g": "b48xU1GsYOT", "horse_h": "c3lXOu8gooq",
    "wagon_a": "7PGwjkWbUrS", "wagon_b": "136bU5GesHs", "wagon_c": "9J0ma6qneqK", "wagon_d": "8HnKzYQeRYD",
    "west_cart": "7Yhe7Ari-5j", "carriage": "6qE9DrRTExX", "cart": "l7bDe7ak6j", "cowboy": "S8hq7LEXTT",
    "saloon": "82JBTSsWag4", "water_tower": "9JYqZyTiVkU", "water_tower_b": "tMK8bhapAK", "water_tower_c": "WGSUkExDJ4",
    "dynamite": "HvLXdxqAkB", "gatling": "T8ofhRSenf", "big_cannon": "J15vlPVvKK", "windmill": "ctIRaIM3zXu",
    "minecart": "fjvk6xVJ3u3", "town_sign": "VSZubp0ru3",
    # The country and the lineside (Quaternius, CC0).
    "q_tree": "9nvGuZlbpE", "q_tree_broad": "2paAm1ja4w", "q_pine": "79gmlLnweB", "q_pine_tall": "699sFuLCN2",
    "q_saguaro": "HsEJgRLQWX", "q_prickly_pear": "Da39rzd54k", "q_bush": "92EytlU1El",
    "q_flowers": "hfPzQAedOe", "q_boulder": "Z6M4GNkgWt", "q_rocks": "OQvi8PIZ40", "q_rock_tall": "4MUaQTcDdc",
    "q_pillar": "R2UjZAX3By", "q_rock_block": "34W5ymEePk", "q_pillars": "d2VWOdthtR", "q_bluff": "li0YBlBEMz",
    "q_fence": "e02PFKKhbr", "q_stump": "nFvEbUX6LE", "q_logs": "fei4I7FfrJ", "q_tent": "5Q7qIrfDxA",
    "q_bonfire": "Azj9hJwwwG", "q_cannon": "qIAvoaawib", "q_barrel": "ONdghDBByN", "q_crate": "YAghI6GBls",
    "q_chest": "O72u4Drp8k", "q_box": "oTD0P0yGLG", "q_guard_tower": "sbaM8I229r", "q_flag": "FuOkF3WBrx",
    "q_signpost": "lGC5MHYT85",
}


def fetch(url, headers=AGENT, opener=None):
    request = urllib.request.Request(url, headers=headers)
    return (opener.open(request) if opener else urllib.request.urlopen(request, timeout=120)).read()


def kit(name):
    if os.path.isdir(os.path.join(FREE, name)):
        return
    jar = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    page = fetch("https://kenney.nl/assets/" + name, opener=jar).decode("utf-8", "ignore")
    download = re.search(r"data-download-id='([^']+)'", page).group(1)
    referred = dict(AGENT, Referer="https://kenney.nl/assets/" + name)
    url = json.loads(fetch("https://kenney.nl/download-link/" + download, referred, jar))["url"]
    archive = os.path.join(FREE, name + ".zip")
    with open(archive, "wb") as f:
        f.write(fetch(url, referred, jar))
    with zipfile.ZipFile(archive) as z:
        z.extractall(os.path.join(FREE, name))
    os.remove(archive)
    print("kit", name)


def allowed(licence):
    open_licence = licence.startswith("CC0") or licence.replace("-", " ").startswith("CC BY")
    return open_licence and not any(tag in licence for tag in ("NC", "SA", "ND"))


def model(name, pid, manifest):
    if name in manifest and os.path.exists(os.path.join(PROPS, name + ".glb")):
        return
    page = fetch("https://poly.pizza/m/" + pid).decode("utf-8", "ignore")
    glb = re.search(r"https://static\.poly\.pizza/[^\"]+\.glb", page)
    info = re.search(r'"model":(\{.*?"Animated":(?:true|false)\})', page).group(1)

    def field(key):
        found = re.search(r'"%s":"?([^",}]*)' % key, info)
        return found.group(1) if found else ""

    licence = field("Licence")
    if glb is None or not allowed(licence):
        print("refused", name, licence or "no licence", "" if glb else "no glb")
        return
    with open(os.path.join(PROPS, name + ".glb"), "wb") as f:
        f.write(fetch(glb.group(0)))
    author = re.search(r'"Username":"([^"]*)"', info)
    manifest[name] = {"id": pid, "title": field("Title"), "author": author.group(1) if author else "", "licence": licence}
    with open(MANIFEST, "w") as f:
        json.dump(manifest, f, indent=1)
    print("model", name, manifest[name]["title"], "by", manifest[name]["author"], licence)
    time.sleep(0.4)


def credits(manifest):
    grouped = {}
    for entry in manifest.values():
        grouped.setdefault((entry["author"], entry["licence"]), set()).add(entry["title"])
    for (author, licence), titles in sorted(grouped.items()):
        print("- **%s** (%s, poly.pizza): %s." % (author, licence, ", ".join(sorted(titles))))


def main():
    os.makedirs(PROPS, exist_ok=True)
    manifest = json.load(open(MANIFEST)) if os.path.exists(MANIFEST) else {}
    if sys.argv[1:] == ["credits"]:
        credits({k: v for k, v in manifest.items() if k in POLY})
        return
    for name in KITS:
        try:
            kit(name)
        except Exception as e:
            print("FAILED kit", name, e)
    for name, pid in POLY.items():
        try:
            model(name, pid, manifest)
        except Exception as e:
            print("FAILED", name, e)


main()
