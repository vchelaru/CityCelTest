"""Who the people are. Each is a list of choices from people.py: sizes, face, hair, clothes, things, and a pose of their own."""
from folk import oval, stroke

MOODS = ("calm", "happy", "laugh", "angry", "sad", "surprised", "shy", "wry", "shout", "stern", "sleepy")

line = lambda pts, w=.004, thin=(.5, .5), c="line": (("line", pts, w, thin), c, None)     # drawn on cloth, as x and z below
dot = lambda x, z, c, r=.007, r2=None: (("dot", x, z, r, r2 or r), c, None)               # a button

POSES = {
    "stand": {},
}

shirt_front = [([(-.16, 1.0), (.16, 1.0), (.10, .74), (0, .66), (-.10, .74)], "bright", None)]

CAST = {
    # a young woman who works at the flower shop
    "hana": dict(skin=1, hair=("bob", "h_brown"), eyes="brown", face=dict(), extras=[("clip", "mustard")],
                 wear=[("legs", 0, "bright", 1, 1, "bright", .30, None, .28), ("shoes", "scarlet"), ("skirt", "denim", .44, 1.5, 0, .37), ("top", "mustard", .90, 1.12, .31, 0, "mustard"),
                       ("front", [([(-.34, 1.02), (.34, 1.02), (.17, .74), (.12, .36), (-.12, .36), (-.17, .74)], "bright", None), line([(-.17, .76), (-.12, .36)]), line([(.17, .76), (.12, .36)]),
                                  dot(-.22, .68, "cream"), dot(-.20, .56, "cream"), dot(-.19, .44, "cream"), line([(.36, .50), (.64, .505)], .006)]), ("collar", "bright")],
                 poses={"own": dict(L=(.10, .22, -.93), Lp=(1, .5, 0), R=(-.42, -.40, .42), Rp=(-.6, .1, -1), Rh="open", Rn=(0, -1, 0), head=(-2, 7, 4), lean=(0, -3, 0), hips=(.012, 0, 0), Lf=(.0, .02, 0), Rf=(-.03, -.06, 0), Ry=-20)}),
}
