# City cel test

Five small Japanese towns joined by a ring of freeways, to drive through in flat cel colors. In order: Sakura (grown along an old road), Minato (harbor), Shinto (the big city), Teramachi (temples), Midori (suburb), and back. A freeway from Shinto leads north to Tenjin, a smaller city on a hill. It is meant to grow into reusable parts. The car physics is the part to keep iterating on.

**[Play in the browser](https://vchelaru.github.io/CityCelTest/)** (needs a keyboard or a gamepad)

**[Download for Windows](https://github.com/vchelaru/CityCelTest/releases/tag/windows-latest)**: the latest build of `main`. Unpack the zip and start `CityCelTest.exe`; nothing else has to be installed. The exe is not signed, so Windows SmartScreen warns at the first start: choose "More info", then "Run anyway". Only games with the same network version play together; the loading screen shows it in a corner.

    dotnet run -c Release

On Windows that is the game on DirectX 11, built into `bin/dx` and `obj/dx`. `-p:DX=false` gives the OpenGL game there, in `bin` and `obj` as on a Mac and on Linux; `-p:VK=true` gives Vulkan. Each of them begins at 1x sharpness unless the computer has kept another (`out/settings.txt`); in a browser it is 0.5x. `CityCli`, the tests and the scripts in `Tests` use the OpenGL game on every system: build it for the scripts with `dotnet build -c Release -p:DX=false`.

| Key | Gamepad | |
|---|---|---|
| W, S | right and left trigger | gas, and brake or reverse. While the car backs up a mirror shows what is behind |
| A, D | left stick | steer |
| Space | B | hand brake, while held: it locks the rear wheels. Steer into a turn and hold it for a drift, with or without gas; the slide stays below the angle at which the car would spin, and ends soon after letting go |
| Q, E | left and right shoulder button | turn signal to the left, to the right. The same again: off. It also goes off by itself after the turn, or when you steer the other way |
| Arrow keys | right stick | look to the right, to the left or behind while held; two together: between them. In the free camera they turn it, also up and down |
| Home, End with an arrow key | left stick up, down with the right stick held | look up, as far as 45 degrees, or down a little. Letting go of the arrow key or the right stick brings the view back |
| C | Y | free camera. Keys: WASD, Q/E down and up, arrow keys or the right mouse button held to look, Shift: faster. The higher above the ground, the faster. Pad: sticks, triggers down and up, right shoulder button: faster |
| R | Restart, in the window of Start | in Free Mode: back to the start. Crates, boxes, parked cars, vending machines, benches and planters that were pushed around stand where they began again, whole and without the cans, and the traffic starts anew, also after H |
| M | Back (View) | map, which opens on the town around the car. The wheel, + and - or the right stick zoom, as far out as the whole land; dragging, W, A, S, D or the arrow keys move it. With a gamepad the left stick moves a ring, which takes the map along at the edge. Click or A: a flag as your destination, on the nearest road or at what the sign there stands for, and the line leads to it, before that of a quest. Again on the flag: no destination. It goes when you arrive. Double click or X, in Free Mode: the car is there at once, on the nearest road. M, Back or B: close it. In the middle lies the Playground, with ramps, jumps, a hill, a banked curve and a bridge, at the end of a road from Sakura. Yatsuda is a valley of rice fields with dirt tracks, and no road leads into it |
| G | X | another car or the plane ([PLANE.md](PLANE.md)), in Free Mode only. The plane: Arrow up gives full power, Arrow down takes it to low for taxiing and then off, and held on the ground it brakes, A D turn, S lifts the nose (and brakes on the ground), W lowers it; with the gamepad RT, LT and the left stick. A, D, the d-pad or the left stick choose, Enter or A drives it from where the car stands, G, X or B: not |
| Enter, 1 to 4 | A | in a circle on the ground: begin what the hint says. In a talk: show the whole line, go on, choose. While parked also W, S or the arrow keys, and Space. The d-pad marks an answer. The mouse works too. A call on the radio goes on by itself and leaves the car to you |
| Enter | A | in the circle of a shop: go in. Esc or B leaves. The gas station and the repair shop are on Yukemuri, the main road of Yunohana: Enter fills the tank, or repairs the car |
| Enter | A | in the circle of the paint shop, in front of the white storehouse on Yubatake in Yunohana: go in. W, A, S, D, the arrow keys, the d-pad or the left stick choose a look, Enter or A buys it or puts on one you own, Esc or B leaves. With the mouse, a click on a card does the same |
| Enter | A | in the circle of the garage with the big ram bar on its roof, by the factory in the west of Watase and on South_arc in Sakura: go in. Enter, A or a click on the card buys a ram bar for the car you drive, Esc or B leaves. With it the front takes no damage from the side or the back of another car, and a quarter from another front. Walls and pillars still hurt |
| Enter | A | in the circle of a bed, as at Aunt Mari's house once her quest is done: sleep. A, D, the left and right arrow keys, the d-pad or the slider choose the hour to wake up at, Enter or A sleeps, Esc or B leaves |
| J | d-pad up | all quests. W, S and Enter: which one shows while driving. J again, or B: close it |
| V | | a panel with sliders for the haze, while the game goes on. Haze: 0 % is none, 100 % the usual, 200 % far too much, and it moves the three below. Reset: the usual |
| K | | the same for the clouds: how cloudy it is, the wind, which also pushes the car, bends the trees and, from about 12 m/s on, swings the power lines, their height, and the precipitation, rain or hail, which slants with the wind, brings clouds and haze, and leaves clear air behind. Reset: the weather changes by itself again Lightning: one strikes ahead at once, but no more than 3 flashes in a second |
| Z | | hold: a ring at the mouse shows what will be marked; let go: mark it, in `marks.txt`, which stays on this computer (git ignores it), with a picture of the window in `out/marks`. Also with a window, a panel or a shop open, which the mark then names, but not while typing into a box. Let go outside the window: no mark |
| N | press the left stick | in the 4 seconds after a mark, while "Add a note" is on screen: type a note on it, which goes into `marks.txt` too. A click on "Add a note" does the same |
| P | | for writing a quest: the line of a place for where the car stands, on the screen and in `out/places.txt`. Only on a street of a town, and not in a browser |
| I | press the right stick | hide the key hints, or show them again. The window of Esc has a row for it too, Key hints. It is remembered in `out/settings.txt` |
| F | d-pad down | repair the car and fill its tank |
| T | | on to the next time of day |
| , and . | d-pad left and right | half an hour back or on |
| H | | load the files in `cars/`, `handling.txt`, `daylight.txt`, `materials.txt`, `effects.txt`, `clouds.txt`, `lightning.txt`, `traffic.txt`, `people.txt`, `paint.txt`, `shops.txt`, `city.txt`, `towns/`, `buildings/`, `talks/` and `quests/` again |
| Esc | Start | pause: everything stands still, and a window has Resume, Restart and Exit (in a browser no Exit). W, S, the arrow keys or the d-pad, then Enter or A, or the mouse. Esc again: resume. In Story Mode, Stories lists the quests in order: Enter or A starts one, and the wheel scrolls too. While a quest plays this window has Leave the story. Title screen puts the car back where the game starts and shows the title screen: Story Mode goes on with the first quest that wasn't played to its end, Free Mode is the same city without quests and talks, with its shops. A start without arguments opens on it. Host a game and Join a game are here too, see [Playing together](#playing-together); then nothing stands still. Create a race, for the host or who plays alone, opens the map: a click or A chooses where the race starts and then where it ends, each on the nearest road and at least 200 m apart, then Start begins it. Esc or B goes one step back. Key hints hides or shows them, as I does. Sharpness, from 2x to 0.5x, is how many pixels the scene is drawn with for each one of the window, across and down: A and D or the d-pad change it at once, Enter, A or a click take the next. It begins at 1x, and at 0.5x in the browser. Lower is faster when the graphics card is the limit. It is remembered in `out/settings.txt` |

A gamepad can be plugged in at any time, and the keys keep working. The hints on the screen name the buttons or the keys, whichever were used last.

## Playing together

Up to six players drive in one city, each on their own computer, those at home and those who join over the internet in the same game. It belongs to the one who hosts; the others come and leave whenever they want.

1. The host presses Esc, chooses Host a game, types a name and chooses Start.
2. The others press Esc, choose Join a game, type a name and choose the game from the list of those on the home network. A game that can't be joined says why: it is full, or has another version, and then both versions and whose is older.

The game keeps the name that you type when a story asks for it, also for the next start. The opening asks each time, with that name filled in, and Enter goes on; any other line that says your name asks first only when there is none yet. A name typed under Host a game or Join a game holds until you close the game. With a gamepad, A on a box opens letters to choose from: A types, X erases, B is done.

Windows asks the host once whether the game may use the network: allow private networks. macOS asks once whether the game may find devices on the local network: allow that too. Some networks, such as those for guests, block the search; Type an address, below the list, takes the address that the host sees in the window of Esc.

Over the internet the others need only the host's code, and no router has to be set up. The host's window of Esc shows it, 8 letters and digits: a click, Enter or A on it copies it. The others press Esc, choose Join a game and Join with a code, and type it. [In a browser](https://vchelaru.github.io/CityCelTest/) it goes the same way, with a host who has the same version on a computer: a browser can join but not host, and after a minute in a background tab it is out of the game. Some networks, such as those of phones and companies, let no game through. Then the host's router has to pass on UDP port 47800, and the others choose Type an address, type the internet address of the host's home, and then the code. At home nobody needs a code. Who is at home goes by where a packet comes from: private addresses and the networks of the host's computer, but not its router, because some routers put their own address on what comes from the internet.

**The demolition derby.** Two to six who play together drive into the bowl west of the playground's start. One stops in the orange circle in its middle and presses Enter or A, and Enter or A again to the question (Esc or B: not now). Everybody gets a ram bar for the round, bought or not, and is put on the oval, whole, and held while it counts down; a wall closes the way in, from one outer end of the bank to the other, so that nobody drives around it on the ground. A hit into the side or the back of a car takes health from that car, by the speed at which the two met; nose against nose takes a little from both; a wall or a pillar takes it from whoever hit it; boxes, barrels and cones take none. A crash gives a car several knocks; those that it gets from the same car, or from solid things, within a second count as one crash, which costs what the hardest of them costs (`Round.Once`). A bar over every car shows its health. Who has none left, or leaves the bowl over the rim, is out and burns. The last one wins, or after 3 minutes the one with the most health, and equal ones tie. Until all stand in the middle again afterwards, nothing repairs a car or takes it away: F, R, H, G, the map's jump and the shops are off. The host counts; `Online/Event.cs` and `Online/Derby.cs` have the rules and their numbers, `CityEvent.cs` what the game does with them, and `python3 Tests/event.py FOLDER` plays a round with two hidden copies, `python3 Tests/event.py FOLDER three` two rounds in a row with three.

To try it on one computer, start the game two or three times with `dotnet run -c Release -- --local --size 900x560`. Join a game then looks only on this computer. With `--local` the host can only be reached from the same computer, and Windows asks nothing.

The time, the weather and the lightning are the host's, so only the keys and panels there change them. The traffic is the same for all too: the host's computer calculates it around everybody, and whoever hits a car moves it until it lies still. A wildfire is the host's as well: whose wreck lights a tree asks the host, everybody sees the same trees burn, who joins later sees the burnt ones, and only R or H at the host makes them whole. Its cars are shared out between players who are far from each other. Everyone sees each car in the look that its player chose in the paint shop; until then the small car's color tells the players apart, and the other cars look as they come. A package that somebody carries for a quest, and a ram bar, are on their car for everyone. Money, bought looks and mods are each player's own. Crates and other loose things, people and quests are each player's own for now. The car of another player pushes the loose things here all the same, so a stack falls for everybody when somebody drives through it, but it lies a little differently on each computer; parked cars that are no traffic still let other players through.

## Files to edit

- `city.txt`: the plan. A large town can have its sections in files of their own, `towns/<hub>/<section>.txt`. Each `hub` is a town with its own roads, areas, landmarks and single lots, in its own coordinates, so changing its position moves all of it. Each `freeway` joins two towns through a few points. The land between them is filled in by itself. Press H to see a change: the car stays where it is, or goes back to the start if something stands there now. With a mistake, the old city stays and the reason is on screen.
- `cars/`: a file for each car: how it drives, its size and its model. Start with the basic group at the top; every value there has a range. `spring` and `damping` there set how far and how gently the body leans and dives, and `tank` and `tank_lasts` how much gas fits in and how far it goes. Press H to see a change, even while driving.
- `handling.txt`: the car that the game starts with, the grip of sidewalks and grass, walls, how hard the wind pushes, and the gamepad. Press H to see a change; another first car needs a restart.
- `daylight.txt`: the length of a day and of the night, the colors at each time, and how bright lamps and headlights are. `night.txt`: the colors from dusk to dawn. Press H to see a change. `dotnet run -c Release -- --night` starts at 21:00 on a freeway, with the clock standing still.
- `materials.txt`: the colors of every material, such as car glass, walls and leaves, in the sun, between and in the shade. Press H to see a change everywhere, without building a model. People have their colors in `art/people.py`.
- `effects.txt`: tire marks, smoke, dust behind the wheels, exhaust, water from the tires in the rain, steam, leaves and dust in the wind, and wildfires. Press H to see a change.
- `clouds.txt`: the clouds: models, sizes, how many, how high, colors, and the wind, with the share of it that reaches the ground and how trees and grass bend and power lines swing in it. The rain and the hail too: drops and grains, the haze, and how long the air stays clear after it. Press H to see a change. Its `weather` lines are what a quest can ask for, and what the weather that changes by itself goes through: `WeatherPlan.cs` works out each day of a month from a seed, and `citycli weather` prints that calendar. The game is driven by it: the sky follows the plan of its day and hour, from the `seed` of `clouds.txt`, and never jumps. A quest holds it while it plays, and a slider of K or V holds it until Reset on K. The saved game keeps `weatherseed` and `day` for each mode, as its money; every start of the game is the next day, and so is midnight. Who plays together has the host's weather.
- `lightning.txt`: how often lightning strikes when it is cloudy, how near, how bright and for how long. Press H to see a change.
- `traffic.txt`: how many cars drive around you (`cars`, 0 for none), how few on lonely roads (`road_each`), how fast, how far away they come and go, and how long they park. Press H to see a change.
- `people.txt`: how many people are on the sidewalks around you (`people`, 0 for none), how many of them stand and talk, and how early they leap out of the way.
- `shops.txt`: what a delivery of a minute pays, the price of gas, of a repair for each car, and of each mod. Press H to see a change.
- `paint.txt`: the money that the game starts with, from how much damage on a car is not painted, the looks of the paint shop with their prices, and which cars can be painted. A look belongs to the car it was bought for. Press H to see a change: the money and the looks you have stay. They last until the game is closed.
- `states.txt`: moments of the game with a name, such as the offer of a job. `citycli state <name>` takes a picture of one, and `--state <name>` begins the game in it, with a story and a purse of its own.
- `talks/`: what people say, the choices, the quests, and the spots where they start. `talks/sample.txt` begins with how to write them, and is only a sample: delete it when there is something better. Press H to see a change: quests stay as they are, and a talk that runs begins again. `citycli talk` finds mistakes, and `citycli talk <name>` shows every line. Quests are not saved when the game closes.
- `quests/`: the story, one table (`.csv`) for each quest: who says what, where to drive, weather, fades and camera. `quests/README.md` says how to write one. They start from the window of Esc, only when you play alone.

- `buildings/`: building types and landmarks of our own, two files each. See below. H loads them too, but only `citycli` builds their models: after a change to one, run `citycli show <type>` first.

## Making scenes

`citycli` checks the plan, draws it from above, takes screenshots of places named as in the plan, shows a building by itself, lists what an edit changed, and starts new building types and landmarks:

    dotnet run --project CityCli -c Release -- --help

`.claude/skills/citycli/SKILL.md` tells an agent how to work with it.

## Projects

- `CityGen`: turns the plan into a layout: every building, sign, tree and pole of each town (`CityBuilder`), then the freeways and the land between (`RegionBuilder`). No graphics.
- `CarPhysics`: driver input and time in, car state out. Two axles with a shared grip budget each, on four springs. A hit swings the body on them, by how much of the speed it takes. No graphics; the game tells it what is solid and how high the ground is through `IWorld`.
- `Daylight`: the path of the sun and the colors of the day. No graphics.
- `Damage`: how a car bends, from the list of hits it took: dents, scratches, cracks, loose and lost parts, and repairs. The same list always gives the same car. No graphics; `Car.Struck` reports the hits, `BentCar.cs` makes the model, `CityDamage.cs` swaps it in. The other cars bend on a coarser grid (`HitCars.cs`), and what falls off lies on the road (`LostParts.cs`). One of the traffic that took too much is a wreck: it stays there, loses wheels and burns on its hood, or only smokes if it has none, from `wrecked_at` in `traffic.txt` on. `--damage DIR [car]` saves pictures of damaged cars.
- `Effects/Wildfire.cs`: which trees burn after a wreck has burnt close to one, and when. It follows from the start of the fire and the trees around it. `Burnable.cs` leaves out trees near buildings, parked cars and roads, `BurntTrees.cs` marks the copies of burnt trees for the shader, `CityWildfire.cs` joins it to the game, and `Online/Blaze.cs` is what the host tells.
- `Online`: playing together over UDP, or over the internet through a WebRTC channel (`Rtc`): finding games at home (`Search.cs`), who needs a code (`Home.cs`), messages, joining, what arrives in order, and how the cars of the others move smoothly although packets come late or not at all. No graphics, no packages. Each computer drives its own car and says where it is; the host passes everything on. `CityOnline.cs`, `CityOthers.cs` and `SharedTraffic.cs` are the game's side, and `Traffic/Shared.cs` is the traffic of several players. `Dents.cs` keeps the hits on its cars for whoever comes later or comes back. A look from the paint shop is told by its name (`Kind.Paint`), when somebody chooses one or changes the car, and what lies on a car in the same way (`Kind.Load`), and the host keeps both for those who come later. The host takes from a guest only what a car can have done: see `Host.Gets` and `SharedTraffic.Gives`. `python Tests/together.py FOLDER MINUTES [--storm]` starts three real copies on this computer that drive by themselves, and compares what they see (`CityTogether.cs`). With `--copies` and `--host` they run on several computers. `python Tests/dropout.py FOLDER` does it with two hidden copies, one of which stands still for a moment, or whose line is dead (Windows).
- `Effects`: marks, smoke and exhaust, made only from what each tire and the engine report, and the steam of buildings, made only from the time and the wind. No graphics.
- `Traffic`: the roads as lanes and crossings, made from the layout one region at a time, and the cars that drive on them from one parking space to another. No graphics. The same seed and the same drive give the same traffic, so a recording holds only the seed.
- `Stories`: reads `talks/` and `quests/` and runs talks and quests. No graphics. A new action of a quest is a class and a word, in `QuestActions.cs`, or in `SceneActions.cs` when it needs the game. Other code calls `Story.Start` to begin a talk, `Story.Ask` for a question with 2 to 4 answers, and `Story.State` for how a quest stands. `StoryView.cs` shows it, and `StoryLook.cs` holds everything about its look, with the parts in `Panels.cs` that the screen with the cars has too.
- `Font`: the Japanese font of the talks, Noto Sans JP Bold. It has its own license, the SIL Open Font License (`Font/LICENSE.txt`). The first build downloads it. The browser version gets only the letters that `talks/` uses, picked anew at each build.
- `CityCli`: the command-line tool. It uses the plan, map and screenshot code of the app.
- `Tests` and `CityCli/Tests`: run `dotnet test` in either folder, or `dotnet test Tests --filter TrafficTests` for one area. `python3 Tests/full.py` builds and runs both complete sets at once and lists what failed. `GAMES=1` adds the test that starts whole games (`MemoryTests`), as `full.py` does. `SWEEP=1 dotnet test Tests` tries many more drives, for changes to the physics. Both build as Release, with `bin/Release` beside the game's own Debug build. The second needs Blender.
- The app: draws the layout and the car. The dashboard is made with Gum (`Dashboard.cs`, and `KeyHints.cs` for the column of keys), and the land in its round map comes from `MiniMap.cs`. Both maps draw `CityMap.Shapes`: what a new kind of place adds there shows on both.
- Loading: `CityGame.LoadCity` runs in steps while `Loading.cs` shows a ring that fills up. A new part is a step there, or work on another thread that a step waits for. `LoadingCity.cs` says how it counts. In a browser the page draws the first half of the ring while it downloads.

`dotnet run -c Release -- --map` writes `out/layout.txt`, `out/map.png` (everything) and `out/map_<town>.png`, the layout as text and seen from above, and quits. A game doesn't, so that it starts faster. Never edit them; change the plan.

## Recorded sessions

The game records every step of the car while you play, in `out/sessions/`. After a bug, say that you just reproduced it: `citycli session` finds the moment and drives it again exactly. The traffic is in it too. Recordings older than ten minutes are deleted when the game starts, except the last one.

When the game crashes, the whole error goes into `out/crashes/`, with the version and the name of the recording, and that recording is never deleted. Before the game closes, a window of the system (`CrashBox.cs`, SDL's message box, so that it also comes when the graphics failed) names both files with their full paths and the version, with buttons that open `out` and copy the paths. In the Windows download `out` is in the unpacked folder, beside `CityCelTest.exe`. A run without a window (`--hidden`, `--shots` and the like) writes the same text to the console only. `-- --crash` stops the game on purpose at its first picture of the city, to see all that; `python3 Tests/crash.py` does it hidden and checks the files and the text.

## New pieces

The app stops with a message when the layout uses a piece that has no model yet. Any `citycli shot` builds the missing ones with Blender, also while the app runs: press H after it. By hand, after a run of the app:

    Blender -b -P art/realtime.py -- --export Content/Models/City --pieces out/pieces.txt --buildings buildings

A piece that already has a model is skipped, so delete its `.mesh` after changing how it looks. The types in `buildings/` are built again by themselves when the contents of their files change; `Content/Models/City/made-from.txt` says what each was made from, so commit it with the models. `far_` pieces are simpler models for the distance, of trees and of the `buildings/` types that say `far`.

## Another car

1. Copy the file in `cars/` that is closest to it, and change its sizes and how it drives. G shows it after a restart, with a picture that the game draws from its model (`CarPictures.cs`) and bars that come from its values.
2. For a new look, add a function for the body to `art/cars.py`, as `van`, and its wheel to `WHEELS`. The function's name is the end of the pieces' names: `carbody_van`, `wheel_van`. Put `carbody_<name>` and `wheel_<name>` in a text file, a line each, and build them with the command above and that file behind `--pieces`.
   Make its parts with the helpers in `art/kit.py`: `window` for glass in a hole, `groove` for the seam of a door, `solid` for lamps, plates and handles, each in its own material of `materials.txt`. Damage and the lights at night find `taillamp`, `headlamp`, `amber`, `plate`, `glass` and `glassdark` by these names. Paint no lines: `Content/Cel.fx` draws them, `CarContour` wide around the car and `CarInside` on it.
   Let the function end with `return kit.coat(paint)`: it makes the body and the roof two areas for the paint shop.
3. Set `body`, `wheel` and the sizes in the car's file to what the model has.
4. Say in `CARS` of `art/loads.py` where a package lies on its roof and where the ropes end, and build `load_<name>_small`, `_medium` and `_large` the same way. A step of a quest puts one there with `carries`.
5. Say in `CARS` of `art/bars.py` where its nose is, and build `bar_<name>`: the ram bar. Look at it with `--damage <folder> <name> bar`.
6. Add its name to `Names` in `Tests/FourCarsTests.cs`: every car there drives into walls and over curbs, ramps and decks at top speed. Add its lamps and panes to `CityCli/Tests/CarLookTests.cs`.

## Speed

A frame has 8.3 ms, for 120 frames per second at 1280 x 720 on an M5 Pro. The budget is 700 draws and 10 million triangles (`FrameTimer.cs`). Where the time goes, where to look next: `PERFORMANCE.md`. What has been tried: `PERFORMANCE-TRIED.md`, which is searched, not read. How to add things so that they stay cheap:

- All copies of a model are one instanced draw for each level of detail and each shadow cascade (`Batch` in `CelRenderer.cs`). So a new kind of thing costs draws, and more copies of an old one cost triangles.
- `Cull` picks the copies in view, square by square: 800 m, then 100 m. What stands completely behind large walls is left out (`Occlusion.cs`). A building hides things only with flat walls of 6 square meters or more in its model.
- A thing is in a shadow cascade only if its shadow can reach the picture there (`Casts`).
- Solids are drawn without blending, and the reflections on glass after them. Blending on solids makes the GPU color what is hidden, too.
- Building types that are seen from far away need `far` in their `.txt`, for the simpler model from 250 m on, or from farther in a picture drawn more than 720 pixels high (`CelRenderer.Farther`).

## A large world

The world is a list of regions (`WorldSource.cs`), and each is built when somebody first asks for it. `Surroundings.cs` keeps what is around the car: every town within 1800 m is complete, and up to 4000 m there are the copies of shared models. Another thread prepares it, and the main thread shows the result between two frames.

- The physics and the traffic never run without the ground: when it isn't there within 1100 m, the game waits. So a recorded drive is the same on a slow computer.
- A town stays while something in it still moves.
- A parked car, a vending machine, or a bench or planter before a house (`Catalog.Loose`) is part of its area until something hits it or a storm takes it. Then `Movables` has it (`IWorld.Standing`, `PushedCars.cs`), until R or H. `VendingMachines.cs` has the dents and cans of the machines; `cans_amount` in `effects.txt` says how many cans.
- The roads of the traffic are made one region at a time too (`RoadMap.cs`).

A building more than 3400 m away, or too small to be seen as its model, is a box in its average colors, with one draw for each town (`FarTowns.cs`). `fartowns` in `daylight.txt` says how far they turn to one color.

## Checks

- `-- --plan Tests/bent_town.txt` plays another plan in place of `city.txt`, as `--plan` of citycli reads it. The car begins in the middle of its first town, and H reads the file again.
- `-- --shots DIR` saves labeled frames of every area (`--only name,name` for some, `--hour 17:50` for another time, `--size 960x720` for another window).
- `-- --sharpness-bench` measures the steps of Sharpness in Sakura, Tenjin and at Yatsuda north in blocks of 100 frames, each with the time of day: leave out those in which another program used the graphics card. `--rounds` says how often. `--sharpness 0.5` goes with `--shots`. `--msaa 2` draws any run with so many samples of MSAA in place of the game's (2 at 2x, 4 below), and `--no-msaa` with none, for pictures; with `--turns` each is measured against four.
- `-- --bench` measures frame times in the first town, downtown, on a freeway, in the countryside and in Tenjin, and at Yatsuda north at 14:00 and 17:42. It says so and ends with exit code 1 when a frame draws more than the budget (see Speed).
- `-- --costs` counts draws, triangles, allocated bytes and how often a pixel gets colored in a frame at the places of `budget.txt`, and ends with exit code 1 when one is over its number there. No frame times, so it can run beside anything. With `--list` it also says what each pass draws, by kind of model: draws, triangles and copies (`--list 300` for every kind; the list itself allocates, so the bytes are over their budget then). With `--reverse` the car backs up, so that the mirror is counted too. With `--gl` it names the calls into OpenGL of a frame, which the budget limits for each draw. `CostTests` runs it: a change that costs more has to raise the number in the same commit.
- `-- --turns --sharpness 0.5 --places "Sakura,Yatsuda north"` compares two ways of doing something, in blocks of 12 frames at each place (`Turns.Way` says which is on; `--rounds 24`, `--wait` for the card). `--way 1` with `--shots` draws the other way for pictures. With `--own-draws` the two ways are `OwnDraws` and MonoGame's draws. Alone, `--own-draws` switches `OwnDraws` on for any run and `--monogame-draws` off; it is on in a browser and in the OpenGL game on Windows. `--weather "<the weather line of a mark>"` gives any run that weather.
- `-- --cross 120,3000,60` moves the car to the east at 120 km/h from x 3000, for 60 seconds and through everything, then jumps on the map, and says how long the frames took. `--cross 60,0,30,3450,2100` jumps there first and drives on from where the jump put the car, so with no more ground than a jump waits for; with `--alone` one thread does everything, as in a browser. With `--large` the world is twenty copies of the region, each built on its own.
- `-- --drive <recording>` measures them at every 240th step (`--every <n>`) of a recorded drive, and with `--shots <folder>` also saves the pictures. Run two versions in turns to compare them: other programs change the times.
- `-- --pair` is the first test, one car and one building. Its models: `realtime.py -- --export Content/Models`.
