"""somemonoya: a dye works with its cloth hung out to dry, whole lengths of it from high frames of timber, as at the dyers of Sakai, Osaka, who hang theirs about 7 m high."""
from mathutils import Vector

from japan import Site, far, gable, gable_end, pent, walls

CLOTH = ("indigo", "white", "vermilion", "indigo", "teal", "white", "yellow", "indigo", "pink", "white", "blue", "indigo", "orange", "white", "teal", "indigo", "vermilion", "blue")


def cloth(m, x, y, top, low, color, i, w=.92):
    """One length over the bar: it swings a little, and some are dyed in bands."""
    t = .04
    k = 1 if far() else 4
    def at(f):
        return y + (.16 if i % 2 else -.16) * f * f + (0 if far() else .07 * (1 if round(f * k) % 2 else -1) * f), top + (low - top) * f
    def ring(y0, z):
        return [Vector((x - w / 2, y0 - t, z)), Vector((x + w / 2, y0 - t, z)), Vector((x + w / 2, y0 + t, z)), Vector((x - w / 2, y0 + t, z))]
    for j in range(k):
        m.hexa(ring(*at((j + 1) / k)), ring(*at(j / k)), "white" if color != "white" and i % 3 == 0 and j == 2 else color)


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    half = width / 2
    # two frames, the one behind higher. The cloth ends above the heads of those who work under it
    x0, x1 = -half, half - 11.2
    for row, (y, top, low) in enumerate(((3.2, 7.6, 2.3), (8.4, 10.2, 3.4))):
        for i in range(0, 5, 2 if far() else 1):
            x = x0 + .3 + (x1 - x0 - .6) * i / 4
            m.box((x, y, top / 2 + .15), (.26, .26, top + .3), "wood")
            for k in () if far() else (-1, 1):
                m.cyl((x, y + k * 1.5, 0), (x, y, top * .55), .09, "wood_dark", seg=5)
        for dy in (0,) if far() else (-.22, .22):
            m.box(((x0 + x1) / 2, y + dy, top + .1), (x1 - x0 + .6, .13, .18), "wood_dark")
        m.box(((x0 + x1) / 2, y, 1.0), (x1 - x0 - .6, .1, .12), "wood_dark")
        step = 2.16 if far() else 1.08
        count = int((x1 - x0 - 1) / step)
        for i in range(count):
            x = (x0 + x1) / 2 + (i - (count - 1) / 2) * step
            j = i * 2 if far() else i
            cloth(m, x, y, top + .22, low + ((j * 7) % 4) * .18, CLOTH[(j + row * 5) % len(CLOTH)], j + row, step * .85)
    # vats before the cloth, each with another color
    for i, c in enumerate(("indigo", "vermilion", "teal", "yellow")) if not far() else ():
        x = x0 + 2.2 + i * 2.3
        m.cyl((x, -.6, 0), (x, -.6, .85), .82, "wood", c, seg=12, r1=.88)
        m.cyl((x, -.6, .3), (x, -.6, .4), .9, "straw", seg=12)
    # the house of the dyer, with a long curtain
    w, d, high, cx = 9.6, 9.0, 5.4, half - 5.2
    front, left, right = [(o + Vector((cx, 1.2, 0)), n) for o, n in walls(w, d)]
    cy = 1.2 + d / 2
    m.box((cx, cy, high / 2), (w, d, high), "wall_cream")
    for wall, span in ((front, w), (left, d), (right, d)):
        s.slab(wall, 0, 1.35, span + .06, 2.4, .06, "wood_dark")
        for i in range(0 if far() else round(span / 1.2) + 1):
            s.slab(wall, (i / round(span / 1.2) - .5) * span, 1.35, .08, 2.4, .04, "wood", .06)
    gable(s, w, d, high, 2.5, "roof_gray", .65, x=cx, y=cy)
    gable_end(s, w, d, high, 2.5, "wall_cream", x=cx, y=cy)
    s.slab(front, 0, 4.55, 6.4, 1.1, .05, "glass")
    for i in range(0 if far() else 11):
        s.slab(front, (i / 10 - .5) * 6.4, 4.55, .1, 1.2, .07, "wood_dark", .04)
    pent(s, front, 0, 3.45, w + .2, 1.3, "roof_gray", .4)
    if far():
        s.slab(front, 0, 1.95, 5, 1.7, .05, "indigo", .3)
    else:
        s.slab(front, 0, 1.45, 5.0, 2.5, .05, "glass", .1)
        for i, ch in enumerate("藍染紺屋"):
            u = (i - 1.5) * 1.24
            s.slab(front, u, 1.95, 1.16, 1.7, .03, "indigo", .3)
            s.text(front, ch, u, 2.0, .95, 1.0, "white", .345)
        for side in (left, right):
            s.slab(side, 0, 4.3, 1.8, 1.0, .05, "wood_dark")
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
