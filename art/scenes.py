"""Mock 2: three Japanese street scenes and a lineup of the buildings.

Run:  Blender -b -P scenes.py -- --out DIR [--views shopping,crossing,oldtown,lineup] [--scale 50] [--save]
"""
import os
import random
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import japan
from japan import (apartment, crossing, house, konbini, machiya, mountain, person, pole, rail_fence, ramen, shrine, station,
                   stone_lantern, street_arch, torii, track, train, vending, wires, zakkyo)
from kit import Mesh, arguments, camera, car, kei_truck, look, render, reset, sky, tower, tree


def slabs(name, items):
    """Flat ground pieces: (x0, y0, x1, y1, z, material). Raised ones get a curb."""
    m = Mesh()
    for x0, y0, x1, y1, z, mat in items:
        if z > .05:
            if z < .2:                       # sidewalks and lawns: what stands there is lifted onto them
                japan.raised.append((x0, y0, x1, y1, z))
            m.box(((x0 + x1) / 2, (y0 + y1) / 2, z / 2), (x1 - x0, y1 - y0, z), mat)
        else:
            m.face([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], mat)
    m.build(name, "ground")


def trees(name, spots, leaf="leaf"):
    for i, (x, y, size) in enumerate(spots):
        t = Mesh()
        tree(t, x, y, size, leaf)
        t.build(f"{name}{i}", "trees")


# ---------------------------------------------------------------- 1. shopping street
def shopping():
    half, front = 3.6, 5.4                   # half road width, building line
    slabs("ground", [(-200, -40, 200, 300, 0, "road"), (-40, -40, -half, 90, .14, "sidewalk"), (half, -40, 40, 90, .14, "sidewalk"),
                     (-half + .25, -40, -half + .37, 90, .012, "paint"), (half - .37, -40, half - .25, 90, .012, "paint")])
    sky()
    left = [("cafe", 5, "wall_brick", ("喫茶", "占い", "囲碁")), ("drug", 6, "wall_cream", ("歯科", "英会話", "写真")),
            ("RAMEN", 0, None, None), ("book", 7, "wall_mint", ("本", "学習塾", "カラオケ", "旅行")), ("bakery", 5, "wall_pink", ("美容室", "ピアノ", "書道")),
            ("fish", 6, "wall_gray", ("居酒屋", "寿司", "麻雀")), ("bento", 7, "wall_cream", ("内科", "眼科", "不動産")), ("cafe", 6, "wall_blue", ("ホテル", "質屋"))]
    right = [("fruit", 4, "wall_mint", ("めがね", "時計")), ("bento", 6, "wall_gray", ("カラオケ", "居酒屋", "ゲーム")),
             ("flower", 5, "wall_cream", ("美容室", "歯科", "そろばん")), ("book", 7, "wall_brick", ("古本", "英会話", "カメラ", "旅行")),
             ("drug", 5, "wall_blue", ("薬", "接骨院", "写真")), ("bakery", 6, "wall_pink", ("喫茶", "囲碁", "占い")),
             ("fish", 7, "wall_cream", ("寿司", "焼肉", "うなぎ")), ("cafe", 5, "wall_gray", ("画廊", "手芸"))]
    for side, row in ((-1, left), (1, right)):
        y = -4.2 if side < 0 else -5.4
        for i, (shop, floors, wall, words) in enumerate(row):
            w = 6.0 if shop == "RAMEN" else 5.4 + (i % 3) * .3
            place = (side * front, y + w / 2, -side * 90)
            if shop == "RAMEN":
                ramen(f"ramen{side}", place)
            else:
                zakkyo(f"shop{side}_{i}", place, floors, w, 9, wall, shop, words, side,
                       coll="buildings" if i < 5 else "towers")       # blades on the far edge, lighter lines far away
            y += w + .25
    street_arch("arch", 9.0, 4.4)
    for i, (x, y, h) in enumerate(((-14, 95, 44), (13, 100, 52), (2, 150, 30))):
        tower(f"far{i}", x, y, 13, 13, h, ("wall_gray", "wall_pink", "wall_gray")[i], ("bands", "grid", "bands")[i])
    trees("end", [(-6 + i * 3.6, 84, 1.3) for i in range(5)])

    a = [pole(f"poleL{i}", -4.35, y, sign=s, lamp=-1) for i, (y, s) in enumerate(((-1.0, "ひだまり町"), (16, "ひだまり町"), (33, None), (50, None)))]
    b = [pole(f"poleR{i}", 4.35, y, transformer=i % 2 == 0) for i, y in enumerate((6.5, 24, 41))]
    wires("wiresL", *a)
    wires("wiresR", *b)
    wires("wiresX", a[1][:2], b[1][:2], a[2][:2])

    car("taxi", (-1.75, 1.3, 0), 90, "yellow", "taxi")
    kei_truck("truck", (2.55, 4.6, 0), -90)
    car("teal", (-1.7, 19, 0), 90, "teal")
    car("red", (1.7, 25, 0), -90, "red")
    vending("vend1", (4.62, .15, -90), "red")
    vending("vend2", (4.62, 5.4, -90), "blue")
    for i, (x, y, t, c, l, h, k, bag) in enumerate((
            (-4.35, 3.6, 180, "white", "red", "wood_dark", True, "yellow"), (-4.0, 6.4, 0, "blue", "indigo", "black", False, None),
            (4.2, 2.6, 180, "pink", "indigo", "wood", False, "white"), (.6, 11.5, -90, "yellow", "blue", "black", True, "red"),
            (-.4, 12.0, -90, "green", "wood_dark", "wood_dark", False, None), (4.2, 10.4, 0, "orange", "indigo", "black", False, "blue"),
            (-4.1, 11.3, 180, "teal", "white", "wood", False, None), (4.1, 15, 180, "white", "blue", "black", True, None))):
        person(f"person{i}", x, y, t, c, l, h, k, bag)
    return camera("shopping", (.15, -10.5, 2.5), lens=27, shift=.10), "Shopping street"


# ---------------------------------------------------------------- 2. neighborhood corner with a crossing
def neighborhood():
    rw = 3.2
    rail = 17.0
    slabs("ground", [(-200, -60, 200, 300, 0, "road"),
                     (-60, -.6, -rw, 13.2, .14, "sidewalk"), (rw, -.6, 60, 13.2, .14, "sidewalk"),
                     (-60, 21, -rw, 120, .14, "grass"), (rw, 21, 60, 120, .14, "grass"),
                     (-60, -40, -rw, -8.4, .14, "sidewalk"), (rw, -40, 60, -8.4, .14, "sidewalk"),
                     (-rw + .2, 2.2, -rw + .32, 13, .012, "paint"), (rw - .32, 2.2, rw - .2, 13, .012, "paint"),
                     (-rw + .2, 21.5, -rw + .32, 90, .012, "paint"), (rw - .32, 21.5, rw - .2, 90, .012, "paint"),
                     (-rw + .3, 12.4, -.1, 12.75, .012, "paint"),
                     *[(-rw + .35 + i * .82, -.2, -rw + .80 + i * .82, 1.7, .012, "paint") for i in range(8)],
                     *[(-40 + i * 3.4, -4.55, -38.2 + i * 3.4, -4.43, .012, "paint") for i in range(24)]])
    sky()
    konbini("konbini", (-10.4, 2.2, 0))
    vending("vend1", (-15.3, 1.35, 0), "red")
    vending("vend2", (-14.1, 1.35, 0), "white", "あったか")
    house("house1", (9.4, 3.6, 0), wall="wall_cream", tile="roof_blue")
    house("house2", (19.8, 3.8, 0), wall="wall_mint", tile="roof_brown")

    track("track", rail, -60, 60)
    slabs("deck", [(-rw, rail - 2.0, rw, rail + 2.0, .30, "bumper")])
    train("train", -3.4, rail, 3)
    crossing("cross1", -rw - .35, 13.4, 1, 3.0)
    crossing("cross2", rw + .35, 13.4, -1, 3.0)
    for side in (-1, 1):
        rail_fence(f"fence{side}", 13.9, *sorted((side * (rw + 1.4), side * 50)))
        rail_fence(f"fenceB{side}", 20.2, *sorted((side * (rw + 1.4), side * 50)))

    apartment("flats", (-15, 28, 0), panel="wall_blue")
    house("house3", (10, 27, 0), wall="wall_pink", tile="roof_gray", fence=False)
    house("house4", (20, 28, 0), wall="wall_cream", tile="roof_brown", fence=False)
    apartment("flats2", (30, 48, 0), 20, 8, 6, "wall_cream", "wall_mint")
    trees("row", [(-5.4, 24.5, 1.0), (5.2, 24.2, .95), (15, 25.5, .9), (-26, 25, 1.2), (-31, 27, 1.3), (27, 26, 1.1), (33, 27, 1.2)]
          + [(-50 + i * 5.2, 62 + (i % 3) * 3, 2.1) for i in range(20)])
    trees("cherry", [(5.0, 9.6, .8), (14.7, 4.6, .72)], "blossom")

    a = [pole(f"poleA{i}", -rw - .8, y, sign=s, lamp=-1) for i, (y, s) in enumerate(((1.0, "ひだまり町"), (23.5, None), (42, None)))]
    b = [pole(f"poleB{i}", x, .1, along=(1, 0), transformer=i != 1, lamp=-1) for i, x in enumerate((-19.5, 4.4, 15, 26))]
    wires("wiresA", *a, sag=.5)
    wires("wiresB", b[0], b[1], b[2], b[3], sag=.5)
    wires("wiresX", a[0][:4], b[1][:4])

    kei_truck("truck", (1.65, 8.2, 0), -90)
    car("red", (-8.4, -2.9, 0), 0, "red")
    car("taxi", (4.3, -5.75, 0), 180, "yellow", "taxi")
    for i, (x, y, t, c, l, h, k, bag) in enumerate((
            (-5.4, .5, 90, "pink", "indigo", "wood", True, "white"), (-2.6, 10.6, 180, "blue", "white", "black", False, None),
            (-1.9, 10.9, 180, "yellow", "red", "wood_dark", True, None), (6.7, .1, -90, "white", "indigo", "black", False, "red"))):
        person(f"person{i}", x, y, t, c, l, h, k, bag)
    return camera("crossing", (-.6, -21, 7.2), lens=33, shift=-.09), "Neighborhood crossing"


# ---------------------------------------------------------------- 3. old town and shrine
def oldtown():
    half, front = 3.4, 4.6
    slabs("ground", [(-300, -40, 300, 400, 0, "grass"), (-half, -40, half, 46, .012, "road"),
                     (-front - 9, -40, -half, 44, .12, "sidewalk"), (half, -40, front + 9, 44, .12, "sidewalk"),
                     (-1.25, -40, 1.25, 62, .02, "stone")])
    seams = Mesh()                           # joints between the paving stones
    for i in range(80):
        seams.box((0, -20 + i * 1.02, .02), (2.5, .05, .012), "sidewalk")
    seams.build("seams", "ground")
    sky()
    shops = [("茶", "green", "お茶", None, "roof_gray"), ("そば", "indigo", "手打そば", None, "roof_blue"), ("だんご", "pink", "だんご", None, "roof_gray"),
             ("酒", "wood", "地酒", "酒", "roof_brown"), ("うなぎ", "vermilion", "うなぎ", "名物", "roof_gray"), ("和菓子", "teal", "和菓子", None, "roof_blue"),
             ("豆腐", "white", "とうふ", None, "roof_gray"), ("宿", "indigo", "旅の宿", "宿", "roof_brown"), ("傘", "red", "和傘", None, "roof_gray"),
             ("筆", "wood", "筆と紙", None, "roof_blue"), ("薬", "green", "漢方薬", None, "roof_gray"), ("せんべい", "orange", "せんべい", "名物", "roof_brown")]
    for side in (-1, 1):
        y = -13.2
        for i in range(-1, 6):
            word, cloth, board, lamp, tile = shops[i * 2 + (side > 0)]
            w = 6.2 + (i % 2) * .6
            machiya(f"m{side}_{i}", (side * front, y + w / 2, -side * 90), w, 8, word, cloth, "ink" if cloth == "white" else "white", board, tile,
                    lamp, i % 3 != 2, "buildings" if i < 3 else "towers")
            y += w + .9
    torii("torii", (0, 40, 0), 7.0, 7.4)
    for side in (-1, 1):
        for j, y in enumerate((37.5, 44, 49, 54)):
            stone_lantern(f"lamp{side}{j}", side * (4.6 if j == 0 else 2.3), y, 1.05)
    slabs("terrace", [(-14, 58, 14, 90, 1.2, "stone"), *[(-3, 58 - (i + 1) * .5, 3, 58 - i * .5, 1.2 - (i + 1) * .2, "stone") for i in range(5)]])
    shrine("shrine", (0, 65, 0), 10, 7, 1.2)
    mountain("mountain", -12, 420, 430, 118)
    hills = Mesh()
    for x, y, r in ((-120, 230, 70), (110, 240, 80), (-40, 290, 60), (60, 300, 60), (-210, 260, 90), (220, 270, 90)):
        hills.ball((x, y, -r * .22), r, "hill", .42, 12, 28)
    hills.build("hills", "towers")
    trees("wood", [(s * (8.0 + (i % 3) * 3.0), 48 + i * 2.6, 1.7 + .2 * (i % 2)) for s in (-1, 1) for i in range(12)]
          + [(-13 + i * 4.4, 84 + (i % 2) * 2, 2.0) for i in range(7)])
    trees("cherry", [(-5.4, 42.5, 1.25), (5.6, 43, 1.3), (-5.9, 53, 1.2), (6.0, 52.4, 1.2)], "blossom")

    kei_truck("truck", (2.35, 7.6, 0), -90, "white")
    for i, (x, y, t, c, l, h, k, bag) in enumerate((
            (-.7, 3.6, 180, "pink", "pink", "black", True, "red"), (.25, 3.9, 180, "blue", "indigo", "wood_dark", False, None),
            (-2.6, 9.5, 90, "white", "indigo", "black", False, None), (.6, 17, 0, "orange", "wood_dark", "black", False, "green"),
            (-.6, 24, 180, "red", "white", "wood", True, None), (2.5, 15, -90, "green", "blue", "black", False, None),
            (.3, 33, 180, "yellow", "blue", "black", False, None))):
        person(f"person{i}", x, y, t, c, l, h, k, bag)
    return camera("oldtown", (-.35, -9.5, 2.7), lens=30, shift=.045), "Old town and shrine gate"


# ---------------------------------------------------------------- 4. lineup
def lineup():
    slabs("ground", [(-300, -80, 300, 300, 0, "road"), (-300, -4.2, 300, 12, .10, "sidewalk"), (-300, 24, 300, 39, .10, "sidewalk"),
                     (-300, 39, 300, 300, .10, "grass"), *[(-40 + i * 4.2, -8.4, -37.6 + i * 4.2, -8.22, .012, "paint") for i in range(20)],
                     (-60, -4.62, 60, -4.5, .012, "paint"), (-60, -12.2, 60, -12.08, .012, "paint")])
    sky()
    hills = Mesh()
    for x, y, r in ((-70, 150, 48), (-15, 170, 56), (45, 155, 46), (95, 165, 55)):
        hills.ball((x, y, -r * .1), r, "hill", .40, 12, 28)
    hills.build("hills", "towers")
    trees("back", [(-52 + i * 4.6, 45 + (i % 2) * 6, 1.8 + .3 * (i % 3)) for i in range(24)]
          + [(-66 + i * 6.6, 66 + (i % 2) * 8, 2.6) for i in range(21)])
    torii("torii", (-19.5, 0, 0))
    ramen("ramen", (-11.3, 0, 0))
    machiya("machiya", (-3.9, 0, 0), lantern="そば")
    house("house", (5.3, 0, 0))
    konbini("konbini", (17.6, 0, 0))
    zakkyo("zakkyo1", (-23.4, 27, -28), 7, 5.6, 9, "wall_mint", "book", ("本", "学習塾", "カラオケ", "旅行"), 1)
    zakkyo("zakkyo2", (-13.4, 27, -28), 5, 5.4, 9, "wall_brick", "cafe", ("喫茶", "占い", "囲碁"), 1)
    apartment("flats", (0, 28, 0))
    station("station", (17.0, 28, 0))
    vending("vend1", (-7.6, .4, 0), "red")
    kei_truck("truck", (-9, -6.4, 0), 180)
    car("taxi", (2, -6.4, 0), 180, "yellow", "taxi")
    car("teal", (12, -6.4, 0), 180, "teal")
    car("red", (-3.5, -10.3, 0), 0, "red")
    kei_truck("truck2", (7, -10.3, 0), 0, "blue", False)
    person("p1", -6.6, -2.4, 0, "red")
    person("p2", 21.5, -2.0, 0, "white", "blue", skirt=True)
    person("p3", 11.2, -2.3, 60, "yellow", "blue", "black")
    return camera("lineup", (0, -66, 29), (0, 12, 6.4), 51), "Building lineup"


SCENES = {"shopping": shopping, "crossing": neighborhood, "oldtown": oldtown, "lineup": lineup}


def main():
    a = arguments(",".join(SCENES))
    for v in a.views.split(","):
        s = reset()
        japan.raised.clear()
        cam = SCENES[v]()
        look(s)
        render(s, {v: cam}, [v], a, 2, v + ".blend")


main()
