"""Pieces for the harbor, downtown, temple town, suburb and freeways. Same local space as japan.py: front at y=0 facing -Y."""
import math
import random

from mathutils import Vector

from japan import UP, Site, far, gable, gable_end, walls
from kit import Mesh, slash


def F_at(x, y, z=0):
    return (Vector((x, y, z)), Vector((0, -1, 0)))


# ---------------------------------------------------------------- downtown
FIRMS = ("日の出銀行", "東西商事", "青空保険", "大和電機", "みらい証券", "朝日新報", "中央ビル", "星野製薬")


def office(name, w, floors, style):
    """Office block: glass lobby under a canopy, floors of glass in one of three patterns, plant on the roof. Nothing of it depends on its name or on how many floors
    it has but the floors themselves: the game draws every height as a copy of the one with 16 floors (Tall.cs). So the name on its board and the red mast are models of their own."""
    s = Site(name, (0, 0, 0), "towers")
    d, f = (14.6, 3.3) if w > 14 else (12.6, 3.3)
    h = 4.6 + (floors - 1) * f
    m = s.m
    m.box((0, d / 2, h / 2), (w, d, h), "wall_gray")
    m.box((0, d / 2, h + .45), (w + .3, d + .3, .9), "wall_gray")
    m.box((0, d / 2, 2.1), (w + .12, d + .12, 3.2), "towerglass")
    for x in [-w / 2 + .5 + i * (w - 1) / 4 for i in range(5)]:
        m.box((x, -.02, 2.2), (.55, .5, 4.4), "concrete")
    m.box((0, -.7, 3.95), (w * .5, 1.8, .3), "chrome")                        # canopy
    F, L, R = walls(w, d)
    s.door(F_at(0, -.1), 0, 2.6, 2.6)
    s.slab(F, 0, 4.75, w * .62, .95, .2, "blue", .06)                         # the board for the firm's name. Each copy paints it: Tall.Board in the game
    sides = ((F, w), (L, d), (R, d), ((Vector((0, d, 0)), Vector((0, 1, 0))), w))

    def pane(wall, u, z, w, h):
        """From afar only the face of it that looks out, where the near one has it: the place of a pane says which of its rooms are lit. No two of them touch."""
        if far():
            s.flat(wall, [(u - w / 2, z - h / 2), (u + w / 2, z - h / 2), (u + w / 2, z + h / 2), (u - w / 2, z + h / 2)], "towerglass", .07)
        else:
            s.slab(wall, u, z, w, h, .07, "towerglass")

    for i in range(1, floors):                   # floor by floor, so that a window has the same number for the night whatever is above it
        for wall, span in sides:
            z = 4.6 + (i - 1) * f + (2.35 if i == 1 and wall is F else 1.75)
            t = 1.2 if i == 1 and wall is F else 1.9
            if style == "a":
                pane(wall, 0, z, span - 1.3, t)
                s.slab(wall, 0, z - t / 2 - .1, span - 1.1, .16, .1 if far() else .2, "chrome")      # from afar a flat band
            elif style == "b":
                k = int(span / 3)
                for j in range(k):
                    pane(wall, (j - (k - 1) / 2) * (span - .8) / k, z, 1.9, t)
            else:
                pane(wall, 0, z, span - .9, t + .5)
    for wall, span in sides if style == "c" else ():
        k = int(span / 1.9)
        for j in range(k + 1):
            s.slab(wall, -span / 2 + .35 + j * (span - .7) / k, (h + 5.4) / 2, .3, h - 5.4, .42, "wall_gray")
    m.box((w * .14, d * .55, h + 2.1), (w * .4, d * .4, 2.6), "concrete")
    for x in (-w * .32, -w * .18):
        m.box((x, d * .4, h + 1.4), (1.5, 2.4, 1.2), "chrome")
    s.done()


def firm(name, k):
    """The name of a firm on the board of an office: the same letters fit the boards of all widths. Each copy paints them: see Tall.NameOn in the game."""
    s = Site(name, (0, 0, 0), "towers")
    s.text(F_at(0, 0), FIRMS[k], 0, 4.75, 12 * .62 * .92, .95 * .92, "white", .06 + .2 + .012)
    s.done()


def radiotower(name, h=92):
    """Lattice tower, orange and white, with a visitor deck: seen from the next hub."""
    m = Mesh()
    half = lambda z: 11.2 * (1 - z / h) ** 1.7 + 1.0                          # legs sweep out toward the ground
    zs = [0, 7, 14, 21, 28, 35, 42, 49, 56, 63, 70, 78]
    for i, (z0, z1) in enumerate(zip(zs, zs[1:])):
        c = "vermilion" if i % 4 < 2 else "white"
        a, b, r = half(z0), half(z1), .75 - i * .045
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            m.hexa([(sx * a + dx * r, sy * a + dy * r, z0) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))],
                   [(sx * b + dx * r, sy * b + dy * r, z1) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))], c)
        for (ax, ay), (bx, by) in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            m.cyl((ax * b, ay * b, z1), (bx * b, by * b, z1), .3, c, seg=6)
            if i:                                                             # the lowest bay is open: an arch to walk under
                m.cyl((ax * a, ay * a, z0), (bx * b, by * b, z1), .2, c, seg=6)
                m.cyl((bx * a, by * a, z0), (ax * b, ay * b, z1), .2, c, seg=6)
    for z, r, t in ((40, 6.2, 4.4), (66, 3.4, 2.6)):                          # decks
        m.box((0, 0, z), (r * 2, r * 2, t), "white")
        m.box((0, 0, z + .2), (r * 2 + .15, r * 2 + .15, t * .45), "towerglass")
        m.box((0, 0, z + t / 2 + .2), (r * 2 + .8, r * 2 + .8, .4), "vermilion")
        m.box((0, 0, z - t / 2 - .2), (r * 2 + .8, r * 2 + .8, .4), "vermilion")
    m.box((0, 0, 3.2), (8, 8, 6.4), "wall_cream")                             # hall at its foot
    m.box((0, 0, 2.2), (8.12, 8.12, 2.8), "towerglass")
    m.box((0, 0, 6.6), (9, 9, .5), "vermilion")
    m.cyl((0, 0, 78), (0, 0, h), .5, "white", seg=8, r1=.25)
    for z in (81, 85, 89):
        m.cyl((0, 0, z), (0, 0, z + 1.4), .62, "vermilion", seg=8)
    m.build(name, "towers")
    s = Site(name + "_sign", (0, 0, 0))
    s.sign(F_at(0, -4.1), "電波塔", 0, 4.9, 4.6, 1.2, "vermilion", "white", .2)
    s.done()


# ---------------------------------------------------------------- harbor
def warehouse(name, w, d=12.0):
    """Gabled warehouse: a number on the front, two big doors, windows high up."""
    s = Site(name, (0, 0, 0))
    F, L, R = walls(w, d)
    h = 6.2
    s.m.box((0, d / 2, .25), (w + .2, d + .2, .5), "concrete")
    s.m.box((0, d / 2, h / 2), (w, d, h), "wall_brick")
    gable(s, w, d, h, 2.6, "roof_gray", .5, along="y")
    gable_end(s, w, d, h, 2.6, "wall_brick", along="y")
    n = sum(map(ord, name)) % 2
    for u in (-w * .24, w * .24):
        s.slab(F, u, 2.2, w * .36, 4.0, .1, "concrete")
        s.slab(F, u, 2.1, w * .32, 3.8, .06, "teal" if n else "indigo", .1)
        for i in range(1, 7):                                                 # slats of the shutter
            s.slab(F, u, .2 + i * .54, w * .32, .05, .03, "chrome", .16)
        s.slab(F, u, 4.6, w * .4, .18, 1.1, "chrome")
    s.sign(F, "港湾倉庫", 0, 5.6, w * .46, .95, "white", "indigo", .12)
    s.m.cyl((0, -.02, 7.5), (0, -.14, 7.5), .75, "white", seg=20)
    s.text(F, "8" if n else "3", 0, 7.5, 1, 1, "vermilion", .155)
    for wall in (L, R):
        for i in range(4):
            s.window(wall, (i - 1.5) * 2.7, 4.6, 1.5, .9, "chrome", 2)
        for i in range(5):
            s.slab(wall, (i - 2) * 2.7, h / 2, .3, h, .18, "wall_brick")
    s.done()


def containers(name, kind):
    """A stack of shipping containers, long side to the front."""
    s = Site(name, (0, 0, 0))
    paint = (("vermilion", "blue"), ("teal", "orange", "indigo"), ("yellow", "vermilion"))[kind - 1]
    for i, c in enumerate(paint):
        z, x = 1.3 + i * 2.6, (.0, .12, -.1)[i]
        s.m.box((x, 0, z), (6.0, 2.4, 2.5), c)
        for side in (-1, 1):
            wall = (Vector((x, side * 1.2, 0)), Vector((0, side, 0)))
            for k in range(9):
                s.slab(wall, (k - 4) * .62, z, .2, 2.2, .06, c)
        end = (Vector((x + 3.0, 0, 0)), Vector((1, 0, 0)))
        s.slab(end, 0, z, .06, 2.3, .06, "chrome")
        for u in (-.55, .55):
            s.slab(end, u, z, .08, 2.2, .1, "chrome")
    s.done()


def crane(name):
    """Quay crane: a portal on four legs and a boom out over the water (toward +Y)."""
    m = Mesh()
    a, b = 7.0, 5.0
    for sx in (-1, 1):
        for sy in (-1, 1):
            m.box((sx * a, sy * b, .5), (1.6, 2.2, 1.0), "black")
            m.box((sx * a, sy * b, 12), (1.1, 1.1, 22), "vermilion")
        m.box((sx * a, 0, 9.5), (.9, 2 * b, .9), "vermilion")
        m.box((sx * a, 0, 22.6), (1.0, 2 * b + 1, 1.2), "vermilion")
        m.cyl((sx * a, -b, 10), (sx * a, b, 22), .3, "vermilion", seg=8)
        m.box((sx * 2.2, 6.5, 24), (.8, 44, 1.5), "white")                    # the two beams of the boom
    for sy in (-1, 1):
        m.box((0, sy * b, 22.8), (2 * a + 1, 1.0, 1.2), "vermilion")
        m.box((0, sy * b, 9.5), (2 * a, .8, .8), "vermilion")
    for y in range(-14, 29, 6):
        m.box((0, y, 24), (4.6, .5, .6), "white")
    for x in (-2.2, 2.2):                                                     # mast and stays
        m.box((x, -3, 30), (.7, .7, 13), "vermilion")
        m.cyl((x, -3, 36), (x, 26, 25), .14, "pole", seg=6)
        m.cyl((x, -3, 36), (x, 12, 25), .14, "pole", seg=6)
        m.cyl((x, -3, 36), (x, -14, 25), .14, "pole", seg=6)
    m.box((0, -3, 36.3), (5.4, .9, .9), "vermilion")
    m.box((0, -11, 26.6), (5.6, 7, 3.6), "wall_cream")                        # machine house
    m.box((0, -14.55, 26.8), (4.4, .12, 1.4), "towerglass")
    m.box((3.6, 9, 21.4), (2.4, 2.8, 2.6), "white")                           # cabin
    m.box((3.6, 9, 21.6), (2.5, 2.9, 1.2), "towerglass")
    m.box((0, 14, 22.6), (4.0, 3.0, 1.0), "black")                            # trolley, with a container hanging
    for x in (-1.4, 1.4):
        m.cyl((x, 14, 22.4), (x, 14, 14.4), .06, "black", seg=5)
    m.box((0, 14, 13), (2.4, 6, 2.5), "blue")
    m.build(name, "buildings")
    s = Site(name + "_sign", (0, 0, 0))
    s.sign(F_at(0, -5.5), "みなと", 0, 22.8, 6.5, 1.0, "vermilion", "white", .1)
    s.done()


def hull(m, L, W, h, mat, stripe, z0=-.7):
    """Boat hull along X, bow at +X."""
    def ring(z, k):
        return [(-L / 2, -W / 2 * k, z), (L * .22, -W / 2 * k, z), (L / 2 * (.9 + .1 * k), 0, z + (h * .25 if z > 0 else 0)), (L * .22, W / 2 * k, z), (-L / 2, W / 2 * k, z)]
    lo, mid, hi = ring(z0, .72), ring(z0 + h * .45, .92), ring(z0 + h, 1)
    for a, b, c in ((lo, mid, stripe), (mid, hi, mat)):
        for i in range(5):
            j = (i + 1) % 5
            m.face([a[i], a[j], b[j], b[i]], c)
    m.face(hi, "wood")


def boat(name):
    """Fishing boat."""
    m = Mesh()
    hull(m, 9, 2.8, 1.9, "white", "blue")
    m.box((-1.4, 0, 2.1), (2.6, 1.7, 1.9), "white")
    m.box((-1.4, 0, 2.4), (2.7, 1.8, .7), "towerglass")
    m.box((-1.4, 0, 3.15), (3.0, 2.0, .2), "vermilion")
    m.cyl((-2.4, 0, 3.2), (-2.4, 0, 6), .06, "pole", seg=6)
    m.cyl((1.6, 0, 1.3), (1.6, 0, 4.4), .06, "pole", seg=6)
    for x in (-3.6, .8, 2.2):
        m.ball((x, 1.1, 1.6), .28, "orange", 1, 6, 10)
    m.build(name, "buildings")


def ship(name):
    """Small freighter with containers."""
    m = Mesh()
    hull(m, 30, 7.4, 4.4, "indigo", "vermilion")
    m.box((-11, 0, 6.4), (5, 6.2, 5.4), "white")
    for z in (5.6, 7.7):
        m.box((-11, 0, z), (5.1, 6.3, .8), "towerglass")
    m.box((-11, 0, 9.3), (5.8, 7, .4), "vermilion")
    m.cyl((-12, 0, 9.4), (-12, 0, 12), .8, "vermilion", cap="black", seg=14)
    for i, c in enumerate(("teal", "orange", "blue", "yellow", "vermilion", "white")):
        m.box((-4.5 + i // 2 * 6.4, 0, 5.1 + i % 2 * 2.6), (6.0, 5, 2.5), c)
    m.build(name, "buildings")


# ---------------------------------------------------------------- temple town
def pagoda(name):
    """Five roofs, each a little smaller, and a golden spire."""
    s = Site(name, (0, 0, 0))
    m = s.m
    m.box((0, 0, .5), (12, 12, 1.0), "stone")
    m.box((0, -6.6, .3), (3.6, 1.4, .6), "stone")
    z = 1.0
    for i in range(5):
        w, r = 7.2 - i * .7, 6.2 - i * .55
        h = 3.5 - i * .1
        m.box((0, 0, z + h / 2), (w, w, h), "wall_cream")
        for wall in ((Vector((0, -w / 2, 0)), Vector((0, -1, 0))), (Vector((0, w / 2, 0)), Vector((0, 1, 0))), (Vector((-w / 2, 0, 0)), Vector((-1, 0, 0))), (Vector((w / 2, 0, 0)), Vector((1, 0, 0)))):
            for u in (-1, -.36, .36, 1):
                s.slab(wall, u * (w / 2 - .15), z + h / 2, .3, h, .12, "vermilion")
            s.slab(wall, 0, z + h - .3, w + .2, .3, .16, "vermilion")
            s.slab(wall, 0, z + .25, w + .2, .25, .16, "vermilion")
            s.slab(wall, 0, z + 1.35, w * .26, 1.9, .07, "wood_dark")
        if i:                                                                 # railing around the floor
            for a in (-1, 1):
                for zz in (.35, .75):
                    m.box((0, a * (w / 2 + .5), z + zz), (w + 1.1, .1, .1), "vermilion")
                    m.box((a * (w / 2 + .5), 0, z + zz), (.1, w + 1.1, .1), "vermilion")
        e, t = z + h - .35, z + h + 1.25                                      # hip roof with lifted corners
        top = w / 2 - .5
        for q in range(4):
            c, sn = (1, 0, -1, 0)[q], (0, 1, 0, -1)[q]
            R = lambda x, y, zz: (x * c - y * sn, x * sn + y * c, zz)
            pts = [R(-r, -r, e + .55), R(-r * .5, -r, e + .08), R(r * .5, -r, e + .08), R(r, -r, e + .55), R(top, -top, t), R(-top, -top, t)]
            m.face(pts[:2] + [pts[5]], "roof_gray")
            m.face([pts[1], pts[2], pts[4], pts[5]], "roof_gray")
            m.face([pts[2], pts[3], pts[4]], "roof_gray")
            low = [(x, y, zz - .28) for x, y, zz in pts[:4]]
            for a in range(3):
                m.face([low[a], low[a + 1], pts[a + 1], pts[a]], "roof_gray")
            m.face([(x * .55, y * .55, e + .1) for x, y, _ in (pts[3], pts[0])] + [low[0], low[1], low[2], low[3]], "wood_dark")
            for f in (-.6, -.3, 0, .3, .6):
                m.cyl(R(f * r, -r + .02, e + .16 + .1 * abs(f)), R(f * top * 1.05, -top, t + .02), .07, "roof_gray", seg=5)
            m.cyl(R(-r, -r, e + .6), R(-top, -top, t + .05), .13, "roof_gray", seg=6)
        m.box((0, 0, t - .05), (top * 2, top * 2, .3), "roof_gray")
        z = z + h + 1.1
    m.cyl((0, 0, z), (0, 0, z + 7), .13, "yellow", seg=8)
    for i in range(6):
        m.cyl((0, 0, z + 1.4 + i * .7), (0, 0, z + 1.65 + i * .7), .62 - i * .06, "yellow", seg=14)
    m.ball((0, 0, z + 6.6), .36, "yellow", 1.2, 8, 12)
    s.done()


# ---------------------------------------------------------------- suburb
def school(name, w=44.0, d=9.0):
    """Three floors of classrooms and a clock tower over the entrance."""
    s = Site(name, (0, 0, 0))
    F, L, R = walls(w, d)
    h = 10.6
    s.m.box((0, d / 2, h / 2), (w, d, h), "wall_cream")
    s.m.box((0, d / 2, h + .25), (w + .5, d + .5, .6), "white")
    B = (Vector((0, d, 0)), Vector((0, 1, 0)))
    for i in range(3):
        z = 2.0 + i * 3.4
        for wall in (F, B):
            s.slab(wall, 0, z - 1.15, w + .1, .22, .14, "white")
            for k in range(10):
                u = (k - 4.5) * 4.2
                if wall is F and abs(u) < 3.5:
                    continue
                s.window(wall, u, z + .2, 3.3, 1.8, "chrome", 4)
        for wall in (L, R):
            s.window(wall, 0, z + .2, 1.6, 1.8)
    s.m.box((0, 0, 8.5), (7.4, 3.0, 17), "wall_cream")                        # clock tower
    s.m.box((0, 0, 17.2), (8.0, 3.6, .5), "white")
    P = F_at(0, -1.5)
    gable(s, 7.4, 3.0, 17.4, 2.0, "roof_blue", .5, 0, 0)
    gable_end(s, 7.4, 3.0, 17.4, 2.0, "wall_cream", 0, 0)
    s.m.cyl((0, -1.5, 13.8), (0, -1.68, 13.8), 1.75, "wood_dark", cap="white", seg=32)
    for a in range(12):
        t = a * math.tau / 12
        s.slab(P, 1.38 * math.sin(t), 13.8 + 1.38 * math.cos(t), .16, .16, .02, "black", .19)
    s.slab(P, 0, 14.3, .14, 1.15, .03, "black", .2)
    s.slab(P, .38, 13.8, .8, .16, .03, "black", .2)
    s.window(P, 0, 9.6, 3.2, 2.0, "chrome", 3)
    s.slab(P, 0, 6.4, 6.4, 1.0, .14, "white")                                # its name comes from the plan
    s.door(P, 0, 3.6, 2.8)
    s.slab(P, 0, 3.6, 5.4, .3, 1.8, "white")
    s.m.cyl((9, -14, 0), (9, -14, 9), .09, "chrome", seg=8)                   # flag pole
    s.done()


# ---------------------------------------------------------------- freeway
def lamp(name):
    """Double lamp that stands on the barrier in the middle: arms along Y."""
    m = Mesh()
    m.cyl((0, 0, .8), (0, 0, 9.6), .13, "white", seg=8, r1=.09)
    for s in (-1, 1):
        m.cyl((0, 0, 9.5), (0, s * 2.6, 10.1), .06, "white", seg=6)
        m.box((0, s * 3.0, 10.12), (.42, 1.1, .16), "white")
    m.build(name, "props")


def gantry(name, title, roman, km):
    """Green board over one side of the road. The post at x=5 stands on the barrier, which is on the right of the traffic that sees its front."""
    s = Site(name, (0, 0, 0))
    m = s.m
    m.cyl((5.0, 0, 0), (5.0, 0, 8.4), .2, "gray", seg=12)
    m.box((5.0, 0, .3), (.7, .7, .6), "concrete")
    for z in (6.5, 7.8):
        m.cyl((5.0, 0, z), (-4.2, 0, z), .1, "gray", seg=8)
    for i in range(7):
        x = -4 + i * 1.5
        m.cyl((x, 0, 6.5 if i % 2 else 7.8), (x + 1.5, 0, 7.8 if i % 2 else 6.5), .05, "gray", seg=6)
    B = F_at(-.6, -.12)
    s.slab(B, 0, 7.1, 7.0, 3.0, .1, "white")
    s.slab(B, 0, 7.1, 6.8, 2.8, .03, "green", .1)
    s.text(B, title, -.75, 7.55, 4.6, 1.35, "white", .145)
    s.text(B, roman, -.75, 6.3, 4.4, .72, "white", .145)
    s.text(B, km, 2.45, 7.5, 1.5, .95, "white", .145)
    s.text(B, "km", 2.45, 6.6, 1.2, .6, "white", .145)
    s.done()


# ---------------------------------------------------------------- land
def grove(name, seed):
    """Six trees in simple shapes: woods for a passing car."""
    random.seed(seed * 31)
    m = Mesh()
    for i in range(6):
        a, r = i * 1.05 + random.uniform(-.2, .2), 0 if i == 0 else random.uniform(3.4, 5.6)
        x, y, k = r * math.cos(a), r * math.sin(a), random.uniform(1.5, 2.5)
        m.cyl((x, y, 0), (x, y, 1.7 * k), .2 * k, "trunk", seg=5)
        for j in range(2):
            b = j * 2.1 + i
            o = .7 * k if j else 0
            m.ball((x + o * math.cos(b), y + o * math.sin(b), (2.35 if j else 2.9) * k), (1.0 if j else 1.1) * k, "leaf", .9, 5, 8)
    m.build(name, "trees")
