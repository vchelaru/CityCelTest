"""depato: a department store of the Showa years: closed tiled walls, a long sign, shop windows under awnings, a garden and an advertising balloon on the roof."""
from bigcity import board, garden, tank
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    high = 26.0
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    front, left, right = walls(width, depth)
    for wall, span in ((front, width), (left, depth), (right, depth)):
        s.slab(wall, 0, 1.9, span - 1.4, 3.0, .06, "towerglass")
        n = round(span / 5)
        for i in range(n):
            s.awning(wall, (i - (n - 1) / 2) * (span - 1) / n, 4.3, span / n - .5, 1.5, ("vermilion", "white"))
        for i in range(n + 1):
            s.slab(wall, (i / n - .5) * (span - .9), 2.2, .9, 4.4, .16, "stone")
        s.slab(wall, 0, 5.0, span + .1, .7, .3, "stone")
        k = round(span / 1.6)                      # the walls above have only flutes
        for i in range(k + 1):
            s.slab(wall, (i / k - .5) * (span - .6), 14.6, .3, 17.6, .2, "wall_cream")
        s.slab(wall, 0, 24.6, span + .16, 2.4, .34, "stone")
    s.slab(front, 0, 14.5, 7, 16, .3, "glassdark")
    for i in range(6):
        s.slab(front, 0, 7.4 + i * 2.8, 7.2, .5, .4, "stone")
    s.sign(front, "天神百貨店", 0, 24.6, 15, 2.0, "vermilion", "white", .2, .36)
    for i, (word, ground, ink) in enumerate((("大売出し", "red", "white"), ("夏物市", "white", "red"), ("北海道展", "blue", "white"))):      # long banners down the wall
        s.sign(front, word, (-11.5, 7.2, 11.6)[i], 15.0, 2.0, 11.5, ground, ink, .06, .3, True)
    m.box((0, depth / 2, high + .5), (width + .2, depth + .2, 1.0), "stone")
    garden(s, -width * .3, 3.4, high + .6, width * .34, 4.6, 7, 1.4)
    m.box((width * .32, depth * .62, high + 2.6), (7, 6, 4), "concrete")
    board(s, width * .27, 1.6, high + .8, 11, 5.6, "ミドリ電機", "green", "white")
    tank(s, -width * .1, depth * .7, high + .8, 1.2)
    # the balloon on its rope, with a banner below it
    x, y, z = -width * .36, depth * .7, high + 24
    m.cyl((x, y, high), (x, y, z - 2), .05, "white", seg=5)
    m.ball((x, y, z), 2.3, "vermilion", 1.05, 10, 16)
    m.cyl((x, y, z - .25), (x, y, z + .25), 2.36, "white", seg=16)
    from mathutils import Vector
    banner = (Vector((x, y, 0)), Vector((0, -1, 0)))
    s.slab(banner, 0, z - 9.5, 1.7, 12, .06, "white")
    s.text(banner, "本日開店", 0, z - 9.5, 1.5, 11, "red", .09, True)
    s.done()
    return {"wall_cream": 1}
