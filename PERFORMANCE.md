# Speed: where the time goes, what was tried, where to look next

For anyone who is about to make something faster, or to add something that costs time. How to add things so that they stay cheap is in "Speed" in `README.md`. *(estimate)* marks a number that follows from other measurements but was never measured itself.

**Making the game faster never ends.** The browser, slower computers, more effects, gameplay and physics will use up whatever is gained. So the largest gain comes first: propose it, build it, measure it, then take the next one. Aim well past what is enough today, and measure the browser and a computer with built-in graphics too, because they run out first. What is gained is kept by a limit in a test, and something new fits into its share of a frame or makes room for itself.

**Whoever makes something faster, or tries and drops it, adds a row to "What has been tried" (`PERFORMANCE-TRIED.md`) in the same change.** An idea that comes up with the user goes into this file right away, also when nobody builds it yet.

## Where the time goes now

Measured 2026-12-30 on an M5 Pro, 1280 x 720, at 14:00 where no other hour is given. The car stood still with the driving camera, and the traffic ran. All numbers are ms.

The first three columns are from `d454281`, after the culling work. The split of the card's time is older, from `6c13007`, before the clouds.

"As played" is how the game runs: the main thread and the graphics card work at the same time. "One after the other" waits for the card in every frame: main thread and card add up to it.

| Place | As played | One after the other | Main thread | Pixels | Vertices of the scene | Shadow maps | Rest: clear, sky, shrink, interface, present | Limited by |
|---|---|---|---|---|---|---|---|---|
| Sakura, street | 3.9 | 5.7 | 2.6 | 0.7 | 0.5 | 1.0 to 1.4 | 1.2 | main thread |
| Tenjin, avenue | 4.6 | 7.9 | 2.9 | 1.2 | 1.7 | 0.6 to 0.9 | 1.6 | main thread and card about even |
| Freeway | 2.1 | 3.4 | 1.2 | 1.1 | 0.2 | 0.1 to 0.25 | 1.0 | main thread |
| Yatsuda north | 4.2 | 8.0 | 2.1 | 1.9 | 3.2 | 0.3 to 0.9 | 1.2 | vertices |
| Yatsuda north, 17:42 | 5.7 | 11.1 | 3.0 | | | | | the card, 12.0 million triangles |

The main thread, by stopwatch. The two culling columns are from `d454281`, the others from `6c13007`:

| Place | Physics, traffic, people | Culling | Before culling | Sending draws | Dashboard, map, HUD |
|---|---|---|---|---|---|
| Sakura | 0.08 | 0.35 | 0.02 | 1.3 | 0.36 |
| Tenjin | 0.09 | 0.85 | 0.05 | 1.4 | 0.39 |
| Freeway | 0.11 | 0.15 | 0.02 | 0.7 | 0.46 |
| Yatsuda north | 0.12 | 0.4 | 0.03 | 1.2 | 0.45 |
| Yatsuda north, 17:42 | | 0.6 | 0.05 | | |

What switching a part off saved, at `6c13007`. Anything under 0.4 is within the noise:

| Part | Sakura | Tenjin | Freeway | Yatsuda north |
|---|---|---|---|---|
| Land, without its shadow | 0.4 | 0.55 | 0.45 | 0.9 |
| Trees | 0 | 0.7 | 0 | 1.1 |
| Buildings, cars, things | 0.5 | 0.6 | 0 | 0.6 |
| Outlines | 0.65 | 0.2 to 0.3 | 0.1 | 0.3 to 0.4 |
| Near land in the shadow maps | 0.2 | 0 | 0.3 | 0.25 |
| The farthest shadow map, 130 to 420 m | 0.3 | 0.1 | 0.2 | 0.4 |
| Shadow filter for each pixel | 0.2 | 0.1 | 0.15 | 0.2 |
| Hill shade for each pixel | 0.15 | 0 | 0.05 | 0.1 |
| Glass, sky, round map | under 0.15 each | | | |

A full-screen window on that Mac is 1512 x 982, because the window is not high-DPI. Yatsuda north there: 4.8 as played, 9.1 one after the other, 2.5 of it pixels.

### On a laptop with Intel Arc

Measured 2026-12-31 at `427e515` on a Core Ultra 9 185H with its Intel Arc, 1280 x 720, 14:00, hidden window without vsync, at most two frames waiting. Mean / worst 1 % in ms, in blocks of 100 frames in which no other program drew. Other programs used the processor, so one block is good to about 2 ms. 60 frames per second are 16.7 ms.

| Sharpness, samples of MSAA | Sakura, street | Tenjin, avenue | Blocks |
|---|---|---|---|
| 2x, 4 samples | 15.6 / 38 and 16.2 / 45 | 15.0 / 34 and 16.5 / 37 | two each |
| 2x, 2 samples (in the game since 2026-12-31) | 11.9 / 31 and 14.5 / 66 | 13.5 / 28 and 14.1 / 28 | two each |
| 1x, 4 samples | 9.2 / 22 | 10.0 / 18 | one each |
| 1x, without MSAA | 7.6 / 15 | 9.9 / 16 | one each |
| 0.5x, 4 samples | 8.1 / 24 | 8.6 / 16 | one each |

- 1.5x and 0.75x were measured only before `427e515`: 1.5x in Sakura 14.3 / 74, one block. Yatsuda north is not measured on this computer.
- Below 1x hardly anything is won: 1.1 to 1.4 ms from 1x to 0.5x. The main thread is the limit there: it draws for 6 to 8 ms, against 1.3 to 1.4 on the M5 Pro. Culling and physics, which don't use the driver, were 3 to 4 times as slow as on the M5 Pro too, so it is the processor.
- What to cut first at 2x: two samples in place of four. Shadow maps of 1024 in place of 2048 save nothing that can be seen: Sakura one frame after the other 22.3 in place of 22.7, one block each. Fewer far trees are not measured.

### Limits

A frame has 8.3 ms, which is 120 frames per second. Each side has its own limit, so that a new effect can be checked against one number:

| | Main thread | Graphics card, 1280 x 720 | Graphics card, full screen |
|---|---|---|---|
| Worst place today | 3.0 (Yatsuda north, 17:42) | 8.1 (Yatsuda north, 17:42) | 6.4 at 14:00 (Yatsuda north); 17:42 not measured |
| Limit for what exists now | 3.5 | 4.5 | 5.5 |
| Left for weather, haze with light and the like | 1.5 | 3.0 | 2.0 |

`--bench` also stops at 700 draws and 10 million triangles in a frame (`FrameTimer.cs`). Both still fit as caps. 100 draws cost about 0.2 ms of the main thread, and a million triangles about 0.4 ms of the card. Sakura stands at 650 draws. Yatsuda north has 7.7 million triangles at 14:00 and 12.0 million at 17:42, over the cap, when the low sun puts more into the shadow maps. The bench runs at one hour and does not see that.

## What has been tried

The table of everything that was tried, with what it saved and whether it was kept, and the table for starting the game, are in `PERFORMANCE-TRIED.md` (about 114 KB). Search it (`grep -n "<word>" PERFORMANCE-TRIED.md | cut -c1-300`), never read it whole. New rows go there.

## Where to look next

In this order. Each saving is for the place named.

| # | Change | Saving | Look | Work |
|---|---|---|---|---|
| 1 | Picture at 1.5x instead of 2x | 0.35 to 0.45 ms, 0.8 ms full screen, measured | stills look the same; check thin far lines in motion first | small |

Near land in the shadow maps without the cuts for colors was on this list: 0.2 to 0.5 million triangles fewer. That is under 0.05 ms, see the shadow maps above.

Not broken down yet: the "rest" of 1.0 to 1.6 ms, and the mirror in reverse.

### Possible wins later, not started (user, 2026-12-31: "No spike, record this as possible wins later")

Both are guesses about size; nothing was built or measured.

- **Vulkan or DirectX 12 on the desktop.** The game runs on OpenGL (`MonoGame.Framework.DesktopGL`). Its desktop cost is the main thread's time per draw in the GL driver (about 16 GL calls a draw), which is what these APIs cut. MonoGame has them only as previews, and `Cel.fx` and Gum's drawing must work there. A newer shader model by itself gains nothing. Measure on the Lenovo, which runs at about 30 frames a second.
- **A fork of MonoGame's web build for WebGPU.** WGSL has compute shaders, storage buffers and uniforms bound in groups, so state isn't set call by call as in WebGL. Every shader needs a WGSL path (ShadowDusk writes GLSL today), and fewer browsers have WebGPU.

## Taking turns

Built for the two far shadow maps (the table is `FarMaps.Turn`) and, in its own way, for the shade of clouds.

Some work need not run in every frame. It is split into groups, and each frame does one of them: A, B, C, A, B, C. What counts is the slowest frame. If all the seldom work ran in the same frame, the stutter would only move there. So the groups should cost about the same.

Nothing about the groups is fixed. One table in the code says which work is in which group. Work moves to another group when costs change, and more groups may come. A piece of work states how late it may be, and its group follows from that and from its cost.

| Work | Turns? | How late it may be | Why |
|---|---|---|---|
| The two far shadow maps, 42 to 420 m | built | 1 frame, 17 ms | only shadows of moving things beyond 42 m are late. So such things don't shade themselves or each other there (`Batch.Moves`): a car that drove away from the sun was dark in every second frame. What stands still looks the same. Both are drawn at once after a jump, a fast turn, a step of the sun, or when the city around changes |
| Dashboard and round map | no | 0 | working it out takes under 0.04 ms, and drawing it is needed in every frame |
| Sun on the car, for the streaks of light | yes, but it is cheap since `8dfe39d` | 3 frames, 50 ms | the streaks fade in and out anyway |
| The shade of clouds, where mountains lift them | built, but by distance and not in a group: again when a climb could have moved it by half a meter | 0.5 m of drift under a high sun, 42 ms at 12 m/s, less under a low one | drifting itself only shifts where the shade is read. A cloud climbs up to about 1 m for each on its way, and a low sun throws its shade farther |
| Light in haze, when it exists | yes | 2 frames, 33 ms | it is soft and changes slowly |
| Weather particles far away, when they exist | yes | 2 frames, 33 ms | single drops are not seen there |
| Traffic far away | only if recorded drives stay the same | to be found out | a recording holds only the seed, so the traffic must step the same way on every computer |
| Physics of the car | no | 0 | it is what the player feels, and recordings replay it step by step |
| The view cull | no | 0 | things would be missing at the edge of the picture while the camera turns |
| Tests against walls | only with a margin | 1 frame, with walls counted as smaller | things would pop in at corners |

Rules:

- After a jump of the camera, another car, a region that loads or a jump of the clock, every group runs in that frame.
- A result keeps the camera it was made for. A far shadow map is read with the matrix it was drawn with, not with this frame's.
- Measure the slowest frames, not only the median.
- The frame rate changes how late a turn is: at 30 frames per second, 3 frames are 100 ms. So a limit is given in ms as well, and work runs earlier when frames are slow.

### Larger steps, if that is not enough

Not started, and all savings are estimates.

- **Bake the far world.** Everything beyond about 500 m becomes a few merged, simplified meshes for each square: trees, land and buildings together. That cuts vertices, draws and culling at once: 1.5 to 2.5 ms of the card at Yatsuda north, about 1 ms of the main thread in Tenjin, and probably the most for the browser. It is a large change to how the far world is built, and far things lose their separate colors unless those are baked in.
- **Another graphics backend than OpenGL.** On a Mac, OpenGL is translated to Metal. Sending draws and the "rest" that is not broken down take 2 to 3 ms of every frame. Whether MonoGame has a usable backend for macOS is not checked.

## Rules for new effects

- The scene is drawn at twice the width and height. An effect that runs for each pixel inside that picture costs four times as much as after the shrink, and sixteen times as much as at half size. So run it at window size or half size, after the shrink.
- An effect that needs the distance of a pixel reads it from a texture. MonoGame on OpenGL cannot read the depth of a render target, so the solid pass should write distance into a second color target. That costs no extra vertices; a second pass over the scene would cost up to 3 ms.
- Add the result in the draw that shrinks the picture. That draw is already paid for.
- Light in haze: use the shadow maps and the hill map that exist. Don't draw new ones.
- Don't write a texture from the main thread in a frame, and don't read one back: the frame waits for the card. Draw into it instead.

## How to measure

- Use a computer that does nothing else. Other programs made runs up to 50 % slower, and the game itself must not be open.
- Culling (`Culling.cs`) needs no graphics. `CullingTests` compares what it finds, copy by copy, with the plain way in `OldCulling.cs`. Run it after every change there, and change both when something new is culled in another way.
- Compare in turns: the same spot, each way for ten frames, 24 times round, and take the median of the differences. Even so, a difference under about 0.4 ms is noise.
- Runs use a hidden window that does not wait for the display. Measure both ways: with a wait for the card after each frame, to see what the parts cost, and without, to see the frame as played.
- `-- --bench`, `--cross` and `--drive` are in "Checks" in `README.md`.
- The switches and timers behind the tables above are on the branch `speed-measure`, which is never merged. There: `SPEED_VARIANTS="base|noshadow|nolines" SPEED_OUT=times.csv dotnet run -c Release -- --speed`, with `--size 1512x982` for another window and `SPEED_PLACES=Tenjin` for one place. `Prof.cs` lists the switches.
- The derby (`CityEvent.cs`) costs nothing while no round runs but one distance to its circle a frame. In a round: the host says the round in 15 bytes when it changed, 5 times a second at most, and once a second otherwise; bars and wrecks are set only when the round's value changes, since setting a bar in every frame made Gum lay it out anew; the wall is one model of 9 boxes in one batch, and one more wall in `World.Solid`. Not measured in frame times.
- A crash in the derby counts once (`Round.Once`): the host keeps 12 pairs of numbers for it and counts them down in each step of a round, nothing is drawn or sent for it. Not measured, since no frame does more than that. `DerbyEventTests` went from 37 s to about 65 s for a second round in the game (shops, the map's jump, the ends of the wall, a car that is out), which only a running game can show.
- The loose things of the bowl stand off the derby's places (`Things.InPlayground`, `Playground.DerbyClear`): the same 411 things, worked out once when the game loads, so no frame changes. Not measured.
- The sheet of a quest (`citycli talk <quest>`) drives without putting the drawn things in place at every step of the physics (`CityGame.Drive(..., seen: false)`): the frames before each picture do that. Driving the 428 s of road of birthday and aunt went from 42 s to 25 s, and the whole run in a new game from 109 s to 86 s (game 26 s, rows 17 s, pictures 6 s). `--times` prints these. The frames of the game itself don't change.

Not covered yet: the browser version and weaker computers, a visible window that waits for the display, frames while driving and the slowest of them, night, the mirror, and a high-DPI window.
