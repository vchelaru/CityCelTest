"""NAME: builds the model of this landmark. Its size, its land and what stands around it are in NAME.txt."""
from japan import Site, gable, gable_end, pent, walls


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters. A floor is 3 m, a door 2 m.

    japan.py has the parts: windows, signs, roofs, balconies, lanterns, and every other building as an example.
    """
    s = Site(name, (0, 0, 0))
    front, left, right = walls(width, depth)
    high = 17

    s.m.box((0, depth / 2, .2), (width + .8, depth + .8, .4), "concrete")
    s.m.box((0, depth / 2, high / 2), (width, depth, high), "wall_brick")
    gable(s, width, depth, high, 2.6, "roof_blue", .6)
    gable_end(s, width, depth, high, 2.6, "wall_brick")

    # on a wall: slab(wall, middle, height of its middle, width, height, thickness, color)
    s.slab(front, 0, 1.5, 1.8, 2.4, .07, "wood")
    pent(s, front, 0, 3.6, width * .7, 1.1, "roof_blue")
    s.sign(front, "NAME", 0, 4.6, width * .8, .9, "vermilion", "white")
    for wall in (front, left, right):
        for z in (7.2, 10):
            s.window(wall, 0, z, 1.4, 1.6)
        s.slab(wall, 0, 13.8, 3.8, 3.8, .12, "wood_dark")
        s.slab(wall, 0, 13.8, 3.3, 3.3, .08, "white", .12)
        s.slab(wall, 0, 14.3, .22, 1.3, .06, "ink", .2)
        s.slab(wall, .4, 13.8, .9, .22, .06, "ink", .2)
    s.done()

    # the colors that wall and roof in NAME.txt replace
    return {"wall_brick": 1, "roof_blue": 2}
