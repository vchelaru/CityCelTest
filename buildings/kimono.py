"""kimono: a cloth merchant's house as long as three shops, with one indigo curtain over its whole front and its name on a board on the eave, after the cloth houses of Arimatsu in Nagoya."""
from mathutils import Vector

from japan import UP, Site, far, walls


def tiles(s, q, thick, each, mat="roof_gray"):
    """A slope of a roof, q counterclockwise from above and from its lower edge, with flat ribs down the slope."""
    t = UP * thick
    s.m.hexa(q, [p + t for p in q], mat)
    if far():
        return
    way = (q[1] - q[0]).normalized() * .08
    k = round((q[1] - q[0]).length / each)
    for i in range(k):
        a, b = (e.lerp(g, (i + .5) / k) + t for e, g in ((q[0], q[1]), (q[3], q[2])))
        up = UP * .09
        s.m.face([a - way, a + up, b + up, b - way], mat)
        s.m.face([a + up, a + way, b + way, b + up], mat)


def rect(s, wall, u, z, w, h, mat, out):
    s.flat(wall, [(u - w / 2, z - h / 2), (u + w / 2, z - h / 2), (u + w / 2, z + h / 2), (u - w / 2, z + h / 2)], mat, out)


def kimono(s, wall, u, z, size, mat, out):
    """One spread out to be looked at, z at its middle. size: its height."""
    a = size / 2
    at = lambda *p: s.flat(wall, [(u + x * a, z + y * a) for x, y in p], mat, out)
    at((-.42, -1), (.42, -1), (.42, .9), (-.42, .9))
    at((-1.15, -.18), (-.46, -.18), (-.42, .9), (-1.15, .9))
    at((.46, -.18), (1.15, -.18), (1.15, .9), (.42, .9))


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters. The curtain hangs 1.35 before it."""
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    back = (Vector((0, depth, 0)), Vector((0, 1, 0)))
    half, high, rise = width / 2, 5.8, 2.7
    m.box((0, depth / 2 - .8, .12), (width + .1, depth + 1.7, .24), "stone")
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")

    # the long roof, with fire walls standing up at both ends
    mid, over = depth / 2, .85
    drop = rise * over / mid
    for k in (-1, 1):
        y = mid - k * (mid + over)
        q = [Vector(p) for p in ((-k * half, y, high - drop), (k * half, y, high - drop), (k * half, mid, high + rise), (-k * half, mid, high + rise))]
        tiles(s, q, .18, 1.25)
        for a in (-1, 1):
            x = a * (half + .02)
            q = [Vector(p) for p in ((x - k * .24, y, high - drop), (x + k * .24, y, high - drop), (x + k * .24, mid, high + rise), (x - k * .24, mid, high + rise))]
            m.hexa(q, [p + UP * .62 for p in q], "wall_cream")
            q = [p + UP * .62 + Vector(((p.x - x) * .5, 0, 0)) for p in q]
            m.hexa(q, [p + UP * .16 for p in q], "roof_gray")
    for a in (-1, 1):
        p = [(a * half, 0, high), (a * half, depth, high), (a * half, mid, high + rise)]
        m.face(p[::a], "wall_cream")
        # below it the same wall comes out to the eave
        m.box((a * (half - .02), -.45, 4.5), (.48, .9, 2.6), "wall_cream")
    m.box((0, mid, high + rise + .28), (width - .5, .5, .44), "roof_gray")

    # upstairs: low windows behind thick bars of plaster, with light in them
    s.slab(front, 0, high - .25, width, .3, .2, "wall_cream")
    for u in (-10.9, -6.5, 6.5, 10.9):
        rect(s, front, u, 4.72, 3.5, 1.0, "wood_dark", .03)
        rect(s, front, u, 4.72, 3.3, .8, "lamplight", .06)
        n = 5 if far() else 10
        for i in range(n):
            rect(s, front, u + ((i + .5) / n - .5) * 3.3, 4.72, .5 / n * 3.3, .8, "wall_cream", .1)

    # the shop behind the curtain: light, posts, and bolts of cloth in all colors on a low floor
    rect(s, front, 0, 1.7, width - .6, 2.9, "wood_dark", .03)
    rect(s, front, 0, 1.75, width - 1, 2.5, "lamplight", .06)
    s.slab(front, 0, .38, width - .6, .3, .6, "wood")
    colors = ("pink", "teal", "yellow", "vermilion", "white", "blue", "orange", "green")
    n = 12 if far() else 36
    for i in range(n):
        u = ((i + .5) / n - .5) * (width - 1.2)
        if abs(u) > 2.2:
            rect(s, front, u, .53 + .3, (width - 1.2) / n * .84, .6 if i % 3 else .42, colors[(i * 3 + i // 8) % 8], .3)
    for i in range(0 if far() else 13):
        rect(s, front, (i - 6) * 2.17, 1.6, .18, 2.7, "wood_dark", .1)
    # in the middle, where the street ends: the finest one, spread over its stand
    rect(s, front, 0, 1.58, 3.1, 2.2, "yellow", .12)
    rect(s, front, 0, 1.58, 2.94, 2.04, "white", .15)
    kimono(s, front, 0, 1.52, 1.84, "vermilion", .34)
    rect(s, front, 0, 1.5, .78, .34, "yellow", .38)
    for side in (-1, 1):
        s.flat(front, [(side * .03, 1.72), (side * .16, 2.35), (side * .3, 2.35), (side * .13, 1.72)][::side], "white", .38)
        for u, z, r in () if far() else ((.78, 1.9, .17), (.86, 1.5, .11), (.2, 1.08, .15), (.05, .8, .1)):
            s.flat(front, [(side * u - r, z), (side * u, z - r), (side * u + r, z), (side * u, z + r)], "pink", .38)
    if not far():
        s.slab(front, 0, 2.42, 2.5, .08, .08, "wood_dark", .3)

    # the eave over the front
    tiles(s, [Vector(p) for p in ((-half - .1, -1.75, 3.1), (half + .1, -1.75, 3.1), (half + .1, 0, 3.72), (-half - .1, 0, 3.72))], .15, 1.25)
    m.box((0, -1.35, 3.08), (width, .16, .2), "wood_dark")
    for x in (-half + .15, -2.25, 2.25, half - .15):
        m.box((x, -1.35, 1.6), (.22, .22, 2.9), "wood_dark")

    # the curtain: one cloth from end to end, high in the middle where people go in. Every second width has the mark of the house
    hang = (Vector((0, -1.42, 0)), Vector((0, -1, 0)))
    n, run = 7, half - .3 - 2.4
    w = run / n
    for side in (-1, 1):
        for i in range(n):
            u, out = side * (2.4 + (i + .5) * w), .07 * (i % 2)
            s.slab(hang, u, 1.97, w - .04, 2.06, .03, "indigo", out)
            rect(s, hang, u, 1.1, w - .04, .14, "lamplight", out + .05)
            if i % 2:
                kimono(s, hang, u, 2.1, 1.16, "lamplight", out + .05)
    for i in range(4):
        u, out = (i - 1.5) * 1.07, .05 * (i % 2)
        s.slab(hang, u, 2.72, 1.03, .56, .03, "indigo", out)
        rect(s, hang, u, 2.54, 1.03, .1, "lamplight", out + .05)

    # the board on the eave, under a roof of its own. Its words come from the plan
    board = (Vector((0, -1.0, 0)), Vector((0, -1, 0)))
    s.slab(board, 0, 4.48, 6.2, 1.6, .2, "yellow", -.2)
    s.slab(board, 0, 4.48, 5.96, 1.36, .24, "black", -.2)
    for k, y in ((1, -1.65), (-1, -.35)):
        tiles(s, [Vector(p) for p in ((-k * 3.5, y, 5.3), (k * 3.5, y, 5.3), (k * 3.5, -1, 5.72), (-k * 3.5, -1, 5.72))], .12, 1.0)
    for x in (-2.9, 2.9):
        m.box((x, -.95, 3.9), (.2, .3, 1.6), "wood_dark")

    # paper lanterns on both sides of the way in, and at the ends
    for x, r in ((-2.9, .42), (2.9, .42), (-half + .7, .32), (half - .7, .32)):
        c = Vector((x, -1.85, 2.45))
        if far():
            m.box(c, (1.6 * r, 1.6 * r, 2.5 * r), "lamplight")
            continue
        m.ball(c, r, "lamplight", 1.35, 5, 10)
        for d in (-1, 1):
            m.cyl(c + UP * d * r * 1.2, c + UP * d * r * 1.48, r * .5, "black", seg=8)

    # the sides show at the corners: boards below, plaster above
    for side in (left, right):
        rect(s, side, 0, 1.5, depth - .2, 2.5, "wood", .05)
        for i in range(0 if far() else 8):
            rect(s, side, (i / 7 - .5) * (depth - .5), 1.5, .1, 2.5, "wood_dark", .08)
        s.slab(side, 0, 2.85, depth, .18, .2, "stone")
        for u in (-2, 2):
            rect(s, side, u, 4.3, 1.3, 1.2, "wood_dark", .05)
            rect(s, side, u, 4.3, 1.05, .95, "glassdark", .08)
            rect(s, side, u, 4.3, .1, .95, "wood_dark", .11)
    for u in (-9, -3, 3, 9):
        rect(s, back, u, 4.3, 1.6, 1.1, "wood_dark", .05)
        rect(s, back, u, 4.3, 1.4, .9, "glassdark", .08)
    s.door(back, 5.5, 1.5, 2.1, "wood", "glassdark")
    s.done()

    # the colors that wall and roof in kimono.txt replace
    return {"wall_cream": 1, "roof_gray": 2}
