"""freightyard: the office of a freight station of the 1990s, two floors with a flat roof and outside stairs. Its yard, containers and tracks are in freightyard.txt and CityGen."""
from mathutils import Vector

from japan import Site, far, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    high = 6.6
    front, left, right = walls(width, depth)
    back = (Vector((0, depth, 0)), Vector((0, 1, 0)))
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    m.box((0, depth / 2, high + .2), (width + .5, depth + .5, .4), "concrete")
    m.box((0, depth / 2, .2), (width + .1, depth + .1, .4), "concrete")
    for wall, wide in ((front, width), (back, width), (left, depth), (right, depth)):
        s.slab(wall, 0, 3.35, wide, .3, .06, "teal")
    # windows in bands, those to the yard larger, so that one sees the trains from there
    for k in range(4):
        u = (k - 1.5) * (width - 1.2) / 4
        s.window(front, u, 4.85, (width - 1.2) / 4 - .5, 1.25, "white", 2)
        s.window(back, u, 4.85, (width - 1.2) / 4 - .3, 1.5, "white", 2)
        if k != 1:
            s.window(front, u, 1.85, (width - 1.2) / 4 - .5, 1.25, "white", 2)
        if k != 2:
            s.window(back, u, 1.75, (width - 1.2) / 4 - .5, 1.25, "white", 2)
    for wall in (left, right):
        s.window(wall, 0, 4.85, depth - 3.5, 1.25, "white", 3)
    # the door for the drivers, with a small roof, and the one to the yard
    door = -.5 * (width - 1.2) / 4
    s.slab(front, door, 1.25, 1.7, 2.1, .06, "chrome")
    s.slab(front, door, 1.25, 1.5, 1.95, .03, "glassdark", .06)
    m.box((door, -.6, 2.6), (2.4, 1.2, .14), "concrete")
    s.slab(back, door, 1.25, 1.0, 2.0, .05, "gray")
    if not far():
        s.sign(front, "受付", door + 1.75, 2.45, .9, .36, "white", "ink", .06)
        # what belongs on such a roof
        m.box((-width * .3, depth * .6, high + .9), (1.6, 1.2, 1.0), "gray")
        m.box((-width * .3 + 2, depth * .6, high + .8), (1.3, 1.1, .8), "wall_gray")
        m.cyl((width * .36, depth * .3, high + .4), (width * .36, depth * .3, high + 5.4), .05, "chrome", seg=6)
        for k in range(3):
            m.box((width * .36, depth * .3, high + 4 + k * .5), (.9 - k * .2, .04, .04), "chrome")
    # the board on the edge of the roof
    m.box((0, -.1, high + 1.05), (6.6, .14, 1.3), "teal")
    for x in (-2.6, 2.6):
        m.box((x, .1, high + .7), (.1, .1, .9), "gray")
    s.done()
    return {}
