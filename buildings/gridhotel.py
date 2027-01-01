"""gridhotel: two white slabs beside each other, one further back, all of them a grid of small windows. After the Keio Plaza Hotel (1971)."""
from mathutils import Vector

import bigcity
from bigcity import garden, panes
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0), "towers")
    m = s.m
    m.box((0, depth / 2, 4.5), (width, depth, 9), "white")
    front, left, right = walls(width, depth)
    for wall, span in ((front, width), (left, depth), (right, depth)):
        s.slab(wall, 0, 2.6, span - 2, 4, .06, "towerglass")
        s.slab(wall, 0, 7, span - 2, 2, .06, "towerglass")
        n = round(span / 4)
        for i in range(n + 1):
            s.slab(wall, (i / n - .5) * (span - .8), 4.4, .8, 8.8, .3, "white")
    for x, y, w, d, high, rows in ((-width * .2, 6.2, width * .58, 9, 82, 24), (width * .27, 12.6, width * .44, 9.5, 64, 18)):
        m.box((x, y, high / 2), (w, d, high), "white")
        m.box((x, y, high + 1.2), (w * .94, d * .9, 2.4), "concrete")
        for wall, span in (((Vector((x, y - d / 2, 0)), Vector((0, -1, 0))), w), ((Vector((x, y + d / 2, 0)), Vector((0, 1, 0))), w)):
            n = round(span / 2.6)
            panes(s, wall, span - 1, 10.5, high - 2, n, rows, 1.55, 1.75)
            for i in range(0 if bigcity.FAR else n + 1):
                s.slab(wall, (i / n - .5) * (span - 1), high / 2 + 4, .3, high - 10, .34, "white")
        for wall in ((Vector((x - w / 2, y, 0)), Vector((-1, 0, 0))), (Vector((x + w / 2, y, 0)), Vector((1, 0, 0)))):
            s.slab(wall, 0, high / 2 + 4, 1.4, high - 12, .06, "towerglass")
    s.slab((Vector((-width * .2, 6.2 - 4.5, 0)), Vector((0, -1, 0))), 0, 83.6, 11, 2.2, .3, "vermilion", .1)      # the board for its name, which the game writes: see gridhotel.txt
    garden(s, width * .3, 3.6, 9, width * .34, 5, 5, 1.5)
    m.box((0, -2, 4.4), (10, 5, .4), "chrome")
    s.door(front, 0, 3.6, 2.8)
    s.done()
    return {"white": 1}
