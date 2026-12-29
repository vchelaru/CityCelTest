"""What stands around people in pictures of them. Run: Blender -b -P art/sets.py -- DIR name ..."""
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy

import kit
import realtime
from kit import Mesh

import japan
import people                                # its colors
from mathutils import Vector

flat = lambda c: (c, c, c)
kit.PALETTE.update({"plaster": ("#F6E4BC", "#F6E4BC", "#D8B890"), "glass_jar": ("#E4F6F8", "#D4EEF2", "#A4C8D4"), "boards": ("#C08850", "#B07844", "#7C4C30"), "studio": ("#8CD0D8", "#8CD0D8", "#68A8BC")})
kit.GLOW.update({"backdrop": "#BCE4E4", "black0": "#000000", "white0": "#FEFEFE", "portrait": "#7CC4D4", "daylight": "#C8ECF0"})


def mixed(c, to, u):
    return "#" + "".join(f"{round(int(c[i:i + 2], 16) * (1 - u) + int(to[i:i + 2], 16) * u):02X}" for i in (1, 3, 5))


for c in ("vermilion", "yellow", "blue", "green", "cardboard", "leaf", "wood", "pink", "orange", "white", "red"):
    kit.PALETTE[c + "_far"] = tuple(mixed(x, "#C89C68", .45) for x in kit.PALETTE[c])


def studio(m):
    m.face([(-30, -12, 0), (30, -12, 0), (30, 3, 0), (-30, 3, 0)], "studio")
    m.face([(-60, 3, -10), (60, 3, -10), (60, 3, 40), (-60, 3, 40)], "backdrop")


def card(color):
    def build(m):
        m.face([(-60, 3, -30), (60, 3, -30), (60, 3, 40), (-60, 3, 40)], color)
    return build


def shop(m):
    """Genzo's shop from inside: the counter in front, behind it shelves with what he sells, and the door curtain."""
    s = japan.Site("shop", (0, 0, 0))
    s.m, s.t = m, m                              # all in one mesh
    back = (Vector((0, 1.75, 0)), Vector((0, -1, 0)))
    m.box((0, 1.0, -.03), (9, 6, .06), "boards")
    for i in range(-14, 15):
        m.box((i * .32, 1.0, .002), (.012, 6, .004), "wood_dark")
    m.box((0, 1.85, 1.5), (9, .2, 3.0), "plaster")
    m.box((0, 1.72, .40), (9, .08, .80), "wood_dark")
    for x in (-3.0, -1.25, 1.95, 3.6):
        m.box((x, 1.70, 1.5), (.13, .14, 3.0), "wood_dark")
    m.box((0, 1.70, 2.62), (9, .16, .16), "wood_dark")
    # shelves
    far = lambda c: c + "_far"                 # what stands behind the people is paler
    goods = [("jar", "vermilion"), ("jar", "yellow"), ("tin", "blue"), ("tin", "green"), ("box", "cardboard"), ("bottle", "leaf"), ("bottle", "wood"), ("tin", "pink"), ("jar", "orange"), ("box", "white"), ("bottle", "blue"), ("tin", "red")]
    k = 0
    for z in (1.02, 1.46, 1.90):
        m.box((.35, 1.56, z), (3.0, .32, .045), "wood")
        x = -1.02
        while x < 1.70:
            kind, c = goods[(k * 7 + int(z * 10)) % len(goods)]
            k += 1
            c, white = far(c), far("white")
            at = z + .022
            if kind == "jar":
                m.cyl((x, 1.54, at), (x, 1.54, at + .19), .085, c, seg=16)
                m.cyl((x, 1.54, at + .19), (x, 1.54, at + .225), .07, white, seg=16)
            elif kind == "tin":
                m.cyl((x, 1.54, at), (x, 1.54, at + .24), .075, c, seg=16)
                m.cyl((x, 1.54, at + .08), (x, 1.54, at + .16), .077, white, seg=16)
            elif kind == "bottle":
                m.cyl((x, 1.54, at), (x, 1.54, at + .19), .05, c, seg=12)
                m.cyl((x, 1.54, at + .19), (x, 1.54, at + .29), .02, c, seg=10)
            else:
                m.box((x, 1.54, at + .09), (.22, .2, .18), c)
            x += .235 if kind == "box" else .20
    # the way in on the left, bright from the street
    m.box((-2.12, 1.73, 1.12), (1.5, .05, 2.24), "chrome")
    s.flat(back, [(-2.82, .05), (-1.42, .05), (-1.42, 2.2), (-2.82, 2.2)], "daylight", .06)
    m.box((-2.12, 1.68, 1.12), (.05, .06, 2.24), "wood_dark")
    s.noren(back, "たばこ", -2.12, 1.74, 1.45, .52, "indigo", "white", .12)
    s.sign(back, "お茶", 2.75, 1.75, .42, .95, "white", "ink", .03, 0, True, "wood_dark")
    s.sign(back, "切手", 3.18, 1.62, .32, .70, "yellow", "red", .03, 0, True)
    # counter
    m.box((.85, .10, .36), (2.7, .56, .72), "wood")
    for i in range(6):
        m.box((-.30 + i * .46, -.185, .36), (.40, .02, .56), "boards")
    m.box((.85, .10, .745), (2.86, .70, .055), "wood_dark")
    # on it: the parcel, a bell, candy
    m.box((.80, .02, .90), (.42, .30, .25), "cardboard")
    m.box((.80, .02, .90), (.05, .304, .254), "scarlet")
    m.box((.80, .02, .90), (.424, .05, .254), "scarlet")
    for a in (-1, 1):
        m.ball(Vector((.80 + a * .055, .02, 1.05)), .045, "scarlet", .7, 6, 10)
    m.cyl((1.62, .0, .775), (1.62, .0, 1.03), .11, "glass_jar", seg=18)
    m.cyl((1.62, .0, 1.03), (1.62, .0, 1.075), .085, "red", seg=18)
    for i, c in enumerate(("pink", "yellow", "leaf", "orange", "white", "pink", "blue")):
        m.ball(Vector((1.62 + .055 * ((i * 5) % 3 - 1), -.085, .83 + .027 * i)), .034, c, 1, 5, 8)
    # a lamp
    m.cyl((.25, .75, 2.05), (.25, .75, 3.2), .010, "black", seg=6)
    m.cyl((.25, .75, 1.98), (.25, .75, 2.12), .20, "bright", seg=20)


SETS = {"studio": studio, "shop": shop, "black": card("black0"), "white": card("white0"), "blue": card("portrait")}

if __name__ == "__main__":
    folder, *names = sys.argv[sys.argv.index("--") + 1:]
    for name in names:
        sc = kit.reset()
        m = Mesh()
        SETS[name](m)
        if m.v:
            m.build(name, "ground")
        bpy.context.view_layer.update()
        realtime.export(os.path.join(folder, name + ".mesh"), [o for o in sc.objects if o.type == "MESH" and not o.hide_render])
