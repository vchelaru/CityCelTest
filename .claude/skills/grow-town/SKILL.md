---
name: grow-town
description: "Turning a square town into one that looks grown, in phases, and improving the process each time. Triggers: larger or organic town, bent or angled streets, town sections, density that thins out, TOWN-TEST.md."
---

# Growing a town

Many towns will be made this way, so each one has to be easier than the last. `TOWN-TEST.md` has the results, plans and logs of all of them. The commands are in the `citycli` skill, and lessons about the land in `MAP-LEARNINGS.md`.

Before the sketch, read `WORLD.md`, the rules for how the world works, and in `WORLD-LOOK.md` the kinds of place that the town has. Every building, road and bridge follows them. The towns built before them don't, so don't copy their streets.

## Working order

1. Read the ground first: level land, rivers, and the roads that already arrive. `citycli map <hub> --heights` shows them up to 500 m around the town, and `Land.Ground` in `CityGen/Land.cs` gives height and water anywhere.
2. Give the town a reason and an old road through it, then a sketch from above. The user gets to see it, but building goes on without waiting for an answer.
3. Give every section a purpose, one place that shows it from the road with room to stop beside it, and something it sends to and needs from the others. Deliveries follow from that.
4. Try the riskiest new thing alone, on made-up ground, before it goes into a town.
5. Write the streets that sections share in `city.txt` and each section in `towns/<hub>/<section>.txt`. The top of `city.txt` explains it, and Sakura is a whole town. Settle the shared streets first, since every section stands on them.
6. Build one section, see with `citycli compare <earlier plan> <hub>/<section>` that nothing else changed, drive it with `citycli drive`, and only then go on to the next. Pictures and maps don't show boredom, so judge the first section and its way into town from a drive before any other is built. The user plays the town once, when it is finished, because their time is the scarcest.
7. Put it on the land. Give its `town` line in `land.txt` the box that the streets need (`check` says when one leaves it), a height near the natural ones, and a `slope=` that ends before any river. `map <hub> --heights` shows all three. Let the main road reach the edge of that box and point where the freeway goes. Then `citycli compare <earlier plan> --land <earlier land.txt>` says which roads, rivers and other towns changed with it.
8. Search the code for the old streets: `Places` in `CityRuns.cs`, `marks.txt`, `talks/`, tests, and the examples in the help.
9. Drive in and out by every road, by day and at night, and once off the end of a street over the fields.
10. Before anybody else looks at it, run `citycli review <hub> --before <earlier plan>` and look at its sheets: one picture from each end of every street, and drives in with their dull stretches. Also drive once at night. Ask of them: does the town's idea show in every section, does any building not belong, do rows look alike, is there an empty stretch?

As soon as the roads lie on the land, before any building is ordered, run `citycli check`. It finds dips, unreachable parking and things in the road, and says what to change. Run `dotnet test Tests --filter "RoadMapTests|RegionTests"` once before the merge.

## Every phase improves the process

A phase isn't done until what got in the way is written down where the next agent will meet it:

- **The tool or code is wrong, missing something or slow:** fix it if it is small and part of the task. Otherwise make a GitHub issue in this repo, after a search for duplicates, with the steps and what should happen instead, so that an agent can work from it alone.
- **A trap or a way around it that will come up in the next town:** a line or two here, under Traps. Remove it when the issue behind it is fixed.
- **A weakness of a map we have** (a dull stretch, repeated houses, a layout that bores) never becomes an issue and isn't mended, because these maps get replaced (user). What it teaches goes here or into `WORLD.md`, for the next map. Issues are for tools, code and real bugs.
- **What happened in this town:** the log in `TOWN-TEST.md`, with how long the slow steps took.
- **After each finished town:** compare its times with the table in `TOWN-TEST.md`, name the largest cost, and get the tool or rule that removes it built before the next town begins.

## Traps

- **Long roads bore, bent or straight, and so do repeated buildings.** Aim for something new in view at least every 30 s, also on the roads between towns, and for the same house twice within 60 m in under 10 % of the cases; Jokamachi has none, with more kinds of houses in its mix. The user's verdict on Sakura is at the top of `TOWN-TEST.md`. Drive every road with `citycli drive`, which keeps to the speed of the traffic there: it lists the stretches where nothing new comes into view, and what is new.
- **A town with a `center` on a land has no railings and no wall around it** (`RegionPlan.Open`), so cars can leave it anywhere. Where something drops off, write a `railing` line.
- **A new point early in a bent street moves everything after it.** Positions are meters from the first point, so lots, landmarks and trees further on need new numbers. `map` shows them. Settle the points of a street before placing things on it. A straight street that gets a bend also gets new houses, as `drawn.txt` is only for straight ones.
- **Two streets need 40 degrees or more between them** where they meet, or `check` refuses. Let the last 20 m of the side street turn toward the other one.
- **Cars turn around where a street ends in the open**, if the end is 25 m or more from its last crossing (`HubRoads.cs`). An avenue or a lane that ends in the open has no traffic there. A town where nobody can turn around gets none at all, and none over its freeways.
- **Crossings close together leave no room for lanes between them.** `check` names both and says how far apart they have to be: 18 m for two streets on a main road.
- **Trying a plan without touching `city.txt`:** `--plan Tests/bent_town.txt` with `check`, `map`, `shot` and `drive`. It has no `land.txt` then, so its ground is level. `--land <file>` puts it on another land; nothing of that is kept in `Content/Land`.
- **A road out is dull without something ahead.** Bends alone don't help. `MAP-LEARNINGS.md` under Roads says where things have to stand, and `citycli drive --every 5` shows how long nothing new appears.
- **Two sections with no shared street between them get in each other's way.** Their houses stand back to back, and the section whose name comes first gets the land. A border along a shared street avoids it.
- **Changing a `center` redraws every street within its reach**, ordered lots aside. Settle it before ordering lots, and tune one place with `built=` on a small area instead.
- **Lanes behind the first row need an area of their own with `built=` around .7**, listed before the larger area. Without it they become a closed row of shops like the street in front.
- **A station in a grown town needs a `railway` line** (top of `city.txt`), or its rails run straight for 280 m and no street can cross them. Keep each crossing about 20 m from the next junction, and put the next point on each side 75 to 100 m from the station and close to the line of its track, or the bend there gets too tight. `check` says how tight and where.
- **A new kind of building costs draws everywhere it can be seen from**, and a large town is close to the 700 of `FrameTimer.cs`. `citycli check <hub>` estimates the most draws and where, within about 50. Measure with `--drive` (README, Checks) from the end of the longest straight road before and after adding one. `trees=` on the `center` line saves triangles. The heights of `zakkyo`, 2 to 9 floors, share one model and cost no draws (`Tall.cs`): the `highest` line of a plan never picks 6 or 8, so ask for those on the lot, `lot on <road> at <x or y> <side> = zakkyo floors=6`.
- **A landmark on a hill shows only from streets that point at it**, within about 8 degrees, and only when it stands well above the houses. Place it first, turn the long streets of every section toward it, and ask `citycli check <hub> --sees <landmark>` from which streets it shows and what hides it. Trees count as open there, so take one picture from the best place.
- **On a road in, things have to stand right beside it**, one every 100 m or so: `stands teahouse on <road> at <m> <left|right>` in `land.txt`, also `wayside`, `farm` and the rest. It finds the place and faces the road. What is 100 m off doesn't count as new.
- **New colors don't hide a repeated model.** Give each street its own mix of at least five kinds of fronts (`area` lines), and write `varied` on the `hub` line: then no house stands beside its like or near its twin. `walls=` and `roofs=` there name the colors that suit the town. `citycli check <hub>` names what is left. That is mostly a kura, which has no colors, on a lot too narrow for the other kinds: add tsumairi or sangai to the mix. Don't write `lot` lines against repetition, since they go wrong with the next change of a street.
- **Order lots last.** Their positions go wrong as soon as a street, a mix or a `center` changes.
- **New models need Blender.** On Windows: `winget install BlenderFoundation.Blender`. In a new worktree all models look older than their sources, so `touch` the files in `Content/Models` before the first picture.
- **A new kind of shop is dark at night** until its name is in `Shops` in `NightPaint.cs` and in the `Front` line of `Night.cs`.
- **The road in must begin level.** Where a town lies a few meters above its land and `slope=` is short, the road drops within its first 10 m, and `check` says so. Let the level ground of the `town` line reach at least 10 m past the end of the street, or keep the default slope.
- **The level ground of a town dries out a lake that reaches into its box.** For water beside a street, end the box at the street, put the town 1 m or more above the water, and keep houses and sheds off the shore with `area park ... built=0`.
