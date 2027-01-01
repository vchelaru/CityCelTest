"""ribtower: 160 m on three sides with cut corners, pale ribs from the ground to the top. After the Shinjuku Sumitomo Building (1974)."""
import math

from mathutils import Vector

from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0), "towers")
    m = s.m
    high, foot, cut = 148.0, 9.0, 4.5
    a, b, back = width / 2, width / 2 - cut, depth
    # the outline from above, counterclockwise: a long side to the avenue, and the point at the back cut off
    ring = [(-b, 0), (b, 0), (a, cut * .8), (cut * .9, back), (-cut * .9, back), (-a, cut * .8)]

    def solid(pts, z0, z1, mat):
        k = len(pts)
        m.face([(*p, z1) for p in pts], mat)
        for i in range(k):
            p, q = pts[i], pts[(i + 1) % k]
            m.face([(*p, z0), (*q, z0), (*q, z1), (*p, z1)], mat)

    grow = lambda f: [(x * f, back / 2 + (y - back / 2) * f) for x, y in ring]
    solid(ring, 0, high, "wall_gray")
    solid(grow(1.03), high - 7, high + 2, "wall_gray")
    solid(grow(.5), high + 2, high + 7, "concrete")
    for i, (p, q) in enumerate(zip(ring, ring[1:] + ring[:1])):
        p, q = Vector((*p, 0)), Vector((*q, 0))
        along = (q - p).normalized()
        wall, span = ((p + q) / 2, Vector((along.y, -along.x, 0))), (q - p).length
        if i in (1, 3, 5):                         # the cut corners: a column of windows between broad edges
            s.slab(wall, 0, (foot + high - 9) / 2, span * .4, high - 9 - foot, .08, "towerglass")
            continue
        s.slab(wall, 0, (foot + high - 9) / 2, span - 1.6, high - 9 - foot, .08, "towerglass")
        for j in range(1, 34):                     # the floors between the windows
            s.slab(wall, 0, foot + j * (high - 9 - foot) / 34, span - 1.6, 1.25, .16, "wall_blue")
        n = round((span - 1.6) / 2.1)
        for j in range(n + 1):
            s.slab(wall, (j / n - .5) * (span - 1.6), (foot + high - 7) / 2, .62, high - 7 - foot, .55, "white")
        for z in (high * .52,):                    # the floor of the machines
            s.slab(wall, 0, z, span - 1.0, 3.4, .62, "wall_gray")
        s.slab(wall, 0, 4.4, span - 2.4, 6.4, .06, "towerglass")
        for j in range(n // 2 + 1):
            s.slab(wall, (j / (n // 2) - .5) * (span - 1.6), foot / 2, .9, foot, .7, "white")
    front, _, _ = walls(width, depth)
    m.box((0, -2.2, 5.2), (13, 4.4, .5), "white")
    s.door(front, 0, 4.0, 3.0)
    s.slab(front, 0, 6.6, 11, 1.5, .2, "indigo", .75)      # the board for its name, which the game writes: see ribtower.txt
    for x in (-4, 4):
        m.cyl((x, back * .42, high + 7), (x, back * .42, high + (22 if x < 0 else 15)), .35, "vermilion", seg=8, r1=.12)
        for z in (3, 7):
            m.cyl((x, back * .42, high + 7 + z), (x, back * .42, high + 8.4 + z), .5, "white", seg=8)
    s.done()
