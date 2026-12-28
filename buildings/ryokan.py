"""ryokan: a wooden inn of three floors, with red balconies and a row of lanterns."""
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters. A floor is 3 m, a door 2 m."""
    s = Site(name, (0, 0, 0))
    front, left, right = walls(width, depth)
    W, high = width, 9.0

    s.m.box((0, depth / 2, .15), (W + .1, depth + .1, .3), "stone")
    s.m.box((0, depth / 2, high / 2), (W, depth, high), "wall_cream")
    gable(s, W, depth, high, 2.4, "roof_gray", .9)
    gable_end(s, W, depth, high, 2.4, "wall_cream")
    for wall, span in ((front, W), (left, depth), (right, depth)):
        s.slab(wall, 0, .9, span + .06, 1.2, .06, "wood")
        k = round(span / 3)
        for i in range(k + 1):
            s.slab(wall, (i / k - .5) * (span - .1), high / 2, .22, high, .1, "wood_dark")
        for z in (3.1, 6.1):
            s.slab(wall, 0, z, span, .2, .1, "wood_dark")
    for side in (left, right):
        for u in (-depth / 4, depth / 4):
            for z in (4.7, 7.6):
                s.window(side, u, z, 1.5, 1.2, "wood_dark", 3)

    # two floors of guest rooms behind red railings
    for z in (3.3, 6.3):
        s.slab(front, 0, z + 1.35, W - .5, 1.7, .06, "yellow")
        for i in range(17):
            s.slab(front, (i / 16 - .5) * (W - .5), z + 1.35, .2 if i % 4 == 0 else .06, 1.7, .1, "wood_dark")
        s.slab(front, 0, z + 1.4, W - .5, .06, .1, "wood_dark")
        s.slab(front, 0, z + .05, W + .3, .14, .9, "wood")
        for a in (.45, .95):
            s.slab(front, 0, z + a, W + .3, .1, .1, "vermilion", .8)
        for i in range(14):
            s.slab(front, (i / 13 - .5) * (W + .2), z + .5, .1, 1.0, .1, "vermilion", .8)
    pent(s, front, 0, 3.25, W + .8, 1.5, "roof_gray", .5)

    # the door with its curtain, lattice on both sides, the name and lanterns under the eave
    s.slab(front, 0, 1.4, 3.4, 2.4, .1, "wood_dark")
    s.slab(front, 0, 1.35, 3.0, 2.2, .04, "yellow", .1)
    for i in range(7):
        s.slab(front, (i - 3) * .5, 1.35, .07, 2.2, .04, "wood_dark", .13)
    s.noren(front, "いで湯", 0, 2.05, 3.2, .85, "vermilion", "white", .2)
    for a in (-1, 1):
        s.slab(front, a * W * .32, 1.55, W * .28, 1.9, .08, "yellow")
        for i in range(12):
            s.slab(front, a * W * .32 + (i - 5.5) * W * .0245, 1.55, .09, 1.95, .1, "wood_dark", .06)
    for i in range(6):
        s.lantern(front, "宿", (i - 2.5) * W * .165, 2.35, .24, 1.05, "vermilion" if i % 2 else "white", "white" if i % 2 else "red")
    s.blade(front, W / 2 - .5, 6.3, .95, 3.4, "温泉宿", "wood_dark", "yellow", 1.0)
    # the bath at the back: a vent with steam over the roof
    s.m.box((W * .28, depth - 1.6, high + 1.5), (1.3, 1.3, 2.6), "wood_dark")
    s.m.box((W * .28, depth - 1.6, high + 2.9), (1.7, 1.7, .2), "roof_gray")
    s.done()

    # the colors that wall and roof in ryokan.txt replace
    return {"wall_cream": 1, "roof_gray": 2}
