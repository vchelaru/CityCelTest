"""tateguya: a joiner who makes doors and paper screens: a workshop below, a store of wood above, finished screens outside. As in Kanuma, Tochigi."""
from mathutils import Vector

from japan import Site, far, gable, gable_end, pent, walls


def screen(m, x, tilt, paper):
    """A sliding door that leans against the house."""
    w, h, t = 1.0, 2.0, .06
    def at(u, v, out):
        return Vector((x + u, -.14 - tilt * (1 - v / h) - out, .06 + v))
    def bar(u0, u1, v0, v1, out, mat):
        m.hexa([at(u0, v0, out + t), at(u1, v0, out + t), at(u1, v0, out), at(u0, v0, out)], [at(u0, v1, out + t), at(u1, v1, out + t), at(u1, v1, out), at(u0, v1, out)], mat)
    bar(-w / 2, w / 2, 0, h, 0, paper if far() else "wood")
    if far():
        return
    bar(-w / 2 + .08, w / 2 - .08, .5, h - .08, .035, paper)
    for i in (1, 2):
        bar(-w / 2 + i * w / 3 - .02, -w / 2 + i * w / 3 + .02, .5, h - .08, .06, "wood_dark")
    for i in (1, 2, 3):
        bar(-w / 2 + .08, w / 2 - .08, .5 + i * .36, .54 + i * .36, .06, "wood_dark")


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    high, half = 5.7, width / 2
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    for side in (left, right):
        s.slab(side, 0, 1.3, depth, 2.4, .06, "wood_dark")
        for a in () if far() else (-.5, 0, .5):
            s.slab(side, a * (depth - .2), high / 2, .16, high, .08, "wood")
        if not far():
            s.slab(side, 0, 4.2, 1.6, 1.0, .05, "wood_dark")
    gable(s, width, depth, high, 2.1, "roof_gray", .6)
    gable_end(s, width, depth, high, 2.1, "wall_cream")
    # above, half is open and full of boards that dry, half has a paper window. Below, the open workshop with its bench
    s.slab(front, -half * .48, 4.45, half * .9, 1.5, .04, "ink")
    s.slab(front, half * .5, 4.45, half * .72, 1.14, .04, "glass", .05)
    pent(s, front, 0, 3.45, width + .1, 1.15, "roof_gray", .35)
    s.slab(front, -half * .3, 1.5, half * 1.3, 2.6, .05, "ink")
    if not far():
        for i in range(9):
            s.slab(front, -half * .48 + (i / 8 - .5) * half * .8, 4.35, .16, 1.25, .1, ("crate", "wood", "straw")[i % 3], .04)
        s.slab(front, half * .5, 4.45, half * .8, 1.3, .05, "wood_dark")
        for i in range(6):
            s.slab(front, half * .5 + (i / 5 - .5) * half * .7, 4.45, .06, 1.14, .05, "wood_dark", .07)
        for a in (-half + .12, half * .37, half - .12):
            s.slab(front, a, 1.6, .22, 3.0, .12, "wood")
        s.slab(front, -half * .3, .85, half * 1.0, .14, .12, "crate", .05)
        for u in (-half * .7, half * .1):
            s.slab(front, u, .45, .12, .7, .1, "wood", .05)
        s.slab(front, -half * .3, 1.05, .8, .12, .1, "straw", .06)
        s.slab(front, -half * .3, 2.5, 1.3, .2, .08, "lamplight", .06)
        s.sign(front, "建具", half * .69, 2.72, half * .5, .56, "crate", "ink", .08, .05)
    for i, x in enumerate((-half + .62, half - 1.45, half - .65)):
        if i or not far():
            screen(m, x, .42 + .1 * (i % 2), "white")
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
