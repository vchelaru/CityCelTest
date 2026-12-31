"""tsumairi: a narrow house with its gable toward the street, beams in white plaster. As in Izumozaki, Niigata."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "stone")
    high, rise, over = 4.7, 3.0, .55
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    W = width / 2
    m.prism([(-W, high), (W, high), (0, high + rise)], .02, depth - .02, "wall_cream")
    # the roof falls to both sides, with rows of tiles down the slope
    slope = rise / W
    for k in (-1, 1):
        e = (k * (W + over), high - over * slope)
        ring = [e, (0, high + rise), (0, high + rise + .3), (e[0], e[1] + .3)]
        m.prism(ring if k < 0 else ring[::-1], -.7, depth + .5, "roof_gray")
        for i in range(0 if far else 12):
            y = -.6 + (depth + .95) * i / 11
            up = [(x, z + .3) for x, z in (e, (0, high + rise))]
            ring = up + [(x, z + .1) for x, z in up[::-1]]
            m.prism(ring if k < 0 else ring[::-1], y, y + .16, "roof_gray")
    m.box((0, depth / 2 - .1, high + rise + .42), (.45, depth + 1.3, .3), "roof_gray")
    # plaster between posts on the sides, and a barred window, for where it stands at a corner
    for side in (left, right):
        s.slab(side, 0, 1.0, depth, 1.6, .06, "wood")
        for a in (-depth / 2 + .1, -depth / 6, depth / 6, depth / 2 - .1):
            s.slab(side, a, high / 2, .16, high, .08, "wood_dark")
        s.slab(side, 0, high - 1.0, 1.5, .9, .05, "wood_dark")
        for i in range(0 if far else 5):
            s.slab(side, (i - 2) * .3, high - 1.0, .08, .9, .05, "wall_cream", .05)
    # beams across the gable, and a window under the point
    for z, l in ((high - .1, width), (high + 1.15, width * .6)):
        s.slab(front, 0, z, l, .2, .09, "wood_dark")
    for a, z, h in ((0, high + 1.9, 1.5), (-width / 2 + .1, high / 2, high), (width / 2 - .1, high / 2, high), (-width * .2, high + .5, 1.2), (width * .2, high + .5, 1.2)):
        s.slab(front, a, z, .17, h, .08, "wood_dark")
    s.slab(front, 0, 3.95, 2.6, 1.0, .05, "glass")
    for i in range(3 if far else 9):
        s.slab(front, (i / (2 if far else 8) - .5) * 2.6, 3.95, .08, 1.05, .07, "wood_dark", .04)
    pent(s, front, 0, 3.05, width + .2, 1.1, "roof_gray", .4)
    s.slab(front, width * .2, 1.35, width * .46, 2.1, .05, "glass")
    for i in range(5):
        s.slab(front, width * .2 + (i - 2) * width * .11, 1.35, .08, 2.1, .06, "wood", .04)
    s.slab(front, -width * .26, 1.35, width * .38, 2.2, .08, "wood_dark")
    m.box((-width * .26, -.4, .3), (1.3, .4, .6), "wood")
    m.ball((-width * .26, -.4, .85), .42, "leaf", .9, 4 if far else 6, 6 if far else 10)
    # a paper lantern under the eave
    s.slab(front, width / 2 - .3, 2.35, .4, .56, .4, "yellow", .55)
    for z in (2.04, 2.66):
        s.slab(front, width / 2 - .3, z, .3, .07, .3, "black", .6)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
