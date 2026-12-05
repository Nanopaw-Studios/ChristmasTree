"""Gives the exported bark maps their Unity import settings and links them into Mat_Bark.

Run after exporting from Models/TrunkBark.tcraft and renaming the files to
T_Trunk_Bark_Albedo.png / T_Trunk_Bark_Normal.png. Re-running is safe: an existing .meta
keeps its GUID, so the material link survives.

Settings per map:
  albedo - Default type, sRGB, 2048
  normal - NormalMap type, linear, 2048
Both use Mirror wrap. The sheet does not tile by itself (TextureCraft's wood and voronoi
patterns are not periodic - measured edge deltas 26-33 vs 1.6 between neighbouring pixels)
and URP_TriplanarLit repeats it every 1/_TriplanarScale object units, which is ~40 times up
the 54-unit trunk. Repeat would draw a seam grid; Mirror wraps continuously and, unlike a
wrap-blended or mirrored-tile sheet, keeps the bark asymmetric.

Run from the project root:  python Models/TrunkBark_Import.py
"""

import re
import uuid
from pathlib import Path

TRUNK = Path("Assets/Textures/Trunk")
MAT = Path("Assets/Materials/Mat_Bark.mat")
ALBEDO_TEMPLATE = Path("Assets/Textures/WarehouseDoor/T_WarehouseDoor_Albedo.png.meta")
NORMAL_TEMPLATE = Path("Assets/Textures/WarehouseDoor/T_WarehouseDoor_Normal.png.meta")

SPECS = {
    "T_Trunk_Bark_Albedo.png": dict(template=ALBEDO_TEMPLATE, sRGB=1, texture_type=0),
    "T_Trunk_Bark_Normal.png": dict(template=NORMAL_TEMPLATE, sRGB=0, texture_type=1),
}

TEXTURE_REF = "{fileID: 2800000, guid: %s, type: 3}"


def build_meta(text: str, sRGB: int, texture_type: int, guid: str) -> str:
    text = re.sub(r"guid: [0-9a-f]{32}", f"guid: {guid}", text, count=1)
    text = re.sub(r"sRGBTexture: \d+", f"sRGBTexture: {sRGB}", text)
    text = re.sub(r"^  textureType: \d+", f"  textureType: {texture_type}", text, flags=re.M)
    text = re.sub(r"^    wrapU: \d+", "    wrapU: 2", text, flags=re.M)
    text = re.sub(r"^    wrapV: \d+", "    wrapV: 2", text, flags=re.M)
    text = re.sub(r"^    aniso: \d+", "    aniso: 4", text, flags=re.M)
    text = re.sub(r"^  maxTextureSize: \d+", "  maxTextureSize: 2048", text, flags=re.M)
    return text


def ensure_meta(name: str) -> str:
    png = TRUNK / name
    if not png.exists():
        raise SystemExit(f"missing {png} - export from Models/TrunkBark.tcraft first")
    meta_path = png.with_suffix(".png.meta")
    spec = SPECS[name]

    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8")
        match = re.search(r"guid: ([0-9a-f]{32})", text)
        if not match:
            raise SystemExit(f"{meta_path} has no guid")
        guid = match.group(1)
        text = build_meta(text, spec["sRGB"], spec["texture_type"], guid)
    else:
        guid = uuid.uuid4().hex
        template = spec["template"].read_text(encoding="utf-8")
        text = build_meta(template, spec["sRGB"], spec["texture_type"], guid)

    meta_path.write_text(text, encoding="utf-8")
    return guid


def set_slot(mat: str, slot: str, guid: str) -> tuple[str, int]:
    ref = TEXTURE_REF % guid
    pattern = re.compile(
        r"(- " + slot + r":\n        m_Texture: )(\{fileID: 0\}|\{[^}]*\})")
    return pattern.subn(lambda m: m.group(1) + ref, mat)


def main() -> None:
    albedo = ensure_meta("T_Trunk_Bark_Albedo.png")
    normal = ensure_meta("T_Trunk_Bark_Normal.png")

    text = MAT.read_text(encoding="utf-8")
    for slot, guid in (("_BaseMap", albedo), ("_MainTex", albedo), ("_BumpMap", normal)):
        text, count = set_slot(text, slot, guid)
        if count != 1:
            raise SystemExit(f"{slot}: expected one assignment, replaced {count}")
        print(f"{slot} -> {guid}")
    MAT.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    main()
