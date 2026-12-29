"""What stands around people in pictures of them. Run: Blender -b -P art/sets.py -- DIR name ..."""
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy

import kit
import realtime
from kit import Mesh

flat = lambda c: (c, c, c)
kit.PALETTE.update({"studio": ("#8CD0D8", "#8CD0D8", "#68A8BC")})
kit.GLOW.update({"backdrop": "#BCE4E4", "black0": "#000000", "white0": "#FEFEFE", "portrait": "#7CC4D4"})


def studio(m):
    m.face([(-30, -12, 0), (30, -12, 0), (30, 3, 0), (-30, 3, 0)], "studio")
    m.face([(-60, 3, -10), (60, 3, -10), (60, 3, 40), (-60, 3, 40)], "backdrop")


def card(color):
    def build(m):
        m.face([(-60, 3, -30), (60, 3, -30), (60, 3, 40), (-60, 3, 40)], color)
    return build


SETS = {"studio": studio, "black": card("black0"), "white": card("white0"), "blue": card("portrait")}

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
