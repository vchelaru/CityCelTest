"""terraces: flats of ten floors that step back twice, with trees on the steps and washing on the balconies. After the tiled flats of the 1980s in Tokyo."""
import bigcity
from bigcity import antenna, garden, tank
from japan import Site, balcony


def build(name, width, depth):
    from mathutils import Vector
    s = Site(name, (0, 0, 0))
    m = s.m
    z = 0.0
    for part, (y0, floors, w) in enumerate(((0, 5, width), (3.0, 3, width - 1.6), (6.0, 2, width - 6))):
        high = floors * 3 + (.6 if part == 0 else 0)
        d = depth - y0
        m.box((0, y0 + d / 2, z + high / 2), (w, d, high), "wall_brick")
        front = (Vector((0, y0, 0)), Vector((0, -1, 0)))
        n = round(w / 4)
        for i in range(floors):
            a = z + i * 3 + (.6 if part == 0 else 0)
            if part == 0 and i == 0:
                s.slab(front, 0, 1.8, w - 1.6, 2.6, .06, "towerglass")
                s.door(front, 0, 2.2, 2.3)
                s.slab(front, 0, 3.4, w + .1, .4, .8, "stone")
                continue
            if bigcity.FAR:
                s.slab(front, 0, a + 1.75, w - 1, 1.3, .06, "towerglass")
                s.slab(front, 0, a + .55, w - .3, 1.1, 1.0, "white")
                continue
            for k in range(n):
                u = (k - (n - 1) / 2) * w / n
                s.slab(front, u, a + 1.35, w / n - .9, 2.0, .06, "towerglass")
                balcony(s, front, u, a + .1, w / n - .3, 1.0, "white", (i + k) % 3 == 0)
            for sign in (-1, 1):
                wall = (Vector((sign * w / 2, y0 + d / 2, 0)), Vector((sign, 0, 0)))
                for u in (-d / 4, d / 4):
                    s.window(wall, u, a + 1.5, 1.2, 1.2)
        z += high
        m.box((0, y0 + d / 2, z + .1), (w + .2, d + .2, .3), "stone")
        if part < 2:
            garden(s, 0, y0 + 1.5, z + .2, w - 1, 1.8, 11 + part, 1.15)
    garden(s, -3, depth - 3, z + .2, 4, 3, 13, 1.4)
    tank(s, 2.6, depth - 3, z + .2)
    antenna(s, 0, depth - 2, z + .2)
    s.done()
    return {"wall_brick": 1}
