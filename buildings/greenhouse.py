"""greenhouse: two tunnels of pale film over steel hoops, as beside the vegetable fields of Fukaya, Saitama."""
import math

from mathutils import Vector

from japan import Site, far

HALF, HIGH, WALL = 3.0, 1.5, 1.25                    # half the width, the arch above the straight sides, and the height of these


def arch(more, n):
    """The outline of a tunnel from its right foot over the top to its left one, as (x, z)."""
    r = HALF + more
    return [(r, 0)] + [(r * math.cos(math.pi * i / n), WALL + (HIGH + more) * math.sin(math.pi * i / n)) for i in range(n + 1)] + [(-r, 0)]


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    n = 6 if far() else 10
    for x in (-3.7, 3.7):
        m.prism([(x + a, z) for a, z in arch(0, n)], 0, depth, "wall_mint")
        # the film is rolled up along the sides, and the plants show under it
        for k in (-1, 1):
            out = x + k * (HALF + .02)
            m.box((out, depth / 2, .55), (.05, depth - 1.2, .8), "leaf")
            m.cyl((out + k * .05, .5, 1.05), (out + k * .05, depth - .5, 1.05), .09, "white", seg=4 if far() else 6)
        # the hoops, and the stripe that the sun paints along the film
        line = arch(.05, n)
        for i in range(0 if far() else 9):
            y = .1 + i * (depth - .2) / 8
            for (a, b), (c, d) in zip(line, line[1:]):
                m.face([Vector(p) for p in ((x + a, y - .06, b), (x + a, y + .06, b), (x + c, y + .06, d), (x + c, y - .06, d))], "chrome")
        shine = arch(.03, n)
        for (a, b), (c, d) in zip(shine[n // 2 + 2:n // 2 + 3], shine[n // 2 + 3:]):
            m.face([Vector(p) for p in ((x + a, .4, b), (x + a, depth - .4, b), (x + c, depth - .4, d), (x + c, .4, d))], "white")
        # the end toward the road: a frame, and a door that slides
        front = (Vector((x, 0, 0)), Vector((0, -1, 0)))
        s.slab(front, 0, WALL, 2 * HALF, .1, .05, "chrome")
        for u in (-1.5, 1.5):
            s.slab(front, u, 1.2, .1, 2.4, .05, "chrome")
        s.slab(front, 0, 1.05, 1.9, 2.1, .07, "white")
        s.slab(front, 0, 1.05, 1.5, 1.7, .03, "wall_mint", .07)
    if not far():                                     # the harvest waits between the doors
        for i, (x, z, mat) in enumerate(((-.3, .2, "crate"), (.35, .2, "crate"), (0, .6, "orange"))):
            m.box((x, -.6, z), (.6, .45, .38), mat)
    s.done()
