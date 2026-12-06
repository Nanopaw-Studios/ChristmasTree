"""Gives the exported needle maps their Unity import settings, builds Mat_PineBackdrop and
points the backdrop pines in the prototype scene at it.

Run after exporting from Models/PineBackdrop.tcraft and renaming the files to
Assets/Textures/Pine/T_PineBackdrop_Albedo.png / T_PineBackdrop_Normal.png.
Re-running is safe: existing .meta files keep their GUID, so the material and scene links
survive.

PineBackdropMesh is saved with placeholder per-triangle UVs (0,0)/(0.5,1)/(1,0), so like the
trunk bark it is textured with a projection rather than a UV sheet: Mat_PineBackdrop uses
URP_TriplanarLit (the shader Mat_Bark uses) with the maps sampled in object space at
_TriplanarScale 0.75, which repeats the needle sheet about four times up the 5.6 unit tree.
The rows keep Mirror wrap for the same reason as the bark: TextureCraft's clouds and streaks
are not periodic (measured edge deltas are far above the neighbouring-pixel delta), so Repeat
would draw a seam grid and Mirror wraps continuously.

Mat_PineBackdrop is a separate material from Mat_PineDark because Mat_PineDark is still used
for the tree's boughs, and FoliageSSS samples UVs - which PineBoughMesh does not have either.
Only renderers whose GameObject is named BackdropPine_* are repointed, so those boughs are
left alone.

Settings per map (1024 sheet, two texture sets' worth of detail fits the backdrop distance):
  albedo - Default type, sRGB
  normal - NormalMap type, linear
Both use Mirror wrap, 4x anisotropy.

Run from the project root:  python Models/PineBackdrop_Import.py
"""

import re
import uuid
from pathlib import Path

PINE = Path("Assets/Textures/Pine")
MAT = Path("Assets/Materials/Mat_PineBackdrop.mat")
MAT_TEMPLATE = Path("Assets/Materials/Mat_Bark.mat")
MAT_TEMPLATE_META = Path("Assets/Materials/Mat_Bark.mat.meta")
SCENE = Path("Assets/Scenes/ChristmasTreePrototype.unity")
FOLDER_META_TEMPLATE = Path("Assets/Textures/Pedastal.meta")
ALBEDO_TEMPLATE = Path("Assets/Textures/Trunk/T_Trunk_Bark_Albedo.png.meta")
NORMAL_TEMPLATE = Path("Assets/Textures/Trunk/T_Trunk_Bark_Normal.png.meta")

# Mat_PineDark, the foliage material the backdrop pines are built with.
PINE_DARK_GUID = "eae53f1b3a9747d4dbe2cd44d9744fc1"
SCENE_PREFIX = "BackdropPine_"

SPECS = {
    "T_PineBackdrop_Albedo.png": dict(template=ALBEDO_TEMPLATE, sRGB=1, texture_type=0),
    "T_PineBackdrop_Normal.png": dict(template=NORMAL_TEMPLATE, sRGB=0, texture_type=1),
}

TEXTURE_REF = "{fileID: 2800000, guid: %s, type: 3}"


def build_meta(text: str, sRGB: int, texture_type: int, guid: str) -> str:
    text = re.sub(r"guid: [0-9a-f]{32}", f"guid: {guid}", text, count=1)
    text = re.sub(r"sRGBTexture: \d+", f"sRGBTexture: {sRGB}", text)
    text = re.sub(r"^  textureType: \d+", f"  textureType: {texture_type}", text, flags=re.M)
    text = re.sub(r"^    wrapU: \d+", "    wrapU: 2", text, flags=re.M)
    text = re.sub(r"^    wrapV: \d+", "    wrapV: 2", text, flags=re.M)
    text = re.sub(r"^    aniso: \d+", "    aniso: 4", text, flags=re.M)
    text = re.sub(r"^  maxTextureSize: \d+", "  maxTextureSize: 1024", text, flags=re.M)
    return text


def ensure_meta(name: str) -> str:
    png = PINE / name
    if not png.exists():
        raise SystemExit(f"missing {png} - export from Models/PineBackdrop.tcraft first")
    meta_path = png.with_suffix(".png.meta")
    spec = SPECS[name]

    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8")
        match = re.search(r"guid: ([0-9a-f]{32})", text)
        if not match:
            raise SystemExit(f"{meta_path} has no guid")
        guid = match.group(1)
    else:
        guid = uuid.uuid4().hex
        text = spec["template"].read_text(encoding="utf-8")

    meta_path.write_text(build_meta(text, spec["sRGB"], spec["texture_type"], guid),
                         encoding="utf-8")
    return guid


def set_slot(mat: str, slot: str, guid: str) -> tuple[str, int]:
    ref = TEXTURE_REF % guid
    pattern = re.compile(
        r"(- " + slot + r":\n        m_Texture: )(\{fileID: 0\}|\{[^}]*\})")
    return pattern.subn(lambda m: m.group(1) + ref, mat)


def set_float(mat: str, name: str, value: str) -> tuple[str, int]:
    pattern = re.compile(r"(?m)^    - " + name + r": [^\n]*$")
    return pattern.subn(f"    - {name}: {value}", mat)


def ensure_path_meta(path: Path, template: Path) -> None:
    meta_path = path.with_name(path.name + ".meta")
    if meta_path.exists():
        return
    text = template.read_text(encoding="utf-8")
    meta_path.write_text(
        re.sub(r"guid: [0-9a-f]{32}", f"guid: {uuid.uuid4().hex}", text, count=1),
        encoding="utf-8")


def build_material(albedo: str, normal: str) -> str:
    meta_path = MAT.with_name(MAT.name + ".meta")
    if meta_path.exists():
        guid = re.search(r"guid: ([0-9a-f]{32})",
                         meta_path.read_text(encoding="utf-8")).group(1)
    else:
        guid = uuid.uuid4().hex
        meta_path.write_text(
            re.sub(r"guid: [0-9a-f]{32}", f"guid: {guid}", count=1,
                   string=MAT_TEMPLATE_META.read_text(encoding="utf-8")),
            encoding="utf-8")

    text = MAT_TEMPLATE.read_text(encoding="utf-8")
    # the template also carries an empty m_Name on its AssetVersion block above the Material
    text = re.sub(r"(?m)^  m_Name: Mat_Bark$", "  m_Name: Mat_PineBackdrop", text, count=1)
    for slot, tex in (("_BaseMap", albedo), ("_BumpMap", normal)):
        text, count = set_slot(text, slot, tex)
        if count != 1:
            raise SystemExit(f"{slot}: expected one assignment, replaced {count}")
    text, _ = set_float(text, "_Smoothness", "0.45")
    text, _ = set_float(text, "_Metallic", "0")
    text, _ = set_float(text, "_TriplanarScale", "0.75")
    text, _ = set_float(text, "_ObjectSpace", "1")
    MAT.write_text(text, encoding="utf-8")
    return guid


def repoint_scene(mat_guid: str) -> int:
    text = SCENE.read_text(encoding="utf-8")
    docs = re.split(r"(?m)(?=^--- !u!)", text)

    names = {}
    for doc in docs:
        head = re.match(r"--- !u!1 &(\d+)", doc)
        if head:
            name = re.search(r"(?m)^  m_Name: (.*)$", doc)
            names[head.group(1)] = name.group(1) if name else ""

    replaced = 0
    for i, doc in enumerate(docs):
        if not doc.startswith("--- !u!23 &") or PINE_DARK_GUID not in doc:
            continue
        owner = re.search(r"m_GameObject: \{fileID: (\d+)\}", doc)
        if not owner or not names.get(owner.group(1), "").startswith(SCENE_PREFIX):
            continue
        docs[i] = doc.replace(PINE_DARK_GUID, mat_guid)
        replaced += 1

    if replaced:
        SCENE.write_text("".join(docs), encoding="utf-8")
    return replaced


def main() -> None:
    PINE.mkdir(parents=True, exist_ok=True)
    ensure_path_meta(PINE, FOLDER_META_TEMPLATE)

    albedo = ensure_meta("T_PineBackdrop_Albedo.png")
    normal = ensure_meta("T_PineBackdrop_Normal.png")
    print(f"albedo -> {albedo}\nnormal -> {normal}")

    mat_guid = build_material(albedo, normal)
    print(f"{MAT} -> {mat_guid}")

    print(f"repointed {repoint_scene(mat_guid)} backdrop pine renderers")


if __name__ == "__main__":
    main()
