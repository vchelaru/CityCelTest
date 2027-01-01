"""grandinn: the largest inn of a post town, three blocks of lit wooden galleries under many eaves, after the Saigetsuro house of 1936 in Shibu Onsen, Nagano."""
import math

from mathutils import Vector

from japan import UP, Site, far, walls


def strip(s, wall, u, z, w, h, t, mat, out=0.0):
    """A slab without the faces that nobody sees: its front, and the two long sides."""
    o, n = wall
    right = UP.cross(n)
    at = lambda a, b, c: o + right * (u + a * w / 2) + UP * (z + b * h / 2) + n * (out + c * t)
    s.m.face([at(-1, -1, 1), at(1, -1, 1), at(1, 1, 1), at(-1, 1, 1)], mat)
    if h > w:
        s.m.face([at(1, -1, 1), at(1, -1, 0), at(1, 1, 0), at(1, 1, 1)], mat)
        s.m.face([at(-1, -1, 0), at(-1, -1, 1), at(-1, 1, 1), at(-1, 1, 0)], mat)
    else:
        s.m.face([at(-1, 1, 1), at(1, 1, 1), at(1, 1, 0), at(-1, 1, 0)], mat)
        s.m.face([at(-1, -1, 0), at(1, -1, 0), at(1, -1, 1), at(-1, -1, 1)], mat)


def tiles(s, q, thick, each, mat="roof_brown"):
    """A slope of a roof: q runs around it from its lower edge. With ribs down the slope, which are only two faces each."""
    t = UP * thick
    top = [p + t for p in q]
    s.m.face(top, mat)
    s.m.face(q[::-1], mat)
    s.m.face([q[0], q[1], top[1], top[0]], mat)
    if far():
        return
    for a, b in ((1, 2), (3, 0)):
        s.m.face([q[a], q[b], top[b], top[a]], mat)
    k = max(1, round((q[1] - q[0]).length / each))
    way = (q[1] - q[0]).normalized() * .09
    for i in range(k):
        f = (i + .5) / k
        a, b = top[0].lerp(top[1], f), top[3].lerp(top[2], f)
        up = UP * .1
        s.m.face([a - way, a + up, b + up, b - way], mat)
        s.m.face([a + up, a + way, b + way, b + up], mat)
        s.m.face([a - way, a + way, a + up], mat)


def eave(s, x0, x1, y0, y1, z, reach, left=True, right=True, drop=.5, lift=.4):
    """A tiled eave along the front and round its corners, which turn up."""
    low = z - drop
    at = lambda x, y, h: Vector((x, y, h))
    a, b = x0 + (1.2 if left else 0), x1 - (1.2 if right else 0)
    runs = [(at(a, y0 - reach, low), at(b, y0 - reach, low), at(b, y0, z), at(a, y0, z))]
    if left:
        tip = at(x0 - reach, y0 - reach, low + lift)
        runs += [(tip, at(a, y0 - reach, low), at(a, y0, z), at(x0, y0, z)), (at(x0 - reach, y0 + 1.2, low), tip, at(x0, y0, z), at(x0, y0 + 1.2, z)),
                 (at(x0 - reach, y1, low), at(x0 - reach, y0 + 1.2, low), at(x0, y0 + 1.2, z), at(x0, y1, z))]
    if right:
        tip = at(x1 + reach, y0 - reach, low + lift)
        runs += [(at(b, y0 - reach, low), tip, at(x1, y0, z), at(b, y0, z)), (tip, at(x1 + reach, y0 + 1.2, low), at(x1, y0 + 1.2, z), at(x1, y0, z)),
                 (at(x1 + reach, y0 + 1.2, low), at(x1 + reach, y1, low), at(x1, y1, z), at(x1, y0 + 1.2, z))]
    for q in runs:
        tiles(s, q, .17, 1.4)


def roof(s, x0, x1, y0, y1, z, rise, along, over=.4):
    """Two slopes with ribs, a ridge, and the triangles below them. along: the way of the ridge."""
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    L, S = ((x1 - x0) / 2, (y1 - y0) / 2) if along == "x" else ((y1 - y0) / 2, (x1 - x0) / 2)
    at = (lambda a, b, c: Vector((cx + a, cy + b, c))) if along == "x" else (lambda a, b, c: Vector((cx + b, cy - a, c)))
    for k in (-1, 1):
        s.m.face([at(k * L, -S * k, z), at(k * L, S * k, z), at(k * L, 0, z + rise)], "wall_cream")
    L += over
    for k in (-1, 1):
        q = [at(-L * k, -k * S, z), at(L * k, -k * S, z), at(L * k, 0, z + rise), at(-L * k, 0, z + rise)]
        tiles(s, q, .2, 1.4)
    s.m.cyl(at(-L - .1, 0, z + rise + .3), at(L + .1, 0, z + rise + .3), .24, "roof_brown", seg=4 if far() else 6)


def gallery(s, wall, span, z, bays, high=3.2, dark=(), fine=True):
    """A floor of guest rooms: paper windows with light behind them, between posts, over a railing. dark: the rooms whose guests are out."""
    if far() and not fine:
        bays //= 2
    step = span / bays
    pane = lambda u, w, mat, out, z0=.75, z1=2.55: s.flat(wall, [(u - w / 2, z + z0), (u + w / 2, z + z0), (u + w / 2, z + z1), (u - w / 2, z + z1)], mat, out)
    pane(0, span, "lamplight", .06)
    for i in range(bays):
        u = (i + .5 - bays / 2) * step
        if i in dark:
            pane(u, step, "glassdark", .12)
        for a in () if far() else (-.25, 0, .25) if fine else (0,):
            pane(u + a * step, .08, "wood", .17)
    for i in range(bays + 1):
        u = (i - bays / 2) * step
        if far():
            pane(u, .36, "wood_dark", .2)
        else:
            strip(s, wall, u, z + high / 2, .24, high, .24, "wood_dark")
    if far():
        pane(0, span, "wood_dark", .22, 2.55, 2.75)
        pane(0, span + .3, "wood_dark", .84, 0, .2)
        return pane(0, span + .3, "wood", .85, .84, 1.06)
    strip(s, wall, 0, z + .4, span, .7, .1, "wood")
    strip(s, wall, 0, z + 2.65, span, .2, .22, "wood_dark")
    # the gallery before them
    strip(s, wall, 0, z + .1, span + .3, .2, .85, "wood_dark")
    strip(s, wall, 0, z + 2.05, span, .1, .2, "wood_dark")
    for h in (.55, 1.0):
        strip(s, wall, 0, z + h, span + .3, .11, .11, "wood", .74)
    for i in range(0, 2 * bays + 1, 1 if fine else 2):
        pane((i / 2 - bays / 2) * step, .1, "wood", .83, .2, 1.0)


def window(s, wall, u, z, w, h):
    """One for the sides and the back: two faces and a bar."""
    for a, b, mat, out in ((w + .2, h + .2, "wood_dark", .07), (w, h, "glassdark", .14), (.1, h, "wood_dark", .21)):
        s.flat(wall, [(u - a / 2, z - b / 2), (u + a / 2, z - b / 2), (u + a / 2, z + b / 2), (u - a / 2, z + b / 2)], mat, out)


def lamp(s, c, r):
    """A paper lantern with black rings."""
    if far():
        s.m.box(c, (1.7 * r, 1.7 * r, 2.5 * r), "lamplight")
        return
    small = r < .4
    s.m.ball(c, r, "lamplight", 1.35, 4 if small else 5, 7 if small else 12)
    for d in (1,) if small else (-1, 1):
        s.m.cyl(c + UP * d * r * 1.2, c + UP * d * r * 1.5, r * .5, "black", seg=5 if small else 8)


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters."""
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    half, h, g = width / 2, 3.2, 4.0                            # a floor, and the ground floor
    t, back, set_ = 5.5, depth - 1, 1.2                         # half of the high block, its back, and how far the wings stand behind its front
    side = lambda x, y, n: (Vector((x, y, 0)), Vector((n, 0, 0)))

    # the ground floor, from end to end
    m.box((0, depth / 2, .2), (width + .4, depth + .4, .4), "stone")
    m.box((0, depth / 2, g / 2), (width, depth, g), "wall_cream")
    for wall, span in ((front, width), (left, depth), (right, depth)):
        strip(s, wall, 0, .9, span + .1, 1.0, .1, "wood")
        k = round(span / 3)
        for i in range(k + 1):
            u = (i / k - .5) * span
            if far():
                s.flat(wall, [(u - .17, 0), (u + .17, 0), (u + .17, g), (u - .17, g)], "wood_dark", .18)
            else:
                strip(s, wall, u, g / 2, .26, g, .18, "wood_dark")
    for a in (-1, 1):                                           # lattice windows beside the entrance
        s.slab(front, a * 8, 2.1, 5.6, 1.7, .06, "lamplight")
        n = 7 if far() else 15
        for i in range(n + 1):
            u = a * 8 + (i / n - .5) * 5.5
            s.flat(front, [(u - .08, 1.2), (u + .08, 1.2), (u + .08, 3), (u - .08, 3)], "wood_dark", .13)
        for y in (-3.5, 1.5):
            window(s, left if a < 0 else right, y, 2.3, 1.8, 1.2)
    eave(s, -half, half, 0, depth, g + .15, 1.5)

    # three blocks side by side, of four, three and two floors with the one below
    m.box((0, back / 2, g + 1.5 * h), (2 * t, back, 3 * h), "wall_cream")
    for x0, x1, floors, out, near, dark in ((-half + .4, -t, 2, left, True, ((2,), (0,))), (t, half - .4, 1, right, False, ((1,),))):
        w, x = x1 - x0, (x0 + x1) / 2
        m.box((x, (set_ + back) / 2, g + floors * h / 2), (w, back - set_, floors * h), "wall_cream")
        outer = side(x0 if near else x1, (set_ + back) / 2, -1 if near else 1)
        for i in range(floors):
            z = g + i * h
            gallery(s, (Vector((x, set_, 0)), Vector((0, -1, 0))), w, z, 4, dark=dark[i])
            gallery(s, outer, back - set_, z, 6, dark=(1, 4) if i else (3,), fine=False)
            eave(s, x0, x1, set_, back, z + h + .15, 1.3, near, not near)
        roof(s, x0, x1, set_, back, g + floors * h + .2, 2.3, "x")
    for i, dark in enumerate(((), (4,), (1,))):
        z = g + i * h
        gallery(s, front, 2 * t, z, 6, dark=dark)
        eave(s, -t, t, 0, back, z + h + .15, 1.5 if i == 2 else 1.1, i == 2, i > 0)
    for wall, floors in ((side(-t, back / 2, -1), (2,)), (side(t, back / 2, 1), (1, 2))):
        for i in floors:
            gallery(s, wall, back, g + i * h, 6, dark=(2,), fine=False)

    # its gable looks down the road, with a round window in it
    top = g + 3 * h + .2
    roof(s, -t, t, 0, back, top, 3.9, "y", .9)
    gable = (Vector((0, 0, 0)), Vector((0, -1, 0)))
    for a in (-1, 1):                                           # boards along its edges
        q = [(a * t, top - .25), (0, top + 3.65), (0, top + 4.1), (a * t, top + .2)]
        s.m.prism(q if a < 0 else q[::-1], -1.0, -.86, "wood_dark")
    disc = lambda r, mat, out, n=12 if far() else 20: s.flat(gable, [(math.cos(i * 2 * math.pi / n) * r, top + 1.5 + math.sin(i * 2 * math.pi / n) * r) for i in range(n)], mat, out)
    disc(1.22, "wood_dark", .06)
    disc(1.02, "lamplight", .13)
    for u in () if far() else (-.36, .36):
        s.slab(gable, u, top + 1.5, .1, 1.9, .05, "wood_dark", .15)
        s.slab(gable, 0, top + 1.5 + u, 1.9, .1, .05, "wood_dark", .15)

    # the entrance: as wide as the high block, under a deep porch on four posts, open to everybody who stops there
    s.slab(front, 0, 1.7, 7.8, 3.1, .22, "wood_dark")
    s.slab(front, 0, 1.6, 7.2, 2.8, .05, "lamplight", .22)
    for i in range(9):
        u = (i - 4) * .9
        s.flat(front, [(u - .06, .2), (u + .06, .2), (u + .06, 3), (u - .06, 3)], "wood_dark", .33)
    m.box((0, -1.3, .11), (10.4, 2.6, .22), "stone")
    for x in (-4.7, -2.9, 2.9, 4.7):
        m.box((x, -2.2, 1.9), (.34, .34, 3.8), "wood_dark")
    m.box((0, -2.2, 3.5), (10.2, .3, .5), "wood")
    eave(s, -4.9, 4.9, -1.8, 0, 4.5, .9, drop=.35)
    m.box((0, -.9, 4.55), (9.8, 1.8, .2), "roof_brown")
    porch = (Vector((0, -2.05, 0)), Vector((0, -1, 0)))
    board = (Vector((0, -2.35, 0)), Vector((0, -1, 0)))          # the name on it comes from the plan
    s.slab(board, 0, 5.25, 5.16, 1.41, .09, "yellow")
    s.slab(board, 0, 5.25, 5, 1.25, .13, "wood_dark")
    s.noren(porch, "ようこそ", 0, 2.8, 5.2, .95, "green", "white", .0)
    for x in (-3.8, 3.8):
        lamp(s, Vector((x, -2.15, 2.65)), .48)
        s.text(porch, "宿", x, 2.65, .46, .8, "red", .6, True, .48)
    for a in (-1, 1):                                           # smaller ones along the eave
        for i in () if far() else range(4):
            lamp(s, Vector((a * (6.4 + i * 1.6), -1.15, 3.15)), .27)
        # a lamp of paper and wood on each side of the way in
        x, y = a * 6.3, -2.0
        m.box((x, y, .3), (.9, .9, .6), "stone")
        m.box((x, y, 1.45), (.72, .72, 1.7), "lamplight")
        for dx in () if far() else (-.36, .36):
            for dy in (-.36, .36):
                m.box((x + dx, y + dy, 1.45), (.1, .1, 1.7), "wood_dark")
        m.box((x, y, 2.4), (1.15, 1.15, .22), "roof_brown")

    rear = (Vector((0, back, 0)), Vector((0, 1, 0)))
    for z in () if far() else (5.7, 8.9, 12.1):
        for u in (-3.5, 0, 3.5):
            window(s, rear, u, z, 1.8, 1.2)
    s.door((Vector((0, depth, 0)), Vector((0, 1, 0))), 6, 1.4, 2.1, "wood", "glassdark")
    s.done()

    # the colors that wall and roof in grandinn.txt replace
    return {"wall_cream": 1, "roof_brown": 2}
