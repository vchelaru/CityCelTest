"""zaimokuya: a timber yard: boards stand on end in an open shed, trunks lie before it. As the timber merchants of Shin-Kiba, Tokyo."""
from japan import Site, far, walls

WOODS = ("crate", "wood", "straw", "wood", "crate", "cardboard")


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    front, left, right = walls(width, depth)
    half, low, high = width / 2, 6.0, 8.4
    # the shed: a roof that rises toward the street, on posts, closed at the back and the sides
    m.box((0, depth - .1, low / 2), (width, .2, low), "wood_dark")
    for k in (-1, 1):
        m.box((k * half, (1.5 + depth) / 2, low / 2), (.2, depth - 1.5, low), "wood_dark")
    m.hexa([(-half - .4, -1.0, high), (half + .4, -1.0, high), (half + .4, depth + .4, low), (-half - .4, depth + .4, low)],
           [(-half - .4, -1.0, high + .3), (half + .4, -1.0, high + .3), (half + .4, depth + .4, low + .3), (-half - .4, depth + .4, low + .3)], "roof_gray")
    bays = 4
    for i in range(bays + 1):
        x = -half + .15 + (width - .3) * i / bays
        if i in (0, bays) or not far():
            m.box((x, .15, high / 2), (.3, .3, high), "wood")
    m.box((0, .1, high - .75), (width, .24, 1.3), "wall_cream")
    if not far():
        s.sign(front, "渡瀬材木店", -1.0, high - .75, 9.6, 1.1, "wall_cream", "ink", .05, .05)
        s.slab(front, -1.0, high - 1.55, 9.6, .16, .16, "lamplight", .1)
    # boards on end, the longest in the middle of each bay
    n = 2 if far() else 9
    m.box((0, 3, 2.4), (width - .4, .1, 4.8), "ink")
    for b in range(bays):
        x0 = -half + .5 + (width - .3) * b / bays
        wide = (width - .3) / bays - .7
        for i in range(n):
            x = x0 + wide * (i + .5) / n
            tall = 4.9 if far() else 4.2 + 1.5 * (1 - abs(i / (n - 1) * 2 - 1)) + ((i * 5 + b * 3) % 4) * .18
            w = wide / n * .86
            m.hexa([(x - w / 2, .9, .1), (x + w / 2, .9, .1), (x + w / 2, 1.1, .1), (x - w / 2, 1.1, .1)],
                   [(x - w / 2, 1.9, tall), (x + w / 2, 1.9, tall), (x + w / 2, 2.1, tall), (x - w / 2, 2.1, tall)], WOODS[(i + b * 2) % len(WOODS)])
    # trunks with pale ends, in a pile between stakes, and sawn beams on blocks
    for z, xs in ((.42, (0, 1, 2, 3)), (1.12, (.5, 1.5, 2.5)), (1.82, (1, 2))):
        for k in xs if not far() else xs[:1]:
            y = -1.7 - k * .82
            m.cyl((-half + .6, y, z), (-half + 7.4, y, z), .4, "trunk", "straw", seg=5 if far() else 10)
    if not far():
        for x in (-half + 1.6, -half + 6.4):
            for y in (-1.15, -4.75):
                m.box((x, y, .8), (.16, .16, 1.6), "wood_dark")
        for x in (half - 5.6, half - 1.6):
            m.box((x, -2.4, .1), (.25, 1.9, .2), "wood_dark")
    for z in range(1 if far() else 4):
        for i in range(1 if far() else 4):
            m.box((half - 3.6, (-2.4 if far() else -1.75 - i * .45), .35 + z * .36), (5.6, 1.7 if far() else .4, .3), ("crate", "straw")[z % 2])
    s.done()
    return {"wall_cream": 1, "roof_gray": 2}
