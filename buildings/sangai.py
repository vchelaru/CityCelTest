"""sangai: a narrow wooden house of three floors, each with a balcony and paper windows. As in Ginzan Onsen, Yamagata."""
import bigcity
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "stone")
    high = 8.4
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    # plaster between posts on the sides, and a barred window, for where it stands at a corner
    for side in (left, right):
        s.slab(side, 0, 1.0, depth, 1.6, .06, "wood")
        for a in (-depth / 2 + .1, -depth / 6, depth / 6, depth / 2 - .1):
            s.slab(side, a, high / 2, .16, high, .08, "wood_dark")
        s.slab(side, 0, high - 1.0, 1.5, .9, .05, "glassdark")                 # a paper screen behind the bars: the room shines through at night
        for i in range(0 if far else 5):
            s.slab(side, (i - 2) * .3, high - 1.0, .08, .9, .05, "wall_cream", .05)
    for side in (left, right):
        s.slab(side, 0, 5.4, depth, .2, .09, "wood_dark")
        s.slab(side, 0, 3.0, depth, .2, .09, "wood_dark")
    gable(s, width, depth, high, 1.8, "roof_gray", .8)
    gable_end(s, width, depth, high, 1.8, "wall_cream")
    for z in (4.35, 7.0):
        s.slab(front, 0, z, width - .5, 1.6, .05, "yellow")
        for i in range(5 if far else 11):
            s.slab(front, (i / (4 if far else 10) - .5) * (width - .5), z, .08, 1.6, .06, "wood_dark", .04)
        s.slab(front, 0, z, width - .5, .08, .06, "wood_dark", .04)
        # the balcony
        m.box((0, -.4, z - 1.0), (width, .85, .14), "wood_dark")
        m.box((0, -.78, z - .2), (width, .09, .1), "vermilion")
        for i in range(4 if far else 8):
            m.box(((i / (3 if far else 7) - .5) * (width - .1), -.78, z - .58), (.08, .08, .75), "vermilion")
    pent(s, front, 0, 5.75, width + .1, .8, "roof_gray", .25)
    s.slab(front, 0, 1.4, width - .5, 2.3, .05, "wood_dark")
    s.slab(front, width * .16, 1.3, width * .5, 2.0, .05, "glass", .05)
    for i in range(5):
        s.slab(front, width * .16 + (i - 2) * width * .12, 1.3, .08, 2.0, .06, "wood", .08)
    s.slab(front, -width * .28, 1.3, 1.2, 1.9, .06, "wood", .05)
    for i in range(3):
        s.slab(front, width * .16 + (i - 1) * .8, 2.35, .74, .6, .03, "vermilion", .3)
    # a paper lantern under the eave
    s.slab(front, -width / 2 + .3, 2.35, .4, .56, .4, "yellow", .55)
    for z in (2.04, 2.66):
        s.slab(front, -width / 2 + .3, z, .3, .07, .3, "black", .6)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
