"""What the cars carry on a delivery, one piece for each car and size: load_<car>_<small, medium or large>, and without a car's name on the small one,
as its carbody. Each is built around the body it lies on, with ropes that end at its sides, and holds only what lies on it.
The van has none for small and medium: those are inside. Its large one sticks out between the two open doors of its tail, which are part of the load, on the body carbody_vanopen.
"""
import math

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import cars
import kit
from kit import Mesh

DOWN = Vector((0, 0, -1))
R = .013                                         # of a rope

# roof: x of the middle of the load, for each size. across: x of the ropes over it. side: height of what they hold on to. ends: x, y in front and behind for the ropes along
CARS = {
    "kei": dict(at=(-.50, -.50, -.50), side=1.50, across=(-1.0, -.05), front=(1.40, .36), back=(-1.55, .36), large="wardrobe"),
    "sports": dict(at=(-.34, -.34, -.40), side=1.135, across=(-.56, -.12), front=(1.86, .26), back=(-1.68, .26), large="fridge"),
    "offroad": dict(at=(-.55, -.55, -.55), side=None, across=(-1.12, .02), front=(1.66, .36), back=(-1.655, .48), large="wardrobe"),
    "oldhatch": dict(at=(-.70, -.72, -.72), side=1.292, across=(-1.22, -.42), front=(1.78, .36), back=(-2.0, .36), large="wardrobe"),
    "super": dict(at=(-.15, -.15, -.25), side=1.095, across=(-.36, .06), front=(2.02, .26), back=(-1.98, .26), large="fridge"),
    "storm": dict(at=(-1.05, -1.05, -1.52), side=1.0, across=(-1.95, -.95), front=(-.56, .26), back=(-2.27, .26), large="fridge"),
}
SMALL, MEDIUM = (.51, .36, .225), (.62, .46, .46)
LARGE = {"wardrobe": (2.0, 1.05, .56), "fridge": (1.80, .72, .68)}


def meshes():
    bpy.context.view_layer.update()
    return [o for o in bpy.context.scene.objects if o.type == "MESH" and not o.hide_render]


def tree(objects):
    dg = bpy.context.evaluated_depsgraph_get()
    v, f = [], []
    for ob in objects:
        ev = ob.evaluated_get(dg); me = ev.to_mesh(); n = len(v)
        v += [ob.matrix_world @ p.co for p in me.vertices]
        f += [tuple(n + i for i in p.vertices) for p in me.polygons if not me.materials[p.material_index].name.startswith(kit.OPEN)]
        ev.to_mesh_clear()
    return BVHTree.FromPolygons(v, f)


def top(t, x, y):
    hit = t.ray_cast(Vector((x, y, 6)), DOWN)[0]
    return hit.z if hit else 0


# ---------------------------------------------------------------- the loads, standing on 0, their length along x
def shell(name, size, mat, bevel):
    m = Mesh(); m.box((0, 0, size[2] / 2), size, mat)
    return m.build(name, "cars", bevel, None, 2)


def parcel(name, size):
    x, y, z = size[0] / 2, size[1] / 2, size[2]
    m = Mesh(); m.box((0, 0, z / 2), size, "cardboard")
    lid = [(-x, -y, z), (x, -y, z), (x, y, z), (-x, y, z)]
    m.panel(lid, [(.12, .20), (.52, .20), (.52, .80), (.12, .80)], "white", .004)
    for v in (.34, .52): m.panel(lid, [(.17, v), (.46, v), (.46, v + .07), (.17, v + .07)], "gray", .006)
    m.panel(lid, [(.72, .3), (.88, .3), (.88, .7), (.72, .7)], "vermilion", .004)
    return [m.build(name, "cars")]


def carton(name, size):
    kit.carton(name, *size)
    ob = bpy.data.objects[name]
    for c in list(ob.users_collection): c.objects.unlink(ob)
    kit.collection("cars").objects.link(ob)
    return [ob]


def wardrobe(name, size):
    """On its back: the doors look up, its feet are at the tail."""
    L, W, H = size
    obs = []
    m = Mesh()
    m.box((-.0, 0, H / 2 - .02), (L - .10, W - .06, H - .04), "wood")
    m.box((L / 2 - .035, 0, H / 2), (.07, W, H), "wood")               # its cornice
    m.box((-L / 2 + .05, 0, H / 2 - .03), (.10, W - .02, H - .06), "wood_dark")
    obs.append(m.build(name, "cars", .012, None, 2))
    d = Mesh()
    for s in (-1, 1):
        y0, y1 = sorted((s * .012, s * (W / 2 - .055)))
        x0, x1 = -L / 2 + .13, L / 2 - .10
        q = [(x0, y0, H - .04), (x1, y0, H - .04), (x1, y1, H - .04), (x0, y1, H - .04)]
        d.solid(q, [(0, 0), (1, 0), (1, 1), (0, 1)], "crate", .035)
        q = [(a, b, H - .005) for a, b, _ in q]
        for u0, u1 in ((.06, .47), (.53, .94)):
            d.solid(q, [(u0, .16), (u1, .16), (u1, .84), (u0, .84)], "wood", .010)
        d.cyl((-.02, s * .055, H - .01), (-.02, s * .055, H + .035), .022, "yellow", seg=12)
    obs.append(d.build(name + "_doors", "cars"))
    return obs


def fridge(name, size):
    """On its back too: two doors, the small one of the freezer in front."""
    L, W, H = size
    obs = [shell(name, (L, W, H - .07), "white", .03)]
    m = Mesh(); m.box((0, 0, H - .06), (L - .05, W - .05, .05), "gray"); obs.append(m.build(name + "_seal", "cars"))
    m = Mesh()
    cut = L / 2 - .56
    for a, b in ((-L / 2 + .10, cut - .010), (cut + .010, L / 2)):
        m.box(((a + b) / 2, 0, H - .025), (b - a, W, .05), "white")
    obs.append(m.build(name + "_doors", "cars", .015, None, 2))
    m = Mesh()
    for a, b in ((cut - .42, cut - .06), (cut + .06, cut + .30)):
        m.box(((a + b) / 2, -W / 2 + .07, H + .015), (b - a, .035, .03), "trim")
    m.box((-L / 2 + .05, 0, H - .035), (.09, W - .06, .04), "trim")
    q = [(-L / 2, W / 2, 0), (-L / 2, -W / 2, 0), (-L / 2, -W / 2, H - .07), (-L / 2, W / 2, H - .07)]
    for v in (.22, .34, .46): m.solid(q, [(.15, v), (.85, v), (.85, v + .06), (.15, v + .06)], "trim", .008)
    obs.append(m.build(name + "_bits", "cars"))
    return obs


# ---------------------------------------------------------------- ropes
def tube(m, pts, r=R, mat="straw"):
    for a, b in zip(pts, pts[1:]):
        if (Vector(b) - Vector(a)).length > .004: m.cyl(a, b, r, mat, seg=10)


def taut(t, a, b, r=R):
    """The way of a tight rope from a to b, over everything below it."""
    a, b = Vector(a), Vector(b)
    flat = Vector((b.x - a.x, b.y - a.y, 0)); L = flat.length; n = max(20, int(L / .008))
    p = [(0, a.z)] + [(L * i / n, top(t, *(a + flat * (i / n)).xy) + r * .8) for i in range(1, n)] + [(L, b.z)]
    hull = []
    for q in p:
        while len(hull) > 1 and (hull[-1][0] - hull[-2][0]) * (q[1] - hull[-2][1]) - (hull[-1][1] - hull[-2][1]) * (q[0] - hull[-2][0]) >= -1e-5: hull.pop()
        hull.append(q)
    way = flat / L
    return [Vector((a.x + way.x * s, a.y + way.y * s, z)) for s, z in hull]


def hook(m, p, s=.034):
    m.box(p, (s * 1.3, s, s * 1.3), "trim")


def rope(m, t, a, b):
    tube(m, taut(t, a, b))
    hook(m, a); hook(m, b)


def beside(t, x, z, s):
    """A place on the car's side, from outside."""
    hit = t.ray_cast(Vector((x, s * 3, z)), Vector((0, -s, 0)))[0]
    return Vector((x, hit.y + s * .006, z))


def loop(m, M, size, u=0, r=.011, axis=0):
    """A rope once around a box, along it."""
    x, z = size[axis] / 2 + r * .7, size[2] + r * .7
    p = [(-x, -.0), (-x, z), (x, z), (x, 0)]
    tube(m, [M @ (Vector((a, u, h)) if axis == 0 else Vector((u, a, h))) for a, h in p], r)


def net(m, t, M, size, reach, step=.115, r=.008):
    """A net over a small box, tight to a frame of rope that lies on the roof around it."""
    a, b, H = size[0] / 2, size[1] / 2, size[2]
    X, Y = a + reach, b + reach
    high = lambda x, y: H * min(1, (X - abs(x)) / (X - a), (Y - abs(y)) / (Y - b)) + r * .8
    def line(p, q):
        n = 60; pts = [Vector((p[0] + (q[0] - p[0]) * i / n, p[1] + (q[1] - p[1]) * i / n, 0)) for i in range(n + 1)]
        for v in pts: v.z = high(v.x, v.y)
        keep = [pts[0]] + [v for u, v, w in zip(pts, pts[1:], pts[2:]) if (v - u).angle(w - v, 0) > .02] + [pts[-1]]
        tube(m, [M @ v for v in keep], r, "green")
    nx, ny = round(2 * X / step), round(2 * Y / step)
    for i in range(1, nx): line((-X + 2 * X * i / nx, -Y), (-X + 2 * X * i / nx, Y))
    for i in range(1, ny): line((-X, -Y + 2 * Y * i / ny), (X, -Y + 2 * Y * i / ny))
    c = [Vector((x, y, .012)) for x, y in ((-X, -Y), (X, -Y), (X, Y), (-X, Y))]
    tube(m, [M @ v for v in c + c[:1]], .011, "green")
    return [M @ v for v in c]


# ---------------------------------------------------------------- a car with its load
def sits(t, x, size, tilt):
    """Where a box of this size rests: as high as the highest place below it."""
    a, b = size[0] / 2, size[1] / 2
    turn = Matrix.Rotation(-tilt, 4, "Y")
    n = 14
    best = max(top(t, x + (a * (2 * i / n - 1)), b * (2 * j / n - 1)) - math.tan(tilt) * a * (2 * i / n - 1) for i in range(n + 1) for j in range(n + 1))
    return Matrix.Translation((x, 0, best)) @ turn


def open_van(name):
    """A wardrobe half in the van, the doors tied together behind it, and a red cloth at its end."""
    _, y, z0, z1 = cars.VAN_TAIL
    dims = LARGE["wardrobe"]
    L, W, H = dims
    M = Matrix.Translation((-2.30, 0, z0))
    for o in wardrobe(name, dims): o.matrix_world = M
    d, tips = Mesh(), []
    for s in (-1, 1):                                               # the doors, hinged at the edges of the hole
        a = math.radians(14)
        out, side = Vector((-math.cos(a), s * math.sin(a), 0)), Vector((math.sin(a), s * math.cos(a), 0))
        p = Vector((-2.07, s * (y + .045), 0)); w = .60
        low = [p, p + out * w, p + out * w + side * .05, p + side * .05][::1 if out.cross(side).z > 0 else -1]
        for za, zb, mat in ((z0 + .02, 1.02, "green"), (1.02, z1, "white")):
            d.hexa([(v.x, v.y, za) for v in low], [(v.x, v.y, zb) for v in low], mat)
        for k, face in ((0, -side), (.05, side)):                   # the window, on both sides
            c0, c1 = p + out * .10 + side * k, p + out * (w - .08) + side * k
            q = [(c0.x, c0.y, 1.30), (c1.x, c1.y, 1.30), (c1.x, c1.y, 1.80), (c0.x, c0.y, 1.80)]
            if (Vector(q[1]) - Vector(q[0])).cross(Vector(q[3]) - Vector(q[0])).dot(face) < 0: q = [q[1], q[0], q[3], q[2]]
            d.solid(q, kit.rounded(0, 0, 1, 1, .08, .08), "glass", .006)
        for z in (.86, 1.70): d.box(p + side * .02 + Vector((0, 0, z)), (.06, .06, .10), "trim")
        tips.append(p + out * (w - .05) + side * .05 + Vector((0, 0, 1.16)))
        d.box(tips[-1], (.10, .035, .05), "trim")
    d.build(name + "_tail", "cars", .008)
    m = Mesh()
    tube(m, tips)
    end = M.translation.x - L / 2
    zt = z0 + H + .012
    for x in (tips[0].x - .10, end + .28):                          # around the wardrobe
        tube(m, [(x, -W / 2 - .01, z0 - .01), (x, -W / 2 - .01, zt), (x, W / 2 + .01, zt), (x, W / 2 + .01, z0 - .01), (x, -W / 2 - .01, z0 - .01)])
    for s, tip in zip((-1, 1), tips):                               # from the doors to the rope behind them, and from there down to the bumper
        tube(m, [tip, (end + .28, s * (W / 2 + .015), z0 + H * .7)])
        tube(m, [(end + .28, s * (W / 2 + .015), z0), (-2.14, s * .66, .50)])
        hook(m, (-2.14, s * .66, .50))
    m.build(name + "_ropes", "cars")
    c = Mesh()
    z, x = z0 + H, end - .010
    c.box((end + .06, 0, z + .012), (.16, .42, .016), "red")
    folds = [(-.21, .02, .42), (-.07, .07, .39), (.07, .03, .43), (.21, .08, .40)]                      # y, how far out and how far down
    for (ya, da, la), (yb, db, lb) in zip(folds, folds[1:]):
        c.hexa([(x - da - .012, ya, z - la), (x - da, ya, z - la), (x - db, yb, z - lb), (x - db - .012, yb, z - lb)],
               [(x - .012, ya, z + .02), (x, ya, z + .02), (x, yb, z + .02), (x - .012, yb, z + .02)], "red")
    c.build(name + "_cloth", "cars")
    return {("_tail", "green"): 1, ("_tail", "white"): 2}           # painted as the van


def build(name, car, size):
    """The body of the car stands there already, and goes when the load has its place on it. Returns the paint slots."""
    if car == "van":
        for o in meshes(): bpy.data.objects.remove(o)
        return open_van(name)
    spec, under = CARS[car], meshes()
    i = ("small", "medium", "large").index(size)
    t = tree(under)
    kind = spec["large"]
    dims = (SMALL, MEDIUM, LARGE[kind])[i]
    tilt = 0
    if car == "storm":
        tilt = math.atan2(top(t, -.75, 0) - top(t, -1.95, 0), 1.2)
    M = sits(t, spec["at"][i], dims, tilt)
    obs = {"small": parcel, "medium": carton, "large": globals()[kind]}[size](name, dims)
    for o in obs: o.matrix_world = M
    m = Mesh()
    sides = lambda x: [beside(t, x, spec["side"], s) for s in (1, -1)] if spec["side"] else [Vector((x, s * .592, 1.952)) for s in (1, -1)]
    if size == "small":
        corners = net(m, t, M, dims, .10)
        both = tree(meshes())
        for c in corners:
            s = 1 if c.y > 0 else -1
            x = M.translation.x + (.34 if c.x > M.translation.x else -.34)      # farther out, the roof of a low car ends
            q = sides(x)[0 if s > 0 else 1]
            tube(m, taut(both, c, q, .010), .010); hook(m, q)
    else:
        both = tree(meshes())
        if size == "medium":
            loop(m, M, dims)
            for k in (-.17, .17): rope(m, both, *sides(M.translation.x + k))
        else:
            for x in spec["across"]: rope(m, both, *sides(x))
            fx, fy = spec["front"]; bx, by = spec["back"]
            for s in (-1, 1):
                rope(m, both, (fx, s * fy, top(t, fx, s * fy) + .012 if car != "storm" else 1.36), (bx, s * by, top(t, bx, s * by) + .012))
    m.build(name + "_ropes", "cars")
    for o in under:
        bpy.data.objects.remove(o)
    return {}
