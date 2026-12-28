"""NAME: builds the model of this building type. Its size on the lot is in NAME.txt."""
from japan import Site, gable, gable_end, walls


def build(name, width, depth):
    """The front wall stands at y = 0 and faces -Y, x = 0 is its middle, z is up, in meters. A floor is 3 m, a door 2 m.

    japan.py has the parts: windows, signs, roofs, balconies, lanterns, and every other building as an example.
    """
    s = Site(name, (0, 0, 0))
    front, left, right = walls(width, depth)
    high = 6.2

    s.m.box((0, depth / 2, .15), (width + .1, depth + .1, .3), "concrete")
    s.m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    gable(s, width, depth, high, 1.8, "roof_blue", .4)
    gable_end(s, width, depth, high, 1.8, "wall_cream")

    # on a wall: slab(wall, middle, height of its middle, width, height, thickness, color)
    s.slab(front, 0, 1.25, 1.5, 2.1, .07, "wood")
    s.window(front, -width * .32, 1.5, 1.7, 1.4)
    s.window(front, width * .32, 1.5, 1.7, 1.4)
    s.sign(front, "NAME", 0, 3.0, width * .7, .8, "vermilion", "white")
    for x in (-width * .25, width * .25):
        s.window(front, x, 4.8, 1.6, 1.2)
    for side in (left, right):
        for y in (-depth * .25, depth * .25):
            s.window(side, y, 1.7, 1.2, 1.1)
            s.window(side, y, 4.8, 1.2, 1.1)
    s.done()

    # the colors that wall and roof in NAME.txt replace
    return {"wall_cream": 1, "roof_blue": 2}
