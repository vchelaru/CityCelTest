"""bathhouse: the old public bath of a hot spring village. Two wide floors, a curved porch, a lookout with red windows and a steaming chimney."""
import math

from japan import Site, gable, gable_end, pent, walls
from mathutils import Vector


def curved_roof(s, w, y0, y1, z, rise, mat):
    """Karahafu: a porch roof that swells in the middle and turns up at its ends."""
    k = 18
    at = lambda f: (f * w / 2, z + rise * (.5 + .5 * math.cos(math.pi * min(abs(f) * 1.15, 1))) + .35 * max(abs(f) - .8, 0) / .2)
    pts = [at(-1 + 2 * i / k) for i in range(k + 1)]
    for (xa, za), (xb, zb) in zip(pts, pts[1:]):
        for a, b, t, m in ((y0, y1, .26, mat), (y0 - .08, y0 + .12, -.34, "vermilion")):
            q = [(xa, a, za), (xb, a, zb), (xb, b, zb), (xa, b, za)]
            u = [(x, y, zz + t) for x, y, zz in q]
            s.m.hexa(q if t > 0 else u, u if t > 0 else q, m)
    for xa, za in pts[::2]:
        s.m.cyl((xa, y0 - .05, za + .28), (xa, y1, za + .28), .07, mat, seg=6)
    # the wall under the curve
    for (xa, za), (xb, zb) in zip(pts[2:-2], pts[3:-2]):
        s.m.hexa([(xa, y0 + .3, z - .2), (xb, y0 + .3, z - .2), (xb, y0 + .5, z - .2), (xa, y0 + .5, z - .2)],
                 [(xa, y0 + .3, za), (xb, y0 + .3, zb), (xb, y0 + .5, zb), (xa, y0 + .5, za)], "wall_cream")


def storey(s, w, d, y, z, h, bays, rail=True):
    """A band of paper windows between dark posts, with a red railing, on all sides but the back."""
    front = (Vector((0, y, 0)), Vector((0, -1, 0)))
    left, right = (Vector((-w / 2, y + d / 2, 0)), Vector((-1, 0, 0))), (Vector((w / 2, y + d / 2, 0)), Vector((1, 0, 0)))
    for wall, span, n in ((front, w, bays), (left, d, max(2, round(bays * d / w))), (right, d, max(2, round(bays * d / w)))):
        s.slab(wall, 0, z + h * .52, span - .3, h * .56, .05, "yellow")
        for i in range(n * 3 + 1):
            wide = .24 if i % 3 == 0 else .07
            s.slab(wall, (i / (n * 3) - .5) * (span - .3), z + h / 2, wide, h if i % 3 == 0 else h * .56, .12 if i % 3 == 0 else .08, "wood_dark")
        s.slab(wall, 0, z + h * .52, span - .3, .07, .08, "wood_dark")
        if rail:
            for zz in (.35, .85):
                s.slab(wall, 0, z + zz, span + .9, .1, .1, "vermilion", .45)
            for i in range(n * 2 + 1):
                s.slab(wall, (i / (n * 2) - .5) * (span + .8), z + .5, .11, .95, .11, "vermilion", .45)
            s.slab(wall, 0, z + .06, span + 1, .12, .6, "wood")


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters."""
    s = Site(name, (0, 0, 0))
    front, left, right = walls(width, depth)
    w2, d2, y2 = width - 4, depth - 4, 2

    # ground floor: white plaster over a dark wooden foot
    s.m.box((0, depth / 2, .2), (width + .5, depth + .5, .4), "stone")
    s.m.box((0, depth / 2, 2.1), (width, depth, 4.2), "wall_cream")
    for wall, span in ((front, width), (left, depth), (right, depth)):
        s.slab(wall, 0, 1.0, span + .1, 1.3, .08, "wood")
        k = round(span / 2)
        for i in range(k + 1):
            s.slab(wall, (i / k - .5) * span, 2.1, .22, 4.1, .13, "wood_dark")
        pent(s, wall, 0, 4.7, span + 2.6, 1.5, "roof_blue", .75)
    for x in (-9, -6.5, 6.5, 9):
        s.window(front, x, 2.45, 1.6, 1.3, "wood_dark", 3)
    for side in (left, right):
        for y in (-5, -1, 3):
            s.window(side, y, 2.45, 1.6, 1.2, "wood_dark", 3)

    # upper floor and the big roof
    s.m.box((0, y2 + d2 / 2, 6.1), (w2, d2, 3.8), "wall_cream")
    storey(s, w2, d2, y2, 4.75, 3.0, 9)
    gable(s, w2, d2, 8.0, 3.4, "roof_blue", 1.3, y=y2 + d2 / 2)
    gable_end(s, w2, d2, 8.0, 3.4, "wall_cream", y=y2 + d2 / 2)
    for a in (-1, 1):                                       # a front gable on each wing
        gable(s, 5, 5, 7.9, 1.9, "roof_blue", .7, x=a * 6.3, y=y2 + 2.0, along="y")
        s.m.prism([(a * 6.3 - 2.5, 7.7), (a * 6.3 + 2.5, 7.7), (a * 6.3, 9.8)], y2 - .35, y2 + 1, "wall_cream")
        s.slab((Vector((a * 6.3, y2 - .35, 0)), Vector((0, -1, 0))), 0, 8.45, 1.1, .8, .08, "vermilion")

    # the lookout on the ridge, with its red windows
    ty, tz = y2 + d2 / 2, 10.7
    s.m.box((0, ty, tz + 1.2), (4.2, 4.2, 3.2), "wall_cream")
    for n in ((0, -1, 0), (-1, 0, 0), (1, 0, 0)):
        n = Vector(n)
        wall = (Vector((0, ty, 0)) + n * 2.1, n)
        s.slab(wall, 0, tz + 1.7, 3.6, 1.5, .06, "red")
        for i in range(5):
            s.slab(wall, (i - 2) * .9, tz + 1.7, .12, 1.7, .1, "wood_dark")
        for zz in (.9, 1.7, 2.5):
            s.slab(wall, 0, tz + zz, 3.7, .1, .1, "wood_dark")
    gable(s, 4.2, 4.2, tz + 2.8, 1.7, "roof_blue", .9, y=ty, along="y")
    gable_end(s, 4.2, 4.2, tz + 2.8, 1.7, "wall_cream", y=ty, along="y")
    s.m.cyl((0, ty, tz + 4.5), (0, ty, tz + 5.6), .08, "yellow", seg=8)
    s.m.ball((0, ty, tz + 5.7), .28, "yellow", 1, 6, 10)

    # the porch: posts, curved roof, curtain, name board and lanterns
    for x in (-3.6, 3.6):
        s.m.box((x, -3.2, 2.0), (.4, .4, 4.0), "vermilion")
        s.m.box((x, -3.2, .3), (.7, .7, .6), "stone")
    s.m.box((0, -3.2, 3.75), (8.2, .35, .45), "vermilion")
    s.m.box((0, -1.8, .12), (8.4, 3.8, .24), "stone")
    curved_roof(s, 10.4, -4.2, .6, 4.3, 2.3, "roof_blue")
    porch = (Vector((0, -3.4, 0)), Vector((0, -1, 0)))
    board = (Vector((0, -3.95, 0)), Vector((0, -1, 0)))                      # the name on it comes from the plan
    s.slab(board, 0, 5.05, 3.54, 1.19, .07, "yellow")
    s.slab(board, 0, 5.05, 3.4, 1.05, .1, "wood_dark")
    s.slab(front, 0, 1.6, 5.4, 2.8, .1, "wood_dark")
    s.slab(front, 0, 1.6, 4.8, 2.6, .05, "yellow", .1)
    for i in range(7):
        s.slab(front, (i - 3) * .8, 1.6, .1, 2.6, .05, "wood_dark", .15)
    for i in range(3):
        s.slab(porch, (i - 1) * 2.1, 2.75, 2.02, 1.55, .04, "indigo", .05)
    s.text(porch, "ゆ", 0, 2.75, 1.7, 1.5, "white", .11)
    for x in (-4.6, 4.6):
        s.lantern(porch, "ゆ", x, 2.95, .55, .15, "vermilion", "white")
    for i in range(4):
        for a in (-1, 1):
            s.lantern(front, "湯", a * (5.4 + i * 1.75), 3.45, .32, 1.15, "white", "red")

    # the chimney of the boiler house
    cx, cy = width / 2 - 2.6, depth - 2.2
    s.m.cyl((cx, cy, 0), (cx, cy, 17), .95, "wall_brick", seg=14, r1=.7)
    for z in (13.2, 15.2, 16.9):
        s.m.cyl((cx, cy, z), (cx, cy, z + .35), .92, "white", seg=14)
    s.done()

    # the colors that wall and roof in bathhouse.txt replace
    return {"wall_cream": 1, "roof_blue": 2}
