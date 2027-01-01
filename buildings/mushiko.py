"""mushiko: a merchant's house with a low upper floor in thick plaster, cut by narrow slits, over dark lattices from wall to wall. As in Imai-cho, Nara."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "stone")
    high = 4.6
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    # plaster between posts on the sides, and a barred window, for where it stands at a corner
    for side in (left, right):
        s.slab(side, 0, 1.0, depth, 1.6, .06, "wood")
        for a in (-depth / 2 + .1, -depth / 6, depth / 6, depth / 2 - .1):
            s.slab(side, a, high / 2, .16, high, .08, "wood_dark")
        s.slab(side, 0, high - 1.0, 1.5, .9, .05, "glassdark")                 # a paper screen behind the bars: the room shines through at night
        for i in range(0 if far else 5):
            s.slab(side, (i - 2) * .3, high - 1.0, .08, .9, .05, "wall_cream", .05)
    gable(s, width, depth, high, 2.6, "roof_gray", .7)
    gable_end(s, width, depth, high, 2.6, "wall_cream")
    # two groups of slits with round ends upstairs
    for u in (-width * .25, width * .25):
        s.slab(front, u, 3.85, 1.9, .72, .03, "ink")
        for i in range(3 if far else 7):
            s.slab(front, u + (i / (2 if far else 6) - .5) * 1.8, 3.85, .15, .76, .07, "wall_cream", .02)
    # walls that stand out beside the upper floor, against fire from the neighbor
    for a in (-1, 1):
        m.box((a * (width / 2 - .1), -.35, 3.9), (.2, .75, 1.4), "wall_cream")
        m.box((a * (width / 2 - .1), -.35, 4.66), (.42, .95, .14), "roof_gray")
    pent(s, front, 0, 3.15, width + .1, 1.2, "roof_gray", .4)
    # the lattice, with a low door in it
    s.slab(front, 0, 1.45, width - .3, 2.4, .05, "glassdark")             # paper screens behind it: the room shines through at night, and a quest can light it
    for i in range(9 if far else 27):
        u = (i / (8 if far else 26) - .5) * (width - .4)
        s.slab(front, u, 1.45, .09, 2.4, .08, "wood", .05)
    s.slab(front, width * .3, 1.25, 1.3, 2.0, .1, "wood_dark", .08)
    s.slab(front, 0, .4, width - .3, .3, .16, "stone")
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
