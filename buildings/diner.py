"""diner: a family restaurant with a large roof down to the ground floor's lintel and glass up into the gable. After the first Skylark, on the Koshu highway in Fuchu, Tokyo (1970)."""
from mathutils import Vector

from japan import Site, gable, gable_end, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    high, rise = 3.3, 4.6
    m.box((0, depth / 2, .15), (width + .3, depth + .3, .3), "stone")
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    gable(s, width, depth, high, rise, "orange", 1.2, along="y")
    gable_end(s, width, depth, high, rise, "wall_cream", along="y")
    # a wall of glass, higher toward the middle
    for i in range(8):
        u = (i - 3.5) * 2.3
        top = high - .3 + max(0, 1 - abs(u) / (width / 2)) * rise * .72
        s.slab(front, u, (.5 + top) / 2, 2.1, top - .5, .05, "wood_dark")
        s.slab(front, u, (.5 + top) / 2, 1.85, top - .75, .03, "glass", .05)
        s.slab(front, u, 2.75, 1.9, .12, .04, "wood_dark", .07)
    m.box((0, -.9, 2.75), (4.2, 1.9, .3), "orange")
    for x in (-1.9, 1.9):
        m.box((x, -1.7, 1.35), (.22, .22, 2.7), "wood_dark")
    s.door(front, 0, 2.2, 2.3)
    for x in (-6.5, 6.5):                        # hedges
        m.box((x, -1.1, .45), (7, .8, .9), "leaf_dark")
    for wall in (left, right):
        for u in (-2.8, 2.8):
            s.slab(wall, u, 1.7, 3.6, 2.0, .05, "wood_dark")
            s.slab(wall, u, 1.7, 3.3, 1.75, .03, "glass", .05)
    m.box((width * .28, depth * .7, high + 3.0), (1.2, 1.2, 3.2), "wall_brick")      # the kitchen's chimney

    # the sign on two legs, high enough to be seen from the end of the road
    x, y = 15, -12.4
    for k in (-.2, .2):
        m.cyl((x, y + k, 0), (x, y + k, 6), .12, "wood_dark", seg=8)
    m.box((x, y, 7.6), (.5, 3.6, 3.4), "orange")
    m.box((x, y, 5.3), (.4, 3.0, 1.0), "white")
    for k in (-1, 1):
        wall = (Vector((x + k * .25, y, 0)), Vector((k, 0, 0)))
        s.slab(wall, 0, 7.6, 3.3, 3.1, .03, "yellow")
        s.text(wall, "さくら", 0, 8.1, 3.0, 1.3, "red", .045)
        s.text(wall, "お食事", 0, 6.75, 2.6, .9, "ink", .045)
        s.text((Vector((x + k * .2, y, 0)), Vector((k, 0, 0))), "駐車場", 0, 5.3, 2.6, .75, "blue", .012)
    s.done()
