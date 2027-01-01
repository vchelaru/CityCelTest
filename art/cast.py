"""Who the people are. Each is a list of choices from people.py: sizes, face, hair, clothes, things, and a pose of their own."""
from folk import oval, stroke

MOODS = ("calm", "happy", "laugh", "angry", "sad", "surprised", "shy", "wry", "shout", "yell", "stern", "sleepy", "brave", "worried", "pleading", "relieved", "drowsy", "determined")

line = lambda pts, w=.004, thin=(.5, .5), c="line": (("line", pts, w, thin), c, None)     # drawn on cloth, as x and z below
dot = lambda x, z, c, r=.007, r2=None: (("dot", x, z, r, r2 or r), c, None)               # a button

POSES = {
    "stand": {},
    "face": dict(head=(0, 6, -10), lean=(0, -2, 0), act=1),     # for a portrait
    # walking: the arms swing against the legs
    "walk": dict(lean=(5, 2, 7), head=(-3, -2, -5), Lf=(0, -.30, .03), Lt=-16, Rf=(0, .30, .07), Rt=30, L=(.14, .34, -.88), Lp=(.4, 1, 0), R=(-.14, -.46, -.80), Rp=(-.4, 1, -.3), swing=.015),
    "walk2": dict(lean=(5, -2, -7), head=(-3, 4, 6), Rf=(0, -.28, .03), Rt=-16, Lf=(0, .28, .07), Lt=30, R=(-.14, .34, -.88), Rp=(-.4, 1, 0), L=(.14, -.46, -.80), Lp=(.4, 1, -.3), swing=.015),
    # clear of the car, and not amused
    "leap": dict(up=.17, lean=(-8, -14, -10), head=(8, 10, 8), R=(-.34, -.26, .74), Rp=(-1, .2, -.3), Rh="fist", Rd=(.1, -.1, 1), Rn=(0, -1, 0), L=(.80, -.10, -.10), Lp=(.3, .4, -1), Lh="open", Ln=(0, -1, 0), Ld=(1, 0, .4),
                 Lf=(.34, .04, .26), Lt=-14, Ly=34, Rf=(-.16, .10, .16), Rt=26, Ry=-24, act=1),
    "chat": dict(lean=(3, -4, 4), head=(-2, 9, 4), L=(.22, -.62, .02), Lp=(1, .3, -1), Lh="open", Ln=(-.3, -.2, 1), Ld=(.5, -1, .3), hips=(.022, 0, 0), Rf=(-.05, -.08, 0), Ry=-20),
    "wait": dict(lean=(4, 4, -4), head=(4, -6, -22), hips=(-.024, 0, 0), L=(-.10, -.42, -.66), Lp=(1, .4, 0), R=(-.02, -.42, -.66), Rp=(-1, .4, 0), Lf=(.03, -.06, 0), Ly=20),
    "laughs": dict(lean=(-6, 5, 0), head=(-6, -9, 6), R=(.16, -.52, -.52), Rp=(-1, .2, -.6), Rh="flat", Rn=(0, 1, 0), L=(.40, -.62, .16), Lp=(.5, .3, -1), Lh="point", Ln=(0, 0, -1), Ld=(.3, -1, .1), Lf=(.06, .06, 0), Rf=(0, -.06, 0)),
}

shirt_front = [([(-.16, 1.0), (.16, 1.0), (.10, .74), (0, .66), (-.10, .74)], "bright", None)]

V = [(-.34, 1.02), (.34, 1.02), (.17, .74), (.13, .0), (-.13, .0), (-.17, .74)]
man = dict(ew=.082, eh=.080, ez=.395, mouth=.17, nose=.255, blush=0)

CAST = {
    # the florist
    "hana": dict(skin=1, hair=("bob", "h_brown"), eyes="brown", waist=.86, extras=[("clip", "scarlet")],
                 wear=[("legs", 0, "bright", 1, 1, "bright", .30, None, .28), ("shoes", "scarlet"), ("skirt", "denim", .44, 1.75, 0, .37, None, .002), ("top", "mustard", .90, 1.12, .14, .08, "mustard", .014),
                       ("front", [(V, "bright", None), line([(-.17, .76), (-.13, .02)]), line([(.17, .76), (.13, .02)]), dot(-.22, .68, "cream"), dot(-.20, .50, "cream"), dot(-.20, .32, "cream"), line([(.38, .36), (.72, .365)], .006)]),
                       ("collar", "bright", .16, .018, "bright")],
                 poses={"own": dict(L=(.10, .16, -.94), Lp=(1, .5, 0), R=(-.22, -.42, .34), Rp=(-.35, .2, -1), Rh="open", Rn=(0, -1, 0), Rd=(-.18, -.05, 1), head=(-2, 9, 5), lean=(-2, -6, 4), hips=(.028, 0, 0), Lf=(-.04, .02, 0), Rf=(-.10, -.12, 0), Ry=-28),
                        "listen": dict(lean=(5, -4, 4), head=(3, 11, 6), L=(-.12, -.40, -.62), Lp=(1, .4, 0), Lh="relax", R=(-.02, -.44, -.62), Rp=(-1, .4, 0), Rh="relax", hips=(.02, 0, 0), Lf=(-.02, .04, 0), Rf=(-.04, -.10, 0))}),
    # keeps the shop, and thinks that everything was better before
    "genzo": dict(skin=2, tall=.92, stout=1.15, neck=.6, sh=1.18, heads=4.1, thick=1.1, hair=("bald", "h_gray"), eyes="gray", brow="h_steel", old=1, lash=0, jaw=1.4, mood="stern",
                  face=dict(man, wide=1.02, eh=.062, open=.70, brow=2.3, nose_size=1.9, tilt=-.35, ez=.41, mouth=.125, mouth_wide=.9), extras=[("headband", "bright"), ("mustache", "h_gray")],
                  wear=[("legs", .97, "khaki", 1.15), ("shoes", "wood", None), ("top", "cream", .40, 1.25, -.10, 0), ("collar", "cream", .10), ("front", [line([(0, .95), (0, .70)], .003), dot(.0, .84, "wood_dark", .005)]), ("apron", "indigo", .70, .46, .92, True, "denim")],
                  poses={"own": dict(L=(-.60, -.86, -.20), Lp=(1, -.2, -.9), R=(.52, -.98, -.32), Rp=(-1, -.2, -.9), Lh="fist", Rh="flat", Ln=(0, 1, 0), Rn=(0, 1, 0), head=(4, -5, -8), lean=(-7, 3, 0), hips=(-.01, -.01, 0), Lf=(.16, -.04, 0), Rf=(-.06, 0, 0), Ly=28, Ry=-14),
                         "counter": dict(lean=(12, 5, 0), head=(-6, -7, -16), R=(-.30, -.62, -.56), Rp=(-1, .3, .1), Rh="flat", Rn=(0, 0, -1), Rd=(.15, -1, 0), L=(.26, -.62, .10), Lp=(1, .2, -1), Lh="open", Ln=(-.3, -.3, 1), Ld=(.5, -1, .15))}),
    # always late for school
    "mika": dict(skin=1, tall=.97, waist=.88, hair=("ponytail", "h_dark", "scarlet"), eyes="green", mood="laugh",
                 wear=[("legs", 0, "bright", 1, 1, "navy", .52, None, .2), ("shoes", "leather", "wood_dark"), ("skirt", "navy", .34, 1.95, 16, .34, None, .002), ("top", "bright", .36, 1.25, .16, .16, "navy", .012), ("sailor", "navy")],
                 extras=[("bag", "leather", -1, "wood_dark")],
                 poses={"own": dict(lean=(11, -5, 10), head=(-12, 6, -4), L=(.22, -.66, .16), Lp=(.5, .3, -1), Lh="fist", R=(-.30, .50, -.42), Rp=(-.4, 1, -.2), Rh="fist", Lf=(-.05, .52, .20), Lt=42, Rf=(.02, -.34, .03), Rt=-8, swing=.03)}),
    # repairs everything with an engine
    "tetsu": dict(skin=3, tall=1.15, sh=1.36, neck=.8, heads=5.2, thick=1.22, hair=("under", "h_black"), eyes="brown", lash=0, jaw=1.45, mood="calm",
                  face=dict(man, eh=.074, open=.86, brow=1.8, nose_size=1.4, mouth_wide=1.35, stubble=1, wide=.98), extras=[("cap", "scarlet", "scarlet", "bright"), ("held", "wrench", "R")],
                  wear=[("legs", .97, "coveralls", 1.12, 1.05, None, 0, "denim"), ("shoes", "coal", "black", "boot"), ("top", "coveralls", .40, 1.22, 0, 0, "denim"),
                        ("front", [([(-.30, 1.03), (.30, 1.03), (0, .74)], "bright", None), line([(-.30, 1.0), (0, .74), (.30, 1.0)]), line([(0, .74), (0, .05)], .004), ([(.34, .70), (.68, .70), (.68, .52), (.34, .52)], "denim", None), line([(.34, .70), (.68, .70)]),
                                   (("dot", -.50, .64, .024, .012), "mustard", None), line([(-.9, .28), (-.3, .265), (.3, .265), (.9, .28)], .010, (1, 1), "denim")]), ("collar", "coveralls", .16)],
                  poses={"own": dict(L=(-.02, -.14, -.60), Lp=(1, .45, -.1), Lh="fist", Ln=(-.3, 1, 0), R=(-.24, -.42, .16), Rp=(-.6, .2, -1), Rh="hold", Rn=(0, 1, 0), Rd=(.55, -.1, .8), head=(0, 7, 8), hips=(-.03, 0, 0), lean=(-3, 6, 0), Lf=(.22, -.06, 0), Ly=30, Rf=(.04, 0, 0), Ry=-10)}),
    # has a train to catch
    "sato": dict(skin=1, tall=1.20, sh=.92, heads=5.4, thick=.88, waist=.92, legs=1.06, hair=("neat", "h_black"), eyes="gray", lash=0, jaw=.95, mood="sad",
                 face=dict(man, wide=.84), extras=[("glasses", "coal"), ("held", "case", "L")],
                 wear=[("legs", .985, "slate", 1.02), ("shoes", "leather", "wood_dark"), ("top", "slate", .94, 1.12, -.16, 0),
                       ("front", [([(-.36, 1.03), (.36, 1.03), (.30, .80), (0, .36), (-.30, .80)], "bright", None), ([(-.075, .96), (.075, .96), (.05, .90), (.10, .50), (0, .40), (-.10, .50), (-.05, .90)], "scarlet", None),
                                  line([(-.40, 1.0), (-.44, .80), (-.30, .76), (0, .36)]), line([(.40, 1.0), (.44, .80), (.30, .76), (0, .36), (0, -.12)]), dot(-.06, .26, "coal", .006), dot(-.06, .10, "coal", .006), line([(.40, .66), (.66, .67)], .005)]), ("collar", "bright", .10, .014, "bright")],
                 poses={"own": dict(lean=(12, 4, -6), head=(8, -5, -18), R=(.24, -.62, -.24), Rp=(-1, 0, -.8), Rh="fist", Rd=(1, -.2, .15), Rn=(0, 1, -.3), L=(.12, -.08, -.96), Lh="fist", Ln=(-1, 0, 0), hips=(-.015, .02, 0), Lf=(.03, -.20, 0), Rf=(0, .16, .03), Rt=18, gaze=(-.3, -.5)),
                        "run": dict(up=.02, lean=(20, 5, -10), head=(-14, -5, 2), R=(-.10, -.62, .34), Rp=(-.6, .3, -1), Rh="fist", L=(.20, .52, -.68), Lp=(.4, 1, .2), Lh="fist", Ln=(-1, 0, 0), Ld=(.3, .4, -1), Lf=(.02, -.46, .16), Lt=-18, Rf=(0, .44, .26), Rt=52)}),
    # everybody's grandmother
    "tome": dict(skin=1, tall=.80, stout=.4, neck=.35, heads=3.7, sh=1.02, hair=("bun", "h_gray"), eyes="gray", brow="h_steel", old=2, jaw=1.15,
                 face=dict(closed=1, blush=1.1, ez=.39), extras=[("glasses", "wood", .86), ("held", "cane", "R")],
                 wear=[("legs", 0, "bright", 1, 1, "cream", .4, None, .5), ("shoes", "plum", None), ("skirt", "slate", .74, 1.30, 0, .30), ("top", "plum", .92, 1.3, -.10, .06, None, .012),
                       ("front", [([(-.34, 1.03), (.34, 1.03), (.14, .74), (.10, -.1), (-.10, -.1), (-.14, .74)], "cream", None), line([(-.32, 1.0), (-.14, .74), (-.10, -.1)]), line([(.32, 1.0), (.14, .74), (.10, -.1)]), (("line", [(-.10, .50), (0, .47), (.10, .50)], .008, (1, 1)), "mustard", None)])],
                 poses={"own": dict(lean=(32, 0, 0), hips=(0, .045, 0), head=(-32, -8, 10), R=(.02, -.70, -.40), Rp=(-1, .1, -.3), Rh="fist", Rd=(.3, -1, -.35), Rn=(.6, .2, -1), L=(-.42, .42, -.62), Lp=(1, .6, 0), Lh="fist", Ln=(0, -1, 0))}),
    # first year of school, knows every car by its sound
    "riku": dict(skin=2, tall=.70, heads=3.2, neck=.7, sh=.96, thick=1.08, hair=("under", "h_tan"), eyes="blue", lash=0, mood="shout",
                 face=dict(ew=.092, eh=.105, ez=.36, blush=1, wide=1.0, freckles=1), extras=[("schoolhat", "yellow", "navy")],
                 wear=[("legs", .46, "navy", 1.18, 1.25, "bright", .25), ("shoes", "scarlet"), ("top", "sky", .36, 1.3, -.10, .22, None, .016), ("front", [([(-.95, .52), (.95, .52), (.95, .40), (-.95, .40)], "bright", None), line([(-.3, .98), (0, .90), (.3, .98)], .004)])],
                 poses={"own": dict(up=.12, L=(.60, -.20, .62), Lp=(1, .3, 0), Lh="open", Ln=(0, -1, 0), R=(-.52, -.26, .62), Rp=(-1, .3, -.4), Rh="open", Rn=(0, -1, 0), Lf=(.20, .16, .30), Lt=24, Rf=(-.10, -.10, .06), Rt=10, head=(-14, 8, 0), lean=(-7, -9, 0))}),
    # noodles, still hot
    "nao": dict(skin=2, tall=1.02, waist=.88, hair=("under", "h_red"), eyes="green", lash=1, mood="happy",
                face=dict(freckles=1, brow=1.3), extras=[("helmet", "bright", "scarlet"), ("box", (.30, .30, .26), (0, -.215, .40), "crate")],
                wear=[("legs", .97, "bright", 1.05), ("shoes", "scarlet", "bright", "boot"), ("top", "scarlet", .93, 1.25, -.04, .16, "bright"),
                      ("front", [line([(0, 1.0), (0, 0)], .005, (1, 1), "bright"), line([(-.95, .74), (0, .70), (.95, .74)], .012, (1, 1), "bright")]), ("collar", "scarlet", .08)],
                poses={"own": dict(L=(-.10, -.66, -.42), Lp=(1, .3, -.7), R=(.10, -.66, -.42), Rp=(-1, .3, -.7), Lh="flat", Rh="flat", Ld=(-.5, -1, 0), Rd=(.5, -1, 0), Ln=(-.2, 0, 1), Rn=(.2, 0, 1), lean=(-9, 4, 0), head=(6, -8, 10), Lf=(.02, -.30, 0), Rf=(0, .22, .05), Rt=24),
                       "greet": dict(box=(.205, -.03, .22), L=(.62, -.48, -.42), Lp=(1, .6, -.3), Lh="flat", Ld=(-.2, -1, -.2), Ln=(-1, 0, .1), R=(-.36, -.24, .70), Rp=(-1, .2, -.4), Rh="open", Rn=(0, -1, 0), Rd=(-.15, 0, 1), lean=(-4, -9, 4), hips=(.035, 0, 0), head=(-3, 13, -4),
                                     Lf=(.0, .02, 0), Rf=(-.16, -.10, 0), Ry=-26, Rt=-12)}),
    # the opening scene: a stormy night, and the baby is coming. They have no names yet
    "mom": dict(skin=1, waist=.88, hair=("knot", "h_dark", "scarlet"), eyes="brown", face=dict(brow=1.15),
                wear=[("top", "rose", .92, 1.2, -.10, 0, "rose", .014), ("front", [([(-.40, 1.02), (.40, 1.02), (.24, .74), (.17, .0), (-.17, .0), (-.24, .74)], "cream", None), line([(-.24, .74), (-.17, .0)]), line([(.24, .74), (.17, .0)]), dot(0, .58, "rose", .006), dot(0, .38, "rose", .006)]),
                      ("collar", "cream", .13, .010, "cream")]),
    "dad": dict(skin=2, tall=1.12, sh=1.14, heads=4.9, thick=1.05, hair=("messy", "h_black"), eyes="brown", lash=0, jaw=1.2,
                face=dict(man, ew=.090, eh=.094, ez=.39, brow=1.75, nose_size=1.2, mouth_wide=1.15, wide=.93),
                wear=[("top", "pine", .94, 1.25, -.10, .04, None, .014), ("front", [([(-.52, 1.02), (.52, 1.02), (.34, .70), (.30, .0), (-.30, .0), (-.34, .70)], "bright", None), line([(-.34, .70), (-.30, .0)], .005), line([(.34, .70), (.30, .0)], .005), line([(-.26, .97), (0, .875), (.26, .97)], .005)]),
                      ("collar", "pine", .20, .020)]),
    "neighbor": dict(skin=2, tall=1.0, sh=1.05, heads=4.5, stout=.35, hair=("under", "h_gray"), eyes="gray", brow="h_steel", old=1, lash=0, jaw=1.15,
                     face=dict(man, ew=.084, eh=.080, wide=.93, brow=1.7, nose_size=1.7, mouth=.155, mouth_wide=1.25, blush=1), extras=[("rainhat", "oilskin"), ("towel", "bright")],
                     wear=[("top", "oilskin", .94, 1.35, -.10, .06, None, .016), ("front", [line([(0, .9), (0, .0)], .004)])]),
}
