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


def street_moves(who):
    return [f"walk_{i}" for i in range(8)]
