# Speed: where the time goes, what was tried, where to look next

For anyone who is about to make something faster, or to add something that costs time. How to add things so that they stay cheap is in "Speed" in `README.md`. *(estimate)* marks a number that follows from other measurements but was never measured itself.

**Whoever makes something faster, or tries and drops it, adds a row to "What has been tried" in the same change.**

## Where the time goes now

Measured 2026-12-30 at commit `6c13007`, on an M5 Pro, 1280 x 720, 14:00. The car stood still with the driving camera, and the traffic ran. All numbers are ms.

"As played" is how the game runs: the main thread and the graphics card work at the same time. "One after the other" waits for the card in every frame, so the columns to its right add up to it.

| Place | As played | One after the other | Main thread | Pixels | Vertices of the scene | Shadow maps | Rest: clear, sky, shrink, interface, present | Limited by |
|---|---|---|---|---|---|---|---|---|
| Sakura, street | 3.3 | 5.0 | 2.4 | 0.7 | 0.5 | 1.0 to 1.4 | 1.2 | main thread |
| Tenjin, avenue | 4.7 | 7.7 | 3.7 | 1.2 | 1.7 | 0.6 to 0.9 | 1.6 | main thread and card about even |
| Freeway | 2.5 | 3.5 | 1.5 | 1.1 | 0.2 | 0.1 to 0.25 | 1.0 | main thread |
| Yatsuda north | 5.0 | 8.5 | 3.1 | 1.9 | 3.2 | 0.3 to 0.9 | 1.2 | vertices |

The main thread, by stopwatch:

| Place | Physics, traffic, people | Culling | Before culling | Sending draws | Dashboard, map, HUD |
|---|---|---|---|---|---|
| Sakura | 0.08 | 0.5 | 0.03 | 1.3 | 0.36 |
| Tenjin | 0.09 | 1.4 | 0.34 | 1.4 | 0.39 |
| Freeway | 0.11 | 0.45 | 0.13 | 0.7 | 0.46 |
| Yatsuda north | 0.12 | 0.85 | 0.43 | 1.2 | 0.45 |

What switching a part off saved. Anything under 0.4 is within the noise:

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

### Limits

A frame has 8.3 ms, which is 120 frames per second. Each side has its own limit, so that a new effect can be checked against one number:

| | Main thread | Graphics card, 1280 x 720 | Graphics card, full screen |
|---|---|---|---|
| Worst place today | 3.7 (Tenjin) | 5.4 (Yatsuda north) | 6.4 (Yatsuda north) |
| Limit for what exists now | 3.5 | 4.5 | 5.5 |
| Left for weather, haze with light and the like | 1.5 | 3.0 | 2.0 |

`--bench` also stops at 700 draws and 10 million triangles in a frame (`FrameTimer.cs`). Both still fit as caps. 100 draws cost about 0.2 ms of the main thread, and a million triangles about 0.4 ms of the card. Sakura stands at 650 draws. Yatsuda north has 7.6 million triangles at 14:00 and was counted at 10.9 to 11.4 million at 17:20, when the low sun puts more into the shadow maps. The bench runs at one hour and does not see that.

## What has been tried

"Not recorded" means that nobody wrote a number down.

| What | Saved | Kept? |
|---|---|---|
| Instanced draws, solids without blending, and shadow maps that hold only what can throw a shadow into the picture: see "Speed" in `README.md` | not recorded | kept |
| Copies behind large walls are not drawn (`Occlusion.cs`, `71921f8`) | not recorded | kept. Far away a copy has so few triangles that testing it takes longer than drawing it, so groups beyond 500 m are not tested |
| The countryside's ground is one model, and far outlines that have faded are not sent (`3bc3a9d`) | not recorded | kept |
| Culling passes over far parts of the world in squares of 800 m, then 100 m (`a3d7cca`) | not recorded | kept |
| Simpler models from 250 m on for buildings (`far` in their `.txt`) and trees (`07721e6`) | not recorded | kept |
| Trees: no hidden faces, hidden woods passed over by group, no shadows of trees that stand in mountain shade (`ea24793`); the shade check skips most of a tree's triangles (`4607efa`) | not recorded | kept |
| Far woods are a fixed list on the card with two draws for a square (`LandWoods.cs`), and the farthest trees have a third of the triangles (`dfa7df9`) | not recorded | kept |
| A model's walls are found while loading, not in the frame where it first shows (`43fff8e`) | not recorded | kept |
| The physics and the traffic are compiled while the city loads (`36fb8b5`), and traffic, people, talks and ground lookups make no garbage | no slow frame at the first bump; ms not recorded | kept |
| The world around the car loads on another thread (`61a3349`) | not recorded | kept |
| Browser: NativeAOT build (`9f86963`) | starts three times as fast | kept |
| Browser: plain loops in place of LINQ and generic calls over structs where the land is made (`b41bb81`) | loading 27 s became 15 s | kept |
| Browser: the countryside looks its ditch and ford up once instead of for every point (`54f5838`) | 20 s of the start | kept |
| At night: how far the headlights reach, written into a texture from the main thread in every frame | it waited 2 ms for the card | dropped: it is drawn into the texture instead (`Night.cs`) |
| Shadow maps of 1024 instead of 2048 | nothing, measured 2026-12-30 | dropped. Their cost is vertices and draws, not texels |
| No MSAA | nothing in three places, 0.5 ms at Yatsuda north | dropped: edges get worse for no gain |
| The farthest shadow map switched off | 0.1 to 0.4 ms | dropped: far shadows are gone |
| Picture at 1x instead of 2x | 0.6 to 0.7 ms, 1.5 ms full screen | not done: thin far lines get rougher in stills, and motion was not checked |
| No shadow filter, or no hill shade, for each pixel | 0.1 to 0.2 ms each | not worth it |
| Faraway towns as boxes beyond 4 km (branch `far-towns`) | cost not measured | a prototype, not on `main` |

## Where to look next

In this order. Each saving is for the place named.

| # | Change | Saving | Look | Work |
|---|---|---|---|---|
| 1 | Cheaper culling in towns: the 0.35 to 0.45 ms before culling in Tenjin and Yatsuda north, then the tests against walls, 0.6 ms in Tenjin. In work on the branch `faster-culling` | 0.4 to 0.8 ms of the main thread in Tenjin *(estimate)* | none | small to medium |
| 2 | Fewer triangles for far trees and far land at Yatsuda north | 1 to 1.5 ms there *(estimate: trees 1.1 and land 0.9 measured by switching them off)* | far woods and slopes change a little | large. Much was cut here already, see above |
| 3 | Redraw the two far shadow maps, 42 to 420 m, in turns: one in each frame | 0.3 to 0.5 ms in towns *(estimate)* | shadows of moving cars beyond 42 m change in every other frame | medium |
| 4 | Picture at 1.5x instead of 2x | 0.35 to 0.45 ms, 0.8 ms full screen, measured | stills look the same; check thin far lines in motion first | small |
| 5 | The dashboard skips Gum's update and layout in frames where nothing changed | up to 0.3 ms of the main thread *(estimate)* | none | small |
| 6 | Near land in the shadow maps without the cuts for colors: 0.2 to 0.5 million triangles fewer | about 0.1 ms *(estimate)* | nearly none | small |

Not broken down yet: the "rest" of 1.0 to 1.6 ms, and the mirror in reverse.

## Rules for new effects

- The scene is drawn at twice the width and height. An effect that runs for each pixel inside that picture costs four times as much as after the shrink, and sixteen times as much as at half size. So run it at window size or half size, after the shrink.
- An effect that needs the distance of a pixel reads it from a texture. MonoGame on OpenGL cannot read the depth of a render target, so the solid pass should write distance into a second color target. That costs no extra vertices; a second pass over the scene would cost up to 3 ms.
- Add the result in the draw that shrinks the picture. That draw is already paid for.
- Light in haze: use the shadow maps and the hill map that exist. Don't draw new ones.
- Don't write a texture from the main thread in a frame, and don't read one back: the frame waits for the card. Draw into it instead.

## How to measure

- Use a computer that does nothing else. Other programs made runs up to 50 % slower, and the game itself must not be open.
- Compare in turns: the same spot, each way for ten frames, 24 times round, and take the median of the differences. Even so, a difference under about 0.4 ms is noise.
- Runs use a hidden window that does not wait for the display. Measure both ways: with a wait for the card after each frame, to see what the parts cost, and without, to see the frame as played.
- `-- --bench`, `--cross` and `--drive` are in "Checks" in `README.md`.
- The switches and timers behind the tables above are on the branch `speed-measure`, which is never merged. There: `SPEED_VARIANTS="base|noshadow|nolines" SPEED_OUT=times.csv dotnet run -c Release -- --speed`, with `--size 1512x982` for another window and `SPEED_PLACES=Tenjin` for one place. `Prof.cs` lists the switches.

Not covered yet: the browser version and weaker computers, a visible window that waits for the display, frames while driving and the slowest of them, night, the mirror, and a high-DPI window.
