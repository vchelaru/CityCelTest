"""Mock 1: the intersection.

Run:  Blender -b -P city.py -- --out DIR [--views street,car,diorama] [--scale 50] [--save]
"""
import os
import random
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import (Mesh, arguments, camera, car, guardrail, look, render, reset, sky, tower, traffic_light, tree)

# ---------------------------------------------------------------- the place
SX, CY0, CY1 = 7.0, -5.0, 7.5               # half street width, cross street from CY0 to CY1
MID = 0.35                                  # centre line of the main street
FAR = 260


def ground():
    m = Mesh()
    m.face([(-FAR, -60, 0), (FAR, -60, 0), (FAR, FAR, 0), (-FAR, FAR, 0)], "road")
    m.build("road", "ground")
    p = Mesh()

    def stripe(x0, y0, x1, y1):
        p.face([(x0, y0, .012), (x1, y0, .012), (x1, y1, .012), (x0, y1, .012)], "paint")

    n = 17
    for y0, y1 in ((CY0 - 3.0, CY0 - .7), (CY1 + .7, CY1 + 3.0)):          # crossings over the main street
        for i in range(n):
            x = -SX + .4 + i * (2 * SX - .8) / n
            stripe(x, y0, x + .46, y1)
    for x0, x1 in ((-SX - 3.2, -SX - .9), (SX + .9, SX + 3.2)):            # crossings over the cross street
        for i in range(14):
            y = CY0 + .4 + i * (CY1 - CY0 - .8) / 14
            stripe(x0, y, x1, y + .46)
    stop = CY0 - 3.7
    stripe(-SX + .3, stop - .35, MID + .07, stop)
    stripe(MID - .07, CY1 + 3.7, SX - .3, CY1 + 4.05)
    for a, b in ((-60, stop - .35), (CY1 + 4.05, FAR)):                    # centre and lane lines
        stripe(MID - .07, a, MID + .07, b)
        for x in (MID - 2.4, MID - 4.8, MID + 2.4, MID + 4.8):
            if b == FAR:
                for k in range(26):
                    stripe(x - .06, a + 1 + k * 5, x + .06, a + 3.6 + k * 5)
            else:
                stripe(x - .06, a, x + .06, b)
    yc = (CY0 + CY1) / 2
    for s in (-1, 1):
        a, b = sorted((s * (SX + 4.2), s * 90))
        stripe(a, yc - .07, b, yc + .07)
        for k in range(12):
            x = s * (SX + 5 + k * 5)
            for y in (yc - 3.1, yc + 3.1):
                stripe(min(x, x + s * 2.6), y - .06, max(x, x + s * 2.6), y + .06)
    p.build("markings", "ground")

    b = Mesh()                               # four sidewalk blocks with cut corners
    for sx in (-1, 1):
        for y0, y1 in ((CY1, FAR), (-60, CY0)):
            near = y0 if y0 == CY1 else y1
            far = y1 if y0 == CY1 else y0
            k = 1.6 if far > near else -1.6
            for grow, z, mat in ((0, .15, "curb"), (.28, .16, "sidewalk"), (3.6, .17, "grass")):
                x0 = SX + grow
                n0 = near + (grow if k > 0 else -grow)
                ring = [(x0 + 1.6, n0), (FAR, n0), (FAR, far), (x0, far), (x0, n0 + k)]
                ring = [(sx * x, y) for x, y in ring]
                area = sum(a[0] * c[1] - c[0] * a[1] for a, c in zip(ring, ring[1:] + ring[:1]))
                ring = ring if area > 0 else ring[::-1]
                b.face([(*q, z) for q in ring], mat)
                if grow == 0:
                    for a, c in zip(ring, ring[1:] + ring[:1]):
                        b.face([(*a, 0), (*c, 0), (*c, z), (*a, z)], "curb")
    b.build("blocks", "ground")


def city():
    ground()
    sky()
    # towers: left side, right side, then pale ones far up the street
    tower("L1", -20, 24, 15, 14, 52, "wall_pink", "grid")
    tower("L2", -18, 46, 12, 18, 66, "wall_gray", "bands")
    tower("L3", -18, 74, 12, 22, 48, "wall_cream", "grid")
    tower("L4", -40, 22, 18, 14, 34, "wall_gray", "fins")
    tower("R1", 21, 25, 15, 14, 44, "wall_gray", "fins")
    tower("R2", 18.5, 47, 12, 18, 60, "wall_pink", "bands")
    tower("R3", 18, 75, 12, 22, 70, "wall_gray", "bands")
    tower("R4", 42, 22, 18, 14, 28, "wall_cream", "bands")
    far = Mesh()
    for x, y, w, h in ((-19, 130, 12, 34), (19, 125, 12, 42), (-9, 210, 11, 16), (9, 220, 10, 22), (-28, 150, 16, 60), (32, 150, 16, 55)):
        far.box((x, y, h / 2), (w, 14, h), "far")
    far.build("skyline", "towers")

    rows = [(s * (SX + 4.6 + random.uniform(0, .8)), CY1 + 5.2 + i * 3.3) for s in (-1, 1) for i in range(20)]
    rows += [(s * (SX + 7.5 + i * 3.2), CY1 + 4.9 + random.uniform(0, .5)) for s in (-1, 1) for i in range(9)]
    rows += [(s * (SX + 6 + i * 3.4), CY0 - 6.5 - j * 5) for s in (-1, 1) for i in range(5) for j in range(2)]
    for i, (x, y) in enumerate(rows):
        t = Mesh()
        tree(t, x, y, random.uniform(.9, 1.2))
        t.build(f"tree{i}", "trees")

    t = Mesh()                               # greenery closes the far end of the street
    for i in range(12):
        tree(t, -22 + i * 4, 196 + 3 * (i % 2), 1.9)
    t.build("tree_end", "trees")

    k = .5
    for sx in (-1, 1):
        guardrail(f"railN{sx}", [(sx * (SX + k), CY1 + 60), (sx * (SX + k), CY1 + 4.2)])
        guardrail(f"railE{sx}", [(sx * (SX + 4.2), CY1 + k), (sx * (SX + 40), CY1 + k)])
        guardrail(f"railS{sx}", [(sx * (SX + k), CY0 - 4.2), (sx * (SX + k), CY0 - 30)])
        guardrail(f"railW{sx}", [(sx * (SX + 4.2), CY0 - k), (sx * (SX + 40), CY0 - k)])

    traffic_light("light_far", (-SX - .9, CY1 + 1.4), (4.3, 0), (0, -1), "red")
    traffic_light("light_far_r", (SX + .9, CY1 + 1.4), (0, -3.6), (-1, 0), "blue")
    traffic_light("light_near", (SX + 1.3, CY0 - 1.4), (1.5, 0), (0, 1), "red")
    traffic_light("light_near_l", (-SX - 1.3, CY0 - 1.4), (0, -1.5), (1, 0), "blue")

    car("red", (MID - 1.2, -10.75, 0), 90, "red")
    car("teal", (MID - 3.6, -10.75, 0), 90, "teal")
    car("yellow", (-7.0, 2.9, 0), 0, "yellow")
    car("gray_hatch", (-6.0, 5.9, 0), 0, "gray")
    car("open", (1.4, -.5, 0), 180, "gray", "open")
    car("police", (5.9, -.6, 0), 180, "white", "police")


def main():
    a = arguments("street,car,diorama")
    s = reset()
    city()
    look(s)
    cams = {
        "street": (camera("street", (-.5, -20, 3.8), shift=-.10), "Street view"),
        "car": (camera("car", (3.6, -16.6, 2.5), (-.75, -10.6, .72), 45), "Red car close-up"),
        "diorama": (camera("diorama", (9, -34, 21), (.5, 3.5, 0), 33), "Diorama view"),
    }
    render(s, cams, a.views.split(","), a, 1, "city.blend")


main()
