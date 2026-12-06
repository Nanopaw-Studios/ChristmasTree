"""Authoring mesh for the PineBackdropMesh needle texture.

Geometry is copied exactly from Assets/Editor/ProceduralMeshFactory.CreatePineBackdropMesh:
four branch whorls, each a ring of drooping branch tips alternating with pulled-in notches.
The mesh itself is saved with per-face UVs from the factory, but the game material
(URP_TriplanarLit) ignores UVs, so this OBJ repeats the geometry with a clean conical sheet
for authoring, previewing and exporting: U runs around the tier, V from the branch tips (0)
up to the apex (1).

Usage:
    python Models/PineBackdrop_AuthoringMesh.py            # sheet maps once over each tier
    python Models/PineBackdrop_AuthoringMesh.py --tiled    # one sheet per branch
"""

import math
import sys

# (y_bottom, y_top, radius, branches, droop) - the four AddBranchTier calls, in order
TIERS = [
    (0.95, 2.95, 1.58, 7, 0.30),
    (2.10, 4.35, 1.26, 7, 0.30),
    (3.45, 5.60, 0.90, 7, 0.30),
    (0.30, 1.20, 0.46, 6, 0.45),
]

TILED = "--tiled" in sys.argv

verts = []   # (x, y, z)
uvs = []     # (u, v)
faces = []   # [(vi, ...), ...] per face


def add_v(p, uv):
    verts.append(p)
    uvs.append(uv)
    return len(verts) - 1


for y_bot, y_top, radius, branches, droop in TIERS:
    height = y_top - y_bot
    apex = (0.0, y_top, 0.0)
    tip_y = y_bot - height * droop
    notch_y = y_bot + height * 0.22
    cap_center = (0.0, (tip_y + notch_y) * 0.5, 0.0)
    repeats_u = float(branches) if TILED else 1.0

    for i in range(branches):
        a_tip0 = i / branches * math.tau
        a_tip1 = (i + 1) / branches * math.tau
        a_notch = (i + 0.5) / branches * math.tau

        u_tip0 = i / branches * repeats_u
        u_tip1 = (i + 1) / branches * repeats_u
        u_notch = (i + 0.5) / branches * repeats_u

        tip_r = radius * 1.06
        notch_r = radius * 0.55
        tip0 = (math.cos(a_tip0) * tip_r, tip_y, math.sin(a_tip0) * tip_r)
        tip1 = (math.cos(a_tip1) * tip_r, tip_y, math.sin(a_tip1) * tip_r)
        notch = (math.cos(a_notch) * notch_r, notch_y, math.sin(a_notch) * notch_r)

        # sides: apex / notch / tip0, then apex / tip1 / notch
        ia = add_v(apex, ((u_tip0 + u_notch) * 0.5, 1.0))
        i0 = add_v(tip0, (u_tip0, 0.0))
        i1 = add_v(notch, (u_notch, 0.18))
        faces.append([ia, i1, i0])

        ia = add_v(apex, ((u_notch + u_tip1) * 0.5, 1.0))
        i1 = add_v(tip1, (u_tip1, 0.0))
        i0 = add_v(notch, (u_notch, 0.18))
        faces.append([ia, i1, i0])

        # underside: parked in the same 0.02 UV corner as the factory does
        ic = add_v(cap_center, (0.02, 0.02))
        i0 = add_v(tip0, (u_tip0, 0.02))
        i1 = add_v(notch, (u_notch, 0.02))
        faces.append([ic, i0, i1])

        ic = add_v(cap_center, (0.02, 0.02))
        i0 = add_v(notch, (u_notch, 0.02))
        i1 = add_v(tip1, (u_tip1, 0.02))
        faces.append([ic, i0, i1])

out = ["# PineBackdropMesh authoring mesh - geometry from ProceduralMeshFactory.CreatePineBackdropMesh",
       f"# conical UVs per branch whorl, repeats u={1.0 if not TILED else 'branches'}; undersides parked in a 0.02 corner",
       "o PineBackdrop"]
for x, y, z in verts:
    out.append(f"v {x:.6f} {y:.6f} {z:.6f}")
for u, v in uvs:
    out.append(f"vt {u:.6f} {v:.6f}")
for f in faces:
    out.append("f " + " ".join(f"{i + 1}/{i + 1}" for i in f))

path = "Models/PineBackdrop_AuthoringMesh_tiled.obj" if TILED else "Models/PineBackdrop_AuthoringMesh.obj"
with open(path, "w", encoding="ascii") as fh:
    fh.write("\n".join(out) + "\n")

print(f"{path}: vertices={len(verts)} triangles={len(faces)}")
