"""Authoring mesh for the TrunkMesh bark texture.

Geometry is copied exactly from Assets/Editor/ProceduralMeshFactory.CreateTrunkMesh
(12 sides, 8 rings, height 54, radius 3.8 -> 0.9, flat-shaded quads + 12-gon caps).

TrunkMesh itself is saved with placeholder per-triangle UVs (0,0)/(0.5,1)/(1,0), so it
cannot carry a texture. This OBJ keeps the same vertices but maps the sides cylindrically
so a tileable bark sheet can be authored, previewed and exported. The game material
(URP_TriplanarLit) samples bark with object-space triplanar projection, which ignores UVs
entirely, so these only exist to give the texture a clean 0..1 sheet.

Usage:
    python Models/TrunkBark_AuthoringMesh.py            # sheet maps once over the trunk
    python Models/TrunkBark_AuthoringMesh.py --tiled    # UVs repeat at game density
"""

import math
import sys

SIDES = 12
RINGS = 8
HEIGHT = 54.0
BASE_RADIUS = 3.8
TOP_RADIUS = 0.9

TILED = "--tiled" in sys.argv
REPEATS_U = float(SIDES) if TILED else 1.0   # one sheet per facet, like the game
REPEATS_V = HEIGHT if TILED else 1.0         # one sheet per object-space unit

verts = []   # (x, y, z)
uvs = []     # (u, v)
faces = []   # [(vi, ti), ...] per face


def add_v(p, uv):
    verts.append(p)
    uvs.append(uv)
    return len(verts) - 1


def add_tri(a, b, c):
    faces.append([a, b, c])


# --- sides: quads split into two triangles, exactly as AddQuadFlat does --------------
for r in range(RINGS):
    t0 = r / RINGS
    t1 = (r + 1) / RINGS
    y0 = t0 * HEIGHT
    y1 = t1 * HEIGHT
    r0 = BASE_RADIUS + (TOP_RADIUS - BASE_RADIUS) * t0
    r1 = BASE_RADIUS + (TOP_RADIUS - BASE_RADIUS) * t1

    for s in range(SIDES):
        a0 = s / SIDES * math.tau
        a1 = (s + 1) / SIDES * math.tau
        u0 = s / SIDES * REPEATS_U
        u1 = (s + 1) / SIDES * REPEATS_U
        v0 = t0 * REPEATS_V
        v1 = t1 * REPEATS_V

        p00 = (math.cos(a0) * r0, y0, math.sin(a0) * r0)
        p10 = (math.cos(a1) * r0, y0, math.sin(a1) * r0)
        p01 = (math.cos(a0) * r1, y1, math.sin(a0) * r1)
        p11 = (math.cos(a1) * r1, y1, math.sin(a1) * r1)

        i00 = add_v(p00, (u0, v0))
        i01 = add_v(p01, (u0, v1))
        i11 = add_v(p11, (u1, v1))
        i10 = add_v(p10, (u1, v0))

        # AddTriFlat(a, b, c) then AddTriFlat(a, c, d) with a=p00 b=p01 c=p11 d=p10
        add_tri(i00, i01, i11)
        add_tri(i00, i11, i10)

# --- caps: kept so the silhouette matches, parked in a tiny UV corner -----------------
CAP_UV = 0.02
CAP_UV_SIZE = 0.02

top_center = add_v((0.0, HEIGHT, 0.0), (CAP_UV, CAP_UV))
bot_center = add_v((0.0, 0.0, 0.0), (CAP_UV, CAP_UV))

for s in range(SIDES):
    a0 = s / SIDES * math.tau
    a1 = (s + 1) / SIDES * math.tau
    cuv = lambda a: (CAP_UV + math.cos(a) * CAP_UV_SIZE * 0.5,
                     CAP_UV + math.sin(a) * CAP_UV_SIZE * 0.5)
    # top: center, a1, a0
    it1 = add_v((math.cos(a1) * TOP_RADIUS, HEIGHT, math.sin(a1) * TOP_RADIUS), cuv(a1))
    it0 = add_v((math.cos(a0) * TOP_RADIUS, HEIGHT, math.sin(a0) * TOP_RADIUS), cuv(a0))
    add_tri(top_center, it1, it0)
    # bottom: center, a0, a1
    ib0 = add_v((math.cos(a0) * BASE_RADIUS, 0.0, math.sin(a0) * BASE_RADIUS), cuv(a0))
    ib1 = add_v((math.cos(a1) * BASE_RADIUS, 0.0, math.sin(a1) * BASE_RADIUS), cuv(a1))
    add_tri(bot_center, ib0, ib1)

out = ["# TrunkMesh authoring mesh - geometry from ProceduralMeshFactory.CreateTrunkMesh",
       f"# cylindrical UVs, repeats u={REPEATS_U:g} v={REPEATS_V:g}; caps parked in a 0.02 corner",
       "o TrunkBark"]
for x, y, z in verts:
    out.append(f"v {x:.6f} {y:.6f} {z:.6f}")
for u, v in uvs:
    out.append(f"vt {u:.6f} {v:.6f}")
for f in faces:
    out.append("f " + " ".join(f"{i + 1}/{i + 1}" for i in f))

path = "Models/TrunkBark_AuthoringMesh_tiled.obj" if TILED else "Models/TrunkBark_AuthoringMesh.obj"
with open(path, "w", encoding="ascii") as fh:
    fh.write("\n".join(out) + "\n")

print(f"{path}: vertices={len(verts)} triangles={len(faces)}")
