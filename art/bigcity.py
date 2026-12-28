"""Pieces of the big city Tenjin: large street trees in clumps of two or three greens."""
import math
import random

import bpy

from kit import MATS, Mesh

# leaves: (light, mid, shadow) of the clumps low in the crown, in its middle and on top. Not in the palette: no copy is painted with them
LEAVES = {
    "zelkova_low": ("#44A848", "#2C8C48", "#145848"), "zelkova_mid": ("#6CCC4C", "#3CA448", "#1C6C4C"), "zelkova_top": ("#A4E45C", "#64C450", "#2C8450"),
    "camphor_low": ("#2C8C50", "#1C7048", "#104C48"), "camphor_mid": ("#48AC50", "#2C8C4C", "#18604C"), "camphor_top": ("#78CC58", "#48A850", "#24744C"),
    "ginkgo_low": ("#70B040", "#4C9444", "#28644C"), "ginkgo_mid": ("#9CD048", "#6CB044", "#387848"), "ginkgo_top": ("#CCEC64", "#98CC4C", "#54904C"),
    "cherry_low": ("#F4A4C4", "#E08CB4", "#A86098"), "cherry_mid": ("#FFC4DC", "#F8A4C8", "#C878A8"), "cherry_top": ("#FFE8F4", "#FFCCE0", "#E494BC"),
}

# trunk height and radius of the crown, as shares of the whole height; how pointed it is; clumps in each ring, from below
SHAPES = {"zelkova": (.30, .37, 0, (7, 8, 5)), "camphor": (.24, .43, 0, (8, 9, 5)), "ginkgo": (.20, .24, 1, (6, 6, 5, 3)), "cherry": (.26, .46, 0, (8, 7, 4))}


def crown(name, sort, seed, height):
    """A street tree of this height. Its clumps get lighter toward the top, so that they read apart in light and in shade."""
    dice = random.Random(f"{sort} {seed}")
    for color in LEAVES:                         # only their names matter: realtime.colors looks them up
        MATS.setdefault(color, bpy.data.materials.get(color) or bpy.data.materials.new(color))
    stem, wide, pointed, rings = SHAPES[sort]
    low, r = stem * height, wide * height
    high = height - low
    m = Mesh()
    m.cyl((0, 0, 0), (0, 0, low + high * .25), .024 * height, "trunk", seg=8, r1=.016 * height)
    for i in range(3):                           # boughs up into the crown
        a = i * 2.1 + dice.random()
        m.cyl((0, 0, low * .8), (math.cos(a) * r * .5, math.sin(a) * r * .5, low + high * .3), .012 * height, "trunk", seg=6, r1=.007 * height)
    if not pointed:
        m.ball((0, 0, low + high * .5), r * .72, sort + "_low", high * .42 / (r * .72), 6, 10)
    for k, count in enumerate(rings):
        t = k / (len(rings) - 1)
        color = sort + ("_low" if t < .3 else "_mid" if t < .8 else "_top")
        out = r * ((1 - t) * .8 + .1 if pointed else (.70, .62, .26)[k])
        z = low + high * ((.16 + .66 * t) if pointed else (.26, .56, .80)[k])
        size = r * (.44 - .12 * t if pointed else (.40, .42, .40)[k]) * (1.35 if pointed else 1)
        start = dice.random() * 6.28
        for i in range(count):
            a = start + (i + dice.uniform(-.2, .2)) * math.tau / count
            far = out * dice.uniform(.88, 1.1)
            s = size * dice.uniform(.85, 1.15)
            c = (far * math.cos(a), far * math.sin(a), z + dice.uniform(-.05, .05) * high)
            m.ball(c, s, color, .82, 6, 10)
            if not pointed and k > 0 or pointed and k == 1:            # a smaller clump of the next lighter green sits on it
                m.ball((c[0] * 1.06, c[1] * 1.06, c[2] + s * .38), s * .66, sort + ("_mid" if t < .3 else "_top"), .74, 5, 8)
    m.build(name, "trees")
