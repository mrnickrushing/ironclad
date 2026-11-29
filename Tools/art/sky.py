#!/usr/bin/env python3
"""Ironclad's sky: Poly Haven's "Mpumalanga Veld" pure-sky HDRI (CC0, polyhaven.com), open grassland under a high
broken sky, at 1k: Assets/Resources/Sky/sky.hdr. It is the skybox, the ambient light and the reflections
(ImportRules makes it a cubemap).   python3 -I Tools/art/sky.py
"""
import json
import os
import urllib.request

HDRI = "mpumalanga_veld_puresky"
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Sky", "sky.hdr")
AGENT = {"User-Agent": "ironclad-art"}

files = json.loads(urllib.request.urlopen(urllib.request.Request("https://api.polyhaven.com/files/" + HDRI, headers=AGENT), timeout=60).read())
url = files["hdri"]["1k"]["hdr"]["url"]
with open(OUT, "wb") as f:
    f.write(urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=300).read())
print("sky", HDRI, os.path.getsize(OUT), "bytes")
