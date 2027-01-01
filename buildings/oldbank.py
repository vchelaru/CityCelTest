"""oldbank: three floors of stone with columns and a clock, left from the 1930s between the towers, as in Nihonbashi. Trees grow on its roof."""
from bigcity import garden
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    high = 12.5
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, high / 2), (width, depth, high), "stone")
    m.box((0, depth / 2, .5), (width + .5, depth + .5, 1.0), "concrete")
    m.box((0, depth / 2, high - 1.6), (width + .7, depth + .7, .6), "stone")
    m.box((0, depth / 2, high + .4), (width + .4, depth + .4, .8), "stone")
    for wall, span, n in ((front, width, 6), (left, depth, 4), (right, depth, 4)):
        for i in range(n):
            u = (i - (n - 1) / 2) * span / n
            if wall is not front or abs(u) > 2:
                s.slab(wall, u, 3.6, 1.3, 3.0, .06, "glassdark")
            s.slab(wall, u, 7.9, 1.3, 2.4, .06, "glassdark")
        for i in range(n + 1):
            s.slab(wall, (i / n - .5) * (span - .8), 5.8, .8, 9.6, .4, "stone")
    s.door(front, 0, 2.4, 3.2, "wood_dark")
    s.slab(front, 0, 5.6, 5.0, 1.0, .16, "indigo", .3)      # the board for its name, which the game writes: see oldbank.txt
    m.cyl((0, .2, high + 2.0), (0, -.5, high + 2.0), 1.7, "stone", seg=20)
    m.cyl((0, -.5, high + 2.0), (0, -.56, high + 2.0), 1.4, "white", seg=20)
    s.slab(front, 0, high + 2.5, .18, 1.0, .06, "ink", .58)
    s.slab(front, .35, high + 2.0, .7, .18, .06, "ink", .58)
    garden(s, 0, depth * .6, high + .6, width - 4, 6, 21, 1.6)
    s.done()
    return {"stone": 1}
