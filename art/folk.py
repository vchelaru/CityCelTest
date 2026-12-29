"""People from code: shapes that are the same for everybody. Everything about one person is in people.py.

A person faces -Y, and their left is +X. Meters, +Z up. A Figure collects parts, each with its own normals, and a face or a badge is
painted: flat colored shapes in layers, cut into triangles that follow the surface below them.
"""
import math

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mathutils.geometry import delaunay_2d_cdt

import kit

V = lambda *a: np.array(a, float)
unit = lambda v: v / max(np.linalg.norm(v), 1e-9)


def curve(points, n):
    """A smooth line through points of any dimension, n steps between each two."""
    p = np.array(points, float)
    if len(p) == 2:
        return np.array([p[0] + (p[1] - p[0]) * i / n for i in range(n + 1)])
    t = np.concatenate([[0], np.cumsum(np.maximum(np.linalg.norm(np.diff(p, axis=0), axis=1), 1e-6))])
    d = np.diff(p, axis=0) / np.diff(t)[:, None]
    m = np.empty_like(p)
    m[0], m[-1] = d[0], d[-1]
    w = np.diff(t)
    m[1:-1] = (d[:-1] * w[1:, None] + d[1:] * w[:-1, None]) / (w[1:] + w[:-1])[:, None]
    out = []
    for i in range(len(p) - 1):
        for k in range(n):
            u = k / n
            h = w[i]
            out.append(p[i] * (2 * u**3 - 3 * u**2 + 1) + m[i] * h * (u**3 - 2 * u**2 + u) + p[i + 1] * (3 * u**2 - 2 * u**3) + m[i + 1] * h * (u**3 - u**2))
    return np.array(out + [p[-1]])


def loop(points, n=6):
    """A smooth closed line."""
    p = list(points)
    return curve(p[-2:] + p + p[:2], n)[2 * n:-(n * 1) - n * 0][:len(p) * n]


def oval(x, y, rx, ry, n=28, tilt=0, power=2):
    a = np.arange(n) * math.tau / n
    c, s = np.cos(a), np.sin(a)
    u, v = rx * np.sign(c) * abs(c) ** (2 / power), ry * np.sign(s) * abs(s) ** (2 / power)
    ct, st = math.cos(tilt), math.sin(tilt)
    return np.stack([x + u * ct - v * st, y + u * st + v * ct], 1)


def stroke(points, width, n=8, thin=(.15, .15)):
    """A brush line that gets thinner toward its ends: how much is left of its width at each."""
    p = curve(points, n)
    k = len(p)
    d = np.gradient(p, axis=0)
    d /= np.maximum(np.linalg.norm(d, axis=1), 1e-9)[:, None]
    side = np.stack([-d[:, 1], d[:, 0]], 1)
    u = np.linspace(0, 1, k)
    taper = np.minimum(1, np.minimum(thin[0] + u * 4, thin[1] + (1 - u) * 4))
    w = (width / 2 * taper)[:, None]
    return np.concatenate([p + side * w, (p - side * w)[::-1]])


class Part:
    """Welded points, faces, and a normal for each point."""

    def __init__(self, v, f, normals=None):
        self.v, self.f = np.array(v, float), [tuple(x) for x in f]
        fn = self.face_normals()
        c = self.v.mean(0)
        if sum(float((self.v[list(q)].mean(0) - c) @ n) for q, n in zip(self.f, fn)) < 0:
            self.f = [q[::-1] for q in self.f]
            fn = -fn
        if normals is None:
            normals = np.zeros_like(self.v)
            for q, n in zip(self.f, fn):
                normals[list(q)] += n
            normals /= np.maximum(np.linalg.norm(normals, axis=1), 1e-12)[:, None]
        self.n = np.array(normals)

    def face_normals(self):
        out = []
        for q in self.f:
            p = self.v[list(q)]
            out.append(np.cross(p[1] - p[0], p[2] - p[0]) if len(q) == 3 else np.cross(p[2] - p[0], p[3] - p[1]) if len(q) == 4 else sum(np.cross(p[i] - p[0], p[i + 1] - p[0]) for i in range(1, len(q) - 1)))
        return np.array(out)

    def tree(self):
        return BVHTree.FromPolygons([Vector(p) for p in self.v], self.f)


def grid(rows, closed=True, ends=(True, True)):
    """Rows of the same number of points. closed: each is a ring. ends: closed with a point in the middle."""
    rows = [np.array(r) for r in rows]
    k, v, f = len(rows[0]), list(np.concatenate(rows)), []
    for i in range(len(rows) - 1):
        for j in range(k if closed else k - 1):
            c = (j + 1) % k
            f.append((i * k + j, i * k + c, (i + 1) * k + c, (i + 1) * k + j))
    if closed and ends[0]:
        v.append(rows[0].mean(0))
        f += [(len(v) - 1, (j + 1) % k, j) for j in range(k)]
    if closed and ends[1]:
        v.append(rows[-1].mean(0))
        b = (len(rows) - 1) * k
        f += [(len(v) - 1, b + j, b + (j + 1) % k) for j in range(k)]
    return Part(v, f)


def ring(z, w, front, back, seg=28, power=2.3, cx=0, cy=0):
    a = np.arange(seg) * math.tau / seg
    c, s = np.cos(a), np.sin(a)
    x = cx + w * np.sign(c) * abs(c) ** (2 / power)
    y = np.sign(s) * abs(s) ** (2 / power)
    return np.stack([x, cy + np.where(y < 0, y * front, y * back), np.full(seg, z)], 1)


def loft(rows, n=4, seg=28, power=2.3, shape=None, ends=(True, True)):
    """rows: z, half width, front, back, and maybe the middle's y. Smooth between them. shape(points, u): changes a ring."""
    r = [tuple(q) + (0,) * (5 - len(q)) for q in rows]
    c = curve(r, n) if n > 1 else np.array(r, float)
    c[:, 1:4] = np.maximum(c[:, 1:4], .0004)
    rings = [ring(q[0], q[1], q[2], q[3], seg, power, 0, q[4]) for q in c]
    if shape:
        rings = [shape(p, i / (len(c) - 1)) for i, p in enumerate(rings)]
    return calm(grid(rings, True, ends), len(rings), seg)


def calm(part, rows, seg, times=6):
    """Normals that change evenly from row to row, so that the edge of the shade is a clean line."""
    n = part.n[:rows * seg].reshape(rows, seg, 3)
    for _ in range(times):
        m = n.copy()
        m[1:-1] = (n[:-2] + 2 * n[1:-1] + n[2:]) / 4
        n = m
    part.n[:rows * seg] = (n / np.maximum(np.linalg.norm(n, axis=2), 1e-9)[:, :, None]).reshape(-1, 3)
    return part


def tube(path, radii, n=6, seg=16, flat=1, round_ends=(True, True), up=(0, 1, 0)):
    """Round, along a smooth path. flat: the radius across, toward up, is so much smaller."""
    p = curve(path, n)
    t0 = np.linspace(0, 1, len(radii))
    r = np.interp(np.linspace(0, 1, len(p)), t0, radii) if len(radii) != len(path) else curve(np.array(radii, float)[:, None], n)[:, 0]
    d = np.gradient(p, axis=0)
    d /= np.maximum(np.linalg.norm(d, axis=1), 1e-9)[:, None]
    up = np.array(up, float)
    rows, a = [], np.arange(seg) * math.tau / seg
    y = unit(up - d[0] * (up @ d[0])) if abs(unit(up) @ d[0]) < .97 else unit(np.cross(d[0], (1, 0, 0)))

    def at(c, dd, yy, rad):
        x = np.cross(dd, yy)
        return c + np.outer(np.cos(a) * rad, x) + np.outer(np.sin(a) * rad * flat, yy)
    steps = [math.radians(q) for q in (82, 62, 40, 18)]
    if round_ends[0]:
        rows += [at(p[0] - d[0] * r[0] * math.sin(q), d[0], y, r[0] * math.cos(q)) for q in steps]
    for i in range(len(p)):
        y = unit(y - d[i] * (y @ d[i]))
        rows.append(at(p[i], d[i], y, r[i]))
    if round_ends[1]:
        rows += [at(p[-1] + d[-1] * r[-1] * math.sin(q), d[-1], y, r[-1] * math.cos(q)) for q in steps[::-1]]
    return calm(grid(rows), len(rows), seg, 3)


def ball(c, rx, ry=None, rz=None, seg=24, rows=14):
    ry, rz = ry or rx, rz or rx
    out = []
    for i in range(1, rows):
        t = math.pi * i / rows
        a = np.arange(seg) * math.tau / seg
        out.append(np.stack([c[0] + rx * math.sin(t) * np.cos(a), c[1] + ry * math.sin(t) * np.sin(a), np.full(seg, c[2] - rz * math.cos(t))], 1))
    return grid(out)


def sheet(rows, thick):
    """Cloth: a grid of points with a thickness, that goes in from it."""
    base = grid(rows, False)
    k, m = len(rows[0]), len(rows)
    nrm = base.n
    out = np.concatenate([base.v, base.v - nrm * thick])
    K = len(base.v)
    f = list(base.f) + [tuple(i + K for i in q[::-1]) for q in base.f]
    rim = [j for j in range(k)] + [i * k + k - 1 for i in range(1, m)] + [(m - 1) * k + j for j in range(k - 2, -1, -1)] + [i * k for i in range(m - 2, 0, -1)]
    f2 = [(rim[i], rim[(i + 1) % len(rim)], rim[(i + 1) % len(rim)] + K, rim[i] + K) for i in range(len(rim))]
    # the rim has to go around the same way as the sheet
    a, b = rim[0], rim[1]
    if any(a in q and b in q and q[(q.index(a) + 1) % len(q)] == b for q in base.f):
        f2 = [q[::-1] for q in f2]
    p = Part.__new__(Part)
    p.v, p.f, p.n = out, f + f2, np.concatenate([nrm, -nrm])
    return p


def simpler(p, most):
    """A closed line with fewer points, none of them farther than most from the line before."""
    def between(a, b):
        if b - a < 2:
            return []
        d = p[b] - p[a]
        off = abs(d[0] * (p[a + 1:b, 1] - p[a, 1]) - d[1] * (p[a + 1:b, 0] - p[a, 0])) / max(np.hypot(*d), 1e-9)
        k = a + 1 + int(np.argmax(off))
        return between(a, k) + [k] + between(k, b) if off[k - a - 1] > most else []
    p = np.concatenate([p, p[:1]])
    half = 1 + int(np.argmax(np.linalg.norm(p[1:-1] - p[0], axis=1)))
    return p[[0] + between(0, half) + [half] + between(half, len(p) - 1)]


class Figure:
    """few: for the street, so many triangles, and the paint on top of it. Under 1000: for far away, without paint."""

    def __init__(self, few=0):
        self.few = few
        self.parts = []                          # points, normals, faces, color of each face, lift, collection

    def add(self, part, color, M=None, lift=0, coll="people"):
        v, n, f = part.v, part.n, part.f
        if M is not None:
            R, t = M[:3, :3], M[:3, 3]
            if np.linalg.det(R) < 0:             # mirrored
                f = [q[::-1] for q in f]
            v, n = v @ R.T + t, n @ R.T
            n = n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
        self.parts.append((v, n, f, color if isinstance(color, list) else [color] * len(f), lift, coll))
        return part

    def paint(self, base, layers, M=None, step=.02, back=False, off=.0012, lift=.012):
        """layers: (outline in x and z, color, outline that it is cut off at or None), the last on top."""
        if 0 < self.few < 1000:                  # so far away that nobody sees it
            return
        tree, polys = base.tree(), []
        for shape, color, clip in layers:
            polys += [(shape, color, clip)]
        clips = [c for _, _, c in polys if c is not None]
        faces, points = [], []
        if self.few:
            size = np.linalg.norm(M[:3, 0]) if M is not None else 1
            step, lift, polys = step * 4, max(lift, .02), [(simpler(np.array(p, float), .0016 / size), c, k) for p, c, k in polys]
        around = lambda p: p if np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]) > 0 else p[::-1]
        for shape in [around(np.array(p[0])) for p in polys] + [around(np.array(c)) for c in clips]:
            start = len(points)
            points += [tuple(q) for q in shape]
            faces.append(list(range(start, len(points))))
        lo, hi = np.min(points, 0), np.max(points, 0)
        for x in np.arange(lo[0], hi[0], step):
            for z in np.arange(lo[1], hi[1], step):
                points.append((x + step * .37, z + step * .41))
        vs, _, fs, _, _, of = delaunay_2d_cdt([Vector(p) for p in points], [], faces, 0, 1e-7)
        clip_at, k = {}, len(polys)
        for i, (_, _, c) in enumerate(polys):
            if c is not None:
                clip_at[i] = k
                k += 1
        sign = -1 if back else 1
        v, n, good = [], [], []
        for p in vs:
            hit, _, at, _ = tree.ray_cast(Vector((p.x, -9 * sign, p.y)), Vector((0, sign, 0)))
            good.append(hit is not None)
            if hit is None:
                v.append((0, 0, 0)); n.append((0, 0, 1))
                continue
            q = base.f[at]
            from mathutils.interpolate import poly_3d_calc
            w = poly_3d_calc([Vector(base.v[i]) for i in q], hit)
            nn = unit(sum(base.n[i] * a for i, a in zip(q, w)))
            v.append(np.array(hit) + nn * off); n.append(nn)
        out, colors = [], []
        for q, inside in zip(fs, of):
            top = max((i for i in inside if i < len(polys) and (i not in clip_at or clip_at[i] in inside)), default=None)
            if top is None or polys[top][1] is None or not all(good[i] for i in q):
                continue
            c = sum((vs[i] for i in q), Vector((0, 0))) / len(q)
            out.append(q); colors.append(polys[top][1])
        part = Part.__new__(Part)
        part.v, part.n = np.array(v), np.array(n)
        fn = [np.cross(part.v[q[1]] - part.v[q[0]], part.v[q[2]] - part.v[q[0]]) @ part.n[q[0]] for q in out]
        part.f = [tuple(q) if s > 0 else tuple(q[::-1]) for q, s in zip(out, fn)]
        self.add(part, colors, M, lift, "peoplepaint")

    def build(self, name):
        for coll in ("people", "peoplepaint"):
            parts = [p for p in self.parts if p[5] == coll]
            if not parts:
                continue
            v, n, f, c, l = [], [], [], [], []
            for pv, pn, pf, pc, lift, _ in parts:
                b = len(v)
                v += [tuple(x) for x in pv]
                n += [tuple(x) for x in pn]
                f += [tuple(i + b for i in q) for q in pf]
                c += pc
                l += [lift] * len(pf)
            me = bpy.data.meshes.new(name + coll)
            me.from_pydata(v, [], f)
            names = list(dict.fromkeys(c))
            for x in names:
                me.materials.append(kit.material(x))
            for p, x in zip(me.polygons, c):
                p.material_index, p.use_smooth = names.index(x), True
            if self.few and coll == "people":
                me, n = self.fewer(me, np.array(v), np.array(n))
                l = [0] * len(me.polygons)
            me.normals_split_custom_set_from_vertices(n)
            at = me.attributes.new("lift", "FLOAT", "FACE")
            for i, x in enumerate(l):
                at.data[i].value = x
            kit.collection("street" if self.few and coll == "people" else coll).objects.link(bpy.data.objects.new(name + coll, me))


    def fewer(self, me, v, n):
        """The same mesh with few triangles. Each corner that is left takes the normal of the closest one that had its color."""
        ob = bpy.data.objects.new("few", me)
        bpy.context.scene.collection.objects.link(ob)
        m = ob.modifiers.new("few", "DECIMATE")
        m.ratio = self.few / sum(len(p.vertices) - 2 for p in me.polygons)
        out = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        color = lambda me: {i: p.material_index for p in me.polygons for i in p.vertices}
        was, now, trees = color(me), color(out), {}
        for k in set(was.values()):
            at = [i for i, c in was.items() if c == k]
            trees[k] = KDTree(len(at))
            for i in at:
                trees[k].insert(v[i], i)
            trees[k].balance()
        n = [tuple(n[trees[now[i]].find(q.co)[1]]) if i in now else (0, 0, 1) for i, q in enumerate(out.vertices)]
        bpy.data.objects.remove(ob)
        return out, n


def turn(x=0, y=0, z=0, at=(0, 0, 0), to=None):
    """Degrees around X (positive: leans forward, toward -Y), Y (toward their left) and Z (looks to their left), around a point."""
    R = Matrix.Rotation(math.radians(z), 4, "Z") @ Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(x), 4, "X")
    return np.array(Matrix.Translation(to if to is not None else at) @ R @ Matrix.Translation([-q for q in at]))


def put(M, p):
    return M[:3, :3] @ np.array(p, float) + M[:3, 3]


def bend(a, c, l0, l1, pole):
    """Where the joint is between a and c, and c again, closer if it was out of reach."""
    a, c = np.array(a, float), np.array(c, float)
    d = np.linalg.norm(c - a)
    if d > (l0 + l1) * .998:
        c = a + (c - a) / d * (l0 + l1) * .998
        d = np.linalg.norm(c - a)
    k = (l0 * l0 - l1 * l1 + d * d) / (2 * d)
    w = unit(c - a)
    pole = np.array(pole, float)
    side = unit(pole - w * (pole @ w))
    return a + w * k + side * math.sqrt(max(l0 * l0 - k * k, 0)), c
