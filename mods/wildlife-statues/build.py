"""Build original Statue Shaper sculptures and their exposed voxel surfaces."""

from collections import deque
import gzip
from itertools import product
from hashlib import sha256
import json
from pathlib import Path
import struct
from zipfile import ZIP_DEFLATED, ZipFile

import numpy as np


ROOT = Path(__file__).resolve().parent
OUTPUT = ROOT / "output"
RESOLUTION = 16
AUTHOR = "Craditz"


class Sculpture:
    def __init__(self, grid):
        self.x, self.y, self.z = grid
        self.field = np.full(np.broadcast_shapes(*(a.shape for a in grid)), np.inf)

    def ellipsoid(self, center, radii, pitch=0, roll=0):
        x, y, z = (axis - offset for axis, offset in zip((self.x, self.y, self.z), center))
        if pitch:
            c, s = np.cos(pitch), np.sin(pitch)
            y, z = c * y + s * z, -s * y + c * z
        if roll:
            c, s = np.cos(roll), np.sin(roll)
            x, y = c * x + s * y, -s * x + c * y
        rx, ry, rz = radii
        return (np.sqrt((x / rx) ** 2 + (y / ry) ** 2 + (z / rz) ** 2) - 1) * min(radii)

    def join(self, distance, blend):
        if blend == 0:
            self.field = np.minimum(self.field, distance)
            return
        overlap = np.maximum(blend - np.abs(self.field - distance), 0)
        self.field = np.minimum(self.field, distance) - overlap ** 2 / (4 * blend)

    def form(self, center, radii, *, pitch=0, roll=0, blend=.04):
        self.join(self.ellipsoid(center, radii, pitch, roll), blend)

    def sweep(self, controls, *, blend=.035):
        """Join a tapered brush, limb or ear through successive cross-sections."""
        field = np.full(self.field.shape, np.inf)
        for first, last in zip(controls, controls[1:]):
            a, ra = map(np.asarray, first)
            b, rb = map(np.asarray, last)
            length = np.linalg.norm(b - a)
            steps = max(2, int(np.ceil(length / .020)))
            for t in np.linspace(0, 1, steps):
                distance = self.ellipsoid(a + t * (b - a), ra + t * (rb - ra))
                np.minimum(field, distance, out=field)
        self.join(field, blend)

    def recess(self, center, radii, *, pitch=0, roll=0):
        self.field = np.maximum(self.field, -self.ellipsoid(center, radii, pitch, roll))

    def plinth(self, width, depth, z=0):
        for y, height, rx, rz in ((.028, .030, width, depth),
                                 (.076, .024, width - .034, depth - .034)):
            edge = np.sqrt((self.x / rx) ** 2 + ((self.z - z) / rz) ** 2) - 1
            slab = np.maximum(edge * min(rx, rz), np.abs(self.y - y) - height)
            self.join(slab, 0)


def fox(s):
    s.plinth(.55, .58, -.03)
    s.form((-.04, .34, .17), (.27, .265, .275))
    s.form((-.05, .54, .045), (.215, .33, .22), pitch=-.35, blend=.07)
    s.form((-.06, .705, -.118), (.175, .235, .165), pitch=-.36, blend=.06)
    for side in (-1, 1):
        s.form((side * .143 - .05, .246, .185), (.15, .154, .21), blend=.055)
        s.sweep([((side * .095 - .05, .47, -.095), (.083, .125, .086)),
                 ((side * .096 - .05, .235, -.185), (.056, .10, .061)),
                 ((side * .102 - .05, .131, -.227), (.070, .055, .109))])
        s.form((side * .117 - .052, .806, -.172), (.110, .094, .133),
               pitch=.19, blend=.03)
    s.form((-.055, .878, -.208), (.172, .152, .177), pitch=-.18)
    s.sweep([((-.055, .855, -.27), (.117, .089, .11)),
             ((-.051, .815, -.377), (.077, .059, .075)),
             ((-.048, .818, -.442), (.046, .034, .045))], blend=.042)
    for side in (-1, 1):
        s.sweep([((side * .103 - .056, .96, -.173), (.084, .065, .070)),
                 ((side * .138 - .056, 1.065, -.168), (.050, .064, .047)),
                 ((side * .157 - .056, 1.146, -.155), (.016, .021, .017))], blend=.027)
        s.recess((side * .148 - .055, 1.059, -.212), (.028, .066, .023),
                 roll=-side * .29)
        s.recess((side * .127 - .055, .878, -.31), (.032, .026, .037), pitch=-.36)
    s.sweep([((.105, .323, .325), (.104, .105, .103)),
             ((.274, .251, .321), (.128, .144, .145)),
             ((.377, .224, .182), (.122, .123, .153)),
             ((.372, .183, -.02), (.126, .108, .153)),
             ((.287, .158, -.208), (.126, .086, .149)),
             ((.133, .15, -.337), (.110, .077, .114)),
             ((-.030, .148, -.373), (.087, .057, .071)),
             ((-.174, .140, -.354), (.029, .030, .031))])


def wolf(s):
    s.plinth(.38, .77, .09)
    s.form((0, .57, .06), (.205, .205, .365), pitch=.10)
    s.form((0, .596, -.232), (.219, .225, .23), pitch=-.2, blend=.075)
    s.form((0, .53, .325), (.184, .181, .196), blend=.075)
    s.sweep([((0, .618, -.211), (.195, .200, .170)),
             ((0, .775, -.307), (.157, .173, .151)),
             ((0, .927, -.354), (.118, .149, .122))], blend=.065)
    s.form((0, .986, -.361), (.137, .123, .132), pitch=.78)
    # The open jaw has separate lips and a recessed mouth behind their tips.
    s.sweep([((0, 1.007, -.409), (.092, .080, .088)),
             ((0, 1.122, -.469), (.061, .065, .054)),
             ((0, 1.169, -.495), (.057, .041, .040))], blend=.026)
    s.sweep([((0, .968, -.414), (.091, .066, .079)),
             ((0, 1.022, -.510), (.059, .051, .062)),
             ((0, 1.075, -.563), (.047, .026, .043))], blend=.018)
    s.recess((0, 1.102, -.520), (.106, .030, .071), pitch=.81)
    for side in (-1, 1):
        s.sweep([((side * .092, .981, -.280), (.057, .064, .066)),
                 ((side * .117, 1.022, -.214), (.028, .041, .043)),
                 ((side * .124, 1.052, -.172), (.016, .017, .019))], blend=.023)
        s.recess((side * .106, 1.034, -.414), (.029, .025, .035), pitch=.45)
        stance = side * .055
        s.sweep([((side * .131, .546, -.238 + stance), (.099, .15, .106)),
                 ((side * .139, .366, -.241 + stance), (.058, .104, .063)),
                 ((side * .144, .174, -.289 + stance), (.047, .10, .054)),
                 ((side * .144, .131, -.337 + stance), (.072, .055, .096))], blend=.045)
        s.sweep([((side * .119, .494, .315 + stance), (.109, .141, .117)),
                 ((side * .138, .366, .268 + stance), (.077, .101, .076)),
                 ((side * .154, .242, .392 + stance), (.053, .080, .053)),
                 ((side * .154, .132, .349 + stance), (.065, .053, .096))], blend=.045)
    s.sweep([((0, .555, .437), (.092, .106, .103)),
             ((.046, .457, .564), (.091, .116, .085)),
             ((.117, .331, .670), (.078, .121, .086)),
             ((.150, .222, .717), (.055, .079, .069)),
             ((.146, .186, .748), (.022, .029, .031))])


def hare(s):
    s.plinth(.41, .46)
    s.form((0, .370, .105), (.233, .279, .245), pitch=-.28)
    s.form((0, .525, -.064), (.177, .190, .185), pitch=-.35, blend=.051)
    s.form((0, .655, -.198), (.134, .136, .155), pitch=-.22)
    s.form((0, .621, -.292), (.103, .071, .102), pitch=-.13)
    s.form((0, .289, .308), (.099, .104, .103), pitch=.3)
    for side in (-1, 1):
        s.form((side * .150, .258, .096), (.138, .150, .189), pitch=.25)
        s.form((side * .171, .141, .012), (.075, .066, .174))
        s.sweep([((side * .083, .449, -.124), (.062, .104, .065)),
                 ((side * .086, .237, -.193), (.048, .095, .050)),
                 ((side * .088, .134, -.227), (.058, .052, .082))])
        tip = 1.146 if side < 0 else 1.071
        s.sweep([((side * .067, .744, -.125), (.062, .060, .058)),
                 ((side * .104, .916, -.097), (.062, .087, .049)),
                 ((side * .148, tip - .06, -.073), (.049, .075, .036)),
                 ((side * .161, tip, -.061), (.021, .025, .021))], blend=.026)
        s.recess((side * .132, tip - .12, -.119), (.029, .102, .023),
                 roll=-side * .245)
        s.recess((side * .117, .681, -.254), (.033, .027, .033))


def sample_sculpture(model, density):
    limits = (np.arange(-density, density), np.arange(int(1.28 * density)),
              np.arange(-density, density))
    sculpture = Sculpture(np.ix_(*((axis + .5) / density for axis in limits)))
    model(sculpture)
    solid = sculpture.field <= 0
    points = np.argwhere(solid)
    low, high = points.min(axis=0), points.max(axis=0)
    cropped = solid[tuple(slice(a, b + 1) for a, b in zip(low, high))]
    return cropped, low + np.array([-density, 0, -density])


def voxelize(model, density):
    return sample_sculpture(model, density)[0]


def clean_voxel_tips(solid):
    occupied = {tuple(p) for p in np.argwhere(solid)}
    count = len(occupied)
    # Start at the integral plinth. Only tiny, corner-touching sampling artifacts
    # may be discarded. Any detached part of the sculpture is a build error.
    start = next(p for p in occupied if p[1] == 0)
    occupied.remove(start)
    frontier = deque([start])
    neighbors = ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))
    while frontier:
        x, y, z = frontier.popleft()
        for dx, dy, dz in neighbors:
            p = x + dx, y + dy, z + dz
            if p in occupied:
                occupied.remove(p)
                frontier.append(p)
    if len(occupied) > max(4, count // 400):
        raise ValueError(f"Found {len(occupied)} disconnected voxels out of {count}")
    for point in occupied:
        solid[point] = False


def encode_blueprint(name, solid):
    size = tuple((n + RESOLUTION - 1) // RESOLUTION for n in solid.shape)
    cells = np.zeros(tuple(n * RESOLUTION for n in size), dtype=bool)
    cells[tuple(slice(n) for n in solid.shape)] = solid
    reconstructed = np.zeros_like(cells)
    blocks = []
    for x, y, z in product(*(range(n) for n in size)):
        bounds = tuple(slice(i * RESOLUTION, (i + 1) * RESOLUTION) for i in (x, y, z))
        cell = cells[bounds]
        if not cell.any():
            continue
        # CBP iterates X first, then Z, then Y.
        flat = cell.transpose(1, 2, 0).ravel()
        cuts = np.flatnonzero(flat[1:] != flat[:-1]) + 1
        bounds1d = np.r_[0, cuts, len(flat)]
        rle = np.column_stack((np.diff(bounds1d), flat[bounds1d[:-1]])).ravel().tolist()
        blocks.append({"block": {"x": x, "y": y, "z": z}, "rle": rle})
        rebuilt = np.repeat(rle[1::2], rle[::2]).reshape((RESOLUTION,) * 3)
        reconstructed[bounds] = rebuilt.transpose(2, 0, 1)
    np.testing.assert_array_equal(reconstructed, cells)
    payload = {"format": "cbp", "version": 1, "name": name, "author": AUTHOR,
               "gridResolution": RESOLUTION, "size": dict(zip("xyz", size)),
               "origin": "min", "blocks": blocks}
    return gzip.compress(json.dumps(payload, separators=(",", ":")).encode(), mtime=0), size


FACES = (
    ((-1, 0, 0), ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0))),
    ((1, 0, 0), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))),
    ((0, -1, 0), ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))),
    ((0, 1, 0), ((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0))),
    ((0, 0, -1), ((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0))),
    ((0, 0, 1), ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1))),
)


def export_surface(path, solid):
    vertices = {}
    faces = []
    for direction, corners in FACES:
        neighbor = np.roll(solid, tuple(-n for n in direction), axis=(0, 1, 2))
        edge = tuple((-1 if n > 0 else 0) if n else slice(None) for n in direction)
        neighbor[edge] = False
        for x, y, z in np.argwhere(solid & ~neighbor):
            corners_at_voxel = ((x + dx, y + dy, z + dz) for dx, dy, dz in corners)
            faces.append(tuple(vertices.setdefault(p, len(vertices)) for p in corners_at_voxel))
    with path.open("wb") as out:
        header = f"""ply
format binary_little_endian 1.0
element vertex {len(vertices)}
property float x
property float y
property float z
element face {len(faces)}
property list uchar int vertex_indices
end_header
"""
        out.write(header.encode("ascii"))
        w, _, d = solid.shape
        for x, y, z in vertices:
            out.write(struct.pack("<3f", (x - w / 2) / 16, -((z - d / 2) / 16), y / 16))
        for face in faces:
            out.write(struct.pack("<B4i", 4, *face))


def catalogue(archive, metadata, manifest):
    from sculptures.catalogue import designs, FRAMES, LABELS, LIMITS, SECTIONS
    from sculptures.studio import name, sample
    DIR=OUTPUT/'sacred-grove'
    DIR.mkdir(exist_ok=True)
    from qa.studies import proof
    import io
    import base64
    from sculptures.catalogue import INLAYS

    listings = ["# The Sacred Grove", "",
                "Each entry lists the rectangular frame dimensions X × Y × Z in blocks. "
                "Stone counts refer to occupied cells after carving. The controller occupies an additional spot beside the frame.", "",
                "| Design | Small · Plain | Medium · Braced | Large · Monument | Colossal · Colossus |",
                "| --- | --- | --- | --- | --- |"]
    rows, colors, shapes = {}, {}, {}
    for module, work, tier, span in designs():
        key = name(work, tier)
        full_name = f"{work.title} ({LABELS[tier]})"
        a = sample(module, work, tier, span)
        solid = (a > 0)
        signature = (a.shape,sha256(np.packbits(solid)).digest())
        assert signature not in shapes,(key,shapes.get(signature))
        shapes[signature]=key
        data, (x,y,z) = encode_blueprint(full_name, solid)
        cells = len(json.loads(gzip.decompress(data))['blocks'])
        assert max(x,y,z) <= LIMITS[tier] and x*z <= LIMITS[tier]**2
        assert len(data) < 8388608 and key not in manifest
        archive.writestr(f"assets/{metadata['modid']}/chiselblueprints/{key}.cbp", data)
        manifest[key] = dict(name=full_name, blocks=[x,y,z], voxels=int(solid.sum()), cells=cells,
                             section=SECTIONS[module], frame=FRAMES[tier], dimensions=a.shape,
                             camera=[work.az,work.el], slug=work.slug, title=work.title)
        row = rows.setdefault((module,work.title), ['—']*4)
        row[tier] = f"{x}×{y}×{z} ({cells})"
        if tier==2 and work.slug in INLAYS:
            colors[key] = dict(Palette=['rockpolished-'+c for c in INLAYS[work.slug]],
                               Specimens={key:dict(Size=list(a.shape),
                                                   Voxels=base64.b64encode(a.transpose(1,2,0).tobytes()).decode())})
        if tier==2 and work.slug=='nine':
            icon = io.BytesIO()
            proof(a, 5, 11, 256, 256).save(icon, format="PNG")
            archive.writestr("modicon.png", icon.getvalue())
        if tier==3:
            print(work.title, '·', ' / '.join(row), flush=True)
    last = None
    for (module,title), row in rows.items():
        if module != last:
            listings.append(f"| **{SECTIONS[module]}** | | | | |")
            last = module
        listings.append('| '+' | '.join([title]+row)+' |')
    listings += ["", "## Original six", ""]
    for key,info in list(manifest.items())[:6]:
        listings.append("- "+info['name']+" · "+"×".join(map(str,info['blocks'])))
    md = '\n'.join(listings)+'\n'
    archive.writestr("CATALOGUE.md", md)
    (DIR / "CATALOGUE.md").write_text(md, encoding="utf-8")
    (DIR / "inlays.json").write_text(json.dumps(colors, separators=(',',':')))


def main():
    OUTPUT.mkdir(exist_ok=True)
    metadata = json.loads((ROOT / "modinfo.json").read_text(encoding="utf-8"))
    pack = OUTPUT / f"WildlifeStatues_v{metadata['version']}.zip"
    manifest = {}
    with ZipFile(pack, "w", ZIP_DEFLATED) as archive:
        archive.write(ROOT / "modinfo.json", "modinfo.json")
        archive.write(ROOT / "README.md", "README.md")
        for slug, title, model, tabletop in (("fox", "Seated Fox", fox, 22),
                                              ("wolf", "Howling Wolf", wolf, 20),
                                              ("hare", "Alert Hare", hare, 24)):
            for variant, density, tier in (("tabletop", tabletop, 2), ("monument", 39, 4)):
                key = f"{slug}-{variant}"
                name = f"{title} ({variant.title()})"
                solid = voxelize(model, density)
                try:
                    clean_voxel_tips(solid)
                except ValueError as exc:
                    raise ValueError(f"{name}: {exc}") from exc
                cbp, size = encode_blueprint(name, solid)
                if max(size) > tier:
                    raise ValueError(f"{name} needs {size}, exceeds tier {tier}")
                archive.writestr(f"assets/{metadata['modid']}/chiselblueprints/{key}.cbp", cbp)
                export_surface(OUTPUT / f"{key}.ply", solid)
                manifest[key] = {"name": name, "blocks": size, "voxels": int(solid.sum())}
                print(f"{name}: {size}, {solid.sum():,} voxels", flush=True)
        catalogue(archive,metadata,manifest)
    with ZipFile(pack) as archive:
        names = archive.namelist()
        assert "modinfo.json" in names and archive.testzip() is None
        assert len(names) == len({n.replace('\\','/').casefold() for n in names})
        assert all("\\" not in n for n in names)
        assert json.loads(archive.read("modinfo.json")) == metadata
        assert sum(n.endswith(".cbp") for n in names) == len(manifest) == 1111
        assert len(set(v["name"] for v in manifest.values()))==len(manifest)
        previous = OUTPUT / "WildlifeStatues_v0.2.0-pre.1.zip"
        if previous.exists():
            with ZipFile(previous) as old:
                for n in old.namelist():
                    if n.endswith(".cbp"):
                        assert gzip.decompress(old.read(n)) == gzip.decompress(archive.read(n)), n
    (OUTPUT / "sacred-grove" / "blueprints.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(pack, sha256(pack.read_bytes()).hexdigest())


if __name__ == "__main__":
    import subprocess
    import sys
    raise SystemExit(subprocess.call([sys.executable, str(ROOT / "expansion/make.py"), "build"]))
