"""bikepark: the roofed bicycle parking beside a suburban station, as at those of the Odakyu line around 1980."""
import bigcity
from mathutils import Vector

from japan import Site


def bike(m, x, y, way, paint):
    """Two wheels, a frame, a saddle, a handlebar and a basket, in as few pieces as can still be told."""
    a, b = y - way * .52, y + way * .52
    for wheel in (a, b):
        m.cyl((x - .02, wheel, .33), (x + .02, wheel, .33), .33, "tire", seg=10)
    m.box((x, y, .58), (.06, .75, .09), paint)
    m.box((x, y - way * .2, .72), (.05, .06, .34), paint)
    m.box((x, y - way * .22, .92), (.17, .28, .07), "ink")
    m.box((x, y + way * .45, .82), (.05, .06, .5), paint)
    m.box((x, y + way * .42, 1.05), (.52, .06, .05), "chrome")
    m.box((x, y + way * .66, .86), (.34, .28, .24), "chrome")


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    m.box((0, depth / 2, 2.55), (width, depth, .14), "white")
    m.box((0, -.02, 2.5), (width + .1, .12, .34), "teal")
    m.box((0, depth + .02, 2.5), (width + .1, .12, .34), "teal")
    for i in range(5):
        x = (i - 2) * (width - .6) / 4
        m.box((x, depth / 2, 1.25), (.12, .12, 2.5), "gray")
    wall = (Vector((0, -.08, 0)), Vector((0, -1, 0)))
    s.sign(wall, "駅前自転車置場", -1.5, 3.1, 6.2, .8, "blue", "white", .1)
    paints = ("vermilion", "blue", "teal", "yellow", "white", "pink", "indigo", "orange")
    for row, (y, way) in enumerate(((1.25, 1), (4.7, -1))):
        if far:
            m.box((0, y, .55), (width - 1.4, 1.5, .7), "gray")
            continue
        m.box((0, y + way * .75, .12), (width - .8, .1, .24), "chrome")
        for i in range(15):
            if (i * 7 + row * 3) % 11 < 9:
                bike(m, (i - 7) * .86, y, way, paints[(i * 5 + row * 3) % 8])
    s.done()
