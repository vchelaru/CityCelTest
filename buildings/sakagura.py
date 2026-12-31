"""sakagura: a sake brewery with a long front, plaster over boards, a ball of cedar twigs over the door and a chimney of bricks. As in Saijo, Hiroshima."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    high = 5.6
    m.box((0, depth / 2, .2), (width + .1, depth + .1, .4), "stone")
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    for wall, span in ((front, width), (left, depth), (right, depth)):
        s.slab(wall, 0, 1.35, span + .1, 2.3, .07, "wood_dark")
        if not far:
            for i in range(round(span / .8) + 1):
                s.slab(wall, (i / round(span / .8) - .5) * span, 1.35, .07, 2.3, .04, "wood", .07)
        s.slab(wall, 0, high - .3, span + .3, .3, .16, "wall_cream")
    gable(s, width, depth, high, 2.7, "roof_gray", .7)
    gable_end(s, width, depth, high, 2.7, "wall_cream")
    # a small raised roof on the ridge, where the steam of the rice leaves
    m.box((-width * .15, depth / 2, high + 3.0), (4.2, 1.7, 1.0), "wood_dark")
    gable(s, 4.2, 1.7, high + 3.5, .7, "roof_gray", .35, x=-width * .15, y=depth / 2)
    gable_end(s, 4.2, 1.7, high + 3.5, .7, "wood_dark", x=-width * .15, y=depth / 2)
    pent(s, front, 0, 3.4, width + .3, 1.3, "roof_gray", .45)
    # small barred windows under the eave
    for i in range(5):
        u = (i - 2) * width * .19
        s.slab(front, u, 4.45, 1.3, .85, .04, "wood_dark")
        if not far:
            for k in range(6):
                s.slab(front, u + (k - 2.5) * .22, 4.45, .09, .85, .05, "wall_cream", .04)
    for side in (left, right):
        s.slab(side, 0, 2.65, depth, .2, .2, "stone")
        for u in (-depth * .28, 0, depth * .28):
            s.slab(side, u, 4.1, 1.2, .9, .05, "wood_dark")
            s.slab(side, u, 4.72, 1.6, .12, .4, "roof_gray")
    # the wide door with its curtain, the cedar ball in front of it, barrels beside it
    s.slab(front, 1.2, 1.4, 3.0, 2.3, .05, "ink", .1)
    for i in range(4):
        s.slab(front, 1.2 + (i - 1.5) * .74, 2.2, .69, .8, .03, "indigo", .2)
    m.cyl((1.2, -1.45, 3.0), (1.2, -1.45, 2.85), .02, "black", seg=4)
    m.ball((1.2, -1.45, 2.42), .45, "trunk", 1, 5 if far else 9, 7 if far else 14)
    for x, z in ((-3.6, 0), (-2.7, 0), (-1.8, 0), (-3.15, .78), (-2.25, .78)):
        m.cyl((x, -.5, z), (x, -.5, z + .76), .43, "stone", seg=6 if far else 12)
        m.cyl((x, -.5, z + .3), (x, -.5, z + .42), .45, "vermilion", seg=6 if far else 12)
    # the chimney: bricks with iron bands
    cx, cy = width * .35, depth * .78
    m.cyl((cx, cy, 0), (cx, cy, 14.6), .85, "wall_brick", seg=6 if far else 12, r1=.62)
    for z in (9, 11, 13):
        m.cyl((cx, cy, z), (cx, cy, z + .18), .8 - (z - 9) * .025, "gray", seg=6 if far else 12)
    m.cyl((cx, cy, 14.5), (cx, cy, 14.9), .78, "wall_brick", "ink", seg=6 if far else 12)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
