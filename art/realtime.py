"""Real-time test scene: one car and one building, exported for the MonoGame test, plus Blender reference renders.

Run:  Blender -b -P realtime.py -- --export DIR [--refs DIR]
      Blender -b -P realtime.py -- --export DIR --pieces LIST [--buildings DIR]      the city's pieces that DIR does not have yet
                                                    buildings: a folder of name.py files, whose build(name, width, depth) builds the piece "name";
                                                    the size comes from the name.txt beside it
Writes DIR/<model>.mesh: solid triangles with the materials of materials.txt, and the edges that can become outlines. MeshFile.cs reads it.
"""
import argparse
import importlib.util
import math
import os
import struct
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import kit
import bars
import bigcity
import cars
import countryside
import freight
import hubs
import japan
import loads
import planes
from japan import Site, raised, zakkyo
from kit import GLOW, MATERIALS, PALETTE, Mesh, camera, car, collection, look, reset, sky

OUTLINE = {"cars": (0, True), "carparts": (0, False), "buildings": (1.3, True), "props": (1.6, True), "rails": (.7, False),
           "towers": (1.0, False), "trees": (-1.6, False), "people": (1.5, True), "street": (1.5, False)}     # width (negative: leaf-colored ink; 0: a car, see CarInside in Cel.fx), creases and borders: as in kit.look
CREASE = math.radians(40)
VIEWS = {"close": ((-5.4, -9.0, 2.2), (-.4, -4.3, .8)), "middle": ((-15, -29, 6.5), (1, -3, 6.2)), "far": ((-62, -112, 22), (0, 0, 9))}

# remember how far each decal floats above its surface, so the game can keep it in front at a distance
_panel, _build, _flat, _text = Mesh.panel, Mesh.build, Site.flat, Site.text


def mark(mesh, first, lift):
    for f in range(first, len(mesh.f)):
        mesh.__dict__.setdefault("lifts", {})[f] = lift


def panel(self, quad, uv, mat, lift=0.012):
    _panel(self, quad, uv, mat, lift)
    mark(self, len(self.f) - 1, lift)


def flat(self, *a, **k):
    n = len(self.m.f)
    _flat(self, *a, **k)
    mark(self.m, n, .012)


def text(self, *a, **k):
    n = len(self.t.f)
    _text(self, *a, **k)
    mark(self.t, n, .012)


def build(self, *a, **k):
    ob = _build(self, *a, **k)
    if getattr(self, "lifts", None):
        at = ob.data.attributes.new("lift", "FLOAT", "FACE")
        for f, v in self.lifts.items():
            at.data[f].value = v
    return ob


Mesh.panel, Mesh.build, Site.flat, Site.text = panel, build, flat, text


def scene():
    raised.append((-200, -2.6, 200, 13, .14))
    plane = Mesh()
    for i in range(-20, 20):                     # in pieces: one huge face has too little depth precision once clipped
        for j in range(-20, 20):
            x, y = i * 200, j * 200
            plane.face([(x, y, 0), (x + 200, y, 0), (x + 200, y + 200, 0), (x, y + 200, 0)], "road")
    plane.build("plane", "ground")
    s = Mesh()
    s.box((0, 5.3, .07), (400, 15.4, .14), "sidewalk")
    s.box((0, -2.55, .075), (400, .16, .15), "curb")
    paint = [(x, y, x + 20, y + .15) for x in range(-200, 200, 20) for y in (-3.15, -10.2)]
    paint += [(x, -6.7, x + 2, -6.55) for x in range(-200, 200, 5) if not 4 <= x <= 9]
    paint += [(5.2, -10 + i * .95, 8.6, -9.55 + i * .95) for i in range(7)]
    for x0, y0, x1, y1 in paint:
        s.face([(x0, y0, .012), (x1, y0, .012), (x1, y1, .012), (x0, y1, .012)], "paint")
        mark(s, len(s.f) - 1, .03)
    s.build("strip", "ground")
    zakkyo("building", (0, 0, 0), 7, 5.6, 9, "wall_mint", "book", ("本", "学習塾", "カラオケ", "旅行"), 1)
    car("car", (0, 0, 0), 0, "red")
    sky()
    eye = Vector((0, -260, 2.5))                 # where the game stands. The pale discs go farther back and grow, so they look the
    clouds = bpy.data.objects["clouds"].data     # same but don't flicker through the white ones
    for p in clouds.polygons:
        if clouds.materials[p.material_index].name == "cloud_low":
            for v in p.vertices:
                clouds.vertices[v].co = eye + (clouds.vertices[v].co - eye) * 1.03


def entry(name):
    """How a model names a material: as materials.txt does. One that isn't there, as those of people, is written as its three colors."""
    colors = (GLOW[name],) * 3 if name in GLOW else PALETTE[name]
    return name if MATERIALS.get(name) == colors else " ".join(colors)


SAME = .003                                      # meters: faces closer than this lie in one plane


def common(a, b):
    """Area that two triangles of a plane share."""
    side = lambda p, q, r: (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    out = a
    for k in range(3):
        p, q, cut = b[k], b[(k + 1) % 3], []
        for r, t in zip(out, out[1:] + out[:1]):
            x, y = side(p, q, r), side(p, q, t)
            if x >= 0:
                cut.append(r)
            if (x >= 0) != (y >= 0):
                cut.append((r[0] + (t[0] - r[0]) * x / (x - y), r[1] + (t[1] - r[1]) * x / (x - y)))
        out = cut
        if len(out) < 3:
            return 0
    return sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(out, out[1:] + out[:1])) / 2


def separate(meshes):
    """Lift for every face, by (mesh, polygon). Where two faces of different colors lie in one plane, neither is in front, and they
    flicker: the one that was built later gets a lift above the other."""
    faces, points, planes = [], [], {}
    for o, (me, M) in enumerate(meshes):
        for t in me.loop_triangles:
            p = np.array([M @ me.vertices[v].co for v in t.vertices])
            n = np.cross(p[1] - p[0], p[2] - p[0])
            size = np.linalg.norm(n)
            if size < 1e-8:
                continue
            n /= size
            planes.setdefault(tuple(np.round(n * 200).astype(int)), []).append((float(n @ p[0]), len(faces)))
            faces.append(((o, t.polygon_index), me.materials[t.material_index].name.split(".")[0], n))
            points.append(p)
    lift = {}
    for o, (me, _) in enumerate(meshes):
        given = me.attributes.get("lift")
        for p in me.polygons:
            lift[o, p.index] = given.data[p.index].value if given else 0
    over = set()                                 # (a face, one of the earlier ones in its plane)
    for at in planes.values():
        at.sort()
        n = faces[at[0][1]][2]
        u = np.cross(n, (0, 0, 1) if abs(n[2]) < .9 else (1, 0, 0))
        u /= np.linalg.norm(u)
        flat = {i: [(float(p @ u), float(p @ np.cross(n, u))) for p in points[i]] for _, i in at}
        for a, (d, i) in enumerate(at):
            for e, j in at[a + 1:]:
                if e - d > SAME:
                    break
                if faces[i][1] != faces[j][1] and common(flat[i], flat[j]) > 1e-4:
                    over.add((max(faces[i][0], faces[j][0]), min(faces[i][0], faces[j][0])))
    for later, earlier in sorted(over):          # in the order they were built, so a lift passes on to what lies on top of it
        lift[later] = max(lift[later], lift[earlier] + SAME)
    return lift


def buried(me):
    """
    The faces and edges of trees that nobody can see, because they lie inside another clump of the same tree: faces by number, edges by their ends. A tree of a wood starts at
    its trunk, the only part that goes into the ground, and the game gives each its own size.
    """
    spots, spot = {}, []
    for v in me.vertices:
        spot.append(spots.setdefault(tuple(round(x, 4) for x in v.co), len(spots)))
    parent = list(range(len(spots)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for p in me.polygons:
        for a in p.vertices:
            parent[find(spot[a])] = find(spot[p.vertices[0]])
    parts = {}
    for p in me.polygons:
        parts.setdefault(find(spot[p.vertices[0]]), []).append(p)
    solids, tree = {}, 0
    for key, faces in parts.items():
        low, high = [[f(me.vertices[v].co[i] for p in faces for v in p.vertices) for i in range(3)] for f in (min, max)]
        tree += low[2] < 0
        sides = {}
        for p in faces:
            for a, b in p.edge_keys:
                if spot[a] != spot[b]:
                    e = frozenset((spot[a], spot[b]))
                    sides[e] = sides.get(e, 0) + 1
        closed = all(n == 2 for n in sides.values())
        solids[key] = tree, low, high, BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(p.vertices) for p in faces]) if closed else None

    def inside(q, solid):
        _, low, high, shape = solid
        if any(not low[i] < q[i] < high[i] for i in range(3)) or shape.find_nearest(q)[3] < .01:
            return False
        way, at, times = Vector((.31, .17, .93)).normalized(), q, 0
        while (hit := shape.ray_cast(at, way))[0] is not None:
            at, times = hit[0] + way * 1e-4, times + 1
        return times % 2 == 1

    def hidden(key, points):
        return any(k != key and s[3] and s[0] == solids[key][0] and all(inside(q, s) for q in points) for k, s in solids.items())
    faces, edges = set(), set()
    for key, own in parts.items():
        for p in own:
            c = [me.vertices[v].co for v in p.vertices]
            middle = sum(c, Vector()) / len(c)
            points = c + [middle] + [a.lerp(b, t) for a, b in zip(c, c[1:] + c[:1]) for t in (.25, .5, .75)] + [a.lerp(middle, .5) for a in c]
            if hidden(key, points):
                faces.add(p.index)
            for a, b in p.edge_keys:
                a_, b_ = me.vertices[a].co, me.vertices[b].co
                if (a, b) not in edges and hidden(key, [a_.lerp(b_, t / 6) for t in range(7)]):
                    edges.add((a, b))
    return faces, edges


TREES = "tree", "grove", "woods", "cedars", "bamboo", "crown"


def export(path, objects, slots={}):
    """slots: material -> 1..3. The game may repaint those per copy. (end of an object's name, material) -> 1..3 is for that object alone, see kit.coat."""
    dg = bpy.context.evaluated_depsgraph_get()
    verts, index, used, edges = {}, [], {}, []
    evaluated = [ob.evaluated_get(dg).to_mesh() for ob in objects]
    for me in evaluated:
        me.calc_loop_triangles()
    lifts = separate([(me, ob.matrix_world) for me, ob in zip(evaluated, objects)])
    for o, ob in enumerate(objects):
        ev, me = ob.evaluated_get(dg), evaluated[o]
        M = ob.matrix_world
        R = M.to_3x3()
        names = [m.name for m in me.materials]
        no_faces, no_edges = buried(me) if os.path.basename(path)[:-5].replace("far_", "").split("_")[0] in TREES else ((), ())
        coll = ob.users_collection[0].name
        own = {of[1]: slot for of, slot in slots.items() if isinstance(of, tuple) and ob.name.endswith(of[0])}
        for t in me.loop_triangles:
            if t.polygon_index in no_faces:
                continue
            name = names[t.material_index].split(".")[0]
            if name == kit.OPEN:
                continue
            material = used.setdefault(f"{own.get(name, slots.get(name, 0))} {entry(name)}", len(used))
            up = lifts[o, t.polygon_index]
            for li in t.loops:
                p, n = M @ me.vertices[me.loops[li].vertex_index].co, (R @ me.corner_normals[li].vector).normalized()
                if coll == "grass":
                    n = countryside.UP               # thin blades: lit as the ground that they stand on, and without ink
                key = struct.pack("<3f4hi", *p, *(round(max(-1, min(1, x)) * 32767) for x in n), round(up / .05 * 32767), material)
                index.append(verts.setdefault(key, len(verts)))
        if coll in OUTLINE:
            width, inner = OUTLINE[coll]
            faces = {}
            opened = set()                       # edges of what is left out: the part in the hole has its own
            for p in me.polygons:
                if names[p.material_index].split(".")[0] == kit.OPEN:
                    opened.update(p.edge_keys)
                    continue
                for e in p.edge_keys:
                    faces.setdefault(e, []).append(p.index)
            # island size: a feature's lines disappear once the feature is only a few pixels
            parent = list(range(len(me.vertices)))

            def find(a):
                while parent[a] != a:
                    parent[a] = parent[parent[a]]
                    a = parent[a]
                return a
            for a, b in faces:
                parent[find(a)] = find(b)
            box = {}
            for v in me.vertices:
                lo, hi = box.setdefault(find(v.index), (list(v.co), list(v.co)))
                for i in range(3):
                    lo[i], hi[i] = min(lo[i], v.co[i]), max(hi[i], v.co[i])
            # separate faces that share an edge (awning stripes) are one surface, not two borders
            spot = lambda v: tuple(round(x, 4) for x in me.vertices[v].co)
            borders = {}
            for (a, b), fs in faces.items():
                if len(fs) == 1:
                    borders.setdefault(frozenset((spot(a), spot(b))), []).append((a, b))
            for same in borders.values():
                if len(same) == 2:
                    faces[same[0]] += faces.pop(same[1])
            for (a, b), fs in faces.items():
                if (a, b) in no_edges or (a, b) in opened or all(f in no_faces for f in fs):
                    continue
                n0 = me.polygons[fs[0]].normal
                n1 = me.polygons[fs[1]].normal if len(fs) > 1 else n0
                bend = n0.angle(n1, 0)
                pa, pb = me.vertices[a].co, me.vertices[b].co
                if (pa - pb).length < 1e-5:
                    continue
                always = inner and (len(fs) == 1 or bend > CREASE)
                if not always:
                    if len(fs) == 1 or bend < math.radians(.03 if coll in ("people", "street") else .5):
                        continue
                    if (me.polygons[fs[1]].center - pa).dot(n0) > 1e-6:
                        continue                     # a concave edge is never a silhouette
                lo, hi = box[find(a)]
                dims = sorted(h - l for l, h in zip(lo, hi))
                size = math.sqrt(max(dims[1], .02) * dims[2])      # so a long thin strip counts as small
                up = max(lifts[o, f] for f in fs)
                edges.append((size, M @ pa, M @ pb, (R @ n0).normalized(), (R @ n1).normalized(), 1 if always else 0, width, up))
        ev.to_mesh_clear()
    edges.sort(key=lambda e: -e[0])
    pts = [struct.unpack("<3f", k[:12]) for k in verts]
    lo, hi = [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]
    with open(path, "wb") as f:
        f.write(struct.pack("<3i6f", len(verts), len(index), len(edges), *lo, *hi))
        f.write(b"".join(verts))
        f.write(struct.pack(f"<{len(index)}i", *index))
        for size, a, b, n0, n1, always, width, up in edges:
            f.write(struct.pack("<16f", *a, *b, *n0, *n1, always, width, size, up))
        names = "\n".join(used).encode()
        f.write(struct.pack("<i", len(names)) + names)
    print("EXPORT", os.path.basename(path), len(verts), "verts", len(index) // 3, "tris", len(edges), "edges")


# ---------------------------------------------------------------- pieces of the city, named in CityCelTest's layout
def wheel():
    m = Mesh()
    m.cyl((0, -.105, 0), (0, .105, 0), kit.WHEEL_R, "tyre", seg=28)
    for s in (-1, 1):
        m.cyl((0, s * .105, 0), (0, s * .117, 0), kit.WHEEL_R * .62, "hub", seg=20)
        m.cyl((0, s * .117, 0), (0, s * .127, 0), kit.WHEEL_R * .20, "bumper", seg=10)
        for i in range(5):                       # slots in the rim, so it can be seen turning
            a = i * math.tau / 5
            c = Vector((math.cos(a), 0, math.sin(a))) * kit.WHEEL_R * .42
            m.cyl(c + Vector((0, s * .117, 0)), c + Vector((0, s * .121, 0)), .024, "black", seg=12)
    m.build("wheel", "cars")


BUILDINGS = {}                                   # piece -> its own file


def far_window(self, wall, u, z, w, h, frame="chrome", *rest):
    """A window for the distance: its frame and its glass in one plane, in the colors and sizes of Site.window, so that the wall keeps its brightness."""
    o, n = wall
    r = Vector((0, 0, 1)).cross(n)
    at = lambda a, b, out=.06: o + r * (u + a) + Vector((0, 0, z + b)) + n * out
    a, b, A, B = w / 2, h / 2, w / 2 + .08, h / 2 + .08
    # the glass where the near one has its face: at night the place of a pane says which of its rooms are lit
    self.m.face([at(-a, -b, .08), at(a, -b, .08), at(a, b, .08), at(-a, b, .08)], "towerglass" if w > 2.6 else "glassdark")
    for q in (((-A, -B), (A, -B), (A, -b), (-A, -b)), ((-A, b), (A, b), (A, B), (-A, B)), ((-A, -b), (-a, -b), (-a, b), (-A, b)), ((a, -b), (A, -b), (A, b), (a, b))):
        self.m.face([at(*p) for p in q], frame)


def far_slab(self, wall, u, z, w, h, t, mat, out=0.0):
    """A thin board on a wall for the distance: only the face that looks out, where the near one has it. Its sides are under a pixel from 250 m, and they were five sixths of it."""
    if t > .1 or mat in ("glass", "glassdark", "towerglass"):      # a pane stays whole: two that touch are one room at night, near and far
        return near_slab(self, wall, u, z, w, h, t, mat, out)
    self.flat(wall, [(u - w / 2, z - h / 2), (u + w / 2, z - h / 2), (u + w / 2, z + h / 2), (u - w / 2, z + h / 2)], mat, out + t)


near_slab = Site.slab


def far_text(self, wall, s, u, z, w, h, mat, out, vertical=False, ball=0.0):
    """Letters for the distance: a block for each, which covers as much of the board as its strokes do. Laid out as Site.text does."""
    if ball:
        return                                   # on a lantern they are too small to be seen from there
    o, n = wall
    r = Vector((0, 0, 1)).cross(n)
    k = len(s)
    size = min(w * .92, h * .96 / k) if vertical else min(h * .86, w * .96 / k)
    step = min(h / k, size * 1.25) if vertical else min(w / k, size * 1.12)
    half = size * .31
    first = len(self.t.f)
    for i in range(k):
        d = i - (k - 1) / 2
        c = o + n * out + r * (u if vertical else u + d * step) + Vector((0, 0, z - d * step if vertical else z))
        self.t.face([c + r * a * half + Vector((0, 0, b * half)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], mat)
    mark(self.t, first, .012)


def piece(name):
    """Build one piece at the origin, facing -Y (cars: nose toward +X). Returns its paint slots."""
    if name in BUILDINGS:
        spec = importlib.util.spec_from_file_location("building_" + name, BUILDINGS[name])
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        with open(BUILDINGS[name][:-3] + ".txt", encoding="utf-8") as f:
            size = {w[0]: float(w[1]) for w in (line.split("#")[0].split() for line in f) if w and w[0] in ("width", "depth")}
        return module.build(name, size["width"], size["depth"]) or {}
    kind, *a = name.split("_")
    O = (0, 0, 0)
    size = lambda s: int(s) / 10
    if kind == "far":                            # the same piece with coarse balls, flat windows and blocks for letters, for the distance
        ball = Mesh.ball
        Mesh.ball = lambda self, c, r, mat, squash=1.0, rings=10, seg=16: ball(self, c, r * 1.06, mat, squash, 4, 6)
        window, letters, before = Site.window, Site.text, bigcity.FAR
        bigcity.FAR = before + 1                 # far_far_: for still farther away
        Site.window, Site.text, Site.slab = far_window, far_text, far_slab
        try:
            build = piece("_".join(a))
        finally:
            Mesh.ball, Site.window, Site.text, Site.slab, bigcity.FAR = ball, window, letters, near_slab, before
        return build
    if kind == "zakkyo":
        w, floors = a[0].split("x")
        zakkyo(name, O, int(floors), size(w), 9, "wall_cream", None)
        return {"wall_cream": 1}
    if kind == "shop":
        s = Site(name, O)
        japan.shopfront(s, japan.walls(size(a[1]), 9)[0], size(a[1]), a[0])
        s.done()
    elif kind == "blade":
        s = Site(name, O)
        s.blade(japan.walls(1, 1)[0], 0, 0, .95, 2.45, a[0], "red", "white")
        s.done()
        return {"red": 1, "white": 2}
    elif kind == "ramen":
        japan.ramen(name, O)
        return {"roof_brown": 2}
    elif kind == "konbini":
        japan.konbini(name, O)
    elif kind == "house":
        japan.house(name, O, size(a[0]))
        return {"wall_cream": 1, "roof_blue": 2}
    elif kind == "townhouse":
        japan.townhouse(name, O)
        return {"wall_cream": 1, "roof_blue": 2}
    elif kind == "apartment":
        w, floors = a[0].split("x")
        kit.random.seed(name)                    # the laundry on its balconies is drawn by chance: the same for the far model, and whenever it is made
        japan.apartment(name, O, size(w), 8, int(floors))
        return {"wall_gray": 1, "wall_pink": 2}
    elif kind == "machiya":
        japan.machiya(name, O, size(a[0]), word=None)
        return {"roof_gray": 2, "wall_cream": 1}
    elif kind == "trade":
        japan.machiya_shop(name, O, a[0], "indigo", "white", a[1])
        return {"indigo": 1, "white": 2}
    elif kind == "kura":
        japan.kura(name, O)
    elif kind == "station":
        japan.station(name, O)
    elif kind == "shrine":
        japan.shrine(name, O, 10, 7)
    elif kind == "torii":
        japan.torii(name, O, 7.0, 7.4)
    elif kind == "lantern":
        japan.stone_lantern(name, 0, 0, 1.05)
    elif kind == "arch":
        japan.street_arch(name, 0, size(a[0]), *([a[1], "またどうぞ"] if len(a) > 1 else []))
    elif kind == "office":
        w, rest = a[0].split("x")
        hubs.office(name, size(w), int(rest[:-1]), rest[-1])
        return {"wall_gray": 1, "blue": 2}
    elif kind == "firm":                         # the number of the firm's name
        hubs.firm(name, int(a[0]))
        return {"white": 1}
    elif kind == "warehouse":
        hubs.warehouse(name, size(a[0]))
        return {"wall_brick": 1, "roof_gray": 2}
    elif kind == "mast":                         # on the roof of an office of 12 floors and more
        m = Mesh()
        m.cyl((0, 0, 0), (0, 0, 5.1), .12, "vermilion", seg=8)
        m.build(name, "towers")
    elif kind == "containers":
        hubs.containers(name, int(a[0]))
    elif kind in ("radiotower", "crane", "boat", "ship", "pagoda", "school", "lamp"):
        getattr(hubs, kind)(name)
    elif kind == "gantry":                       # name of the next town, in Japanese and in Latin letters, and how far it is
        hubs.gantry(name, *a)
    elif kind == "woods":
        countryside.woods(name, int(a[0]), bigcity.FAR)
        return {"leaf": 1}
    elif kind == "stubs":
        countryside.rows(name, "straw", .13, .035)
    elif kind == "young":
        countryside.rows(name, "rice", .42, .10)
    elif kind == "cedars":
        countryside.cedars(name, bigcity.FAR)
    elif kind in ("bamboo", "hasa", "ripe", "scarecrow", "hokora", "shed", "woodpole", "stakes", "susuki", "bench"):
        getattr(countryside, kind)(name)
    elif kind in ("tuft", "pampas", "reeds", "rocks", "shrub", "driftwood", "rowboat", "fence", "skerry", "buoy", "floats", "trawler"):
        getattr(countryside, kind)(name, bigcity.FAR)
    elif kind == "flowers":                      # the color of the petals, and of their middle
        countryside.flowers(name, a[0], a[1], bigcity.FAR)
    elif kind == "grove":
        hubs.grove(name, int(a[0]))
        return {"leaf": 1}
    elif kind == "track":
        japan.track(name, 0, -20, 20)
    elif kind == "train":
        japan.train(name, 0, 0, 3)
    elif kind == "traincar":                     # one car of it, the front one or another
        japan.train(name, 0, 0, 1, front=bool(a))
    elif kind == "locomotive":
        freight.locomotive(name)
    elif kind == "flatcar":                      # by what it carries
        freight.flatcar(name, a[0])
    elif kind == "freightbox":                   # a block of containers in a yard, one of three
        freight.block(name, a[0])
    elif kind == "forklift":                     # with a container of this color, or without
        freight.forklift(name, a[0] if a else None)
    elif kind == "freighttruck":                 # with so many containers
        freight.truck(name, a[0])
    elif kind == "bufferstop":
        freight.bufferstop(name)
    elif kind in ("railsignal", "railgate"):     # where a street crosses the rails, with the barrier up. Its driver sees it from the south
        japan.crossing(name, 0, 0, 1 if kind == "railsignal" else -1, 3.4, False, kind == "railsignal", arm=False)
    elif kind == "railboom":                     # its barrier, on the hinge
        japan.boom(name, 3.4)
    elif kind == "raillamp":                     # one of its lamps while it is lit
        m = Mesh()
        m.cyl((0, -.15, 2.72), (0, -.17, 2.72), .15, "sig_red", cap="sig_red", seg=14)
        m.build(name, "street")
    elif kind == "railfence":
        japan.rail_fence(name, 0, -4.5, 4.5)
    elif kind == "pole":                         # b: with a transformer and the name of the quarter
        japan.pole(name, 0, 0, along=(1, 0), transformer=a[0] == "b", sign="ひだまり町" if a[0] == "b" else None, lamp=-1)
    elif kind == "vending" and a[0] in japan.WRECKS:
        japan.vending_wreck(name, a[0])
        return {("_body", "red"): 1}
    elif kind == "vending":
        japan.vending(name, O, a[0])
    elif kind == "can":
        japan.can(name)
        return {"red": 1}
    elif kind == "light":
        kit.traffic_light(name, (0, 0), (size(a[1]), 0), (0, -1), a[0])
    elif kind == "guardrail":
        kit.guardrail(name, [(-2, 0), (2, 0)])
        for o in bpy.data.objects:
            o.location.z -= .15                  # kit draws it standing on a sidewalk already
    elif kind == "cone":
        kit.cone(name)
    elif kind == "barrel":
        kit.barrel(name)
        return {"blue": 1}
    elif kind == "crate":
        kit.crate(name)
    elif kind == "carton":
        kit.carton(name)
    elif kind == "planter":
        japan.planter(name)
    elif kind == "shopbench":
        japan.shopbench(name)
    elif kind == "nobori":                       # the kind of shop
        japan.nobori(name, a[0])
    elif kind == "tree":
        kit.random.seed(int(a[0]))
        t = Mesh()
        kit.tree(t, 0, 0, size(a[1]))
        t.build(name, "trees")
        return {"leaf": 1}
    elif kind == "crown":                        # kind of tree, one of two shapes, height in meters
        bigcity.crown(name, a[0], int(a[1]), int(a[2]))
    elif kind == "footbridge":                   # half the width of the road under it
        bigcity.footbridge(name, size(a[0]))
    elif kind == "board":                        # width and height in tenths of a meter, and what it says
        bigcity.board(name, size(a[0]), size(a[1]), a[2])
        return {"red": 1, "white": 2}
    elif kind == "lettering":                    # the name of a building: its room in tenths of a meter, what it says, and the color
        s = Site(name, O)
        s.text(japan.walls(1, 1)[0], a[2], 0, 0, size(a[0]), size(a[1]), a[3], 0)
        s.done()
    elif kind == "cumulus":
        bigcity.cumulus(name)
    elif kind == "booth":
        bigcity.booth(name)
    elif kind == "tower":
        kit.tower(name, 0, 0, 14, 14, int(a[1]), "wall_gray", a[0])
        return {"wall_gray": 1}
    elif kind == "mountain":
        japan.mountain(name, 0, 0, 430, 118)
    elif kind == "hill":
        m = Mesh()
        m.ball((0, 0, -15), 70, "hill", .42, 12, 28)
        m.build(name, "towers")
    elif kind == "car":
        car(name, O, 0, "red")
        return {"red": 1}
    elif kind in ("carbody", "wheel") and a:     # the other cars you can drive
        return getattr(cars, a[0])(name) if kind == "carbody" else cars.wheel(name, a[0]) or {}
    elif kind == "carbody":                      # the car you drive: its wheels are separate copies of "wheel"
        keep, kit.wheels = kit.wheels, lambda *a: None
        kit.TURNING = True
        car(name, O, 0, "red")
        kit.wheels, kit.TURNING = keep, False
        wells = Mesh()                           # the body rises off its wheels: close the space between left and right
        for ax in (-.95, .98):
            wells.box((ax, 0, .47), (.62, .94, .28), "black")
        wells.build(name + "_wells", "cars")
        pipe = Mesh()                            # tailpipe, below the bumper; CityGame.Tailpipe is its end
        pipe.cyl((-1.35, -.42, .23), (-1.66, -.42, .23), .045, "chrome", cap="black")
        pipe.build(name + "_pipe", "cars")
        return kit.coat("red")
    elif kind == "load":                         # what the car you drive carries on a delivery
        piece("_".join(["carbody", *a[:-1]]))
        return loads.build(name, a[0] if len(a) > 1 else "kei", a[-1])
    elif kind == "plane" and a:                  # the plane that the player can fly, and what moves on it
        return planes.build(name, a[0])
    elif kind == "bar":                          # the ram bar on the nose of a car you can drive
        bars.build(name, a[0] if a else "kei")
    elif kind in ("taxibody", "truckbody"):      # of the traffic: with copies of "wheel" too
        keep, kit.wheels = kit.wheels, lambda *a: None
        if kind == "truckbody":
            kit.kei_truck(name, O, 0)
        else:
            car(name, O, 0, "yellow", "taxi")
            wells = Mesh()
            for ax in (-1.22, 1.28):
                wells.box((ax, 0, .47), (.62, 1.1, .28), "black")
            wells.build(name + "_wells", "cars")
        kit.wheels = keep
    elif kind == "wheel":
        wheel()
    elif kind == "taxi":
        car(name, O, 0, "yellow", "taxi")
    elif kind == "truck":
        kit.kei_truck(name, O, 0)
    else:
        raise SystemExit(f"realtime.py cannot build the piece {name!r}: add it to piece()")
    return {}


def export_pieces(names, folder):
    for name in names:
        path = os.path.join(folder, name + ".mesh")
        if os.path.exists(path):
            continue
        sc = reset()
        raised.clear()
        japan._glyphs.clear()
        slots = piece(name)
        bpy.context.view_layer.update()
        export(path, [o for o in sc.objects if o.type == "MESH" and not o.hide_render], slots)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--export", required=True)
    ap.add_argument("--refs")
    ap.add_argument("--pieces", help="text file with one piece name per line")
    ap.add_argument("--buildings", help="folder with one name.py for each building type of its own")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    if a.buildings and os.path.isdir(a.buildings):
        BUILDINGS.update((f[:-3], os.path.join(a.buildings, f)) for f in os.listdir(a.buildings) if f.endswith(".py"))
    if a.pieces:
        os.makedirs(a.export, exist_ok=True)
        with open(a.pieces, encoding="utf-8") as f:
            export_pieces(f.read().split(), a.export)
        return
    sc = reset()
    scene()
    bpy.context.view_layer.update()
    obs = [o for o in sc.objects if o.type == "MESH" and not o.hide_render]
    os.makedirs(a.export, exist_ok=True)
    for name in ("plane", "strip", "building", "car", "clouds"):
        export(os.path.join(a.export, name + ".mesh"), [o for o in obs if o.name == name or o.name.startswith(name + "_")])
    if a.refs:
        bpy.data.objects["car"].location = (0, -4.6, 0)
        look(sc)
        sc.render.resolution_x, sc.render.resolution_y = 1280, 720
        for v, (pos, target) in VIEWS.items():
            sc.camera = camera(v, pos, target)
            sc.render.filepath = os.path.join(a.refs, f"blender_{v}.png")
            bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
