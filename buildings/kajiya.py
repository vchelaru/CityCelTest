"""kajiya: a smithy under its own gable, boards black with soot, the fire seen through the open door, a chimney of bricks. As in Miki, Hyogo, where tools are made."""
from japan import Site, far, pent, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    high, rise, W = 4.0, 2.7, width / 2
    m.prism([(-W, 0), (W, 0), (W, high), (0, high + rise), (-W, high)], 0, depth, "wall_cream")
    for wall, span in ((front, width), (left, depth), (right, depth)):         # boards up to the eaves
        s.slab(wall, 0, 1.5, span + .08, 2.8, .05, "wood_dark")
        for i in range(0 if far() else round(span / 1.1) + 1):
            s.slab(wall, (i / round(span / 1.1) - .5) * span, 1.5, .08, 2.8, .04, "wood", .05)
    slope, over = rise / W, .5
    for k in (-1, 1):
        e = (k * (W + over), high - over * slope)
        ring = [e, (0, high + rise), (0, high + rise + .26), (e[0], e[1] + .26)]
        m.prism(ring if k < 0 else ring[::-1], -.7, depth + .5, "roof_gray")
    # the wide door: the fire at the back, and the anvil before it
    s.slab(front, -.5, 1.6, 4.3, 2.9, .06, "ink", .08)
    s.slab(front, -1.5, .95, 1.0, .85, .05, "vermilion", .19)
    x, y = W - .75, depth * .72                                                  # the chimney
    m.cyl((x, y, 2), (x, y, 8.6), .5, "wall_brick", "ink", seg=5 if far() else 10, r1=.4)
    if not far():
        m.cyl((x, y, 8.2), (x, y, 8.45), .5, "gray", seg=10)
        # the smoke hood on the ridge
        m.box((0, depth * .45, high + rise + .45), (1.5, 2.6, .9), "wood_dark")
        m.prism([(-1.15, high + rise + .85), (1.15, high + rise + .85), (0, high + rise + 1.45)], depth * .45 - 1.6, depth * .45 + 1.6, "roof_gray")
        s.slab(front, 0, high + .1, width, .22, .1, "wood_dark")
        s.slab(front, 0, high + rise * .5, .2, rise * .9, .09, "wood_dark")
        for i in range(7):
            s.slab(front, (i / 6 - .5) * 1.5, high + .75, .1, .8, .06, "wood_dark", .04)
        s.slab(front, -1.5, 1.05, 1.5, 1.5, .05, "wall_brick", .14)
        s.slab(front, -1.5, .85, .66, .5, .04, "amber", .24)
        s.slab(front, -1.5, .78, .34, .26, .03, "lamplight", .28)
        s.slab(front, .55, 2.1, 1.3, .1, .1, "wood", .14)
        for i in range(5):                                                       # hammers and tongs on their rail
            s.slab(front, .05 + i * .26, 1.75, .07, .6, .06, "chrome" if i % 2 else "gray", .16)
        m.cyl((.5, -.75, 0), (.5, -.75, .55), .3, "trunk", "wood", seg=10)
        m.box((.5, -.75, .68), (.72, .26, .26), "gray")
        m.box((.95, -.75, .74), (.3, .14, .14), "gray")
        pent(s, front, -.5, 3.5, 4.9, 1.1, "roof_gray", .35)
        # bars of iron beside the door, and the coal
        for i in range(6):
            m.cyl((W - 1.6 + i * .2, -.55, .05), (W - 1.45 + i * .18, -.12, 2.0 - (i % 3) * .2), .05, "gray" if i % 2 else "orange", seg=5)
        m.box((-W + .55, -.5, .35), (.85, .7, .7), "wood")
        m.box((-W + .55, -.5, .74), (.7, .55, .12), "ink")
        s.sign(front, "鍛冶", W - 1.05, 2.5, 1.5, .76, "white", "ink", .1, .1)
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
