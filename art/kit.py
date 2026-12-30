"""Shared kit for the 90s-Japan toy city: palette, cel materials, mesh builder, cars, street furniture, look.

Scene scripts: city.py (mock 1), scenes.py (mock 2, with the buildings in japan.py).
Units are meters. +Y is "up the street", cars are built nose toward +X. Traffic keeps left.
"""
import argparse
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

# ---------------------------------------------------------------- palette
# name: (light, mid, shadow)
PALETTE = {
    "road":      ("#2E9C9C", "#2E9C9C", "#1B6C78"),
    "paint":     ("#F8FCF4", "#F8FCF4", "#A9CDD2"),
    "sidewalk":  ("#D9DDD0", "#C3C9BE", "#8FA3A6"),
    "curb":      ("#F2F2E6", "#B9C0B8", "#7F9298"),
    "grass":     ("#58B848", "#3F9C40", "#23703C"),
    "red":       ("#FF7468", "#E23A3C", "#A01C34"),
    "teal":      ("#54DCC4", "#1FAF9F", "#11706F"),
    "yellow":    ("#FFDC5C", "#F2B02C", "#B8741C"),
    "gray":      ("#B4B8C0", "#868C98", "#525868"),
    "white":     ("#FFFFFF", "#E2E8F0", "#A0ACC8"),
    "black":     ("#4A4E5C", "#2C303C", "#181A24"),
    "tire":      ("#3C404C", "#282B35", "#16171F"),
    "tyre":      ("#5A6074", "#464B5E", "#343849"),
    "arch":      ("#0E0F18", "#0E0F18", "#0A0B12"),
    "hub":       ("#FFFFFF", "#D0D6DC", "#8C94A4"),
    "bumper":    ("#8A90A0", "#666C7C", "#40445A"),
    "glass":     ("#D4F4EC", "#A8DCDC", "#5C98A8"),
    "glassdark": ("#4C7C8C", "#35606F", "#223F52"),
    "taillight": ("#FF5A4C", "#E0202C", "#9C1024"),
    "amber":     ("#FFC848", "#F89C20", "#B86810"),
    "chrome":    ("#FFFFFF", "#DCE4E8", "#94A0B0"),
    "skin":      ("#FFDCB8", "#F4BC94", "#C08068"),
    "leaf":      ("#74D850", "#36A844", "#167048"),
    "trunk":     ("#A87850", "#80583C", "#543828"),
    "pole":      ("#7C8894", "#58646F", "#38424F"),
    "wall_gray": ("#F4F6F2", "#DCE2E4", "#A4B0C4"),
    "wall_pink": ("#ECC4B8", "#D4A49C", "#A07880"),
    "wall_cream":("#FFF4D8", "#F0DEBC", "#B8A49C"),
    "far":       ("#C8E0F0", "#B4D0E8", "#90B4DC"),
    "wall_mint": ("#D4F4E0", "#B4E0C8", "#7CB0A4"),
    "wall_brick":("#E08C6C", "#C46C54", "#8C4848"),
    "wall_blue": ("#C4E0F4", "#A4C8E4", "#7898C0"),
    "wood":      ("#C08858", "#9C683F", "#6C4430"),
    "wood_dark": ("#7C5440", "#5C3C30", "#3C2828"),
    "roof_blue": ("#6C9CD8", "#4474B8", "#2C4C88"),
    "roof_brown":("#C47858", "#A05840", "#6C3834"),
    "roof_gray": ("#8C9CB0", "#66768C", "#445068"),
    "vermilion": ("#FF7448", "#EC4428", "#A82828"),
    "orange":    ("#FFAC54", "#F4882C", "#B85820"),
    "pink":      ("#FFB8D0", "#F48CB0", "#B85C8C"),
    "blue":      ("#5CA0F4", "#2C70DC", "#1C489C"),
    "green":     ("#5CCC6C", "#30A450", "#1C6C44"),
    "indigo":    ("#4C64B0", "#34488C", "#222F64"),
    "blossom":   ("#FFD8E8", "#FCA8CC", "#D070A8"),
    "stone":     ("#ECE4D0", "#D4CAB4", "#A49C98"),
    "block":     ("#D8DCDC", "#B8C0C4", "#848E9C"),
    "ballast":   ("#C4B8A8", "#A89C90", "#74707C"),
    "concrete":  ("#D4D4CC", "#B0B4B4", "#7C8494"),
    "snow":      ("#FFFFFF", "#F0F6FF", "#B4CCF0"),
    "mountain":  ("#88B0E8", "#6C98DC", "#5078C0"),
    "hill":      ("#58C078", "#38A068", "#246C5C"),
    "rice":      ("#B4EC5C", "#8CD048", "#4C8C3C"),
    "wheat":     ("#FFE07C", "#F0C450", "#B48440"),
    "soil":      ("#C89C70", "#A87C54", "#74503C"),
    "field":     ("#6CC858", "#4CAC4C", "#287844"),
    "water":     ("#54B4F0", "#3890DC", "#2464B0"),
    "sand":      ("#F8E8BC", "#E8D09C", "#B09C80"),
    "crate":     ("#FFD08C", "#E8A85C", "#A06C40"),
    "dirt":      ("#EADBB4", "#D2BE92", "#8C7C74"),
    "verge":     ("#B4CC58", "#8CB048", "#4C7C40"),
    "bank":      ("#4CA444", "#368C40", "#1E603C"),
    "stubble":   ("#DCBC7C", "#C09C5C", "#7C6448"),
    "litter":    ("#9C8454", "#786844", "#40483C"),
    "leaf_dark": ("#4CB44C", "#2C8C48", "#165444"),
    "cedar":     ("#3C9860", "#247450", "#124440"),
    "bamboo":    ("#A8E060", "#74BC4C", "#38804C"),
    "culm":      ("#D0D080", "#A8B05C", "#687848"),
    "straw":     ("#F8DC94", "#E0BC6C", "#987850"),
    "cardboard": ("#ECCCA0", "#D4A874", "#946C50"),
    "rock":      ("#C9C7BD", "#C0BEB5", "#BFB5A2"),
    "lamplight": ("#FFF4C8", "#FFF4C8", "#FFF4C8"),
    "trim":      ("#565A68", "#383C48", "#20222C"),          # of cars, as those below. The game finds lamps and plates by these colors
    "plate":     ("#FFFFFA", "#ECEEE4", "#A8B0BC"),
    "headlamp":  ("#FFFFF4", "#E8ECE8", "#A8B0B8"),
    "taillamp":  ("#E8283C", "#C41430", "#8A0C26"),          # deeper than the red of a red car
}
GLOW = {"open": "#000000", "glint": "#FFFFFF", "turning": "#FFFFFF", "sig_red": "#FF3838", "sig_amber": "#7C6420", "sig_blue": "#48F0E0",
        "sig_off": "#5C2430", "beacon": "#FF3040", "wire": "#2A3448", "ink": "#1A1C2C", "cloud": "#FFFFFF", "cloud_low": "#BCDCF8"}
INK, INK_LEAF, INK_TOWER = "#161826", "#0E4838", "#4C5C78"
SKY_TOP, SKY_LOW = "#0C48D0", "#58B8FF"
SUN = Vector((-0.50, -0.62, 0.75))          # direction toward the sun
STEP_MID, STEP_LIGHT = 0.25, 0.62           # cel shading thresholds on N.L

random.seed(7)


def rgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


# ---------------------------------------------------------------- materials
MATS = {}


def ramp(nodes, stops):
    r = nodes.new("ShaderNodeValToRGB")
    r.color_ramp.interpolation = "CONSTANT"
    e = r.color_ramp.elements
    while len(e) < len(stops):
        e.new(0.5)
    for el, (p, c) in zip(e, stops):
        el.position, el.color = p, c
    return r


def material(name):
    """Hard-stepped cel material, or a flat glowing color for GLOW names."""
    if name in MATS:
        return MATS[name]
    m = MATS[name] = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    n.clear()
    out, em = n.new("ShaderNodeOutputMaterial"), n.new("ShaderNodeEmission")
    l.new(em.outputs[0], out.inputs[0])
    if name in GLOW:
        em.inputs[0].default_value = rgb(GLOW[name])
        return m
    base = "glassdark" if name == "towerglass" else name
    light, mid, shade = (rgb(h) for h in PALETTE[base]) if name != "towerglass" else (
        rgb("#58B8CC"), rgb("#3C9CB8"), rgb("#28708C"))
    diff, s2r = n.new("ShaderNodeBsdfDiffuse"), n.new("ShaderNodeShaderToRGB")
    diff.inputs[0].default_value = (1, 1, 1, 1)
    l.new(diff.outputs[0], s2r.inputs[0])
    value = s2r.outputs[0]
    if name in ("leaf", "blossom"):                      # leafy speckle on the light steps
        geo, vor = n.new("ShaderNodeNewGeometry"), n.new("ShaderNodeTexVoronoi")
        vor.inputs["Scale"].default_value = 3.2
        l.new(geo.outputs["Position"], vor.inputs["Vector"])
        add = n.new("ShaderNodeMath")
        add.operation = "MULTIPLY_ADD"
        add.inputs[1].default_value, add.inputs[2].default_value = -0.55, 0.22
        l.new(vor.outputs["Distance"], add.inputs[0])
        s = n.new("ShaderNodeMath")
        l.new(value, s.inputs[0]); l.new(add.outputs[0], s.inputs[1])
        value = s.outputs[0]
    r = ramp(n, [(0, shade), (STEP_MID, mid), (STEP_LIGHT, light)])
    l.new(value, r.inputs[0])
    color = r.outputs[0]
    if name == "towerglass":                # hard diagonal sky reflections
        geo, dot, fr, gt, mix = (n.new(t) for t in ("ShaderNodeNewGeometry", "ShaderNodeVectorMath",
                                 "ShaderNodeMath", "ShaderNodeMath", "ShaderNodeMix"))
        dot.operation, fr.operation, gt.operation = "DOT_PRODUCT", "FRACT", "GREATER_THAN"
        dot.inputs[1].default_value = (0.055, 0.055, 0.04)
        gt.inputs[1].default_value = 0.72
        mix.data_type = "RGBA"
        l.new(geo.outputs["Position"], dot.inputs[0]); l.new(dot.outputs["Value"], fr.inputs[0])
        l.new(fr.outputs[0], gt.inputs[0]); l.new(gt.outputs[0], mix.inputs["Factor"])
        cols = [s for s in mix.inputs if s.type == "RGBA"]
        l.new(color, cols[0]); cols[1].default_value = rgb("#A4E4EC")
        color = [s for s in mix.outputs if s.type == "RGBA"][0]
    l.new(color, em.inputs[0])
    return m


# ---------------------------------------------------------------- mesh builder
class Mesh:
    """Collects simple solids with a palette name per face, then makes one object."""

    def __init__(self):
        self.v, self.f, self.m, self.smooth = [], [], [], []

    def face(self, pts, mat, smooth=False):
        i = len(self.v)
        self.v += [tuple(p) for p in pts]
        self._f(range(i, i + len(pts)), mat, smooth)

    def _f(self, idx, mat, smooth=False):
        self.f.append(tuple(idx)); self.m.append(mat); self.smooth.append(smooth)

    def hexa(self, b, t, mat):
        """Solid from 4 bottom and 4 top corners, both counterclockwise from above."""
        i = len(self.v)
        self.v += [tuple(p) for p in (*b, *t)]
        self._f((i + 3, i + 2, i + 1, i), mat)
        self._f((i + 4, i + 5, i + 6, i + 7), mat)
        for a in range(4):
            c = (a + 1) % 4
            self._f((i + a, i + c, i + 4 + c, i + 4 + a), mat)

    def box(self, center, size, mat):
        (x, y, z), (a, b, c) = center, (s / 2 for s in size)
        ring = [(x - a, y - b), (x + a, y - b), (x + a, y + b), (x - a, y + b)]
        self.hexa([(*p, z - c) for p in ring], [(*p, z + c) for p in ring], mat)

    def prism(self, profile, y0, y1, mat):
        """Side profile (x, z), counterclockwise seen from -Y, extruded along Y."""
        i, k = len(self.v), len(profile)
        self.v += [(x, y0, z) for x, z in profile] + [(x, y1, z) for x, z in profile]
        self._f(range(i, i + k), mat)
        self._f(range(i + 2 * k - 1, i + k - 1, -1), mat)
        for a in range(k):
            c = (a + 1) % k
            self._f((i + c, i + a, i + k + a, i + k + c), mat)

    def cyl(self, p0, p1, r, mat, cap=None, seg=20, r1=None):
        p0, p1 = Vector(p0), Vector(p1)
        q = (p1 - p0).to_track_quat("Z", "Y")
        i, r1 = len(self.v), r if r1 is None else r1
        for p, rad in ((p0, r), (p1, r1)):
            self.v += [tuple(p + q @ Vector((rad * math.cos(t), rad * math.sin(t), 0)))
                       for t in (2 * math.pi * s / seg for s in range(seg))]
        for a in range(seg):
            c = (a + 1) % seg
            self._f((i + a, i + c, i + seg + c, i + seg + a), mat, True)
        self._f(range(i + seg - 1, i - 1, -1), cap or mat)
        self._f(range(i + seg, i + 2 * seg), cap or mat)

    def ball(self, c, r, mat, squash=1.0, rings=10, seg=16):
        i = len(self.v)
        for a in range(rings + 1):
            t = math.pi * a / rings
            for s in range(seg):
                p = 2 * math.pi * s / seg
                self.v.append((c[0] + r * math.sin(t) * math.cos(p), c[1] + r * math.sin(t) * math.sin(p),
                               c[2] + r * squash * math.cos(t)))
        for a in range(rings):
            for s in range(seg):
                d = (s + 1) % seg
                self._f((i + a * seg + s, i + (a + 1) * seg + s, i + (a + 1) * seg + d, i + a * seg + d), mat, True)

    def panel(self, quad, uv, mat, lift=0.012):
        """Flat decal on a four-cornered face. quad: bottom-left, bottom-right, top-right, top-left."""
        a, b, c, d = (Vector(p) for p in quad)
        n = (b - a).cross(d - a).normalized() * lift
        self.face([(a * (1 - u) + b * u) * (1 - v) + (d * (1 - u) + c * u) * v + n for u, v in uv], mat)

    def solid(self, quad, uv, mat, out, base=0.0, floor=None):
        """A panel as a solid part that stands out of the face by out meters. base: where it begins, below 0 inside of what it stands on, for a face that
        bends away at its ends. floor: also closes it there, with this material."""
        floor = floor or (OPEN if base < 0 else None)          # no line where it begins inside
        lower, upper = lay(quad, uv, base), lay(quad, uv, out)
        i, k = len(self.v), len(uv)
        self.v += [tuple(p) for p in lower + upper]
        self._f(range(i + k, i + 2 * k), mat)
        for a in range(k):
            c = (a + 1) % k
            self._f((i + a, i + c, i + k + c, i + k + a), mat)
        if floor:
            self._f(range(i + k - 1, i - 1, -1), floor)

    def build(self, name, coll, bevel=0, parent=None, seg=3, loc=(0, 0, 0), rot=0):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        names = list(dict.fromkeys(self.m))
        for x in names:
            me.materials.append(material(x))
        for p, x, s in zip(me.polygons, self.m, self.smooth):
            p.material_index, p.use_smooth = names.index(x), s
        ob = bpy.data.objects.new(name, me)
        collection(coll).objects.link(ob)
        ob.parent = parent
        ob.location, ob.rotation_euler = loc, (0, 0, math.radians(rot))
        if bevel:
            b = ob.modifiers.new("Bevel", "BEVEL")
            b.width, b.segments, b.limit_method, b.angle_limit = bevel, seg, "ANGLE", math.radians(25)
            b.harden_normals = True
            for p in me.polygons:
                p.use_smooth = True
        return ob


def collection(name):
    c = bpy.data.collections.get(name)
    if not c:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c


def lay(quad, uv, out=0.0):
    """Points of a panel, out meters off the face."""
    a, b, c, d = (Vector(p) for p in quad)
    n = (b - a).cross(d - a).normalized() * out
    return [(a * (1 - u) + b * u) * (1 - v) + (d * (1 - u) + c * u) * v + n for u, v in uv]


def rr(u0, v0, u1, v1, r=0.08, rv=None):
    """Rectangle in panel space with cut corners."""
    q = rv if rv is not None else r
    return [(u0 + r, v0), (u1 - r, v0), (u1, v0 + q), (u1, v1 - q), (u1 - r, v1), (u0 + r, v1), (u0, v1 - q), (u0, v0 + q)]


def rounded(u0, v0, u1, v1, r=0.02, rv=None):
    """The same with round corners. For parts that stand out: each bend is so small that no line runs along it into the car."""
    q = rv if rv is not None else r
    turn = [(1 - math.cos(t), 1 - math.sin(t)) for t in (0, math.pi / 6, math.pi / 3, math.pi / 2)]
    corner = lambda u, v, a, b, way: [(u + a * r * x, v + b * q * y) for x, y in turn[::way]]
    return corner(u0, v0, 1, 1, 1) + corner(u1, v0, -1, 1, -1) + corner(u1, v1, -1, -1, 1) + corner(u0, v1, 1, -1, -1)


def slash(u0, u1, v0, v1, lean):
    return [(u0, v0), (u1, v0), (u1 + lean, v1), (u0 + lean, v1)]


# ---------------------------------------------------------------- cars
WHEEL_R = 0.29


# What all cars are made with. Each part is a solid of one color: the game draws the lines, so nothing here is painted to look like one.
# A window is a hole with glass in it, a seam is a groove, lamps, plate and handles stand out. What is only painted on, such as a sign, is of the collection "signs" and has no lines.
OPEN = "open"            # the floor of a hole: left out of the model


def carve(ob, name, root, *cutters):
    """Cuts each of these out of a body. Parts of one cutter must not touch each other."""
    for i, m in enumerate(cutters):
        c = m.build(f"{name}_cut{i}", "cutters", 0, root)
        c.hide_render = True
        b = ob.modifiers.new("Cut", "BOOLEAN")
        b.object, b.operation = c, "DIFFERENCE"
        b.material_mode = "TRANSFER"


def window(d, holes, quad, pane, mat, paint, stripes=(), deep=.040):
    """Glass that sits in a hole. holes: a cutter for the body. stripes: panels of reflections on it, by their corners and material."""
    holes.solid(quad, pane, paint, .05, -deep, OPEN)
    middle = [sum(p[i] for p in pane) / len(pane) for i in (0, 1)]
    d.face(lay(quad, [[m + (x - m) * 1.006 for x, m in zip(p, middle)] for p in pane], -deep - .0005), mat)        # a little larger, so that nothing shows beside it
    for uv, of in stripes:
        d.panel(lay(quad, [(0, 0), (1, 0), (1, 1), (0, 1)], -deep), uv, of, .012)


def groove(m, path, out, across, paint, wide=.012, deep=.014):
    """A cutter for the seam of a door or a lid, along points on the surface. out: away from the car, across: along the surface, square to the seam."""
    out, side = Vector(out), Vector(across).normalized() * wide / 2
    i, k = len(m.v), len(path)
    for p in path:
        p = Vector(p)
        m.v += [tuple(q) for q in (p - side - out * deep, p + side - out * deep, p + side + out * .06, p - side + out * .06)]
    faces = [(3, 2, 1, 0), tuple(4 * (k - 1) + c for c in range(4))] + [(4 * a + c, 4 * a + (c + 1) % 4, 4 * a + 4 + (c + 1) % 4, 4 * a + 4 + c) for a in range(k - 1) for c in range(4)]
    turned = (Vector(path[-1]) - Vector(path[0])).dot(side.cross(out)) < 0
    for f in faces:
        m._f([i + c for c in (f[::-1] if turned else f)], paint)


def shoulder(m, x, s, W, z0, belt, bevel, paint):
    """The seam of a door up a body's side and over its round edge, to below the cabin. s: -1 right, 1 left."""
    groove(m, [(x, s * y, z) for y, z in ((W, z0), (W, belt - bevel), (W - bevel * .29, belt - bevel * .29), (W - bevel, belt))], (0, s, 0), (1, 0, 0), paint)


def pillar(m, quad, s, u, paint):
    """The same up a cabin's side, to the roof. u: along the side, from the tail."""
    u = u if s < 0 else 1 - u
    low, high, end = lay(quad, [(u, 0), (u, .88), (u, .94)])
    groove(m, [low, high, end + Vector((0, s * .02, 0))], (0, s, 0), (1, 0, 0), paint)        # it gets shallower and ends below the roof


def arches(ob, name, root, paint, W, axles, r=None, lip_out=.022, lip_wide=.055):
    """Cut the wheel wells out of a car body and give each a painted lip, so the tyre reads apart from the body."""
    r = r or WHEEL_R
    lip, cut = Mesh(), Mesh()
    for ax in axles:
        cut.cyl((ax, -W - .1, r), (ax, W + .1, r), r + .05, "arch", seg=28)
        for s in (-1, 1):
            n, r0, r1 = 14, r + .045, r + .045 + lip_wide
            arc = [(math.cos(math.pi * i / n), math.sin(math.pi * i / n)) for i in range(n + 1)]
            ring = [(ax + r1 * c, r + r1 * t) for c, t in arc] + [(ax + r0 * c, r + r0 * t) for c, t in arc[::-1]]
            y0, y1 = sorted((s * (W - .03), s * (W + lip_out)))
            lip.prism(ring, y0, y1, paint)
    carve(ob, name, root, cut)
    lip.build(name + "_lips", "carparts", 0, root)


def wheels(d, W, axles):
    for ax in axles:
        for s in (-1, 1):
            y0, y1 = s * (W - .21), s * (W + .005)
            d.cyl((ax, y0, WHEEL_R), (ax, y1, WHEEL_R), WHEEL_R, "tyre", seg=28)
            d.cyl((ax, y1, WHEEL_R), (ax, y1 + s * .012, WHEEL_R), WHEEL_R * .62, "hub", seg=20)
            d.cyl((ax, y1 + s * .012, WHEEL_R), (ax, y1 + s * .022, WHEEL_R), WHEEL_R * .22, "bumper", seg=10)


def car(name, loc, heading, paint, kind="hatch"):
    """Kei car, nose toward +X before heading (degrees) is applied. kind: hatch, police, open, taxi (a longer sedan)."""
    sedan = kind == "taxi"
    root = bpy.data.objects.new(name, None)
    collection("cars").objects.link(root)
    root.location, root.rotation_euler = loc, (0, 0, math.radians(heading))
    W, L0, L1 = (0.80, -2.0, 1.95) if sedan else (0.72, -1.50, 1.50)            # half width, tail, nose
    belt = 0.90 if kind != "open" else 0.80
    ax0, ax1 = (-1.22, 1.28) if sedan else (-0.95, 0.98)                   # axles

    # lower body with wheel arches cut out
    body = Mesh()
    body.prism([(L0 + .05, .24), (L1 - .06, .24), (L1, .42), (L1 - .04, .70), (1.0 if sedan else .78, belt), (L0 + .02, belt), (L0 - .02, .55)],
               -W, W, paint)
    ob = body.build(name + "_body", "cars", .09, root, 4)
    arches(ob, name, root, paint, W, (ax0, ax1))

    d, painted = Mesh(), Mesh()              # details that keep crisp edges, and what is only painted on
    under = Mesh()
    under.box((0, 0, .33), (L1 - L0 - .3, 1.0, .3), "black")
    under.build(name + "_under", "cars", 0, root)
    wheels(d, W, (ax0, ax1))

    bump = Mesh()
    bump.box((L0 + .03, 0, .40), (.20, 2 * W + .04, .20), "bumper" if kind != "open" else paint)
    bump.box((L1 - .05, 0, .38), (.20, 2 * W + .04, .20), "bumper" if kind != "open" else paint)
    bump.build(name + "_bumpers", "cars", .05, root)

    # tail: lamps, plate, handle.  Quad corners run left to right as seen from behind.
    tail = [(L0 - .02, W, .55), (L0 - .02, -W, .55), (L0 + .02, -W, belt), (L0 + .02, W, belt)]
    for u in (.05, .80):
        d.solid(tail, rounded(u, .42, u + .15, .86, .015, .05), "taillamp", .028, -.04)
        d.solid(tail, rounded(u, .16, u + .15, .405, .015, .05), "amber", .020, -.04)
    d.solid(tail, rounded(.36, .14, .64, .56, .008, .025), "plate", .016)
    d.solid(tail, rounded(.40, .68, .60, .78, .01, .03), "trim", .024)

    # nose: lamps, and a grille with bars in a hole
    nose = [(L1, -W, .42), (L1, W, .42), (L1 - .04, W, .70), (L1 - .04, -W, .70)]
    for u in (.07, .73):
        d.solid(nose, rounded(u, .34, u + .20, .92, .015, .06), "headlamp", .024, -.05)
    holes = Mesh()
    holes.solid(nose, rr(.32, .44, .68, .84, .015, .06), "black", .05, -.045, "black")
    for v in (.54, .68):
        d.solid(nose, [(.322, v), (.678, v), (.678, v + .06), (.322, v + .06)], "trim", -.012, -.04)

    # sides: the doors, by the seams around them, with handle and rub strip.  Left to right as seen from outside.
    x, top = ((-1.45, 1.02, .42, -1.02), 1.45) if sedan else ((L0 + .05, .84, .24, L0 + .24), 1.56)      # of the cabin: rear base, front base, front roof, rear roof
    seams, sills = Mesh(), Mesh()
    back, rear, front = (x[0] + (x[1] - x[0]) * u for u in DOORS)           # the sedan has two on each side
    first = back + .51 if sedan else rear                                   # where the lower edge begins: at the wheel
    for s in (-1, 1):
        for at, z in ((rear, .37), (front, .37)) + (((back, .64),) if sedan else ()):
            shoulder(seams, at, s, W, z, belt, .09, paint)
        groove(sills, [(first, s * W, .37), (front - .06, s * W, .37)], (0, s, 0), (0, 0, 1), paint)
        d.solid(side(s, first + .012, front - .012, W, .50, .567), [(0, 0), (1, 0), (1, 1), (0, 1)], "trim", .016)
        for at in (rear, back) if sedan else (rear,):
            d.solid(side(s, at + .09, at + .24, W, .745, .795), rounded(0, 0, 1, 1, .08, .22), "trim", .026)
    carve(ob, name, root, holes, seams, sills)
    for s in (-1, 1):                        # mirrors
        d.box((.57, s * (W + .06), belt + .07), (.05, .16, .04), "trim")
        d.box((.56, s * (W + .24), belt + .13), (.10, .21, .15), "trim")       # far enough out to be seen from behind

    if kind == "open":
        cockpit(d, name, root, W, belt)
    else:
        cabin(d, name, root, paint, W, belt, x, top, DOORS if sedan else DOORS[1:])
    if sedan:                                # green waistband and a roof lamp
        for s in (-1, 1):
            y = s * (W + .005)
            painted.face([(-1.7, y, .72), (1.7, y, .64), (1.7, y, .70), (-1.7, y, .84)][::-s], "green")
        d.box((-.2, 0, 1.51), (.22, .62, .14), "chrome")
        d.box((-.2, 0, 1.51), (.23, .40, .08), "amber")
    if kind == "police":
        for s in (-1, 1):                    # black lower half on the white car
            y = s * (W + .004)
            painted.face([(-.62, y, .30), (.70, y, .30), (.70, y, .62), (-.62, y, .62)][::-s], "black")
        d.box((-.45, 0, 1.60), (.20, .62, .07), "bumper")
        d.cyl((-.45, 0, 1.62), (-.45, 0, 1.80), .13, "beacon", r1=.10)
    d.build(name + "_details", "cars", 0, root)
    if painted.f:
        painted.build(name + "_painted", "signs", 0, root)
    return root


TURNING = False      # the reflections on car windows move as the car turns: Cel.fx draws them, in a strip of glass


def between(uv, v0, v1):
    """The part of a panel from height v0 to v1."""
    for at, side in ((v0, 1), (v1, -1)):
        cut = []
        for (u, v), (s, t) in zip(uv, uv[1:] + uv[:1]):
            if (v - at) * side >= 0:
                cut.append((u, v))
            if (v - at) * (t - at) < 0:
                cut.append((u + (s - u) * (at - v) / (t - v), at))
        uv = cut
    return uv


def side(s, x0, x1, y, z0, z1, y1=None):
    """A flat side of the car as a quad, seen from outside. s: -1 right, 1 left."""
    a, b = (x0, x1) if s < 0 else (x1, x0)
    y1 = y if y1 is None else y1
    return [(a, s * y, z0), (b, s * y, z0), (b, s * y1, z1), (a, s * y1, z1)]


DOORS = .045, .395, .94       # where the seams of the doors are along the cabin, from the tail: the rear door of a sedan, and the front door


def cabin(d, name, root, paint, W, belt, x, top, doors):
    T = W - .10                   # roof height, roof half width
    z0, w0 = belt - .03, W - .015
    B = [(x[0], -w0, z0), (x[1], -w0, z0), (x[1], w0, z0), (x[0], w0, z0)]
    R = [(x[3], -T, top), (x[2], -T, top), (x[2], T, top), (x[3], T, top)]
    c, holes, seams = Mesh(), Mesh(), Mesh()
    c.hexa(B, R, paint)
    ob = c.build(name + "_cabin", "cars", .09, root, 4)

    def glass(q, pane, mat, v0, v1, stripes):
        window(d, holes, q, pane, mat, paint, [(between(pane, v0, v1), "turning")] if TURNING else [(slash(u0, u1, v0, v1, lean), "glint") for u0, u1, lean in stripes])

    rear = [B[3], B[0], R[0], R[3]]
    glass(rear, rr(.09, .20, .91, .84, .05, .08), "glass", .26, .76, [(.20, .30, .12), (.35, .39, .12)])
    d.panel(lay(rear, [(0, 0), (1, 0), (1, 1), (0, 1)], -.040), [(.50, .20), (.53, .20), (.74, .40), (.72, .43)], "trim", .018)       # the wiper lies on the glass, and so casts no shadow
    glass([B[1], B[2], R[2], R[1]], rr(.08, .10, .92, .88, .05, .08), "glass", .16, .82, [(.18, .32, .14), (.38, .43, .14)])
    for s, q in ((-1, [B[0], B[1], R[1], R[0]]), (1, [B[2], B[3], R[3], R[2]])):
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        flip = 1 if s < 0 else -1
        small = [(f(u), v) for u, v in [(.07, .16), (.37, .16), (.37, .86), (.11, .86), (.07, .78)]][::flip]
        large = [(f(u), v) for u, v in [(.42, .16), (.89, .16), (.92, .24), (.89, .86), (.42, .86)]][::flip]
        glass(q, large, "glassdark", .20, .82, [(.47, .55, .10), (.60, .63, .10)])
        glass(q, small, "glassdark", .20, .82, [(.13, .18, .08)])
        for u in doors:
            pillar(seams, q, s, u, paint)
    carve(ob, name + "_cabin", root, holes, seams)


def kei_truck(name, loc, heading, paint="white", load=True):
    """Cab-over kei truck with a drop-side bed."""
    root = bpy.data.objects.new(name, None)
    collection("cars").objects.link(root)
    root.location, root.rotation_euler = loc, (0, 0, math.radians(heading))
    W, axles = .72, (-.95, .92)
    low = Mesh()
    low.prism([(-1.62, .34), (1.60, .24), (1.64, .42), (1.62, .72), (.42, .72), (.42, .60), (-1.62, .60)], -W, W, paint)
    arches(low.build(name + "_body", "cars", .05, root), name, root, paint, W, axles)
    d = Mesh()
    d.box((0, 0, .33), (2.9, .9, .26), "black")
    wheels(d, W, axles)
    bed = Mesh()                             # floor, four gates
    bed.box((-.62, 0, .68), (2.02, 2 * W + .04, .10), "gray")
    for s in (-1, 1):
        bed.box((-.62, s * (W - .01), .88), (2.02, .06, .34), paint)
    for x in (-1.60, .36):
        bed.box((x, 0, .88), (.06, 2 * W, .34), paint)
    bed.build(name + "_bed", "cars", 0, root)
    if load:
        for x, y, s, k in ((-1.2, -.3, .52, "orange"), (-1.15, .34, .46, "green"), (-.55, .05, .6, "wood"), (.02, -.3, .46, "yellow")):
            d.box((x, y, .74 + s / 2), (s, s, s), k)
    top, T, z0 = 1.74, W - .07, .70
    B = [(.44, -W + .01, z0), (1.58, -W + .01, z0), (1.58, W - .01, z0), (.44, W - .01, z0)]
    R = [(.46, -T, top), (1.20, -T, top), (1.20, T, top), (.46, T, top)]
    c = Mesh()
    c.hexa(B, R, paint)
    cab, holes, seams, sills = c.build(name + "_cab", "cars", .07, root, 4), Mesh(), Mesh(), Mesh()
    glint = lambda *stripes: [(slash(*uv), "glint") for uv in stripes]
    window(d, holes, [B[1], B[2], R[2], R[1]], rr(.07, .22, .93, .90, .04, .06), "glass", paint, glint((.18, .30, .28, .84, .12), (.36, .40, .28, .84, .12)))
    window(d, holes, [B[3], B[0], R[0], R[3]], rr(.14, .42, .86, .86, .04, .06), "glassdark", paint)
    for s, q in ((-1, [B[0], B[1], R[1], R[0]]), (1, [B[2], B[3], R[3], R[2]])):
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        w = [(f(u), v) for u, v in [(.14, .34), (.86, .34), (.84, .88), (.14, .88)]][::1 if s < 0 else -1]
        window(d, holes, q, w, "glassdark", paint, glint((.34, .46, .39, .84, .10)))
        for u in (.075, .93):
            pillar(seams, q, s, u, paint)
        groove(sills, lay(q, [(f(.075), .06), (f(.93), .06)]), (0, s, 0), (0, 0, 1), paint)
        d.solid(q, rounded(min(f(.14), f(.28)), .16, max(f(.14), f(.28)), .22, .015, .015), "trim", .024)
        d.box((1.42, s * (W + .08), 1.18), (.08, .16, .20), "trim")
    carve(cab, name + "_cab", root, holes, seams, sills)
    nose = [(1.64, -W, .42), (1.64, W, .42), (1.62, W, .72), (1.62, -W, .72)]
    for u in (.06, .76):
        d.solid(nose, rounded(u, .30, u + .18, .90, .015, .06), "headlamp", .024, -.04)
    d.solid(nose, rounded(.36, .30, .64, .72, .008, .03), "yellow", .016)
    tail = [(-1.62, W, .36), (-1.62, -W, .36), (-1.62, -W, .60), (-1.62, W, .60)]
    for u in (.06, .80):
        d.solid(tail, rounded(u, .2, u + .14, .8, .012, .05), "taillamp", .022, -.03)
    d.solid(tail, rounded(.38, .14, .62, .86, .008, .03), "yellow", .016, -.03)
    bump = Mesh()
    bump.box((1.60, 0, .34), (.18, 2 * W + .02, .16), "bumper")
    bump.build(name + "_bumper", "cars", .04, root)
    d.build(name + "_details", "cars", 0, root)
    return root


def cockpit(d, name, root, W, belt):
    m = Mesh()
    m.box((-.30, 0, belt + .01), (1.15, 1.16, .05), "black")
    for y in (-.30, .30):
        m.box((-.62, y, belt + .16), (.16, .42, .42), "black")
    m.build(name + "_seats", "cars", .04, root)
    a, b = .62, .28                          # windshield base and top
    q = [(a, -W + .06, belt), (a, W - .06, belt), (b, W - .14, belt + .42), (b, -W + .14, belt + .42)]
    d.panel(q, [(0, 0), (1, 0), (1, 1), (0, 1)], "glass", 0)
    d.panel(q, slash(.2, .35, .06, .94, .12), "glint", .012)
    for i, j in ((0, 3), (3, 2), (1, 2)):
        d.cyl(q[i], q[j], .025, "black", seg=8)
    y = -.30                                 # driver on the right, as in Japan
    d.cyl((-.42, y, belt), (-.42, y, belt + .34), .17, "yellow", r1=.11)
    d.ball((-.40, y, belt + .50), .15, "skin")
    d.ball((-.44, y, belt + .54), .165, "black", .9)


# ---------------------------------------------------------------- street furniture and trees
def signal(m, center, facing, lit, horizontal=True):
    """Lamp housing. facing: unit (x, y). Order from the viewer's left: blue-green, amber, red."""
    c, f = Vector(center), Vector((*facing, 0))
    right = Vector((-f.y, f.x, 0))           # viewer's right when looking at the lamps
    up = Vector((0, 0, 1))
    along = right if horizontal else up * -1
    size = [abs(x) for x in (along * 1.75 + f * .30)]
    size = [size[0] or .62, size[1] or .62, size[2] or .62]
    m.box(c, size, "pole")
    names = ["sig_blue", "amber", "taillight"] if horizontal else ["taillight", "amber", "sig_blue"]
    for i, k in enumerate(names):
        p = c + along * (i - 1) * .54 + f * .15
        on = k == {"red": "taillight", "blue": "sig_blue"}[lit]
        mat = {"sig_blue": "sig_blue" if on else "teal", "amber": "sig_amber", "taillight": "sig_red" if on else "sig_off"}[k]
        m.cyl(p, p + f * .03, .21, "black", cap=mat, seg=18)
        m.box(p + f * .14 + up * .23, [abs(v) or .05 for v in (right * .44 + f * .26)], "pole")


def traffic_light(name, base, arm, facing, lit):
    """Pole with an arm vector (x, y) that carries a horizontal signal."""
    m, b, a = Mesh(), Vector((*base, 0)), Vector((*arm, 0))
    m.cyl(b, b + Vector((0, 0, 6.5)), .11, "pole", seg=12)
    m.cyl(b, b + Vector((0, 0, .5)), .19, "pole", seg=12)
    m.cyl(b + Vector((0, 0, 6.1)), b + a + Vector((0, 0, 6.3)), .07, "pole", seg=10)
    signal(m, b + a + Vector((0, 0, 6.0)), facing, lit)
    signal2 = b + Vector((*facing, 0)) * .28 + Vector((0, 0, 3.0))   # pedestrian lamp
    m.box(signal2, (.42, .30, .86), "pole")
    for dz, k in ((.2, "sig_red" if lit == "red" else "sig_off"), (-.2, "sig_blue" if lit == "blue" else "teal")):
        p = signal2 + Vector((*facing, 0)) * .15 + Vector((0, 0, dz))
        size = [abs(v) or .30 for v in Vector((*facing, 0)) * .03]
        m.box(p, size, k)
    m.build(name, "props")


def guardrail(name, pts):
    m = Mesh()
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        a, b = Vector((x0, y0, .15)), Vector((x1, y1, .15))
        n = max(1, round((b - a).length / 1.6))
        for z in (.42, .74):
            m.cyl(a + Vector((0, 0, z)), b + Vector((0, 0, z)), .045, "white", seg=8)
        for i in range(n + 1):
            p = a.lerp(b, i / n)
            m.cyl(p, p + Vector((0, 0, .82)), .055, "white", seg=8)
    m.build(name, "rails")


def cone(name):
    """A road cone, red with two white bands, on a square foot."""
    m = Mesh()
    m.box((0, 0, .02), (.38, .38, .04), "vermilion")
    r = lambda z: .15 - (z - .04) * .175
    for z0, z1, color in ((.04, .24, "vermilion"), (.24, .36, "white"), (.36, .46, "vermilion"), (.46, .56, "white"), (.56, .70, "vermilion")):
        m.cyl((0, 0, z0), (0, 0, z1), r(z0), color, r1=r(z1))
    m.build(name, "props")


def barrel(name):
    """An oil drum with two ribs, a rim at both ends and a white label."""
    m = Mesh()
    m.cyl((0, 0, .015), (0, 0, .865), .275, "blue", seg=24)
    for z in (0, .28, .565, .845):
        m.cyl((0, 0, z), (0, 0, z + .035), .29, "blue", seg=24)
    m.cyl((.14, 0, .865), (.14, 0, .885), .035, "chrome", seg=10)
    m.build(name, "props")


def crate(name, size=.7):
    """A wooden box: boards around every edge, a slanted one on each side, and darker planks behind them."""
    m, h, t = Mesh(), size / 2, .085
    m.box((0, 0, h), (size - .05,) * 3, "wood")
    e = h - t / 2
    for a in (-e, e):
        for b in (-e, e):
            m.box((a, b, h), (t, t, size), "crate")
            m.box((0, a, h + b), (size - 2 * t, t, t), "crate")
            m.box((a, 0, h + b), (t, size - 2 * t, t), "crate")
    n, w = h - t, .05                        # the slanted boards, as wide as the others and 1 cm behind them
    for x, y in ((1, 0), (0, 1), (-1, 0), (0, -1)):
        at = lambda u, z, d: (x * d - y * u, y * d + x * u, h + z)
        c = [(-n, -n), (-n + 2 * w, -n), (n, n - 2 * w), (n, n), (n - 2 * w, n), (-n, -n + 2 * w)]
        i = len(m.v)
        m.v += [at(u, z, h - .012) for u, z in c]
        m._f(range(i, i + 6), "crate")
    m.build(name, "props")


def carton(name, length=.6, width=.45, height=.4):
    """A cardboard box with tape along its lid, down both ends, and a mark on its long sides."""
    m, x, y = Mesh(), length / 2, width / 2
    m.box((0, 0, height / 2), (length, width, height), "cardboard")
    m.panel([(-x, -y, height), (x, -y, height), (x, y, height), (-x, y, height)], [(0, .42), (1, .42), (1, .58), (0, .58)], "white", .004)
    for s in (-1, 1):
        end = [(s * x, -s * y, 0), (s * x, s * y, 0), (s * x, s * y, height), (s * x, -s * y, height)]
        m.panel(end, [(.42, .62), (.58, .62), (.58, 1), (.42, 1)], "white", .004)
        side = [(s * -x, s * -y, 0), (s * x, s * -y, 0), (s * x, s * -y, height), (s * -x, s * -y, height)]
        for u in (.66, .8):                  # two arrows: this side up
            m.panel(side, [(u, .3), (u + .04, .3), (u + .04, .6), (u + .075, .6), (u + .02, .8), (u - .035, .6), (u, .6)], "vermilion", .004)
    m.build(name, "props")


def tree(m, x, y, size=1.0, leaf="leaf"):
    m.cyl((x, y, 0), (x, y, 1.5 * size), .16 * size, "trunk", seg=8)
    for i in range(9):
        a = i * 2.4
        r = (0 if i == 0 else .85) * size
        m.ball((x + r * math.cos(a), y + r * math.sin(a), (2.7 - .16 * i + random.uniform(-.1, .2)) * size if i else 3.1 * size),
               random.uniform(.85, 1.1) * size, leaf, .9, 8, 12)


# ---------------------------------------------------------------- towers
def tower(name, x, y, w, dep, h, wall, style):
    """style: bands (window strips), grid (single windows), fins (strips behind vertical ribs)."""
    m = Mesh()
    m.box((x, y, h / 2), (w, dep, h), wall)
    m.box((x, y, 1.9), (w + .5, dep + .5, 3.8), "wall_gray" if wall != "wall_gray" else "wall_cream")
    m.box((x, y, 2.0), (w + .7, dep + .7, 2.3), "towerglass")
    m.box((x, y, h + .3), (w + .5, dep + .5, .8), wall)
    m.box((x + w * .1, y, h + 1.6), (w * .4, dep * .4, 2.2), "wall_gray")
    floors = int((h - 5.5) / 2.4)
    if style in ("bands", "fins"):
        for i in range(floors):
            m.box((x, y, 5.8 + i * 2.4), (w + .12, dep + .12, 1.25), "towerglass")
        t = .45
        for sx in (-1, 1):                   # solid corners frame the strips
            for sy in (-1, 1):
                m.box((x + sx * (w / 2 - t), y + sy * (dep / 2 - t), h / 2 + 2), (2 * t + .3, 2 * t + .3, h - 4), wall)
    if style == "fins":
        for k in range(1, int(w / 1.6)):
            for sy in (-1, 1):
                m.box((x - w / 2 + k * w / int(w / 1.6), y + sy * dep / 2, h / 2 + 2), (.28, .5, h - 4), wall)
        for k in range(1, int(dep / 1.6)):
            for sx in (-1, 1):
                m.box((x + sx * w / 2, y - dep / 2 + k * dep / int(dep / 1.6), h / 2 + 2), (.5, .28, h - 4), wall)
    if style == "grid":
        for sx, sy, span in ((0, -1, w), (0, 1, w), (-1, 0, dep), (1, 0, dep)):
            n = int(span / 1.7)
            for i in range(floors):
                for k in range(n):
                    o = (k + .5) * span / n - span / 2
                    c = (x + (sx * w / 2 if sx else o), y + (sy * dep / 2 if sy else o), 5.8 + i * 2.4)
                    m.box(c, (.1 if sx else .95, .1 if sy else .95, 1.35), "towerglass")
    m.build(name, "towers")


# ---------------------------------------------------------------- sky
def sky():
    m = Mesh()
    m.ball((0, 0, 0), 600, "glint", 1, 24, 48)
    ob = m.build("sky", "sky")
    ob.visible_shadow = False
    mat = bpy.data.materials.new("skymat")
    mat.use_nodes = True
    n, l = mat.node_tree.nodes, mat.node_tree.links
    n.clear()
    geo, sep, mr = n.new("ShaderNodeNewGeometry"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = 0, 210
    r = ramp(n, [(i / 7, [a + (b - a) * i / 7 for a, b in zip(rgb(SKY_LOW), rgb(SKY_TOP))]) for i in range(8)])
    em, out = n.new("ShaderNodeEmission"), n.new("ShaderNodeOutputMaterial")
    l.new(geo.outputs["Position"], sep.inputs[0]); l.new(sep.outputs["Z"], mr.inputs[0])
    l.new(mr.outputs[0], r.inputs[0]); l.new(r.outputs[0], em.inputs[0]); l.new(em.outputs[0], out.inputs[0])
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    c = Mesh()                               # flat clouds: discs, a pale one just below each white one
    for cx, cz, s in ((-30, 118, 1.0), (42, 142, 1.25), (6, 84, .7), (-150, 150, 1.6), (190, 120, 1.6)):
        for dx, dz, r in ((-20, 0, 7), (-10, 4, 10), (2, 7, 12), (13, 3, 9), (23, 0, 6)):
            for mat_name, off, y in (("cloud_low", -2.2, 501), ("cloud", 0, 500)):
                pts = [(cx + s * (dx + r * 1.25 * math.cos(t)), y, cz + s * (max(dz + r * .62 * math.sin(t), -2.5) + off))
                       for t in (2 * math.pi * i / 22 for i in range(22))]
                c.face(pts, mat_name)
    c.build("clouds", "sky").visible_shadow = False


# ---------------------------------------------------------------- light, lines, cameras
def look(scene):
    scene.render.engine = "BLENDER_EEVEE"
    scene.view_settings.view_transform = "Standard"
    scene.eevee.taa_render_samples = 16
    w = scene.world or bpy.data.worlds.new("World")
    scene.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0, 0, 0, 1)
    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy, sun.angle = math.pi, 0
    sun.shadow_filter_radius, sun.shadow_maximum_resolution = 0, .0005
    ob = bpy.data.objects.new("Sun", sun)
    ob.rotation_euler = SUN.to_track_quat("Z", "Y").to_euler()
    scene.collection.objects.link(ob)

    scene.render.use_freestyle = True
    vl = scene.view_layers[0]
    vl.use_freestyle = True
    fs = vl.freestyle_settings
    fs.crease_angle = math.radians(140)
    for ls in list(fs.linesets):
        fs.linesets.remove(ls)
    for coll, color, width, crease in (("cars", INK, 2.0, True), ("carparts", INK, 1.6, False), ("buildings", INK, 1.3, True), ("props", INK, 1.6, True), ("rails", INK_TOWER, .7, False),
                                       ("trees", INK_LEAF, 1.6, False), ("towers", INK_TOWER, 1.0, False)):
        ls = fs.linesets.new(coll)
        ls.select_by_collection, ls.collection = True, collection(coll)
        ls.select_silhouette, ls.select_border, ls.select_crease = True, coll in ("cars", "buildings"), crease
        ls.linestyle.color, ls.linestyle.thickness = rgb(color)[:3], width


def camera(name, pos, target=None, lens=35, shift=0):
    """Without a target the camera looks level up the street; shift moves the horizon and keeps walls vertical."""
    cam = bpy.data.cameras.new(name)
    cam.lens, cam.shift_y, cam.clip_end = lens, shift, 2000
    ob = bpy.data.objects.new(name, cam)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = pos
    d = (Vector(target) - Vector(pos)) if target else Vector((0, 1, 0))
    ob.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return ob


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 backups
    MATS.clear()
    random.seed(7)
    return bpy.context.scene


def arguments(views):
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--views", default=views)
    ap.add_argument("--scale", type=int, default=100)
    ap.add_argument("--save", action="store_true")
    return ap.parse_args(sys.argv[sys.argv.index("--") + 1:])


def render(scene, cams, views, a, mock, blend):
    """cams: view name -> (camera object, title). The title is burned into the image."""
    r = scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = 1280, 960, a.scale
    r.use_stamp = True
    for f in ("date", "time", "render_time", "frame", "scene", "camera", "filename", "lens", "marker", "memory", "hostname",
              "frame_range", "sequencer_strip"):
        if hasattr(r, "use_stamp_" + f):
            setattr(r, "use_stamp_" + f, False)
    r.use_stamp_note, r.stamp_font_size = True, max(10, int(26 * a.scale / 100))
    r.stamp_background = (0, 0, 0, .75)
    scene.camera = cams[views[0]][0]
    if a.save:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), blend))
    for v in views:
        scene.camera, r.stamp_note_text = cams[v][0], f"{cams[v][1]} - mock {mock}"
        r.filepath = os.path.join(a.out, v + ".png")
        bpy.ops.render.render(write_still=True)
