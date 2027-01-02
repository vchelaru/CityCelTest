---
name: grow-town
description: "Turning a square town into one that looks grown, in phases, and improving the process each time. Triggers: larger or organic town, bent or angled streets, town sections, density that thins out, TOWN-TEST.md, towns/<Town>/NOTES.md."
---

# Growing a town

Many towns will be made this way, so each one has to be easier than the last. Each town's results, plan and log are in `towns/<Town>/NOTES.md`; `TOWN-TEST.md` has only the table that compares the towns. The commands are in the `citycli` skill, and lessons about the land in `MAP-LEARNINGS.md`.

Before the sketch, read `WORLD.md`, the rules for how the world works, and in `WORLD-LOOK.md` the kinds of place that the town has. Every building, road and bridge follows them. The towns built before them don't, so don't copy their streets.

## Working order

1. **Read the ground:** level land, rivers, and the roads that already arrive. `citycli map <hub> --heights` shows them up to 500 m around the town, and `Land.Ground` in `CityGen/Land.cs` gives height and water anywhere.
2. **Give the town a reason and an old road through it,** then a sketch from above. The user gets to see it, but building goes on without waiting for an answer. Every section has a purpose, one place that shows it from the road with room to stop beside it, and something it sends to and needs from the others. Deliveries follow from that.
3. **Lay the streets, without any building, in the fast loop** (below). Don't type them point by point: `citycli sketch` draws six plans from a few lines (`sketch --help`), `--to` writes the one you like, and you edit that. Shared streets go into `city.txt` and are settled first, since every section stands on them; each section's own go into `towns/<hub>/<section>.txt`. The top of `city.txt` explains the lines. Try the riskiest new thing alone, on made-up ground, before it goes into a town.
4. **Put it on the land.** Its `town` line in `land.txt` needs the box of the streets, a height near the natural ones, and a `slope=` that ends before any river. The main road reaches the edge of that box and points where the freeway goes. `citycli compare <earlier plan> --land <earlier land.txt>` says which roads, rivers and other towns changed with it.
5. **Build one section, and judge it and its way into town from a drive** before any other is built. Pictures and maps don't show boredom. `citycli compare <earlier plan> <hub>/<section>` says whether anything else changed.
6. **Search the code for the old streets,** if the town had any: `Places` in `CityRuns.cs`, `marks.txt`, `talks/`, tests, and the examples in the help.
7. **Run `citycli review <hub>`** and look at its sheets: does the town's idea show in every section, does any building not belong, do rows look alike, is there an empty stretch? Drive once at night, and once off the end of a street over the fields. The user plays the town once, when it is finished, because their time is the scarcest.

The fast loop, the quickest first. Go on only when a step has nothing left to say:

| After | Run | It says |
|---|---|---|
| every edit of a street | `check <hub> --town-only` | all faults at once with a place that works, and whether the streets are a grid, too straight or lack T-junctions |
| before ordering a wide or deep lot, or a landmark | `check <hub>/<section> --fits "<its line>"` | whether it has room there, what is in the way, and the closest places on that side where `check` accepts it |
| a narrow road or something beside one | `tight <hub>` | the tightest spot, and what stands there |
| the streets are clean | `drive --quick <hub>` | whether every road in arrives, with hits, draws and triangles |
| every change of a section | `review <hub>/<section> --quick` | its faults, draws, boring streets and tall buildings in the wrong place, in seconds |
| a section is done | `review <hub>/<section>` | the same, with pictures of its streets |
| the town is done | `review <hub>` | all of it, with the drives in |

Change the streets for what `check` says about their shape before any building stands on them. The limits come from real towns (`TownShape.Limits`).

## One section

For an agent that gets one section of a town whose streets are settled, on any computer. Edit only `towns/<hub>/<section>.txt`; what has to change in `city.txt` goes into the report.

1. Read the town's `towns/<Town>/NOTES.md`: what the section is for, its recognizable place, what it sends out and needs. Look at `map <hub>`, and at `WORLD-LOOK.md` for that kind of place.
2. Write the `area` lines: at least five kinds of fronts that suit it, `homes=` for streets of homes. Nothing else yet.
3. Order the recognizable place, with room to stop beside it, and two or three more things that a driver remembers. Point a `place` line at each that a quest could use.
4. Trees, and gaps with a reason: a rented car park, a garden, an empty plot.
5. `review <hub>/<section> --quick` after every edit, until it has no mistakes and names no boring street that you can help. `check <hub>/<section>` lists its repeats. Don't run `review` for the whole town.
6. `drive "<hub>.<street of the section> at <place>" --from` the nearest arriving road, and look at every picture: does it show in ten seconds what the section is for? Once more at `--hour 20:00`.
7. `compare <earlier plan> <hub>/<section>`: nothing else changed.

Done: no mistakes, no hit, nothing dull for 20 s in the section, twins under 10 %, draws and triangles within the limits, and a line in the log of the town with the minutes it took. Then merge and push.

## Every phase improves the process

A phase isn't done until what got in the way is written down where the next agent will meet it:

- **The tool or code is wrong, missing something or slow:** fix it if it is small and part of the task. Otherwise make a GitHub issue in this repo, after a search for duplicates, with the steps and what should happen instead, so that an agent can work from it alone.
- **A trap or a way around it that will come up in the next town:** a line or two here, under Traps. Remove it when the issue behind it is fixed.
- **A weakness of a map we have** (a dull stretch, repeated houses, a layout that bores) never becomes an issue and isn't mended, because these maps get replaced (user). What it teaches goes here or into `WORLD.md`, for the next map. Issues are for tools, code and real bugs. A mark of the user about a town's design is such a weakness: the flicker pass in `.claude/skills/citycli/SKILL.md` says how it is closed.
- **What happened in this town:** the log in `towns/<Town>/NOTES.md`, with how long the slow steps took.
- **After each finished town:** compare its times with the table in `TOWN-TEST.md`, name the largest cost, and get the tool or rule that removes it built before the next town begins.

## Traps
- **A town that is level from end to end is dull, however good its streets are.** The user on Watase: it "looks good but it's soooooo flat". A new town has height in it: a part that lies higher and one that lies lower, or smaller rises and dips along its streets, following the natural ground the way the hill towns do (see how their `town` lines in `land.txt` use the height and `slope=`, and `map <hub> --heights`). Plan where the heights change in the sketch, before the streets, and drive the first section to see that a rise comes into view.

- **The largest city has a district of real skyscrapers in its middle** (user, on Watase). Thinning out toward the edge isn't enough: the middle has to rise far above the rest.
- **A street or road bends only for a reason the driver can see** (user, mark 107 on Furumichi_nishi): a hill, water, a rock, an old building or the edge of somebody's land. Where nothing is in the way, people build straight. A bend put in only to look grown or to hide what comes next reads as fake.
- **Every crossing has a point:** each of its arms leads somewhere that a driver could not reach as well without it. Two roads that only end in each other are a bend, with no lights or zebras of a crossing: write them as one road, or let a third street with a destination of its own arrive there. An arm that stops after a few meters, or that joins a parallel street with nothing of its own along it, gives a crossing no point either.
- **Lit signs stand at many heights** (user, mark 146 on Shinto): on low roofs, halfway up walls and on top of towers. At night a town is seen from far away as its lights, and signs that all sit at one height draw a level line through it.
- **Height follows what the land is worth** (user, mark 104 in Shinto: a tower beside a grass field). People build high only where no land is left, so a town never starts with tall buildings. From open land it goes: single low houses with gaps, then closed rows, then 3 or 4 floors, and towers only in the middle of that. A building over 3 floors has built land on every side.
- **The road a building faces caps its height** (agreed with the user): lanes up to 3 floors, ordinary streets about 5, main roads about 10, and towers only on avenues inside the one or two districts of towers. Towers stand with other towers. Height drops within one row behind the avenue, so a tower's back or side may touch a lane of low houses: tall walls along the wide road and a maze of low houses behind them is the look of a Japanese city. `review <hub>[/<section>] --quick` lists under "tall buildings" every building over 3 floors with open land on a side, and every one higher than its road allows.
- **Long roads bore, bent or straight, and so do repeated buildings.** Aim for something new in view at least every 30 s, also on the roads between towns, and for the same house twice within 60 m in under 10 % of the cases; Jokamachi has none, with more kinds of houses in its mix. The user's verdict on Sakura is in `towns/Sakura/NOTES.md`. `review` names the boring streets of a town, and `citycli drive` the stretches of a road between towns.
- **A town with a `center` on a land has no railings and no wall around it** (`RegionPlan.Open`), so cars can leave it anywhere. Where something drops off, write a `railing` line.
- **A new point early in a bent street moves everything after it.** Positions are meters from the first point, so lots, landmarks and trees further on need new numbers. `map` shows them. Settle the points of a street before placing things on it. A straight street that gets a bend also gets new houses, as `drawn.txt` is only for straight ones.
- **Cars turn around where a street ends in the open**, if the end is 25 m or more from its last crossing (`HubRoads.cs`). An avenue or a lane that ends in the open has no traffic there. A town where nobody can turn around gets none at all, and none over its freeways.
- **Trying a plan without touching `city.txt`:** `--plan Tests/bent_town.txt` with `check`, `map`, `shot` and `drive`. It has no `land.txt` then, so its ground is level. `--land <file>` puts it on another land; nothing of that is kept in `Content/Land`.
- **Two sections with no shared street between them get in each other's way.** Their houses stand back to back, and the section whose name comes first gets the land. A border along a shared street avoids it.
- **On a shared street, the `area` of the section whose name comes first counts** where two overlap, whatever the order in the files. End your areas where the street stops being yours, and order lots where another section's area covers yours.
- **Changing a `center` redraws every street within its reach**, ordered lots aside. Settle it before ordering lots, and tune one place with `built=` on a small area instead.
- **Lanes behind the first row need an area of their own with `built=` around .7**, listed before the larger area. Without it they become a closed row of shops like the street in front.
- **A station in a grown town needs a `railway` line** (top of `city.txt`), or its rails run straight for 280 m and no street can cross them. Keep each crossing about 20 m from the next junction, and put the next point on each side 75 to 100 m from the station and close to the line of its track, or the bend there gets too tight. `check` says how tight and where.
- **A new kind of building costs draws everywhere it can be seen from**, and a large town is close to the 700 of `FrameTimer.cs`. Compare `drive --quick <hub>` before and after adding one. Over the limit, `drive --quick <hub> --draws` (or `shot "<place>" --draws`) lists in the same run which kinds cost the most draws and triangles at the worst place, with their copies in view; a `shared` row goes only when all its kinds are out of view. `trees=` on the `center` line saves triangles. The heights of `zakkyo`, 2 to 9 floors, share one model and cost no draws (`Tall.cs`): the `highest` line of a plan never picks 6 or 8, so ask for those on the lot, `lot on <road> at <x or y> <side> = zakkyo floors=6`.
- **A landmark on a hill shows only from streets that point at it**, within about 8 degrees, and only when it stands well above the houses. Place it first, turn the long streets of every section toward it, and ask `citycli check <hub> --sees <landmark>` from which streets it shows and what hides it. Trees count as open there, so take one picture from the best place.
- **On a road in, things have to stand right beside it**, one every 100 m or so, since bends alone don't help (`MAP-LEARNINGS.md`, Roads): `stands teahouse on <road> at <m> <left|right>` in `land.txt`, also `wayside`, `farm` and the rest. It finds the place and faces the road. What is 100 m off doesn't count as new.
- **New colors don't hide a repeated model.** Give each street its own mix of at least five kinds of fronts (`area` lines), and write `varied` on the `hub` line: then no house stands beside its like or near its twin. `walls=` and `roofs=` there name the colors that suit the town. `citycli check <hub>` names what is left. That is mostly a kura, which has no colors, on a lot too narrow for the other kinds: add tsumairi or sangai to the mix. Don't write `lot` lines against repetition, since they go wrong with the next change of a street.
- **A landmark across the end of a street** shows whole only on the line of that street, and a row of trees beside it hides it: write `trees` twice with a gap, and look from 30 and 120 m. Large trees on both sides of an avenue hide its towers too. `area park` is open lawn where the `center` lines have a low `trees=`: write `trees=` on the area for a wood.
- **`review` says under "boring streets" why each stretch is dull:** for both ways along it, what was new and when, what came into view without counting, and what is ordered beside the street and never counted (too low, beside the car, or hidden by which house). A model is named with its lot (`home_86 on Kuwa at 120 north`). Read that before ordering anything more.
- **What counts as new in `review`:** a crossing of the street where the driver can turn, once it comes into view; each landmark and ordered lot by its place, so a second car park further on counts; a model not seen for a minute. A row of the same homes stays not new (the user's verdict on repeated houses), and so does a crossing of two other streets.
- **Ordered lots that come into view at the same moment count as one** in `review`: for a dull street put the next one behind a bend, on its outer side. On a straight street low lots are all in view at once, so spread them out.
- **Order lots last.** Their positions go wrong as soon as a street, a mix or a `center` changes.
- **New models need Blender.** On Windows: `winget install BlenderFoundation.Blender`. In a new worktree all models look older than their sources, so `touch` the files in `Content/Models` before the first picture.
- **A new kind of shop is dark at night** until its name is in `Shops` in `NightPaint.cs` and in the `Front` line of `Night.cs`.
- **The road in must begin level.** Where a town lies a few meters above its land and `slope=` is short, the road drops within its first 10 m, and `check` says so. Let the level ground of the `town` line reach at least 10 m past the end of the street, or keep the default slope.
- **The level ground of a town dries out a lake that reaches into its box.** For water beside a street, end the box at the street, put the town 1 m or more above the water, and keep houses and sheds off the shore with `area park ... built=0`.
- **Before naming a section after water, look where the water shows from its roads**, with `citycli shot`.
- **Triangles come from the houses that fill a large town, seen from the road outside.** A kind that stands there by the hundred needs a far model (`CityFiles.HasFar`). `--costs --list 300` names the kinds.
- **A freeway or road over the land begins at the edge of the level ground**, not inside it: lead the last street there. That street is `main` for a freeway and `street` or `main` for a road with one lane each way, never `old`.
- **An avenue that goes on as a narrower street needs a crossing where it ends**, or trucks can't turn there. A bend of both in one line isn't enough.
- **A freeway needs a level stretch near each town**, or nobody can turn around on it for kilometers: an opening wants under 2.5 %, bends over 400 m, and 150 m to the next tunnel. Keep one when you place a town or move the start of a freeway.
- **A box of an `area` doesn't fit a street that runs at an angle.** Write several small boxes along it with the same mix, before the larger area, as `towns/Watase/east.txt` does for Uo_kaido. A lot `centered at` has to lie inside one box: `check` names the closest place.
- **What stands beside a road with a ramp is seen by one direction only.** Cars join from the ramp after the place where it arrives, so put the first thing a driver should see past that place, on the left.
- **`varied` breaks up every group of one kind.** Where a few alike belong together, such as storehouses, order them as `lot` lines in twos and threes, with another house or a garden between the groups.
- **A farm is ordered as a lot:** `lot on <road> centered at <m> <side> = farm` puts house, storehouse, shed and a yard open to the road there, 22 m along the road and 20 m deep. Where a street or a lot lies within those 20 m, `check` names the closest place with room. In a dense area, a small `area park ... built=0` listed first keeps the land beside it open.
- **For open country inside a town, write `built=` under .1 and order nothing but the landmarks:** farms with a yard, fields, hay racks and scarecrows come by themselves. Cover every street with an `area`: `check` names those without one.
- **`name=` on a school, bath or workshop is a model of its own, made with Blender.** So is each text of a town's `names` line, which names its banks, hotels, towers and department stores. On a computer without it, use a name whose `lettering_*` file is in `Content/Models/City` already, or leave the name off and say so in the log.
- **A quarter of one kind of home is dull to `review` wherever 15 s pass between two crossings.** Order something that isn't a home about every 150 m of each street before the first `review`: a school, a store, a small shrine, a mast at the end of a long street, a rented car park.
- **An open view needs `area park ... built=0 trees=0`.** With `area houses ... built=0` a farm can still come into it.
- **On the inner side of a bend a lot gets longer than its front,** 22 m for a front of 16 m, and a deep landmark runs into its own street. Put wide and deep buildings on the outer side or a straight part.
- **A `citycli drive` that turns left into a `lane`, `old` or `quiet` street may stick behind a car that waits there.** That is the tool's driver, which never backs up, and not the town: route the drive another way before you change a plan.
