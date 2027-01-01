"""mainstation: the station of a large town: a high glass hall with a clock over the doors, between two lower wings with shops and offices."""
from mathutils import Vector

import bigcity
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    hall, wing, middle = 21.0, 14.0, 11.0
    side = (width - middle) / 2
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, hall / 2), (middle, depth, hall), "stone")
    m.box((0, depth / 2, hall + .35), (middle + .6, depth + .6, .7), "concrete")
    back = (front[0] + Vector((0, .6, 0)), front[1])                            # the front of the wings stands a little behind that of the hall
    for k in (-1, 1):
        u = k * (middle + side) / 2
        m.box((u, depth / 2 + .3, wing / 2), (side, depth - .6, wing), "wall_cream")
        m.box((u, depth / 2 + .3, wing + .25), (side + .2, depth - .4, .5), "stone")
        s.slab(back, u, 2.0, side - .9, 3.0, .06, "glass")                  # shops
        for i in range(0 if bigcity.FAR else 3):
            s.awning(back, u + (i - 1) * (side - .6) / 3, 4.0, side / 3 - .5, 1.1, ("vermilion", "white"))
        for z in (6.2, 9.0, 11.8):                                              # offices, a band of windows on every floor
            s.slab(back, u, z, side - 1.0, 1.5, .06, "glassdark")
            for i in range(0 if bigcity.FAR else 5):
                s.slab(back, u + (i - 2) * (side - 1) / 4, z, .22, 1.7, .14, "wall_cream")
    for wall in (left, right):
        for z in (6.2, 9.0, 11.8):
            s.slab(wall, 0, z, depth - 2, 1.5, .06, "glassdark")
    # the hall: glass from above the doors to the roof
    s.slab(front, 0, 10.6, middle - 1.6, 9.0, .08, "towerglass")
    for i in range(0 if bigcity.FAR else 6):
        s.slab(front, (i - 2.5) * (middle - 1.6) / 5, 10.6, .2, 9.0, .2, "stone")
    for z in () if bigcity.FAR else (8.4, 10.6, 12.8):
        s.slab(front, 0, z, middle - 1.6, .16, .16, "stone")
    s.slab(front, 0, 1.8, 7.6, 3.3, .06, "arch")                                # the way to the trains
    for i in range(0 if bigcity.FAR else 5):
        s.slab(front, (i - 2) * 1.5, .75, .3, 1.0, .5, "chrome", .05)
        s.slab(front, (i - 2) * 1.5, 1.2, .24, .12, .03, "green", .56)
    s.sign(front, "きっぷ", -2.4, 2.95, 1.8, .5, "blue", "white", .06, .1)
    s.sign(front, "のりば", 2.4, 2.95, 1.8, .5, "green", "white", .06, .1)
    m.box((0, -1.2, 4.3), (middle - .6, 2.6, .35), "concrete")                  # a roof over the doors
    for x in (-4.6, 4.6):
        m.cyl((x, -2.1, 0), (x, -2.1, 4.2), .16, "chrome", seg=5 if bigcity.FAR else 10)
    s.sign(front, "渡瀬駅", 0, 5.35, 7.0, 1.5, "teal", "white", .2, .3, rim="white")
    # the clock, high enough to be read from the avenue
    m.cyl((0, .1, 17.6), (0, -.35, 17.6), 1.75, "wood_dark", seg=12 if bigcity.FAR else 28)
    m.cyl((0, .1, 17.6), (0, -.42, 17.6), 1.5, "white", seg=12 if bigcity.FAR else 28)
    s.slab(front, 0, 18.1, .18, 1.1, .05, "ink", .43)
    s.slab(front, .35, 17.6, .8, .18, .05, "ink", .43)
    if not bigcity.FAR:
        bigcity.tank(s, 8.4, depth * .6, wing + .5, .8)
    s.done()
    return {}
