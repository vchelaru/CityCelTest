"""okeya: a cooper's workshop, open to the street from post to post, with tubs and barrels piled up outside. As along the old streets of Uchiko, Ehime."""
import math

from japan import Site, far, gable, gable_end, walls


def tub(m, x, y, z, r, high, band="straw"):
    """Staves that widen toward the top, held by two hoops of bamboo."""
    n = 5 if far() else 10
    m.cyl((x, y, z), (x, y, z + high), r * .88, "wood", "wood_dark", seg=n, r1=r)
    for part in () if far() else (.2, .74):
        m.cyl((x, y, z + high * part), (x, y, z + high * part + .07), r * (.9 + .12 * part) + .03, band, seg=n)


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    high, half = 3.7, width / 2
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    for side in (left, right):
        s.slab(side, 0, 1.15, depth, 2.1, .06, "wood_dark")
        for a in () if far() else (-.5, -.17, .17, .5):
            s.slab(side, a * (depth - .2), high / 2, .16, high, .08, "wood")
    gable(s, width, depth, high, 2.3, "roof_gray", .65)
    gable_end(s, width, depth, high, 2.3, "wall_cream")
    # open: dark inside, with a shelf of finished tubs under a lamp
    s.slab(front, 0, 1.5, width - .4, 2.7, .04, "ink")
    tub(m, half - .85, -.78, .02, .76, 1.7, "bamboo")                            # a vat as high as a door, for the brewers
    s.slab(front, half * .32, 2.55, 1.5, .22, .08, "lamplight", .06)
    if not far():
        for a in (-half + .15, -half * .3, half - .15):
            s.slab(front, a, 1.75, .22, 3.3, .14, "wood")
        s.slab(front, half * .32, 1.5, half * 1.1, .09, .1, "wood", .05)
        for i in range(4):
            u = half * .32 + (i - 1.5) * half * .27
            s.slab(front, u, 1.78, .5, .46, .09, "crate", .05)
            s.slab(front, u, 1.78, .52, .07, .03, "wood_dark", .14)
            s.slab(front, u, .62, .6, .8, .09, "straw" if i % 2 else "crate", .05)
        s.sign(front, "桶屋", -half * .62, 2.62, 1.5, .74, "wood_dark", "white", .1, .06)
        # a hoop of split bamboo hangs on the wall
        ring = [(math.cos(i * math.pi / 6), math.sin(i * math.pi / 6)) for i in range(13)]
        for (a, b), (c, d) in zip(ring, ring[1:]):
            s.flat(front, [(-half * .5 + k * u, 1.45 + k * v) for k, u, v in ((.5, a, b), (.5, c, d), (.42, c, d), (.42, a, b))], "bamboo", .07)
    for x, z in ((-half + .55, 0), (-half + 1.45, 0), (-half + 1.0, .8)) if not far() else ((-half + 1, 0),):
        tub(m, x, -.62, z + .02, .43, .78)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
