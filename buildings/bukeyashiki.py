"""bukeyashiki: the low house of a samurai behind a wall of dark boards, with a small roof over its gate and old trees. As in Kakunodate, Akita."""
import bigcity
from japan import Site, gable, gable_end, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    far = getattr(bigcity, "FAR", False)
    W = width
    # the wall along the street, with a gap for the gate, and its sides
    gate = W * .2
    for a, b in ((-W / 2, gate - 1.5), (gate + 1.5, W / 2)):
        m.box(((a + b) / 2, .25, .22), (b - a, .5, .44), "stone")
        m.box(((a + b) / 2, .25, 1.15), (b - a, .24, 1.5), "wall_cream")
        m.box(((a + b) / 2, .25, 1.98), (b - a + .1, .8, .14), "roof_gray")
        m.box(((a + b) / 2, .25, 2.12), (b - a + .1, .3, .16), "roof_gray")
        if not far:
            n = round((b - a) / 1.2)
            for i in range(n + 1):
                m.box((a + (b - a) * i / n, .1, 1.15), (.1, .1, 1.5), "wood_dark")
    for a in (-1, 1):
        m.box((a * (W / 2 - .12), depth / 2, .95), (.24, depth, 1.9), "wall_cream")
        m.box((a * (W / 2 - .12), depth / 2, 1.95), (.6, depth + .2, .14), "roof_gray")
    # the gate: two posts, a beam, doors that stand open, a tiled roof
    for a in (-1.4, 1.4):
        m.box((gate + a, .3, 1.35), (.32, .32, 2.7), "wood_dark")
    m.box((gate, .3, 2.65), (3.6, .3, .3), "wood_dark")
    gable(s, 3.6, 1.0, 2.85, .75, "roof_gray", .45, x=gate, y=.3)
    gable_end(s, 3.6, 1.0, 2.85, .75, "wood_dark", x=gate, y=.3)
    for a in (-1, 1):
        m.box((gate + a * 1.2, .95, 1.2), (.1, 1.2, 2.2), "wood")
    for i in range(3):
        m.box((gate, 1.5 + i * 1.3, .05), (1.3, .9, .1), "stone")
    # the house: one floor under a high hipped-looking roof, paper doors on a veranda
    w, d, y0, h = W * .72, depth * .5, depth * .45, 3.3
    x = -W * .04
    m.box((x, y0 + d / 2, .25), (w + .3, d + .3, .5), "stone")
    m.box((x, y0 + d / 2, h / 2), (w, d, h), "white")
    front = walls(w, d)[0]
    front = (front[0] + type(front[0])((x, y0, 0)), front[1])
    s.slab(front, 0, 1.5, w * .8, 2.1, .06, "yellow")
    for i in range(5 if far else 15):
        s.slab(front, ((i / (4 if far else 14)) - .5) * w * .8, 1.5, .09, 2.1, .05, "wood_dark", .06)
    s.slab(front, 0, 2.62, w, .16, .1, "wood_dark")
    s.slab(front, 0, .45, w * .9, .16, 1.0, "wood")
    gable(s, w, d, h, 3.0, "roof_gray", 1.0, x=x, y=y0 + d / 2)
    gable_end(s, w, d, h, 3.0, "white", x=x, y=y0 + d / 2)
    # a pine that looks over the wall, a round bush, a lantern of stone
    px, py = -W * .36, 2.7
    m.cyl((px, py, 0), (px + .5, py + .2, 3.4), .2, "trunk", seg=4 if far else 8, r1=.12)
    for dx, dy, z, r in ((.5, .2, 3.7, 1.55), (-.7, -.2, 2.9, 1.1), (1.5, .4, 2.8, .95), (.4, .1, 4.7, 1.0)):
        m.ball((px + dx, py + dy, z), r, "leaf_dark", .45, 4 if far else 7, 6 if far else 12)
    m.ball((W * .4, 2.0, .7), .9, "leaf", .8, 4 if far else 7, 6 if far else 12)
    m.box((W * .02, 2.6, .5), (.3, .3, 1.0), "stone")
    m.box((W * .02, 2.6, 1.15), (.5, .5, .35), "stone")
    m.box((W * .02, 2.6, 1.42), (.75, .75, .16), "stone")
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
