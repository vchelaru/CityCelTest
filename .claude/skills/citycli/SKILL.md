---
name: citycli
description: "Making and changing the scenes of the city with the citycli tool. Triggers: city.txt, buildings/, marks.txt, flicker pass, new hub, road, landmark, lot or freeway, new building type, map or screenshot of the city, the user just reproduced a bug, out/sessions/, car physics bug."
---

# citycli

`city.txt` is the plan of the city, and everything else is derived from it. You edit the plan by hand; `citycli` says what is wrong with it and shows the result. The first lines of `city.txt` explain what can stand in it, and the tool's help is the reference for the commands:

    dotnet run --project CityCli -c Release -- --help

## Working order

1. Look at the closest existing hub first, in `city.txt` and with `map <hub>`.
2. Copy `city.txt` to `out/before/city.txt`, and `towns/` beside it when there is one, for step 5. Edit `city.txt`, then run `check` until it has no mistakes. `check <hub>` lists the lengths that are still free for lots, and `--town-only` answers in 2 to 10 s while you edit, with all that makes the streets undrivable at once, but looks at nothing outside the town. `tight <hub>` says how many cm a car has left in each narrow road and what is closest there.
3. Run `map <hub>` and look at the picture. Fix the layout here, before any screenshot.
4. Run `shot` with all the spots you want in one call, and look at every picture: down the main road from both ends, across the road at each lot and landmark you asked for, down one side street, and the hub from above. Repeat one of them at `--hour 17:45`.
   `review <hub>` does steps 2 to 5 for a whole town in one to two minutes, on one screen: what is wrong with the worst on top, drives in, boring streets, and pictures from both ends of every street. Use `--quick` after an edit, and `review <hub>/<section>` while you work on one section.
5. After a change to an existing hub, run `compare out/before`. It lists every building that is different, also those you didn't mean to change. After a change to `land.txt`, copy that one too and add `--land out/before/land.txt`: it also lists the roads, rivers and towns that moved. Name spots after the file to get before and after pictures for the user.

If the user has the game open, they see your change by pressing H.

**A picture of the interface is a state, and nobody plays to it:** `state offer paid purse_esc` takes one of each in one run, with its label, in `out/states`. `state` alone lists them. A new one is a few lines in `states.txt`, whose first lines say what can stand there: a place or a mark, the hour, the weather, the mode, the money, the finished quests, and one thing that shows. The first run starts the hidden game, and each one after it takes a few seconds. `--state <name>` begins the game itself in it, with nothing read from or written to the player's own game.

## What makes a hub good

The tool only reports facts. These are for you to judge in the pictures:

- It has one idea of its own that no other hub has, and its landmark shows that idea from the main road.
- The streets close into loops, so that a drive through never ends in a dead end.
- Areas differ from street to street: shops where people arrive, houses or old town behind.
- The skyline and the density differ from the neighboring hubs.
- A few ordered lots mark the places that matter. The areas fill the rest better than a long list of lots.

## What the user wants the city to be

- **Buildings come from real ones in Japan.** Before you model a new type or landmark, find a photo or a Street View of a real building and look at its proportions, floors, windows, roof and signs. Name the place in the first line of its `.py` file. A variation of a type we already have, such as a taller office, needs no reference. Use the reference to look at only: no copied pictures or traced shapes, and invented shop names and logos.
- **One really large city, with tall buildings.** Lean towards dense streets between high buildings. It should feel grown over time instead of laid out as a small grid. Where tall buildings may stand is in the `grow-town` skill, under Traps.
- **Scenic routes between cities.** The way to another city is a drive worth taking, with its own places and views, instead of a plain curved freeway.
- **The six hubs are experiments.** Use them to test the tool. Don't spend time on improving them or adding more of the same kind.

## Traps

- Positions in a hub count from the hub's own 0,0. Freeway points and seas use the coordinates of the whole land, which are on `map` without a hub.
- An area can name its own mix of types, as in `area oldtown 0,0 -> 90,60 ryokan=2 kura=0`; `check --help` has the usual numbers. Use it instead of an `area` line in `buildings/`, which puts the type into that area of every hub.
- `lot on <road> at` takes the lot that is at that position, so the building's middle can be some meters away; `check` prints where it is. `centered at` puts the middle there.
- A freeway joins the end of a `main` road and clears the land there. Keep ordered lots and landmarks away from that end.
- Where two roads of equal width meet, the one listed first gets the corner lots. Moving a road line up or down therefore changes buildings.
- `drawn.txt` keeps the buildings of the streets as they were on 30 December 2026, so that a new side street changes only the lots at its corners. Never edit it or write it again.
- Another `seed` draws the whole hub anew. To change one house, order that lot instead.
- `out/` is overwritten by every run. Never edit it, and don't put pictures anywhere else in this folder.

## A new building type or landmark

`new-building <name>` makes one that already works and prints the next steps, and `--as landmark` makes a landmark with its own land. Look at it with `show <name>`, which needs no place in the plan and has all its colors, and change one thing at a time in `buildings/<name>.py`. Place it when it looks right. The parts to build with (`Site`, roofs, balconies) and all other buildings as examples are in `japan.py`, and the plain solids in `kit.py`, both in `art/`. The colors are the materials of `materials.txt`: use them by name. No C# code mentions a type.

What stops the car must look like it does: over 0.6 m tall, such as a wall, a railing or a hedge. Ground that is lower lies level with the lot's paving, and `solid` lines in `buildings/<name>.txt` leave it out of what stops the car; `check` finds models that break this.

Keep the wall and roof colors that the `.py` file returns as the only ones that vary. Every other color stays the same in all copies.

No building has a sign on the map on M. A sign is on the map only where the player can do something today: a shop where something can be bought (the mod shops), a place where a quest starts or that the running quest names, and whatever else the game really lets them use (fuel, repair, paint). Car parks, towers, shrines, schools, factories, restaurants, workshops: no sign, until something can be done there. The town's name stays. The drawn streets, rails and water orient the player. Never two signs that overlap: at the zoom where they would, the less important one goes. A sign comes from a spot in `talks/` that `opens` a place or `starts` a talk. **A sign shows the place's name, never what you do there:** the spot's `name` line ("Oki's Repair Shop": whose it is and what it is, as the building's own sign says where it has one) is on the map and on the shop's screen, and its `action` line ("Repair") is only the hint for Enter at the circle. A talk's sign is named after who speaks first. `check` and `citycli talk` refuse a spot with a sign and no name, a name that begins with a verb, and two shops of one kind with one name. The one sign without anything to do is the house, which marks where the player lives: `sign house` on a spot, and a spot with only that line, a `name` and an `if` marks a place without a circle ("Home", and "Mom and Dad" once the player has moved out); `talks/sample.txt` has the lines. A new sign (`MapSigns.cs`) is a plain pictogram as on Japanese maps and road signs, and goes through the naming test: `map --signs` writes all signs with numbers and no names, a fresh agent that knows nothing of the game gets only that picture and "write what each numbered pictogram on this map legend shows", and whatever it names wrong is drawn again and shown to another fresh agent.

## A flicker pass

Only when the user asks for one. `marks.txt` holds the places they marked with Z in the game. It is local to the computer where they marked and git ignores it: read the play folder's file there (`F:/GitHub/CityCelTest/marks.txt` on the user's Windows computer), never expect it in a worktree or a clone, and paste a mark's lines into any task for another computer. To run `mark <n>` in a worktree, copy the file into it. The app only adds to it, so you set the states, in the play folder's file. A mark with `panel=` in its `view:` line was made with that window or shop open (`over=`: the element of Gum under the mouse) and may be about the interface: look at its picture, `out/marks/<n>.png` in the play folder, and `mark <n>` refuses one whose `under:` is only the panel. The line `weather:` has the sliders, the rain and haze of that frame (`most`, `begins`, `deep` are the haze of its panel, and `shown=most,begins,deep` the one in the picture, which rain makes thicker), and the lightning that glowed (`flash=none`: none), so never guess those from colors. `surfaces:` names every face within 10 cm behind the first one, with its lift: two at `+0 mm` with the same lift fight. On the ground, `lies on:` names what of the plan was laid there and by which part of the town (`pave_stone of plaza -78,44`, `road along a curve of ...`). `seen from its back, so not drawn` is a hole: that face is turned the wrong way, and the fix is the order of its corners where it is made. `light:` is for light that looks wrong: `faces` (the normal) and `lies` (the real face) far apart mean a wrong normal (`a blade with the normal of the ground`: grass, on purpose), and a bright picture with something close `before the sun` means a missing shadow. `frames:` says which of the 30 frames after the mark differ from the one before, with how many copies of the marked model the culling had in view, and names a picture of all of them (`out/marks/<n>_frames.png`): look at it first for anything that comes and goes. `lamp light: its picture ends N m before this` (at night) means the place is outside the 512 m picture of the lamps' light on the ground (`Night.cs`, `UnderLamps` in `Cel.fx`), so lamp light there is a fault. `note:` is what the user typed about the mark (the game offers a button for it after Z), so read it first. `drawn:` says whether the model under the mark was in the culling's lists of that frame: `NOT in this frame` is a mark on something that was left out, though the ray hit it. `mark` draws the view in it.

**A mark about how a town is designed changes no town.** What the user says about its streets, crossings, blocks, what stands where or how it looks as a town is a rule for whoever builds the next one, because these maps get replaced. Write the principle as one line among the rules in `.claude/skills/grow-town/SKILL.md` and set the mark to `noted: <principle>, in <file> (<sha>); <the place> itself is left`. A defect is still fixed: a polygon over a road, a sign standing in a lane, something that flickers, a road that doesn't connect. To tell them apart, ask whether a town built again by the same rules would show it again (design), or whether one thing here came out other than the rules meant (defect).

1. Run `mark <number>` for every open mark, and look at the pictures.
2. Group the marks by cause, and fix the cause instead of the single spot. Faces of different colors in one plane are separated by `separate` in `realtime.py`. `ToClip` in `Content/Cel.fx` keeps depth exact far from 0,0. Dark patches on trees mean that the model that casts a shadow isn't the one that is drawn: `FarModels` in `Cel.fx` keeps far models to the cascade that casts with them. What comes and goes only while driving doesn't show in a view that stands still, and a mark is made standing: `mark <n> --drive 40 --back 12 --step 0.05` moves the eye along the road and lists the frames in which the culling drew the model (`NOTHING`: left out). What hides a copy is `Occlusion`, fed by `Culling.AddWalls` with the walls of the model that is drawn there. What moves and changes in every second frame: `mark` can't show it, because it draws each view three times without traffic. Look at the picture that the game saved in `out/marks/`, and draw the frames with `CityRuns.Film`. `DepthFrom` in `CelRenderer.cs` sets how thin a detail can be at a distance: 6 cm hold still up to about 1.6 km, and less while something is right in front of the camera.
3. A cause that isn't tied to one spot shows in other hubs too: compare `flicker` before and after, from freeways that see a hub from 300 to 1000 m away.
4. Run `mark` again on every mark, and change `open` to `fixed: <the cause>`. If the city changed and the view no longer exists, write `closed: <why>`. Never delete or renumber a mark.

## Judging how a drive looks and feels

`drive` drives the game's car for you, with its real physics and traffic. Drive a stretch, look at the sheet it names, decide, and drive on:

    citycli drive "Sakura shrine" --from "Sakura.Ekimae at 20 ahead" --speed 40 --hour 17:45
    citycli drive "Shinto" --after last --for 60
    citycli drive --hand "4 speed 30, 2 steer .3 speed 30, 2 throttle -1" --after last

`drive --quick Shinto` answers without pictures: hits, draws and triangles on all roads into a town, or on the routes that you name.

The pictures are what the driver sees, and each is also a file of its own. What moves between two pictures doesn't show in them: use `--every 1` for a short stretch.

It also names the places with the most draws and the most triangles. `OVER THE BUDGET` means that a frame there has more than the game can draw at 120 frames per second: README.md under Speed says how to get below it. `shot "<that place>" --draws` lists what its draws are made of and which lines of the plan ask for them, also in other towns in view.

## When the user reproduced a bug while driving

Every played session is recorded. Start with this, before you ask anything or read code:

1. Run `session`, and copy the file it names out of `out/sessions/`, because the game deletes old recordings when it starts. Pass that copy to the next commands.
2. Find the moment the user means, and look at it with `session <copy> --around <step>`. For a stutter or low fps, read its `slow` lines: the head of the file explains them.
3. Run `session <copy> --replay`. When it is exact, the bug is reproduced.
4. Turn the moment into a failing test in `Tests/`, then fix it. Run `--replay` again: it differs from the fixed step on, and its list shows whether the moment is gone.

## When the tool is not enough

If you have to write a script, work out coordinates or read the source to make a scene, a command or an option is missing. Add it to the tool in the same task: a file in `CityCli/Commands`, a line in `Cli.cs`, its text in `Help.cs`, and a test in `CityCli/Tests` that fails without it. Commands report facts and never choose a design.
