"""Builds Models/Elf.tcraft, Models/Elf_Textures/ and the preview renders from the elf mesh.

The elf (Assets/Models/elf@T-Pose.fbx) has ten material slots and no UVs, so TextureCraft's
importer makes ten texture sets with an automatic unwrap. This script drives a headless
TextureCraft session to lay out the same stylised material treatment on every set, then exports
Unity-ready maps.

Art direction (docs/GDDv0.4.md, low-poly stylised North Pole): a pine-green felt coat, a festive
red hat and cream shearling trim, saddle-leather belt with a brass buckle, oatmeal knit socks
with red rings, dark leather boots with settled snow. Surfaces are kept soft and low-frequency
like the other assets in Models/ (see Pedastal_Preview.png): fine noise for the cloth grain, a
leather grain on the belt and boots, a baked-AO multiply for contact shadow and a vertical light
gradient to settle the forms. Everything except the brass buckle and the eyes is given a matte
roughness (0.93-0.99) so the felt, fleece and knit read like the painted props instead of
catching a plastic sheen; the buckle stays metal and the eyes keep a small highlight. Snow is the
Direction generator at a tight level, so only the up-facing shelf of the hat, shoulders and boot
toes get dusted.

Layers per set, bottom to top:
  Base - <material>        colour / roughness / height fill with its procedural pattern
  Pattern                  the sock rings (multiplied) and the skin's mittens, see below
  Shading - Baked AO       the baked AO map multiplied into albedo (contact shadow)
  Light - Top Gradient     a baked vertical gradient multiplied into albedo (grounds the form)
  Snow                     Direction-generator snow on Body, Hat and Shoes
The albedo keeps that painted-in AO on purpose; the exported Occlusion map is there for engines
that want the shadow in the occlusion slot instead, so dial one of the two back if both are used.

The sock rings are not a procedural: UV projection would jog the stripes at every chart edge and
the cylindrical projection turns them into a barber pole, so they are computed from the baked
position map (world height) into a white sheet with red bands and multiplied over the knit, which
keeps the knit's own colour and grain. The GDD's gloved hands come from the same map: the Skin
set holds the face and both hands, and the hands are the only Skin texels beyond 15% of the arm
span from the middle, so Elf_Skin_Gloves.png paints a red mitten with a cream cuff there and
leaves the face alone. The AO and gradient sheets are generated the same way, from the baked
ambientOcclusion and position maps.

The renderer's height strength is set per set in main(); it is not stored in the project file, so
the values there are the ones to edit if the cloth grain needs to be stronger or softer.

Texture budget per set (a 1,812-triangle character): Body and Hat 1024, Belt/Accent/Skin/Socks/
Shoes 512, BeltGold/Eyes/HatEnd 256. Baked mesh maps are 512 (three maps per set), which keeps
the .tcraft around 35 MB; the exported PNGs are about 7 MB.

The ten material slots become ten texture sets and therefore ten draw calls for 1,812
triangles. That is the mesh's own material split: merging it into two atlases (garment +
accessories) would need the FBX re-authored, not just a different texture project.

Run from the project root:  python Models/Elf_Build.py
Needs texturecraft-cli on PATH (or in Program Files/TextureCraft), Pillow and numpy.
Re-running rebuilds the project from scratch and overwrites Models/Elf.tcraft and Elf_Textures/.
"""

import base64
import glob
import json
import os
import shutil
import socket
import subprocess
import tempfile
import time
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
os.chdir(ROOT)

MESH = "Assets/Models/elf@T-Pose.fbx"
PROJECT = "Models/Elf.tcraft"
TEXTURES = "Models/Elf_Textures"
WORK = Path("Models/_elf_work")
PORT = 7792
SETS = ["Body", "Belt", "Accent", "Skin", "BeltGold", "Eyes", "Hat", "HatEnd", "Socks", "Shoes"]
SET = {name: i for i, name in enumerate(SETS)}

RESOLUTIONS = [("Body", 1024), ("Hat", 1024), ("Belt", 512), ("Accent", 512), ("Skin", 512),
               ("Socks", 512), ("Shoes", 512), ("BeltGold", 256), ("Eyes", 256), ("HatEnd", 256)]
BAKE_MAPS = ["normal", "worldNormal", "ambientOcclusion", "position"]
HEIGHT_STRENGTH = [("Body", 0.12), ("Hat", 0.12), ("Accent", 0.3), ("Socks", 0.14),
                   ("Belt", 0.35), ("Shoes", 0.35), ("BeltGold", 0.35),
                   ("Skin", 0.15), ("Eyes", 0.0), ("HatEnd", 0.45)]
CAMERAS = {
    "Hero": (28, 8, 4.2, [0, 0.92, 0], 30),
    "Front": (0, 4, 4.4, [0, 0.92, 0], 32),
    "Back": (180, 6, 4.4, [0, 0.92, 0], 32),
    "Head": (14, 2, 2.0, [0, 1.28, 0], 30),
    "Legs": (6, -2, 1.7, [0, 0.3, 0], 32),
}

# --- TextureCraft control channel -------------------------------------------------------------


def find_cli():
    found = shutil.which("texturecraft-cli")
    if found:
        return found
    for candidate in (r"C:\Program Files\TextureCraft\texturecraft-cli.exe",
                      "/Applications/TextureCraft.app/Contents/MacOS/texturecraft-cli"):
        if os.path.exists(candidate):
            return candidate
    raise SystemExit("texturecraft-cli not found on PATH")


class Session:
    """A headless `texturecraft-cli serve` session, started and stopped by this script."""

    def __init__(self, ports=(PORT, PORT + 1, PORT + 2)):
        self.proc = None
        for port in ports:
            try:
                self._start(port)
                return
            except BaseException:
                self._stop()
        raise SystemExit("no free port for the TextureCraft session")

    def _start(self, port):
        self.port = port
        token_path = Path(tempfile.gettempdir()) / f"texturecraft-control-{port}.token"
        token_path.unlink(missing_ok=True)       # a stale token from an earlier run must not be read
        self.proc = subprocess.Popen(
            [find_cli(), "serve", "--port", str(port), "--read-root", str(ROOT),
             "--write-root", str(ROOT)],
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        for _ in range(100):
            if token_path.exists() or self.proc.poll() is not None:
                break
            time.sleep(0.1)
        else:
            raise SystemExit("the TextureCraft session did not come up")
        self.id = 0
        for _ in range(100):
            try:
                self.sock = socket.create_connection(("127.0.0.1", port), timeout=600)
                break
            except OSError:
                time.sleep(0.1)
        else:
            raise SystemExit("could not connect to the TextureCraft session")
        self.stream = self.sock.makefile("rw")
        self.call("auth", {"token": token_path.read_text().strip()})

    def call(self, method, params=None):
        self.id += 1
        self.stream.write(json.dumps({"id": self.id, "method": method,
                                      "params": params or {}}) + "\n")
        self.stream.flush()
        while True:
            line = self.stream.readline()
            if not line:
                raise RuntimeError("TextureCraft closed the connection")
            reply = json.loads(line)
            if reply.get("id") == self.id:
                if not reply.get("ok"):
                    raise RuntimeError(f"{method}: {reply.get('error')}")
                return reply.get("result")

    def run(self, command, **params):
        return self.call("command.run", {"id": command, "params": params})

    def export(self, params):
        return self.call("textures.export", params)

    def render(self, path, yaw, pitch, size=1100):
        result = self.call("render", {"view": "3d", "width": size, "height": size,
                                      "yaw": yaw, "pitch": pitch})
        Path(path).write_bytes(base64.b64decode(result["png"]))

    def _stop(self):
        if self.proc is not None:
            self.proc.terminate()
            self.proc.wait(timeout=20)
            self.proc = None

    def close(self):
        try:
            self.stream.close()
            self.sock.close()
        finally:
            self._stop()


# --- generator layers -------------------------------------------------------------------------


class Builder:
    def __init__(self, session):
        self.tc = session

    def layer(self, part, name, color=None, roughness=None, metallic=None):
        self.tc.run("textureSet.select", ts=SET[part])
        return self.tc.run("layer.add.fill", name=name, color=color,
                           roughness=roughness, metallic=metallic)["layer"]

    def chan(self, layer, channel, **kwargs):
        self.tc.run("layer.fill.set", layer=layer, channel=channel, **kwargs)

    def albedo_only(self, layer, mode, opacity):
        self.tc.run("layer.blend", layer=layer, channel="baseColor", mode=mode, opacity=opacity)
        for channel in ("metallic", "roughness", "normal", "height"):
            self.tc.run("layer.blend", layer=layer, channel=channel, enabled=False)

    def image_layer(self, part, name, image, mode="Multiply", opacity=1.0):
        self.tc.run("textureSet.select", ts=SET[part])
        layer = self.tc.run("layer.add.image", name=image, channel="baseColor")["layer"]
        self.tc.run("layer.rename", layer=layer, name=name)
        self.albedo_only(layer, mode, opacity)
        return layer

    def shading(self, part, ao=None, light=None):
        """The baked contact-shadow and vertical-light sheets multiplied into albedo."""
        if ao is not None:
            self.image_layer(part, "Shading - Baked AO", f"Elf_{part}_AO.png", opacity=ao)
        if light is not None:
            self.image_layer(part, "Light - Top Gradient", f"Elf_{part}_Light.png", opacity=light)

    def snow(self, part, color, opacity, level, softness, noise):
        self.tc.run("textureSet.select", ts=SET[part])
        layer = self.tc.run("layer.add.fill", name="Snow - Settled Dusting", color=color,
                            roughness=0.95)["layer"]
        self.tc.run("mask.add.black", layer=layer)
        self.tc.run("layer.select", layer=layer, target="mask")
        self.tc.run("effect.add.generator", generator="direction", level=level,
                    softness=softness, noise=noise)
        self.albedo_only(layer, "Normal", opacity)

    # --- one function per texture set ---------------------------------------------------------

    def body(self):
        wool = self.layer("Body", "Base - Pine Wool", "#336f45", roughness=0.97)
        self.chan(wool, "baseColor", procedural="Fine noise", scale=10, contrast=0.3,
                  low="#24503a", high="#356e46", seed=4)
        self.chan(wool, "height", procedural="Fine noise", scale=16, contrast=0.35,
                  low=0.0, high=0.08, seed=4)
        self.chan(wool, "roughness", procedural="Fine noise", scale=4, contrast=0.15,
                  low=0.93, high=0.98, seed=2)
        self.shading("Body", ao=0.35, light=0.35)
        self.snow("Body", "#f2f8f8", 0.35, 0.15, 0.26, 0.55)

    def belt(self):
        base = self.layer("Belt", "Base - Saddle Leather", "#4a3222", roughness=0.72)
        self.chan(base, "baseColor", procedural="Leather grain", scale=10, contrast=0.5,
                  low="#3d2a1c", high="#583c28", seed=7)
        self.chan(base, "height", procedural="Leather grain", scale=10, contrast=0.7,
                  low=0.0, high=0.5, seed=7)
        self.shading("Belt", ao=0.5, light=0.25)

    def accent(self):
        fur = self.layer("Accent", "Base - Cream Shearling", "#f4ecda", roughness=0.98)
        self.chan(fur, "baseColor", procedural="Clouds", scale=9, contrast=0.22,
                  low="#eee4d1", high="#fdf8ee", seed=12)
        self.chan(fur, "height", procedural="Fine noise", scale=12, contrast=0.4,
                  low=0.0, high=0.15, seed=12)
        self.shading("Accent", ao=0.15, light=0.12)

    def skin(self):
        skin = self.layer("Skin", "Base - Warm Skin", "#f0c09b", roughness=0.72)
        self.chan(skin, "baseColor", procedural="Fine noise", scale=6, contrast=0.12,
                  low="#eab78f", high="#f6c9a6", seed=5)
        self.chan(skin, "height", procedural="Pores", scale=12, contrast=0.4,
                  low=0.0, high=0.025, seed=5)
        # the GDD asks for gloved hands; the mittens are painted onto the hand texels only
        self.image_layer("Skin", "Pattern - Red Mittens", "Elf_Skin_Gloves.png",
                         mode="Normal", opacity=1.0)
        self.shading("Skin", ao=0.08, light=0.18)

    def belt_gold(self):
        gold = self.layer("BeltGold", "Base - Brass Buckle", "#c9993c", roughness=0.34,
                          metallic=1.0)
        self.chan(gold, "baseColor", procedural="Hammered", scale=16, contrast=0.35,
                  low="#ab7d2c", high="#dcb45e", seed=9)
        self.chan(gold, "roughness", procedural="Hammered", scale=22, contrast=0.5,
                  low=0.26, high=0.46, seed=9)
        self.shading("BeltGold", ao=0.5)

    def eyes(self):
        self.layer("Eyes", "Base - Dark Eye", "#1e1714", roughness=0.35)

    def hat(self):
        wool = self.layer("Hat", "Base - Festive Red Wool", "#b82f28", roughness=0.97)
        self.chan(wool, "baseColor", procedural="Fine noise", scale=12, contrast=0.28,
                  low="#9d221e", high="#c23a30", seed=6)
        self.chan(wool, "height", procedural="Fine noise", scale=18, contrast=0.35,
                  low=0.0, high=0.08, seed=6)
        self.chan(wool, "roughness", procedural="Fine noise", scale=4, contrast=0.15,
                  low=0.94, high=0.99, seed=6)
        self.shading("Hat", ao=0.35, light=0.3)
        self.snow("Hat", "#f6fbfb", 1.0, 0.13, 0.12, 0.45)

    def hatend(self):
        pom = self.layer("HatEnd", "Base - Winter Pom", "#f4eee1", roughness=0.99)
        self.chan(pom, "baseColor", procedural="Clouds", scale=20, contrast=0.5,
                  low="#dcd2be", high="#fbf6ec", seed=14)
        self.chan(pom, "height", procedural="Clouds", scale=12, contrast=0.55,
                  low=0.0, high=0.5, seed=14)
        self.shading("HatEnd", ao=0.26)

    def socks(self):
        knit = self.layer("Socks", "Base - Oatmeal Knit", "#e6d9bf", roughness=0.97)
        self.chan(knit, "baseColor", procedural="Fine noise", scale=12, contrast=0.35,
                  low="#d5c6a9", high="#f2e8d3", seed=8)
        self.chan(knit, "height", procedural="Fine noise", scale=14, contrast=0.4,
                  low=0.0, high=0.12, seed=8)
        # rings come from the baked position map, so they stay level across every UV chart;
        # the sheet is white with red bands so it multiplies over the knit instead of replacing it
        self.image_layer("Socks", "Pattern - Red Rings", "Elf_Socks_Rings.png",
                         mode="Multiply", opacity=1.0)
        self.shading("Socks", ao=0.45, light=0.25)

    def shoes(self):
        boot = self.layer("Shoes", "Base - Dark Boot Leather", "#4d3224", roughness=0.68)
        self.chan(boot, "baseColor", procedural="Leather grain", scale=9, contrast=0.5,
                  low="#3e281c", high="#5d3d2b", seed=11)
        self.chan(boot, "height", procedural="Leather grain", scale=9, contrast=0.7,
                  low=0.0, high=0.5, seed=11)
        self.shading("Shoes", ao=0.45, light=0.2)
        self.snow("Shoes", "#f2f8f8", 0.85, 0.15, 0.18, 0.45)

    def build(self):
        for name in ("body", "belt", "accent", "skin", "belt_gold", "eyes", "hat", "hatend",
                     "socks", "shoes"):
            getattr(self, name)()


# --- mask sheets ------------------------------------------------------------------------------


def read_map(name, map_name, channel=0):
    return np.asarray(Image.open(WORK / "mesh" / f"mesh_{name}_{map_name}.png")
                      .convert("RGB"))[:, :, channel].astype(np.float32) / 255


def smoothstep(low, high, value):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def save_mask(path, array):
    Image.fromarray((np.clip(array, 0, 1) * 255).astype(np.uint8)).save(path)


def make_masks():
    """AO and vertical-light sheets for every set, the sock rings and the mittens."""
    out = WORK / "masks"
    out.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(7)

    for name in SETS:
        save_mask(out / f"Elf_{name}_AO.png", read_map(name, "ambientOcclusion"))
        height = read_map(name, "position", 1)
        low, high = np.percentile(height, 2), np.percentile(height, 98)
        save_mask(out / f"Elf_{name}_Light.png", 0.72 + 0.28 * smoothstep(low, high, height))

    # sock rings: bands of world height, so they stay level whichever UV chart a texel lands on
    height = read_map("Socks", "position", 1)
    low, high = np.percentile(height, 2), np.percentile(height, 98)
    t = (height - low) / (high - low)
    wobble = (np.asarray(Image.fromarray((rng.random((6, 6)) * 255).astype(np.uint8))
                         .resize(height.shape[::-1], Image.BICUBIC)).astype(np.float32) / 255
              - 0.5) * 0.03
    rings = smoothstep(0.40, 0.60, 0.5 + 0.5 * np.sin(2 * np.pi * (t * 6.0 + 0.18) + wobble))
    white = np.ones(3, np.float32)
    band = np.array([0.69, 0.17, 0.19], np.float32)   # multiplies the knit cream down to the band red
    colour = white[None, None, :] * (1 - rings[:, :, None]) + band[None, None, :] * rings[:, :, None]
    dither = (rng.random(height.shape) - 0.5) * 0.02
    Image.fromarray((np.clip(colour + dither[:, :, None], 0, 1) * 255).astype(np.uint8)).save(
        out / "Elf_Socks_Rings.png")

    # mittens: the Skin set is the face and both hands, and the hands are the texels beyond 15%
    # of the arm span from the middle (the head and ears sit between 0.15 and 0.85 of the bounds)
    x = read_map("Skin", "position", 0)
    hand = np.maximum(smoothstep(0.185, 0.145, x), smoothstep(0.815, 0.855, x))
    reach = np.maximum(0.15 - x, x - 0.85)           # 0 at the wrist, growing toward the fingers
    cuff = hand * smoothstep(0.010, 0.020, reach) * (1 - smoothstep(0.034, 0.044, reach))
    mitten = hand * smoothstep(0.034, 0.044, reach)
    skin = np.array([0.94, 0.75, 0.61], np.float32)
    red = np.array([0.64, 0.13, 0.11], np.float32)
    cream = np.array([0.94, 0.89, 0.80], np.float32)
    colour = (skin[None, None, :] * (1 - hand[:, :, None])
              + red[None, None, :] * mitten[:, :, None]
              + cream[None, None, :] * cuff[:, :, None])
    Image.fromarray((np.clip(colour, 0, 1) * 255).astype(np.uint8)).save(
        out / "Elf_Skin_Gloves.png")


# --- output -----------------------------------------------------------------------------------


def export_maps(session):
    """Export the Unity maps to a staging folder, check them, then swap them into place."""
    staging = WORK / "export"
    export = session.export({"dir": str(staging).replace("\\", "/"),
                             "preset": "Unity Standard (Metallic Smoothness)",
                             "ts": "all", "format": "png"})
    if len(export["files"]) != 4 * len(SETS):
        raise SystemExit(f"export returned {len(export['files'])} maps, "
                         f"expected {4 * len(SETS)}")
    os.makedirs(TEXTURES, exist_ok=True)
    for png in glob.glob(f"{TEXTURES}/*.png"):
        os.remove(png)
    for png in glob.glob(str(staging / "mesh_*.png")):
        shutil.copyfile(png, os.path.join(TEXTURES,
                                          os.path.basename(png).replace("mesh_", "", 1)))
    print(f"exported {len(export['files'])} maps")


def write_previews(session):
    """Hero shot plus a 2x2 turnaround, rendered from the saved project's own lighting."""
    views = [(28, 8, "hero"), (0, 4, "front"), (90, 4, "side"), (180, 6, "back")]
    render_dir = Path(tempfile.mkdtemp(prefix="elf-render-"))
    try:
        tiles = []
        for yaw, pitch, tag in views:
            path = render_dir / f"{tag}.png"
            session.render(path, yaw, pitch)
            tiles.append(Image.open(path).convert("RGB").resize((600, 600), Image.LANCZOS))
        tiles[0].resize((900, 900), Image.LANCZOS).save("Models/Elf_Preview.png", optimize=True)
        sheet = Image.new("RGB", (1200, 1200))
        for index, tile in enumerate(tiles):
            sheet.paste(tile, ((index % 2) * 600, (index // 2) * 600))
        sheet.save("Models/Elf_Preview_Turnaround.png", optimize=True)
    finally:
        shutil.rmtree(render_dir)
    print("wrote Models/Elf_Preview.png and Elf_Preview_Turnaround.png")


def main():
    if WORK.exists():
        shutil.rmtree(WORK)
    WORK.mkdir(parents=True)

    session = None
    try:
        session = Session()
        tc = session

        session.call("project.open", {"path": MESH})
        for name, resolution in RESOLUTIONS:
            tc.run("textureSet.resolution", ts=SET[name], resolution=resolution)
            tc.run("textureSet.rename", ts=SET[name], name=name)

        # bake the maps the generators and the mask sheets read
        tc.run("bake.settings", ts="all", maps=BAKE_MAPS, resolution=512)
        for name, _ in RESOLUTIONS:
            tc.run("bake.run", ts=SET[name], resolution=512)
        baked = session.export({"dir": str(WORK / "mesh").replace("\\", "/"),
                                 "preset": "Mesh maps", "ts": "all",
                                 "format": "png", "bitDepth": 8})
        print(f"baked {len(baked['files'])} mesh maps")

        make_masks()
        for path in sorted(glob.glob(str(WORK / "masks" / "*.png"))):
            session.call("resource.import", {"path": path.replace("\\", "/")})
        # the position map was only needed to generate the sheets
        for index in range(len(SETS)):
            tc.run("textureSet.meshMap.clear", ts=index, map="position")

        # heights are read by the renderer as a normal-detail strength
        for name, strength in HEIGHT_STRENGTH:
            tc.run("textureSet.settings", ts=SET[name], heightStrength=strength)

        Builder(session).build()

        for index in range(len(SETS)):
            tc.run("textureSet.select", ts=index)
            for layer in tc.run("layer.list", ts=index):
                if layer["kind"] == "paint" and not layer.get("painted"):
                    tc.run("layer.remove", layer=layer["id"])

        tc.run("display.set", shadows=True, postEffects=True, aoIntensity=0.8, bloom=0.03,
               toneMapping="aces", exposure=0.05, blur=0.8, grain=0.02, vignette=0.15)
        for name, (yaw, pitch, distance, target, fov) in CAMERAS.items():
            tc.run("camera.set", yaw=yaw, pitch=pitch, distance=distance, target=target, fov=fov)
            tc.run("camera.add", name=name)
        tc.run("camera.select", name="Hero")
        tc.run("file.removeUnused")

        print(session.call("project.save", {"path": PROJECT}))

        export_maps(session)
        write_previews(session)
    finally:
        if session is not None:
            session.close()
        shutil.rmtree(WORK, ignore_errors=True)


if __name__ == "__main__":
    main()
