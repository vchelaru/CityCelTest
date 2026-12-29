"""hotspring: the yubatake, an open field of hot water in the middle of the village, with wooden channels and a fall."""
from japan import Site, gable, walls
from kit import tree
from mathutils import Vector


def build(name, width, depth):
    """The front edge lies at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters."""
    s = Site(name, (0, 0, 0))
    m = s.m
    W, D = width, depth
    # the basin: a rim of stone around the water. The back part lies higher, and the water falls from it into the front.
    # The floor around it is the paving of the lot, for cars to drive on, so the rim is high enough to see from one.
    x1, ya, yb, yc = W / 2 - 5, 4.5, 14.5, D - 4.5
    m.box((0, (ya + yb) / 2, .27), (2 * x1, yb - ya, .24), "teal")
    m.box((0, (yb + yc) / 2, .5), (2 * x1, yc - yb, .9), "ballast")
    m.box((0, (yb + yc) / 2, .93), (2 * x1 - .4, yc - yb - .4, .1), "teal")
    for x, y, a, b, h in ((0, ya, 2 * x1 + 1, .8, .5), (0, yc, 2 * x1 + 1, .8, 1.35), (-x1, (ya + yb) / 2, .8, yb - ya, .5), (x1, (ya + yb) / 2, .8, yb - ya, .5),
                          (-x1, (yb + yc) / 2, .8, yc - yb, 1.35), (x1, (yb + yc) / 2, .8, yc - yb, 1.35)):
        m.box((x, y, h / 2), (a, b, h), "block")
        m.box((x, y, h + .06), (a + .15, b + .15, .14), "stone")
    # wooden channels, side by side, each with a small fall at its end
    n = 7
    for i in range(n):
        x = (i - (n - 1) / 2) * 3.9
        m.box((x, (yb + yc) / 2 - .4, 1.25), (2.3, yc - yb - 1.6, .3), "wood")
        m.box((x, (yb + yc) / 2 - .4, 1.43), (1.8, yc - yb - 1.6, .1), "glass")
        for a in (-1, 1):
            m.box((x + a * 1.05, (yb + yc) / 2 - .4, 1.5), (.2, yc - yb - 1.6, .45), "wood")
        for y in (yb + 3, yb + 8, yb + 13):
            m.box((x, y, 1.66), (2.6, .28, .16), "wood_dark")
        m.box((x, yb - .55, .85), (1.7, .5, 1.25), "white")
        for a in (-.5, 0, .5):
            m.box((x + a, yb - .83, .85), (.12, .08, 1.2), "water")
    # rocks in the front pool and around it
    for x, y, r in ((-15, 6.4, 1.3), (-13.2, 5.8, .8), (14.6, 6.2, 1.2), (16, 8.2, .8), (-16.2, 9, .9), (-6, 7.2, .7), (6.6, 7.6, .8), (5.4, 7, .45)):
        m.ball((x, y, .4), r, "block", .7, 5, 8)
    # a red fence with lanterns, open in the middle, where you look in from the street
    for y, gap in ((1.6, 5), (D - 1.4, 5)):
        for a in (-1, 1):
            span = W / 2 - 1 - gap
            for z in (.6, 1.05):
                m.box((a * (gap + span / 2), y, z), (span, .1, .12), "vermilion")
            for i in range(7):
                m.box((a * (gap + span * i / 6), y, .65), (.16, .16, 1.15), "vermilion")
    # stone lanterns at the entrance, paper lanterns on ropes along both sides
    for y in (1.6, D - 1.4):
        for x in (-4.2, 4.2):
            m.box((x, y, .3), (.9, .9, .35), "block")
            m.cyl((x, y, .4), (x, y, 1.4), .2, "block", seg=8)
            m.box((x, y, 1.7), (.6, .6, .55), "yellow")
            m.cyl((x, y, 1.97), (x, y, 2.4), .65, "block", seg=6, r1=.1)
    wall = {-1: (Vector((-x1 - 1.7, 0, 0)), Vector((-1, 0, 0))), 1: (Vector((x1 + 1.7, 0, 0)), Vector((1, 0, 0)))}
    for a in (-1, 1):
        x = a * (x1 + 1.7)
        ys = [4 + 5.8 * i for i in range(6)]
        for y in ys:
            m.cyl((x, y, 0), (x, y, 4.1), .1, "wood_dark", seg=8)
        m.cyl((x, ys[0], 3.95), (x, ys[-1], 3.95), .04, "black", seg=5)
        for i in range(15):
            y = ys[0] + (i + .5) * (ys[-1] - ys[0]) / 15
            u = y if a > 0 else -y                          # u runs to the viewer's right
            s.lantern(wall[a], "湯", u, 3.35, .34, 0, "vermilion" if i % 2 else "yellow", "white" if i % 2 else "red")
    # the name of the place, low enough to look over it
    s.sign((Vector((-9.5, 2.6, 0)), Vector((0, -1, 0))), "湯ノ花温泉", 0, 2.0, 6.0, 1.2, "wood", "white", .2, rim="wood_dark")
    for x in (-12.0, -7.0):
        m.box((x, 2.75, 1), (.25, .25, 2), "wood_dark")
    # a foot bath under a small roof
    fx, fy = 12.5, 2.9
    for x in (-3, 3):
        for y in (-1, 1):
            m.box((fx + x, fy + y, 1.4), (.2, .2, 2.8), "wood_dark")
    gable(s, 6.4, 2.6, 2.8, 1.0, "roof_brown", .5, x=fx, y=fy)
    m.box((fx, fy, .35), (5, 1.1, .5), "wood")
    m.box((fx, fy, .6), (4.6, .7, .06), "teal")
    s.sign((Vector((fx, fy - 1.25, 0)), Vector((0, -1, 0))), "足湯", 0, 2.55, 1.9, .7, "indigo", "white", .1)
    for x, y in ((-21.6, 2.4), (21.6, 2.4), (-21.6, D - 2), (21.6, D - 2)):
        tree(m, x, y, .75, "blossom")
    s.done()

    # the colors that wall and roof in hotspring.txt replace
    return {"wood": 1, "roof_brown": 2}
