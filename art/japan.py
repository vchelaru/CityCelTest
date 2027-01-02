"""Japanese buildings, signs and street furniture for the toy city.

Every builder works in its own space: front wall at y=0 facing -Y, centered on x=0, depth toward +Y.
place=(x, y, turn): turn 0 faces the camera side (-Y), 90 faces +X (left side of a street), -90 faces -X (right side).
Scale: a floor is 3 m, a door 2 m.
"""
import math
import os
import random

import bpy
from mathutils import Vector

from kit import Mesh, collection, material, slash, tree

FONT = next((f for f in ("/System/Library/Fonts/ヒラギノ角ゴシック W8.ttc", "C:\\Windows\\Fonts\\YuGothB.ttc") if os.path.exists(f)), "")      # on a Mac, and on Windows, where the letters are a little thinner
UP = Vector((0, 0, 1))


def far():
    """Whether the piece is built for the distance, see bigcity.FAR: then what nobody sees from 250 m on is left out."""
    import bigcity
    return bigcity.FAR
_glyphs = {}
raised = []                                  # (x0, y0, x1, y1, z) of the scene's raised ground, filled by scenes.slabs


def ground_z(x, y):
    """Height of the ground at a point, so nothing on a sidewalk stands buried in it."""
    return max([z for x0, y0, x1, y1, z in raised if x0 <= x <= x1 and y0 <= y <= y1], default=0)


# ---------------------------------------------------------------- lettering
def glyph(ch):
    """Triangles of one character in a unit em box centered on the origin, facing +Z."""
    if not _glyphs:
        probe = [_raw("国"), _raw("国国")]
        w = [max(v[0] for v in p[0]) - min(v[0] for v in p[0]) for p in probe]
        _glyphs["em"] = w[1] - w[0]
        zs = [v[1] for v in probe[0][0]]
        _glyphs["mid"] = (max(zs) + min(zs)) / 2
    if ch not in _glyphs:
        verts, faces = _raw(ch)
        if not faces:
            raise ValueError(f"the font has no shape for {ch!r}")
        em, mid = _glyphs["em"], _glyphs["mid"]
        x = em / 2 if ord(ch) > 0x2E80 else (max(v[0] for v in verts) + min(v[0] for v in verts)) / 2
        _glyphs[ch] = [((a - x) / em, (b - mid) / em) for a, b in verts], faces
    return _glyphs[ch]


def _raw(text):
    font = next((f for f in bpy.data.fonts if f.filepath == FONT), None) or bpy.data.fonts.load(FONT)
    cu = bpy.data.curves.new("glyph", "FONT")
    cu.body, cu.font, cu.fill_mode, cu.resolution_u = text, font, "FRONT", 4
    ob = bpy.data.objects.new("glyph", cu)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    out = [tuple(v.co[:2]) for v in me.vertices], [tuple(p.vertices) for p in me.polygons]
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    return out


class Site:
    """The meshes of one building: m solid parts, t lettering (kept out of the outline set)."""

    def __init__(self, name, place, coll="buildings"):
        self.name, self.place, self.coll, self.m, self.t = name, place, coll, Mesh(), Mesh()

    def done(self):
        x, y, turn = self.place
        z = ground_z(x, y)
        self.m.build(self.name, self.coll, loc=(x, y, z), rot=turn)
        if self.t.f:
            self.t.build(self.name + "_text", "signs", loc=(x, y, z), rot=turn)

    # a wall is (origin, normal): u runs to the viewer's right, z up, out away from the wall
    def slab(self, wall, u, z, w, h, t, mat, out=0.0):
        o, n = wall
        r = UP.cross(n)
        c = o + r * u + UP * z
        q = [c + r * a * w / 2 + n * b for a, b in ((-1, out + t), (1, out + t), (1, out), (-1, out))]
        self.m.hexa([p - UP * h / 2 for p in q], [p + UP * h / 2 for p in q], mat)

    def flat(self, wall, pts, mat, out=0.0):
        o, n = wall
        r = UP.cross(n)
        self.m.face([o + r * u + UP * z + n * out for u, z in pts], mat)

    def text(self, wall, s, u, z, w, h, mat, out, vertical=False, ball=0.0):
        """Fit s into a w by h box centered at (u, z). ball: radius of a round lantern to wrap the letters around."""
        o, n = wall
        r = UP.cross(n)
        k = len(s)
        size = min(w * .92, h * .96 / k) if vertical else min(h * .86, w * .96 / k)
        step = min(h / k, size * 1.25) if vertical else min(w / k, size * 1.12)
        for i, ch in enumerate(s):
            d = i - (k - 1) / 2
            c = o + n * out + r * (u if vertical else u + d * step) + UP * (z - d * step if vertical else z)
            verts, faces = glyph(ch)
            turned = vertical and ch in "ー〜（）"
            base = len(self.t.v)
            for a, b in verts:
                a, b = (b, -a) if turned else (a, b)
                bend = 0
                if ball:                     # lanterns are 1.35 times as tall as wide
                    dz = b * size - (d * step if vertical else 0)
                    bend = ball * (math.sqrt(max(1 - (a * size / ball) ** 2 - (dz / ball / 1.35) ** 2, 0)) - 1)
                self.t.v.append(tuple(c + r * a * size + UP * b * size + n * bend))
            for f in faces:
                self.t._f([base + j for j in f], mat)

    # ------------------------------------------------ parts
    def window(self, wall, u, z, w, h, frame="chrome", panes=2, glint=True):
        self.slab(wall, u, z, w + .16, h + .16, .06, frame)
        self.slab(wall, u, z, w, h, .02, "towerglass" if w > 2.6 else "glassdark", .06)
        for i in range(1, panes):
            self.slab(wall, u - w / 2 + i * w / panes, z, .07, h, .03, frame, .07)
        if glint:
            for a, b in ((.12, .24), (.30, .34)):
                self.flat(wall, [(u - w / 2 + p * w * .8, z - h * .42 + q * h * .84) for p, q in slash(a, b, 0, 1, .16)], "glint", .085)

    def sign(self, wall, s, u, z, w, h, board, ink, t=.14, out=0.0, vertical=False, rim=None):
        if rim:
            self.slab(wall, u, z, w + .14, h + .14, t - .03, rim, out)
        self.slab(wall, u, z, w, h, t, board, out)
        self.text(wall, s, u, z, w * .92, h * .92, ink, out + t + .012, vertical)

    def blade(self, wall, u, z, w, h, s, board, ink, gap=.18):
        """Sign that sticks out from the wall and reads from both ends of the street."""
        o, n = wall
        r = UP.cross(n)
        c = o + r * u + n * (gap + w / 2)
        self.slab(wall, u, z, .16, h, w, board, gap)
        for dz in () if far() else (-.36, .36):
            self.slab(wall, u, z + dz * h, .06, .06, gap, "pole")
        for side in (-1, 1):
            self.text((c + r * side * .08, r * side), s, 0, z, w * .9, h * .94, ink, .012, True)

    def door(self, wall, u, w=1.8, h=2.1, frame="chrome", glass="towerglass", base=.15):
        z = base + h / 2
        self.slab(wall, u, z, w + .2, h + .1, .05, frame)
        for s in (-1, 1):
            self.slab(wall, u + s * w / 4, z, w / 2 - .1, h - .14, .03, glass, .05)
            if not far():
                self.slab(wall, u + s * .10, z, .04, .4, .05, "bumper", .08)

    def awning(self, wall, u, z, w, reach, colors, drop=.45):
        o, n = wall
        r = UP.cross(n)
        k = max(2, round(w / .5))
        for i in range(k):
            a, b = u - w / 2 + i * w / k, u - w / 2 + (i + 1) * w / k
            q = [o + r * a + UP * z, o + r * b + UP * z, o + r * b + n * reach + UP * (z - drop), o + r * a + n * reach + UP * (z - drop)]
            c = colors[i % len(colors)]
            self.m.face([q[3], q[2], q[1], q[0]], c)
            if not far():
                self.m.face([q[0] - UP * .03, q[1] - UP * .03, q[2] - UP * .03, q[3] - UP * .03], c)
            self.m.face([q[3] - UP * .24, q[2] - UP * .24, q[2], q[3]], c)

    def noren(self, wall, s, u, z, w, h, cloth, ink, out=.16):
        """Split shop curtain, one character to a strip."""
        k = len(s)
        self.slab(wall, u, z + h / 2 + .04, w + .3, .05, .05, "wood_dark", out)
        for i, ch in enumerate(s):
            c = u + (i - (k - 1) / 2) * w / k
            self.slab(wall, c, z, w / k - .05, h, .03, cloth, out)
            self.text(wall, ch, c, z, w / k * .8, h * .8, ink, out + .042)

    def lantern(self, wall, s, u, z, r=.26, out=.34, paper="vermilion", ink="ink"):
        o, n = wall
        c = o + UP.cross(n) * u + n * out + UP * z
        self.m.ball(c, r, paper, 1.35, 8, 14)
        if far():
            return
        for d in (-1, 1):
            self.m.cyl(c + UP * d * r * 1.22, c + UP * d * r * 1.42, r * .55, "black", seg=12)
        self.m.cyl(c + UP * r * 1.4, c + UP * (r * 1.4 + .25), .015, "black", seg=5)
        self.text(wall, s, u, z, r * .95, r * 1.7, ink, out + r + .012, True, r)

    def ac(self, wall, u, z):
        self.slab(wall, u, z, .80, .56, .30, "chrome", .05)
        if far():
            return
        o, n = wall
        c = o + UP.cross(n) * (u - .1) + UP * z + n * .35
        self.m.cyl(c, c + n * .02, .21, "bumper", seg=14)

    def banner(self, wall, s, u, out, cloth, ink, h=1.5, both=False):
        """Nobori: a tall flag on a pole standing in front of the shop. both: it reads from behind too."""
        if not far():
            self.slab(wall, u - .27, 1.05, .04, 2.1, .04, "white", out)
        self.slab(wall, u, 1.25, .5, h, .02, cloth, out)
        self.text(wall, s, u, 1.25, .42, h * .94, ink, out + .035, True)
        if both:
            self.text((wall[0], -wall[1]), s, -u, 1.25, .42, h * .94, ink, .015 - out, True)

    def crates(self, wall, u, out, goods):
        for i, g in enumerate(goods):
            c = u + (i - (len(goods) - 1) / 2) * .72
            self.slab(wall, c, .45, .66, .6, .60, "wood", out)
            if far():                        # the goods as one layer
                self.slab(wall, c, .80, .56, .14, .44, g, out + .08)
                continue
            o, n = wall
            for a in (-.18, 0, .18):
                for b in (.14, .40):
                    self.m.ball(o + UP.cross(n) * (c + a) + n * (out + b) + UP * .80, .115, g, 1, 5, 8)


def walls(w, d):
    """front, left side, right side (as seen from the front)."""
    return ((Vector((0, 0, 0)), Vector((0, -1, 0))), (Vector((-w / 2, d / 2, 0)), Vector((-1, 0, 0))),
            (Vector((w / 2, d / 2, 0)), Vector((1, 0, 0))))


def gable(site, w, d, z, rise, tile, over=.55, x=0, y=None, along="x", ridge=True):
    """Tiled gable roof over a w by d plan whose eaves sit at z. along: direction of the ridge."""
    y = d / 2 if y is None else y
    L, S = (w, d) if along == "x" else (d, w)
    L, S = L / 2 + over, S / 2 + over
    pt = (lambda a, b, c: Vector((x + a, y + b, c))) if along == "x" else (lambda a, b, c: Vector((x + b, y - a, c)))
    drop = rise * over / (S - over)
    m, t = site.m, .16
    for s in (-1, 1):
        e = [pt(-L * s, s * S * -1, z - drop), pt(L * s, s * S * -1, z - drop), pt(L * s, 0, z + rise), pt(-L * s, 0, z + rise)]
        # e runs around the slope counterclockwise seen from outside
        m.hexa([p - UP * 0 for p in e], [p + UP * t for p in e], tile)
        k = max(3, round(2 * L / .55))
        for i in range(0 if far() else k + 1):               # tile ribs down the slope
            f = i / k
            a, b = e[0].lerp(e[1], f) + UP * (t + .03), e[3].lerp(e[2], f) + UP * (t + .03)
            m.cyl(a, b, .05, tile, seg=6)
    if ridge:
        a, b = pt(-L - .05, 0, z + rise + t + .05), pt(L + .05, 0, z + rise + t + .05)
        m.cyl(a, b, .13, tile, seg=4 if far() else 8)
    return pt


def gable_end(site, w, d, z, rise, mat, x=0, y=None, along="x"):
    """Fill the triangles under a gable roof."""
    y = d / 2 if y is None else y
    L, S = (w / 2, d / 2) if along == "x" else (d / 2, w / 2)
    pt = (lambda a, b, c: (x + a, y + b, c)) if along == "x" else (lambda a, b, c: (x + b, y - a, c))
    for s in (-1, 1):
        site.m.face([pt(s * L, -S * s, z), pt(s * L, S * s, z), pt(s * L, 0, z + rise)], mat)


def pent(site, wall, u, z, w, reach, tile, drop=.45):
    """Small tiled eave along a wall."""
    o, n = wall
    r = UP.cross(n)
    q = [o + r * (u - w / 2) + n * reach + UP * (z - drop), o + r * (u + w / 2) + n * reach + UP * (z - drop),
         o + r * (u + w / 2) + UP * z, o + r * (u - w / 2) + UP * z]
    site.m.hexa(q, [p + UP * .13 for p in q], tile)
    k = max(3, round(w / .5))
    for i in range(0 if far() else k + 1):
        site.m.cyl(q[0].lerp(q[1], i / k) + UP * .15, q[3].lerp(q[2], i / k) + UP * .15, .045, tile, seg=6)


# ---------------------------------------------------------------- shops at street level
SHOPS = {   # word on the board, board, lettering, awning, extras
    "book": ("本", "書店", "blue", "white", ("blue", "white")),
    "drug": ("薬", "くすり", "green", "white", ("green", "white")),
    "cafe": ("喫茶", "コーヒー", "wood_dark", "yellow", ("wood", "stone")),
    "flower": ("花", "はな屋", "pink", "white", ("pink", "white")),
    "fruit": ("八百屋", "くだもの", "green", "yellow", ("green", "yellow")),
    "bakery": ("パン", "ベーカリー", "orange", "white", ("orange", "white")),
    "fish": ("魚", "さかな", "indigo", "white", ("blue", "white")),
    "bento": ("弁当", "お弁当", "red", "white", ("red", "white")),
    # after the blue tent of Vivo Adachi, a small Italian restaurant with pizza in Hokima, Adachi, Tokyo. Its blue is the body of "Pizza blue" in paint.txt
    "pizza": ("ピザ", "ピザ", "blue", "white", ("blue", "white")),
}


def shopfront(site, wall, w, kind):
    word, long, board, ink, stripes = SHOPS[kind]
    site.slab(wall, 0, 1.45, w - .5, 2.7, .05, "wood_dark" if kind == "cafe" else "chrome")
    dx = w * .22
    site.door(wall, dx, 1.5, 2.1)
    site.window(wall, -w * .20, 1.35, w * .42, 1.7, "wood" if kind == "cafe" else "chrome", 2)
    site.sign(wall, long, 0, 3.15, w - .4, .62, board, ink, .16)
    site.awning(wall, 0, 2.80, w - .3, 1.0, stripes)
    if kind == "fruit":
        site.crates(wall, -w * .2, .25, ("red", "orange", "leaf"))
    elif kind == "flower":
        site.crates(wall, -w * .2, .25, ("pink", "yellow", "white"))
    elif kind == "fish":
        site.crates(wall, -w * .2, .25, ("white", "blue", "white"))


NOBORI = {"book": "古本", "drug": "お薬", "cafe": "ケーキ", "bakery": "焼きたて", "bento": "からあげ", "pizza": "ピザ"}
ACROSS = ("pizza",)     # these stand turned across the sidewalk and read from both ends of the street: NoboriAcross in CityGen/Catalog.cs


def nobori(name, kind):
    """The flag on a pole before a shop that shows no goods, in a foot that holds it. It is loose, so no shop front has it in its own model: see Nobori in CityGen/Catalog.cs."""
    s = Site(name, (0, 0, 0), "props")
    board, ink = SHOPS[kind][2:4]
    s.banner(walls(1, 1)[0], NOBORI[kind], .1, -.01, board, ink, both=kind in ACROSS)
    s.m.box((-.17, 0, .05), (.36, .3, .1), "concrete")
    s.done()


# ---------------------------------------------------------------- buildings
def zakkyo(name, place, floors=6, w=5.2, d=9, wall="wall_cream", shop="book", words=(), blade_side=-1, trim=None, coll="buildings"):
    """Narrow mixed-use building: a shop below, one tenant a floor, and their signs stacked up one edge."""
    s = Site(name, place, coll)
    h = 3.6 + (floors - 1) * 3.0
    F, L, R = walls(w, d)
    s.m.box((0, d / 2, h / 2), (w, d, h), wall)
    s.m.box((0, d / 2, h + .3), (w + .16, d + .16, .7), trim or wall)
    if shop:
        shopfront(s, F, w, shop)
    u = -blade_side * .35
    for i in range(1, floors):
        z = 3.6 + (i - 1) * 3.0
        s.slab(F, 0, z + .06, w + .02, .14, .10, trim or "chrome")
        s.window(F, u, z + 1.65, w - 1.7, 1.5, "chrome", 3)
        for side in (L, R):
            for a in (-d * .25, d * .2):
                s.window(side, a, z + 1.6, 1.3, 1.2)
        s.ac(L if blade_side > 0 else R, -.2 * d if i % 2 else .02, z + .7)
        if i <= len(words):                  # tenant board under the window
            s.sign(F, words[i - 1], u, z + .40, w - 1.9, .46, ("white", "yellow", "white", "wall_blue")[i % 4], ("blue", "red", "green", "ink")[i % 4], .10)
    colors = [("red", "white"), ("yellow", "ink"), ("blue", "white"), ("white", "red"), ("green", "white"), ("orange", "white"), ("pink", "white")]
    k = sum(map(ord, name)) % len(colors)
    for i, word in enumerate(words):
        board, ink = colors[(k + i) % len(colors)]
        s.blade(F, blade_side * (w / 2 - .25), 5.2 + i * 2.62, .95, 2.45, word, board, ink)
    s.m.box((w * .18, d * .6, h + 1.2), (1.6, 1.6, 1.2), "concrete")        # roof: stair head, tank on legs
    s.m.cyl((-w * .2, d * .35, h + 1.1), (-w * .2, d * .35, h + 2.6), .75, "wall_mint", seg=6 if far() else 16)
    for a in () if far() else (-.5, .5):
        for b in (-.5, .5):
            s.m.cyl((-w * .2 + a, d * .35 + b, h + .6), (-w * .2 + a, d * .35 + b, h + 1.15), .05, "pole", seg=6)
    s.done()


def konbini(name, place, w=12.0, d=8.5):
    """Convenience store: a low white box, a striped fascia all around, and a wall of glass."""
    s = Site(name, place)
    h = 4.1
    F, L, R = walls(w, d)
    s.m.box((0, d / 2, h / 2), (w, d, h), "wall_gray")
    for wall, span in ((F, w), (L, d), (R, d)):
        s.slab(wall, 0, 3.45, span + .5, 1.15, .28, "white")
        s.slab(wall, 0, 3.78, span + .52, .22, .30, "pink")
        s.slab(wall, 0, 3.14, span + .52, .22, .30, "blue")
    s.slab(F, 1.2, 3.46, 4.6, .98, .36, "white")
    s.text(F, "コンビニ", 1.2, 3.46, 4.3, .92, "blue", .375)
    s.slab(F, 4.85, 3.46, 1.9, .98, .36, "pink")
    s.text(F, "24時間", 4.85, 3.46, 1.75, .8, "white", .375)
    s.slab(F, 0, 1.45, w - .5, 2.7, .05, "chrome")
    for u in (-4.5, -2.55, -.6, 5.0):        # glass with stocked shelves behind it
        s.slab(F, u, 1.45, 1.75, 2.4, .03, "glass", .05)
        for z in (.75, 1.25, 1.75):
            s.slab(F, u, z - .17, 1.6, .05, .02, "bumper", .08)
            for i in range(6):
                s.slab(F, u - .66 + i * .265, z, .2, .26, .02, random.choice(("red", "yellow", "green", "blue", "orange", "pink")), .08)
        s.flat(F, [(u - .7 + p, .4 + q) for p, q in slash(.1, .3, 0, 2.2, .45)], "glint", .112)
    s.door(F, 2.2, 2.4, 2.4)
    s.slab(F, 2.2, 2.72, 2.4, .2, .10, "blue", .05)
    s.sign(F, "おにぎり", -4.5, 2.35, 1.5, .4, "pink", "white", .02, .12)
    s.sign(F, "アイス", -.6, 2.35, 1.3, .4, "blue", "white", .02, .12)
    s.m.box((-2, d * .5, h + .4), (2.2, 1.6, .8), "concrete")
    s.m.box((2, d * .6, h + .35), (1.6, 1.2, .7), "chrome")
    s.done()


def ramen(name, place, w=6.0, d=8.0):
    """Two floors: a loud board, curtain and lanterns below, a balcony with washing above."""
    s = Site(name, place)
    h = 6.4
    F, L, R = walls(w, d)
    s.m.box((0, d / 2, h / 2), (w, d, h), "wall_cream")
    gable(s, w, d, h, 1.5, "roof_brown")
    gable_end(s, w, d, h, 1.5, "wall_cream")
    s.slab(F, 0, 1.35, w - .3, 2.6, .05, "wood_dark")
    for i in range(4):                       # sliding lattice doors
        u = -.85 + i * .95 - .55
        s.slab(F, u, 1.25, .88, 2.1, .04, "glass" if i in (1, 2) else "glassdark", .05)
        for a in () if far() else (-.28, 0, .28):
            s.slab(F, u + a, 1.25, .05, 2.1, .03, "wood", .08)
        s.slab(F, u, .55, .88, .6, .04, "wood", .08)
    s.sign(F, "ラーメン", 0, 3.2, w - .1, 1.05, "yellow", "red", .22, rim="red")
    s.noren(F, "らーめん", -.0, 2.18, 3.6, .75, "red", "white", .22)
    s.lantern(F, "中華", 2.35, 1.85)
    s.lantern(F, "そば", -2.35, 1.85)
    s.blade(F, w / 2 - .2, 5.2, .8, 2.2, "ギョーザ", "red", "yellow")
    s.window(F, -.5, 5.2, 3.0, 1.7)
    balcony(s, F, -.5, 4.05, 4.4, 1.0, "wall_cream", laundry=True)
    for a in (-1.6, 1.4):
        s.window(L, a, 5.1, 1.2, 1.1)
        s.window(R, a, 5.1, 1.2, 1.1)
    s.m.cyl((w / 2 + .22, 2.2, 2.4), (w / 2 + .22, 2.2, 7.2), .16, "chrome", seg=4 if far() else 10)        # kitchen flue
    s.m.box((w / 2 + .2, 2.2, 2.3), (.5, .7, .6), "chrome")
    s.done()


def balcony(s, wall, u, z, w, reach, panel, laundry=False, rail=True):
    s.slab(wall, u, z, w, .16, reach, "concrete")
    solid = w * (.55 if rail else 1)
    s.slab(wall, u - (w - solid) / 2, z + .55, solid, .95, .10, panel, reach - .10)
    for side in (-1, 1):
        s.slab(wall, u + side * (w / 2 - .05), z + .55, .10, .95, reach, panel)
    if rail:
        a, b = u - w / 2 + solid, u + w / 2 - .1
        s.slab(wall, (a + b) / 2, z + 1.0, b - a, .06, .06, "chrome", reach - .08)
        for i in range(1, 1 if far() else int((b - a) / .22)):
            s.slab(wall, a + i * .22, z + .52, .04, .92, .04, "chrome", reach - .07)
    if laundry:
        s.slab(wall, u, z + 1.75, w * .9, .04, .04, "chrome", reach * .7)
        for i, c in enumerate(("white", "pink", "blue", "yellow", "white")):
            s.slab(wall, u - w * .34 + i * w * .16, z + 1.42, w * .12, .62, .03, c, reach * .7)


def house(name, place, w=8.0, d=7.0, wall="wall_cream", tile="roof_blue", fence=True):
    """Two-storey family house: tiled gable, a lower eave, balcony, block wall with a gate."""
    s = Site(name, place)
    F, L, R = walls(w, d)
    h = 5.9
    s.m.box((0, d / 2, .2), (w + .1, d + .1, .4), "concrete")
    s.m.box((0, d / 2, h / 2), (w, d, h), wall)
    gable(s, w, d, h, 1.9, tile)
    gable_end(s, w, d, h, 1.9, wall)
    pent(s, F, 0, 3.35, w + .5, 1.15, tile)
    s.slab(F, 2.2, 1.35, 1.1, 2.1, .07, "wood")                              # front door and step
    s.slab(F, 2.2, 1.75, .3, .8, .02, "glass", .07)
    s.m.box((2.2, -.55, .15), (1.7, 1.1, .3), "concrete")
    s.window(F, -1.7, 1.6, 2.5, 1.7, "chrome", 2)
    s.window(F, 2.2, 4.8, 1.5, 1.2)
    s.window(F, -1.7, 4.75, 2.4, 1.6)
    balcony(s, F, -1.7, 3.75, 3.8, 1.0, "wood" if wall != "wall_mint" else "white")
    for i, c in enumerate(("pink", "white")):                                # bedding out to air
        s.slab(F, -2.7 + i * 1.05, 4.42, .9, .85, .14, c, .98)
    for side in (L, R):
        s.window(side, -1.4, 4.7, 1.3, 1.1)
        s.window(side, 1.4, 1.7, 1.3, 1.1)
    s.ac(R, .3, .75)
    if not far():
        s.m.cyl((w * .3, d / 2, h + 1.9), (w * .3, d / 2, h + 3.4), .03, "pole", seg=5)      # aerial
    for i in range(0 if far() else 4):
        s.m.box((w * .3, d / 2, h + 2.8 + i * .16), (.7 - i * .12, .03, .03), "pole")
    if fence:
        y = -2.6
        for a, b in ((-w / 2 - .8, 1.3), (3.1, w / 2 + .8)):
            s.m.box(((a + b) / 2, y, .6), (b - a, .18, 1.2), "block")
            s.m.box(((a + b) / 2, y, 1.23), (b - a + .06, .28, .10), "concrete")
        for x in (-w / 2 - .8, w / 2 + .8):
            s.m.box((x, y + 2.2, .6), (.18, 4.5, 1.2), "block")
        for x in (1.3, 3.1):
            s.m.box((x, y, .75), (.36, .36, 1.5), "stone")
        for i in range(0 if far() else 8):
            s.m.box((1.58 + i * .177, y, .65), (.05, .05, 1.0), "black")
        if not far():
            s.m.box((2.2, y, 1.05), (1.5, .05, .06), "black")
            s.m.box((1.3, y - .22, 1.05), (.24, .1, .3), "red")
    s.done()


def apartment(name, place, w=16.0, d=8.0, floors=5, wall="wall_gray", panel="wall_pink"):
    """Balcony block: flat overhanging roof, one balcony a flat, the ground floor with a letterbox entrance."""
    s = Site(name, place)
    h = floors * 2.9 + .4
    F, L, R = walls(w, d)
    s.m.box((0, d / 2, h / 2), (w, d, h), wall)
    s.m.box((0, d / 2 - .4, h + .12), (w + .8, d + 1.6, .34), "concrete")
    k = round(w / 4)
    for i in range(floors):
        z = .4 + i * 2.9
        for j in range(k):
            u = (j - (k - 1) / 2) * w / k
            if i == 0 and j == k // 2:       # entrance
                s.door(F, u, 1.8, 2.2)
                s.slab(F, u, 2.75, 2.8, .18, 1.2, "concrete")
                s.sign(F, "ひだまり荘", u, 3.02, 2.4, .36, "white", "ink", .1, 1.05)
                continue
            s.window(F, u, z + 1.2, 2.5, 1.9)
            balcony(s, F, u, z, w / k - .35, 1.15, panel)
            r = random.random()
            if r < .4:
                s.slab(F, u - .9, z + .66, .95, .85, .16, random.choice(("pink", "white", "blue", "yellow")), 1.12)
            elif r < .65:
                for a, c in enumerate(("white", "yellow", "blue", "white")):
                    s.slab(F, u - .75 + a * .42, z + 1.75, .34, .6, .03, c, .8)
        for a in (-2, 1.6):
            s.window(R, a, z + 1.4, 1.0, 1.0)
            s.window(L, a, z + 1.4, 1.0, 1.0)
    s.m.box((w * .3, d * .55, h + 1.3), (2.4, 2.4, 2.0), "concrete")
    s.m.cyl((-w * .25, d * .5, h + .9), (-w * .25, d * .5, h + 2.5), .9, "wall_mint", seg=16)
    s.done()


def station(name, place, w=11.0, d=6.0, title="ひだまり駅"):
    """Small country station: tiled roof, a front gable with a clock, open ticket hall, post box."""
    s = Site(name, place)
    h = 3.7
    F, L, R = walls(w, d)
    s.m.box((0, d / 2, .12), (w + 1.2, d + 1.6, .24), "stone")
    s.m.box((0, d / 2, h / 2), (w, d, h), "wall_cream")
    for wall, span in ((F, w), (L, d), (R, d)):
        s.slab(wall, 0, .72, span + .04, 1.1, .05, "wood")
    gable(s, w, d, h, 2.0, "roof_brown", .7)
    gable_end(s, w, d, h, 2.0, "wall_cream")
    s.m.box((0, -.6, h / 2 + .3), (4.4, 1.4, h + .6), "wall_cream")          # entrance bay
    P = (Vector((0, -1.3, 0)), Vector((0, -1, 0)))
    gable(s, 4.4, 4.6, h + .6, 1.5, "roof_brown", .45, 0, 1.0, "y")
    gable_end(s, 4.4, 4.6, h + .6, 1.5, "wall_cream", 0, 1.0, "y")
    s.slab(P, 0, 1.35, 3.0, 2.3, .04, "arch")                                # ticket hall
    for u in (-.9, 0, .9):
        s.slab(P, u, .72, .28, .96, .14, "chrome", .05)
        s.slab(P, u, 1.10, .22, .12, .03, "green", .19)
    s.sign(P, "きっぷ", 0, 2.22, 1.6, .42, "blue", "white", .06, .06)
    s.sign(P, title, 0, 3.2, 3.9, .74, "white", "ink", .16, rim="green")
    c = Vector((0, -1.32, h + 1.05))
    s.m.cyl(c, c + Vector((0, -.10, 0)), .46, "wood_dark", cap="white", seg=24)
    s.m.box((0, c.y - .12, c.z + .13), (.05, .02, .28), "black")
    s.m.box((.11, c.y - .12, c.z), (.24, .02, .05), "black")
    for u in (-4.0, 4.0):
        s.window(F, u, 2.0, 1.9, 1.3, "wood", 3)
    s.window(R, 0, 2.0, 1.9, 1.3, "wood", 3)
    s.window(L, 0, 2.0, 1.9, 1.3, "wood", 3)
    s.m.cyl((-3.0, -1.2, .24), (-3.0, -1.2, 1.35), .24, "red", seg=16)       # round post box
    s.m.ball((-3.0, -1.2, 1.36), .29, "red", .55, 8, 16)
    s.m.box((-3.0, -1.44, 1.10), (.24, .05, .05), "black")
    s.done()


def machiya(name, place, w=6.0, d=8.0, word="そば", cloth="indigo", ink="white", board="手打そば", tile="roof_gray", lantern=None, plaster=True, coll="buildings"):
    """Old wooden town house: lattice front, deep eaves, plaster upper floor, curtain across the door."""
    s = Site(name, place, coll)
    F, L, R = walls(w, d)
    h = 5.3
    s.m.box((0, d / 2, h / 2), (w, d, h), "wood_dark")
    s.m.box((0, d / 2, .15), (w + .1, d + .1, .3), "stone")
    for side in (L, R):
        s.slab(side, 0, 3.9, d - .3, 2.4, .04, "wall_cream" if plaster else "wood")
        for a in () if far() else (-d / 4, d / 4):
            s.slab(side, a, 3.9, .16, 2.5, .07, "wood_dark")
    gable(s, w, d, h, 1.9, tile, .8)
    gable_end(s, w, d, h, 1.9, "wall_cream" if plaster else "wood")
    s.slab(F, 0, 4.35, w - .3, 1.5, .04, "wall_cream" if plaster else "wood")
    s.slab(F, 0, 4.3, w * .62, 1.15, .05, "glass", .04)
    for i in range(0 if far() else 13):
        s.slab(F, (i - 6) * w * .62 / 12, 4.3, .07, 1.15, .06, "wood_dark", .06)
    pent(s, F, 0, 3.35, w + .5, 1.3, tile, .5)
    s.slab(F, w * .26, 1.35, w * .42, 2.1, .04, "glass")                      # sliding door
    for i in range(0 if far() else 5):
        s.slab(F, w * .26 + (i - 2) * w * .10, 1.35, .07, 2.1, .05, "wood", .04)
    for z in () if far() else (.4, 1.35, 2.35):
        s.slab(F, w * .26, z, w * .42, .07, .05, "wood", .04)
    s.slab(F, -w * .23, 1.35, w * .46, 2.0, .05, "wood")                      # lattice bay
    for i in range(0 if far() else 12):
        s.slab(F, -w * .23 + (i - 5.5) * w * .038, 1.4, .08, 1.7, .10, "wood_dark", .05)
    if word:
        s.noren(F, word, w * .26, 2.0, w * .42, .72, cloth, ink, .16)
        s.sign(F, board, -w * .23, 3.95, w * .40, .55, "wood", "yellow", .12, .10, rim="wood_dark")
    if lantern:
        s.lantern(F, lantern, -w * .02, 1.95, .24, .5)
    s.done()


def shopbench(name):
    """The low bench in front of an old shop. It is loose, so no house has it in its own model: see Loose in CityGen/Catalog.cs."""
    m = Mesh()
    m.box((0, 0, .35), (1.4, .4, .10), "wood")
    for x in (-.55, .55):
        m.box((x, 0, .16), (.1, .35, .32), "wood")
    m.build(name, "props")


def planter(name):
    """A wooden box with a round bush, loose as the bench."""
    m = Mesh()
    m.box((0, 0, .3), (1.3, .4, .6), "wood")
    m.ball((0, 0, .85), .42, "leaf", .9, 6, 10)
    m.build(name, "props")


def townhouse(name, place, w=5.2, d=8.0, wall="wall_cream", tile="roof_blue"):
    """Narrow three-storey city house: gable to the street, a garage shutter beside the door, a balcony on top of it."""
    s = Site(name, place)
    F, L, R = walls(w, d)
    h = 8.3
    s.m.box((0, d / 2, .15), (w + .1, d + .1, .3), "concrete")
    s.m.box((0, d / 2, h / 2), (w, d, h), wall)
    gable(s, w, d, h, 1.7, tile, .4, along="y")
    gable_end(s, w, d, h, 1.7, wall, along="y")
    s.slab(F, -.85, 1.30, 2.9, 2.3, .05, "chrome")                           # garage shutter
    for i in range(0 if far() else 7):
        s.slab(F, -.85, .42 + i * .29, 2.7, .05, .03, "block", .05)
    s.slab(F, 1.65, 1.30, 1.0, 2.1, .07, "wood")
    s.slab(F, 1.65, 1.70, .28, .8, .02, "glass", .07)
    s.slab(F, 1.65, 2.75, 1.5, .10, .9, "concrete")
    if not far():
        s.m.box((2.42, -.12, 1.25), (.22, .12, .3), "red")
    s.window(F, -.5, 4.55, 2.5, 1.7)
    balcony(s, F, -.5, 3.45, 3.9, .9, wall)
    s.window(F, -.9, 7.05, 1.7, 1.2)
    s.window(F, 1.45, 7.05, .8, 1.2, "chrome", 1)
    for side in (L, R):
        for z in (1.8, 4.6, 7.1):
            s.window(side, -1.8, z, 1.1, 1.0)
            s.window(side, 1.8, z, .8, .8, "chrome", 1)
    s.ac(R, .2, 3.6)
    s.done()


def kura(name, place, w=5.0, d=7.0, tile="roof_gray"):
    """Old storehouse: thick white plaster over a dark tiled foot, one shuttered window high under the gable."""
    s = Site(name, place)
    F, L, R = walls(w, d)
    h = 5.0
    s.m.box((0, d / 2, .2), (w + .3, d + .3, .4), "stone")
    s.m.box((0, d / 2, h / 2), (w, d, h), "white")
    for wall, span in ((F, w), (L, d), (R, d)):
        s.slab(wall, 0, 1.05, span + .12, 1.4, .06, "roof_gray")
        k = round(span / .7)
        for i in range(1, 1 if far() else k):                                # white joints between the foot's tiles
            s.slab(wall, -span / 2 + i * span / k, 1.05, .06, 1.4, .02, "white", .06)
        for z in () if far() else (.72, 1.38):
            s.slab(wall, 0, z, span + .1, .06, .02, "white", .06)
        s.slab(wall, 0, h - .35, span + .2, .22, .10, "white")
    gable(s, w, d, h, 1.8, tile, .5, along="y")
    gable_end(s, w, d, h, 1.8, "white", along="y")
    s.slab(F, 0, 1.45, 1.9, 2.5, .12, "white")
    s.slab(F, 0, 1.40, 1.5, 2.2, .04, "wood_dark", .12)
    for i in range(0 if far() else 5):
        s.slab(F, (i - 2) * .3, 1.40, .06, 2.2, .03, "wood", .16)
    s.slab(F, 0, 4.15, 1.0, 1.0, .10, "wood_dark")
    for a in (-.85, .85):
        s.slab(F, a, 4.15, .6, 1.15, .14, "white")
    s.slab(F, 0, 5.75, .7, .7, .05, "indigo")
    s.done()


def machiya_shop(name, place, word, cloth, ink, board, w=6.4):
    """The trade of a machiya built without one: the curtain at its door and the board above the lattice."""
    s = Site(name, place)
    F = walls(w, 8)[0]
    s.noren(F, word, 0, 2.0, 2.3, .72, cloth, ink, .16)
    s.sign(F, board, -w * .49, 3.95, 2.3, .55, "wood", "yellow", .12, .10, rim="wood_dark")
    s.done()


def torii(name, place, w=6.4, h=6.6):
    """Shrine gate: leaning posts on black feet, tie beam through both, curved double lintel, name tablet."""
    s = Site(name, place)
    m, lean = s.m, .28
    for a in (-1, 1):
        m.cyl((a * w / 2, 0, 0), (a * (w / 2 - lean), 0, h - .5), .30, "vermilion", seg=20, r1=.25)
        m.cyl((a * w / 2, 0, 0), (a * (w / 2 - .04), 0, .75), .37, "black", seg=20)
        m.cyl((a * (w / 2 - lean), 0, h - .68), (a * (w / 2 - lean), 0, h - .5), .36, "black", seg=20)
    m.box((0, 0, h - 1.55), (w + .9, .24, .40), "vermilion")
    n = 16
    for z0, t, dep, over, mat in ((h - .5, .30, .50, .95, "vermilion"), (h - .2, .26, .66, 1.25, "black")):
        X = w / 2 + over
        ring = [(-X + 2 * X * i / n, z0 + .42 * abs(2 * i / n - 1) ** 2.4) for i in range(n + 1)]
        m.prism(ring + [(x, z + t) for x, z in ring[::-1]], -dep / 2, dep / 2, mat)
    F = (Vector((0, -.12, 0)), Vector((0, -1, 0)))
    s.sign(F, "神社", 0, h - 1.05, .62, 1.25, "indigo", "yellow", .16, .02, True, rim="yellow")
    s.done()


def shrine(name, place, w=8.0, d=6.0, z=0.0):
    """Small shrine hall on a stone base: green-gray roof with a front porch, bell rope and offering box."""
    s = Site(name, place)
    for i in range(5):
        s.m.box((0, -1.2 - i * .4, z + .9 - i * .18 - .5), (4.4, .42, 1.0 - .0), "stone")
    s.m.box((0, d / 2, z + .45), (w + 1.6, d + 1.8, .9), "stone")
    b = z + .9
    s.m.box((0, d / 2, b + 1.6), (w, d, 3.2), "wall_cream")
    F, L, R = walls(w, d)
    for x in (-w / 2, -w / 4, 0, w / 4, w / 2):
        s.slab(F, x, b + 1.6, .26, 3.2, .12, "vermilion")
    for z1 in (b + .15, b + 2.6, b + 3.1):
        s.slab(F, 0, z1, w + .3, .24, .14, "vermilion")
    s.slab(F, 0, b + 1.4, w / 2 - .3, 2.2, .06, "wood_dark")
    gable(s, w, d, b + 3.2, 2.6, "roof_gray", 1.3)
    gable_end(s, w, d, b + 3.2, 2.6, "wall_cream")
    s.m.box((0, -.5, b + .35), (1.7, .6, .7), "wood")
    for a in (-1, 1):
        s.lantern(F, "祭", a * 2.6, b + 2.0, .30, .5)
    s.done()


# ---------------------------------------------------------------- street furniture
def pole(name, x, y, along=(0, 1), h=9.5, transformer=True, sign=None, lamp=1):
    """Concrete utility pole. Returns the wire anchor points; along is the direction the wires run, lamp the side of the street lamp."""
    base = Vector((x, y, ground_z(x, y)))
    s = Site(name, (x, y, 0), "props")
    a = Vector((*along, 0)).normalized()
    c = UP.cross(a)                          # crossarm direction
    s.m.cyl((0, 0, 0), (0, 0, h), .17, "concrete", seg=12, r1=.12)
    for i in range(2):                       # yellow and black guard band
        s.m.cyl((0, 0, .5 + i * .5), (0, 0, .75 + i * .5), .185, "yellow", seg=12)
        s.m.cyl((0, 0, .75 + i * .5), (0, 0, 1.0 + i * .5), .185, "black", seg=12)
    pts = []
    for z, reach in ((h - .4, 1.0), (h - 1.3, .85)):
        size = [abs(v) * 2 * reach or .10 for v in c]
        s.m.box((0, 0, z), (size[0], size[1], .10), "pole")
        for t in (-1, -.45, .45, 1):
            p = c * t * reach * .94 + UP * z
            s.m.cyl(p, p + UP * .22, .055, "white", seg=8)
            pts.append(base + p + UP * .22)
    if transformer:
        q = c * .42 + UP * (h - 2.4)
        s.m.cyl(q - UP * .45, q + UP * .45, .30, "gray", seg=16)
        s.m.cyl(q + UP * .45, q + UP * .52, .33, "pole", seg=16)
    s.m.cyl((0, 0, h - 3.2), c * lamp * 1.2 + UP * (h - 2.9), .035, "pole", seg=6)  # street lamp
    p = c * lamp * 1.35 + UP * (h - 2.95)
    s.m.box(p, (.5, .3, .10) if abs(c.x) > .5 else (.3, .5, .10), "white")
    if sign:
        F = (Vector((0, -.17, 0)), Vector((0, -1, 0)))
        s.sign(F, sign, 0, 2.6, .34, 1.3, "green", "white", .04, 0, True)
    for z in (h - 3.6, h - 3.9):
        pts.append(base + UP * z)
    s.done()
    return pts


def wires(name, *groups, sag=.35, r=.018):
    """Sagging wires between matching anchor lists."""
    m = Mesh()
    for g0, g1 in zip(groups, groups[1:]):
        for a, b in zip(g0, g1):
            n, last = 8, a
            for i in range(1, n + 1):
                f = i / n
                p = a.lerp(b, f) - UP * sag * 4 * f * (1 - f)
                m.cyl(last, p, r, "wire", seg=4)
                last = p
    m.build(name, "wires").visible_shadow = False


def vending(name, place, body="red", label="つめたい"):
    s = Site(name, place, "props")
    F = (Vector((0, 0, 0)), Vector((0, -1, 0)))
    s.m.box((0, .36, .95), (1.05, .72, 1.86), body)
    s.slab(F, 0, 1.28, .88, .86, .02, "glass")
    for z in (1.10, 1.45):
        s.slab(F, 0, z - .13, .84, .03, .03, "bumper", .02)
        for i in range(6):
            s.slab(F, -.35 + i * .14, z, .09, .2, .02, ("red", "blue", "green", "yellow", "orange", "white")[(i + int(z * 7)) % 6], .02)
    s.slab(F, .28, .66, .26, .20, .02, "white")
    s.slab(F, -.06, .28, .72, .22, .02, "black")
    s.slab(F, -.14, .66, .48, .20, .02, "blue")
    s.text(F, label, -.14, .66, .46, .18, "white", .03)
    s.done()


# How a hit vending machine looks, by its state: dents (where, how wide, how far they go in), how it leans to the side and back for each meter of height, and how much lower a corner of its top is.
WRECKS = {"dented": ([((-.42, 0, .62), .62, (.05, .17, 0)), ((.525, .2, 1.25), .45, (-.10, .02, 0))], (.02, 0), .03),
          "battered": ([((-.35, 0, .55), .72, (.08, .27, 0)), ((.525, .3, 1.2), .6, (-.21, .04, 0)), ((.1, .72, .9), .6, (0, -.15, 0))], (.07, .03), .12),
          "wrecked": ([((-.2, 0, .6), .85, (.06, .37, 0)), ((.525, .35, 1.1), .7, (-.29, .05, 0)), ((-.525, .4, 1.35), .6, (.23, 0, 0)), ((.1, .72, .8), .7, (0, -.22, 0))], (.14, .06), .30)}


def vending_wreck(name, state):
    """A vending machine that was hit, see WRECKS. Its body is an object of its own, which the game paints."""
    dents, lean, crushed = WRECKS[state]

    def bend(p):
        x, y, z = p
        for (cx, cy, cz), wide, way in dents:
            f = max(1 - ((x - cx) ** 2 + (y - cy) ** 2 + (z - cz) ** 2) / wide ** 2, 0) ** 1.5
            x, y, z = (a + b * f for a, b in zip((x, y, z), way))
        z -= crushed * max(x / .525 * .5 + .5, 0) * max(z / 1.88, 0) ** 2
        return x + lean[0] * z, y + lean[1] * z, max(z, 0)

    body, nx, ny, nz = Mesh(), 8, 5, 14
    at = lambda i, j, k: bend((-.525 + 1.05 * i / nx, .72 * j / ny, .02 + 1.86 * k / nz))
    corners = {}

    def corner(*ijk):
        if ijk not in corners:
            corners[ijk] = len(body.v)
            body.v.append(at(*ijk))
        return corners[ijk]

    def side(n, m, spot):
        for a in range(n):
            for b in range(m):
                q = [corner(*spot(*c)) for c in ((a, b), (a + 1, b), (a + 1, b + 1), (a, b + 1))]
                body._f((q[0], q[1], q[2]), "red")
                body._f((q[0], q[2], q[3]), "red")
    side(nx, nz, lambda a, b: (a, 0, b))
    side(nx, nz, lambda a, b: (nx - a, ny, b))
    side(ny, nz, lambda a, b: (nx, a, b))
    side(ny, nz, lambda a, b: (0, ny - a, b))
    side(nx, ny, lambda a, b: (a, b, nz))
    side(nx, ny, lambda a, b: (a, ny - b, 0))
    body.build(name + "_body", "props")

    s = Site(name, (0, 0, 0), "props")
    F = (Vector((0, 0, 0)), Vector((0, -1, 0)))

    def sheet(u, z, w, h, out, mat, n=6, m=5):
        """A part of the front, in pieces so that it follows the dents."""
        for a in range(n):
            for b in range(m):
                q = [(u - w / 2 + w * (a + c) / n, z - h / 2 + h * (b + d) / m) for c, d in ((0, 0), (1, 0), (1, 1), (0, 1))]
                p = [Vector(bend((x, 0, y))) + Vector((0, -out, 0)) for x, y in q]
                s.m.face((p[0], p[1], p[2]), mat)
                s.m.face((p[0], p[2], p[3]), mat)

    def shard(points, mat, out):
        s.m.face([Vector(bend((x, 0, z))) + Vector((0, -out, 0)) for x, z in points], mat)

    broken = state != "dented"
    sheet(0, 1.28, .88, .86, .028, "black" if broken else "glass")
    if broken:                                  # what is left of the pane, along its edges
        for q in ([(-.44, .85), (-.12, .85), (-.30, 1.02), (-.36, 1.30), (-.44, 1.38)], [(.44, 1.71), (.05, 1.71), (.20, 1.58), (.33, 1.50), (.36, 1.22), (.44, 1.12)], *([[(-.44, 1.71), (-.44, 1.55), (-.30, 1.60), (-.15, 1.71)]] if state == "battered" else [])):
            shard(q[::-1] if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(q, q[1:] + q[:1])) < 0 else q, "glass", .062)
    else:                                       # cracks, from where it was hit
        for q in ([(-.22, .92), (-.06, 1.20)], [(-.06, 1.20), (.16, 1.34)], [(-.06, 1.20), (-.14, 1.56)], [(-.22, .92), (.18, .98)], [(-.22, .92), (-.42, 1.22)]):
            (x0, z0), (x1, z1) = q
            n = Vector((z0 - z1, x1 - x0)).normalized() * .008
            shard([(x0 + n.x * -1, z0 - n.y), (x1 - n.x, z1 - n.y), (x1 + n.x, z1 + n.y), (x0 + n.x, z0 + n.y)], "white", .062)
    gone = {"dented": (), "battered": (1, 2, 6, 9), "wrecked": (0, 1, 2, 4, 6, 7, 8, 9, 11)}[state]
    for row, z in enumerate((1.10, 1.45)):
        sheet(0, z - .13, .84, .03, .042, "bumper", 6, 1)
        for i in range(6):
            if row * 6 + i in gone:
                continue
            tilt = 0 if not broken else (.05 if (i + row) % 2 else -.035)
            x = -.35 + i * .14
            shard([(x - .045 - tilt, z - .1), (x + .045 - tilt, z - .1), (x + .045 + tilt, z + .1), (x - .045 + tilt, z + .1)], ("red", "blue", "green", "yellow", "orange", "white")[(i + int(z * 7)) % 6], .050)
    sheet(.28, .66, .26, .20, .026, "white", 2, 2)
    sheet(-.06, .28, .72, .22, .026, "black", 5, 2)
    if state != "wrecked":
        sheet(-.14, .66, .48, .20, .026, "blue", 4, 2)
        s.text(F, "つめたい", -.14, .66, .46, .18, "white", 0)
        s.t.v = [tuple(Vector(bend((x, 0, z))) + Vector((0, -.045, 0))) for x, y, z in s.t.v]
    else:                                       # the slot for the cans hangs open, and what is behind the sign shows
        sheet(-.14, .66, .48, .20, .026, "ink", 4, 2)
        p = [Vector(bend((x, 0, .4))) for x in (-.42, .30)]
        s.m.face([p[0] + Vector((0, -.22, -.13)), p[1] + Vector((0, -.27, -.03)), p[1] + Vector((0, -.012, 0)), p[0] + Vector((0, -.012, 0))], "bumper")
    s.done()


def can(name):
    """What vending machines sell, as large as in their windows. Lies in the game more than it stands."""
    m = Mesh()
    m.cyl((0, 0, .008), (0, 0, .162), .045, "red", seg=12)
    m.cyl((0, 0, .055), (0, 0, .115), .0465, "white", seg=12)
    m.cyl((0, 0, 0), (0, 0, .008), .038, "chrome", seg=12)
    m.cyl((0, 0, .162), (0, 0, .17), .038, "chrome", seg=12)
    m.build(name, "props")


def person(name, x, y, turn, shirt="red", legs="indigo", hair="wood_dark", skirt=False, bag=None):
    """Toy pedestrian about 1.6 m tall, facing -Y before turning."""
    s = Site(name, (x, y, turn), "props")
    m = s.m
    for a in (-1, 1):
        m.cyl((a * .09, a * .10, 0), (a * .08, 0, .72), .065, "skin" if skirt else legs, seg=8)
        m.box((a * .09, a * .10 - .04, .05), (.12, .24, .10), "white")
        shoulder, elbow, hand = (a * .13, 0, 1.11), (a * .225, -a * .05, .92), (a * .26, -a * .14, .72)
        m.ball(shoulder, .068, shirt, 1, 6, 8)
        m.cyl(shoulder, elbow, .064, shirt, seg=8)                           # sleeve grows out of the shirt
        m.cyl(elbow, hand, .048, "skin", seg=8)
    if skirt:
        m.cyl((0, 0, .50), (0, 0, .85), .25, legs, seg=12, r1=.15)
    m.cyl((0, 0, .70), (0, 0, 1.18), .185, shirt, seg=12, r1=.14)
    m.ball((0, 0, 1.40), .20, "skin", 1, 8, 14)
    m.ball((0, .045, 1.45), .215, hair, .95, 8, 14)
    for a in (-.075, .075):
        m.ball((a, -.178, 1.40), .030, "black", 1.3, 5, 8)
    if bag:
        m.box((.34, -.12, .58), (.10, .30, .28), bag)
    s.done()


def stone_lantern(name, x, y, size=1.0):
    m, k = Mesh(), size
    m.box((0, 0, .12 * k), (.8 * k, .8 * k, .24 * k), "stone")
    m.cyl((0, 0, .2 * k), (0, 0, 1.1 * k), .16 * k, "stone", seg=10)
    m.box((0, 0, 1.18 * k), (.7 * k, .7 * k, .16 * k), "stone")
    m.box((0, 0, 1.45 * k), (.46 * k, .46 * k, .40 * k), "stone")
    m.box((0, 0, 1.45 * k), (.24 * k, .48 * k, .24 * k), "amber")
    r = .55 * k
    m.hexa([(-r, -r, 1.66 * k), (r, -r, 1.66 * k), (r, r, 1.66 * k), (-r, r, 1.66 * k)],
           [(-.1 * k, -.1 * k, 2.0 * k), (.1 * k, -.1 * k, 2.0 * k), (.1 * k, .1 * k, 2.0 * k), (-.1 * k, .1 * k, 2.0 * k)], "stone")
    m.ball((0, 0, 2.05 * k), .13 * k, "stone", 1, 6, 10)
    m.build(name, "buildings", loc=(x, y, ground_z(x, y)))


def street_arch(name, y, half, title="ひだまり商店街", back=""):
    """Arch over the entrance of a shopping street, or of a town. back: what those read who leave."""
    s = Site(name, (0, y, 0))
    n = 18
    for a in (-1, 1):
        s.m.cyl((a * half, 0, ground_z(a * half, y)), (a * half, 0, 5.4), .16, "teal", seg=12)
        s.m.cyl((a * half, 0, ground_z(a * half, y)), (a * half, 0, .6), .26, "chrome", seg=12)
        s.m.ball((a * half, 0, 5.75), .30, "yellow", 1, 8, 14)
    low = [(-half + 2 * half * i / n, 4.75 + 1.05 * (1 - (2 * i / n - 1) ** 2)) for i in range(n + 1)]
    s.m.prism(low + [(x, z + 1.05) for x, z in low[::-1]], -.12, .12, "vermilion")
    for way, words in ((-1, title), (1, back)):
        k = len(words)
        for i, ch in enumerate(words):
            u = (i - (k - 1) / 2) * (2 * half * .86 / k)
            z = 5.275 + 1.05 * (1 - (u / half) ** 2)
            c = Vector((-way * u, way * .12, z))
            s.m.cyl(c, c + Vector((0, way * .05, 0)), .44, "white", seg=20)
            s.text((Vector((0, way * .17, 0)), Vector((0, way, 0))), ch, u, z, .72, .72, "red", .012)
    s.done()


# ---------------------------------------------------------------- railway
def track(name, y, x0, x1):
    m = Mesh()
    m.box(((x0 + x1) / 2, y, .06), (x1 - x0, 3.2, .12), "ballast")
    for i in range(int((x1 - x0) / .7)):
        m.box((x0 + i * .7, y, .15), (.24, 2.2, .10), "wood")
    for a in (-.62, .62):
        m.box(((x0 + x1) / 2, y + a, .25), (x1 - x0, .09, .14), "chrome")
    m.build(name, "buildings")


def train(name, x, y, cars=2, stripe="vermilion", body="wall_cream", front=True):
    """Commuter train along X, nose toward -X, on a track centered at y."""
    L, W, z0, z1 = 14.0, 1.35, .85, 3.55
    for k in range(cars):
        cx = x + k * (L + .5)
        s = Site(f"{name}{k}", (cx, y, 0), "buildings")
        shell = Mesh()
        prof = [(-W, z0), (W, z0), (W, z1 - .25), (W - .35, z1), (-W + .35, z1), (-W, z1 - .25)]
        i = len(shell.v)
        shell.v += [(-L / 2, a, b) for a, b in prof] + [(L / 2, a, b) for a, b in prof]
        shell._f([i + j for j in range(5, -1, -1)], body)
        shell._f([i + 6 + j for j in range(6)], body)
        for a in range(6):
            b = (a + 1) % 6
            shell._f((i + a, i + b, i + 6 + b, i + 6 + a), "gray" if a in (2, 3, 4) else body)
        shell.build(f"{name}{k}_shell", "buildings", loc=(cx, y, 0))
        S = (Vector((0, -W, 0)), Vector((0, -1, 0)))
        s.slab(S, 0, 1.45, L - .02, .34, .02, stripe)
        s.slab(S, 0, 3.12, L - .02, .14, .02, stripe)
        for u in (-4.9, -.0, 4.9):           # double doors
            s.slab(S, u, 1.95, 1.4, 2.1, .03, "chrome")
            for a in (-.34, .34):
                s.slab(S, u + a, 2.35, .46, .85, .02, "glassdark", .03)
            s.slab(S, u, 1.95, .04, 2.1, .02, "black", .03)
        for u in (-2.45, 2.45):
            s.window(S, u, 2.4, 2.4, .95, "chrome", 2)
        for u in (-6.3, 6.3):
            s.window(S, u, 2.4, .7, .95, "chrome", 1, False)
        if k == 0 and front:
            N = (Vector((-L / 2, 0, 0)), Vector((-1, 0, 0)))
            s.slab(N, 0, 2.45, 2.3, 1.05, .04, "black")
            for a in (-.58, .58):
                s.slab(N, a, 2.45, 1.0, .9, .03, "glassdark", .04)
            s.slab(N, 0, 1.45, 2.7, .34, .03, stripe)
            for a in (-.95, .95):
                s.slab(N, a, 1.1, .34, .24, .05, "yellow")
            s.sign(N, "各停", 0, 3.18, .9, .3, "black", "amber", .04)
        for u in (-4.4, 4.4):                # bogies
            s.m.box((u, 0, .55), (2.6, 2.0, .45), "black")
            for a in (-.75, .75):
                s.m.cyl((u + a, -1.05, .60), (u + a, -.85, .60), .36, "tyre", seg=16)
        s.m.box((0, 0, .72), (L - .4, 2.2, .25), "black")
        for u in (-3, 3):
            s.m.box((u, 0, z1 + .16), (2.6, 1.5, .34), "chrome")
        s.done()


def boom(name, length):
    """The barrier of a crossing by itself, open, with its hinge at the origin. It swings down toward +X."""
    m = Mesh()
    k, along = 8, Vector((.05, 0, 1)).normalized()
    for i in range(k):
        a = along * (length * i / k)
        m.cyl(a, along * (length * (i + 1) / k), .06, "yellow", seg=8)
        m.cyl(a, a + along * .15, .064, "black", seg=8)
    m.build(name, "props")


def crossing(name, x, y, side, boom=3.4, closed=True, sign=True, arm=True):
    """Railway crossing signal and barrier. side: 1 swings the boom toward +X, -1 toward -X. closed: the boom is down and one lamp is lit. arm: with the boom."""
    s = Site(name, (x, y, 0), "props")
    m = s.m
    for i in range(8 if sign else 0):
        m.cyl((0, 0, i * .42), (0, 0, (i + 1) * .42), .085, "yellow" if i % 2 else "black", seg=10)
    c = Vector((0, -.12, 3.55))
    for d in (-1, 1) if sign else ():        # X board in yellow and black
        a, b = c + Vector((-.62 * d, 0, -.42)), c + Vector((.62 * d, 0, .42))
        for i in range(5):
            p, q = a.lerp(b, i / 5), a.lerp(b, (i + 1) / 5)
            n = Vector((-(b - a).z, 0, (b - a).x)).normalized() * .10
            quad = [p - n, q - n, q + n, p + n]
            m.face([v + Vector((0, -.02 * (d + 1), 0)) for v in quad], "black" if i % 2 else "yellow")
            m.face([v + Vector((0, .02 - .02 * (d + 1), 0)) for v in quad[::-1]], "gray")
    for a, k in ((-.34, "sig_red" if closed else "sig_off"), (.34, "sig_off")) if sign else ():
        m.cyl((a, -.06, 2.72), (a, -.14, 2.72), .24, "black", seg=16)
        m.cyl((a, -.14, 2.72), (a, -.16, 2.72), .15, "black", cap=k, seg=14)
    if sign:
        m.box((0, -.05, 2.72), (.7, .08, .10), "black")
    at = side * .38 if sign else 0
    m.box((at, 0, .55), (.45, .45, 1.1), "yellow")
    k = 8
    along = Vector((side, 0, 0)) if closed else Vector((side * .05, 0, 1)).normalized()
    foot = Vector((at + side * .02, -.1 if closed else -.28, 1.05))
    for i in range(k if arm else 0):
        a = foot + along * (boom * i / k)
        m.cyl(a, foot + along * (boom * (i + 1) / k), .10 if closed else .06, "yellow", seg=8)
        m.cyl(a, a + along * .15, .104 if closed else .064, "black", seg=8)
    s.done()


def rail_fence(name, y, x0, x1):
    m = Mesh()
    n = round((x1 - x0) / 1.8)
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        m.box((x, y, .55), (.09, .09, 1.1), "white")
    for z in (.45, .95):
        m.box(((x0 + x1) / 2, y, z), (x1 - x0, .05, .07), "white")
    m.build(name, "rails")


def mountain(name, x, y, w=320, h=120):
    """Snow-capped cone built from facets, with a jagged snow line."""
    m, n = Mesh(), 28
    prof = [(1.0, 0), (.62, .22), (.34, .50), (.15, .82), (.085, 1.0)]
    snow = lambda i: .60 + (.09 if i % 2 else -.07) + .03 * math.sin(i * 2.3)

    def at(i, t):                            # point on ray i at height t
        for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
            if t <= z1:
                r = r0 + (r1 - r0) * (t - z0) / (z1 - z0)
                a = 2 * math.pi * i / n
                return (r * w / 2 * math.cos(a), r * w / 2 * math.sin(a), t * h)
    for i in range(n):
        j = i + 1
        for t0, t1 in ((0, .22), (.22, .50)):
            m.face([at(i, t0), at(j, t0), at(j, t1), at(i, t1)], "mountain", True)
        m.face([at(i, .5), at(j, .5), at(j, snow(j % n)), at(i, snow(i))], "mountain", True)
        m.face([at(i, snow(i)), at(j, snow(j % n)), at(j, .82), at(i, .82)], "snow", True)
        m.face([at(i, .82), at(j, .82), at(j, 1), at(i, 1)], "snow", True)
    m.build(name, "towers", loc=(x, y, 0))
