"""carpark: a monthly parking lot with a keeper's hut, as beside the stations of Saitama around 1980."""
import bigcity
from mathutils import Vector

from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, 1.25), (width, depth, 2.5), "wall_mint")
    m.box((0, depth / 2, 2.6), (width + .7, depth + .7, .2), "vermilion")
    for wall in (front, left, right):
        s.window(wall, 0, 1.55, 1.7, 1.0)
    # the sign, to be read from both ways of the road
    m.cyl((-12.1, -1, 0), (-12.1, -1, 4), .1, "gray", seg=8)
    m.box((-12.1, -1, 4.6), (.24, 2.0, 2.0), "blue")
    m.box((-12.1, -1, 3.2), (.2, 2.0, .6), "white")
    for k in (-1, 1):
        s.text((Vector((-12.1 + k * .13, -1, 0)), Vector((k, 0, 0))), "P", 0, 4.6, 1.5, 1.6, "white", .012)
        s.text((Vector((-12.1 + k * .11, -1, 0)), Vector((k, 0, 0))), "月極", 0, 3.2, 1.2, .5, "ink", .012)
    if not far:
        # lines between the places, and a stop at the back of each
        for i in range(9):
            m.box((-12 + i * 2.8, 10.2, .02), (.12, 4.8, .03), "white")
        for i in range(8):
            m.box((-10.6 + i * 2.8, 12.7, .1), (1.7, .2, .2), "concrete")
    s.done()
