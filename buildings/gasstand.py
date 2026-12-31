"""gasstand: a filling station by the road into a town, as they were built around 1980: a flat white canopy with a band of color, and an office with a workshop behind it."""
from mathutils import Vector

from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    high = 4.2
    m.box((0, depth / 2, high / 2), (width, depth, high), "white")
    m.box((0, depth / 2, high + .1), (width + .5, depth + .5, .5), "white")
    s.slab(front, 0, high + .1, width + .56, .26, .28, "vermilion")
    # the office on the left, all of glass, and two bays with a shutter
    s.slab(front, -5.9, 1.65, 8.4, 2.7, .05, "chrome")
    for u in (-9, -7.1, -2.8):
        s.slab(front, u, 1.65, 1.7, 2.5, .03, "glass", .05)
    s.door(front, -5, 2.0, 2.4)
    s.slab(front, 1.6, 1.9, 4.2, 3.4, .08, "gray")
    for i in range(6):
        s.slab(front, 1.6, .5 + i * .56, 4.2, .05, .03, "white", .08)
    s.slab(front, 7.2, 1.9, 4.6, 3.4, .06, "ink")             # the open one, with a tire rack inside
    for i in range(4):
        m.cyl((5.6 + i * .95, -.06, .5), (5.6 + i * .95, -.3, .5), .42, "tire", seg=14)
    s.sign(front, "タイヤ", 7.2, 3.95, 3.2, .7, "yellow", "red", .1, .06)
    s.sign(front, "洗車", 1.6, 3.95, 2.2, .7, "blue", "white", .1, .06)
    for wall in (left, right):
        s.window(wall, 0, 2.4, 1.8, 1.0)

    # the canopy over two rows of pumps
    m.box((-2.5, -6, 5.35), (17, 9.5, .9), "white")
    around = [((-2.5, -10.75), (0, -1), 17), ((-2.5, -1.25), (0, 1), 17), ((-11, -6), (-1, 0), 9.5), ((6, -6), (1, 0), 9.5)]
    for (x, y), (nx, ny), span in around:
        wall = (Vector((x, y, 0)), Vector((nx, ny, 0)))
        s.slab(wall, 0, 5.22, span + .1, .36, .06, "vermilion")
    for x, y in ((-2.5, -10.75),):
        s.text((Vector((x, y, 0)), Vector((0, -1, 0))), "桜石油", -5.4, 5.6, 3.6, .5, "red", .02)
    for x in (-6, 1):
        m.box((x, -6, .1), (3.8, 1.2, .2), "concrete")
        m.box((x, -6, 2.6), (.45, .45, 4.7), "white")
        for a in (-1.1, 1.1):
            m.box((x + a, -6, .95), (.75, .6, 1.5), "vermilion" if a < 0 else "blue")
            for k in (-1, 1):
                wall = (Vector((x + a, -6 + k * .3, 0)), Vector((0, k, 0)))
                s.slab(wall, 0, 1.35, .6, .45, .03, "white")
                s.slab(wall, 0, .8, .2, .4, .05, "black")

    # the sign on its pole, to be read from both ways of the road
    m.cyl((-13.3, -11.4, 0), (-13.3, -11.4, 6.2), .16, "gray", seg=10)
    m.box((-13.3, -11.4, 7.5), (.4, 2.9, 2.9), "white")
    m.box((-13.3, -11.4, 5.4), (.3, 2.3, .9), "yellow")
    for k in (-1, 1):
        wall = (Vector((-13.3 + k * .2, -11.4, 0)), Vector((k, 0, 0)))
        s.slab(wall, 0, 7.5, 2.6, 2.6, .03, "vermilion")
        s.text(wall, "桜", 0, 7.5, 2.3, 2.3, "white", .045)
        s.text((Vector((-13.3 + k * .15, -11.4, 0)), Vector((k, 0, 0))), "給油所", 0, 5.4, 2.1, .7, "red", .012)
    s.done()
