"""Removes the global tilt from the exported TrunkMesh bark normal map.

TextureCraft's layered height accumulates across the sheet, so the exported normal decodes
to a mean of about (-0.32, -0.34, 0.85): a constant ~25 degree lean instead of a flat
surface. URP_TriplanarLit blends the three projections of this map into the surface normal,
so that lean shades the whole trunk as if lit from one side, and mirror wrap flips it every
tile. Subtracting the mean tangent here centres the relief without touching its structure.

The map stays in Unity's (OpenGL, +Y up) convention; only the mean is removed and each
normal is renormalised.

Input/output: Assets/Textures/Trunk/T_Trunk_Bark_Normal.png
Run from the project root:  python Models/TrunkBark_Normalise.py
"""

from pathlib import Path

import numpy as np
from PIL import Image

PATH = Path("Assets/Textures/Trunk/T_Trunk_Bark_Normal.png")


def main() -> None:
    raw = np.asarray(Image.open(PATH).convert("RGB")).astype(np.float32) / 255.0
    n = raw * 2.0 - 1.0

    mean_xy = n[:, :, :2].reshape(-1, 2).mean(axis=0)
    n[:, :, :2] -= mean_xy

    length = np.linalg.norm(n, axis=2, keepdims=True)
    n /= np.maximum(length, 1e-5)

    out = np.clip((n + 1.0) * 0.5 * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(out).save(PATH)

    check = np.asarray(Image.open(PATH).convert("RGB")).astype(np.float32) / 255.0 * 2.0 - 1.0
    print("removed mean tangent", mean_xy.round(3))
    print("new mean", check.reshape(-1, 3).mean(axis=0).round(3))
    print("tangent std", check[:, :, :2].reshape(-1, 2).std(axis=0).round(3))


if __name__ == "__main__":
    main()
