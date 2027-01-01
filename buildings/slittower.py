"""slittower: pale stone with dark slits of windows, stepped to both sides. After the Shinjuku Nomura Building (1978)."""
from bigcity import antenna, garden
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0), "towers")
    m = s.m
    # the middle is the highest, and it stands the furthest out
    for w, y0, y1, high in ((width, 3.2, depth - 2.0, 74), (width * .72, 1.4, depth - .8, 86), (width * .4, 0, depth, 97)):
        d = y1 - y0
        m.box((0, y0 + d / 2, high / 2), (w, d, high), "wall_cream")
        m.box((0, y0 + d / 2, high + .4), (w + .3, d + .3, .8), "wall_cream")
        for wall, span in (((m_at(0, y0)), w), ((m_at(0, y1, 1)), w), (side(w, y0, y1, -1), d), (side(w, y0, y1, 1), d)):
            n = max(round(span / 2.4), 2)
            for i in range(n):
                u = (i - (n - 1) / 2) * (span - 1) / n
                s.slab(wall, u, (high + 8) / 2 - .5, .95, high - 11, .06, "towerglass")
        for i in range(1, 4):                      # floors of machines
            m.box((0, y0 + d / 2, high * i / 4 + 4), (w + .16, d + .16, 1.3), "wall_cream")
    front, _, _ = walls(width, depth)
    m.box((0, -.6, 4.6), (width * .5, 5, .5), "stone")
    for x in (-width * .22, width * .22):
        m.box((x, -2.4, 2.2), (.8, .8, 4.4), "stone")
    s.door(front, 0, 3.2, 2.8)
    s.slab(front, 0, 5.9, 8.6, 1.3, .2, "indigo", .06)      # the board for its name, which the game writes: see slittower.txt
    garden(s, -width * .43, depth * .5, 74.8, 2.4, 9, 3, 1.2)
    garden(s, width * .43, depth * .5, 74.8, 2.4, 9, 4, 1.2)
    m.box((0, depth / 2, 99.4), (6, 9, 3.2), "concrete")
    antenna(s, 1.5, depth / 2, 101, 9)
    m.cyl((-1.5, depth / 2, 101), (-1.5, depth / 2, 111), .16, "vermilion", seg=6)
    s.done()
    return {"wall_cream": 1}


def m_at(x, y, back=0):
    from mathutils import Vector
    return Vector((x, y, 0)), Vector((0, 1 if back else -1, 0))


def side(w, y0, y1, k):
    from mathutils import Vector
    return Vector((k * w / 2, (y0 + y1) / 2, 0)), Vector((k, 0, 0))
