"""The cars to choose from besides the small one, which is kit.car. All are made up. Nose toward +X, the middle between nose and tail at 0,
wheels on the ground at 0. Proportions looked up in photos of cars of the late 80s and early 90s: coupes with pop-up lights, small boxy
off-road cars with the spare wheel on the back door, and cab-over delivery vans.

Each car is a function here that builds the piece carbody_<name>, a line in WHEELS for wheel_<name>, and a file in cars/ with the same sizes.
"""
import math

from mathutils import Vector

import japan
from kit import Mesh, arches, between, rr, slash

WHEELS = {                                       # radius, width, size of the rim, spokes
    "sports": (.30, .24, .70, 5),
    "offroad": (.42, .27, .56, 6),
    "van": (.30, .18, .58, 8),
}


def wheel(name, car):
    r, w, rim, spokes = WHEELS[car]
    m = Mesh()
    m.cyl((0, -w / 2, 0), (0, w / 2, 0), r, "tyre", seg=28)
    for s in (-1, 1):
        y = lambda out: s * (w / 2 + out)
        m.cyl((0, y(0), 0), (0, y(.012), 0), r * rim, "hub" if car != "van" else "chrome", seg=20)
        m.cyl((0, y(.012), 0), (0, y(.024), 0), r * .17, "bumper", seg=10)
        for i in range(spokes):                  # holes in the rim, so it can be seen turning
            a = i * math.tau / spokes
            c = Vector((math.cos(a), 0, math.sin(a))) * r * rim * .66
            m.cyl(c + Vector((0, y(.012), 0)), c + Vector((0, y(.016), 0)), r * rim * (.24 if car != "van" else .13), "black", seg=8)
    if car == "offroad":                         # blocks of the tread
        for i in range(14):
            a = i * math.tau / 14
            out, along = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
            for s in (-1, 1):
                b = [out * (r - .02) + along * k * .045 + Vector((0, s * y0, 0)) for k, y0 in ((-1, .03), (1, .03), (1, w / 2 + .004), (-1, w / 2 + .004))]
                m.hexa(b, [p + out * .028 for p in b], "tire") if s > 0 else m.hexa(b[::-1], [p + out * .028 for p in b[::-1]], "tire")
    m.build(name, "cars")


def glass(d, quad, pane, mat="glassdark", v0=.24, v1=.80):
    """A window, with the reflections that move as the car turns."""
    d.panel(quad, pane, mat)
    d.panel(quad, between(pane, v0, v1), "turning", .020)


def letters(d, quad, text, u, v, high, mat, lift=.018):
    """Writes on a flat side, centered at u, v. high: of a letter, in meters."""
    a, b, _, e = (Vector(p) for p in quad)
    wide, tall, step = (b - a).length, (e - a).length, high * 1.10
    for i, ch in enumerate(text):
        verts, faces = japan.glyph(ch)
        for f in faces:
            d.panel(quad, [(u + ((i - (len(text) - 1) / 2) * step + verts[k][0] * high) / wide, v + verts[k][1] * high / tall) for k in f], mat, lift)


def disc(d, quad, u, v, r, mat, lift, seg=20):
    a, b, _, e = (Vector(p) for p in quad)
    wide, tall = (b - a).length, (e - a).length
    d.panel(quad, [(u + math.cos(i * math.tau / seg) * r / wide, v + math.sin(i * math.tau / seg) * r / tall) for i in range(seg)], mat, lift)


def side(s, x0, x1, y, z0, z1, y1=None):
    """A flat side of the car as a quad, seen from outside. s: -1 right, 1 left."""
    a, b = (x0, x1) if s < 0 else (x1, x0)
    y1 = y if y1 is None else y1
    return [(a, s * y, z0), (b, s * y, z0), (b, s * y1, z1), (a, s * y1, z1)]


def cabin(name, paint, B, R, bevel=.08):
    c = Mesh()
    c.hexa(B, R, paint)
    c.build(name + "_cabin", "cars", bevel, None, 4)
    return [B[3], B[0], R[0], R[3]], [B[1], B[2], R[2], R[1]], {-1: [B[0], B[1], R[1], R[0]], 1: [B[2], B[3], R[3], R[2]]}      # rear, front, sides


def corners(x0, x1, w, z):
    return [(x0, -w, z), (x1, -w, z), (x1, w, z), (x0, w, z)]


def below(name, axles, L, wide, z0, z1, long):
    """What closes the car below and between its wheels."""
    m = Mesh()
    m.box((0, 0, (z0 + z1) / 2), (L, wide, z1 - z0), "black")
    m.build(name + "_under", "cars")
    m = Mesh()
    for ax in axles:
        m.box((ax, 0, (z0 + z1) / 2 + .06), (long, wide, z1 - z0), "black")
    m.build(name + "_wells", "cars")


def pipes(name, x, z, ys, r=.045):
    m = Mesh()
    for y in ys:
        m.cyl((x + .3, y, z), (x, y, z), r, "chrome", cap="black")
    m.build(name + "_pipe", "cars")


def sports(name):
    paint, W, axles, r = "blue", .86, (-1.18, 1.24), WHEELS["sports"][0]
    body = Mesh()
    body.prism([(-1.94, .22), (1.90, .18), (2.0, .30), (1.98, .43), (1.60, .65), (.74, .80), (-1.20, .86), (-1.92, .88), (-2.0, .74), (-1.98, .40)], -W, W, paint)
    arches(body.build(name + "_body", "cars", .06, None, 4), name, None, paint, W, axles, r)
    below(name, axles, 3.5, 1.16, .20, .50, .56)

    d = Mesh()
    T, top, z0 = W - .24, 1.16, .77
    rear, front, sides = cabin(name, paint, corners(-1.60, .78, W - .07, z0), corners(-.66, -.02, T, top), .06)
    glass(d, rear, rr(.09, .22, .91, .92, .04, .06), "glass", .30, .86)
    glass(d, front, rr(.07, .08, .93, .92, .04, .06), "glass", .14, .86)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.27, .22), (.44, .22), (.44, .88), (.40, .88)], [(.47, .22), (.90, .22), (.84, .88), (.47, .88)]):
            glass(d, sides[s], [(f(u), v) for u, v in pane][::flip], v0=.26, v1=.84)

    # ---- tail: one dark band across, with the lamps in it, and a wing above
    tail = [(-1.98, W, .40), (-1.98, -W, .40), (-2.0, -W, .74), (-2.0, W, .74)]
    d.panel(tail, rr(.05, .42, .95, .92, .01, .06), "black", .012)
    for lamp in ((.07, .30), (.70, .93)):
        d.panel(tail, rr(lamp[0], .50, lamp[1], .84, .01, .04), "taillight", .020)
    for lamp in ((.31, .37), (.63, .69)):
        d.panel(tail, rr(lamp[0], .50, lamp[1], .84, .008, .04), "amber", .020)
    d.panel(tail, slash(.10, .12, .56, .78, .015), "glint", .026)
    d.panel(tail, slash(.72, .74, .56, .78, .015), "glint", .026)
    d.panel(tail, rr(.38, -.12, .62, .34, .008, .03), "white", .020)
    skirt = Mesh()
    skirt.box((-1.94, 0, .29), (.14, 2 * W - .10, .15), "bumper")
    skirt.box((1.92, 0, .22), (.18, 2 * W - .10, .10), "bumper")
    for s in (-1, 1):
        skirt.box((.03, s * (W - .02), .23), (1.70, .08, .13), "bumper")
    skirt.build(name + "_skirts", "cars", .02)
    wing = Mesh()
    wing.prism([(-2.0, 1.05), (-1.72, 1.01), (-1.72, 1.05), (-2.0, 1.11)], -W + .03, W - .03, paint)
    for s in (-1, 1):
        wing.prism([(-1.96, .84), (-1.78, .84), (-1.74, 1.03), (-1.94, 1.06)], *sorted((s * (W - .10), s * (W - .16))), paint)
    wing.build(name + "_wing", "cars")

    # ---- nose: pop-up lights, up
    for s in (-1, 1):
        x, y, z = 1.50, s * .58, .62
        lid = Mesh()
        lid.hexa([(x - .16, y - .15, z), (x + .12, y - .15, z - .04), (x + .12, y + .15, z - .04), (x - .16, y + .15, z)],
                 [(x - .12, y - .15, z + .18), (x + .12, y - .15, z + .18), (x + .12, y + .15, z + .18), (x - .12, y + .15, z + .18)], paint)
        lid.build(name + f"_lamp{s}", "cars", .015)
        d.panel([(x + .12, y - .15, z), (x + .12, y + .15, z), (x + .12, y + .15, z + .18), (x + .12, y - .15, z + .18)], rr(.10, .12, .90, .88, .06, .12), "chrome", .012)
    nose = [(2.0, -W, .30), (2.0, W, .30), (1.98, W, .43), (1.98, -W, .43)]
    d.panel(nose, rr(.24, .10, .76, .80, .02, .15), "black", .012)
    for u in (.06, .82):
        d.panel(nose, rr(u, .25, u + .12, .85, .01, .15), "amber", .012)
    hood = [(1.60, -W, .65), (1.60, W, .65), (.74, W, .80), (.74, -W, .80)]
    d.panel(hood, rr(.38, .30, .62, .55, .01, .03), "black", .010)

    # ---- sides
    for s in (-1, 1):
        q = side(s, -1.0, .86, W, .30, .80)
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        for u in (.23, .92):
            d.panel(q, sorted_quad(f(u), .06, .008, .98), "tire", .006)
        d.panel(q, sorted_quad(f(.36), .70, .045, .80), "black", .014)
        d.panel(q, [(f(u), v) for u, v in [(.03, .40), (.18, .52), (.18, .76), (.06, .76)]][::1 if s < 0 else -1], "black", .010)      # air intake
        d.box((.52, s * (W + .02), .90), (.13, .20, .11), paint)
    d.build(name + "_details", "cars")
    pipes(name, -2.05, .27, (-.52, -.40))
    return {}


def sorted_quad(u, v0, half, v1):
    return [(u - half, v0), (u + half, v0), (u + half, v1), (u - half, v1)]


def offroad(name):
    paint, W, axles, r = "orange", .74, (-.94, 1.04), WHEELS["offroad"][0]
    body = Mesh()
    body.prism([(-1.52, .54), (1.56, .54), (1.60, .62), (1.58, 1.08), (.62, 1.16), (-1.52, 1.16), (-1.55, .80)], -W, W, paint)
    arches(body.build(name + "_body", "cars", .05, None, 3), name, None, "black", W, axles, r, .09, .075)
    below(name, axles, 2.9, .86, .42, .72, .70)

    d = Mesh()
    T, top, z0 = W - .07, 1.86, 1.12
    rear, front, sides = cabin(name, "white", corners(-1.53, .62, W - .02, z0), corners(-1.47, .36, T, top), .06)
    glass(d, front, rr(.08, .10, .92, .86, .04, .05), "glass", .18, .80)
    glass(d, rear, rr(.12, .20, .88, .86, .04, .06), "glass", .26, .78)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.07, .24), (.45, .24), (.45, .84), (.07, .84)], [(.53, .14), (.94, .14), (.86, .84), (.53, .84)]):
            glass(d, sides[s], [(f(u), v) for u, v in pane][::flip])

    # ---- tail: the spare wheel, lamps low at the sides
    spare, y = Mesh(), .06
    spare.cyl((-1.55, y, 1.10), (-1.78, y, 1.10), .37, "tyre", seg=28)
    spare.cyl((-1.78, y, 1.10), (-1.792, y, 1.10), .23, "hub", seg=20)
    spare.cyl((-1.792, y, 1.10), (-1.80, y, 1.10), .07, "bumper", seg=10)
    for i in range(6):
        a = i * math.tau / 6
        c = Vector((-1.79, y + math.cos(a) * .15, 1.10 + math.sin(a) * .15))
        spare.cyl(c, c + Vector((-.006, 0, 0)), .045, "black", seg=8)
    spare.build(name + "_spare", "cars")
    tail = [(-1.55, W, .60), (-1.55, -W, .60), (-1.55, -W, 1.12), (-1.55, W, 1.12)]
    for u in (.03, .84):
        d.panel(tail, rr(u, .30, u + .13, .92, .01, .03), "taillight", .015)
        d.panel(tail, rr(u + .015, .34, u + .115, .52, .01, .02), "amber", .022)
    bars = Mesh()
    bars.box((-1.60, 0, .56), (.16, 2 * W + .06, .15), "bumper")
    bars.box((1.66, 0, .60), (.18, 2 * W + .10, .17), "bumper")
    bars.build(name + "_bumpers", "cars", .03)
    d.panel([(-1.68, W, .49), (-1.68, -W, .49), (-1.68, -W, .63), (-1.68, W, .63)], rr(.66, .04, .88, .98, .005, .03), "white", .012)
    for s in (-1, 1):                            # mud flaps
        d.box((-1.44, s * (W - .06), .42), (.03, .24, .26), "black")

    # ---- nose: round lamps in an upright grille, a bar with two yellow ones
    nose = [(1.60, -W, .66), (1.60, W, .66), (1.58, W, 1.06), (1.58, -W, 1.06)]
    d.panel(nose, rr(.05, .12, .95, .90, .02, .06), "black", .012)
    for s in (-1, 1):
        d.cyl((1.58, s * .52, .88), (1.63, s * .52, .88), .125, "chrome", seg=18)
        d.panel(nose, rr(.5 + s * .13 - .10, .30, .5 + s * .13 + .10, .38, .005, .02), "gray", .018)
        d.panel(nose, rr(.5 + s * .13 - .10, .60, .5 + s * .13 + .10, .68, .005, .02), "gray", .018)
        d.cyl((1.66, s * .28, .78), (1.76, s * .28, .78), .085, "bumper", cap="yellow", seg=14)
        d.box((.56, s * (W + .10), 1.32), (.08, .16, .22), "black")

    # ---- sides and roof
    for s in (-1, 1):
        q = side(s, -.40, .58, W, .56, 1.14)
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        for u in (.0, 1.0):
            d.panel(q, sorted_quad(f(u), .02, .008, .98), "tire", .006)
        d.panel(q, sorted_quad(f(.14), .74, .07, .82), "black", .014)
        d.panel(q, [(0, .30), (1, .30), (1, .42), (0, .42)], "white", .008)
        d.panel(q, [(0, .20), (1, .20), (1, .26), (0, .26)], "white", .008)
    rack = Mesh()
    for s in (-1, 1):
        rack.box((-.55, s * .56, 1.955), (1.55, .05, .05), "black")
        for x in (-1.20, -.55, .10):
            rack.box((x, s * .56, 1.90), (.05, .05, .10), "black")
    for x in (-1.25, -.85, -.45, -.05):
        rack.box((x, 0, 1.955), (.05, 1.12, .035), "black")
    rack.build(name + "_rack", "cars")
    d.build(name + "_details", "cars")
    pipes(name, -1.62, .42, (-.46,))
    return {}


def van(name):
    paint, W, axles, r = "green", .82, (-1.27, 1.37), WHEELS["van"][0]
    belt = 1.02
    body = Mesh()
    body.prism([(-2.04, .28), (2.02, .26), (2.08, .40), (2.06, .84), (1.98, belt), (-2.06, belt), (-2.08, .60)], -W, W, paint)
    arches(body.build(name + "_body", "cars", .06, None, 4), name, None, paint, W, axles, r)
    below(name, axles, 3.7, 1.20, .28, .55, .58)

    d, signs = Mesh(), Mesh()
    T, top, z0 = W - .08, 2.06, belt - .04
    rear, front, sides = cabin(name, "white", corners(-2.05, 2.0, W - .012, z0), corners(-1.98, 1.46, T, top), .08)
    glass(d, front, rr(.07, .12, .93, .84, .03, .05), "glass", .20, .78)
    glass(d, rear, rr(.10, .42, .90, .88, .03, .05), "glass", .47, .83)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        glass(d, sides[s], [(f(u), v) for u, v in [(.735, .14), (.945, .14), (.915, .82), (.735, .82)]][::flip])
        # ---- the sliding door, its rail behind it, and the company's sign
        for u in (.42, .71):
            d.panel(sides[s], sorted_quad(f(u), .06, .002, .90), "tire", .006)
        d.panel(sides[s], sorted_quad(f(.215), .055, .195, .085), "bumper", .010)
        low = side(s, -2.05, 2.0, W, .34, belt)
        for u in (.42, .71, .955):
            d.panel(low, sorted_quad(f(u), .06, .002, .98), "tire", .006)
        for u in (.68, .745):
            d.panel(low, sorted_quad(f(u), .78, .017, .87), "black", .014)
        d.panel(low, [(0, .40), (1, .40), (1, .50), (0, .50)], "white", .008)
        disc(signs, sides[s], f(.095), .50, .25, "orange", .010)
        letters(signs, sides[s], "ひだまり便", f(.415), .50, .40, "vermilion")
        d.box((1.90, s * (W + .08), 1.32), (.08, .15, .26), "black")

    ribs = Mesh()                                # pressed into the roof
    for y in (-.44, -.15, .15, .44):
        ribs.box((-.30, y, top + .008), (2.9, .07, .03), "white")
    ribs.build(name + "_ribs", "cars")

    # ---- tail: a hatch with a small window, the sign below it, tall lamps
    disc(signs, rear, .17, .22, .11, "orange", .010)
    letters(signs, rear, "ひだまり便", .57, .22, .185, "vermilion")
    tail = [(-2.08, W, .60), (-2.08, -W, .60), (-2.06, -W, belt), (-2.06, W, belt)]
    for u in (.03, .87):
        d.panel(tail, rr(u, .06, u + .10, .94, .01, .04), "taillight", .015)
        d.panel(tail, rr(u + .012, .64, u + .088, .88, .008, .03), "amber", .022)
    d.panel(tail, rr(.36, .16, .64, .66, .008, .04), "white", .015)
    d.panel(tail, rr(.42, .76, .58, .86, .008, .03), "black", .015)
    bump = Mesh()
    bump.box((-2.06, 0, .42), (.18, 2 * W + .04, .20), "bumper")
    bump.box((2.05, 0, .38), (.18, 2 * W + .04, .22), "bumper")
    bump.build(name + "_bumpers", "cars", .04)
    nose = [(2.08, -W, .48), (2.08, W, .48), (2.06, W, .84), (2.06, -W, .84)]
    for u in (.05, .75):
        d.panel(nose, rr(u, .30, u + .20, .92, .01, .06), "chrome", .015)
    d.panel(nose, rr(.30, .52, .70, .84, .01, .05), "black", .015)
    disc(signs, front, .5, .045, .05, "orange", .012)

    d.build(name + "_details", "cars")
    signs.build(name + "_signs", "signs")
    pipes(name, -2.14, .24, (-.50,))
    return {}
