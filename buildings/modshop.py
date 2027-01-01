"""modshop: a garage that fits parts to cars, as they stand on the roads out of Japanese towns since the 1980s: a flat steel box with two bays and a sign as wide as the house. Its ram bar on the roof says what it sells."""
from mathutils import Vector

import bars
import bigcity
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    high = 5.6
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    m.box((0, depth / 2, .45), (width + .1, depth + .1, .9), "indigo")
    m.box((0, depth / 2, high + .1), (width + .3, depth + .3, .3), "indigo")
    # the sign: the whole width, with a row of squares below it
    s.slab(front, 0, 4.72, width - .3, 1.35, .22, "indigo")
    s.text((Vector((0, -.22, 0)), Vector((0, -1, 0))), "カスタム", -.9, 4.72, 6.6, 1.05, "yellow", .02)
    if not far:
        for i in range(26):
            s.slab(front, -5.2 + i * .416, 3.86 + (i % 2) * .18, .416, .18, .07, "white")
            s.slab(front, -5.2 + i * .416, 4.04 - (i % 2) * .18, .416, .18, .07, "black")
    # two bays: one open with a lift in it, one shut
    s.slab(front, -2.9, 1.85, 4.5, 3.5, .06, "ink")
    s.slab(front, 2.1, 1.85, 4.2, 3.5, .08, "vermilion")
    for i in range(1 if far else 6):
        s.slab(front, 2.1, .55 + i * .55, 4.2, .05, .03, "white", .08)
    s.door(front, 4.75, .95, 2.1)
    if not far:
        for x in (-4.7, -1.1):                                # the lift's posts
            m.box((x, -.16, 1.6), (.22, .2, 3.1), "yellow")
        for i in range(3):                                    # tires
            m.cyl((.35, -.5, .02 + i * .24), (.35, -.5, .24 + i * .24), .36, "tire", seg=14)
        for i in range(2):                                    # and bars to choose from, against the shut bay
            x = 1.55 + i * 1.5
            ring = bars.rounded([Vector((x - .58, -.34, .10)), Vector((x - .58, -.14, .74)), Vector((x + .58, -.14, .74)), Vector((x + .58, -.34, .10))], .16, True)
            bars.pipe(m, ring, .05, ("chrome", "yellow")[i], True)
            for k in (-.2, .2):
                bars.pipe(m, [Vector((x + k, -.34, .10)), Vector((x + k, -.14, .74))], .05, ("chrome", "yellow")[i])
        for wall in (left, right):
            for u in (-3, 0, 3):
                s.window(wall, u, 3.5, 1.7, 1.1)
        s.ac(right, 1.5, 1.2)
    # the bar on the roof, as large as a car
    at = lambda x, z: Vector((x, .55, high + z))
    bars.pipe(m, bars.rounded([at(-2.9, .55), at(-2.9, 1.95), at(2.9, 1.95), at(2.9, .55)], .5, True), .17, "chrome", True)
    bars.pipe(m, bars.rounded([at(-1.05, .2), at(-.95, 2.6), at(.95, 2.6), at(1.05, .2)], .4), .19, "chrome")
    for x in (-1.0, 1.0):
        m.box((x, .40, high + 1.25), (.48, .30, .75), "vermilion")
    for x in (-2.2, 2.2):
        m.box((x, .55, high + .35), (.2, .2, .5), "gray")
    s.done()
