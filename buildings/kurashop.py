"""kurashop: a shop built like a storehouse, against fire: thick plaster, heavy shutters, a high box of tiles on the ridge. As on Kurazukuri street in Kawagoe, Saitama."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    high = 6.1
    m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "stone")
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    # plaster steps under the eaves
    for z, out in ((high - .2, .34), (high - .55, .18)):
        m.box((0, depth / 2, z), (width + 2 * out, depth + 2 * out, .34), "wall_cream")
    gable(s, width, depth, high, 2.5, "roof_gray", .75)
    gable_end(s, width, depth, high, 2.5, "wall_cream")
    m.box((0, depth / 2, high + 2.95), (width + .9, .62, .75), "roof_gray")
    m.box((0, depth / 2, high + 3.38), (width + 1.1, .85, .14), "roof_gray")
    for a in (-1, 1):
        m.box((a * (width / 2 + .5), depth / 2, high + 3.1), (.2, .95, 1.25), "roof_gray")
    # upstairs two deep windows between shutters like the doors of a safe
    for u in (-width * .23, width * .23):
        s.slab(front, u, 4.75, 1.25, 1.35, .05, "wood_dark")
        if not far:
            for i in range(5):
                s.slab(front, u + (i - 2) * .24, 4.75, .08, 1.35, .05, "wood", .05)
        for a in (-1, 1):
            s.slab(front, u + a * .98, 4.75, .62, 1.6, .30, "wall_cream")
            s.slab(front, u + a * .98, 4.75, .44, 1.35, .05, "gray", .30)
    # the sides show at corners: boards below, two windows with shutters above
    for side in (left, right):
        s.slab(side, 0, 1.4, depth - .2, 2.4, .07, "wood")
        for i in range(0 if far else 9):
            s.slab(side, (i / 8 - .5) * (depth - .4), 1.4, .1, 2.4, .05, "wood_dark", .07)
        s.slab(side, 0, 2.75, depth, .2, .16, "stone")
        for u in (-depth * .24, depth * .24):
            s.slab(side, u, 4.4, 1.0, 1.1, .05, "wood")
            for a in (-1, 1):
                s.slab(side, u + a * .78, 4.4, .5, 1.3, .2, "gray")
            s.slab(side, u, 5.15, 2.3, .14, .5, "roof_gray")
    pent(s, front, 0, 3.55, width + .6, 1.35, "roof_gray", .5)
    # the open shop: wooden posts, sliding doors and a long curtain without words
    s.slab(front, 0, 1.55, width - .7, 2.6, .05, "wood_dark")
    s.slab(front, width * .13, 1.3, width * .46, 2.0, .05, "glass", .05)
    for i in range(3 if far else 9):
        s.slab(front, width * .13 + ((i / (2 if far else 8)) - .5) * width * .46, 1.3, .08, 2.05, .06, "wood", .08)
    s.slab(front, -width * .29, 1.3, width * .26, 2.0, .06, "wood", .05)
    if not far:
        for i in range(9):
            s.slab(front, -width * .29 + (i - 4) * width * .029, 1.35, .09, 1.9, .08, "wood_dark", .11)
    for i in range(5):
        s.slab(front, width * .13 + (i - 2) * .8, 2.3, .74, .62, .03, "indigo", .3)
    m.box((-width * .29, -.5, .38), (1.7, .45, .1), "wood")
    m.box((-width * .29, -.5, .18), (1.4, .3, .34), "wood_dark")
    # a paper lantern under the eave
    s.slab(front, -width * .08, 2.35, .4, .56, .4, "yellow", .55)
    for z in (2.04, 2.66):
        s.slab(front, -width * .08, z, .3, .07, .3, "black", .6)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
