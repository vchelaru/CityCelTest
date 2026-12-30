"""Pieces for the paddy valley of Countryside.cs, after photos that were only looked at: rice racks, woods and bamboo of Jike Furusato Village
(commons.wikimedia.org/wiki/File:寺家ふるさと村_-_panoramio_(6).jpg and (4), 寺家ふるさと村_切り通し_-_panoramio.jpg), the scarecrow of Oyama Senmaida
(commons.wikimedia.org/wiki/File:大山千枚田_-_panoramio.jpg) and the stakes and bench of Yokosawairi (www.yamakei-online.com/cl_record/detail.php?id=186828)."""
import math
import random

from mathutils import Vector

import bigcity
from japan import UP, Site, gable, gable_end, walls
from kit import Mesh


def trunks(seed):
    """Where the five trees of a piece stand: the same formula as Trunks in CityGen/Catalog.cs, where they are solid."""
    for i in range(5):
        a, r = i * 2 * math.pi / 5 + seed, 2.2 + 1.3 * ((i * 2 + seed) % 3) / 2
        yield r * math.cos(a), r * math.sin(a)


def blob(m, x, y, z, r, mat, turn, squash=1.0):
    """A ball of 20 triangles."""
    n = len(m.v)
    m.v += [(x, y, z + r * squash), (x, y, z - r * squash)]
    for i in range(5):
        a = i * 2 * math.pi / 5 + turn
        m.v += [(x + .87 * r * math.cos(a), y + .87 * r * math.sin(a), z + s * .5 * r * squash) for s in (1, -1)]
    for i in range(5):
        p, q = n + 2 + 2 * i, n + 2 + 2 * ((i + 1) % 5)
        m._f((n, p, q), mat, True)
        m._f((p, p + 1, q + 1, q), mat, True)
        m._f((p + 1, n + 1, q + 1), mat, True)


def spike(m, x, y, high, r):
    """A trunk of three triangles, up into the crown."""
    n = len(m.v)
    m.v += [(x + r * math.cos(a), y + r * math.sin(a), DEEP) for a in (0, 2.1, 4.2)] + [(x, y, high)]
    for i in range(3):
        m._f((n + i, n + (i + 1) % 3, n + 3), "trunk", True)


def hood(m, x, y, z, r, high, seg):
    """A cone with a flat underside. Each side has a tip of its own: a shared one would face up, and the sides that are turned away from the sun would be half in its light."""
    n = len(m.v)
    ring = [(x + r * math.cos(i * 2 * math.pi / seg), y + r * math.sin(i * 2 * math.pi / seg), z) for i in range(seg)]
    m.v += ring + ring + [(x, y, high)] * seg
    for i in range(seg):
        m._f((n + i, n + (i + 1) % seg, n + 2 * seg + i), "cedar", True)
    m._f(tuple(range(n + 2 * seg - 1, n + seg - 1, -1)), "cedar")


DEEP = -1.8                          # how far trunks go into the ground, because it is not as even as a piece


def woods(name, seed, far=0):
    """
    Broad round trees that grow into each other. Thousands of them stand on a hill, so there are two lighter ones, both without an outline. far 1: the same three balls, each of 20
    triangles, a little larger because its corners would else lie on the ball and its faces inside. far 2: each of 8.
    """
    random.seed(seed * 17)
    m = Mesh()
    for i, (x, y) in enumerate(trunks(seed)):
        k = random.uniform(2.3, 3.1)
        if far:
            spike(m, x, y, 2.6 * k, .3)
        else:
            m.cyl((x, y, DEEP), (x, y, 2.0 * k), .22, "trunk", seg=6, r1=.14)
        for j in range(3):
            b, o = j * 2.1 + i, .62 * k if j else 0
            at, r = (x + o * math.cos(b), y + o * math.sin(b), (2.35 - .25 * j if j else 2.95) * k), (.82 if j else .9) * k
            if far == 2:
                bigcity.bead(m, at, r, "leaf", .85, b)
            elif far:
                blob(m, *at, r * 1.09, "leaf", b, .85)
            else:
                m.ball(at, r, "leaf", .85, 6, 9)
    m.build(name, "distance" if far else "trees")


def cedars(name, far=0):
    """Planted cedars: dark, narrow, straight. far: as woods."""
    random.seed(5)
    m = Mesh()
    for x, y in trunks(3):
        h = random.uniform(11, 14.5)
        if far:
            spike(m, x, y, h * .5, .3)
        else:
            m.cyl((x, y, DEEP), (x, y, h * .5), .2, "trunk", seg=6, r1=.12)
        if far == 2:
            hood(m, x, y, h * .2, 2.0, h * 1.04, 5)
            continue
        z = h * .2
        for i in range(4):
            r, top = 2.05 - .4 * i, z + h * .36
            if far:
                hood(m, x, y, z, r * 1.06, min(z + h * .56, h * 1.01), 5)
            else:
                m.cyl((x, y, z), (x, y, min(top, h)), r, "cedar", seg=9, r1=.12 if i == 3 else r * .38)
            z += h * .19
    m.build(name, "distance" if far else "trees")


def bamboo(name):
    """A clump of culms that lean outward, with light leaves at their tops."""
    random.seed(9)
    m = Mesh()
    for i in range(15):
        a, r = i * 2.4, .5 + .85 * math.sqrt(i)
        x, y, h = r * math.cos(a), r * math.sin(a), random.uniform(7.5, 10.5)
        lean = Vector((math.cos(a), math.sin(a), 0)) * random.uniform(.4, 1.3)
        foot, middle, top = Vector((x, y, -.6)), Vector((x, y, h * .6)) + lean * .35, Vector((x, y, h)) + lean
        m.cyl(foot, middle, .065, "culm", seg=5)
        m.cyl(middle, top, .05, "culm", seg=5, r1=.02)
        for f, s in ((.62, .75), (.85, .95), (1.0, .7)):
            p = foot.lerp(top, f)
            m.ball((p.x + random.uniform(-.3, .3), p.y + random.uniform(-.3, .3), p.z), s, "bamboo", 1.25, 5, 7)
    m.build(name, "trees")


def hasa(name):
    """A rack for drying rice: legs of bamboo crossed at the top, a long pole on them, and sheaves hung over it."""
    random.seed(3)
    m = Mesh()
    top = 1.75
    for x in (-2.7, 0, 2.7):
        for s in (-1, 1):
            m.cyl((x, s * .75, -.15), (x + .05 * s, -s * .14, top + .28), .04, "culm", seg=5)
    m.cyl((-3.15, 0, top), (3.15, 0, top), .05, "culm", seg=6)
    n = 17
    for i in range(n):
        x = -2.9 + 5.8 * i / (n - 1)
        for s in (-1, 1):                    # half of the sheaf on each side
            low, w = .62 + random.uniform(-.06, .06), .19
            m.hexa([(x - w, s * .36 - .13, low), (x + w, s * .36 - .13, low), (x + w, s * .36 + .13, low), (x - w, s * .36 + .13, low)],
                   [(x - .10, s * .07 - .07, top + .1), (x + .10, s * .07 - .07, top + .1), (x + .10, s * .07 + .07, top + .1), (x - .10, s * .07 + .07, top + .1)], "straw")
    m.build(name, "props")


def rows(name, mat, height, base, lean=0.0, size=2.0):
    """A square of paddy, planted in rows along X: tufts of three blades."""
    random.seed(4)
    m = Mesh()
    n = 6
    for j in range(n):
        y = -size / 2 + size * (j + .5) / n
        for i in range(n):
            x = -size / 2 + size * (i + .5 + (.5 if j % 2 else 0)) / n
            h = height * random.uniform(.85, 1.1)
            for a in (.3, 1.35, 2.4):
                dx, dy = math.cos(a + i) * base, math.sin(a + i) * base
                m.face([(x - dx * .45, y - dy * .45, -.03), (x + dx * .45, y + dy * .45, -.03), (x + dx + lean * h, y + dy, h), (x - dx + lean * h, y - dy, h)], mat)
                m.face([(x - dx + lean * h, y - dy, h), (x + dx + lean * h, y + dy, h), (x + dx * .45, y + dy * .45, -.03), (x - dx * .45, y - dy * .45, -.03)], mat)
    m.build(name, "towers")


def ripe(name):
    """Ripe rice stands closed like a mat: ridges whose tops hang over."""
    random.seed(6)
    m = Mesh()
    n, k = 5, 8
    for j in range(n):
        y0 = -1 + 2 * j / n
        top = [(-1 + 2 * i / k, y0 + .2 + random.uniform(-.05, .05), .55 + random.uniform(-.05, .07)) for i in range(k + 1)]
        for i in range(k):
            (x0, a, z0), (x1, b, z1) = top[i], top[i + 1]
            m.face([(x0, y0, .3), (x1, y0, .3), (x1, b, z1), (x0, a, z0)], "wheat")
            m.face([(x1, y0 + .4, .3), (x0, y0 + .4, .3), (x0, a, z0), (x1, b, z1)], "wheat")
    for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
        m.face([(*a, -.05), (*b, -.05), (*b, .3), (*a, .3)], "rice")
    m.build(name, "towers")


def scarecrow(name):
    """Arms out on a pole: straw hat, white face with a grin, gray clothes, red vest, white scarf."""
    m = Mesh()
    m.cyl((0, 0, -.2), (0, 0, 1.5), .035, "wood", seg=6)
    m.cyl((-.8, 0, 1.22), (.8, 0, 1.22), .03, "wood", seg=6)
    m.cyl((0, 0, .5), (0, 0, 1.3), .27, "gray", seg=10, r1=.17)
    m.cyl((0, 0, .72), (0, 0, 1.31), .265, "red", seg=10, r1=.2)
    for s in (-1, 1):
        m.cyl((s * .12, 0, 1.22), (s * .66, 0, 1.2), .1, "gray", seg=8, r1=.12)
        m.ball((s * .75, 0, 1.21), .07, "white", 1, 5, 7)
    m.cyl((0, 0, 1.28), (0, 0, 1.38), .16, "white", seg=10)
    m.ball((0, 0, 1.54), .19, "white", 1.05, 8, 12)
    for s in (-1, 1):
        m.box((s * .07, -.182, 1.58), (.035, .02, .06), "black")
    for i in range(5):
        a = (i - 2) * .32
        m.box((math.sin(a) * .1, -.178, 1.485 - .035 * math.cos(a) + .01), (.045, .02, .018), "black")
    m.cyl((0, 0, 1.64), (0, 0, 1.67), .36, "straw", seg=14, r1=.33)
    m.cyl((0, 0, 1.67), (0, 0, 1.86), .2, "straw", seg=12, r1=.11)
    m.build(name, "props")


def hokora(name):
    """A small roadside shrine: a wooden house as tall as a child on a stone foot, with a rope and an offering."""
    s = Site(name, (0, 0, 0))
    s.m.box((0, .45, .1), (1.3, 1.2, .5), "stone")
    s.m.box((0, .5, .45), (.95, .85, .2), "stone")
    s.m.box((0, .5, .92), (.72, .62, .75), "wood")
    F, _, _ = walls(.72, .62)
    F = (Vector((0, .19, 0)), F[1])
    s.slab(F, 0, .9, .46, .56, .02, "wood_dark")
    for a in (-.38, .38):
        s.m.box((a, .1, .9), (.07, .07, .75), "wood_dark")
    for side in (-1, 1):
        s.m.hexa([(side * .62, -.15, 1.2), (side * .62, 1.1, 1.2), (0, 1.1, 1.62), (0, -.15, 1.62)][::side],
                 [(side * .64, -.17, 1.27), (side * .64, 1.12, 1.27), (0, 1.12, 1.7), (0, -.17, 1.7)][::side], "roof_brown")
    s.m.cyl((-.36, .06, 1.2), (.36, .06, 1.2), .045, "straw", seg=6)
    for a in (-.2, 0, .2):
        s.m.box((a, .04, 1.08), (.08, .015, .16), "white")
    for a in (-.3, .3):
        s.m.cyl((a, .0, .35), (a, .0, .52), .05, "white", seg=8)
        s.m.ball((a, 0, .6), .1, "leaf", 1, 5, 7)
    s.done()


def shed(name):
    """A small shed of dark boards with a tin roof that slopes to the back, and firewood in front."""
    s = Site(name, (0, 0, 0))
    F, L, R = walls(5, 4)
    m = s.m
    m.box((0, 2, 1.1), (5, 4, 2.4), "wood_dark")
    m.hexa([(-2.8, -.5, 2.75), (2.8, -.5, 2.75), (2.8, 4.4, 2.15), (-2.8, 4.4, 2.15)], [(-2.8, -.5, 2.87), (2.8, -.5, 2.87), (2.8, 4.4, 2.27), (-2.8, 4.4, 2.27)], "roof_gray")
    m.hexa([(-2.5, 0, 2.3), (2.5, 0, 2.3), (2.5, 4, 2.2), (-2.5, 4, 2.2)], [(-2.5, 0, 2.7), (2.5, 0, 2.7), (2.5, 4, 2.21), (-2.5, 4, 2.21)], "wood_dark")
    for i in range(9):
        s.slab(F, -2.3 + i * .575, 1.1, .05, 2.4, .03, "wood")
    s.slab(F, .9, 1.05, 1.9, 2.0, .05, "wood")
    for side in (L, R):
        for z in (.7, 1.6):
            s.slab(side, 0, z, 3.9, .07, .03, "wood")
    for i in range(12):
        m.cyl((-2.2 + .26 * (i % 6) + .06, -.55, .14 + .24 * (i // 6)), (-2.2 + .26 * (i % 6) + .06, -.02, .14 + .24 * (i // 6)), .12, "trunk", cap="crate", seg=7)
    m.box((-1.5, -.3, .72), (1.8, .75, .05), "blue")
    s.done()


def woodpole(name):
    """An old wooden utility pole with one short arm."""
    m = Mesh()
    m.cyl((0, 0, -.4), (0, 0, 7.5), .15, "wood", seg=8, r1=.11)
    m.box((0, 0, 7.05), (1.3, .1, .1), "wood_dark")
    for x in (-.55, .55):
        m.cyl((x, 0, 7.1), (x, 0, 7.24), .05, "white", seg=6)
    m.cyl((0, -.12, 6.2), (0, -.2, 6.2), .05, "white", seg=6)
    m.cyl((0, 0, 1.7), (0, 0, 2.1), .15, "chrome", seg=8, r1=.147)
    m.build(name, "props")


def stakes(name):
    """Two low stakes with a rope through them, 6 m from one piece to the next."""
    m = Mesh()
    for x in (-1.5, 1.5):
        m.cyl((x, 0, -.2), (x, 0, .75), .06, "wood", seg=7)
        for a, b in ((-1.5, -.75), (-.75, 0), (0, .75), (.75, 1.5)):
            z = lambda u: .6 - .13 * (1 - (u / 1.5) ** 2)
            m.cyl((x + a, 0, z(a)), (x + b, 0, z(b)), .018, "straw", seg=4)
    m.build(name, "props")


def susuki(name):
    """Silver grass: long blades that bend outward, and pale plumes above them."""
    random.seed(8)
    m = Mesh()
    for i in range(15):
        a, r = i * 2.4, random.uniform(.25, .6)
        d, c = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0)) * .035
        h = random.uniform(.7, 1.1)
        p, q, t = d * .06 - UP * .05, d * r * .5 + UP * h * .75, d * r * 1.3 + UP * h * .8
        for s in (1, -1):
            m.face([p - c * s, p + c * s, q + c * s, q - c * s], "verge")
            m.face([q - c * s, q + c * s, t], "verge")
    for i in range(8):
        a = i * 2.4
        d = Vector((math.cos(a), math.sin(a), 0))
        t = d * random.uniform(.15, .45) + UP * random.uniform(1.0, 1.35)
        m.cyl(d * .05, t, .012, "straw", seg=4)
        m.cyl(t - d * .02, t + d * .13 + UP * .24, .028, "sand", seg=5, r1=.006)
    m.build(name, "towers")


def bench(name):
    """Half a log on two short ones."""
    m = Mesh()
    m.box((0, 0, .42), (1.6, .36, .1), "wood")
    for x in (-.55, .55):
        m.cyl((x, -.17, .18), (x, .17, .18), .19, "wood_dark", cap="crate", seg=9)
    m.build(name, "props")


# ---------------------------------------------------------------- things on open ground, see LandThings.cs. far: fewer and wider parts, without an outline
def bent(m, x, y, way, high, reach, wide, mat, parts=4):
    """A long blade that bends over to one side, seen from both."""
    way = Vector(way).normalized()
    side = Vector((-way.y, way.x, 0))
    row = []
    for k in range(parts + 1):
        t = k / parts
        at = Vector((x, y, -.1)) + way * reach * t * t + UP * (high * (t * 1.18 - .18 * t ** 3) + .1 * t)
        row.append((at, side * wide * ((1 - t) ** .7 if k else .8)))
    for (a, w), (b, u) in zip(row, row[1:]):
        for s in (1, -1):
            m.face([a - w * s, a + w * s, b] if b is row[-1][0] else [a - w * s, a + w * s, b + u * s, b - u * s], mat)


def tuft(name, far=0):
    """Longer grass, light, that leans to one side."""
    random.seed(3)
    m = Mesh()
    for i in range(6 if far else 18):
        a, r = i * 2.4, (.25 if far else .13) * math.sqrt(i)
        bent(m, r * math.cos(a) * 1.5, r * math.sin(a), (math.cos(a) * .55 + .75, math.sin(a) * .55 + .2, 0), random.uniform(.38, .72), random.uniform(.2, .42),
             .16 if far else .075, ("rice", "rice", "bamboo", "verge")[i % 4], 2 if far else 4)
    m.build(name, "grass")


def pampas(name, far=0):
    """Silver grass: long bent blades, and pale plumes that all lean the same way."""
    random.seed(9)
    m = Mesh()
    for i in range(7 if far else 20):
        a = i * 2.4
        bent(m, .1 * math.cos(a), .1 * math.sin(a), (math.cos(a) * .7 + .5, math.sin(a) * .7 + .1, 0), random.uniform(.65, 1.1), random.uniform(.35, .75),
             .13 if far else .065, ("rice", "verge", "bamboo")[i % 3], 2 if far else 4)
    for i in range(5 if far else 8):
        a = i * 2.4
        t = Vector((math.cos(a) * .3 + .22, math.sin(a) * .3, random.uniform(1.15, 1.6)))
        a1, a2 = t + Vector((.07, .01, .2)), t + Vector((.24, .04, .38))
        if far:
            m.cyl(t - UP * .05, a2, .1, "sand", seg=3, r1=.03)
            continue
        m.cyl((.05 * math.cos(a), .05 * math.sin(a), 0), t, .022, "straw", seg=4)
        m.cyl(t - UP * .03, a1, .03, "sand", seg=6, r1=.07)
        m.cyl(a1, a2, .07, "sand", seg=6, r1=.008)
    m.build(name, "grass")


def flowers(name, mat, heart, far=0):
    """Wildflowers in a clump of low grass: many small heads that look to all sides, so that a clump is a spot of color from a car."""
    random.seed(12)
    m = Mesh()
    for i in range(12 if far else 40):
        a, r = i * 2.4, (.38 if far else .21) * math.sqrt(i)
        x, y, h = r * math.cos(a), r * math.sin(a), random.uniform(.26, .5)
        d, c = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        if i % (2 if far else 3) == 0:
            bent(m, x, y, d, h * .95, .24, .12 if far else .055, "rice" if i % 2 else "bamboo", 2)
        top, k = Vector((x, y, h + .03)) + d * .1, .2 if far else random.uniform(.085, .125)
        lean = Vector((d.x * .9, d.y * .9, 1)).normalized()
        u = lean.cross(c).normalized()
        n = 4 if far else 5
        head = [top + (u * math.cos(q * math.tau / n) + c * math.sin(q * math.tau / n)) * k for q in range(n)]
        m.face(head, mat)
        m.face(head[::-1], mat)
        if not far:
            m.face([top + lean * .015 + (p - top) * .36 for p in head], heart)
    m.build(name, "grass")


def reeds(name, far=0):
    """Tall green reeds with brown heads, in a bent row."""
    random.seed(6)
    m = Mesh()
    for i in range(7 if far else 18):
        x = -1.5 + i * (.45 if far else .18)
        y, a, h = .35 * math.sin(x * 3.5) + random.uniform(-.2, .2), i * 2.4, random.uniform(1.2, 1.9)
        bent(m, x, y, (math.cos(a) + .4, math.sin(a), 0), h, .3, .11 if far else .055, "field" if i % 2 else "verge", 2 if far else 3)
        if i % 3 == 0:
            if not far:
                m.cyl((x, y, 0), (x, y, h + .1), .02, "verge", seg=4)
            m.cyl((x, y, h + .05), (x, y, h + .5), .09 if far else .065, "roof_brown", seg=3 if far else 6)
    m.build(name, "grass")


def rocks(name, far=0):
    """Field stones with flat faces. The game knows where the two larger ones are: Solids in CityGen/Catalog.cs."""
    m = Mesh()
    for x, y, r, high, mat, seed in ((0, 0, .85, .8, "stone", 1), (1.15, .4, .5, .45, "stone", 2), (-.45, 1.1, .33, .26, "ballast", 5)):
        random.seed(seed)
        n = 7
        rings = [[(x + r * k * random.uniform(.85, 1.1) * math.cos(i * 2 * math.pi / n + z), y + r * k * random.uniform(.85, 1.1) * math.sin(i * 2 * math.pi / n + z), z * random.uniform(.93, 1.05))
                  for i in range(n)] for z, k in ((-.5, 1.0), (high * .45, 1.05), (high * .85, .68))]
        for a, b in zip(rings, rings[1:]):
            for i in range(n):
                j = (i + 1) % n
                m.face([a[i], a[j], b[j], b[i]], mat)
        for i in range(n):
            m.face([rings[-1][i], rings[-1][(i + 1) % n], (x, y, high)], mat)
    m.build(name, "distance" if far else "props")


def skerry(name, far=0):
    """Rocks in the sea with a flat ring of foam around them. Solids in CityGen/Catalog.cs."""
    m = Mesh()
    for x, y, r, high, seed in ((0, 0, 1.9, 1.9, 3), (2.3, .8, 1.1, .9, 4)) + (() if far else ((-1.6, 1.5, .8, .5, 8),)):
        random.seed(seed)
        n = 7
        rings = [[(x + r * k * random.uniform(.85, 1.1) * math.cos(i * 2 * math.pi / n + z), y + r * k * random.uniform(.85, 1.1) * math.sin(i * 2 * math.pi / n + z), z * random.uniform(.93, 1.05))
                  for i in range(n)] for z, k in ((-.5, 1.0), (high * .45, 1.05), (high * .85, .68))]
        for a, b in zip(rings, rings[1:]):
            for i in range(n):
                j = (i + 1) % n
                m.face([a[i], a[j], b[j], b[i]], "ballast")
        for i in range(n):
            m.face([rings[-1][i], rings[-1][(i + 1) % n], (x, y, high)], "ballast")
    random.seed(4)
    n = 13 if far else 26
    m.face([(.3 + (3.0 + .5 * math.sin(3 * a) + random.uniform(-.2, .2)) * math.cos(a), .5 + (2.3 + .4 * math.cos(2 * a) + random.uniform(-.2, .2)) * math.sin(a), .1) for a in (i * 2 * math.pi / n for i in range(n))], "white")
    m.build(name, "distance" if far else "props")


def buoy(name, far=0):
    m = Mesh()
    n = 6 if far else 12
    m.cyl((0, 0, -.5), (0, 0, .5), .75, "vermilion", seg=n)
    m.cyl((0, 0, .5), (0, 0, 1.9), .42, "vermilion", seg=n, r1=.16)
    if not far:
        m.cyl((0, 0, 1.05), (0, 0, 1.35), .34, "white", seg=n, r1=.28)
        m.ball((0, 0, 2.05), .2, "yellow", 1, 5, 8)
    m.build(name, "distance" if far else "props")


def floats(name, far=0):
    """A line of fishing floats."""
    m = Mesh()
    for i in range(7):
        m.ball((i * 3 - 9, .8 * math.sin(i * .9), .05), .32, "orange" if i % 3 else "white", 1, *((3, 5) if far else (5, 8)))
    m.build(name, "distance" if far else "props")


def trawler(name, far=0):
    """The fishing boat of the harbor, out at sea."""
    import hubs
    if not far:
        hubs.boat(name)
        return
    m = Mesh()
    hubs.hull(m, 9, 2.8, 1.9, "white", "blue")
    m.box((-1.4, 0, 2.1), (2.6, 1.7, 1.9), "white")
    m.box((-1.4, 0, 3.15), (3.0, 2.0, .2), "vermilion")
    m.build(name, "distance")


def shrub(name, far=0):
    m = Mesh()
    for x, y, r in ((0, 0, .85), (.85, .3, .6), (-.6, .55, .55)):
        m.ball((x, y, r * .5), r, "leaf", .8, 5, 8)
    m.build(name, "distance" if far else "trees")


def driftwood(name, far=0):
    """A pale trunk that the sea left, with two stumps of branches."""
    m = Mesh()
    n = 5 if far else 8
    m.cyl((-1.9, 0, .16), (0, .12, .24), .24, "straw", cap="wood", seg=n, r1=.29)
    m.cyl((0, .12, .24), (1.9, -.3, .34), .29, "straw", seg=n, r1=.13)
    m.cyl((.5, .02, .3), (1.05, .65, .85), .13, "straw", cap="wood", seg=n - 2, r1=.07)
    if not far:
        m.cyl((-.6, .05, .25), (-1.0, -.6, .55), .11, "straw", cap="wood", seg=6, r1=.06)
    m.build(name, "distance" if far else "towers")


def rowboat(name, far=0):
    """A small open boat, pulled up on the sand, where it leans to one side."""
    import hubs
    m = Mesh()
    hubs.hull(m, 4.6, 1.7, .85, "white", "teal", -.12)
    if not far:
        for x in (-1.2, .3):
            m.box((x, 0, .77), (.32, 1.45, .06), "crate")
    s, c = math.sin(.2), math.cos(.2)
    m.v = [(x, y * c - z * s, y * s + z * c) for x, y, z in m.v]
    m.build(name, "distance" if far else "props")


def fence(name, far=0):
    """Weathered posts with two rails, 6 m from one piece to the next."""
    m = Mesh()
    for x in (-2, 0, 2):
        if far:
            m.box((x, 0, .3), (.2, .2, 1.4), "wood")
        else:
            m.cyl((x, 0, -.8), (x, 0, 1.0), .09, "wood", seg=7)
    for z in (.45, .8):
        if far:
            m.box((0, 0, z), (6, .08, .16), "wood")
        else:
            m.cyl((-3, 0, z), (3, 0, z), .055, "wood", seg=6)
    m.build(name, "distance" if far else "towers")
