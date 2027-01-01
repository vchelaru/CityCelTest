"""clinic: the small practice of a town's doctor, white, of two floors, with a sign over the door that is lit at night and one on a post at the street."""
from mathutils import Vector

import bigcity
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    high = 6
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    m.box((0, depth / 2, high + .12), (width + .3, depth + .3, .25), "gray")
    s.sign(front, "春野医院", 0, 3.35, 7.6, 1.1, "lamplight", "green", .1)                # Haruno Clinic
    s.slab(front, -1.5, 1.15, 2.6, 2.3, .05, "lamplight")
    m.box((-1.5, -.8, 2.6), (3.4, 1.7, .2), "gray")
    for u in (-3.6, 0, 3.6):
        s.window(front, u, 4.9, 1.8, 1.1)
    s.window(front, 3, 1.5, 2.6, 1.3)
    if not far:
        for u in (-2.8, -1.5, -.2):
            s.slab(front, u, 1.15, .1, 2.3, .09, "gray")
        for wall in (left, right):
            for u in (-2, 2):
                for z in (1.6, 4.7):
                    s.window(wall, u, z, 1.5, 1.1)
    # at the street, for who comes along it
    x, y = 4.9, -3.4
    m.box((x, y, 1.1), (.2, .2, 2.2), "gray")
    m.box((x, y, 3.1), (.35, 1.3, 2.2), "lamplight")
    for k in (-1, 1):
        wall = (Vector((x + k * .19, y, 0)), Vector((k, 0, 0)))
        s.text(wall, "春野", 0, 3.65, 1.1, .5, "green", .02)
        s.text(wall, "医院", 0, 3.05, 1.1, .5, "green", .02)
        s.text(wall, "内科・産婦人科", 0, 2.4, 1.15, .18, "ink", .02)                 # internal medicine, obstetrics and gynecology
    s.done()
