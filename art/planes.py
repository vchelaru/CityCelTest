"""The small plane that the player can fly: a high wing on struts, one propeller, three fixed wheels. It is made up, in the proportions of the four-seaters of the 70s and 80s. Nose toward +X,
left toward +Y, and 0 is its center of mass, which PlanePhysics counts from: the sizes here are those of PlaneValues.cs. What moves is a piece of its own, with 0 on its hinge:
plane_prop, plane_blades, plane_disc, plane_aileron, plane_flap, plane_elevator and plane_rudder. CityPlane.cs says where they are (Hinges).
"""
import math

from mathutils import Vector

import kit
from cars import loft, skin
from kit import Mesh

WHITE, PAINT = "white", "red"                    # red is the slot of the player's paint
SPAN, WING_Z = 5.45, .74
FRONT, BACK = .62, -.86                          # of the wing, where it meets the cabin


def section(w, z0, z1, round=.10):
    return [(w - round * 1.3, z0), (w, z0 + round), (w, (z0 + z1) / 2), (w * .97, z1 - round), (w - round * 1.6, z1)]


STATIONS = [                                     # x, half width, underside, top
    (1.98, .31, -.40, .02), (1.86, .42, -.50, .12), (1.45, .50, -.60, .19), (.78, .54, -.64, .24), (.42, .555, -.66, .27),
    (-.16, .56, -.66, .70), (-1.30, .55, -.62, .70), (-1.75, .48, -.55, .58), (-2.35, .37, -.44, .33), (-4.20, .20, -.17, .24), (-5.75, .06, .06, .20),
]


def at(x):
    """Half width, underside and top of the body there."""
    for (x1, *a), (x0, *b) in zip(STATIONS, STATIONS[1:]):
        if x0 <= x <= x1:
            t = (x - x0) / (x1 - x0)
            return [q + (p - q) * t for p, q in zip(a, b)]
    raise ValueError(x)


def aerofoil(front, back, z, thick):
    """A cross section, from the trailing edge over the underside to the nose and back over the top."""
    c = front - back
    low = [(0, .0), (.35, -.28), (.75, -.34), (.95, -.18)]
    top = [(1, .05), (.93, .36), (.70, .66), (.35, .48)]
    return [(back + c * u, z + thick * v) for u, v in low + top]


def surface(m, ribs, mat):
    """Between ribs, each a y and its aerofoil."""
    o = len(m.v)
    for y, pts in ribs:
        m.v += [(x, y, z) for x, z in pts]
    k = len(ribs[0][1])
    for i in range(len(ribs) - 1):
        for a in range(k):
            c = (a + 1) % k
            m._f([o + n for n in (i * k + c, i * k + a, (i + 1) * k + a, (i + 1) * k + c)], mat)
    m._f(range(o, o + k), mat)
    m._f(range(o + len(ribs) * k - 1, o + (len(ribs) - 1) * k - 1, -1), mat)
    return m


def body(name):
    m, k = loft([(x, section(w, z0, z1, min(.10, w * .5, (z1 - z0) * .3))) for x, w, z0, z1 in reversed(STATIONS)])          # loft wants them from the tail on: the other way around every face looks inward
    skin(m, k, WHITE).build(name, "cars", bevel=.02)

    d = Mesh()
    for s in (-1, 1):
        def quad(x0, x1, low0, high0, low1=None, high1=None, out=.006):
            """On the side, between two places along the body. Heights as shares from the underside to the top."""
            p = []
            for x, v in ((x0, low0), (x1, low1 if low1 is not None else low0), (x1, high1 if high1 is not None else high0), (x0, high0)):
                w, z0, z1 = at(x)
                p.append((x, s * (w + out), z0 + (z1 - z0) * v))
            return p if s < 0 else [p[1], p[0], p[3], p[2]]
        flat = [(0, 0), (1, 0), (1, 1), (0, 1)]
        # the stripe along the side, in pieces that follow the bends of the body
        xs = [1.84, 1.45, .78, .42, -.16, -1.30, -1.75, -2.35, -4.20, -5.60]
        for x1, x0 in zip(xs, xs[1:]):
            heights = [(z - at(x)[1]) / (at(x)[2] - at(x)[1]) for x, z in ((x0, -.25 + .07 * max(0, -x0 - 1.3)), (x1, -.25 + .07 * max(0, -x1 - 1.3)))]
            d.panel(quad(x0, x1, heights[0], min(heights[0] + .17 / (at(x0)[2] - at(x0)[1]), .97), heights[1], min(heights[1] + .17 / (at(x1)[2] - at(x1)[1]), .97)), flat, PAINT, .008)
        # windows: the door's, and the one behind it
        d.panel(quad(-.62, -.14, .60, .92), flat, "glassdark", .010)
        d.panel(quad(-.14, .20, .60, .90, .62, .80), flat, "glassdark", .010)
        d.panel(quad(-1.26, -.70, .62, .92), flat, "glassdark", .010)
        d.panel(quad(-1.70, -1.33, .68, .86, .64, .92), flat, "glassdark", .010)
        # the edges of the door
        for x in (.27, -.66):
            d.panel(quad(x - .008, x + .008, .10, .93 if x < 0 else .70), flat, "gray", .009)
        d.box((-.52, s * .575, -.12), (.14, .03, .03), "chrome")
        # the air comes in beside the propeller
        d.box((1.97, s * .20, -.10), (.03, .17, .13), "black")
    # windshield and rear window
    (_, _, t0), (_, _, t1), (_, _, t2) = at(-1.50), at(-1.75), at(-2.00)      # the rear one in two, because the roof bends there
    for (x0, z0, w0), (x1, z1, w1) in (((-1.50, t0, .34), (-1.75, t1, .31)), ((-1.75, t1, .31), (-2.00, t2, .25))):
        d.panel([(x0, -w0, z0), (x0, w0, z0), (x1, w1, z1), (x1, -w1, z1)], [(0, 0), (1, 0), (1, 1), (0, 1)], "glassdark", .012)
    for (x0, x1), lift in (((.42, -.16), .012),):
        (w0, _, t0), (w1, _, t1) = at(x0), at(x1)
        a, b = (x0, w0 - .07, t0), (x1, w1 - .07, t1)
        quad = [(a[0], a[1], a[2]), (a[0], -a[1], a[2]), (b[0], -b[1], b[2]), (b[0], b[1], b[2])]
        d.panel([quad[1], quad[0], quad[3], quad[2]], [(.03, .05), (.97, .05), (.97, .96), (.03, .96)], "glassdark", lift)
    for s in (-1, 1):
        d.cyl((.40, s * .47, .28), (-.14, s * .47, .705), .03, WHITE, seg=6)
    d.cyl((.42, 0, .285), (-.15, 0, .715), .018, WHITE, seg=6)
    d.cyl((1.5, -.28, -.55), (1.38, -.30, -.76), .045, "gray", "black", seg=8)     # the exhaust
    d.build(name + "_parts", "cars")

    # ---- wings. Behind .30 of the chord outside are the ailerons, inside the flaps
    w = Mesh()
    for s in (-1, 1):
        ribs = [(s * .45, aerofoil(FRONT, BACK + .36, WING_Z, .20)), (s * 2.7, aerofoil(FRONT, BACK + .36, WING_Z + .045, .20)), (s * 5.25, aerofoil(FRONT - .20, BACK + .36, WING_Z + .10, .15))]
        surface(w, ribs if s > 0 else ribs[::-1], WHITE)
    w.box((-.12, 0, WING_Z + .03), (1.40, 1.0, .15), WHITE)
    w.build(name + "_wings", "cars", bevel=.02)
    e = Mesh()
    for s in (-1, 1):
        ribs = [(s * 5.24, aerofoil(FRONT - .18, BACK + .30, WING_Z + .10, .17)), (s * 5.45, aerofoil(FRONT - .34, BACK + .34, WING_Z + .13, .09))]
        surface(e, ribs if s > 0 else ribs[::-1], PAINT)
        e.box((FRONT - .30, s * 5.46, WING_Z + .13), (.10, .04, .05), "taillight" if s > 0 else "green")
        # the strut, flat in the wind, from below the door to the middle of the wing
        a, b = Vector((.02, s * .50, -.56)), Vector((.02, s * 2.55, WING_Z - .02))
        f, u = Vector((.075, 0, 0)), Vector((0, .016, .016))
        ring = lambda p: [p - f - u, p + f - u, p + f + u, p - f + u]
        e.hexa(ring(a)[::-s], ring(b)[::-s], WHITE)          # mirrored corners run the other way around
        # the main wheels on their springs of steel
        e.hexa(*[[(x + dx, s * y, z + dz) for dx, dz in order[::s]] for x, y, z, order in (
            (-.44, 1.02, -1.16, ((-.06, -.02), (.06, -.02), (.06, .02), (-.06, .02))), (-.44, .36, -.60, ((-.09, -.03), (.09, -.03), (.09, .03), (-.09, .03))))], "chrome")
        wheel(e, -.437, s * 1.092, -1.321 + .07, .21)
    e.cyl((1.214, 0, -1.10), (1.17, 0, -.50), .035, "chrome", seg=8)
    e.hexa([(1.14, -.08, -1.12), (1.28, -.08, -1.12), (1.28, .08, -1.12), (1.14, .08, -1.12)], [(1.14, -.08, -1.06), (1.28, -.08, -1.06), (1.28, .08, -1.06), (1.14, .08, -1.06)], WHITE)
    wheel(e, 1.214, 0, -1.422 + .09, .18)

    # ---- the tail: fin and tailplane, without rudder and elevators
    e.hexa([(-5.36, -.035, .15), (-4.15, -.035, .20), (-4.15, .035, .20), (-5.36, .035, .15)], [(-5.46, -.025, 1.42), (-5.10, -.025, 1.42), (-5.10, .025, 1.42), (-5.46, .025, 1.42)], PAINT)
    e.hexa([(-4.5, -.03, .20), (-3.2, -.02, .24), (-3.2, .02, .24), (-4.5, .03, .20)], [(-4.5, -.02, .50), (-3.25, -.015, .26), (-3.25, .015, .26), (-4.5, .02, .50)], PAINT)
    e.build(name + "_details", "cars")
    t = Mesh()
    for s in (-1, 1):
        ribs = [(s * .04, aerofoil(-4.72, -5.36, .12, .09)), (s * 1.70, aerofoil(-4.98, -5.36, .12, .06))]
        surface(t, ribs if s > 0 else ribs[::-1], WHITE)
    t.build(name + "_tail", "cars")
    return {PAINT: 1}


def wheel(m, x, y, z, r):
    m.cyl((x, y - .075, z), (x, y + .075, z), r, "tyre", seg=18)
    for s in (-1, 1):
        m.cyl((x, y + s * .075, z), (x, y + s * .088, z), r * .52, "hub", seg=12)


def edge(name, y0, y1, chord, chord1, mat, thick=.07):
    """A control surface along Y, its hinge at 0, that ends behind it."""
    m = Mesh()
    b = lambda y, c, t: [(0, y, -t / 2), (0, y, t / 2), (-c, y, 0)]
    p, q = b(y0, chord, thick), b(y1, chord1, thick * .8)
    i = len(m.v)
    m.v += p + q
    for f in ((0, 1, 2), (5, 4, 3), (1, 0, 3, 4), (2, 1, 4, 5), (0, 2, 5, 3)):
        m._f(tuple(i + n for n in f), mat)
    m.build(name, "cars")
    return {PAINT: 1}


def hub(m):
    m.cyl((0, 0, 0), (.10, 0, 0), .16, PAINT, seg=16)
    m.cyl((.10, 0, 0), (.24, 0, 0), .16, PAINT, seg=16, r1=.09)
    m.ball((.235, 0, 0), .088, PAINT, 1, 6, 12)


def prop(name, black="black", yellow="yellow"):
    """As it stands. With the see-through materials: as it turns, see PropLook.cs."""
    m = Mesh()
    hub(m)
    for s in (-1, 1):                            # twisted blades, with bright tips
        ring = lambda z, c, t: [(.05 - t, -c * s, z * s), (.05 + t * .6, c * s, z * s), (.05 + t * .6 + .018, c * s, z * s), (.05 - t + .018, -c * s, z * s)]
        r0, r1, r2, r3 = ring(.10, .05, .05), ring(.45, .075, .04), ring(.80, .06, .02), ring(.94, .05, .012)
        for a, b, mat in ((r0, r1, black), (r1, r2, black), (r2, r3, yellow)):
            m.hexa(a[::-1], b[::-1], mat)
    m.build(name, "cars")
    return {PAINT: 1}


def disc(name, seg=32):
    """What the blades blur into at speed: a lens as thick as their twist at the hub and closed at the tips, so that it is a thin line from the side. Darker toward the hub,
    yellow where the tips run, and two darker streaks, which PlaneLook turns slowly. All of it is see-through, see 'blur' in materials.txt."""
    m = Mesh()
    radii = (.15, .40, .80, .94)
    thick = lambda r: .03 * (radii[-1] - r) / (radii[-1] - radii[0])
    at = lambda side, r, i: (.05 + side * thick(r), r * math.cos(i * math.tau / seg), r * math.sin(i * math.tau / seg))
    for i in range(seg):
        streak = i % (seg // 2) < 3
        for k, mat in enumerate(("blurdark", "blurdark" if streak else "blur", "blurtip")):
            r0, r1 = radii[k], radii[k + 1]
            m.face([at(1, r0, i), at(1, r1, i), at(1, r1, i + 1), at(1, r0, i + 1)], mat)
            m.face([at(-1, r0, i + 1), at(-1, r1, i + 1), at(-1, r1, i), at(-1, r0, i)], mat)
        m.face([at(1, radii[0], i), at(1, radii[0], i + 1), at(-1, radii[0], i + 1), at(-1, radii[0], i)], "blurdark")      # closed inside, where the hub is
    m.build(name, "cars")
    return {}


def build(name, part):
    if part == "body":
        return body(name)
    if part == "prop":
        return prop(name)
    if part == "blades":
        return prop(name, "blur", "blurtip")
    if part == "disc":
        return disc(name)
    if part == "aileron":
        return edge(name, -1.22, 1.22, .34, .26, WHITE)
    if part == "flap":
        return edge(name, -1.0, 1.0, .35, .35, WHITE)
    if part == "elevator":
        return edge(name, -1.66, 1.66, .34, .34, WHITE, .05)
    if part == "rudder":
        m = Mesh()
        b = lambda z, x, c, t: [(x, -t / 2, z), (x - c, 0, z), (x, t / 2, z)]
        m.v += b(-.55, .05, .42, .06) + b(.64, -.05, .34, .045)
        for f in ((0, 1, 2), (5, 4, 3), (3, 4, 1, 0), (4, 5, 2, 1), (5, 3, 0, 2)):
            m._f(f, PAINT)
        m.build(name, "cars")
        return {PAINT: 1}
    raise SystemExit(f"planes.py has no part {part!r}")
