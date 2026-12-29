"""Pieces of the big city Tenjin: large street trees in clumps of two or three greens, a footbridge, a telephone booth, and parts for its buildings.

Looked at for the buildings, all of 1971 to 1990: Shinjuku Sumitomo Building (three sides, pale ribs), Shinjuku Nomura Building (steps and dark
slits), Keio Plaza Hotel (two white slabs of window grid), and the narrow tiled buildings with stacks of signs in Ginza.
"""
import math
import random

import bpy

from mathutils import Vector

from japan import Site
from kit import MATS, Mesh

# leaves: (light, mid, shadow) of the clumps low in the crown, in its middle and on top. Not in the palette: no copy is painted with them
LEAVES = {
    "cumulus": ("#FFFFFF", "#E4F0FF", "#A8CCF8"),
    "zelkova_low": ("#44A848", "#2C8C48", "#145848"), "zelkova_mid": ("#6CCC4C", "#3CA448", "#1C6C4C"), "zelkova_top": ("#A4E45C", "#64C450", "#2C8450"),
    "camphor_low": ("#2C8C50", "#1C7048", "#104C48"), "camphor_mid": ("#48AC50", "#2C8C4C", "#18604C"), "camphor_top": ("#78CC58", "#48A850", "#24744C"),
    "ginkgo_low": ("#70B040", "#4C9444", "#28644C"), "ginkgo_mid": ("#9CD048", "#6CB044", "#387848"), "ginkgo_top": ("#CCEC64", "#98CC4C", "#54904C"),
    "cherry_low": ("#F4A4C4", "#E08CB4", "#A86098"), "cherry_mid": ("#FFC4DC", "#F8A4C8", "#C878A8"), "cherry_top": ("#FFE8F4", "#FFCCE0", "#E494BC"),
}

# trunk height and radius of the crown, as shares of the whole height; how pointed it is; clumps in each ring, from below
SHAPES = {"zelkova": (.36, .37, 0, (7, 8, 5)), "camphor": (.30, .43, 0, (8, 9, 5)), "ginkgo": (.34, .24, 1, (6, 6, 5, 3)), "cherry": (.33, .46, 0, (8, 7, 4))}


FAR = 0                                          # realtime.py raises it while it builds a piece for the distance


def lump(m, c, r, color, squash, rings, seg, dice, rough=.13):
    """A ball with a ragged surface: its outline and its patches of light look like leaves."""
    if FAR:
        lump_near(Mesh(), c, r, color, squash, rings, seg, dice, rough)              # so that all others lie where they do in the full piece
        bead(m, c, r, color, squash, c[0] * 7, 1.02, 1)                               # a tip that is no higher than the ball, because crowns are seen against the sky
        return
    lump_near(m, c, r, color, squash, rings, seg, dice, rough)


def lump_near(m, c, r, color, squash, rings, seg, dice, rough):
    i = len(m.v)
    m.ball(c, r, color, squash, rings, seg)
    seen = {}
    for k in range(i, len(m.v)):
        key = tuple(round(x, 4) for x in m.v[k])
        if key not in seen:
            seen[key] = 1 + rough * (1 if len(seen) % 2 else -1) * dice.uniform(.35, 1)
        m.v[k] = tuple(o + (x - o) * seen[key] for x, o in zip(m.v[k], c))


def bead(m, c, r, color, squash=1.0, turn=0.0, tip=None, tips=2):
    """A ball of 8 triangles for the distance, shaded as round. Its corners lie outside of the ball, so that it covers as much. Its four
    sides share so many tips: with one it is brighter from its shaded side, see countryside.hood. Woods need two for that to be right, and the many clumps of a crown one."""
    n, high, r = len(m.v), r * squash * (tip or WIDER), r * WIDER
    m.v += [(c[0] + r * math.cos(turn + i * math.pi / 2), c[1] + r * math.sin(turn + i * math.pi / 2), c[2]) for i in range(4)] + [(c[0], c[1], c[2] + high)] * tips + [(c[0], c[1], c[2] - high)] * tips
    for i in range(4):
        m._f((n + i, n + (i + 1) % 4, n + 4 + i * tips // 4), color, True)
        m._f((n + (i + 1) % 4, n + i, n + 4 + tips + i * tips // 4), color, True)


WIDER = 1.2


def crown(name, sort, seed, height):
    """A street tree of this height. Its clumps get lighter toward the top, so that they read apart in light and in shade."""
    dice = random.Random(f"{sort} {seed}")
    for color in LEAVES:                         # only their names matter: realtime.colors looks them up
        MATS.setdefault(color, bpy.data.materials.get(color) or bpy.data.materials.new(color))
    stem, wide, pointed, rings = SHAPES[sort]
    low, r = stem * height, wide * height
    high = height - low
    m = Mesh()
    m.cyl((0, 0, 0), (0, 0, low + high * .25), .024 * height, "trunk", seg=4 if FAR else 8, r1=.016 * height)
    for i in range(3):                           # boughs up into the crown
        a = i * 2.1 + dice.random()
        m.cyl((0, 0, low * .8), (math.cos(a) * r * .5, math.sin(a) * r * .5, low + high * .3), .012 * height, "trunk", seg=3 if FAR else 6, r1=.007 * height)
    if not pointed:
        lump(m, (0, 0, low + high * .5), r * .72, sort + "_low", high * .42 / (r * .72), 6, 10, dice)
    for k, count in enumerate(rings):
        t = k / (len(rings) - 1)
        color = sort + ("_low" if t < .3 else "_mid" if t < .8 else "_top")
        out = r * ((1 - t) * .8 + .1 if pointed else (.70, .62, .26)[k])
        z = low + high * ((.16 + .66 * t) if pointed else (.26, .56, .80)[k])
        size = r * (.44 - .12 * t if pointed else (.40, .42, .40)[k]) * (1.35 if pointed else 1)
        start = dice.random() * 6.28
        for i in range(count):
            a = start + (i + dice.uniform(-.2, .2)) * math.tau / count
            far = out * dice.uniform(.88, 1.1)
            s = size * dice.uniform(.85, 1.15)
            c = (far * math.cos(a), far * math.sin(a), z + dice.uniform(-.05, .05) * high)
            lump(m, c, s, color, .82, 6, 11, dice)
            if not pointed and k > 0 or pointed and k == 1:            # a smaller clump of the next lighter green sits on it
                lump(m, (c[0] * 1.06, c[1] * 1.06, c[2] + s * .38), s * .66, sort + ("_mid" if t < .3 else "_top"), .74, 5, 9, dice)
    m.build(name, "distance" if FAR else "trees")


# ---------------------------------------------------------------- on streets
def footbridge(name, half):
    """A steel bridge for people over a road of this half width, with stairs down to both sidewalks."""
    m = Mesh()
    z, reach = 5.4, half + 3.4
    m.box((0, 0, z - .35), (2 * reach, 2.4, .7), "wall_mint")
    m.box((0, 0, z + .03), (2 * reach - .1, 2.2, .08), "sidewalk")
    for y in (-1.15, 1.15):
        a, b = -reach, reach
        if y > 0:
            a, b = a + 2, b - 2                    # the stairs begin here
        m.box(((a + b) / 2, y, z + 1.15), (b - a, .1, .1), "wall_mint")
        m.box(((a + b) / 2, y, z + .55), (b - a, .05, .8), "white")
    for k in (-1, 1):
        x = k * (half + 1)
        m.cyl((x, 0, 0), (x, 0, z - .6), .34, "wall_mint", seg=10)
        m.box((x, 0, z - .8), (1.0, 2.2, .3), "wall_mint")
        x = k * (half + 2.4)
        n = 18
        for i in range(n):
            m.box((x, 1.2 + (i + .5) * 9 / n, z - (i + .5) * z / n - .1), (1.7, 9 / n + .02, .22), "concrete")
        for e in (-.9, .9):
            q = [(x + e - .05, 1.2), (x + e + .05, 1.2), (x + e + .05, 10.2), (x + e - .05, 10.2)]
            top = lambda y: z * (1 - (y - 1.2) / 9)
            m.hexa([(*p, max(top(p[1]) - .35, 0)) for p in q], [(*p, top(p[1]) + .05) for p in q], "wall_mint")
            m.hexa([(*p, top(p[1]) + .95) for p in q], [(*p, top(p[1]) + 1.05) for p in q], "wall_mint")
        for y in (4.2, 7.2):
            m.cyl((x, y, 0), (x, y, z * (1 - (y - 1.2) / 9) - .3), .16, "wall_mint", seg=8)
    m.build(name, "props")


def booth(name):
    """A telephone booth: glass, a red roof and the green card telephone inside."""
    m = Mesh()
    m.box((0, 0, .06), (1.0, 1.0, .12), "concrete")
    for x in (-.45, .45):
        for y in (-.45, .45):
            m.box((x, y, 1.15), (.07, .07, 2.1), "chrome")
    m.box((0, .44, 1.2), (.86, .03, 2.0), "glass")
    m.box((-.44, 0, 1.2), (.03, .86, 2.0), "glass")
    m.box((0, 0, 2.28), (1.06, 1.06, .2), "vermilion")
    m.box((0, 0, 2.42), (.8, .8, .1), "white")
    m.box((0, .28, .95), (.7, .34, .06), "wall_gray")
    m.box((0, .3, 1.24), (.34, .26, .5), "green")
    m.box((-.1, .15, 1.34), (.08, .06, .3), "black")
    m.build(name, "props")


# ---------------------------------------------------------------- parts of buildings: s is a japan.Site
def panes(s, wall, span, z0, z1, columns, rows, w, h, mat="towerglass", rim=None):
    """Single windows in a grid between two heights. From afar they are one band on every floor."""
    if FAR:
        for j in range(rows):
            s.slab(wall, 0, z0 + (j + .5) * (z1 - z0) / rows, span - span / columns + w, h * .8, .06, mat)
        return
    for i in range(columns):
        for j in range(rows):
            u, z = (i - (columns - 1) / 2) * span / columns, z0 + (j + .5) * (z1 - z0) / rows
            if rim:
                s.slab(wall, u, z - h / 2 - .08, w + .2, .14, .16, rim)
            s.slab(wall, u, z, w, h, .06, mat)


def board(name, w, h, text):
    """A painted billboard on a steel frame, for a roof. It faces -Y, and its back shows the frame. Red and white are painted over."""
    s = Site(name, (0, 0, 0))
    m = s.m
    m.box((0, 0, 1.0 + h / 2), (w, .3, h), "red")
    m.box((0, -.02, 1.0 + h + .1), (w + .3, .5, .2), "chrome")
    m.box((0, -.02, .9), (w + .3, .5, .2), "chrome")
    n = max(int(w / 2.2), 2)
    for i in range(n + 1):
        u = -w / 2 + i * w / n
        m.box((u, .3, h / 2 + .5), (.12, .12, h + 1), "pole")
        m.cyl((u, .3, h * .8), (u, 1.9, 0), .06, "pole", seg=5)
    for i in range(3):
        m.box((0, .3, 1 + h * (i + .5) / 3), (w, .1, .1), "pole")
    k = max(int(w / 2.5), 1)
    for i in range(k):                             # lamps that light it at night
        u = -w / 2 + (i + .5) * w / k
        m.box((u, -.75, h + 1.35), (.4, .25, .2), "chrome")
        m.box((u, -.4, h + 1.3), (.06, .8, .06), "pole")
    wall = (Vector((0, -.15, 0)), Vector((0, -1, 0)))
    kind = sum(map(ord, text)) % 3                 # plain, in a frame, or with a band below the name
    if kind == 1:
        for z in (1.3, h + .7):
            s.slab(wall, 0, z, w - .3, .18, .04, "white")
        for u in (-w / 2 + .25, w / 2 - .25):
            s.slab(wall, u, 1 + h / 2, .18, h - .5, .04, "white")
    if kind == 2:
        s.slab(wall, 0, 1 + h * .14, w, h * .16, .04, "white")
    s.text(wall, text, 0, 1 + h * (.6 if kind == 2 else .5), w * .86, h * (.62 if kind == 2 else .74), "white", .03)
    s.done()


def tank(s, x, y, z, size=1.0):
    """The water tank on legs that every roof had."""
    m = s.m
    for a in (-.7, .7):
        for b in (-.7, .7):
            m.box((x + a * size, y + b * size, z + .6 * size), (.14, .14, 1.2 * size), "pole")
    m.cyl((x, y, z + 1.2 * size), (x, y, z + 3.0 * size), 1.05 * size, "wall_mint", seg=14)
    m.cyl((x, y, z + 3.0 * size), (x, y, z + 3.4 * size), 1.05 * size, "wall_mint", seg=14, r1=.3)


def antenna(s, x, y, z, h=4.5):
    s.m.cyl((x, y, z), (x, y, z + h), .06, "pole", seg=5)
    for i in range(4):
        s.m.box((x, y, z + h - .3 - i * .45), (1.5 - i * .15, .05, .05), "pole")


def garden(s, x, y, z, w, d, seed=1, big=1.0):
    """Shrubs and small trees along a roof, spilling over its edge."""
    dice = random.Random(seed)
    s.m.box((x, y, z + .25), (w, d, .5), "concrete")
    if FAR:
        s.m.box((x, y, z + 1.0 * big), (w, d, 1.3 * big), "leaf_dark")
        return
    for i in range(max(int(w * d / 2.2), 3)):
        a, b, r = x + dice.uniform(-.5, .5) * w, y + dice.uniform(-.5, .5) * d, dice.uniform(.6, 1.15) * big
        lump(s.m, (a, b, z + .4 + r * .7), r, dice.choice(("leaf", "leaf", "leaf_dark")), .85, 5, 9, dice)


# ---------------------------------------------------------------- in the sky
def cumulus(name):
    """Towers of summer cloud all around, 260 m off, with flat feet: the game shows them seven times as large and as far."""
    dice = random.Random(90)
    MATS.setdefault("cumulus", bpy.data.materials.get("cumulus") or bpy.data.materials.new("cumulus"))
    m = Mesh()
    for at, wide, high in ((-24, 70, 66), (17, 62, 88), (62, 80, 58), (104, 60, 80), (150, 84, 60), (196, 60, 86), (243, 76, 62), (296, 66, 82)):
        a = math.radians(at)
        out, side = Vector((math.sin(a), math.cos(a), 0)), Vector((math.cos(a), -math.sin(a), 0))
        for i in range(30):
            t = i / 29                             # from the foot to the top, which is narrow and leans over
            across = dice.uniform(-1, 1) * wide * .5 * (1 - t) ** .8 + t * high * .12
            r = (15 - 6 * t) * dice.uniform(.75, 1.2)
            c = out * (265 + dice.uniform(-12, 12)) + side * across + Vector((0, 0, 14 + t * (high - 20)))
            lump(m, c, r, "cumulus", .86, 7, 12, dice, .04)
    m.build(name, "sky")
