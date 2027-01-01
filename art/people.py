"""The people: three ways to draw them, what they can wear, and who they are.

Run:  Blender -b -P art/people.py -- --export DIR name[:pose[:mood]] ...      writes DIR/<name>_<pose>_<mood>.mesh
      Blender -b -P art/people.py -- --street name ...                         writes Content/Models/People/<name>.people, for the game
"""
import argparse
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np

import kit
import realtime
from folk import Figure, Part, V, ball, bend, calm, curve, grid, loft, loop, oval, put, ring, sheet, stroke, tube, turn, unit

flat = lambda c: (c, c, c)
kit.PALETTE.update({
    # skin, with one hard shade
    "skin1": ("#FFE2C8", "#FFE2C8", "#E6A48C"), "skin2": ("#FBCFA6", "#FBCFA6", "#D48E72"), "skin3": ("#E2A676", "#E2A676", "#AC6C54"),
    "blush1": ("#FFB8A4", "#FFB8A4", "#E08478"), "blush2": ("#F8AC88", "#F8AC88", "#CC7862"), "blush3": ("#D88C64", "#D88C64", "#A05C4C"),
    "fold1": ("#E6A48C",) * 2 + ("#C07C70",), "fold2": ("#D48E72",) * 2 + ("#A86858",), "fold3": ("#B87C58",) * 2 + ("#885040",),
    # hair
    "h_brown": ("#A8643C", "#84482C", "#50281F"), "h_black": ("#50587C", "#2E3350", "#1B1D31"), "h_gray": ("#E4E6EE", "#C4C8D6", "#8C92AC"),
    "h_tan": ("#DC9C50", "#BC7834", "#7C4A28"), "h_red": ("#D8643C", "#B44428", "#702820"), "h_dark": ("#745044", "#523630", "#302024"),
    "h_white": ("#FFFFFF", "#E8EAF2", "#A8AEC8"),
    # cloth
    "cream": ("#FFF8E4", "#F8EACC", "#C4B0A8"), "mustard": ("#FFD468", "#F4B83C", "#B87C30"), "denim": ("#5C84C4", "#4468A8", "#2C4474"),
    "navy": ("#44548C", "#303C6C", "#1E2648"), "plum": ("#A070AC", "#805090", "#50305C"), "rose": ("#FFA4AC", "#F07C8C", "#B04C68"),
    "sage": ("#A8CC9C", "#84B080", "#54785C"), "khaki": ("#D8C498", "#BCA474", "#80694C"), "slate": ("#8894AC", "#687490", "#444C68"),
    "leather": ("#B4704C", "#905438", "#5C3428"), "coal": ("#4C5064", "#343848", "#20222E"), "sky": ("#A4DCF8", "#78C0EC", "#4C88BC"),
    "scarlet": ("#F86058", "#DC3840", "#981C34"), "bright": ("#FFFFFF", "#F2F4F8", "#ACB6D0"), "coveralls": ("#6CA0D8", "#4C80BC", "#30547C"),
    "pine": ("#64A878", "#448C60", "#285440"), "oilskin": ("#FFDC50", "#FAC828", "#C08420"),
    "stub1": ("#E8C4B4", "#E8C4B4", "#CC9088"), "stub2": ("#E0B090", "#E0B090", "#BC7C68"), "stub3": ("#C48C68", "#C48C68", "#945C4C"),
    "h_steel": ("#7C84A0",) * 2 + ("#5C6480",), "eyewhite": ("#FCFCFC", "#FCFCFC", "#D0D2E8"),
})
kit.GLOW.update({
    "wrinkle": "#A45C4C", "line": "#2A1C28", "lip": "#8C3C3C", "mouth": "#8E2434", "tongue": "#F47C7C", "teeth": "#FCFCF8", "spark": "#FEFEFC",
    "iris_brown": "#A8582C", "iris_brown_d": "#4C2420", "iris_blue": "#3C90D8", "iris_blue_d": "#1C3468", "iris_green": "#4CA868", "iris_green_d": "#1C4838",
    "iris_gray": "#74809C", "iris_gray_d": "#2C3048", "sweat": "#9CDCF8", "lens": "#D8F0F8",
})

CLOTH = ("cream", "mustard", "denim", "navy", "plum", "rose", "sage", "khaki", "slate", "leather", "coal", "sky", "scarlet", "bright", "coveralls", "indigo", "pine", "oilskin")

# heads tall, height in meters, and shares of the height: half the shoulders, arm, radius of arm and leg, length of a hand, share of leg
STYLES = {
    "A": dict(heads=3.0, tall=1.34, sh=.112, arm=.27, ra=.034, rl=.046, hand=.085, leg=.29, foot=.135, neck=.028, rn=.035),
    "B": dict(heads=4.5, tall=1.52, sh=.098, arm=.355, ra=.0265, rl=.036, hand=.088, leg=.435, foot=.122, neck=.03, rn=.028),
    "C": dict(heads=5.9, tall=1.68, sh=.100, arm=.40, ra=.0215, rl=.033, hand=.092, leg=.49, foot=.118, neck=.036, rn=.026),
}
# the eyes: apart, height, half width, half height; and how wide the face is
FACES = {
    "A": dict(ex=.205, ez=.365, ew=.082, eh=.125, wide=1.0, jaw=1.0, mouth=.185, nose=.255),
    "B": dict(ex=.192, ez=.385, ew=.100, eh=.112, wide=.94, jaw=.90, mouth=.165, nose=.25),
    "C": dict(ex=.178, ez=.40, ew=.098, eh=.082, wide=.85, jaw=.80, mouth=.165, nose=.265),
}


def skull(wide, jaw, long=1):
    """In heads: chin at 0, top at 1. Broad cheeks low down, and a small chin."""
    j = jaw
    rows = [(.000, .03 * j, .03, .05, -.27), (.008, .085 * j, .075, .10, -.25), (.04, .165 * j, .16, .19, -.20), (.10, .255 * j, .26, .28, -.145),
            (.19, .345 * j ** .7, .345, .36, -.08), (.30, .415 * j ** .3, .40, .43, -.03), (.44, .445, .425, .465, 0), (.58, .448, .43, .475, 0), (.72, .415, .405, .45, 0),
            (.85, .325, .32, .36, 0), (.94, .21, .205, .235, 0), (.985, .10, .10, .115, 0), (1.0, .02, .02, .02, 0)]
    return loft([(z, w * wide, f, b, c) for z, w, f, b, c in rows], 5, 56, 2.15)


class Person:
    def __init__(self, style="B", tall=1.0, skin=1, stout=0, sh=1.0, heads=None, face=None, hair=("bob", "h_brown"), eyes="brown", iris=None, brow=None, wear=(), extras=(), old=0, lash=1, jaw=1.0,
                 pose=None, mood="calm", legs=1.0, thick=1.0, waist=1.0, neck=1.0, few=0):
        s = dict(STYLES[style])
        self.style, self.F, self.skin, self.old, self.lash, self.mood, self.eyes = style, Figure(few), f"skin{skin}", old, lash, mood, eyes
        self.tone, self.stout, self.waist = skin, stout, waist
        self.H = H = s["tall"] * tall
        self.h = H / (heads or s["heads"])
        self.face = dict(FACES[style], **(face or {}))
        self.face["jaw"] *= jaw
        p = self.pose = dict(dict(lean=(0, 0, 0), head=(0, 0, 0), hips=(0, 0, 0), L=(.17, -.05, -.97), R=(-.17, -.05, -.97), Lp=(.6, .8, 0), Rp=(-.6, .8, 0), Lh="relax", Rh="relax",
                                  Lf=(.0, 0, 0), Rf=(.0, 0, 0), Ly=8, Ry=-8, up=0, turn=0, Lk=(0, -1, 0), Rk=(0, -1, 0)), **(pose or {}))
        self.leg = s["leg"] * H * legs
        self.neck = s["neck"] * H * neck
        self.torso = H - self.h * .97 - self.neck - self.leg
        self.sh, self.ra, self.rl, self.arm, self.hand, self.foot, self.rn = s["sh"] * H * sh, s["ra"] * H * thick, s["rl"] * H * thick, s["arm"] * H, s["hand"] * H, s["foot"] * H, s["rn"] * H
        self.root = turn(z=p["turn"], to=(0, 0, p["up"] * H))
        zc = self.leg
        hips = V(*p["hips"]) * H + V(0, 0, zc)
        self.pelvis = self.root @ turn(x=p["lean"][0] * .25, y=p.get("tilt", -p["lean"][1] * .9), z=p["lean"][2] * .4, to=hips)
        self.chest = self.root @ turn(*p["lean"], to=hips)                    # its 0 is the crotch, its top the neck
        T = self.torso
        neck = put(self.chest, (0, .005 * H, T))
        x, y, z = np.add(p["head"], {"angry": (9, -4, 4), "yell": (0, 0, 0), "sad": (13, 9, 2), "surprised": (-6, 0, 0), "laugh": (-7, 5, 0), "shy": (8, -8, 0),
                                       "brave": (5, 5, 2), "worried": (4, -3, 0), "pleading": (-3, 4, 0), "relieved": (-4, 7, 0), "drowsy": (6, 10, 2), "determined": (4, -3, 3)}.get(mood, (0, 0, 0)) if p.get("act") else (0, 0, 0))
        look = turn(x + p["lean"][0] * .35, y + p["lean"][1] * .4, z + p["lean"][2] * .7)
        self.top = self.root @ look
        up = self.top[:3, :3] @ V(0, -.01 * H, self.neck)
        self.headM = self.top.copy()
        self.headM[:3, 3] = neck + up - self.top[:3, :3] @ V(0, .06 * self.h, .035 * self.h)
        self.headM[:3, :3] *= self.h
        self.F.add(tube([neck - unit(up) * self.rn * 1.2, neck + up * .5, neck + up + self.top[:3, :3] @ V(0, 0, .1 * self.h)], [self.rn * 1.12, self.rn, self.rn * 1.05], 4, 20), self.skin)
        self.rows = self.body_rows()
        self.trunk = None
        for name, *a in wear:
            getattr(self, "wear_" + name)(*a)
        self.make_head(hair, brow)
        for name, *a in extras:
            getattr(self, "with_" + name)(*a)

    # ------------------------------------------------------------ body
    def body_rows(self, off=0, low=0):
        """The trunk from the hips to the neck: height, half width, front, back, middle."""
        T, s, H = self.torso, self.sh, self.H
        st = self.stout
        r = [(-.01 * H, .70 * s, .50 * s, .55 * s), (.06 * T, .86 * s * (1 + .35 * st), .62 * s * (1 + .5 * st), .66 * s * (1 + .2 * st)), (.20 * T, .90 * s * (1 + .4 * st), .64 * s * (1 + .8 * st), .66 * s * (1 + .2 * st)),
             (.42 * T, .80 * s * self.waist * (1 + .5 * st), .60 * s * self.waist ** .5 * (1 + 1.0 * st), .56 * s * (1 + .2 * st)), (.62 * T, .86 * s * (1 + .3 * st), .64 * s * (1 + .5 * st), .58 * s * (1 + .15 * st)), (.80 * T, .93 * s, .58 * s, .56 * s), (.905 * T, .82 * s, .46 * s, .48 * s),
             (.965 * T, .56 * s, .36 * s, .40 * s), (1.0 * T, self.rn * 1.25, self.rn * 1.2, self.rn * 1.25), (1.012 * T, self.rn * 1.0, self.rn * .9, self.rn)]
        if low > 0:                              # it ends higher up
            r = [(low * T, *(np.interp(low * T, [q[0] for q in r], [q[i] for q in r]) for i in (1, 2, 3)))] + [q for q in r if q[0] > low * T + .02 * T]
        elif low < 0:                            # and lower down, over the legs
            r = [(low * T, .93 * s * (1 + .3 * st), .72 * s * (1 + .5 * st), .74 * s)] + r[1:]
        return [(z, w + off, f + off, b + off, 0) for z, w, f, b in r]

    def trunk_part(self, off=0, low=0, flare=0):
        def shape(p, u):
            if flare and u < .4:
                p = p.copy()
                p[:, :2] *= 1 + flare * (1 - u / .4)
            return p
        return loft(self.body_rows(off, low), 5, 40, 2.35, shape)

    def limb(self, side, sleeve, color, loose=1.0, cuff=None):
        """An arm: sleeve is the share of it that is covered. Its hand is set by the pose."""
        k = "L" if side > 0 else "R"
        T, p = self.torso, self.pose
        r = self.ra
        a = V(side * (self.sh * .93 - r * .55), 0, .875 * T)
        c = a + V(*p[k]) * self.arm
        e, c = bend(a, c, self.arm * .5, self.arm * .5, p[k + "p"])
        a, e, c = (put(self.chest, q) for q in (a, e, c))
        # the elbow is an arc wide enough for the sleeve, or its inside would cut through itself and leave spots of ink
        half = max(.12, math.acos(np.clip(unit(a - e) @ unit(c - e), -1, 1)) / 2)
        far = min(.46 * np.linalg.norm(a - e), r * 1.12 * max(loose, 1) * 1.22 / math.tan(half) + r * .3)
        p, q, w, u = e + unit(a - e) * far, e + unit(c - e) * far, math.sin(half), np.linspace(0, 1, 11)[:, None]
        arc = ((1 - u) ** 2 * p + 2 * u * (1 - u) * w * e + u ** 2 * q) / ((1 - u) ** 2 + 2 * u * (1 - u) * w + u ** 2)
        path = np.concatenate([a + (p - a) * u[:-1], arc, q + (c - q) * u[1:]])
        n = len(path)
        far = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
        cut = max(2, int(np.argmin(abs(far / far[-1] - sleeve))))
        up = unit(np.cross(e - a, c - e)) if np.linalg.norm(np.cross(unit(e - a), unit(c - e))) > .05 else V(0, 1, 0)
        def limbs(i0, i1, radii, color, ends):
            q = path[i0:i1 + 1]
            return self.F.add(tube(q, radii, 1, 18, 1, ends, up), color)
        if sleeve < .97:
            limbs(max(cut - 3, 0), n - 1, [r * .86, r * .8, r * .66], self.skin, (True, True))
        if sleeve > 0:
            rr = r * 1.12 * loose
            end = rr * (1.0 if sleeve < .6 else .92) * (1.12 if sleeve < .6 else 1)
            along = np.linspace(0, 1, cut + 1)
            rad = np.interp(along, [0, .33, .66, 1], [rr * .98, rr, (rr + end) / 2, end])
            fold = (1 - (unit(a - e) @ unit(c - e) * -1)) / 2                 # 0: straight, 1: folded together
            mid = 15
            for i in range(len(rad)):
                rad[i] *= 1 + min(1, fold * 2.2) * (.10 * math.exp(-((i - mid) / 3.0) ** 2) + .02 * math.cos((i - mid) * 1.7) * math.exp(-((i - mid) / 5.0) ** 2))
            calm(limbs(0, cut, rad, color, (True, False)), cut + 5, 18, 8)
            if cuff:
                d = unit(path[cut] - path[cut - 1])
                self.F.add(tube([path[cut] - d * r * .7, path[cut] + d * r * .12], [end * 1.10, end * 1.10], 1, 18, 1, (False, False), up), cuff)
        self.make_hand(k, side, c, unit(c - e), r)

    def make_hand(self, k, side, at, d, r):
        kind = self.pose[k + "h"]
        d = unit(self.root[:3, :3] @ V(*self.pose[k + "d"])) if k + "d" in self.pose else d
        n = self.root[:3, :3] @ V(*self.pose.get(k + "n", (-side, .15, 0)))
        n = unit(n - d * (n @ d))
        M = np.eye(4)
        M[:3, 0], M[:3, 1], M[:3, 2] = np.cross(n, d) * side, n, d
        M[:3, 3] = at - d * r * .2
        s, add = self.hand * 1.16, lambda p: self.F.add(p, self.skin, M)
        M[:3, :3] *= s
        self.hands = getattr(self, "hands", {})
        self.hands[k] = M

        def lines(part, rows):                   # between the fingers, on both sides
            for back in (False, True):
                self.F.paint(part, [(stroke(q, .030, 5, (.6, .3)), "line", None) for q in rows], M, .06, back, .006)
        if kind in ("fist", "hold"):
            p = add(loft([(.0, .15, .13, .13, .02), (.12, .19, .16, .16, .03), (.28, .27, .21, .22, .06), (.44, .30, .22, .25, .07), (.58, .26, .19, .22, .06), (.66, .14, .10, .12, .05)], 4, 28, 2.5))
            lines(p, [[(x, .60), (x * 1.05, .40)] for x in (-.085, .085)])
            add(tube([(.20, .10, .16), (.27, .23, .30), (.12, .33, .38), (-.01, .33, .37)], [.09, .10, .095, .08], 4, 12))
            return
        if kind == "point":
            p = add(loft([(.0, .15, .13, .13, .02), (.12, .19, .15, .16, .03), (.30, .26, .18, .22, .05), (.46, .26, .17, .22, .06), (.56, .15, .10, .14, .05)], 4, 28, 2.5))
            add(tube([(.15, 0, .36), (.16, -.01, .62), (.15, -.01, .90)], [.085, .085, .07], 4, 12))
            add(tube([(.20, .10, .16), (.27, .23, .30), (.10, .32, .38)], [.09, .10, .08], 4, 12))
            return
        curl = {"relax": .34, "open": -.02, "flat": .04}[kind]
        wide = {"relax": .90, "open": 1.12, "flat": 1.0}[kind]
        rows = []
        for z, w, t in ((0, .15, .12), (.14, .19, .125), (.32, .255, .13), (.50, .265, .12), (.68, .255, .105), (.83, .215, .085), (.92, .13, .055)):
            rows.append((z * (1 - curl * .25 * z), w * wide, t, t, curl * max(0, z - .3) ** 1.5))
        p = add(loft(rows, 4, 28, 2.4))
        lines(p, [[(x * wide * 1.05, rows[5][0] + .02), (x * wide, rows[3][0] - .02)] for x in (-.085, .085)])
        t = {"open": (.44, .02, .46), "flat": (.33, .05, .46)}.get(kind, (.25, .17, .46))
        add(tube([(.11, .03, .10), ((.13 + t[0]) / 2 + .06, t[1] * .6, .26), t], [.06, .105, .075], 4, 12))

    def feet(self):
        for k, side in (("L", 1), ("R", -1)):
            hip = put(self.pelvis, (side * self.sh * .44, 0, .015 * self.H))
            f = V(*self.pose[k + "f"]) * self.leg
            at = put(self.root, V(side * self.sh * .50, .0, .055 * self.H) + f)
            knee, at = bend(hip, at, (self.leg - .04 * self.H) * .502, (self.leg - .04 * self.H) * .502, self.root[:3, :3] @ V(*self.pose[k + "k"]))
            yield k, side, hip, knee, at

    def leg_path(self, hip, knee, at):
        return curve([hip, hip + (knee - hip) * .5, knee + (hip - knee) * .15, knee + (at - knee) * .15, knee + (at - knee) * .55, at], 5)

    def wear_legs(self, cover, color, loose=1.0, end=1.0, sock=None, sock_to=.35, cuff=None, hidden=0):
        """Trousers down to a share of the leg, and socks."""
        r = self.rl
        for k, side, hip, knee, at in self.feet():
            p = self.leg_path(hip, knee, at)
            n = len(p) - 1
            c = round(cover * n)
            up = V(0, 1, 0)
            if cover < .98:
                c0 = max(c - 3, round(hidden * n))
                skin = p[c0:round((1 - sock_to) * n) + 2] if sock and self.F.few else p[c0:]      # few triangles would let it come through the sock
                self.F.add(tube(skin, [r * 1.12, r * .92, r * .84, r * .62] if c0 < n * .4 else [r * .95, r * .84, r * .62] if len(skin) == len(p[c0:]) else [r * .95, r * .92], 1, 18, 1, (True, True), up), self.skin)
                if sock:
                    s = round((1 - sock_to) * n)
                    self.F.add(tube(p[s:], [r * .93, r * .92, r * .72], 1, 18, 1, (False, True), up), sock)
            if cover > 0:
                q = r * 1.22 * loose
                self.F.add(tube(p[:c + 1], [q * 1.16, q * 1.08, q, q * .95 * end], 1, 20, 1, (True, False), up), color)
                if cuff:
                    d = unit(p[c] - p[c - 1])
                    self.F.add(tube([p[c] - d * r * .7, p[c] + d * r * .05], [q * .95 * end * 1.09] * 2, 1, 20, 1, (False, False), up), cuff)

    def wear_shoes(self, color, sole="bright", kind="sneaker"):
        for k, side, hip, knee, at in self.feet():
            tip = self.pose.get(k + "t", 0)
            M = self.root @ turn(x=tip, z=self.pose[k + "y"])
            M[:3, 3] = at - M[:3, :3] @ V(0, 0, .055 * self.H)
            L, W, hi = self.foot, self.foot * .30, self.foot * .46
            rows = []
            for z, w, f, b in ((.0, .97, .66, .34), (.16, 1.0, .68, .35), (.40, .96, .64, .345), (.62, .82, .48, .33), (.82, .66, .28, .30), (1.0, .60, .20, .27), (1.18, .56, .17, .25)):
                rows.append((z * hi, w * W, f * L, b * L))
            if kind == "boot":
                rows += [(1.6 * hi, .60 * W, .19 * L, .25 * L), (2.2 * hi, .66 * W, .21 * L, .26 * L)]
            self.F.add(loft(rows, 4, 28, 2.4), color, M)
            if sole:
                self.F.add(loft([(0, W * 1.08, .71 * L, .38 * L), (.20 * hi, W * 1.10, .72 * L, .385 * L)], 1, 28, 2.4), sole, M)

    # ------------------------------------------------------------ clothes
    def wear_top(self, color, sleeve=.95, loose=1.0, low=0, flare=0, cuff=None, off=.004, hem=None, sleeve_color=None):
        o = off * self.H
        self.trunk = self.F.add(self.trunk_part(o, low, flare), color, self.chest)
        for side in (1, -1):
            self.limb(side, sleeve, sleeve_color or color, loose, cuff)
        if hem:
            z = low * self.torso - .012 * self.H
            self.F.add(loft([(z, *(q * 1.03 * (1 + flare) for q in self.body_rows(o, low)[1][1:4])), (z + .05 * self.torso * 2, *(q * 1.02 * (1 + flare) for q in self.body_rows(o, low)[1][1:4]))], 1, 40, 2.35), hem, self.chest)

    def wear_front(self, shapes, back=False):
        """Painted on the trunk. x in half shoulders, z in trunks."""
        s, T, H = self.sh, self.torso, self.H
        scale = lambda q: None if q is None else np.array(q, float) * (s, T)
        layers = []
        for a, c, b in shapes:
            if isinstance(a, tuple) and a[0] == "line":
                a = stroke(scale(a[1]), a[2] * H, 6, a[3])
            elif isinstance(a, tuple) and a[0] == "dot":
                a = oval(a[1] * s, a[2] * T, a[3] * H, a[4] * H, 14)
            else:
                a = scale(np.minimum(np.array(a, float), (9, 1.006)))      # above it there is nothing to paint on
            layers.append((a, c, scale(b)))
        self.F.paint(self.trunk, layers, self.chest, .03, back, .0015)

    def drape(self, part, M, r):
        """Cloth lies over the legs: what would be inside of one is moved out in front of it, or behind it. Before the part is added with M."""
        I = np.linalg.inv(M)
        s = .009 * self.H
        over = lambda y, need: y + s * np.logaddexp(0, np.clip((need - y) / s, -30, 60))          # the larger one, without a crease between them
        for k, side, hip, knee, at in self.feet():
            for a, b in ((put(I, hip), put(I, knee)), (put(I, knee), put(I, at))):
                if abs(a[2] - b[2]) < 1e-4:
                    continue
                t = (part.v[:, 2] - a[2]) / (b[2] - a[2])
                on = (t > -.05) & (t < 1.12)
                c = a + (b - a) * np.clip(t, 0, 1)[:, None]
                slant = math.hypot(1, (b[1] - a[1]) / (b[2] - a[2]))          # a raised thigh is thicker, cut level
                near = np.clip(1 - (abs(part.v[:, 0] - c[:, 0]) / (r * 2.3)) ** 2, 0, 1) ** .5
                for way in (-1, 1):
                    q = on & (part.v[:, 1] * way > 0) & (near > 0)
                    need = c[:, 1] * way + r * min(slant, 2.2) * (1.6 * near - .5)
                    part.v[q, 1] = way * over(part.v[q, 1] * way, need[q])
            j, R = put(I, knee), r * 1.75                            # and over the knee itself
            d = (part.v[:, 0] - j[0]) ** 2 + (part.v[:, 2] - j[2]) ** 2
            for way in (-1, 1):
                q = (part.v[:, 1] * way > 0) & (d < R * R)
                part.v[q, 1] = way * over(part.v[q, 1] * way, j[1] * way + np.sqrt(R * R - d[q]) - s)
        return part

    def wear_skirt(self, color, long=.45, flare=1.5, pleats=0, waist=.30, band=None, off=.014):
        T, s, H = self.torso, self.sh, self.H
        r = self.body_rows(off * H)
        w0, f0, b0 = [np.interp(waist * T, [q[0] for q in r], [q[i] for q in r]) for i in (1, 2, 3)]
        z1 = -long * self.leg
        swing = self.pose.get("swing", 0)

        def shape(p, u):
            p = p.copy()
            if pleats:
                a = np.arange(len(p)) / len(p) * pleats % 1
                p[:, :2] *= 1 + ((1 - a) * .10 - .05)[:, None] * min(1, u * 1.6 + .1)
            else:
                a = np.arange(len(p)) / len(p) * math.tau
                p[:, :2] *= (1 + .13 * (abs(np.sin(a * 4.5 + .5)) ** .65 - .72) * u ** 1.4)[:, None]
            p[:, 1] += swing * H * u * u
            return p
        rows = [(waist * T, w0, f0, b0), (waist * T * .45, w0 * 1.07, f0 * 1.10, b0 * 1.10), (z1 * .35, w0 * (1 + (flare - 1) * .6), f0 * (1 + (flare - 1) * .95), b0 * (1 + (flare - 1) * .85)), (z1, w0 * flare, f0 * flare * 1.25, b0 * flare * 1.2)]
        seg = pleats * 8 if pleats else 90
        self.F.add(self.drape(loft(rows, 7, seg, 2.2, shape), self.pelvis, self.rl * 1.16), color, self.pelvis)
        if band:
            self.F.add(loft([(waist * T - .02 * H, w0 * 1.05, f0 * 1.05, b0 * 1.05), (waist * T + .008 * H, w0 * 1.03, f0 * 1.03, b0 * 1.03)], 1, 40, 2.3), band, self.chest)

    def wear_sailor(self, color, stripe="bright", scarf="scarlet"):
        """The collar of a school uniform."""
        L = [([(-.42, 1.03), (.42, 1.03), (.62, .90), (.50, .80), (0, .52), (-.50, .80), (-.62, .90)], color, None), ([(-.24, 1.03), (.24, 1.03), (0, .60)], "bright", None),
             (("line", [(-.55, .86), (-.44, .80), (0, .555)], .0045, (1, 1)), stripe, None), (("line", [(.55, .86), (.44, .80), (0, .555)], .0045, (1, 1)), stripe, None),
             (("line", [(-.62, .90), (-.50, .80), (0, .52), (.50, .80), (.62, .90)], .003, (1, 1)), "line", None)]
        self.wear_front(L)
        B = [([(-.62, 1.02), (.62, 1.02), (.66, .66), (-.66, .66)], color, None), (("line", [(-.58, .95), (-.60, .70), (.60, .70), (.58, .95)], .0045, (1, 1)), stripe, None)]
        self.wear_front(B, True)
        T, H = self.torso, self.H
        y = -np.interp(.52 * T, [q[0] for q in self.rows], [q[2] for q in self.rows]) - .010 * H
        self.F.add(ball((0, y, .535 * T), .014 * H, .011 * H, .013 * H, 14, 8), scarf, self.chest)
        for k in (1, -1):
            self.F.add(tube([(0, y, .53 * T), (k * .022 * H, y - .004 * H, .48 * T), (k * .032 * H, y + .001 * H, .36 * T)], [.007 * H, .014 * H, .004 * H], 4, 12, .4), scarf, self.chest)

    def wear_apron(self, color, top=.72, long=.42, wide=1.0, strap=True, pocket=None, tie=None):
        """In front, from the chest to the knees, standing off a little."""
        T, s, H = self.torso, self.sh, self.H
        r = self.body_rows(.012 * H)
        rows = []
        for i, u in enumerate(np.linspace(0, 1, 28)):
            z = top * T + (-long * self.leg - top * T) * u
            zz = max(z, .1 * T)
            w, f, b = [np.interp(zz, [q[0] for q in r], [q[k] for q in r]) for k in (1, 2, 3)]
            low = max(0, .1 * T - z) / self.leg
            w, f = w * (1 + low * .22), f * (1 + low * .55)
            half = (.50 if z > .45 * T else .50 + .42 * min(1, (.45 * T - z) / (.10 * T))) * 90 * wide
            a = np.radians(np.linspace(-half, half, 41))
            si, co = np.sin(a), np.cos(a)
            rows.append(np.stack([w * np.sign(si) * abs(si) ** (2 / 2.3), -f * co ** (2 / 2.3), np.full(41, z)], 1))
        rows = np.array(rows)
        over = Part.__new__(Part)                # what the legs push out, spread evenly, for folds without corners
        over.v = rows.reshape(-1, 3).copy()
        push = (self.drape(over, self.chest, self.rl * 1.6).v[:, 1] - rows.reshape(-1, 3)[:, 1]).reshape(rows.shape[:2])
        high = push.copy()
        for _ in range(14):
            q = np.pad(push, 1, mode="edge")
            push = (q[:-2, 1:-1] + q[2:, 1:-1] + q[1:-1, :-2] + q[1:-1, 2:] + 2 * q[1:-1, 1:-1]) / 6
            push = np.minimum(push, .7 * push + .3 * high)
        rows[:, :, 1] += push
        self.apron = self.F.add(sheet(list(rows), .006 * H), color, self.chest)
        if strap:
            for side in (1, -1):
                w = [np.interp(z * T, [q[0] for q in r], [q[1] for q in r]) for z in (.9,)][0]
                self.F.paint(self.trunk, [(stroke([(side * .42 * s, top * T), (side * .44 * s, .85 * T), (side * .40 * s, .99 * T)], .13 * s, 6, (1, 1)), color, None)], self.chest, .03, False, .002)
        if pocket:
            z = (.08 if long > .2 else .2) * T
            self.F.paint(self.apron, [(np.array([(-.42 * s, z + .16 * T), (.42 * s, z + .16 * T), (.38 * s, z - .10 * T), (-.38 * s, z - .10 * T)]), pocket, None)], self.chest, .03, False, .0015)
        if tie:
            z = .43 * T
            w, f, b = [np.interp(z, [q[0] for q in r], [q[k] for q in r]) for k in (1, 2, 3)]
            self.F.add(loft([(z - .007 * H, w, f * .96, b), (z + .007 * H, w, f * .96, b)], 1, 40, 2.35), tie, self.chest)

    def wear_collar(self, color, open=.16, high=.05, inner=None):
        """Two points of a shirt collar around the neck. inner: of what closes below it."""
        T, H, r = self.torso, self.H, self.rn
        if inner:
            self.F.add(loft([(.950 * T, r * 2.0, r * 1.75, r * 1.6), (.985 * T, r * 1.70, r * 1.62, r * 1.5), (1.012 * T, r * 1.42, r * 1.42, r * 1.4), (1.030 * T, r * 1.18, r * 1.18, r * 1.18)], 2, 32, 2.1), inner, self.chest)
        for side in (1, -1):
            a = np.radians(np.linspace(8, 176, 14))
            top = np.stack([side * np.sin(a) * r * 1.32, -np.cos(a) * r * 1.38, .998 * T + high * H * (.45 + .22 * (1 - np.cos(a)) / 2)], 1)
            drop = np.interp(np.degrees(a), [8, 45, 90, 176], [open * .55, .42 * open, .2 * open, .2 * open]) * T * 1.0
            wide = np.interp(np.degrees(a), [8, 45, 90, 176], [2.0, 2.2, 2.0, 1.9])
            low = np.stack([side * np.sin(a + .25 * np.cos(a)) * r * wide, -np.cos(a) * r * (wide * .86 + .28), top[:, 2] - .026 * H - drop], 1)
            rows = [top + (low - top) * u for u in (0, .25, .5, .75, 1)]
            tree = self.trunk.tree() if self.trunk else None
            from mathutils import Vector
            for i, r_ in enumerate(rows[1:]):     # it lies on what is below it
                for q in r_ if tree else ():
                    way = -1 if q[1] < 0 else 1
                    hit = tree.ray_cast(Vector((q[0], way * 9, q[2])), Vector((0, -way, 0)))[0]
                    if hit is not None and (hit.y * way) + .007 * H > q[1] * way:
                        q[1] = hit.y + way * .007 * H
            self.F.add(sheet(rows if side > 0 else [q[::-1] for q in rows], .003 * H), color, self.chest)

    # ------------------------------------------------------------ head
    def make_head(self, hair, brow):
        f = self.face
        base = skull(f["wide"], f["jaw"])
        self.base = base
        # the nose is a small bump that keeps the light of the face without it
        v = base.v.copy()
        size = {"A": .022, "B": .035, "C": .052}[self.style] * f.get("nose_size", 1)
        d = np.where(v[:, 1] < 0, np.exp(-(v[:, 0] / .045) ** 2 - ((v[:, 2] - f["nose"]) / np.where(v[:, 2] > f["nose"], .075, .035)) ** 2), 0)
        v[:, 1] -= d * size
        head = Part(v, base.f, base.n)
        # light on a face is simple: the front looks a little up and forward
        n = base.n.copy()
        n[:, 2] = n[:, 2] * .5
        n = n * .42 + V(0, -.62, .10)
        n /= np.linalg.norm(n, axis=1)[:, None]
        head.n = n
        self.head = self.F.add(head, self.skin, self.headM)
        for side in (1, -1):
            x = side * f["wide"] * .445
            self.F.add(ball((x, .05, .345), .035, .062, .088), self.skin, self.headM)
        self.make_hair(*hair)
        self.make_face(brow or hair[1])

    def make_face(self, brow):
        from mathutils import Vector
        f, L, m = self.face, [], self.mood
        self.brow_solid = "h_gray"
        t, side_of = self.tone, (1, -1)
        ex, ez, ew, eh = f["ex"], f["ez"], f["ew"], f["eh"]
        A = self.style == "A"
        iris, dark = f"iris_{self.eyes}", f"iris_{self.eyes}_d"
        lash = {"A": .030, "B": .032, "C": .026}[self.style] * (1 if self.lash else .8)
        gaze = self.pose.get("gaze", (0, -.55) if m == "sad" else (0, 0))
        ey = f.get("eye", 1)
        blush = {"shy": 1.25, "happy": 1.1, "laugh": 1.1}.get(m, f.get("blush", 1 if A or self.lash else 0))
        if blush:
            for s in side_of:
                L.append((oval(s * (ex + .035), ez - eh - .058, .058 * blush, .032 * blush), f"blush{t}", None))
        for s in side_of:
            at = lambda pts: np.array([(s * ex + s * x * ew, ez + y * eh * ey) for x, y in pts])
            if m in ("happy", "laugh") or f.get("closed"):
                L.append((stroke(at([(-1.05, -.35), (-.5, .28), (0, .46), (.5, .28), (1.05, -.35)]), lash * 1.25, 6, (.35, .35)), "line", None))
                continue
            if m == "relieved":
                L.append((stroke(at([(-1.05, -.05), (-.5, -.42), (.1, -.52), (.6, -.36), (1.1, .08)]), lash * 1.25, 6, (.35, .35)), "line", None))
                continue
            if m == "sleepy" or m == "drowsy" and s < 0:
                L.append((stroke(at([(-1.0, .15), (-.4, -.25), (.2, -.32), (1.05, .05)]), lash * 1.2, 6, (.3, .3)), "line", None))
                continue
            open, slant = {"angry": (1, 0), "sad": (.94, 0), "surprised": (1.14, 0), "wry": (.62 if s > 0 else .9, 0), "worried": (1.04, 0), "pleading": (1.10, 0), "drowsy": (.9, 0)}.get(m, (f.get("open", 1), f.get("slant", 0)))
            lid = lambda x, y: (x, y * open - (1 - open) * .15 + (slant * -x * .9 if y > 0 else 0))
            if m in ("angry", "yell", "sad", "brave", "worried", "drowsy", "determined"):            # the lid is a slanted line across the eye
                high, rise = {"sad": (.58, -.40), "brave": (.40, -.28), "worried": (.82, -.30), "drowsy": (.02, -.10), "determined": (.62, .24)}.get(m, (.50, .40))
                lid = lambda x, y, plain=lid: (x, min(plain(x, y)[1], high + rise * x))
            upper = [(-1, .02), (-.72, .66), (-.15, 1), (.45, .93), (.88, .52), (1, .12)]
            lower = [(1, .12), (.72, -.70), (.1, -1), (-.52, -.86), (-.92, -.45), (-1, .02)]
            U = curve(at([lid(*p) for p in upper]), 6)
            S = np.concatenate([U, curve(at([lid(*p) for p in lower]), 6)[1:-1]])
            gx, gy = gaze[0] * s, gaze[1]
            if A:
                L.append((S, dark, None))
                L.append((oval(*at([(gx * .2, -.42)])[0], ew * .66, eh * .46 * ey), iris, S))
                L.append((oval(*at([(-.26 * s, .40)])[0], ew * .36, eh * .27), "spark", S))
                L.append((oval(*at([(.34 * s, -.40)])[0], ew * .17, eh * .13), "spark", S))
                if self.lash:
                    L.append((stroke(np.concatenate([U[4:], at([(1.32, .42)])]), lash, 2, (.4, .2)), "line", None))
            else:
                rx = {"B": .74, "C": .66}[self.style] * {"surprised": .78, "worried": .88}.get(m, 1)
                L.append((S, "eyewhite", None))
                c = at([(gx * .3 - .02, -.02 + gy * .2)])[0]
                ry = eh * ey * (1.0 if m != "surprised" else .74)
                L.append((oval(*c, ew * rx + .008, ry + .006), dark, S))
                L.append((oval(c[0], c[1] - ry * .10, ew * rx * .84, ry * .84), iris, S))
                L.append((oval(c[0], c[1] - ry * .02, ew * rx * .46, ry * .50), dark, S))
                L.append((np.concatenate([oval(c[0], c[1], ew * rx * .9, ry * .95)[1:14], [(c[0] - ew * rx * .86, c[1] + ry * .22), (c[0], c[1] + ry * .34), (c[0] + ew * rx * .86, c[1] + ry * .22)]]), dark, S))
                L.append((oval(c[0] - ew * .24, c[1] + ry * .42, ew * .20, eh * .23), "spark", S))
                L.append((oval(c[0] + ew * .24, c[1] - ry * .46, ew * .11, eh * .12), "spark", S))
                L.append((stroke(at([lid(.80, -.52), lid(.45, -.93), lid(-.10, -1.05)]), lash * .34, 5, (.2, .1)), "line", None))
                tail = at([lid(1.20 if self.lash else 1.05, .34 if self.lash else .02)])
                L.append((stroke(np.concatenate([U, tail]), lash * (1.25 if self.lash else 1), 2, (.45, .25)), "line", None))
                if self.style == "C" or self.old:
                    L.append((stroke(at([(-.5, 1.42), (.2, 1.62), (.85, 1.22)]), lash * .34, 5), f"fold{t}", None))
        # ---- brows
        lift, tilt = {"calm": (.012, .16), "happy": (.05, .1), "laugh": (.07, .15), "angry": (-.085, -1.15), "yell": (-.07, -1.0), "sad": (-.035, 1.05), "surprised": (.075, .1), "wry": (.02, 0), "shy": (.02, .35),
                      "brave": (-.005, 1.15), "worried": (.015, 1.25), "pleading": (.045, 1.5), "relieved": (.04, .8), "drowsy": (.05, .2), "determined": (-.05, -.8)}.get(m, (0, f.get("tilt", 0)))
        bz = ez + eh * 1.0 + {"A": .085, "B": .075, "C": .072}[self.style] + f.get("brow_up", 0) + lift
        bw = {"A": .024, "B": .021, "C": .019}[self.style] * f.get("brow", 1) * (1.45 if m == "angry" and not self.old else 1)
        for s in side_of:
            up = .05 if m == "wry" and s < 0 else 0
            pts = [(s * (ex - ew * .95), bz - .012 + tilt * .05 + up), (s * (ex - ew * .1), bz + .018 + up), (s * (ex + ew * 1.05), bz - .012 - tilt * .05 + up)]
            if self.old:                         # bushy, and as solid as a mustache
                tree = self.head.tree()
                q = [V(x, tree.ray_cast(Vector((x, -9, z)), Vector((0, 1, 0)))[0].y - .012, z) for x, z in pts]
                self.lock(q, [bw * .95, bw * 1.05, bw * .35], self.brow_solid, .8)
                continue
            L.append((stroke(pts, bw, 8, (.75, .3)), brow, None))
        # ---- nose
        nz = f["nose"]
        if self.style == "A":
            L.append((stroke([(-.012, nz - .012), (.012, nz - .012)], .015, 3, (.6, .6)), f"fold{t}", None))
        else:
            L.append((np.array([(.004, nz + .012), (.034, nz - .020), (-.012, nz - .028)]), f"fold{t}", None))
        # ---- mouth
        z = f["mouth"]
        w = {"A": .060, "B": .068, "C": .070}[self.style] * f.get("mouth_wide", 1)
        thick = .016 if A else .013
        line = lambda pts, k=1.0: L.append((stroke(pts, thick * k, 8, (.45, .45)), "lip" if self.lash else "line", None))
        if m in ("laugh", "happy", "relieved", "shout", "yell"):
            k = {"laugh": 1.35, "happy": 1.0, "relieved": .9, "shout": 1.25, "yell": 1.5}[m]
            top = [(-w * k, z + .022 * k), (0, z + .008 * k), (w * k, z + .022 * k)] if m not in ("shout", "yell") else [(-w * .8, z + .02), (0, z + .042), (w * .8, z + .02)]
            low = [(w * .72 * k, z - .045 * k), (0, z - .080 * k), (-w * .72 * k, z - .045 * k)]
            M = np.concatenate([curve(top, 8), curve([top[-1], *low, top[0]], 6)[1:-1]])
            grow = np.array([0, z - .02]) + (M - [0, z - .02]) * 1.13
            L += [(grow, "line", None), (M, "mouth", None), (oval(0, z - .085 * k, w * .72 * k, .036 * k), "tongue", M)]
            if m != "happy":
                L.append((np.array([(-w * 1.5, z + .06), (w * 1.5, z + .06), (w * .75, z - .006), (0, z - .016), (-w * .75, z - .006)]), "teeth", M))
        elif m == "surprised":
            L += [(oval(0, z - .015, .036, .046), "line", None), (oval(0, z - .017, .026, .036), "mouth", None), (oval(0, z - .042, .02, .014), "tongue", oval(0, z - .017, .026, .036))]
        elif m == "angry":
            line([(-w * 1.0, z - .034), (-w * .1, z + .014), (w * 1.05, z - .028)], 1.35)
        elif m in ("worried", "pleading"):       # it speaks, with its corners down
            k = {"worried": .62, "pleading": .95}[m]
            M = loop([(-w * k, z - .040 * k), (-w * .55 * k, z + .010 * k), (0, z + .022 * k), (w * .55 * k, z + .010 * k), (w * k, z - .040 * k), (0, z - .052 * k)], 5)
            grow = [0, z - .015 * k] + (M - [0, z - .015 * k]) * (1 + .18 / k)
            L += [(grow, "line", None), (M, "mouth", None), (oval(0, z - .056 * k, w * .6 * k, .028 * k), "tongue", M)]
        elif m == "brave":
            line([(-w * .80, z + .004), (-w * .35, z - .010), (w * .15, z - .004), (w * .85, z + .020)], 1.25)
        elif m == "determined":
            line([(-w * .95, z + .010), (0, z - .012), (w * 1.05, z + .026)], 1.4)
        elif m == "sad":
            line([(-w * .62, z - .016), (-w * .2, z + .006), (w * .2, z - .004), (w * .62, z - .020)])
        elif m == "wry":
            line([(-w * .7, z - .012), (0, z - .012), (w * .85, z + .022)], 1.1)
        elif m in ("shy", "drowsy"):
            line([(-w * .5, z), (-w * .2, z - .012), (0, z + .002), (w * .2, z - .012), (w * .5, z)])
        elif m == "stern":
            line([(-w * .8, z - .008), (0, z + .004), (w * .8, z - .008)], 1.2)
        else:
            line([(-w * .85, z + .010), (0, z - .012), (w * .85, z + .010)])
        if self.old:
            for s in side_of:
                L.append((stroke([(s * (ex - ew * .85), ez - eh * 1.45), (s * (ex + ew * .05), ez - eh * 1.95), (s * (ex + ew * .95), ez - eh * 1.55)], .014, 6), "wrinkle", None))
                if self.old > 1:
                    L.append((stroke([(s * .095, nz - .005), (s * .145, nz - .055), (s * .15, nz - .105)], .013, 6), "wrinkle", None))
        if f.get("freckles"):
            for s in side_of:
                for x, y in ((0, 0), (.045, .012), (.022, -.028)):
                    L.append((oval(s * (ex - .02 + x), ez - eh - .045 + y, .0085, .0085, 8), f"fold{t}", None))
        if f.get("stubble"):
            L.insert(0, (loop([(-.30, .24), (-.18, .13), (-.10, .215), (0, .225), (.10, .215), (.18, .13), (.30, .24), (.24, .06), (0, -.0), (-.24, .06)]), f"stub{t}", None))
        if m == "sweat" or self.pose.get("sweat"):
            x, y = ex + ew + .07, ez + .17
            L += [(loop([(x, y + .075), (x + .034, y), (x, y - .034), (x - .034, y)], 5), "sweat", None)]
        self.F.paint(self.head, L, self.headM, .028, False, .003)

    # ------------------------------------------------------------ hair: a shell with an edge of pointed locks
    def shell(self, locks, color, thick=.05, ridge=.02, drop=0, point=.8, crown=1.0, rows=26, lift=0, grow=0, top=None, coll="people"):
        """locks: where one begins (degrees around the head, 0 in front, + to their left), where its tip is, how far down that is
        (degrees from the middle of the head), and how far up the notch at its beginning. The last one ends where the first begins."""
        c = V(0, .03, .52)
        tree = self.base.tree()
        from mathutils import Vector
        az, end, bulge = [], [], []
        for i, (a, t, tip, notch) in enumerate(locks):
            b, nb = (locks[i + 1][0], locks[i + 1][3]) if i + 1 < len(locks) else (locks[0][0] + 360, locks[0][3])
            k = max(5, int((b - a) / 3.0))
            u = np.unique(np.concatenate([np.linspace(0, 1, k * 2 + 1)[:-1], [(t - a) / (b - a)]]))
            for q in u:
                x = a + (b - a) * q
                f = (x - a) / (t - a) if x <= t else (b - x) / (b - t)
                n0 = notch if x <= t else nb
                az.append(x); end.append(n0 + (tip - n0) * max(f, 0) ** point); bulge.append(math.sin(math.pi * q) ** .55 if 0 < q < 1 else 0)
        az, end, bulge = np.radians(az), np.array(end), np.array(bulge)
        dirs = lambda a, e: V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))
        eq = [np.linalg.norm(np.array(tree.ray_cast(Vector(c), Vector(dirs(a, 0)))[0]) - c) for a in az]
        out, last, inner = [], None, []

        def radius(j, e):
            r = np.linalg.norm(np.array(tree.ray_cast(Vector(c), Vector(dirs(az[j], e)))[0]) - c)
            if drop and e < 0:
                r = r * (1 - drop) + max(r, eq[j] * (1 + grow * -math.sin(e)) / max(math.cos(e), .2)) * drop
            return r
        for i in range(rows + 1):
            s = i / rows
            s = s ** .85
            ring = []
            for j in range(len(az)):
                e = math.radians(88 + (end[j] - 88) * s)
                r = radius(j, e)
                w = thick * (1.0 + (crown - 1) * max(math.sin(e), 0)) * min(1, (1 - s) * 5 + .55) + ridge * bulge[j] * s ** 2.6 + lift * max(math.sin(e), 0)
                ring.append(c + dirs(az[j], e) * (r + w))
                if i == rows:
                    inner.append(c + dirs(az[j], e + .03) * (r + .001 if e > -.9 or not drop else r - .06))
            out.append(np.array(ring))
        p = grid(out, True, (True, False))
        self.F.add(p, color, self.headM, 0, coll)
        # its inside, which is seen from the front below the ears
        rings = [out[-1], np.array(inner)]
        for i in range(rows - 1, 2, -2):
            rings.append(c + (out[i] - c) * (1 - .05 / np.linalg.norm(out[i] - c, axis=1))[:, None])
        q = grid(rings, True, (False, False))
        q = Part.__new__(Part) if False else q
        mid = c + V(0, 0, 0)
        if sum(float((q.v[list(g)].mean(0) - mid) @ n) for g, n in zip(q.f, q.face_normals())) > 0:
            q.f, q.n = [g[::-1] for g in q.f], -q.n
        self.F.add(q, color, self.headM)
        return p

    def lock(self, points, radii, color, flat=.55, up=(0, 1, 0), n=6):
        """A tail or a single lock. In heads."""
        self.F.add(tube(points, radii, n, 18, flat, (True, True), up), color, self.headM)

    def shine(self, part, color, z=.87, wide=.31, bow=1.0, high=.05):
        """The jagged band of light on the hair."""
        name = color + "_shine"
        a, b = kit.PALETTE[color][:2]
        mix = "#" + "".join(f"{min(255, int(int(a[i:i + 2], 16) * .72 + 255 * .28)):02X}" for i in (1, 3, 5))
        kit.PALETTE[name] = (mix, mix, b)
        x = np.linspace(-wide, wide, 15)
        arc = z - bow * (x + .04) ** 2
        env = np.sqrt(np.maximum(1 - (x / wide) ** 2, 0))
        top = np.stack([x, arc + high * env * (.55 + .45 * (np.arange(15) % 2))], 1)
        low = np.stack([x, arc - high * env * (.35 + .65 * ((np.arange(15) + 1) % 2))], 1)
        self.F.paint(part, [(np.concatenate([top, low[::-1][1:-1]]), name, None)], self.headM, .03, False, .003)

    def strand(self, a, e, out, color, r=.035, droop=.10):
        """A few hairs that leave the outline: from a place on the head (degrees around and up), out by a few directions."""
        a, e = math.radians(a), math.radians(e)
        d = V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))
        p = V(0, .03, .52) + d * .47
        o = V(*out)
        self.lock([p - o * .3, p + d * .05 + o * .45, p + d * .04 + o + V(0, 0, -droop)], [r, r * .8, r * .12], color, .6)

    def make_hair(self, kind, color, *more):
        lock = self.lock

        def shell(locks, *a):
            p = self.hair = self.shell(locks, *a)
            if kind not in ("under", "bald", "neat"):
                self.shine(p, color)
            return p
        if kind in ("bob", "ponytail", "long", "pigtails"):
            self.strand(-12, 82, (-.17, -.06, .13), color, .034, .05)
            self.strand(20, 84, (.15, .02, .10), color, .028, .06)
        back = lambda tip, notch, n=6, a=105, b=255: [(a + (b - a) * i / n, a + (b - a) * (i + .5) / n, tip, notch) for i in range(n)]
        if kind == "bob":                        # to the chin, with a parted fringe
            shell([(-58, -52, -6, 20), (-46, -34, 3, 17), (-24, 2, 5, 21), (12, 21, 12, 22), (28, 48, 0, 23), (56, 70, -41, 16), (90, 122, -48, -30), (142, 156, -45, -41), (178, 204, -47, -41), (222, 236, -46, -42), (252, 278, -49, -40), (294, 298, -38, -20)],
                  color, .066, .024, 1, .95, 1.2, 34, 0, .12)
        elif kind == "short":                    # a boy's or a man's, a little wild
            shell([(-66, -56, 4, 26), (-44, -26, 10, 24), (-14, 4, 6, 25), (18, 32, 12, 26), (44, 58, 4, 26), (68, 80, -16, 16), (92, 100, -14, -2), (112, 128, -34, -16), (142, 156, -38, -26), (168, 180, -40, -28), (192, 204, -38, -28),
                   (218, 232, -34, -26), (248, 260, -14, -16), (268, 280, -16, -2)], color, .065, .026, .25, .9, 1.35, 24)
            for x, y, z, dx, dy in ((.05, .10, 1.03, .10, .10), (-.10, .16, 1.0, -.08, .12), (.0, .30, .93, .03, .15)):
                lock([(x, y - .06, z - .06), (x + dx * .4, y + dy * .3, z + .035), (x + dx * 1.1, y + dy * 1.2, z + .055)], [.07, .05, .012], color, .7)
        elif kind == "messy":                    # straight out of bed: the same, and it stands up on all sides
            shell([(-66, -58, 0, 28), (-48, -34, 12, 25), (-22, -8, 2, 24), (6, 14, 14, 26), (22, 42, 3, 26), (52, 62, 8, 24), (70, 80, -18, 16), (92, 100, -14, -2), (112, 128, -36, -16), (142, 156, -40, -26), (168, 180, -44, -28), (192, 204, -40, -28),
                   (218, 232, -36, -26), (248, 260, -14, -16), (268, 280, -18, -2)], color, .075, .034, .25, .9, 1.4, 24)
            for a, e, out, r in ((-62, 48, (-.20, -.02, .06), .085), (-88, 26, (-.17, .0, -.03), .07), (-40, 68, (-.13, -.02, .17), .08), (0, 84, (.05, -.02, .20), .075), (38, 70, (.16, -.02, .16), .085), (66, 44, (.22, -.02, .08), .085), (90, 20, (.17, .0, -.02), .07)):
                self.strand(a, e, out, color, r, .02)
        elif kind == "neat":                     # combed to the side
            shell([(-68, -60, 12, 30), (-50, -20, 24, 36), (34, 52, 14, 40), (68, 80, -14, 18), (94, 104, -10, 0), (114, 180, -34, -14), (246, 256, -10, -14), (266, 280, -14, 0)], color, .055, .018, .2, .7, 1.45, 24)
        elif kind == "ponytail":
            shell([(-64, -56, -8, 30), (-46, -36, 6, 20), (-28, -10, 10, 24), (4, 18, 8, 28), (30, 40, 6, 22), (50, 58, -8, 22), (66, 82, -12, 10), (100, 140, -30, -10), (180, 220, -30, -28), (260, 278, -12, -10)], color, .05, .016, .1, .8, 1.15, 26)
            lock([(.24, .34, .88), (.38, .42, .98), (.58, .46, .84), (.66, .44, .52), (.62, .38, .18), (.68, .36, .02)], [.07, .12, .16, .155, .10, .01], color, .8)
            self.F.add(ball((.30, .38, .93), .075, .075, .085), more[0] if more else "scarlet", self.headM)
        elif kind == "pigtails":
            shell([(-60, -52, -4, 28), (-42, -30, 6, 20), (-20, -10, 8, 22), (0, 10, 8, 22), (20, 30, 6, 22), (42, 52, -4, 20), (60, 80, -14, 8), (100, 140, -32, -12), (180, 220, -32, -30), (260, 280, -14, -12)], color, .05, .016, .1, .8, 1.1, 26)
            for s in (1, -1):
                lock([(s * .40, .10, .70), (s * .54, .12, .73), (s * .66, .12, .56), (s * .66, .10, .36), (s * .60, .06, .20)], [.07, .115, .15, .12, .01], color, .8)
                self.F.add(ball((s * .465, .11, .73), .06, .075, .075), more[0] if more else "scarlet", self.headM)
        elif kind == "long":                     # over the shoulders
            shell([(-60, -54, -4, 28), (-44, -34, 4, 20), (-24, -10, 9, 24), (4, 22, 6, 28), (34, 46, 2, 22), (56, 66, -58, 20), (78, 96, -64, -30), (112, 130, -67, -56), (148, 164, -68, -58), (180, 196, -68, -58), (212, 230, -67, -58), (248, 264, -64, -56), (282, 294, -58, -30)],
                  color, .06, .022, 1, .8, 1.15, 40, 0, .02)
        elif kind == "bun":                      # of an old woman
            shell([(-70, -50, 6, 24), (-24, -2, 20, 27), (0, 24, 20, 32), (50, 70, 6, 27), (80, 100, -14, 6), (115, 180, -34, -14), (245, 260, -14, -14)], color, .055, .020, .1, .6, 1.25, 26)
            self.F.add(ball((0, .30, 1.06), .175, .165, .145), color, self.headM)
            self.F.add(tube([(-.26, .30, 1.02), (.26, .28, 1.13)], [.014, .014], 2, 8), "scarlet", self.headM)
        elif kind == "knot":                     # tied up for the night, and half of it has come loose
            shell([(-66, -58, -34, 28), (-50, -38, 2, 21), (-28, -8, 11, 24), (6, 20, 9, 29), (32, 44, 1, 22), (54, 62, -30, 21), (72, 84, -14, 8), (100, 140, -30, -10), (180, 220, -30, -28), (260, 280, -14, -12)], color, .055, .02, .5, .8, 1.15, 28, 0, .05)
            self.F.add(ball((.17, .20, 1.13), .215, .20, .185), color, self.headM)
            lock([(.02, .16, 1.10), (.10, .02, 1.20), (.26, -.0, 1.19), (.36, .12, 1.08)], [.03, .075, .075, .02], color, .7)
            self.F.add(tube([(.02, .02, .985), (.14, -.03, 1.0), (.27, .02, .965)], [.036, .042, .036], 4, 10), more[0] if more else "scarlet", self.headM)
            for a, e, out, r in ((8, 80, (-.16, .02, .16), .045), (60, 72, (.24, .0, .10), .045), (30, 88, (.30, .05, .26), .04)):
                self.strand(a, e, out, color, r, .05)
        elif kind == "bald":                     # only around the sides and the back
            for s in (1, -1):
                for a, z, r in ((82, .50, .085), (100, .44, .10), (122, .40, .11), (146, .38, .115), (170, .37, .115)):
                    q = math.radians(a)
                    self.F.add(ball((s * .455 * self.face["wide"] * math.sin(q), .02 - .475 * math.cos(q), z), r, r, r * .95, 18, 10), color, self.headM)
        elif kind == "under":                    # what shows below a cap or a helmet
            shell([(-66, -58, 0, 30), (-46, -30, 10, 24), (-14, 2, 8, 24), (16, 32, 10, 24), (46, 58, 0, 24), (68, 80, -18, 14), (94, 104, -16, -2), (116, 135, -36, -16), (154, 180, -40, -28), (206, 225, -36, -28), (244, 256, -16, -16), (266, 280, -18, -2)], color, .04, .02, .2, .85, 1, 22)

    # ------------------------------------------------------------ on the head
    def dome(self, color, edge, thick=.10, crown=1.2, rows=16, ridge=0):
        """A hat's bowl: its lower edge in degrees in front, at the side and behind."""
        f, s, b = edge
        locks = [(a, a + 5, np.interp(abs((a + 185) % 360 - 180), [0, 90, 180], [f, s, b]), np.interp(abs((a + 180) % 360 - 180), [0, 90, 180], [f, s, b])) for a in range(0, 360, 10)]
        return self.shell(locks, color, thick, ridge, 0, 1, crown, rows)

    def brim(self, color, long=.30, z=.70, tip=-.05, wide=62, start=.44):
        a = np.radians(np.linspace(-wide, wide, 25))
        k = np.maximum(np.cos(a / math.radians(wide) * math.pi / 2), 0) ** .6
        w = self.face["wide"]
        rows = [np.stack([np.sin(a) * (start + .06 + 0 * k) * w * 1.03, .02 - np.cos(a) * (start + .06) - long * k * u, z + tip * u * k - .10 * (np.sin(a) ** 2)], 1) for u in np.linspace(0, 1, 7)]
        self.F.add(sheet(rows, .034), color, self.headM)

    def with_cap(self, color, bill=None, badge=None):
        d = self.dome(color, (18, 14, 4), .105, 1.12)
        self.brim(bill or color, .30, .70, -.17)
        self.F.add(ball((0, .03, 1.10), .035, .035, .02), bill or color, self.headM)
        if badge:
            self.F.paint(d, [(oval(0, .86, .085, .07), badge, None)], self.headM, .03, False, .004)

    def with_helmet(self, color, stripe=None):
        d = self.dome(color, (22, 2, -12), .15, 1.05)
        self.brim("coal", .17, .745, -.10, 66, .50)
        if stripe:
            self.F.paint(d, [(np.array([(-.07, .72), (.07, .72), (.07, 1.3), (-.07, 1.3)]), stripe, None)], self.headM, .03, False, .004)
        for s in (1, -1):
            w = self.face["wide"]
            self.F.add(tube([(s * .47 * w, .0, .52), (s * .43 * w, -.10, .22), (s * .20 * w, -.20, .012), (0, -.24, -.018)], [.018] * 4, 6, 8), "coal", self.headM)

    def with_schoolhat(self, color, band=None):
        self.dome(color, (18, 14, 10), .10, 1.2)
        a = np.arange(48) * math.tau / 48
        w = self.face["wide"]
        rows = [np.stack([np.cos(a) * (.50 + .19 * u) * w * 1.02, .03 + np.sin(a) * (.52 + .19 * u), .70 - .07 * u - .02 * np.cos(2 * a) * u], 1) for u in np.linspace(0, 1, 5)]
        rows = [np.concatenate([r, r[:1]]) for r in rows]
        self.F.add(sheet(rows[::-1], .022), color, self.headM)
        if band:
            self.F.add(grid([np.stack([np.cos(a) * (.545 - t * .012) * w * 1.03, .03 + np.sin(a) * (.565 - t * .012), np.full(48, .69 + .075 * t)], 1) for t in (0, 1)], True, (False, False)), band, self.headM)

    def with_rainhat(self, color, band=None):
        """An oilskin hat: soft, with a brim all around that hangs down at the sides and is longest behind."""
        self.dome(color, (18, 14, 6), .11, 1.16)
        a = np.arange(60) * math.tau / 60          # 270 degrees is in front
        w = self.face["wide"]
        front = np.maximum(-np.sin(a), 0)
        rows = []
        for u in np.linspace(0, 1, 7):
            long = (.25 + .10 * np.maximum(np.sin(a), 0) - .03 * front) * u
            down = (.15 - .17 * front ** 1.5 + .06 * np.maximum(np.sin(a), 0)) * u ** 1.3 + .012 * np.cos(a * 5 + .6) * u
            rows.append(np.stack([np.cos(a) * (.50 * w + long), .03 + np.sin(a) * (.52 + long), .72 - down], 1))
        rows = [np.concatenate([q, q[:1]]) for q in rows]
        self.F.add(sheet(rows[::-1], .028), color, self.headM)
        if band:
            self.F.add(grid([np.stack([np.cos(a) * (.560 - t * .012) * w * 1.03, .03 + np.sin(a) * (.580 - t * .012), .70 + .075 * t + 0 * a], 1) for t in (0, 1)], True, (False, False)), band, self.headM)

    def with_towel(self, color, stripe=None):
        """Around the neck, with both ends in front."""
        T, H, r = self.torso, self.H, self.rn
        for s in (1, -1):
            y = -np.interp(.62 * T, [q[0] for q in self.rows], [q[2] for q in self.rows]) - .016 * H
            pts = [(0, r * 1.75, 1.03 * T), (s * r * 1.75, r * .7, 1.02 * T), (s * r * 1.75, -r * 1.0, .985 * T), (s * r * 1.25, y * .86, .86 * T), (s * r * 1.35, y, .66 * T), (s * r * 1.45, y, .40 * T)]
            self.F.add(tube(pts, [.020 * H, .022 * H, .024 * H, .026 * H, .029 * H, .030 * H], 7, 20, .62), color, self.chest)

    def with_headband(self, color):              # a twisted cloth around the head, tied in front
        w = self.face["wide"]
        a = np.arange(40) * math.tau / 40
        pts = np.stack([np.cos(a) * .485 * w, .02 + np.sin(a) * .49, .69 + .02 * np.sin(a)], 1)
        rows = []
        for i, p in enumerate(pts):
            d = unit(pts[(i + 1) % 40] - pts[i - 1])
            x, r = np.cross(d, (0, 0, 1)), .040 * (1 + .16 * math.sin(i * 2.2))
            b = np.arange(12) * math.tau / 12
            rows.append(p + np.outer(np.cos(b) * r, x) + np.outer(np.sin(b) * r, (0, 0, 1)))
        self.F.add(grid(rows + [rows[0]], True, (False, False)), color, self.headM)
        for s in (1, -1):
            self.lock([(s * .02, -.50, .70), (s * .10, -.56, .77), (s * .17, -.55, .86)], [.035, .05, .02], color, .5)

    def with_glasses(self, color="line", round_=1.0):
        f = self.face
        r = {"A": .135, "B": .128, "C": .105}[self.style] * round_
        tree = self.head.tree()
        from mathutils import Vector
        for s in (1, -1):
            a = np.arange(33) * math.tau / 32
            x, z = s * f["ex"] * 1.02 + np.cos(a) * r, f["ez"] + np.sin(a) * r * .92
            y0 = tree.ray_cast(Vector((s * f["ex"] * .6, -9, f["ez"])), Vector((0, 1, 0)))[0].y - .045
            y = y0 + np.maximum(0, abs(x) - .12) ** 2 * 1.1
            self.F.add(tube(np.stack([x, y, z], 1), [.013] * 33, 1, 8, 1, (False, False), (0, 1, .01)), color, self.headM)
            self.F.add(tube([(x[0] if s > 0 else x[16], y[0] if s > 0 else y[16], f["ez"]), (s * .46 * f["wide"], .02, f["ez"] + .02)], [.012, .012], 3, 8), color, self.headM)
        self.F.add(tube([(-f["ex"] + r * .93, y0, f["ez"] + .02), (0, y0 - .012, f["ez"] + .04), (f["ex"] - r * .93, y0, f["ez"] + .02)], [.012] * 3, 4, 8), color, self.headM)

    def with_mustache(self, color):
        z, y = self.face["nose"] - .052, -.445
        for s in (1, -1):
            self.lock([(0, y - .005, z + .008), (s * .07, y - .008, z), (s * .15, y + .05, z - .035)], [.036, .042, .012], color, .7)

    def with_clip(self, color):
        from mathutils import Vector
        t, c = self.hair.tree(), V(0, .03, .52)
        def on(a, e):
            a, e = math.radians(a), math.radians(e)
            d = V(math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))
            return np.array(t.ray_cast(Vector(c + d * 2), Vector(-d))[0]) + d * .012
        self.F.add(tube([on(-44, 27), on(-37, 25), on(-30, 24)], [.021, .026, .021], 3, 10), color, self.headM)

    # ------------------------------------------------------------ things
    def with_bag(self, color, side=-1, flap=None):
        """Across the shoulder."""
        s, T, H = self.sh, self.torso, self.H
        r = self.body_rows(.012 * H)
        pts = []
        for z, a in ((.97, 60), (.80, 35), (.60, 5), (.40, -25), (.18, -62)):
            w, f, b = [np.interp(z * T, [q[0] for q in r], [q[i] for q in r]) for i in (1, 2, 3)]
            a = math.radians(a)
            pts.append((-side * w * math.sin(a) ** 1 if a > 0 else side * w * -math.sin(a) * 1.0, -f * math.cos(a) ** .85 - .002 * H, z * T))
        self.F.add(tube(pts, [.013 * H] * 5, 6, 10, .35, (True, True), (0, 1, 0)), color, self.chest)
        x = side * (s * 1.04)
        m = kit.Mesh()
        box = [(-.028, -.075), (.028, -.075), (.028, .075), (-.028, .075)]
        self.F.add(loft([(-.11 * H, .030 * H, .070 * H, .070 * H), (-.10 * H, .034 * H, .078 * H, .078 * H), (.0, .032 * H, .076 * H, .076 * H), (.01 * H, .028 * H, .072 * H, .072 * H)], 2, 28, 6), color, self.chest @ turn(y=side * -4, to=(x, .0, .20 * T)))
        if flap:
            self.F.add(loft([(-.045 * H, .037 * H, .082 * H, .082 * H), (.012 * H, .034 * H, .079 * H, .079 * H), (.018 * H, .028 * H, .072 * H, .072 * H)], 2, 28, 6), flap, self.chest @ turn(y=side * -4, to=(x, .0, .20 * T)))

    def with_satchel(self, color):               # on the back of a school child
        s, T, H = self.sh, self.torso, self.H
        b = self.body_rows()[5][3] + .012 * H
        self.F.add(loft([(.12 * T, .80 * s, .075 * H, .075 * H), (.16 * T, .88 * s, .083 * H, .083 * H), (.80 * T, .88 * s, .083 * H, .083 * H), (.92 * T, .82 * s, .06 * H, .078 * H), (.96 * T, .70 * s, .04 * H, .06 * H)], 3, 32, 5), color, self.chest @ turn(to=(0, b + .07 * H, 0)))
        for side in (1, -1):
            self.F.paint(self.trunk, [(stroke([(side * .60 * s, .22 * T), (side * .62 * s, .6 * T), (side * .55 * s, .95 * T)], .17 * s, 6, (1, 1)), color, None)], self.chest, .03, False, .003)

    def with_box(self, size=(.36, .28, .24), at=(0, -.30, .42), color="cardboard"):
        """Held in both arms."""
        m = kit.Mesh()
        w, d, h = size
        at = self.pose.get("box", at)
        if at is None:
            return
        x, y, z = at[0] * self.H, at[1] * self.H, at[2] * self.torso
        m.box((x, y, z), size, color)
        m.box((x, y, z), (.05, d + .004, h + .004), "straw")
        self.solid(m, self.chest)

    def solid(self, m, M):
        """A kit.Mesh with flat faces."""
        for f, c in zip(m.f, m.m):
            p = Part.__new__(Part)
            p.v, p.f = np.array([m.v[i] for i in f], float), [tuple(range(len(f)))]
            n = unit(np.cross(p.v[1] - p.v[0], p.v[2] - p.v[0]))
            p.n = np.tile(n, (len(f), 1))
            self.F.add(p, c, M)

    def with_held(self, what, k="R"):
        M = self.hands[k].copy()
        s = np.linalg.norm(M[:3, 0])
        M[:3, :3] /= s
        c = M @ np.array([[1, 0, 0, 0], [0, 1, 0, .12 * s], [0, 0, 1, .36 * s], [0, 0, 0, 1.]])       # in the fist: x along the grip
        H = self.H
        if what == "wrench":
            self.F.add(tube([(-.05 * H, 0, 0), (.13 * H, 0, 0)], [.011 * H, .010 * H], 2, 10, .6), "chrome", c)
            for a in (-1, 1):
                self.F.add(tube([(.125 * H, 0, a * .008 * H), (.150 * H, 0, a * .026 * H), (.178 * H, 0, a * .020 * H)], [.012 * H, .012 * H, .009 * H], 4, 10, .7), "chrome", c)
        elif what == "cane":
            top = put(c, (0, 0, 0))
            self.F.add(tube([(top[0], top[1], max(.01, top[2] - .5 * H)), (top[0], top[1], top[2] + .005)], [.010 * H, .011 * H], 2, 10), "wood")
            self.F.add(tube([(top[0], top[1] - .045 * H, top[2] + .01), (top[0], top[1] + .04 * H, top[2] + .014)], [.014 * H, .012 * H], 3, 10), "wood")
        elif what == "case":
            top = put(c, (0, 0, 0))
            m = kit.Mesh()
            m.box((0, 0, -.115 * H), (.055 * H, .27 * H, .18 * H), "leather")
            m.box((0, 0, -.07 * H), (.058 * H, .275 * H, .012 * H), "wood_dark")
            self.solid(m, self.root @ turn(z=0, to=top - self.root[:3, 3]))
            self.F.add(tube([(top[0], top[1] - .05 * H, top[2] - .028 * H), (top[0], top[1] - .035 * H, top[2]), (top[0], top[1] + .035 * H, top[2]), (top[0], top[1] + .05 * H, top[2] - .028 * H)], [.008 * H] * 4, 3, 8), "wood_dark")
        elif what == "leek":                      # a shopping net with leeks
            top = put(c, (0, 0, 0))
            self.F.add(ball(top - V(0, 0, .13 * H), .055 * H, .075 * H, .075 * H), "rose")
            for x in (-1, 1):
                self.F.add(tube([top - V(0, x * .05 * H, .09 * H), top], [.007 * H, .007 * H], 2, 8), "rose")
            for y in (-.02, .015):
                self.F.add(tube([top + V(0, y * H, -.12 * H), top + V(.01 * H, (y * 2.6 - .02) * H, .02 * H)], [.012 * H, .011 * H], 2, 10), "bright")
                self.F.add(tube([top + V(.01 * H, (y * 2.6 - .02) * H, .015 * H), top + V(.012 * H, (y * 4 - .035) * H, .09 * H)], [.012 * H, .015 * H], 2, 10, .5), "green")


from moves import MOVES, in_street, street_moves                                   # noqa: E402
from cast import CAST, MOODS, POSES                       # noqa: E402  who they are


def make(name, few=0):
    who, pose, mood = (name.split(":") + ["", ""])[:3]
    who, street, _ = who.partition("*")          # "mika*:walk_1": as in the game
    who, _, style = who.partition("@")
    spec = dict(CAST[who])
    spec["style"] = style or spec.get("style", "B")
    poses = spec.pop("poses", {})
    p = dict(in_street(who, pose)) if street else dict(poses.get(pose or "own", {}) if pose in poses or not pose else MOVES.get(pose) or POSES[pose])
    spec["mood"] = mood or p.pop("mood", spec.get("mood", "calm"))
    p.pop("mood", None)
    spec["pose"] = p
    return Person(few=few, **spec)


STREET = 1800, 400                                        # triangles, near and far away


def write(path, name, few=0):
    sc = kit.reset()
    kit.MATS.clear()
    make(name, few).F.build("p")
    bpy.context.view_layer.update()
    realtime.export(path, [o for o in sc.objects if o.type == "MESH"])


def street(who):
    """All that somebody does in the street, for the game."""
    import tempfile
    import pack
    with tempfile.TemporaryDirectory() as d:
        pictures = []
        for name in street_moves(who):
            files = [os.path.join(d, f"{name}_{few}.mesh") for few in STREET]
            for f, few in zip(files, STREET):
                write(f, f"{who}*:{name}", few)
            pictures.append((name, *files))
        out = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Content", "Models", "People")
        os.makedirs(out, exist_ok=True)
        pack.pack(os.path.join(out, who + ".people"), pictures)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--export")
    ap.add_argument("--few", type=int, default=0, help="with --export: triangles of the body, 1800 as in the street")
    ap.add_argument("--street", action="store_true", help="write Content/Models/People/<name>.people instead")
    ap.add_argument("names", nargs="+")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    for c in CLOTH:                              # one hard shade, as on the skin
        kit.PALETTE[c] = (kit.PALETTE[c][1],) * 2 + kit.PALETTE[c][2:]
    if a.street:
        for who in a.names:
            street(who)
        return
    os.makedirs(a.export, exist_ok=True)
    for name in a.names:
        write(os.path.join(a.export, name.replace(":", "_").replace("@", "").replace("*", "") + ".mesh"), name, a.few)


if __name__ == "__main__":
    main()
