"""The cars to choose from besides the small one, which is kit.car. All are made up. Nose toward +X, the middle between nose and tail at 0,
wheels on the ground at 0. Proportions looked up in photos of cars of the late 80s and early 90s: coupes with pop-up lights, small boxy
off-road cars with the spare wheel on the back door, cab-over delivery vans, and pickups.

Each car is a function here that builds the piece carbody_<name>, a line in WHEELS for wheel_<name>, and a file in cars/ with the same sizes.
"""
import math

import bmesh
import bpy
from mathutils import Vector

import japan
import kit
from kit import Mesh, arches, between, carve, groove, pillar, rounded, rr, shoulder, side, window

WHEELS = {                                       # radius, width, size of the rim, spokes
    "sports": (.30, .24, .70, 5),
    "offroad": (.42, .27, .56, 6),
    "van": (.30, .18, .58, 8),
    "storm": (.36, .26, .54, 6),
    "super": (.34, .28, .80, 5),
    "oldhatch": (.28, .17, .64, 8),
    "boxtruck": (.37, .19, .62, 6),
}


def wheel(name, car):
    r, w, rim, spokes = WHEELS[car]
    m = Mesh()
    m.cyl((0, -w / 2, 0), (0, w / 2, 0), r, "tyre", seg=28)
    for s in (-1, 1):
        y = lambda out: s * (w / 2 + out)
        m.cyl((0, y(0), 0), (0, y(.012), 0), r * rim, {"van": "chrome", "super": "trim"}.get(car, "hub"), seg=20)
        m.cyl((0, y(.012), 0), (0, y(.024), 0), r * .17, "bumper", seg=10)
        for i in range(spokes if car == "super" else 0):          # a dark rim with pairs of thin spokes
            a = i * math.tau / spokes
            for lean in (-.20, .20):
                p0, p1 = (Vector((math.cos(t), 0, math.sin(t))) * r * rim * k for t, k in ((a, .12), (a + lean, .97)))
                across = Vector((-math.sin(a), 0, math.cos(a))) * r * .035
                out = [Vector((0, y(o), 0)) for o in ((.010, .022) if s > 0 else (.022, .010))]
                ring = [p0 - across, p0 + across, p1 + across, p1 - across]
                m.hexa([q + out[0] for q in ring], [q + out[1] for q in ring], "hub")
        if car == "super":
            continue
        for i in range(spokes):                  # holes in the rim, so it can be seen turning
            a = i * math.tau / spokes
            c = Vector((math.cos(a), 0, math.sin(a))) * r * rim * .66
            m.cyl(c + Vector((0, y(.012), 0)), c + Vector((0, y(.016), 0)), r * rim * (.24 if spokes < 8 else .13), "black", seg=8)
    if car in ("offroad", "storm"):              # blocks of the tread
        for i in range(14):
            a = i * math.tau / 14
            out, along = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
            for s in (-1, 1):
                b = [out * (r - .02) + along * k * .045 + Vector((0, s * y0, 0)) for k, y0 in ((-1, .03), (1, .03), (1, w / 2 + .004), (-1, w / 2 + .004))]
                m.hexa(b, [p + out * .028 for p in b], "tire") if s > 0 else m.hexa(b[::-1], [p + out * .028 for p in b[::-1]], "tire")
    m.build(name, "cars")


def glass(d, holes, quad, pane, paint, mat="glassdark", v0=.24, v1=.80):
    """A window, with the reflections that move as the car turns."""
    window(d, holes, quad, pane, mat, paint, [(between(pane, v0, v1), "turning")])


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


def cabin(name, paint, B, R, bevel=.08):
    c = Mesh()
    c.hexa(B, R, paint)
    ob = c.build(name + "_cabin", "cars", bevel, None, 4)
    return ob, [B[3], B[0], R[0], R[3]], [B[1], B[2], R[2], R[1]], {-1: [B[0], B[1], R[1], R[0]], 1: [B[2], B[3], R[3], R[2]]}      # the body to cut the windows out of, rear, front, sides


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


SPORTS_DOOR = .45, .955       # from the tail, along the cabin


def sports(name):
    paint, W, axles, r = "blue", .86, (-1.18, 1.24), WHEELS["sports"][0]
    body = Mesh()
    body.prism([(-1.94, .22), (1.90, .18), (2.0, .30), (1.98, .43), (1.60, .65), (.74, .80), (-1.20, .86), (-1.92, .88), (-2.0, .74), (-1.98, .40)], -W, W, paint)
    ob = body.build(name + "_body", "cars", .06, None, 4)
    arches(ob, name, None, paint, W, axles, r)
    below(name, axles, 3.5, 1.16, .20, .50, .56)

    d, holes, seams, sills = Mesh(), Mesh(), Mesh(), Mesh()                 # the last three: what is cut out of the body
    T, top, z0 = W - .24, 1.16, .77
    panes, frames = Mesh(), Mesh()                                          # and out of the cabin
    cab, rear, front, sides = cabin(name, paint, corners(-1.60, .78, W - .07, z0), corners(-.66, -.02, T, top), .06)
    glass(d, panes, rear, rr(.09, .22, .91, .90, .04, .06), paint, "glass", .30, .84)
    glass(d, panes, front, rr(.07, .10, .93, .90, .04, .06), paint, "glass", .16, .84)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.27, .22), (.425, .22), (.425, .86), (.385, .86)], [(.475, .22), (.90, .22), (.84, .86), (.475, .86)]):
            glass(d, panes, sides[s], [(f(u), v) for u, v in pane][::flip], paint, v0=.26, v1=.82)
        for u in SPORTS_DOOR:
            pillar(frames, sides[s], s, u, paint)
    carve(cab, name + "_cabin", None, panes, frames)

    # ---- tail: one dark band across, with the lamps in it, and a wing above
    tail = [(-1.98, W, .40), (-1.98, -W, .40), (-2.0, -W, .74), (-2.0, W, .74)]
    holes.solid(tail, rr(.05, .42, .95, .92, .01, .06), "black", .05, -.040, "black")
    for lamp in ((.07, .30), (.70, .93)):
        d.solid(tail, rounded(lamp[0], .50, lamp[1], .84, .008, .04), "taillamp", .004, -.039)
    for lamp in ((.31, .37), (.63, .69)):
        d.solid(tail, rounded(lamp[0], .50, lamp[1], .84, .008, .04), "amber", -.004, -.039)
    d.solid(tail, rounded(.38, -.12, .62, .34, .006, .025), "plate", .016, -.04)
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
        d.solid([(x + .12, y - .15, z), (x + .12, y + .15, z), (x + .12, y + .15, z + .18), (x + .12, y - .15, z + .18)], rounded(.10, .12, .90, .88, .06, .12), "headlamp", .016)
    nose = [(2.0, -W, .30), (2.0, W, .30), (1.98, W, .43), (1.98, -W, .43)]
    holes.solid(nose, rr(.24, .10, .76, .80, .02, .15), "black", .05, -.045, "black")
    for u in (.06, .82):
        d.solid(nose, rounded(u, .25, u + .12, .85, .01, .15), "amber", .014, -.04)
    hood = [(1.60, -W, .65), (1.60, W, .65), (.74, W, .80), (.74, -W, .80)]
    for v in (.08, .19, .30):
        d.solid(hood, [(.40, v), (.60, v), (.60, v + .07), (.40, v + .07)], "trim", .012)

    # ---- sides
    for s in (-1, 1):
        q = side(s, -1.0, .86, W, .30, .80)
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        door = [-1.60 + 2.38 * u for u in SPORTS_DOOR]
        for x in door:
            shoulder(seams, x, s, W, .335, .823 - .031 * x, .06, paint)
        groove(sills, [(door[0], s * W, .335), (door[1], s * W, .335)], (0, s, 0), (0, 0, 1), paint)
        d.solid(side(s, door[0] + .08, door[0] + .24, W, .655, .70), rounded(0, 0, 1, 1, .08, .22), "trim", .024)
        holes.solid(q, [(f(u), v) for u, v in [(.085, .42), (.18, .52), (.18, .76), (.085, .76)]][::1 if s < 0 else -1], "black", .05, -.06, "black")      # air intake
        d.box((.52, s * (W + .02), .90), (.13, .20, .11), paint)
    carve(ob, name, None, holes, seams, sills)
    d.build(name + "_details", "cars")
    pipes(name, -2.05, .27, (-.52, -.40))
    return kit.coat(paint)


OFFROAD_DOOR = .49, .966


def offroad(name):
    paint, W, axles, r = "orange", .74, (-.94, 1.04), WHEELS["offroad"][0]
    body = Mesh()
    body.prism([(-1.52, .54), (1.56, .54), (1.60, .62), (1.58, 1.08), (.62, 1.16), (-1.52, 1.16), (-1.55, .80)], -W, W, paint)
    ob = body.build(name + "_body", "cars", .05, None, 3)
    arches(ob, name, None, "black", W, axles, r, .09, .075)
    below(name, axles, 2.9, .86, .42, .72, .70)

    d, painted, holes, seams, sills, panes, frames = (Mesh() for _ in range(7))
    T, top, z0 = W - .07, 1.86, 1.12
    cab, rear, front, sides = cabin(name, "white", corners(-1.53, .62, W - .02, z0), corners(-1.47, .36, T, top), .06)
    glass(d, panes, front, rr(.08, .10, .92, .86, .04, .05), "white", "glass", .18, .80)
    glass(d, panes, rear, rr(.12, .20, .88, .86, .04, .06), "white", "glass", .26, .78)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.07, .24), (.45, .24), (.45, .84), (.07, .84)], [(.53, .14), (.94, .14), (.86, .84), (.53, .84)]):
            glass(d, panes, sides[s], [(f(u), v) for u, v in pane][::flip], "white")
        for u in OFFROAD_DOOR:
            pillar(frames, sides[s], s, u, "white")
    carve(cab, name + "_cabin", None, panes, frames)

    # ---- tail: the spare wheel, lamps low at the sides
    spare, y = Mesh(), .06
    spare.cyl((-1.55, y, 1.10), (-1.78, y, 1.10), .37, "tyre", seg=28)
    spare.cyl((-1.78, y, 1.10), (-1.792, y, 1.10), .23, "hub", seg=20)
    spare.cyl((-1.792, y, 1.10), (-1.80, y, 1.10), .07, "bumper", seg=10)
    for i in range(6):
        a = i * math.tau / 6
        c = Vector((-1.79, y + math.cos(a) * .15, 1.10 + math.sin(a) * .15))
        spare.cyl(c, c + Vector((-.006, 0, 0)), .045, "black", seg=12)
    spare.build(name + "_spare", "cars")
    tail = [(-1.55, W, .60), (-1.55, -W, .60), (-1.55, -W, 1.12), (-1.55, W, 1.12)]
    for u in (.03, .84):
        d.solid(tail, rounded(u, .54, u + .13, .92, .01, .03), "taillamp", .026, -.05)
        d.solid(tail, rounded(u, .30, u + .13, .525, .01, .03), "amber", .020, -.05)
    bars = Mesh()
    bars.box((-1.60, 0, .56), (.16, 2 * W + .06, .15), "bumper")
    bars.box((1.66, 0, .60), (.18, 2 * W + .10, .17), "bumper")
    bars.build(name + "_bumpers", "cars", .03)
    d.solid([(-1.68, W, .49), (-1.68, -W, .49), (-1.68, -W, .63), (-1.68, W, .63)], rounded(.66, .06, .88, .96, .005, .03), "plate", .012, -.03)
    for s in (-1, 1):                            # mud flaps
        d.box((-1.44, s * (W - .06), .42), (.03, .24, .26), "black")

    # ---- nose: round lamps in an upright grille, a bar with two yellow ones
    nose = [(1.60, -W, .66), (1.60, W, .66), (1.58, W, 1.06), (1.58, -W, 1.06)]
    holes.solid(nose, rr(.05, .12, .95, .90, .02, .06), "black", .05, -.040, "black")
    for s in (-1, 1):
        d.cyl((1.56, s * .52, .88), (1.61, s * .52, .88), .125, "headlamp", seg=18)
        for v in (.30, .60):
            u = .5 + s * .13 - .10
            d.solid(nose, [(u, v), (u + .20, v), (u + .20, v + .08), (u, v + .08)], "bumper", -.010, -.038)
        d.cyl((1.66, s * .28, .78), (1.76, s * .28, .78), .085, "bumper", cap="yellow", seg=14)
        d.box((.56, s * (W + .10), 1.32), (.08, .16, .22), "trim")

    # ---- sides and roof
    for s in (-1, 1):
        door = [-1.53 + 2.15 * u for u in OFFROAD_DOOR]
        for x in door:
            shoulder(seams, x, s, W, .62, 1.16, .05, paint)
        groove(sills, [(door[0], s * W, .62), (door[1], s * W, .62)], (0, s, 0), (0, 0, 1), paint)
        d.solid(side(s, door[0] + .07, door[0] + .22, W, .985, 1.035), rounded(0, 0, 1, 1, .08, .22), "trim", .024)
        q = side(s, door[0] + .01, door[1] - .01, W, .56, 1.14)
        for v0, v1 in ((.30, .42), (.20, .26)):
            painted.panel(q, [(0, v0), (1, v0), (1, v1), (0, v1)], "white", .006)
    rack = Mesh()
    for s in (-1, 1):
        rack.box((-.55, s * .56, 1.955), (1.55, .05, .05), "black")
        for x in (-1.20, -.55, .10):
            rack.box((x, s * .56, 1.90), (.05, .05, .10), "black")
    for x in (-1.25, -.85, -.45, -.05):
        rack.box((x, 0, 1.955), (.05, 1.12, .035), "black")
    rack.build(name + "_rack", "cars")
    carve(ob, name, None, holes, seams, sills)
    painted.build(name + "_painted", "signs")
    d.build(name + "_details", "cars")
    pipes(name, -1.62, .42, (-.46,))
    return kit.coat(paint, "white")


VAN_DOORS = .42, .71, .965   # the sliding door, and the front door


def van(name):
    paint, W, axles, r = "green", .82, (-1.27, 1.37), WHEELS["van"][0]
    belt = 1.02
    body = Mesh()
    body.prism([(-2.04, .28), (2.02, .26), (2.08, .40), (2.06, .84), (1.98, belt), (-2.06, belt), (-2.08, .60)], -W, W, paint)
    ob = body.build(name + "_body", "cars", .06, None, 4)
    arches(ob, name, None, paint, W, axles, r)
    below(name, axles, 3.7, 1.20, .28, .55, .58)

    d, signs, holes, seams, sills, panes, frames = (Mesh() for _ in range(7))
    T, top, z0 = W - .08, 2.06, belt - .04
    cab, rear, front, sides = cabin(name, "white", corners(-2.05, 2.0, W - .012, z0), corners(-1.98, 1.46, T, top), .08)
    glass(d, panes, front, rr(.07, .12, .93, .84, .03, .05), "white", "glass", .20, .78)
    glass(d, panes, rear, rr(.10, .42, .90, .88, .03, .05), "white", "glass", .47, .83)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        glass(d, panes, sides[s], [(f(u), v) for u, v in [(.735, .14), (.945, .14), (.915, .82), (.735, .82)]][::flip], "white")
        # ---- the sliding door, its rail behind it, and the company's sign
        d.solid(sides[s], [(f(u), v) for u, v in ((.02, .06), (.41, .06), (.41, .088), (.02, .088))][::flip], "bumper", .014)
        for u in VAN_DOORS:
            pillar(frames, sides[s], s, u, "white")
            shoulder(seams, -2.05 + 4.05 * u, s, W, .37, belt, .06, paint)
        for x0, x1 in ((-2.05 + 4.05 * VAN_DOORS[0], 1.0), (1.74, -2.05 + 4.05 * VAN_DOORS[2])):
            groove(sills, [(x0, s * W, .37), (x1, s * W, .37)], (0, s, 0), (0, 0, 1), paint)
        low = side(s, -2.05, 2.0, W, .34, belt)
        for u in (.68, .745):
            d.solid(low, rounded(f(u) - .018, .78, f(u) + .018, .86, .003, .02), "trim", .024)
        signs.panel(low, [(0, .40), (1, .40), (1, .50), (0, .50)], "white", .006)
        disc(signs, sides[s], f(.085), .50, .21, "orange", .010)
        letters(signs, sides[s], "ひだまり便", f(.42), .50, .36, "vermilion")
        d.box((1.90, s * (W + .08), 1.32), (.08, .15, .26), "trim")

    ribs = Mesh()                                # pressed into the roof
    for y in (-.44, -.15, .15, .44):
        ribs.box((-.30, y, top + .008), (2.9, .07, .03), "white")
    ribs.build(name + "_ribs", "cars")

    # ---- tail: a hatch with a small window, the sign below it, tall lamps
    disc(signs, rear, .17, .22, .11, "orange", .010)
    letters(signs, rear, "ひだまり便", .57, .22, .185, "vermilion")
    tail = [(-2.08, W, .60), (-2.08, -W, .60), (-2.06, -W, belt), (-2.06, W, belt)]
    for u in (.03, .87):
        d.solid(tail, rounded(u, .06, u + .10, .60, .01, .04), "taillamp", .026, -.04)
        d.solid(tail, rounded(u, .625, u + .10, .94, .01, .04), "amber", .020, -.04)
    d.solid(tail, rounded(.36, .16, .64, .66, .007, .03), "plate", .016)
    d.solid(tail, rounded(.42, .76, .58, .86, .008, .03), "trim", .024, -.03)
    bump = Mesh()
    bump.box((-2.06, 0, .42), (.18, 2 * W + .04, .20), "bumper")
    bump.box((2.05, 0, .38), (.18, 2 * W + .04, .22), "bumper")
    bump.build(name + "_bumpers", "cars", .04)
    nose = [(2.08, -W, .48), (2.08, W, .48), (2.06, W, .84), (2.06, -W, .84)]
    for u in (.05, .75):
        d.solid(nose, rounded(u, .30, u + .20, .92, .012, .06), "headlamp", .024, -.05)
    holes.solid(nose, rr(.30, .46, .70, .86, .01, .05), "black", .05, -.045, "black")
    for v in (.56, .70):
        d.solid(nose, [(.302, v), (.698, v), (.698, v + .06), (.302, v + .06)], "trim", -.012, -.04)
    carve(ob, name, None, holes, seams, sills)
    carve(cab, name + "_cabin", None, panes, frames)
    disc(signs, front, .5, .045, .05, "orange", .012)

    d.build(name + "_details", "cars")
    signs.build(name + "_signs", "signs")
    pipes(name, -2.14, .24, (-.50,))
    return kit.coat(paint, "white", "_ribs")


VAN_TAIL = -.70, .60, .68, 1.92                 # of the hole behind the two doors: its end inside, half its width, its bottom and top


def vanopen(name):
    """The same van while the doors of its tail stand open, without them: they are part of what sticks out, see loads.open_van."""
    slots = van(name)
    x1, y, z0, z1 = VAN_TAIL
    for part in ("_body", "_cabin"):
        hole = Mesh(); hole.box(((x1 - 2.6) / 2, 0, (z0 + z1) / 2), (x1 + 2.6, 2 * y, z1 - z0), "black")
        carve(bpy.data.objects[name + part], name + part + "_tail", None, hole)
    for part in ("_details", "_signs"):          # what is on the closed tail, but for the lamps beside the hole
        me = bpy.data.objects[name + part].data
        b = bmesh.new(); b.from_mesh(me)
        on = lambda f: all(v.co.x < -1.88 and abs(v.co.y) < .70 and v.co.z > .66 for v in f.verts) and not all(abs(v.co.y) > .58 and v.co.z < 1.05 for v in f.verts)
        bmesh.ops.delete(b, geom=[f for f in b.faces if on(f)], context="FACES")
        b.to_mesh(me); b.free()
    return slots


STORM_DOOR = .46, .95


def storm(name):
    """A pickup that somebody made into a storm chaser at home: steel plates, skirts that keep the wind out from below, bars over the windows, instruments on the roof."""
    paint, steel, W, axles, r = "indigo", "gray", .92, (-1.18, 1.32), WHEELS["storm"][0]
    belt = 1.06
    body = Mesh()
    body.prism([(-2.16, .30), (2.10, .30), (2.20, .48), (2.18, .92), (1.02, belt), (-2.18, belt), (-2.20, .50)], -W, W, paint)
    ob = body.build(name + "_body", "cars", .05, None, 3)
    arches(ob, name, None, "black", W, axles, r, .03, .06)
    below(name, axles, 4.0, 1.24, .26, .58, .66)

    d, signs, holes, seams, panes, frames = (Mesh() for _ in range(6))
    T, top, z0, x0, x1 = W - .13, 1.86, belt - .04, -.55, 1.05
    cab, rear, front, sides = cabin(name, paint, corners(x0, x1, W - .02, z0), corners(-.42, .55, T, top), .06)
    bar = lambda quad, u0, u1, v: d.solid(quad, [(u0, v), (u1, v), (u1, v + .045), (u0, v + .045)], "trim", .035)     # of the guards
    glass(d, panes, front, rr(.07, .12, .93, .88, .04, .05), paint, "glass", .18, .82)
    glass(d, panes, rear, rr(.12, .40, .88, .88, .04, .06), paint, "glass", .44, .82)
    for v in (.48, .60, .72):
        bar(rear, .08, .92, v)
    for u in (.33, .66):
        d.solid(front, [(u - .008, .08), (u + .008, .08), (u + .008, .92), (u - .008, .92)], "trim", .035)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.10, .20), (.42, .20), (.42, .84), (.13, .84)], [(.50, .16), (.92, .16), (.87, .84), (.50, .84)]):
            glass(d, panes, sides[s], [(f(u), v) for u, v in pane][::flip], paint)
        for v in (.34, .50, .66):
            for a, b in ((.08, .44), (.48, .925)):
                bar(sides[s], *sorted((f(a), f(b))), v)
        for u in STORM_DOOR:
            pillar(frames, sides[s], s, u, paint)
    carve(cab, name + "_cabin", None, panes, frames)

    # ---- the bed, closed with a steel lid that slopes down from the cab, so that the wind presses on it. It says what the truck is for
    lid = Mesh()
    lid.prism([(-2.12, belt - .03), (-.50, belt - .03), (-.50, 1.31), (-2.12, 1.13)], -W + .07, W - .07, steel)
    lid.build(name + "_lid", "cars", .02)
    slope = [(-2.12, W - .07, 1.13), (-2.12, -W + .07, 1.13), (-.50, -W + .07, 1.31), (-.50, W - .07, 1.31)]
    for u in (.03, .92):
        d.solid(slope, [(u, .05), (u + .05, .05), (u + .05, .95), (u, .95)], "trim", .03)
    letters(signs, slope, "竜巻", .5, .60, .50, "white")
    letters(signs, slope, "観測車", .5, .22, .30, "white")

    # ---- tail: tall lamps, the plate between orange stripes, a steel bumper
    tail = [(-2.20, W, .58), (-2.20, -W, .58), (-2.18, -W, belt - .04), (-2.18, W, belt - .04)]
    for u in (.025, .865):
        d.solid(tail, rounded(u, .36, u + .11, .95, .01, .04), "taillamp", .026, -.05)
        d.solid(tail, rounded(u, .05, u + .11, .34, .01, .04), "amber", .020, -.05)
    d.solid(tail, rounded(.385, .10, .615, .58, .007, .03), "plate", .016, -.03)
    d.solid(tail, rounded(.43, .72, .57, .84, .008, .03), "trim", .024, -.03)
    for u in (.17, .24, .31, .64, .71, .78):
        lean = .04 if u < .5 else -.04
        at = u if u < .5 else u + .04
        signs.panel(tail, [(at, .08), (at + .032, .08), (at + .032 + lean, .92), (at + lean, .92)], "orange", .008)
    bars = Mesh()
    bars.box((-2.21, 0, .45), (.18, 2 * W + .06, .20), "bumper")
    bars.box((2.22, 0, .47), (.18, 2 * W + .06, .24), "bumper")
    bars.build(name + "_bumpers", "cars", .03)

    # ---- skirts, almost down to the road between the wheels, and higher at the ends, which come closest to a ramp
    skirt = Mesh()
    for s in (-1, 1):
        y = s * (W + .005)
        for a, b, z in ((-.70, .84, .22), (-2.10, -1.68, .28)):
            skirt.box(((a + b) / 2, y, (z + .56) / 2), (b - a, .05, .56 - z), steel)
    skirt.hexa(corners(2.02, 2.10, W - .06, .28), corners(2.02, 2.20, W - .06, .42), steel)
    skirt.box((-2.12, 0, .34), (.06, 2 * W - .12, .12), steel)
    skirt.build(name + "_skirts", "cars", .012)

    # ---- nose: square lamps in a grille, a bar before it, plates on the hood
    nose = [(2.20, -W, .58), (2.20, W, .58), (2.18, W, .90), (2.18, -W, .90)]
    holes.solid(nose, rr(.04, .08, .96, .92, .015, .08), "black", .05, -.045, "black")
    for u in (.06, .78):
        d.solid(nose, rounded(u, .20, u + .16, .82, .012, .07), "headlamp", .010, -.05)
    for v in (.28, .52, .76):
        d.solid(nose, [(.25, v), (.75, v), (.75, v + .08), (.25, v + .08)], "trim", -.012, -.04)
    for s in (-1, 1):
        d.box((2.25, s * .36, .74), (.06, .07, .40), "bumper")
        d.box((.92, s * (W + .11), 1.27), (.10, .20, .26), "trim")
    d.box((2.25, 0, .91), (.06, .90, .07), "bumper")
    hood = [(2.18, -W, .92), (2.18, W, .92), (1.02, W, belt), (1.02, -W, belt)]
    for u in (.12, .52):
        d.solid(hood, rounded(u, .10, u + .36, .66, .01, .02), steel, .018, -.02)

    # ---- plates on the sides, with their bolts
    for s in (-1, 1):
        door = [x0 + (x1 - x0) * u for u in STORM_DOOR]
        shoulder(seams, door[0], s, W, .58, belt, .05, paint)
        shoulder(seams, door[1], s, W, .72, belt, .05, paint)
        for a, b in ((x0 + .04, door[0] - .05), (door[0] + .05, .80)):
            d.solid(side(s, a, b, W, .62, .90), rounded(0, 0, 1, 1, .04, .08), steel, .018)
            for x in (a + .05, b - .05):
                for z in (.67, .85):
                    d.cyl((x, s * (W + .015), z), (x, s * (W + .030), z), .016, "bumper", seg=6)
        d.solid(side(s, door[0] + .07, door[0] + .22, W, .945, .99), rounded(0, 0, 1, 1, .08, .22), "trim", .024)

    # ---- roof: a light bar with yellow lamps ahead and a beacon at each end, a mast with cups and a vane, a white dome
    for y in (-.52, .52):
        d.box((.26, y, top + .02), (.10, .05, .10), "black")
        d.cyl((.26, y, top + .15), (.26, y, top + .26), .075, "amber", seg=14, r1=.06)
    d.box((.26, 0, top + .11), (.16, 1.26, .09), "black")
    for y in (-.33, -.11, .11, .33):
        d.cyl((.32, y, top + .11), (.38, y, top + .11), .07, "bumper", cap="yellow", seg=12)
    x, y, high = -.26, .50, top + .78
    d.cyl((x, y, top - .02), (x, y, high), .022, "trim", seg=8)
    d.box((x, y, top + .02), (.16, .16, .05), "trim")
    d.box((x, y, high - .10), (.03, .52, .03), "trim")
    for z in (.30, .35, .40):                    # the thermometer's shade
        d.cyl((x, y, top + z), (x, y, top + z + .03), .075, "white", seg=12)
    at = Vector((x, y + .25, high))
    d.cyl(at - Vector((0, 0, .10)), at + Vector((0, 0, .02)), .014, "trim", seg=6)
    for i in range(3):
        a = i * math.tau / 3 + .5
        out = Vector((math.cos(a), math.sin(a), 0))
        d.cyl(at, at + out * .10, .008, "trim", seg=5)
        d.ball(at + out * .12, .042, "orange", rings=5, seg=8)
    at = Vector((x, y - .25, high))
    d.cyl(at - Vector((0, 0, .10)), at, .014, "trim", seg=6)
    d.box(at + Vector((.02, 0, .02)), (.30, .02, .02), "trim")
    d.box(at + Vector((-.12, 0, .05)), (.12, .014, .12), "orange")
    d.cyl((x, -.42, top - .02), (x, -.42, top + .06), .15, "trim", seg=18)
    d.ball((x, -.42, top + .06), .15, "white", 1.1, rings=8, seg=18)

    carve(ob, name, None, holes, seams)
    even = ob.modifiers.new("Even", "WEIGHTED_NORMAL")          # its large flat sides, or the round cut of the wheels shades them
    even.weight = 100
    signs.build(name + "_signs", "signs")
    d.build(name + "_details", "cars")
    pipes(name, -2.32, .32, (-.52,))
    return kit.coat(paint)


def loft(stations):
    """A body between cross sections. Each is x and the points of its left half (y, z), from the bottom up; the right half is its mirror image."""
    m, k = Mesh(), 2 * len(stations[0][1])
    for x, half in stations:
        m.v += [(x, -y, z) for y, z in half] + [(x, y, z) for y, z in half[::-1]]
    return m, k


def skin(m, k, paint):
    n = len(m.v) // k
    for i in range(n - 1):
        for a in range(k):
            c = (a + 1) % k
            m._f((i * k + a, (i + 1) * k + a, (i + 1) * k + c, i * k + c), paint)
    m._f(range(k), paint)
    m._f(range(n * k - 1, (n - 1) * k - 1, -1), paint)
    return m


SUPER = [                                        # x, and from below: the underside, the sill, the fold along the side, the shoulder, the inner edge of the deck
    (-2.26, [(.80, .37), (.90, .42), (.95, .68), (.90, .90), (.55, .90)]),
    (-1.30, [(.90, .16), (.99, .22), (.99, .64), (.93, .91), (.66, .87)]),
    (-.88, [(.90, .15), (.99, .20), (.99, .64), (.93, .89), (.68, .84)]),
    (-.28, [(.88, .15), (.96, .19), (.92, .48), (.86, .80), (.70, .78)]),
    (.55, [(.88, .15), (.95, .19), (.92, .44), (.87, .77), (.70, .75)]),
    (.92, [(.90, .15), (.99, .20), (.99, .60), (.93, .80), (.64, .74)]),
    (1.34, [(.90, .15), (.99, .20), (.99, .62), (.93, .82), (.60, .73)]),
    (1.76, [(.90, .15), (.98, .20), (.98, .56), (.90, .745), (.55, .70)]),
    (2.06, [(.88, .15), (.94, .20), (.94, .48), (.86, .60), (.50, .59)]),
    (2.30, [(.85, .15), (.89, .19), (.89, .35), (.84, .41), (.50, .40)]),
]


def super(name):
    """A supercar with the engine behind the seats: very low and wide, the cab far ahead, folds instead of curves, lamps like a Y."""
    paint, W, axles, r = "lime", .99, (-1.30, 1.34), WHEELS["super"][0]
    ob = skin(*loft(SUPER), paint).build(name + "_body", "cars", .022, None, 2)
    ob.modifiers["Bevel"].harden_normals = False
    for p in ob.data.polygons:                   # its folds are sharp, so every face has one shade
        p.use_smooth = False
    arches(ob, name, None, paint, W, axles, r)
    below(name, axles, 3.3, 1.30, .15, .64, .62)

    def at(x):                                   # the cross section there
        for (x0, a), (x1, b) in zip(SUPER, SUPER[1:]):
            if x <= x1:
                t = (x - x0) / (x1 - x0)
                return [(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t) for p, q in zip(a, b)]

    d, holes, seams, panes, frames = (Mesh() for _ in range(5))
    T, top, z0 = .55, 1.12, .73
    cab, rear, front, sides = cabin(name, paint, corners(-1.72, 1.24, .80, z0), corners(-.44, .14, T, top), .025)
    glass(d, panes, front, rr(.06, .10, .94, .93, .04, .05), paint, "glass", .20, .84)
    glass(d, panes, rear, rr(.16, .74, .84, .95, .03, .03), paint, "glass", .78, .92)
    for i, v in enumerate((.40, .50, .60)):      # louvres over the engine
        d.solid(rear, [(.13 + .02 * i, v), (.87 - .02 * i, v), (.86 - .02 * i, v + .065), (.14 + .02 * i, v + .065)], "black", .022)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.20, .40), (.40, .24), (.40, .84)], [(.45, .20), (.92, .20), (.92, .86), (.45, .86)]):
            glass(d, panes, sides[s], [(f(u), v) for u, v in pane][::flip], paint, v0=.30, v1=.78)
        for u in (.425, .955):
            pillar(frames, sides[s], s, u, paint)
    carve(cab, name + "_cabin", None, panes, frames)

    # ---- tail: a black hexagon across it with a lamp like a Y at each end, two large exhausts in the middle, a diffuser below, a lip above
    tail = [(-2.26, .93, .42), (-2.26, -.93, .42), (-2.26, -.90, .90), (-2.26, .90, .90)]
    holes.solid(tail, [(.03, .56), (.11, .16), (.89, .16), (.97, .56), (.92, .88), (.08, .88)], "black", .05, -.06, "black")
    for flip in (lambda u: u, lambda u: 1 - u):
        y = [(.355, .60), (.165, .60), (.095, .82), (.060, .80), (.125, .57), (.085, .33), (.120, .28), (.165, .50), (.355, .50)]
        d.solid(tail, [(flip(u), v) for u, v in (y if flip(0) == 0 else y[::-1])], "taillamp", .004, -.055)
    d.solid(tail, rounded(.39, .42, .61, .70, .006, .03), "plate", -.010, -.055)
    for s in (-1, 1):
        d.cyl((-2.18, s * .12, .385), (-2.38, s * .12, .385), .095, "chrome", cap="black", seg=6)
    low = Mesh()
    low.prism([(-1.70, .15), (-1.60, .40), (-2.24, .40), (-2.26, .36)], -.86, .86, "black")
    for y in (-.70, -.48, -.26, .26, .48, .70):
        low.prism([(-1.80, .16), (-2.24, .24), (-2.28, .37), (-1.70, .37)][::-1], y - .014, y + .014, "trim")
    low.box((.0, .96, .165), (1.70, .07, .06), "trim")
    low.box((.0, -.96, .165), (1.70, .07, .06), "trim")
    low.prism([(2.05, .13), (2.37, .13), (2.37, .16), (2.05, .17)], -.88, .88, "bumper")     # the bumpers, which can fall off
    low.box((-2.27, 0, .40), (.10, 1.78, .075), "bumper")
    low.build(name + "_skirts", "cars")
    lip = Mesh()
    lip.prism([(-2.36, .945), (-2.02, .895), (-2.02, .915), (-2.36, .975)], -.86, .86, paint)
    lip.build(name + "_lip", "cars")

    # ---- nose: two hexagons that take in air, and above them thin lamps like a Y in black corners
    nose = [(2.30, -.89, .17), (2.30, .89, .17), (2.30, .86, .40), (2.30, -.86, .40)]
    brow = [(2.30, -.84, .41), (2.30, .84, .41), (2.06, .86, .60), (2.06, -.86, .60)]
    for flip in (lambda u: u, lambda u: 1 - u):
        turn = (lambda q: q) if flip(0) == 0 else (lambda q: q[::-1])
        holes.solid(nose, turn([(flip(u), v) for u, v in ((.04, .50), (.09, .10), (.34, .10), (.41, .50), (.36, .88), (.07, .88))]), "black", .05, -.09, "black")
        d.solid(brow, turn([(flip(u), v) for u, v in ((.015, .20), (.10, .10), (.315, .40), (.315, .56), (.09, .92), (.02, .92))]), "black", .008, -.03)
        d.solid(brow, turn([(flip(u), v) for u, v in ((.045, .20), (.10, .20), (.17, .42), (.295, .42), (.295, .56), (.17, .56), (.09, .84), (.045, .84), (.125, .49))]), "headlamp", .020, -.03)
    hood = [(1.76, -.55, .70), (1.76, .55, .70), (1.34, .60, .73), (1.34, -.60, .73)]
    for u0, u1, lean in ((.10, .40, .06), (.60, .90, -.06)):
        d.solid(hood, [(u0, .25), (u1, .25), (u1 + lean, .62), (u0 + lean, .62)], "black", .012)

    # ---- sides: a large intake before the rear wheel, the door, mirrors on thin arms
    for s in (-1, 1):
        f, way = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        q = side(s, -.88, -.20, W, .22, .84)
        holes.solid(q, [(f(u), v) for u, v in ((.09, .18), (.52, .10), (.94, .42), (.80, .80), (.09, .94))][::way], "black", .05, -.17, "black")
        for x in (-.12, .72):
            half = at(x)
            groove(seams, [(x, s * y, z) for y, z in half[1:4]] + [(x, s * (half[3][0] - .06), half[3][1])], (0, s, .25), (1, 0, 0), paint)
        d.box((.74, s * .97, .86), (.05, .22, .03), "trim")
        d.hexa([(.68, s * 1.10 - .10, .83), (.80, s * 1.10 - .08, .84), (.80, s * 1.10 + .08, .84), (.68, s * 1.10 + .10, .83)],
               [(.68, s * 1.10 - .10, .94), (.76, s * 1.10 - .08, .93), (.76, s * 1.10 + .08, .93), (.68, s * 1.10 + .10, .94)], paint)
    carve(ob, name, None, holes, seams)
    d.build(name + "_details", "cars")
    return kit.coat(paint)


HATCH_DOOR = .445, .955


def oldhatch(name):
    """An old hatchback with three doors: low and boxy, large windows between thin pillars, a level waistline and an upright tail with wide lamps."""
    paint, W, axles, r = "faded", .82, (-1.16, 1.20), WHEELS["oldhatch"][0]
    waist = lambda x: .80 - .020 * (x - .95)
    body = Mesh()
    body.prism([(-1.88, .24), (1.84, .22), (1.94, .34), (1.92, .62), (.95, waist(.95)), (-1.88, waist(-1.88)), (-1.94, .74), (-1.94, .36)], -W, W, paint)
    ob = body.build(name + "_body", "cars", .045, None, 4)
    arches(ob, name, None, paint, W, axles, r, .016, .055)
    below(name, axles, 3.4, 1.18, .20, .52, .56)

    d, holes, seams, sills, panes, frames = (Mesh() for _ in range(6))
    T, top, z0, x0, x1 = W - .13, 1.33, .79, -1.85, 1.00
    cab, rear, front, sides = cabin(name, paint, corners(x0, x1, W - .02, z0), corners(-1.38, .16, T, top), .05)
    glass(d, panes, front, rr(.045, .09, .955, .92, .03, .05), paint, "glass", .18, .84)
    glass(d, panes, rear, rr(.07, .16, .93, .90, .03, .05), paint, "glass", .24, .82)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        for pane in ([(.065, .17), (.425, .17), (.425, .89), (.065, .89)], [(.465, .17), (.935, .17), (.925, .89), (.465, .89)]):
            glass(d, panes, sides[s], [(f(u), v) for u, v in pane][::flip], paint, v0=.24, v1=.82)
        for u in HATCH_DOOR:
            pillar(frames, sides[s], s, u, paint)
    carve(cab, name + "_cabin", None, panes, frames)
    d.solid(rear, [(.50, .20), (.74, .27), (.74, .31), (.50, .24)], "black", -.012, -.038)          # the wiper

    # ---- tail: lamps as wide as they can be, a dark panel between them with the plate, the lock of the hatch above
    tail = [(-1.94, W, .47), (-1.94, -W, .47), (-1.94, -W, .74), (-1.94, W, .74)]
    for flip in (lambda u: u, lambda u: 1 - u):
        part = lambda a, b, mat, out: d.solid(tail, rounded(min(flip(a), flip(b)), .14, max(flip(a), flip(b)), .98, .008, .05), mat, out, -.05)
        part(.030, .215, "taillamp", .024)
        part(.222, .300, "amber", .018)
    d.solid(tail, rounded(.308, .14, .692, .98, .008, .05), "trim", .012, -.05)
    d.solid(tail, rounded(.39, .24, .61, .86, .006, .04), "plate", .024, -.03)
    d.box((-1.925, 0, .80), (.05, .20, .035), "trim")
    bars = Mesh()
    bars.box((-1.95, 0, .385), (.17, 2 * W + .04, .17), "bumper")
    bars.box((1.94, 0, .37), (.17, 2 * W + .04, .19), "bumper")
    bars.build(name + "_bumpers", "cars", .025)

    # ---- nose: low, with wide lamps, blinkers at the corners and a thin grille
    nose = [(1.94, -W, .46), (1.94, W, .46), (1.92, W, .62), (1.92, -W, .62)]
    for u, v in ((.085, .285), (.715, .915)):
        d.solid(nose, rounded(u, .10, v, .96, .010, .08), "headlamp", .020, -.05)
    for u, v in ((.025, .078), (.922, .975)):
        d.solid(nose, rounded(u, .10, v, .96, .008, .08), "amber", .014, -.05)
    holes.solid(nose, rr(.30, .16, .70, .90, .01, .08), "black", .05, -.045, "black")
    d.solid(nose, [(.302, .46), (.698, .46), (.698, .62), (.302, .62)], "trim", -.010, -.04)
    d.solid([(2.025, -W, .28), (2.025, W, .28), (2.025, W, .46), (2.025, -W, .46)], rounded(.28, .24, .72, .62, .01, .06), "black", .006, -.03)

    # ---- sides
    for s in (-1, 1):
        door = [x0 + (x1 - x0) * u for u in HATCH_DOOR]
        door[1] = .83
        for x in door:
            shoulder(seams, x, s, W, .29, waist(x), .045, paint)
        groove(sills, [(door[0], s * W, .29), (door[1], s * W, .29)], (0, s, 0), (0, 0, 1), paint)
        for a, b in ((-.76, door[0] - .012), (door[0] + .012, door[1] - .012)):
            d.solid(side(s, a, b, W, .50, .55), [(0, 0), (1, 0), (1, 1), (0, 1)], "trim", .014)
        d.solid(side(s, door[0] + .07, door[0] + .22, W, .70, .745), rounded(0, 0, 1, 1, .08, .22), "trim", .024)
        d.box((.72, s * (W + .03), .87), (.05, .12, .04), "trim")
        d.box((.71, s * (W + .15), .93), (.10, .19, .13), "trim")
        d.box((-1.52, s * (W - .09), .25), (.025, .16, .20), "black")          # mud flaps
    d.cyl((.10, -T + .10, top - .02), (-.30, -T + .10, top + .26), .006, "trim", seg=6)          # the aerial
    carve(ob, name, None, holes, seams, sills)
    even = ob.modifiers.new("Even", "WEIGHTED_NORMAL")
    even.weight = 100
    d.build(name + "_details", "cars")
    pipes(name, -2.08, .24, (-.50,), .035)
    return kit.coat(paint)


def boxtruck(name):
    """A delivery truck of the traffic: an upright cab over the engine, a tall closed box that is wider than it, and two wheels at each end of the rear axle, of which the inner ones are part of this. The cab is red, for which each copy has a color of its own."""
    paint, C, W, axles, r = "red", .98, 1.05, (1.95, -1.40), WHEELS["boxtruck"][0]
    belt, nose = 1.12, 3.03
    low = Mesh()
    low.prism([(1.40, .52), (2.98, .40), (nose + .02, .52), (nose, belt), (1.40, belt)], -C, C, paint)
    ob = low.build(name + "_body", "cars", .05, None, 3)
    arches(ob, name, None, paint, C, axles[:1], r)

    # ---- the frame, and what hangs on it
    m = Mesh()
    m.box((-.05, 0, .74), (5.9, .84, .34), "black")
    m.box((axles[0], 0, .66), (.95, 1.40, .40), "black")
    m.cyl((axles[1], -.62, r), (axles[1], .62, r), .10, "black", seg=10)
    for s in (-1, 1):
        m.cyl((axles[1], s * .56, r), (axles[1], s * .76, r), r, "tyre", seg=28)
        m.box((axles[1], s * .80, .925), (1.0, .46, .05), "black")                 # the guard over them
        m.box((-1.98, s * .80, .55), (.03, .44, .52), "black")                     # and the flap behind
    m.box((.62, -.70, .68), (.80, .44, .40), "gray")                               # the tank
    m.box((.75, .70, .70), (.50, .42, .34), "black")
    m.build(name + "_frame", "cars")

    d, holes, seams, sills, panes, frames = (Mesh() for _ in range(6))
    top, T = 2.14, C - .07
    cab, _, front, sides = cabin(name, paint, corners(1.40, nose, C - .008, belt - .05), corners(1.42, 2.72, T, top), .08)
    glass(d, panes, front, rr(.055, .13, .945, .84, .03, .05), paint, "glass", .20, .78)
    for a, b in ((.24, .46), (.56, .78)):                                          # wipers
        d.solid(front, [(a, .165), (b, .215), (b, .235), (a, .19)], "black", -.012, -.038)
    for s in (-1, 1):
        f, flip = ((lambda u: u), 1) if s < 0 else ((lambda u: 1 - u), -1)
        glass(d, panes, sides[s], [(f(u), v) for u, v in [(.17, .16), (.90, .16), (.865, .84), (.17, .84)]][::flip], paint)
        for u, x in ((.10, 1.56), (.94, 2.90)):
            pillar(frames, sides[s], s, u, paint)
            shoulder(seams, x, s, C, .84 if u > .5 else .92, belt, .05, paint)
        d.solid(side(s, 1.64, 1.82, C, .98, 1.03), rounded(0, 0, 1, 1, .08, .22), "trim", .024)
        # ---- mirrors on arms
        for z in (1.55, 1.86):
            d.box((2.86, s * (C + .09), z), (.035, .30, .035), "trim")
        d.box((2.88, s * (W + .14), 1.70), (.08, .20, .34), "trim")
    carve(cab, name + "_cabin", None, panes, frames)

    # ---- the box: smooth sides in a frame, a stripe in the color of the cab, two doors behind
    x0, x1, z0, z1 = -3.08, 1.24, 1.00, 2.90
    b = Mesh()
    b.box(((x0 + x1) / 2, 0, (z0 + z1) / 2), (x1 - x0, 2 * W, z1 - z0), "white")
    b.build(name + "_box", "cars", .03, None, 2)
    for s in (-1, 1):
        wall = side(s, x0, x1, W, z0, z1)
        f = (lambda u: u) if s < 0 else (lambda u: 1 - u)
        part = lambda a, b, v0, v1, mat, out: d.solid(wall, [(min(f(a), f(b)), v0), (max(f(a), f(b)), v0), (max(f(a), f(b)), v1), (min(f(a), f(b)), v1)], mat, out)
        part(.004, .996, .0, .055, "gray", .016)
        part(.004, .996, .955, .995, "gray", .016)
        for a in (.004, .982):
            part(a, a + .014, .055, .955, "gray", .016)
        d.panel(wall, [(.018, .30), (.982, .30), (.982, .44), (.018, .44)], paint, .006)
        d.panel(wall, [(.018, .25), (.982, .25), (.982, .275), (.018, .275)], paint, .006)
        for a in (.03, .50, .955):
            part(a, a + .024, .010, .042, "amber", .032)
        # ---- rails that keep people from under it
        for z in (.52, .74):
            d.box((.18, s * (W - .07), z), (1.86, .04, .09), "gray")
        for x in (-.60, .20, 1.00):
            d.box((x, s * (W - .10), .74), (.05, .05, .56), "gray")
    back = [(x0, W, z0), (x0, -W, z0), (x0, -W, z1), (x0, W, z1)]
    for u0, u1, v0, v1 in ((.0, 1, 0, .05), (0, 1, .955, 1), (0, .035, .05, .955), (.965, 1, .05, .955)):
        d.solid(back, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], "gray", .016)
    d.solid(back, [(.494, .05), (.506, .05), (.506, .955), (.494, .955)], "trim", .010)
    for u in (.40, .60):                                                           # the bars that lock the doors, and their handles
        d.solid(back, [(u - .009, .06), (u + .009, .06), (u + .009, .945), (u - .009, .945)], "gray", .034)
        d.solid(back, rounded(min(u, u + (u - .5) * .9), .20, max(u, u + (u - .5) * .9), .235, .004, .008), "trim", .050)
    for u in (.045, .925):                                                         # hinges
        for v in (.12, .50, .86):
            d.solid(back, [(u, v), (u + .03, v), (u + .03, v + .035), (u, v + .035)], "trim", .024)

    # ---- tail: a beam with the lamps under the doors, and a bar below it
    beam = Mesh()
    beam.box((-3.02, 0, .82), (.14, 2 * W - .10, .24), "black")
    beam.build(name + "_beam", "cars")
    tail = [(-3.09, W - .05, .70), (-3.09, -W + .05, .70), (-3.09, -W + .05, .94), (-3.09, W - .05, .94)]
    for flip in (lambda u: u, lambda u: 1 - u):
        for a, b, mat, out in ((.030, .135, "taillamp", .026), (.142, .205, "amber", .020)):
            d.solid(tail, rounded(min(flip(a), flip(b)), .14, max(flip(a), flip(b)), .88, .008, .06), mat, out, -.03)
    d.solid(tail, rounded(.40, .02, .60, .98, .006, .04), "plate", .016, -.03)
    bars = Mesh()
    bars.box((-3.04, 0, .47), (.12, 2 * W - .12, .13), "bumper")
    bars.box((3.03, 0, .47), (.18, 2 * C + .06, .26), "bumper")
    bars.build(name + "_bumpers", "cars", .03)
    for y in (-.55, .55):
        d.box((-3.0, y, .62), (.05, .06, .26), "black")

    # ---- nose: lamps low above the bumper, a grille between them
    face = [(nose + .012, -C, .60), (nose + .012, C, .60), (nose, C, belt), (nose, -C, belt)]
    for u, v in ((.115, .285), (.715, .885)):
        d.solid(face, rounded(u, .10, v, .50, .010, .05), "headlamp", .024, -.05)
    for u, v in ((.035, .105), (.895, .965)):
        d.solid(face, rounded(u, .10, v, .50, .008, .05), "amber", .018, -.05)
    holes.solid(face, rr(.31, .12, .69, .48, .01, .05), "black", .05, -.045, "black")
    for v in (.20, .34):
        d.solid(face, [(.312, v), (.688, v), (.688, v + .05), (.312, v + .05)], "trim", -.012, -.04)
    d.solid(face, [(.10, .66), (.90, .66), (.90, .74), (.10, .74)], "trim", .010)
    carve(ob, name, None, holes, seams, sills)
    d.build(name + "_details", "cars")
    return {"red": 1}
