"""The freight train of the 1990s: a diesel locomotive with its cab in the middle, and flat wagons with 12-foot containers. Along X, with the rails at z = .24, as japan.train."""
from mathutils import Vector

from japan import UP, Site
from kit import Mesh

RAIL = .24
# what each of the three wagons carries, by its places from -X. None: an empty place
LOADS = (("teal", "teal", "vermilion", "teal", "vermilion"), ("vermilion", "indigo", "teal", None, "teal"), ("vermilion", None, None, "teal", "vermilion"))


def side(way, off):
    """The wall of a side: way is 1 to +Y."""
    return Vector((0, way * off, 0)), Vector((0, way, 0))


def end(way, off):
    return Vector((way * off, 0, 0)), Vector((way, 0, 0))


def bogie(m, x, wide=2.6, apart=.9, r=.43):
    """Two axles in their frame. Only the lower half of the wheels is free of it."""
    for a in (-apart, apart):
        m.cyl((x + a, -1.0, RAIL + r), (x + a, -.84, RAIL + r), r, "tyre", seg=14)
        m.cyl((x + a, .84, RAIL + r), (x + a, 1.0, RAIL + r), r, "tyre", seg=14)
    for y in (-1.08, 1.08):
        m.box((x, y, RAIL + r + .06), (2 * apart + wide - 1.5, .16, .26), "black")
        for a in (-apart, apart):
            m.box((x + a, y * 1.06, RAIL + r + .02), (.34, .16, .34), "gray")            # the box of the bearing
    m.box((x, 0, RAIL + r + .1), (.7, 2.0, .3), "black")


def coupler(m, x, way, to):
    """From x up to nearly the end of the car's place in the train, where that of the next one is. to: how far that is from the middle."""
    a, b = x - way * .1, way * (to - .01)
    m.box(((a + b) / 2, 0, .92), (abs(b - a), .26, .28), "black")


def hull(m, x0, x1, half, z0, z1, cut, paint, roof):
    """A box along X whose upper edges are cut off."""
    ring = [(-half, z0), (half, z0), (half, z1 - cut), (half - cut, z1), (-half + cut, z1), (-half, z1 - cut)]
    i = len(m.v)
    m.v += [(x0, y, z) for y, z in ring] + [(x1, y, z) for y, z in ring]
    m._f([i + j for j in range(5, -1, -1)], paint)
    m._f([i + 6 + j for j in range(6)], paint)
    for a in range(6):
        b = (a + 1) % 6
        m._f((i + a, i + b, i + 6 + b, i + 6 + a), roof if a in (2, 3, 4) else paint)


def locomotive(name):
    """17.5 m long, the same from both ends."""
    s = Site(name, (0, 0, 0), "buildings")
    m = s.m
    paint, band, deck, long, cab, hood = "vermilion", "white", 1.22, 8.3, 1.65, 1.02
    # the frame, with the walkway around the hoods, and what hangs below it
    m.box((0, 0, deck - .1), (2 * long, 2.74, .2), "black")
    m.box((0, 0, deck - .32), (2 * long - 1.2, 1.9, .26), "black")
    for y in (-1, 1):
        s.slab(side(y, 1.37), 0, deck - .1, 2 * long, .1, .02, band)
        for x in (-2.75, 2.75):
            m.box((x, y * .98, .72), (1.5, .62, .56), "gray")                            # fuel
    for x in (-5.5, 0, 5.5):
        bogie(m, x, apart=1.0 if x else .8)
    # the cab
    hull(m, -cab, cab, 1.37, deck, 3.78, .36, paint, "gray")
    for y in (-1, 1):
        wall = side(y, 1.37)
        s.slab(wall, 0, 1.95, 2 * cab, .34, .02, band)
        s.window(wall, -.55 * y, 2.85, 1.5, .78, "chrome", 2)
        s.slab(wall, 1.05 * y, 2.3, .74, 1.95, .03, paint)                               # door
        s.slab(wall, 1.05 * y, 1.95, .74, .34, .035, band)
        s.slab(wall, 1.05 * y, 2.85, .46, .7, .02, "glassdark", .03)
        for a in (-.47, .47):
            s.slab(wall, (1.05 + a) * y, 2.2, .04, 1.5, .03, "chrome", .05)
    for x in (-1, 1):
        for u in (-1.02, 1.02):                                                          # beside the hood, and over it
            s.slab(end(x, cab), u * .98, 2.86, .5, .74, .03, "glassdark")
        for u in (-.42, .42):
            s.slab(end(x, cab), u, 3.24, .7, .34, .03, "glassdark")
    for x in (-1, 1):
        a, b = sorted((x * cab, x * 7.75))
        hull(m, a, b, hood, deck, 2.92, .24, paint, "gray")
        front = end(x, 7.75)
        for y in (-1, 1):
            wall = side(y, hood)
            for u, w in ((4.03, 4.76), (7.6, .3)):                                       # up to the radiator and behind it
                s.slab(wall, x * y * -u, 1.95, w, .34, .02, band)
            for k in range(4):                                                           # doors of the engine, with their slots
                u = x * y * -(2.55 + k * 1.05)
                s.slab(wall, u, 2.38, .86, .42, .03, paint)
                for j in range(3):
                    s.slab(wall, u, 2.26 + j * .12, .66, .04, .02, "black", .03)
            s.slab(wall, x * y * -6.95, 2.2, .95, .95, .03, "black")                     # radiator
            for j in range(4):
                s.slab(wall, x * y * -6.95, 1.84 + j * .24, .95, .06, .03, "gray", .03)
        s.slab(front, 0, 1.95, 2 * hood, .34, .02, band)
        for u in (-.56, .56):
            m.cyl((x * 7.74, u, 2.52), (x * 7.86, u, 2.52), .18, "chrome", seg=14)
            m.cyl((x * 7.86, u, 2.52), (x * 7.88, u, 2.52), .13, "yellow", seg=14)
            s.slab(end(x, long), u * 1.75, 1.13, .24, .15, .04, "taillight")
        s.sign(front, "107", 0, 1.95, .8, .3, "black", "white", .04)
        # on the hood: the fan of the radiator and the exhaust
        m.cyl((x * 6.5, 0, 2.9), (x * 6.5, 0, 3.02), .62, "gray", cap="black", seg=18)
        m.box((x * 6.5, 0, 3.03), (1.2, .08, .04), "gray")
        m.box((x * 3.1, 0, 3.02), (.7, .5, .24), "black")
        m.box((x * 4.6, 0, 2.95), (1.3, .9, .1), "gray")
        # the end: buffer beam, steps, plow, rails to hold on to
        m.box((x * (long + .06), 0, .98), (.12, 2.6, .34), paint)
        coupler(m, x * (long + .12), x, 9)
        m.hexa([(x * long - .05, -1.15, .34), (x * long + .05, -1.15, .34), (x * long + .05, 1.15, .34), (x * long - .05, 1.15, .34)],
               [(x * long - .05, -1.3, .8), (x * long + .05, -1.3, .8), (x * long + .05, 1.3, .8), (x * long - .05, 1.3, .8)], "black")
        for y in (-1, 1):
            for z in (.45, .78):
                m.box((x * (long - .35), y * 1.3, z), (.5, .22, .05), "gray")
            for px in (long - .58, long - .12):                                          # what the steps hang on
                m.box((x * px, y * 1.3, .76), (.04, .2, .64), "black")
            posts = [(long - .05, .5), (long - .05, 1.3), (6.3, 1.3), (4.1, 1.3), (1.95, 1.3)]
            for px, py in posts:
                m.cyl((x * px, y * py, deck), (x * px, y * py, deck + .95), .025, "white", seg=6)
            for (ax, ay), (bx, by) in zip(posts, posts[1:]):
                m.cyl((x * ax, y * ay, deck + .95), (x * bx, y * by, deck + .95), .025, "white", seg=6)
    m.cyl((-.5, 0, 3.78), (-.5, 0, 3.92), .2, "gray", seg=12)
    m.cyl((.3, .3, 3.84), (.8, .3, 3.84), .07, "chrome", seg=8)                          # horn
    s.done()


def container(s, x, z, paint, mid=0, doors=(-1, 1)):
    """A 12-foot container, 3.65 m long, with its doors in the long side. mid: its y, and doors: the long sides that can be seen."""
    long, high, half = 3.64, 2.42, 1.2
    s.m.box((x, mid, z + high / 2), (long, 2 * half, high), paint)
    for y in doors:
        o, n = side(y, half)
        wall = (o + Vector((x, mid, 0)), n)
        for u in (-1.77, 1.77):
            s.slab(wall, u, z + high / 2, .1, high, .05, paint)
        for v in (.06, high - .06):
            s.slab(wall, 0, z + v, long, .12, .05, paint)
        for u in (-.86, .86):                                                            # two doors, each with its bars
            s.slab(wall, u, z + high / 2, 1.6, high - .34, .03, paint)
            for a in (-.4, .4):
                s.slab(wall, u + a, z + high / 2, .05, high - .3, .03, "chrome", .03)
        s.slab(wall, -.86, z + high * .72, .62, .3, .012, "white", .03)                  # plate with its number
        for u in (-1.35, 1.35):
            s.slab(wall, u, z + .03, .3, .1, .05, "black")                               # the pockets for the fork
    for way in (-1, 1):
        o, n = end(way, long / 2)
        for u in (-.8, -.4, 0, .4, .8):
            s.slab((o + Vector((x, mid, 0)), n), u, z + high / 2, .12, high - .3, .03, paint)


def flatcar(name, load):
    """A wagon 19.9 m long with room for five containers. load: 1 to 3, see LOADS."""
    s = Site(name, (0, 0, 0), "buildings")
    m = s.m
    half, deck, paint = 9.7, 1.1, "blue"
    for y in (-1, 1):
        m.box((0, y * 1.14, deck - .14), (2 * half, .16, .28), paint)
        m.prism([(-5.2, deck - .28), (-3.9, .62), (3.9, .62), (5.2, deck - .28)], y * 1.14 - .07, y * 1.14 + .07, paint)      # deeper between the bogies
    m.box((0, 0, deck - .2), (2 * half, .5, .34), paint)
    for k in range(11):
        m.box(((k - 5) * 1.9, 0, deck - .12), (.22, 2.2, .2), paint)
    for x in (-1, 1):
        m.box((x * (half - .05), 0, deck - .16), (.16, 2.44, .36), paint)
        coupler(m, x * half, x, 10.2)
        bogie(m, x * 7)
        for y in (-1, 1):
            m.cyl((x * (half - .1), y * 1.1, deck), (x * (half - .1), y * 1.1, deck + .7), .025, "white", seg=6)
            s.slab(end(x, half + .03), y * .95, deck - .16, .2, .14, .03, "taillight")
    m.box((1.2, 0, .72), (1.1, .7, .4), "gray")                                          # brake
    for k, c in enumerate(LOADS[int(load) - 1]):
        x = (k - 2) * 3.82
        if c:
            container(s, x, deck + .03, c)
        for a in (-1.5, 1.5):
            for y in (-1, 1):
                m.box((x + a, y * 1.05, deck + .015), (.26, .2, .06), "gray")            # where one is locked
    s.done()


# ---------------------------------------------------------------- what stands in a container yard, see buildings/freightyard.txt
# three blocks of containers, four long and two deep: what stands on the ground, and what stands on that. None: nothing there
BLOCKS = (
    ((("teal", "vermilion", "teal", "teal"), ("vermilion", "teal", None, None)), (("teal", "teal", "indigo", "vermilion"), ("teal", "vermilion", "teal", None))),
    ((("vermilion", "teal", "teal", "vermilion"), (None, None, None, "teal")), (("teal", "vermilion", "teal", "teal"), (None, "teal", "vermilion", "vermilion"))),
    ((("teal", "teal", "vermilion", "indigo"), (None, "vermilion", None, None)), (("vermilion", "teal", "teal", "vermilion"), (None, "vermilion", "teal", None))))


def block(name, kind):
    """A block of containers as they wait in the yard, their doors to both lanes. 15 by 5 m."""
    s = Site(name, (0, 0, 0))
    for y, (low, high) in zip((-1, 1), BLOCKS[int(kind) - 1]):
        for z, row in ((.04, low), (2.5, high)):
            for k, paint in enumerate(row):
                if paint:
                    container(s, (k - 1.5) * 3.78, z, paint, y * 1.27, (y,) if z < 1 else (-1, 1))
    s.done()


def forklift(name, load=None):
    """One that lifts a 12-foot container by the pockets at its foot. Its forks point to -Y. load: the color of what it carries."""
    s = Site(name, (0, 0, 0))
    m = s.m
    paint = "orange"
    for x in (-1, 1):
        m.cyl((x * .62, -.75, .48), (x * 1.08, -.75, .48), .48, "tyre", seg=16)           # the wheels below the mast carry nearly all of it
        m.cyl((x * 1.05, -.75, .48), (x * 1.1, -.75, .48), .24, "white", seg=12)
        m.cyl((x * .6, 1.35, .38), (x * .96, 1.35, .38), .38, "tyre", seg=14)
        m.cyl((x * .94, 1.35, .38), (x * .98, 1.35, .38), .19, "white", seg=12)
    m.prism([(-.95, .35), (.95, .35), (.95, 1.05), (-.95, 1.05)], -.95, 1.5, paint)
    m.hexa([(-1.0, 1.35, .42), (1.0, 1.35, .42), (1.0, 2.25, .5), (-1.0, 2.25, .5)], [(-1.0, 1.2, 1.5), (1.0, 1.2, 1.5), (1.0, 2.2, 1.35), (-1.0, 2.2, 1.35)], paint)      # the weight at its back
    for x in (-1, 1):
        s.slab((Vector((x * .95, .2, 0)), Vector((x, 0, 0))), 0, .62, 1.9, .16, .02, "black")
    m.box((0, 2.24, .95), (1.5, .04, .16), "black")
    # the driver's place under its roof
    m.box((0, .65, 1.2), (.62, .6, .2), "black")
    m.box((0, .98, 1.55), (.62, .14, .7), "black")
    m.cyl((0, -.12, 1.3), (0, .02, 1.42), .2, "black", seg=14)
    m.box((0, -.35, 1.25), (1.5, .3, .5), paint)
    for x in (-.82, .82):
        m.cyl((x, -.5, 1.05), (x, -.25, 2.45), .045, "black", seg=6)
        m.cyl((x, 1.3, 1.4), (x, 1.1, 2.45), .045, "black", seg=6)
    m.box((0, .42, 2.5), (1.8, 1.6, .08), paint)
    m.box((.6, 1.0, 2.62), (.16, .16, .16), "yellow")                                       # its lamp
    # the mast, and the forks
    lift = .32 if load else .06
    for x in (-.5, .5):
        m.box((x, -1.3, 1.6), (.14, .2, 3.1), "black")
        m.box((x * .72, -1.34, 1.55 + lift), (.1, .16, 2.9), "gray")
    for z in (.35, 1.6, 3.05):
        m.box((0, -1.28, z), (1.1, .12, .14), "black")
    m.cyl((0, -1.25, .3), (0, -1.25, 2.9), .06, "chrome", seg=8)
    m.box((0, -1.46, .5 + lift), (1.9, .08, .5), "gray")
    for x in (-.86, .86):
        m.box((x, -1.5, .4 + lift), (.16, .08, .8), "gray")
        m.box((x, -2.6, .03 + lift), (.16, 2.2, .06), "gray")
    if load:
        container(s, 0, lift + .07, load, -2.76)
    s.done()


def truck(name, load):
    """A truck for two 12-foot containers, its nose to -X. load: 0 to 2 of them. 8.6 m long."""
    s = Site(name, (0, 0, 0))
    m = s.m
    m.box((.35, 0, .78), (7.9, .9, .24), "black")                                           # its frame, and the bed
    m.box((.55, 0, .98), (7.5, 2.34, .14), "gray")
    for x, twin in ((-3.05, False), (1.9, True), (3.15, True)):
        for y in (-1, 1):
            m.cyl((x, y * (.62 if twin else .82), .48), (x, y * 1.14, .48), .48, "tyre", seg=16)
            m.cyl((x, y * 1.1, .48), (x, y * 1.16, .48), .24, "chrome", seg=12)
    for y in (-1, 1):
        m.box((-.5, y * 1.0, .62), (2.6, .08, .42), "white")                                # what keeps others from under it
        m.box((-1.35, y * .74, .62), (.9, .42, .42), "gray")
    # the cab, over the front wheels
    m.hexa([(-4.3, -1.16, .5), (-3.35, -1.16, .5), (-3.35, 1.16, .5), (-4.3, 1.16, .5)], [(-4.3, -1.16, 1.4), (-3.35, -1.16, 1.4), (-3.35, 1.16, 1.4), (-4.3, 1.16, 1.4)], "blue")
    m.hexa([(-4.3, -1.16, 1.0), (-3.3, -1.16, 1.0), (-3.3, 1.16, 1.0), (-4.3, 1.16, 1.0)][::1], [(-4.1, -1.1, 2.75), (-3.3, -1.1, 2.75), (-3.3, 1.1, 2.75), (-4.1, 1.1, 2.75)], "white")
    nose = end(-1, 4.3)
    s.slab(nose, 0, 1.25, 2.2, .3, .03, "blue")
    s.slab(nose, 0, .72, 2.3, .34, .06, "gray")
    for u in (-.85, .85):
        s.slab(nose, u, .98, .36, .2, .05, "headlamp")
    a, b = Vector((-4.235, 0, 1.55)), Vector((-4.12, 0, 2.55))                              # the windshield leans back with the cab
    m.face([a + Vector((-.03, 1.02, 0)), a + Vector((-.03, -1.02, 0)), b + Vector((-.03, -.98, 0)), b + Vector((-.03, .98, 0))], "glassdark")
    for y in (-1, 1):
        s.slab(side(y, 1.13), y * 3.72, 2.05, .62, .7, .03, "glassdark")
        m.box((-4.38, y * 1.3, 2.0), (.08, .2, .42), "black")
    for k in range(int(load)):
        container(s, -1.15 + k * 3.75, 1.07, ("teal", "vermilion")[k])
    for y in (-1, 1):
        s.slab(end(1, 4.3), y * .95, .88, .32, .14, .04, "taillight")
    s.done()


def bufferstop(name):
    """Where a track ends: a beam on two bent rails, and a mound of ballast behind it. It stops what comes from -X."""
    s = Site(name, (0, 0, 0))
    m = s.m
    for y in (-.62, .62):
        m.hexa([(-.1, y - .07, 0), (.1, y - .07, 0), (.1, y + .07, 0), (-.1, y + .07, 0)], [(-.1, y - .07, 1.25), (.1, y - .07, 1.25), (.1, y + .07, 1.25), (-.1, y + .07, 1.25)], "gray")
        m.hexa([(1.3, y - .07, 0), (1.55, y - .07, 0), (1.55, y + .07, 0), (1.3, y + .07, 0)], [(0, y - .07, 1.1), (.2, y - .07, 1.1), (.2, y + .07, 1.1), (0, y + .07, 1.1)], "gray")
    m.box((-.2, 0, 1.0), (.22, 2.5, .42), "vermilion")
    for u in (-.85, 0, .85):
        s.slab(end(-1, .31), u, 1.0, .34, .42, .02, "white")
    s.done()
