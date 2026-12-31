"""pencil: a narrow building of nine floors in tiles, a round corner of windows, a stack of signs down its edge, a billboard on top. After the bar and shop
buildings of the 1980s in Ginza."""
import bigcity
from bigcity import antenna, tank
from japan import Site, walls



def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    floors, f = 9, 3.1
    high = 4 + (floors - 1) * f
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_brick")
    s.slab(front, 0, 1.75, width - .7, 2.9, .06, "towerglass")
    s.door(front, -1.4, 1.8, 2.2)
    s.awning(front, 0, 3.7, width - .5, 1.3, ("teal", "white"))
    for i in range(1, floors):
        z = 4 + (i - .5) * f
        s.slab(front, -.8, z, width - 2.6, 1.7, .08, "towerglass")
        s.slab(front, -.8, z - 1.0, width - 2.3, .3, .45, "wall_brick")
        s.slab(front, -.8, z + 1.05, width - 2.3, .22, .3, "wall_brick")
        for k in () if bigcity.FAR else (-1, 0, 1):
            s.slab(front, -.8 + k * (width - 2.6) / 3, z, .1, 1.7, .14, "chrome")
        for wall in (left, right):
            for u in (-3.6, 0, 3.6):
                s.window(wall, u, z, 1.3, 1.3)
        if i % 2:
            s.ac(right, 1.9, z - .4)
            s.ac(left, -1.9, z - .4)
    # the round corner of glass
    for i in range(floors):
        z = 4 + (i - .5) * f if i else 2
        m.cyl((-width / 2 + .7, .7, z - .9), (-width / 2 + .7, .7, z + .9), .95, "towerglass", seg=6 if bigcity.FAR else 14)
    m.box((0, depth / 2, high + .4), (width + .2, depth + .2, .8), "wall_brick")
    m.box((1.4, depth * .6, high + 2), (3.6, 3.6, 3), "concrete")
    tank(s, -2.2, depth * .75, high + .8, .8)
    antenna(s, 2.4, depth * .6, high + 3.5)
    s.done()
    return {"wall_brick": 1}
