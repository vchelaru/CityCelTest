"""reedbank: the bank of an old river arm that fell dry, with reeds, a trodden path and a bench, as along the cut-off arms of the Tone river at Abiko."""
import math
import random

from mathutils import Vector

from countryside import Mesh, bent
from japan import Site, far

DEEP = 64


def ease(a, b, t):
    return a + (b - a) * (3 * t * t - 2 * t ** 3)


def bed(y):
    """Where the middle of the old bed lies, so far from the road. Two of these that look at each other from two streets meet where they end, 8.5 m to the right."""
    return ease(.5, -7, y / 27) if y < 27 else ease(-7, 8.5, (y - 27) / (DEEP - 27))


def path(y):
    """Where the path runs: from the place to stop beside the bed, then through the reeds and down into its middle."""
    return ease(-14.5, -18.5, (y - 6) / 20) if y < 26 else ease(-18.5, 8.5, (y - 26) / (DEEP - 26))


def ribbon(m, middle, wide, y0, y1, mat, z, steps):
    """A band that lies on the ground and follows a line away from the road."""
    row = []
    for i in range(steps + 1):
        y = y0 + (y1 - y0) * i / steps
        w = wide(i / steps) / 2
        row.append((Vector((middle(y) - w, y, z)), Vector((middle(y) + w, y, z))))
    for (a, b), (d, c) in zip(row, row[1:]):
        m.face([a, b, c, d], mat)


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    # the bench beside the path, half a log on two short ones, looks over the reeds
    x, y = path(15) + 2.1, 15
    m.box((x, y, .42), (.4, 1.8, .1), "wood")
    for k in (-.6, .6):
        m.box((x, y + k, .19), (.34, .3, .38), "wood_dark")
    s.done()

    g = Mesh()
    # the old bed in a darker green, and the path
    ribbon(g, bed, lambda t: 19 + 2.5 * math.sin(t * 9), 2.5, DEEP, "leaf_dark", .02, 6 if far() else 20)
    ribbon(g, path, lambda t: 1.8, 6.5, DEEP, "sand", .03, 6 if far() else 24)
    # reeds in full clumps of two greens, low enough to look over, in beds along both edges with the open middle between them
    random.seed(11)
    for i in range(130):
        cy = 4 + (DEEP - 5) * ((i * .618) % 1)
        cx = bed(cy) + (-1 if i % 2 else 1) * random.uniform(2.6, 8.6)
        if abs(cx - path(cy)) < 2.4:
            continue
        green = "verge" if math.sin(cy * .35 + i % 2 * 2) > .1 else "leaf"
        for k in range(5 if far() else 11):
            a, r = k * 2.4, .3 * math.sqrt(k)
            bent(g, cx + 1.3 * r * math.cos(a), cy + 1.3 * r * math.sin(a), (math.cos(a) * .5 + .5, math.sin(a) * .5, 0), random.uniform(.8, 1.2), .3, .34 if far() else .17, green, 2)
        for k in range(0 if far() else 2):
            p = Vector((cx + .7 * math.cos(k * 3 + i), cy + .6 * math.sin(k * 3 + i), 0))
            g.cyl(p + Vector((0, 0, 1)), p + Vector((.04, 0, 1.42)), .07, "roof_brown", seg=4)
    g.build(name + "_reeds", "grass")
