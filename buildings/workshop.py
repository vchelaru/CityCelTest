"""workshop: a small metal workshop of two floors with a saw-tooth roof, like the family factories of Higashiosaka and Ota, Tokyo, around 1975."""
import bigcity
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    front, left, right = walls(width, depth)
    high = 5.6
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_blue")
    m.box((0, depth / 2, high + .1), (width + .3, depth + .3, .25), "gray")
    # three teeth of the roof, steep and of glass to the back
    for i in range(3):
        y = .2 + i * (depth - .4) / 3
        for k in range(1 if far else 3):
            t = (depth - .4) / 3
            part = t if far else t * (3 - k) / 3
            m.box((0, y + t - part / 2, high + .5 + k * .55), (width - .2, part, .56), "roof_gray")
    # the open bay: dark inside, a lathe, a stack of pipes
    s.slab(front, -1.6, 1.9, 6.6, 3.6, .06, "ink")
    s.slab(front, -1.6, 3.55, 6.6, .5, .16, "gray")
    s.slab(front, -.6, 4.75, 7.6, .9, .1, "white")               # its name comes from the plan
    s.door(front, 3.6, 1.2, 2.1)
    s.window(front, 4.2, 4.6, 1.5, 1.0)
    if not far:
        m.box((-3.2, -.5, .55), (1.6, .8, 1.1), "teal")
        m.box((-3.2, -.5, 1.3), (.6, .6, .5), "gray")
        for i, c in enumerate(("chrome", "rust", "chrome", "chrome")):
            m.cyl((-1.4 + i * .28, -.35, .2), (-1.1 + i * .28, -.12, 3.0), .1, c if c != "rust" else "orange", seg=6)
        for i, c in enumerate(("blue", "vermilion")):
            m.cyl((1.9 + i * .7, -.5, 0), (1.9 + i * .7, -.5, .95), .3, c, seg=10)
        for wall in (left, right):
            for u in (-3, 0, 3):
                s.window(wall, u, 3.9, 1.7, 1.2)
            s.ac(wall, 1.5, 1.2)
        m.cyl((4.2, depth * .8, high), (4.2, depth * .8, high + 3.4), .22, "gray", seg=8)
    s.done()
    return {"wall_blue": 1}
