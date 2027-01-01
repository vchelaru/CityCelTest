"""Ram bars for the noses of the cars to drive, one piece for each: bar_<car>, and bar alone for the small one, as its carbody. The game merges one into the model of the
car it is on, as the loads of loads.py. Each stands before the bumper: a thick pipe around the lamps, so that they stay free, with its ends bent back to the fenders, and a
hoop in the middle that stands higher. Looked up in photos of the bull bars of off-road cars of the 90s.
"""
import math

from mathutils import Vector

from kit import Mesh

# x: of the pipes' middle, at the lower and at the upper one. y: half the width. low, high: of the pipes around the lamps. hoop: half its width and its top. r: of the pipes. back: how far the ends reach back
CARS = {
    "kei": dict(x=(1.575, 1.56), y=.69, low=.40, high=.755, hoop=(.255, .88), r=.040, back=.13),
    "sports": dict(x=(2.035, 2.02), y=.83, low=.265, high=.505, hoop=(.34, .61), r=.036, back=.14),
    "offroad": dict(x=(1.79, 1.75), y=.72, low=.60, high=1.09, hoop=(.145, 1.22), r=.044, back=.15),
    "oldhatch": dict(x=(2.055, 2.03), y=.79, low=.37, high=.695, hoop=(.28, .81), r=.040, back=.14),
    "super": dict(x=(2.455, 2.44), y=.86, low=.225, high=.405, hoop=(.24, .56), r=.038, back=.20),
    "storm": dict(x=(2.345, 2.34), y=.90, low=.47, high=.945, hoop=(.42, 1.10), r=.048, back=.15),
    "van": dict(x=(2.175, 2.15), y=.79, low=.39, high=.885, hoop=(.33, 1.03), r=.044, back=.15),
}
SIDES = 10


def rounded(points, radius, closed=False, steps=4):
    """The way through these points with round corners."""
    out, n = [], len(points)
    for i, p in enumerate(points):
        if not closed and i in (0, n - 1):
            out.append(Vector(p)); continue
        p, a, b = Vector(p), Vector(points[i - 1]), Vector(points[(i + 1) % n])
        r = min(radius, (a - p).length * .48, (b - p).length * .48)
        a, b = p + (a - p).normalized() * r, p + (b - p).normalized() * r
        out += [a.lerp(p, t / steps).lerp(p.lerp(b, t / steps), t / steps) for t in range(steps + 1)]
    return out


def pipe(m, way, r, mat, closed=False):
    """A round pipe along a way, in one piece, with its ends closed."""
    n, first, up = len(way), len(m.v), None
    for i, p in enumerate(way):
        a = way[i - 1] if i or closed else p
        b = way[(i + 1) % n] if i < n - 1 or closed else p
        along = ((p - a).normalized() + (b - p).normalized()).normalized()
        if up is None:
            up = along.cross(Vector((1, 0, 0)) if abs(along.x) < .9 else Vector((0, 0, 1)))
        up = (up - along * up.dot(along)).normalized()
        side = along.cross(up)
        for k in range(SIDES):
            t = math.tau * k / SIDES
            m.v.append(tuple(p + (up * math.cos(t) + side * math.sin(t)) * r))
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        for k in range(SIDES):
            c = (k + 1) % SIDES
            m._f((first + i * SIDES + k, first + i * SIDES + c, first + j * SIDES + c, first + j * SIDES + k), mat, True)
    if not closed:
        m._f(range(first + SIDES - 1, first - 1, -1), mat)
        m._f(range(first + (n - 1) * SIDES, first + n * SIDES), mat)


def build(name, car):
    c = CARS[car]
    (x0, x1), y, low, high, (half, top), r, back = c["x"], c["y"], c["low"], c["high"], c["hoop"], c["r"], c["back"]
    at = lambda z: x0 + (x1 - x0) * (z - low) / (high - low)
    m = Mesh()
    # around the lamps: two long pipes that meet in a round end on each side, which is bent back
    ends = lambda s: [(x0, s * (y - .10), low), (x0 - back, s * y, low + (high - low) * .12), (x1 - back, s * y, high - (high - low) * .12), (x1, s * (y - .10), high)]
    pipe(m, rounded([*ends(1), *ends(-1)[::-1]], (high - low) * .34, True), r, "chrome", True)
    # the hoop, thicker, in front of them
    f = r * 1.05
    pipe(m, rounded([(x0 + f, -half, low - r * .8), (at(top) + f, -half * .90, top), (at(top) + f, half * .90, top), (x0 + f, half, low - r * .8)], .09), r * 1.12, "chrome")
    # rubber where it pushes, and what holds it to the car
    for s in (-1, 1):
        mid = (low + high) / 2
        m.box((at(mid) + f + r * .95, s * half * .96, mid), (r * 1.3, r * 2.5, (high - low) * .50), "trim")
        m.box((x0 - .07, s * half, low + r * .2), (.15, r * 1.5, r * 2.2), "trim")
    m.build(name, "cars")

