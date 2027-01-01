"""factory: a weaving mill of brick at the edge of a city, its saw-tooth roof with the windows all to one side, a tall chimney and a yard behind a gate, after the mills of around 1920 in Kiryu, Gunma."""
import math

from mathutils import Vector

from japan import UP, Site, far, walls

WALL, RISE, LEAN = 5.2, 3.4, .5              # the height of the walls, of a tooth above them, and how far its window leans back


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


def disc(s, wall, u, z, r, mat, out, n=16):
    s.flat(wall, [(u + math.cos(i * 2 * math.pi / n) * r, z + math.sin(i * 2 * math.pi / n) * r) for i in range(n)], mat, out)


def rect(s, wall, u, z, w, h, mat, out):
    s.flat(wall, [(u - w / 2, z - h / 2), (u + w / 2, z - h / 2), (u + w / 2, z + h / 2), (u - w / 2, z + h / 2)], mat, out)


def window(s, wall, u, z, w, h):
    """A tall one in a brick wall: small panes in white bars, and a stone below and above."""
    for k in () if far() else (-1, 1):
        s.slab(wall, u, z + k * (h / 2 + .14), w + .4, .28, .14, "stone")
    rect(s, wall, u, z, w, h + (.5 if far() else 0), "stone" if far() else "white", .05)
    rect(s, wall, u, z, w - .16, h - .1, "glassdark", .08)
    if far():
        return
    rect(s, wall, u, z, .09, h, "white", .11)
    for i in (-1, 0, 1):
        rect(s, wall, u, z + i * h / 4, w, .08, "white", .11)


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters. The yard lies before it, to y = -15."""
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    back = (Vector((0, depth, 0)), Vector((0, 1, 0)))
    half, wide = width / 2, 5.0
    teeth = [-8.5 + i * wide for i in range(5)]
    first, top = teeth[0], WALL + RISE

    # the hall: one solid with the outline of a saw
    saw = [(first, 0), (half, 0), (half, WALL)]
    for a in reversed(teeth):
        saw += [(a + LEAN, top), (a, WALL)]
    m.prism(saw, 0, depth, "wall_brick")
    s.slab(front, (first + half) / 2, .3, half - first + .1, .6, .1, "stone")
    s.slab(right, 0, .3, depth + .1, .6, .1, "stone")
    out = Vector((-RISE, 0, LEAN)).normalized()
    for a in teeth:
        b = a + wide
        # its window: milky glass from end to end
        at = lambda y, t, lift: Vector((a + LEAN * t, y, WALL + RISE * t)) + out * lift
        pane = lambda y0, y1, t0, t1, mat, lift: m.face([at(y1, t0, lift), at(y0, t0, lift), at(y0, t1, lift), at(y1, t1, lift)], mat)
        pane(.1, depth - .1, .1, .96, "teal", .04)
        n = 4 if far() else 8
        step = (depth - .5) / n
        for i in range(n):
            pane(.25 + i * step + .09, .25 + (i + 1) * step - .09, .16, .9, "lamplight", .08)
        if not far():
            pane(.25, depth - .25, .5, .55, "teal", .11)
        q = [Vector(p) for p in ((b + .05, -.3, WALL), (b + .05, depth + .3, WALL), (a + LEAN - .3, depth + .3, top + .15), (a + LEAN - .3, -.3, top + .15))]
        tiles(s, q, .16, 1.4)
        # a white edge along the saw, to be seen from far down the road
        m.prism([(b + .05, WALL - .15), (b + .05, WALL + .3), (a + LEAN - .3, top + .45), (a + LEAN - .3, top - .02)], -.42, -.1, "white")
        m.prism([(a - .2, WALL), (a + .12, WALL), (a + LEAN + .1, top), (a + LEAN - .25, top + .1)], -.38, -.1, "white")
        # brick pillars between the teeth
        for u in (a, b) if b == half else (a,):
            s.slab(front, min(max(u, first + .3), half - .3), WALL / 2, .6, WALL, .22, "wall_brick")
            if far():
                continue
            s.slab(front, min(max(u, first + .3), half - .3), WALL + .1, .76, .24, .44, "stone")
        # a round opening in each gable. The first one is the clock
        u, z = a + 1.75, 6.05
        if a == first:
            disc(s, front, u, z + .05, .98, "wood_dark", .06)
            disc(s, front, u, z + .05, .84, "lamplight", .09)
            for turn, long, w in ((60, .46, .11), (-60, .66, .08)):
                c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
                s.flat(front, [(u + d * w, z + .05 - c * w), (u + c * long, z + .05 + d * long), (u - d * w, z + .05 + c * w)], "ink", .12)
            for i in () if far() else range(12):
                c, d = math.cos(i * math.pi / 6), math.sin(i * math.pi / 6)
                rect(s, front, u + c * .7, z + .05 + d * .7, .09, .09, "ink", .11)
        else:
            disc(s, front, u, z, .56, "stone", .05, 8 if far() else 12)
            disc(s, front, u, z, .42, "wood_dark", .08, 8 if far() else 12)
    for i, a in enumerate(teeth):
        if i == 1:
            continue
        for k in (-1, 1):
            window(s, front, a + wide / 2 + k * 1.1, 2.45, 1.25, 2.3)
    for u in (-4.6, 0, 4.6):
        window(s, right, u, 2.6, 1.4, 2.4)
    for a in teeth[1:]:
        window(s, back, -(a + wide / 2), 2.6, 1.6, 2.2)

    # the board between the pillars: its words come from the plan
    s.slab(front, 4.6, 4.5, 6.6, 1.16, .26, "yellow")
    s.slab(front, 4.6, 4.5, 6.4, .96, .3, "indigo")

    # where trucks load: the hall with its lamps on, looms in it, and a small roof over the opening
    c = teeth[1] + wide / 2
    s.slab(front, c, 2, 4.1, 4, .1, "gray")
    rect(s, front, c, 1.9, 3.7, 3.7, "lamplight", .13)
    for u, w, h in ((-1.25, .9, 1.25), (0, .9, 1.25), (1.25, .9, 1.25)):
        rect(s, front, c + u, .1 + h / 2, w, h, "indigo", .16)
        if not far():
            rect(s, front, c + u, 1.05, w - .2, .3, "pink", .19)
            for k in (-1, 1):
                rect(s, front, c + u + k * .34, 1.55, .08, .5, "indigo", .16)
    s.slab(front, c, 3.55, 3.9, .7, .24, "gray")
    s.slab(front, c, 4.2, 4.5, .16, 1.7, "roof_blue")

    # the office, low enough to leave the first window of the roof free
    x0, x1 = -half, first - .3
    c, w = (x0 + x1) / 2, x1 - x0
    m.box((c, 2.7, 1.65), (w, 5.4, 3.3), "wall_cream")
    m.box((c, 2.7, .25), (w + .12, 5.52, .5), "stone")
    for y0, k in ((-.5, 1), (5.9, -1)):
        e = [Vector(p) for p in ((c - k * (w / 2 + .2), y0, 3.1), (c + k * (w / 2 + .2), y0, 3.1), (c + k * (w / 2 + .2), 2.7, 4.6), (c - k * (w / 2 + .2), 2.7, 4.6))]
        tiles(s, e, .16, 1.1)
    for x, turn in ((x0, 1), (x1, -1)):
        p = [Vector((x, 5.4, 3.3)), Vector((x, 0, 3.3)), Vector((x, 2.7, 4.6))]
        m.face(p[::turn], "wall_cream")
    s.door(front, c + 2.1, 1.3, 2.1, "wood_dark", "glassdark")
    s.slab(front, c + 2.1, 2.65, 2.2, .12, .9, "roof_blue")
    for u in (c - 2.1, c):
        rect(s, front, u, 1.75, 1.7, 1.4, "wood_dark", .05)
        rect(s, front, u, 1.75, 1.5, 1.2, "glassdark", .08)
        rect(s, front, u, 1.75, .08, 1.3, "wood_dark", .11)
    rect(s, (Vector((x0, 2.7, 0)), Vector((-1, 0, 0))), 0, 1.8, 1.8, 1.2, "glassdark", .05)

    # the boiler house behind it, and the chimney: bricks, iron bands, a white collar
    m.box((c, 10, 2.1), (w, 7.4, 4.2), "wall_brick")
    m.box((c, 10, 4.3), (w + .3, 7.7, .24), "stone")
    for y in (-2, 1):
        window(s, (Vector((x0, 10, 0)), Vector((-1, 0, 0))), y, 2.2, 1.2, 1.9)
    x, y, seg = -13.2, 9.6, 7 if far() else 12
    r = lambda z: 1.3 - z * .022
    m.box((x, y, 4.9), (3.1, 3.1, 1.4), "wall_brick")
    m.box((x, y, 5.65), (3.3, 3.3, .2), "stone")
    m.cyl((x, y, 5), (x, y, 25), r(5), "wall_brick", seg=seg, r1=r(25))
    for z, h, mat, more in ((9.5, .2, "gray", .06), (13.5, .2, "gray", .06), (17.5, .2, "gray", .06), (20.6, 1.5, "white", .07), (24.3, 1.1, "white", .2)):
        if far() and mat == "gray":
            continue
        m.cyl((x, y, z), (x, y, z + h), r(z) + more, mat, "ink" if z > 24 else None, seg=seg)
    for a in (-1, 1):                                           # a red lamp on both sides of its top
        m.box((x + a * 1.05, y - .2, 25.55), (.36, .36, .5), "red")
    if not far():
        for k in (-.2, .2):                                     # the ladder
            m.box((x + k, y - 1.17, 15), (.06, .06, 19), "pole")

    # the wall along the road with its gate, open to the middle of the yard
    for a, b in ((-19.6, -5), (5, 19.6)):
        m.box(((a + b) / 2, -14.4, .65), (b - a, .3, 1.3), "wall_brick")
        m.box(((a + b) / 2, -14.4, 1.38), (b - a, .46, .16), "stone")
    for k in (-1, 1):
        m.box((k * 5, -14.4, 1.3), (.9, .9, 2.6), "wall_brick")
        m.box((k * 5, -14.4, 2.7), (1.15, 1.15, .22), "stone")
        m.box((k * 5, -14.4, 3.1), (.55, .55, .6), "lamplight")
        m.box((k * 5, -14.4, 3.45), (.7, .7, .1), "ink")
    for z in (.35, 1.65):                                       # the gate, rolled aside behind the wall
        m.box((9.6, -13.75, z), (8, .1, .12), "teal")
    for i in () if far() else range(14):
        m.box((5.75 + i * .59, -13.75, 1.0), (.07, .07, 1.3), "teal")
    # the hut of the gatekeeper
    m.box((-7.4, -12.6, 1.25), (2.2, 2.2, 2.5), "wall_cream")
    m.box((-7.4, -12.6, 2.6), (2.8, 2.8, .2), "roof_blue")
    for wall in ((Vector((-7.4, -13.7, 0)), Vector((0, -1, 0))), (Vector((-6.3, -12.6, 0)), Vector((1, 0, 0)))):
        rect(s, wall, 0, 1.6, 1.6, 1.0, "wood_dark", .03)
        rect(s, wall, 0, 1.6, 1.4, .8, "lamplight", .06)

    # what leaves and what is needed: bales of yarn on pallets, drums, and the small yellow truck that lifts them
    for x, high in ((8.4, 2), (10.2, 1), (12, 2)):
        if far():
            m.box((x, -2, high * .55), (1.35, 1.15, high * 1.1), "crate")
            continue
        m.box((x, -2, .1), (1.5, 1.3, .2), "wood")
        for i in range(high):
            m.box((x, -2, .75 + i * 1.05), (1.35 - i * .05, 1.15 - i * .05, 1.05), "crate")
            m.box((x, -2, .75 + i * 1.05), (.16, 1.2 - i * .05, 1.09), "pink")
    for i, mat in enumerate(("blue", "vermilion", "blue")):
        m.cyl((14.3 + i * .75, -1.0, 0), (14.3 + i * .75, -1.0, .95), .33, mat, seg=6 if far() else 10)
    x, y = 5.6, -3.4
    m.box((x + .2, y, .65), (1.5, 1.0, .7), "sunny")
    m.box((x, y, 1.72), (1.1, 1.0, .1), "sunny")
    if not far():
        m.box((x + .25, y, 1.1), (.5, .6, .3), "ink")
        for a in (-.5, .5):
            for b in (-.45, .45):
                m.box((x + a, y + b, 1.33), (.07, .07, .74), "ink")
            m.box((x - .85, y + a * .6, 1.15), (.1, .1, 2.0), "gray")
            m.box((x - 1.35, y + a * .6, .18), (.9, .12, .07), "gray")
            for b in (-.45, .45):
                m.cyl((x + .15 + a, y + b - .09, .27), (x + .15 + a, y + b + .09, .27), .27, "tire", seg=8)
    s.done()

    # the colors that wall and roof in factory.txt replace
    return {"wall_brick": 1, "roof_gray": 2}
