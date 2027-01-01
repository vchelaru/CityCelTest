"""supermarket: the low, wide food store on the road out of a small town, with its parking in front and its sign on a mast, as along the bypasses of Niigata and Akita prefecture around 1990."""
import math

from mathutils import Vector

from japan import Site, far, walls


def chick(s, wall, u, z, r, out):
    """The shop's mark: the round face of a chick."""
    def disc(a, b, size, mat, over, n=8, tall=1.0):
        s.flat(wall, [(u + a * r + math.cos(i * 2 * math.pi / n) * size * r, z + b * r + math.sin(i * 2 * math.pi / n) * size * r * tall) for i in range(n)], mat, out + over)
    disc(0, 0, 1.12, "white", .01, 18)
    disc(0, 0, 1, "sunny", .02, 18)
    for k in (-1, 1):
        disc(k * .40, .18, .13, "ink", .03, 8, 1.3)
        disc(k * .62, -.16, .15, "pink", .03, 8, .7)
    s.flat(wall, [(u - .24 * r, z - .06 * r), (u, z - .34 * r), (u + .24 * r, z - .06 * r), (u, z + .10 * r)], "orange", out + .03)


def bike(m, x, y, paint):
    for wheel in (y - .5, y + .5):
        m.cyl((x - .02, wheel, .33), (x + .02, wheel, .33), .33, "tire", seg=8)
    m.box((x, y, .6), (.06, .75, .1), paint)
    m.box((x, y + .25, .9), (.16, .28, .08), "ink")
    m.box((x, y - .42, .8), (.05, .06, .5), paint)
    m.box((x, y - .62, .9), (.36, .3, .26), "chrome")


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    back = (Vector((0, depth, 0)), Vector((0, 1, 0)))
    high, half = 5.2, width / 2
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    m.box((0, depth / 2, high + .1), (width + .3, depth + .3, .3), "stone")
    for wall, span in ((left, depth), (right, depth), (back, width)):          # the band runs all around
        s.slab(wall, 0, 4.1, span + .1, .5, .08, "vermilion")
        s.slab(wall, 0, 3.74, span + .1, .18, .08, "yellow")

    # the front: glass from end to end under a deep band, with the goods and the lamps of the shop behind it
    m.box((0, -1.2, 3.85), (width + .2, 2.6, 1.3), "white")
    edge = (Vector((0, -2.5, 0)), Vector((0, -1, 0)))
    s.slab(edge, 0, 4.36, width + .24, .28, .05, "vermilion")
    s.slab(edge, 0, 3.34, width + .24, .28, .05, "yellow")
    for u, word, ground in ((-13, "トマト", "green"), (-8.6, "サカナ", "blue"), (-4.2, "ミルク", "pink"), (12.4, "パン", "orange")):
        s.sign(edge, word, u, 3.85, 3.4, .74, ground, "white", .08)
    for x in (-half + .5, -5.4, 1.4, 8.6, half - .5):
        m.box((x, -2.2, 1.6), (.3, .3, 3.2), "white")
    s.slab(front, 0, 1.6, width - .8, 3.0, .05, "chrome")
    goods = (("red", "yellow", "green"), ("orange", "white", "blue"), ("green", "orange", "red"), ("pink", "blue", "yellow"))
    for i in range(12):
        u = (i - 5.5) * 2.56
        if 3.4 < u < 7:
            continue                                                           # the door
        s.slab(front, u, 1.62, 2.34, 2.7, .03, "glass", .05)
        s.flat(front, [(u - 1, 2.62), (u + 1, 2.62), (u + 1, 2.76), (u - 1, 2.76)], "lamplight", .09)
        if far():
            continue
        for row, z in enumerate((.62, 1.14, 1.66)):
            s.flat(front, [(u - 1.05, z - .07), (u + 1.05, z - .07), (u + 1.05, z), (u - 1.05, z)], "bumper", .09)
            for k in range(3):
                a = u - 1 + k * .68
                s.flat(front, [(a, z), (a + .6, z), (a + .6, z + .3), (a, z + .3)], goods[(i + row) % 4][(k + row) % 3], .09)

    # the entrance, with a gable over an awning
    s.slab(front, 5, 1.55, 4.9, 2.9, .07, "chrome")
    s.door(front, 5, 2.8, 2.5)
    for u in (3, 7):
        s.slab(front, u, 1.5, .85, 2.5, .03, "glass", .07)
    gate = (Vector((5, -3.1, 0)), Vector((0, -1, 0)))
    m.prism([(1.6, 3.15), (8.4, 3.15), (8.4, 4.5), (5, 6.9), (1.6, 4.5)], -3.1, .2, "vermilion")
    s.flat(gate, [(-2.9, 3.4), (2.9, 3.4), (2.9, 4.4), (0, 6.4), (-2.9, 4.4)], "lamplight", .012)
    s.text(gate, "入口", 0, 3.85, 3, .9, "red", .03)
    chick(s, gate, 0, 5.15, .66, .02)
    s.awning(gate, 0, 3.15, 6.8, 1.1, ("yellow", "white"))

    # the sign on the roof
    top = (Vector((-6.2, 1.2, 0)), Vector((0, -1, 0)))
    for x in (-11.6, -6.2, -.8):
        m.box((x, 1.5, 6), (.2, .2, 1.8), "gray")
    m.box((-6.2, 1.4, 7.5), (13.4, .36, 2.7), "vermilion")
    s.slab(top, 1.35, 7.5, 10.2, 2.2, .05, "white")
    s.text(top, "ぴよまる", 1.35, 7.5, 9.6, 2.1, "red", .07)
    chick(s, top, -5.1, 7.5, 1.08, .02)
    for x, y in ((9, 9), (12, 9)):                                             # the cooling for the cold shelves
        m.box((x, y, high + .8), (2, 1.6, 1.2), "chrome")
    m.box((-9, 10, high + .7), (3, 2.4, 1.1), "concrete")

    # the loading side: two shutters over a dock with a roof, a door for those who work here
    m.box((half + .9, 8.2, .45), (1.8, 7, .9), "concrete")
    m.box((half + 1.3, 8.2, 3.5), (2.6, 7.6, .2), "teal")
    for u in (-.6, 3):
        s.slab(right, u, 2.2, 2.8, 2.5, .06, "gray")
        for i in () if far() else range(4):
            s.slab(right, u, 1.4 + i * .55, 2.8, .06, .03, "white", .06)
    for i in () if far() else range(7):                                        # stripes at the edge of the dock
        m.box((half + 1.82, 5.2 + i, .7), (.05, .5, .3), "yellow" if i % 2 else "ink")
    s.door(right, -4.8, 1, 2.1, "gray", "wall_mint")
    if not far():
        for y, z, mat in ((10.9, 1.2, "crate"), (10.9, 1.8, "orange"), (10.1, 1.2, "blue")):
            m.box((half + .5, y, z), (.7, .6, .55), mat)
    # the other side and the back: what the shop has today, and high windows
    s.sign(left, "セール", -2.6, 2.1, 3.6, 2.2, "yellow", "red", .06)
    s.window(left, 3.2, 2.5, 3, 1.1)
    for u in (-9, -3, 3, 9):
        s.window(back, u, 2.7, 1.8, .9)
    s.door(back, 12.5, 1.1, 2.1, "gray", "wall_mint")
    for u in (-12.5, 6):
        s.ac(back, u, .6)

    # carts under a small roof, beside the door
    m.box((11.6, -3.9, 2.25), (4.6, 1.9, .12), "teal")
    for x in (9.5, 13.7):
        m.box((x, -3.9, 1.1), (.1, 1.5, 2.2), "gray")
    for i in () if far() else range(6):
        x = 10.3 + i * .48
        m.hexa([Vector(p) for p in ((x, -4.15, .5), (x + .6, -4.1, .5), (x + .6, -3.7, .5), (x, -3.65, .5))],
               [Vector(p) for p in ((x - .05, -4.2, .95), (x + .8, -4.15, .9), (x + .8, -3.65, .9), (x - .05, -3.6, .95))], "chrome")
        m.box((x - .1, -3.9, 1.02), (.08, .62, .08), "red")
        m.box((x + .3, -3.9, .2), (.6, .4, .08), "bumper")
    # bicycles under another one
    m.box((-12.8, -4.1, 2.25), (5.2, 2, .12), "yellow")
    for x in (-15.2, -10.4):
        m.box((x, -4.1, 1.1), (.1, .1, 2.2), "gray")
    for i, paint in enumerate(() if far() else ("vermilion", "teal", "white", "pink", "blue")):
        bike(m, -14.5 + i * .86, -4.1, paint)

    # the parking: lines and the way in
    def on_ground(x0, y0, x1, y1, z, mat):
        m.panel([(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)], [(0, 0), (1, 0), (1, 1), (0, 1)], mat, z)
    if not far():
        for n, x0, y0, y1 in ((6, -22.5, -19.8, -15.5), (6, 9, -19.8, -15.5), (7, -13.5, -9.7, -5.4), (4, 8.1, -9.7, -5.4)):
            for i in range(n):
                on_ground(x0 + i * 2.7 - .07, y0, x0 + i * 2.7 + .07, y1, .036, "paint")
        for i in range(5):                                                     # on foot to the door
            on_ground(3.3 + i * .8, -9.7, 3.7 + i * .8, -5.4, .036, "paint")
        on_ground(-.07, -20.9, .07, -15.5, .036, "paint")
        for x, way in ((-3, 1), (3, -1)):                                      # in on the left, out on the right
            y = -18.2
            on_ground(x - .12, min(y - way * 1.2, y + way * .5), x + .12, max(y - way * 1.2, y + way * .5), .036, "paint")
            a, b = x - way * .5, x + way * .5
            m.panel([(a, y + way * .5, 0), (b, y + way * .5, 0), (b, y + way * 1.6, 0), (a, y + way * 1.6, 0)], [(0, 0), (1, 0), (.5, 1)], "paint", .036)
    # a low hedge in a stone bed along the sidewalk, open at the way in
    for x0, x1 in ((-23, -6.2), (6.2, 23)):
        m.box(((x0 + x1) / 2, -20.45, .15), (x1 - x0, .9, .3), "stone")
        m.box(((x0 + x1) / 2, -20.45, .55), (x1 - x0 - .3, .6, .6), "leaf")

    # the mast at the road, to be read from both ways
    x, y = -7.6, -18.9
    m.box((x, y, .3), (1.2, 2.6, .6), "stone")
    for k in (-.8, .8):
        m.cyl((x, y + k, .5), (x, y + k, 10.2), .17, "chrome", seg=6 if far() else 10)
    m.box((x, y, 14.9), (.6, 4.2, 4.2), "vermilion")
    m.box((x, y, 12.0), (.6, 4.2, 1.6), "white")
    m.box((x, y, 10.45), (.5, 2, 1.5), "blue")
    for k in (-1, 1):
        wall = (Vector((x + k * .3, y, 0)), Vector((k, 0, 0)))
        chick(s, wall, 0, 14.9, 1.72, .005)
        s.text(wall, "ぴよまる", 0, 12.0, 4.1, 1.5, "red", .015)
        s.text((Vector((x + k * .25, y, 0)), Vector((k, 0, 0))), "P", 0, 10.45, 1.3, 1.3, "white", .015)
    s.done()
