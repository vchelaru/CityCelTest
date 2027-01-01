"""emptyplot: a plot for sale at the edge of a town, with stakes, a rope and a wooden sign, as in the new suburbs of Chiba around 1990."""
import math

from mathutils import Vector

from japan import Site, far


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    half = width / 2
    # stakes with a rope, open at the back, where the fields begin, and on the right of the front, so that a car can drive in and turn
    ropes = [[(-half, depth * i / 4) for i in (4, 3, 2, 1, 0)] + [(-half + 3.4, 0), (-half + 6.8, 0)], [(half, depth * i / 4) for i in range(5)]]
    stakes = [stake for rope in ropes for stake in rope]
    for x, y in stakes:
        m.box((x, y, .45), (.1, .1, .9), "wood")
        if not far():
            m.box((x, y, .88), (.12, .12, .1), "red")
    if not far():
        for (a, b), (c, d) in (pair for rope in ropes for pair in zip(rope, rope[1:])):
            m.cyl((a, b, .78), ((a + c) / 2, (b + d) / 2, .66), .025, "straw", seg=4)
            m.cyl(((a + c) / 2, (b + d) / 2, .66), (c, d, .78), .025, "straw", seg=4)
    # the sign, to be read from both ways of the road
    for y in (1.3, 3.3):
        m.box((-3, y, 1.4), (.12, .12, 2.8), "wood")
    m.box((-3, 2.3, 2.0), (.1, 2.5, 1.5), "white")
    m.box((-3, 2.3, 2.82), (.16, 2.7, .14), "wood")
    for k in (-1, 1):
        wall = (Vector((-3 + k * .05, 2.3, 0)), Vector((k, 0, 0)))
        s.text(wall, "売地", 0, 2.0, 2.3, 1.25, "red", .012)
    # weeds
    for i in range(0 if far() else 22):
        x, y = math.sin(i * 2.4) * (1 + i * .28), depth / 2 + .8 + math.cos(i * 2.4) * (1 + i * .21)
        for k in range(3):
            lean = i + k * 2.1
            m.cyl((x, y, 0), (x + .4 * math.cos(lean), y + .4 * math.sin(lean), .4 + .1 * (i % 4)), .13, "verge" if i % 3 else "leaf", seg=3, r1=.01)
    s.done()
