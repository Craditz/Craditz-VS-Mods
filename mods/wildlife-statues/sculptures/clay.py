"""Small signed-distance studio. X right, Y up, +Z towards the portrait camera.
Each piece has its own coordinate system, normalized on sampling. Parts may be
turned and posed as a group. The optional finish is used only by the QA world.
"""
from math import cos, sin, radians, pi
import numpy as np


def rotation(tilt=0, yaw=0, roll=0):
    a, b, c = map(radians, (tilt, yaw, roll))
    ca, sa, cb, sb, cc, sc = cos(a), sin(a), cos(b), sin(b), cos(c), sin(c)
    return (np.array([[cb, 0, -sb], [0, 1, 0], [sb, 0, cb]]) @
            np.array([[ca, -sa, 0], [sa, ca, 0], [0, 0, 1]]) @
            np.array([[1, 0, 0], [0, cc, -sc], [0, sc, cc]]))


def triple(r):
    return np.broadcast_to(np.asarray(r, dtype=float), 3)


class Clay:
    def __init__(self, parts=None, offset=(0, 0, 0), axes=None, scale=1):
        self.parts = [] if parts is None else parts
        self.axes = np.eye(3) if axes is None else axes
        self.offset = np.asarray(offset)
        self.scale = scale

    def world(self, p):
        return self.offset + self.axes @ (np.asarray(p) * self.scale)

    def at(self, p, tilt=0, yaw=0, roll=0, scale=1, mirror=False):
        axes = self.axes @ rotation(tilt, yaw, roll)
        if mirror:
            axes[:, 2] *= -1
        return Clay(self.parts, self.world(p), axes, self.scale * scale)

    def egg(self, p, r, tilt=0, yaw=0, roll=0, *, n=2, **kw):
        self.at(p, tilt, yaw, roll).stroke((0, 0, 0), r, (0, 0, 0), r, n, **kw)

    def cut(self, *args, **kw):
        self.egg(*args, cut=True, **kw)

    def path(self, *points, n=2, **kw):
        """Tapered strokes through (x,y,z,radius) controls. Radii may be triples."""
        for a, b in zip(points, points[1:]):
            self.stroke(a[:3], a[3], b[:3], b[3], n, **kw)

    def stroke(self, p, r, q, s, n, *, blend=.36, mat=1, cut=False, paint=False):
        a, b = self.world(p), self.world(q)
        r, s = triple(r) * self.scale, triple(s) * self.scale
        assert min(*r, *s) > 0 and n >= 2
        d = self.axes.T @ (b - a)
        extent = np.abs(self.axes) @ np.maximum(r, s) + self.scale * blend
        self.parts.append((np.minimum(a, b) - extent, np.maximum(a, b) + extent,
                           a, self.axes, d, r, s, n, blend * self.scale, mat, cut, paint))

    def base(self, x, z, w, d, *, h=5, n=2, yaw=0, mat=1):
        """Turned double rim, shallow cove and inset cap."""
        for offset, level, height in ((0, .24, .26), (.95, .50, .18), (.55, .78, .23)):
            self.slab(
                         (x, level*h, z), (w-offset, height*h, d-offset), n, yaw, mat)

    def slab(self, p, r, n, yaw=0, mat=1):
        self.egg(p, r, yaw=yaw, n=n, mat=mat, blend=0)
        self.parts[-1] = self.parts[-1][:7] + (-n,) + self.parts[-1][8:]

    def bounds(self):
        parts = [p for p in self.parts if not (p[-1] or p[-2])]
        return np.min([p[0] for p in parts], axis=0), np.max([p[1] for p in parts], axis=0)

    def sample(self, spacing):
        low, high = self.bounds()
        corner = np.floor(low / spacing).astype(int) - 2
        size = np.ceil(high / spacing).astype(int) + 2 - corner
        field = np.full(size, np.inf, dtype=np.float32)
        material = np.zeros(size, dtype=np.uint8)
        for lo, hi, a, axes, d, r, s, n, blend, mat, cut, paint in self.parts:
            start = np.maximum(0, np.floor(lo / spacing).astype(int) - corner)
            stop = np.minimum(size, np.ceil(hi / spacing).astype(int) - corner)
            if np.any(start >= stop):
                continue
            region = tuple(map(slice, start, stop))
            world = np.ix_(*[((np.arange(i, j) + k + .5) * spacing - x).astype('f')
                             for i, j, k, x in zip(start, stop, corner, a)])
            xyz = [sum(v * float(w) for v, w in zip(world, weights) if abs(w) > 1e-9)
                   for weights in axes.T]
            if np.any(d):
                metric = 1 / (r * s)
                denom = np.dot(d * metric, d)
                t = np.clip(sum(u * float(c) for u, c in zip(xyz, d * metric / denom)), 0, 1)
                xyz = [(u - t * float(c)) / (float(rad) + t * float(diff))
                       for u, c, rad, diff in zip(xyz, d, r, s - r)]
            else:
                xyz = [u / float(rad) for u, rad in zip(xyz, r)]
            x, y, z = xyz
            if n < 0:
                distance = np.maximum((abs(x)**-n + abs(z)**-n)**(-1/n), abs(y)) - 1
            elif n == 2:
                distance = np.sqrt(x*x + y*y + z*z) - 1
            else:
                distance = (abs(x)**n + abs(y)**n + abs(z)**n)**(1/n) - 1
            distance *= float(min(*r, *s))
            existing, colors = field[region], material[region]
            if paint:
                colors[distance <= 0] = mat
            elif cut:
                np.maximum(existing, -distance, out=existing)
            else:
                colors[distance <= existing] = mat
                if blend:
                    rounding = np.maximum(float(blend) - abs(existing - distance), 0)
                    existing[:] = np.minimum(existing, distance) - rounding**2 / float(4*blend)
                else:
                    np.minimum(existing, distance, out=existing)
        material[field > 0] = 0
        assert np.all(material[field <= 0] > 0)
        return trim(material)

    def fire(self, length):
        """Keep the same proportions on all axes. Quantize scale to fit the frame."""
        extent = np.max(np.subtract(*self.bounds()[::-1]))
        trial = self.sample(extent / min(length, 76))
        spacing = extent / min(length, 76) * max(trial.shape) / (length - .6)
        for _ in range(5):
            model = self.sample(spacing)
            actual = max(model.shape)
            if actual <= length and actual >= .95 * length:
                return connect(model)
            spacing *= actual / (length - .6)
        raise ValueError(f"Failed to fit {model.shape} to {length}")


def trim(a):
    selection = []
    for i in range(3):
        where = np.flatnonzero(a.any(axis=tuple(j for j in range(3) if i != j)))
        selection.append(slice(where[0], where[-1] + 1))
    return a[tuple(selection)].copy()


def connect(a):
    """Face connectivity using a union-find on Z runs. Only discard tiny flakes."""
    solid = a > 0
    edges = np.diff(solid.astype('i1'), axis=2, prepend=np.int8(0), append=np.int8(0))
    xs, ys, starts = np.nonzero(edges == 1)
    ends = np.nonzero(edges == -1)[2]
    roots = list(range(len(starts)))

    def root(k):
        while roots[k] != k:
            roots[k] = roots[roots[k]]
            k = roots[k]
        return k

    rows = {}
    for i, (x, y, z, stop) in enumerate(zip(xs.tolist(), ys.tolist(), starts.tolist(), ends.tolist())):
        for row in ((x-1, y), (x, y-1)):
            for start2, end2, j in rows.get(row, ()):
                if z < end2 and stop > start2:
                    roots[root(i)] = root(j)
        rows.setdefault((x, y), []).append((z, stop, i))
    ids = np.array([root(i) for i in range(len(starts))])
    counts = np.bincount(ids, weights=ends-starts)
    main = counts.argmax()
    if np.sum(counts) - counts[main] > max(6, counts[main] / 1200):
        raise ValueError(f"Detached parts: {sorted(map(int, counts[counts>0]), reverse=True)[:10]} in {a.shape}")
    for i in np.flatnonzero(ids != main):
        a[xs[i], ys[i], starts[i]:ends[i]] = 0
    return trim(a)
