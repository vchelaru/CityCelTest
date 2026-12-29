"""How the people move: a few strong pictures each, 12 a second. Every move is a list of poses for people.py; a pose is named by its move and its number."""
import math


def walk(i, n=8):
    """One step with each leg."""
    a = math.tau * i / n

    def foot(a):                                 # back along the ground, forward through the air
        a %= math.tau
        if a < math.pi:
            u = a / math.pi
            return (0, -.27 + .54 * u, .0 + .03 * max(0, u - .7) / .3), -16 * max(0, 1 - u * 5) + 26 * max(0, u - .7) / .3
        u = (a - math.pi) / math.pi
        return (0, .27 - .54 * u, .03 * (1 - u) + .06 * math.sin(math.pi * u)), 40 * (1 - u) ** 1.5 - 14 * u
    (L, Lt), (R, Rt) = foot(a), foot(a + math.pi)
    s = math.cos(a)                              # 1: the left foot is in front
    return dict(lean=(6, 3 * math.sin(a), 9 * s), head=(-4, -2 * math.sin(a), -7 * s), hips=(.010 * math.sin(a), 0, -.014 * abs(s)), Lf=L, Lt=Lt, Rf=R, Rt=Rt,
                L=(.14, -.10 + .50 * s, -.88), Lp=(.4, 1, 0), R=(-.14, -.10 - .50 * s, -.88), Rp=(-.4, 1, 0), swing=.012 * math.sin(a * 2))


# out of the way of a car, to their right, and then what they think of it. By hand: where the feet are, and the arms
FIST = dict(R=(-.30, -.30, .72), Rp=(-1, .2, -.3), Rh="fist", Rd=(.1, -.1, 1), Rn=(0, -1, 0), L=(.42, -.10, -.50), Lp=(1, .6, -.3), Lh="fist", Lf=(.12, 0, 0), Rf=(-.12, 0, 0), Ly=22, Ry=-22)
LEAP = [
    dict(walk(1), mood="calm"),
    dict(mood="surprised", lean=(-9, 0, 0), head=(-6, 0, 0), up=.02, L=(.62, -.30, .40), Lp=(1, .2, -1), Lh="open", Ln=(0, -1, 0), R=(-.62, -.30, .40), Rp=(-1, .2, -1), Rh="open", Rn=(0, -1, 0), Lf=(.08, 0, .03), Rf=(-.08, 0, .03), Lt=16, Rt=16),
    dict(mood="surprised", lean=(20, -10, 0), head=(-20, 6, 0), hips=(-.03, .03, -.125), L=(.45, .45, -.60), Lp=(1, 1, 0), Lh="open", R=(-.45, .45, -.60), Rp=(-1, 1, 0), Rh="open", Lf=(.16, 0, 0), Rf=(-.16, 0, 0), Ly=20, Ry=-20),
    dict(mood="surprised", up=.09, lean=(0, -30, 0), head=(-4, 14, 0), L=(.30, -.10, .85), Lp=(1, .2, 0), Lh="open", Ln=(0, -1, 0), R=(-.80, -.20, .45), Rp=(-1, .2, -.5), Rh="open", Rn=(0, -1, 0), Lf=(.42, .0, .04), Lt=40, Rf=(-.20, -.06, .34), Rt=10, Ly=25, Ry=-30),
    dict(mood="surprised", up=.22, lean=(2, -16, 0), head=(-2, 10, 0), L=(.72, -.10, .56), Lp=(1, .2, -.4), Lh="open", Ln=(0, -1, 0), R=(-.72, -.10, .56), Rp=(-1, .2, -.4), Rh="open", Rn=(0, -1, 0), Lf=(.34, .10, .30), Lt=40, Rf=(-.30, -.06, .24), Rt=30, Ly=30, Ry=-30),
    dict(mood="surprised", up=.10, lean=(6, 8, 0), head=(-4, -4, 0), L=(.86, -.05, .40), Lp=(1, .2, -.4), Lh="open", Ln=(0, -1, 0), R=(-.70, -.10, .62), Rp=(-1, .2, -.4), Rh="open", Rn=(0, -1, 0), Lf=(.24, .05, .16), Lt=30, Rf=(-.20, 0, .02), Rt=20, Ly=20, Ry=-20),
    dict(mood="angry", lean=(26, 6, 0), head=(-22, 0, 0), hips=(0, .04, -.14), L=(.78, -.30, -.30), Lp=(1, .6, 0), Lh="open", Ln=(0, 0, -1), R=(-.78, -.30, -.30), Rp=(-1, .6, 0), Rh="open", Rn=(0, 0, -1), Lf=(.20, 0, 0), Rf=(-.20, 0, 0), Ly=26, Ry=-26),
    dict(FIST, mood="yell", lean=(12, 7, 0), head=(-6, -5, 0)),
    dict(FIST, mood="yell", lean=(4, 3, 0), head=(-10, -8, 0), up=.012, R=(-.42, -.02, .80), Rd=(-.35, .1, 1), Lt=10, Rt=10),
]


def wave(i):
    """0 to 7: sees somebody, the arm goes up in an arc, and then from side to side."""
    side = {3: 1, 4: 0, 5: -1, 6: 0, 7: 1}.get(i, 0)
    arm = [(-.17, -.05, -.97), (-.42, -.30, -.70), (-.72, -.42, .20)][i] if i < 3 else (-.44 + .25 * side, -.24, .72 - .06 * abs(side))
    d = [(0, 0, -1), (-.5, -.4, -.5), (-.8, -.2, .6)][i] if i < 3 else (.75 * side - .1, -.05, 1)
    return dict(box=(.205, -.03, .22), L=(.62, -.48, -.42), Lp=(1, .6, -.3), Lh="flat", Ld=(-.2, -1, -.2), Ln=(-1, 0, .1), mood="calm" if i < 1 else "happy", R=arm, Rd=d, Rp=(-1, .3, -.5), Rh="open" if i else "relax", Rn=(0, -1, 0) if i > 1 else (1, -.3, 0), up=[0, -.0, .0][i] if i < 3 else .008 * abs(side),
                lean=(-3, [0, 3, -4][i] if i < 3 else -7 - 2 * side, 0), head=(-3, [0, 0, 6][i] if i < 3 else 10 + 3 * side, 0), hips=(.02 if i > 1 else 0, 0, -.012 if i == 1 else 0), Rf=(-.05, 0, 0), Lf=(.02, 0, 0), Ry=-20)


MOVES = {f"walk_{i}": walk(i) for i in range(8)} | {f"leap_{i}": p for i, p in enumerate(LEAP)} | {f"wave_{i}": wave(i) for i in range(8)}



# ---------------------------------------------------------------- in the street: everybody has a walk of their own, and an opinion about cars
def stride(i, n, far, lean=6, up=0, swing=.5, high=1.0, hold={}, **more):
    """far: how far a foot goes on the ground, in legs, so it is also how fast they walk. swing: of the arms. hold: what the arms do instead."""
    p, k = walk(i * 8 / n), far / .54
    for q in "LR":
        x, y, z = p[q + "f"]
        p[q + "f"], p[q + "t"] = (x, y * k, z * high), p[q + "t"] * min(k, 1.3)
    s = math.cos(math.tau * i / n)
    p.update(lean=(lean, p["lean"][1], p["lean"][2] * k), head=(-lean * .7, p["head"][1], p["head"][2] * k), up=up * abs(math.sin(math.tau * i / n)),
             hips=(p["hips"][0], 0, -.014 * abs(s) - .05 * max(0, k - 1) * abs(s)), L=(.14, -.10 + swing * s, -.88), R=(-.14, -.10 - swing * s, -.88), swing=p["swing"] * k)
    return p | more | hold


CASE = dict(L=(.14, -.04, -.96), Lh="fist", Ln=(-1, 0, 0))
CANE = dict(R=(.02, -.70, -.40), Rp=(-1, .1, -.3), Rh="fist", Rd=(.3, -1, -.35), Rn=(.6, .2, -1))
BACK = dict(L=(-.16, .42, -.58), Lp=(1, .8, 0), Lh="fist", Ln=(0, -1, 0), R=(.16, .42, -.60), Rp=(-1, .8, 0), Rh="fist", Rn=(0, -1, 0))
BOX = dict(L=(-.10, -.66, -.42), Lp=(1, .3, -.7), R=(.10, -.66, -.42), Rp=(-1, .3, -.7), Lh="flat", Rh="flat", Ld=(-.5, -1, 0), Rd=(.5, -1, 0), Ln=(-.2, 0, 1), Rn=(.2, 0, 1))
UNDER = dict(box=(.205, -.03, .22), L=(.62, -.48, -.42), Lp=(1, .6, -.3), Lh="flat", Ld=(-.2, -1, -.2), Ln=(-1, 0, .1))       # the box under one arm
WRENCH = dict(Rh="fist")


def jog(i, n):
    s = math.cos(math.tau * i / n)
    return dict(L=(.22, -.30 + .5 * s, -.10 + .25 * s), Lp=(.5, .6, -1), Lh="fist", R=(-.22, -.30 - .5 * s, -.10 - .25 * s), Rp=(-.5, .6, -1), Rh="fist")


# pictures of the walk, its stride, and the rest of it
WALKS = {
    "hana": lambda i: stride(i, 8, .54, 3, .012, .42),
    "genzo": lambda i: stride(i, 8, .46, -4, 0, 0, hold=BACK),
    "mika": lambda i: stride(i, 6, .92, 13, .03, hold=jog(i, 6)),
    "tetsu": lambda i: stride(i, 8, .62, 2, 0, .45, hold=WRENCH, hips=(.03 * math.sin(math.tau * i / 8), 0, -.01)),
    "sato": lambda i: stride(i, 8, .80, 9, 0, .62, hold=CASE),
    "tome": lambda i: stride(i, 8, .26, 32, 0, .2, .4, hold=CANE | dict(head=(-30, -4, 0), hips=(0, .045, 0))),
    "riku": lambda i: stride(i, 6, .78, 6, .06, .75, 1.6),
    "nao": lambda i: stride(i, 8, .60, -6, .01, 0, hold=BOX | dict(head=(4, 0, 0))),
}
HOLDS = {"tome": CANE, "sato": CASE, "nao": BOX}

# the same thought in two pictures that take turns
laughs = lambda i: dict(L=(.18, -.50, -.46), Lp=(1, .4, -.4), Lh="flat", Ln=(0, 1, 0), R=(-.16, -.52, -.50), Rp=(-1, .4, -.4), Rh="flat", Rn=(0, 1, 0), mood="laugh", lean=((-12, 14)[i], 0, 0), head=((-10, 2)[i], (4, -4)[i], 0))
waves = lambda i: {k: v for k, v in wave((3, 5)[i]).items() if k not in ("box", "L", "Lp", "Lh", "Ld", "Ln")}
cheers = lambda i: dict(mood="shout", up=(.0, .14)[i], L=(.45, -.10, (.70, .86)[i]), Lp=(1, .3, 0), Lh="fist", R=(-.45, -.10, (.70, .86)[i]), Rp=(-1, .3, 0), Rh="fist", Lf=(.06, 0, (.0, .14)[i]), Rf=(-.06, 0, (.0, .10)[i]), Lt=(0, 20)[i], Rt=(0, 20)[i], head=(-8, 0, 0))
fist = lambda i: LEAP[7 + i]
THINKS = {"hana": waves, "genzo": fist, "mika": lambda i: fist(i) | dict(mood="angry"), "tetsu": lambda i: laughs(i) | WRENCH, "sato": lambda i: fist(i) | CASE,
          "tome": fist, "riku": cheers, "nao": lambda i: laughs(i) | UNDER | dict(R=(-.30, -.50, -.20))}

STANDS = {"genzo": BACK, "mika": dict(lean=(3, 3, 0), hips=(.02, 0, 0), L=(.20, -.40, .10), Lp=(1, .4, -1), Lh="fist"), "tetsu": WRENCH, "sato": CASE | dict(R=(.02, -.52, -.22), Rp=(-1, .2, -.6), Rh="fist", head=(10, -4, 8)),
          "tome": CANE | dict(lean=(28, 0, 0), head=(-28, 0, 0), hips=(0, .045, 0)), "riku": dict(head=(-10, 4, -14), lean=(-3, 0, 0)), "nao": BOX | dict(lean=(-7, 0, 0), head=(4, -6, 0)), "hana": dict(L=(.02, -.42, -.66), Lp=(1, .4, 0), R=(-.02, -.42, -.66), Rp=(-1, .4, 0))}
talks = lambda i: (dict(mood="happy", lean=(4, -4, 5), head=(-2, 8, 4), hips=(.02, 0, 0), R=(-.28, -.58, -.06), Rp=(-1, .3, -1), Rh="open", Rn=(.3, -.2, 1), Rd=(-.5, -1, .3)) if i else dict(mood="laugh", lean=(-3, 3, -3), head=(-7, -6, -3)))


def in_street(who, name):
    """The pose of one picture for the game."""
    move, i = name.split("_")
    i = int(i)
    if move == "walk":
        p = dict(mood="calm") | WALKS[who](i)
        return p | dict(mood={"genzo": "stern", "mika": "surprised", "riku": "happy", "nao": "happy", "sato": "sad"}.get(who, "calm"))
    if move == "leap":
        return LEAP[i + 1] | (HOLDS.get(who, {}) if who != "tome" else {}) | (WRENCH if who == "tetsu" else {})
    if move == "after":
        return THINKS[who](i)
    if move == "stand":
        return dict(mood={"genzo": "stern", "sato": "sad"}.get(who, "calm")) | STANDS[who] | (dict(Lf=(.03, -.03, 0), Ly=16))
    held = STANDS[who] if who in ("genzo", "sato", "tome", "nao", "tetsu") else {}
    return talks(i) | {k: v for k, v in held.items() if k not in ("head",)}


def street_moves(who):
    walk = 6 if who in ("mika", "riku") else 8
    return [f"walk_{i}" for i in range(walk)] + ["stand_0", "talk_0", "talk_1"] + [f"leap_{i}" for i in range(6)] + ["after_0", "after_1"]
