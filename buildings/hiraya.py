"""hiraya: a shop of one floor with a deep roof, an open front and wares outside. As along the old Tokaido in Seki, Mie."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "stone")
    high = 3.1
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    # plaster between posts on the sides, and a barred window, for where it stands at a corner
    for side in (left, right):
        s.slab(side, 0, 1.0, depth, 1.6, .06, "wood")
        for a in (-depth / 2 + .1, -depth / 6, depth / 6, depth / 2 - .1):
            s.slab(side, a, high / 2, .16, high, .08, "wood_dark")
        s.slab(side, 0, high - 1.0, 1.5, .9, .05, "glassdark")                 # a paper screen behind the bars: the room shines through at night
        for i in range(0 if far else 5):
            s.slab(side, (i - 2) * .3, high - 1.0, .08, .9, .05, "wall_cream", .05)
    gable(s, width, depth, high, 2.5, "roof_gray", .6)
    gable_end(s, width, depth, high, 2.5, "wall_cream")
    # open from post to post: dark inside, shelves, and a long blind in the color of rust
    s.slab(front, 0, 1.35, width - .5, 2.4, .04, "ink")
    for a in (-width / 2 + .2, -width / 6, width / 6, width / 2 - .2):
        s.slab(front, a, 1.45, .2, 2.7, .14, "wood_dark")
    s.slab(front, -width / 3, .9, width / 3 - .3, 1.3, .1, "wood", .05)
    for i in range(3 if far else 6):
        s.slab(front, -width / 3 + (i / (2 if far else 5) - .5) * 1.5, 1.15, .22, .3, .2, "yellow" if i % 2 else "vermilion", .15)
    s.slab(front, width / 3, 1.3, width / 3 - .3, 2.2, .06, "glass", .05)
    s.slab(front, 0, 2.55, width - .4, .5, .05, "wall_brick", .3)
    # wares in front
    for x, h in ((-2.3, .6), (-1.45, .45), (2.1, .7)):
        m.box((x, -.45, h / 2), (.7, .5, h), "wood")
        m.box((x, -.45, h + .06), (.6, .4, .14), "leaf")
    # a paper lantern under the eave
    s.slab(front, -width / 6, 2.35, .4, .56, .4, "yellow", .55)
    for z in (2.04, 2.66):
        s.slab(front, -width / 6, z, .3, .07, .3, "black", .6)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
