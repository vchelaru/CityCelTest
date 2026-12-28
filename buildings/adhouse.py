"""adhouse: three floors of shops, and on the roof a painted billboard as high as the house."""
from bigcity import antenna, board, tank
from japan import Site, walls


def build(name, width, depth):
    s = Site(name, (0, 0, 0))
    m = s.m
    high = 10.2
    front, left, right = walls(width, depth)
    m.box((0, depth / 2, high / 2), (width, depth, high), "wall_cream")
    m.box((0, depth / 2, high + .3), (width + .2, depth + .2, .6), "wall_cream")
    for u, word, ground, cloth in ((-width / 4, "レコード", "yellow", ("orange", "white")), (width / 4, "ゲーム", "pink", ("blue", "white"))):
        s.slab(front, u, 1.6, width / 2 - .7, 2.7, .06, "towerglass")
        s.door(front, u, 1.7, 2.1)
        s.awning(front, u, 3.5, width / 2 - .4, 1.4, cloth)
        s.sign(front, word, u, 4.3, width / 2 - .5, 1.0, ground, "ink")
    for z in (6.1, 8.7):
        for i in range(4):
            s.window(front, (i - 1.5) * width / 4.2, z, 2.0, 1.5)
        for wall in (left, right):
            for u in (-3, 3):
                s.window(wall, u, z, 1.4, 1.2)
            s.ac(wall, 0, z - .4)
    s.blade(front, width / 2 - .4, 7.2, 1.0, 4.4, "カラオケ", "blue", "white")
    board(s, 0, 1.4, high + .4, width - .6, 7.4, "コーラ", "red", "white", ("yellow", "white"))
    tank(s, 2.6, depth * .72, high + .6)
    antenna(s, -3, depth * .7, high + .6)
    s.done()
    return {"wall_cream": 1}
