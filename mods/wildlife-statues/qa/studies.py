"""Orthographic workbench proofs of raw voxel designs, before ZIP packaging."""
from pathlib import Path
import sys
import time
from math import radians, cos, sin
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
from sculptures.clay import Clay

OUT = ROOT / "output" / "stone-garden" / "studies"
PAPER = (26, 34, 39)


def proof(a, az=24, elev=16, width=490, height=400, palette=None):
    # Painter's algorithm over visible exterior faces with per-face edge shading.
    a = np.pad(a, 3)
    t, p = radians(az), radians(elev)
    camera = np.array([[cos(t), 0, -sin(t)], [sin(t)*sin(p), -cos(p), cos(t)*sin(p)],
                       [sin(t)*cos(p), sin(p), cos(t)*cos(p)]])
    occ = (a != 0)
    fog = np.zeros_like(a, dtype='f')
    for i in range(-2, 3):
        for j in range(-2, 3):
            for k in range(-2, 3):
                fog += np.roll(occ, (i, j, k), axis=(0, 1, 2)) / (9 + i*i + j*j + k*k)
    polys, lights, labels = [], [], []
    for axis, brightness in enumerate((.72 if camera[2, 0] > 0 else .91, 1, .84)):
        side = 1 if camera[2, axis] > 0 else -1
        normals = np.eye(3)[axis] * side
        indices = np.argwhere(occ & ~np.roll(occ, -side, axis=axis))
        if palette is not None:
            labels.append(a[tuple(indices.T)])
        along = np.delete(np.eye(3), axis, 0)
        offset = np.array([[-1, -1], [1, -1], [1, 1], [-1, 1]]) @ along
        corners = indices[:, None, :] + (offset + normals) / 2
        polys.append(corners @ camera.T)
        darkness = np.roll(fog, -side, axis=axis)[tuple(indices.T)]
        lights.append(brightness * np.clip(1.39 - .162 * darkness, .32, 1.09))
    polygons = np.concatenate(polys)
    light = np.concatenate(lights)
    order = np.argsort(polygons[:, :, 2].mean(axis=1))
    vertices = polygons[order, :, :2]
    scale = 2
    center = np.array([width, height])
    bmin, bmax = vertices.min(axis=(0, 1)), vertices.max(axis=(0, 1))
    vertices = ((vertices - (bmin+bmax)/2) * min((center - 19)/(bmax-bmin)) + center/2) * scale
    image = Image.new('RGB', (width*scale, height*scale), PAPER)
    draw = ImageDraw.Draw(image)
    base = [231, 213, 180] if palette is None else np.asarray(palette)[np.concatenate(labels)[order]]
    colors = np.clip(light[order, None] * base + [2, 7, 14], 0, 255).astype('uint8')
    for poly, color in zip(vertices.reshape((-1, 8)).tolist(), colors.tolist()):
        draw.polygon(poly, fill=tuple(color))
    return image.resize((width, height), Image.Resampling.LANCZOS)


def work(module, names, sizes, angles):
    import importlib
    library = importlib.import_module("sculptures." + module)
    if not names:
        names = library.WORKS
    w, h = 420, 340
    for name in names:
        start = time.monotonic()
        s = Clay()
        getattr(library, name)(s)
        board = Image.new('RGB', (w * len(angles), (h + 32)*len(sizes)), PAPER)
        draw = ImageDraw.Draw(board)
        for i, length in enumerate(sizes):
            try:
                a = s.fire(length)
            except ValueError as err:
                print(name, length, err, flush=True)
                a = s.sample(max(np.subtract(*s.bounds()[::-1]))/(length+1))
            print(name, length, a.shape, (a>0).sum(), round(time.monotonic()-start, 2), flush=True)
            for j, pair in enumerate(angles):
                board.paste(proof(a, *pair, w, h), (j*w, i*(h+32)))
            draw.text((13, i*(h+32)+h+1), f"{name.upper()}   /   {a.shape}   /   {(a>0).sum():,} voxels", font=ImageFont.truetype("segoeui.ttf", 17), fill=(239, 219, 181))
        board.save(OUT / f"{name}.png")


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("module")
    parser.add_argument("names", nargs="*")
    parser.add_argument("--sizes", type=int, nargs='+', default=[32, 112])
    parser.add_argument("--angles", nargs='+', default=["22,17", "-47,12", "129,23"])
    args = parser.parse_args()
    work(args.module, args.names, args.sizes, [tuple(map(float, a.split(','))) for a in args.angles])
