# Speed: where the time goes, what was tried, where to look next

For anyone who is about to make something faster, or to add something that costs time. How to add things so that they stay cheap is in "Speed" in `README.md`. *(estimate)* marks a number that follows from other measurements but was never measured itself.

**Making the game faster never ends.** The browser, slower computers, more effects, gameplay and physics will use up whatever is gained. So the largest gain comes first: propose it, build it, measure it, then take the next one. Aim well past what is enough today, and measure the browser and a computer with built-in graphics too, because they run out first. What is gained is kept by a limit in a test, and something new fits into its share of a frame or makes room for itself.

**Whoever makes something faster, or tries and drops it, adds a row to "What has been tried" in the same change.** An idea that comes up with the user goes into this file right away, also when nobody builds it yet.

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

### Limits

A frame has 8.3 ms, which is 120 frames per second. Each side has its own limit, so that a new effect can be checked against one number:

| | Main thread | Graphics card, 1280 x 720 | Graphics card, full screen |
|---|---|---|---|
| Worst place today | 3.0 (Yatsuda north, 17:42) | 8.1 (Yatsuda north, 17:42) | 6.4 at 14:00 (Yatsuda north); 17:42 not measured |
| Limit for what exists now | 3.5 | 4.5 | 5.5 |
| Left for weather, haze with light and the like | 1.5 | 3.0 | 2.0 |

`--bench` also stops at 700 draws and 10 million triangles in a frame (`FrameTimer.cs`). Both still fit as caps. 100 draws cost about 0.2 ms of the main thread, and a million triangles about 0.4 ms of the card. Sakura stands at 650 draws. Yatsuda north has 7.7 million triangles at 14:00 and 12.0 million at 17:42, over the cap, when the low sun puts more into the shadow maps. The bench runs at one hour and does not see that.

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
| The ground of a town, 239,000 triangles, has a second level of boxes for the check for sun on the car and for the closest surface (`8dfe39d`) | 0.38 ms in Tenjin, 0.55 at Yatsuda north, 0.19 on the freeway, 0.13 in Sakura *(rough, other programs ran)* | kept |
| That check also passes over the squares of 800 m | 0.01 to 0.02 ms | kept, it is three lines |
| Tests against walls and of what they hide, four numbers at a time (`Occlusion.cs`) | 0.24 ms in Tenjin, 0.1 in Sakura *(rough)* | kept |
| The view cull and the shadow lists four numbers at a time, the rows of a wall four at a time, and the levels of detail of a batch worked out only when the lens or the window changes | 0.45 ms in Tenjin, 0.55 at Yatsuda north, 0.35 on the freeway and in Sakura, together with the ground's boxes above for the closest surface *(rough)* | kept |
| A coarse level over the picture of the walls (squares of 8 cells), for the hidden tests | nothing | dropped: most tests end after a few cells |
| The first corner of a wall next to its direction in memory, so that most walls need no second lookup | under 0.01 ms | dropped |
| Browser: culling with plain numbers (`PlainFour.cs`), as the NativeAOT compiler for browsers knows no vectors | not measured there. With .NET's vectors switched off on a Mac: 4.3 ms with `Vector128`, about 1 with plain numbers, in Tenjin *(rough)* | kept. `Vector128` in code for the browser needs a plain path |
| All of the culling work above together, with and without in turns, two rounds; another program ran in the second | main thread for drawing: Tenjin 4.1 to 2.9, Yatsuda north 3.2 to 2.1, there at 17:42 3.5 to 3.0, freeway 2.1 to 1.2, Sakura 3.2 to 2.6. As played: Yatsuda north 5.2 to 4.2, freeway 2.8 to 2.1, Sakura 4.6 to 3.9. The two rounds disagree in Tenjin (1.7 and 0.05 less) and at 17:42 (2.2 and 0.35 less) | done |
| Shadow maps leave out what stands beyond the view, down the sunbeams: its shadow falls away from the picture | triangles at 17:42: Yatsuda north 13.1 to 12.3 million, Tenjin 8.1 to 6.9. Nothing at 14:00. ms not measured yet | kept, the picture stays the same |
| The two far shadow maps, 42 to 420 m, take turns (`FarMaps.cs`), with and without in turns on a busy Mac | Tenjin 0.8 ms, there at 17:42 0.75, Yatsuda north 0.55, there at 17:42 0.7, Sakura not measurable *(rough)*. 9 to 20 % fewer triangles, 40 to 110 fewer draws | kept. On a drive with traffic at 14:00, 17:42 and 21:00 only thin rims of far shadows differ, 1 pixel wide |
| In those two maps, what moves shades only what stands still (`Batch.Moves`, one comparison more for each texel that the filter reads), so that cars don't flicker | not measurable: `--bench` twice each on a PC that other programs kept busy, medians 1 to 4 ms apart from run to run with the same code. The same draws, except for the switches between things that move and that don't | kept, it is a fix. Worth measuring on a quiet computer |
| Shadow maps use one corner for each place of a model (`CelModel.ByPlace`), where sides and colors meet in several | 0.09 to 0.16 ms in Tenjin, at Yatsuda north and in Ekimae, at 14:00 and 17:42 *(shadow draws repeated 8 times, with and without in turns, then divided by 8)* | kept. The same triangles and the same picture; 5 MB more on the card, 0.1 s of loading on all threads together. Not for the land, for its memory |
| Trees more than 250 m away throw shadows into the two closest maps with their simpler model | 0.75 million triangles at Yatsuda north, 17:42, under 0.1 on drives over the Tatsumi pass and into Tenjin. At most 0.07 ms there *(repeated in the same way)* | dropped, more draws and code for one place. Triangles in the shadow maps are cheap now: a million of them is about 0.1 ms, so fewer of them is no longer worth work |
| The dashboard skips Gum's update and layout while nothing changes | it takes 0.025 ms, and a needle that swings adds 0.01 *(stopwatch, main thread)*. Drawing it takes 0.4: 132 elements, 50 draws, no garbage | not built, nothing to gain. The estimate of 0.3 ms was for all of the dashboard, and the picture under it is new in every frame, so it has to be drawn |
| Clearing a part of a render target | | not possible: MonoGame switches the scissor off for `Clear`, and all of it is emptied. A sprite at the far depth does it, see `CelRenderer.Empty` |
| Shadows of trees that reach the ground before they come into view, found by following the beam over the land | 0.2 million triangles more at Yatsuda north, 17:42; nothing in Tenjin | dropped, too little for the code |
| The grown Sakura in place of the old square one, both with `--drive` in turns, three rounds, the least of each spot *(rough: other programs ran)* | street 9.3 ms before and 8.6 now, main thread 5.7 and 4.4; at the edge, looking in, 9.0 and 9.3. Draws 620 and 560 in the street, 719 and 699 at most. Triangles 3.4 and 4.4 million in the street, 3.7 and 9.9 at most, on Ekimae 200 m from the east end | kept, not slower. The 9.9 million are close to the cap of 10 |
| Browser: NativeAOT build (`9f86963`) | starts three times as fast | kept |
| Browser: plain loops in place of LINQ and generic calls over structs where the land is made (`b41bb81`) | loading 27 s became 15 s | kept |
| Browser: the countryside looks its ditch and ford up once instead of for every point (`54f5838`) | 20 s of the start | kept |
| Browser: a camera high up completes no more land than one at 100 m (`HigherInBrowser` in `Surroundings.cs`). The heap ends at 2 GB there | heap, in the Mono build: 500 m over Yatsuda 1.99 to 1.41 GB; 800 m over Tenjin stopped the game, now 1.1 to 1.2. The start takes 1.2, Tenjin's avenue 1.1. The NativeAOT build was not measured | kept. From above, land far away has its rough ground and simple trees sooner. On a computer nothing changes |
| At night: how far the headlights reach, written into a texture from the main thread in every frame | it waited 2 ms for the card | dropped: it is drawn into the texture instead (`Night.cs`) |
| Shadow maps of 1024 instead of 2048 | nothing, measured 2026-12-30 | dropped. Their cost is vertices and draws, not texels |
| No MSAA | nothing in three places, 0.5 ms at Yatsuda north | dropped: edges get worse for no gain |
| The farthest shadow map switched off | 0.1 to 0.4 ms | dropped: far shadows are gone |
| Picture at 1x instead of 2x | 0.6 to 0.7 ms, 1.5 ms full screen | not done: thin far lines get rougher in stills, and motion was not checked |
| No shadow filter, or no hill shade, for each pixel | 0.1 to 0.2 ms each | not worth it |
| Faraway towns as boxes (`FarTowns.cs`) | costs the main thread about 0.1 ms and the card under 0.05 *(rough, other programs ran: stopwatch around the draws, and the card against the same draws with one box each)*, 400 m above the plain before Sakura and 900 m up before Tenjin. One draw for each town in view, 1 or 2 there, and 10 triangles a building. Nothing in a Tenjin street. The whole frame, with and without in turns, only showed noise. Buildings turn into boxes in 16 small steps between 2990 and 3400 m, small ones sooner. That takes up to 40 draws more while a town is there, about 0.08 ms *(estimate)*. The boxes take 150 KB, and 0.2 to 0.4 s of the thread that loads | kept. Without the steps a tower changed 85 pixels in one frame, and at night 102, by its lit windows and its outline |
| After a jump, by a click on the map or R, all processors make the land and the town within 1100 m at the same time, as at the start of the game (`Prepare` in `Surroundings.cs`). The search for the closest road goes through the lanes of the land once in place of twice, beside the game (`MapJump.cs`) | click on the map until the car is there, from Yunohana to Tenjin 6.5 to 1.6 s, and back 4.7 to 1.4; about 300 m away 0.17 to 0.16 s, now the length of the fade. Longest frame on the way 6.5 s before and 20 to 30 ms now *(two runs, 16 threads, other programs ran)* | kept. What is left is the work of the largest square, 1.0 to 1.5 s on one thread. The land farther out still comes in the 1 to 3 s after |
| Clouds as solid models with a line around them, and their shade on everything (`Clouds.cs`) | costs, at 40 % and 100 % cloudy: 0.2 and 0.4 ms in a Tenjin street, of that 0.06 and 0.14 on the main thread; 0.14 and 0.35 on the Yunagi road, of that 0.07 and 0.2; from 1700 m above nothing that shows. 26 and 34 draws, 0.2 and 1 million triangles. Measured 2026-12-30, 1280 x 720, in turns with 0 %, where the shaders still look up the empty shade | kept |
| Mist close to a cloud and inside of it, for the free camera (`MistAt` in `Clouds.cs`) | costs the main thread 0.01 ms, and one draw over the whole picture while there is some. A cloud less than 30 m away is mixed in at the end with 4 draws, and from inside it isn't drawn. The card was not measured | kept |
| Clouds of discs that face the camera | 0 to 0.5 ms *(rough, a prototype)* | dropped: the user chose the solid ones |
| Clouds that the shader marches through, in a picture of their own | 0.5 to 1.2 ms *(rough, a prototype)* | dropped for the same reason |
| Clouds climb over every mountain at their full size (`CloudLift.cs`) | costs the main thread about 0.05 ms, and 0.1 more in a frame that draws the shade again *(stopwatch around both, other programs ran)*. 4 draws then | kept |
| The mirror sees as far as the main view, 20 km in place of 8 on land, or clouds fade out in it too early | costs, in reverse only, mirror alone, at 14:00 and 17:42: on the practice ground 52 to 54 and 72 to 75 draws, 1.10 to 1.45 and 1.18 to 1.47 million triangles; at Yatsuda north 92 and 115 to 116 draws, 1.09 to 1.21 and 3.83 to 3.96 million; there with the mirror to the north 149 to 152 and 185 to 190 draws, 3.25 to 3.66 and 5.77 to 6.17 million. With the main view at most 607 draws, but 14.7 million triangles at Yatsuda north, 17:42, over the cap, as before the change (14.6). Counted 2026-12-30 at 1512 x 949, ms not measured | kept |
| Fewer trees behind the houses of a grown town (`trees=.75` on Sakura's `center` line), at the east end of Ekimae | 10.12 to 9.68 million triangles, together with 7 sign words in place of 9 | Yes |
| Trees more than 1000 m away take the models of the woods farther out (`LandWoods.cs`): 60 triangles in place of 135 for a piece of leaf trees, 15 for 55 of cedars. They change softly, as at 250 and 500 m | 0.6 million triangles at Yatsuda north, 14:00 and 17:42, and 16 draws more. 0.65 to 0.9 ms with these trees drawn 8 times more and the difference divided by 8, on a busy Mac; about 0.5 on a quiet one *(estimate)*. Whole frames in turns showed 0.1 to 1 less at 17:42, and only noise at 14:00 | kept. The brightness of a slope stays within 3 of 255. From the pass road Tatsumi, where a whole slope of leaf trees is about 1000 m away, its crowns look a little coarser when enlarged |
| Squares of the rough land that hills hide are not drawn, found as for the woods on them (`LandWoods.Sight`) | 0.3 to 0.4 million triangles at Yatsuda north, up to 0.1 on the pass road Tatsumi. About 0.3 ms there *(estimate)*. While the eye moves, two squares are looked at in each picture, about 0.06 ms of the main thread *(stopwatch around single looks)* | kept, the same picture. A result holds for 30 m, and climbing counts four times: with 60 m, ground came into view that was left out |
| Smaller squares of ground along rivers less than 10 m wide, for their edges (`LandTile.OnBrooks`) | costs 25,000 triangles in each of the 36 of 255 land squares with such a river (193,000 to 218,000 on average), 0.9 million on the whole map. Making such a square takes about 35 ms longer in the background *(rough, other programs ran)* | kept |
| Windows laptops with two graphics cards: the game loads `nvapi64.dll` first, so that it gets the NVIDIA card (`Program.cs`) | Tenjin avenue, as played, on a laptop with a Ryzen 7 260, Radeon 780M and RTX 5060, while other work ran: 1280 x 720 13.2 to 10.5 ms, 3840 x 2160 64.5 to 14.5. With a wait for the card 30.0 to 14.1 and 97.7 to 23.5. *(rough: 200 frames each, not in turns)* | kept. `citycli` and the tests still get the Radeon |
| Trees within 150 m bend and power lines swing in the wind, in the vertex shader (`Swayed` and `Swung` in `Cel.fx`); culling leaves room for the bend | nothing, and it costs too little to measure: a standing car in Yatsuda's valley with many close trees, 24 m/s at the ground, 1280 x 720, on a laptop with a Ryzen 7 260, Radeon 780M and RTX 5060 (the game asks for the RTX). As played 6.5 ms before and after, with a wait for the card 10.0 before and after. 369 to 377 draws, 6.8 to 7.4 M triangles. *(median of 6 runs of 600 frames each way, in turns, while other work ran: single runs went from 5.9 to 11.9 ms)* | kept |
| Trees bend as far away as it shows instead of within 150 m: 3200 m at 25 m/s at the ground, 4200 at 40. The far models and the far woods went through the same vertex shader already, and culling left the same room for the bend | nothing, and it costs too little to measure: a fixed eye over Yatsuda's valley at 40 m/s (EF1), 1280 x 720, on a laptop with a Ryzen 7 260 and an RTX 5060. As played, for 150, 1300, 2500 and 4200 m: 5.1, 5.3, 4.7 and 5.3 ms; with a wait for the card 9.0, 9.4, 9.2 and 8.8. 399 draws and 7.1 M triangles in all four. *(medians of 5 runs of 600 frames each, in turns, while other work ran: single runs went from 4.1 to 5.7 and 8.4 to 11.1)* Shadows from 42 m on are up to a frame late, see "Taking turns": at 60 m/s that changes about 700 pixels of a picture, thin edges, while the wind changes 17,700 from one frame to the next | kept |
| Rice and silver grass in the fields bend, each corner of the model by itself, in gusts that run over the land (`Waved` and `Gust` in `Cel.fx`) | too little to tell from the noise: a fixed eye over the ripe rice of Yatsuda at 15 m/s at the ground, 1280 x 720, on a laptop with a Ryzen 7 260 and an RTX 5060. As played 4.7 ms before and 5.0 after, with a wait for the card 8.2 and 8.3. Pair by pair the middle difference is 0.0 and 0.2. 387 and 388 draws, 5.4 M triangles. *(medians of 5 runs each way, in turns, while other work ran: single runs went from 4.0 to 6.8 and 7.6 to 9.3. Afterwards the curve of the gusts was changed to one sine of the place, not measured again)* | kept |
| Leaves, petals, twigs and dust in the wind (`Leaves.cs`, `LeafBuffers.cs`): at most 2500, two draws | costs, in a storm of 40 and 60 m/s, on a Ryzen 7 260 with the Radeon 780M, 1280 x 720. The card: 0.4 to 0.5 ms on the cherry street of Tenjin, about 2 by the fields of Yatsuda, where dust is added. The main thread: 0.2 ms for each picture (0.4 before leaves ended at 85 m in place of 115), and 0.6 to 0.7 by the fields and 0.9 to 1.3 on the street in every fourth step of the physics, 30 times a second. *(rough: medians of 400 repeats around the draws alone, and of 240 steps, while other work ran; not the whole frame with and without)* | kept |
| Leaves farther than 40 m look for the ground and for walls half as often (`Leaves.cs`) | little: about 10 to 15 % for each leaf and 10 to 20 % fewer lookups. The whole step in a storm of 40 and 60 m/s: 0.55, 0.77, 0.62 and 0.89 ms before, 0.57, 0.46, 0.78 and 0.81 after, fields and then cherry street, so the noise of the computer is as large as the gain. *(medians, Ryzen 7 260, while other work ran)* | kept |
| Leaves that lie on the road and slide (`Strew` and `Slide` in `Leaves.cs`) | costs, on the main thread in a step, 30 times a second: on the cherry street of Tenjin about 0.11 ms more at 8 m/s and 0.13 at 12, by the fields of Yatsuda 0.03 to 0.05. Nothing measurable at 40 m/s, where few lie. The card was not measured. *(medians, two runs each way in turns, Ryzen 7 260, while other work ran)* | kept |
| Rain (`Rain.cs`, `RainBuffers.cs`): one draw for at most 8000 drops and 400 splashes, only within 20 m of the eye and ahead of it, placed on the main thread, with haze behind them | costs 1 to 3 ms at 100 % rain | new. Sakura, street, 1280 x 720, on an Intel Arc laptop that other programs kept busy, waiting for the card in every frame, with all clouds both ways, in turns of 12 frames. Without and with rain: 35.5 and 36.8 ms in the first half, 36.6 and 37.4 in the second; main thread 12.2 and 12.5, 12.9 and 13.4. An earlier run the same day: 30.0 and 33.3, 32.8 and 35.2 |
| Rain stays behind houses, bridges and hills (`RainRoofs.cs`): for blocks of 1 m around the eye one walk of 6 m against the wind, kept until the wind turns about 2 degrees, at most 200 blocks a picture | about 0.1 ms more on the main thread at 100 % rain | new. Finding all drops, `rain-cost` in Tenjin's Neko alley, middle of 240 pictures: without 0.26 to 0.34 ms, with it 0.37 to 0.43, in steady wind, in gusts and at 100 km/h. Blocks of 2 m cost the same and show an edge at walls, blocks of 0.5 m up to 0.1 ms more. A depth picture from the rain's side, like the sun's, wasn't tried: it would draw all houses again and doesn't know how far away a wall is |
| Water from the tires (`TireWater.cs`, `WaterBuffers.cs`): tracks and sheets of water of the driven car, nothing without rain | too little to see in a frame | new. Main thread: about 35 µs to write 390 quads for a picture, most of them sheets, and 3 µs for each step of the car. Whole frames on the freeway at about 46 km/h in a downpour, with it and without in turns: 6.00 and 6.03 ms as played, 9.56 and 9.73 when waiting for the card, so the difference is noise. Since then tracks have a draw and a pass over the screen of their own, so that they never double: 6.54 ms without and 6.62 with, and 8.66 and 8.64 when waiting for the card, noise again. The sheets alone, in place of small splashes, twice on a busy computer: 7.92 without and 7.79 with, 9.43 and 9.39, noise as played; when waiting for the card 9.97 and 10.19, 12.02 and 12.12, so 0.1 to 0.2 ms. Water in flight in place of those sheets: 6.06 without and 6.03 with, and 10.65 and 10.76 when waiting for the card; about 30 µs to write 450 quads. *(medians of about 270 each, 1280 x 720, Ryzen 7 260 and RTX 5060, while the game was open)* |
| No drop flies away from a wall at any distance, and in the lee of houses a second kind of rain falls steeply (`RainRoofs.cs`, `Rain.cs`): houses farther than 8 m come from a map of 4 m squares, and drops far beside the picture aren't looked up | 0.17 to 0.26 ms more on the main thread among houses at 100 % rain, about as before in open country | new. `rain-cost` in Tenjin's Kitsune lane, middle of 240 pictures, three turns each: before 0.39 to 0.46 ms, now 0.56 to 0.72. Before the drops beside the picture were left out it was 0.4 ms more |
| Rain splashes on the driven car (`Rain.OnCar`, `RainSkin.cs`): at most 400 at a time, each at a new random point of the car's open triangles, in the rain's draw call | about 0.1 ms on the main thread at 100 % rain, standing and at 100 km/h | new. `rain-cost` in Tenjin's avenue, middle of 500 pictures, two turns: 0.07 to 0.09 ms for about 110 splashes. With 800 at a time at 500 fixed points it was 0.09 to 0.10 ms, and looked like sprinklers. Finding the open triangles takes 0.10 to 0.14 s beside the game for a whole car. A bent one is cut into over 30,000 triangles and took 8 to 17 s, and its damage waited for that. Now the damage shows first, and only in rain or hail about 2200 of its triangles are tried, each standing for 0.02 m²: 1.1 to 1.5 s for the supercar, with the same shares on every side. Another hit drops it. The card wasn't measured: at most 4000 small quads |
| Hail in place of rain (`Hail.cs`): at most 3600 grains in the air, 3000 on the ground and 700 on the car, in one draw call. How they jump, roll and lie follows from their number and the time | as much as rain on the main thread, nothing without hail | new. `rain-cost` in Tenjin's avenue at 100 %, middle of 240 pictures, two turns: hail 0.73 and 0.65 ms in light wind, 0.70 and 0.63 at 38 m/s, with the car. Rain at 38 m/s 0.64 and 0.53, and 0.05 to 0.06 more for the car. With 4000 and 3500 grains, and those behind the eye looked up too, it was 1.0 ms. The card wasn't measured |
| The ground is white while hail lies (`Hailed` in `Cel.fx`): small speckles from the car to far away and an even white between them, in the ground's own shader, no draw call more. Roads and sidewalks use that shader only while hail lies | costs, on the card at 100 % hail: 0.4 to 1.5 ms of 24 to 29 on Tenjin's avenue, 1.8 to 3.0 of 22 to 28 between fields, where the ground fills most of the picture. Nothing measurable on the main thread, nothing without hail | new. On an Intel Arc (built in), 1280 x 720, the same picture drawn 640 times with the wait for the card, with and without it in turn, at 12:00 and 21:00, middle values of two turns. Other programs ran on the PC, so the numbers are rough. Each pixel looks at 8 cells, 4 of each of two sizes; one size alone would cost less, but the speckles would then jump from size to size |
| Hail leaves the ground under bridges and freeways clean (`HailDecks.cs`): a map of 256 x 256 m around the eye with the undersides, two rows or columns looked up per picture | about 0.04 ms on the main thread at 100 km/h, about 0.2 ms during the first 128 pictures; nothing measurable on the card | new. `World.DeckAt` for each square around Tenjin's freeway, 300 pictures at 100 km/h, two turns |
| Tried and dropped: a cheaper pattern for the white ground (`Grains` in `Cel.fx`) | at most 0.8 ms of the 1.5 to 2.3 that hail costs on the card between fields | the goal was 1 ms with the same look. Field road at 100 %, 12:00, on the same Arc, middle of 192 pairs of pictures with and without hail, three turns: as it is 1.56, 1.62, 2.29 ms. One size of grains instead of two where the next has not begun: 1.62, 1.52, 2.19. That, and four cells at once with a hash without a sine: 1.13, 0.84, 1.88, but every speckle lies elsewhere. No speckles at all: 0.58, 0.60, 0.99, so the speckles cost about 1.0 to 1.3 ms and nothing that keeps them can save more. Leaving them out where the even white is strong far away brought nothing measurable |
| A closed layer over the clouds from 50 % cloudy on (`CloudCover.cs`): a map of the field, made once in 0.2 s, and one draw in place of the sky | costs 0.42 ms at 100 % for a picture that is all sky, 2560 x 1440 as it is drawn before it shrinks, and as much less as other things hide of it; nothing up to 50 %. At 100 % the shade of the clouds is never drawn again, which took 0.7 to 0.8 ms every few frames. All solid clouds alone took 1.1 to 1.7 ms at 50 % and 1.6 to 1.7 at 100 %, as before. *(each part by itself, waiting for the card, median of 15, on an Intel Arc laptop that other programs kept busy)* The whole frame, looking at open sky over Sakura, 1280 x 720, in turns of 13 frames, waiting for the card: with all solid clouds 100 % took 1.6 ms more than 50 % (18.3 and 16.5 ms). Without any the difference was 0.3 ms, between 0.1 and 0.9, so most of it was the solid clouds that came on top, 0.3 to 1.1 million triangles. So the clouds that come above 50 % sink into the layer again from 75 % on: 100 % now takes as long as 50 % (middle of 8 rounds -0.1 ms, the middle half of them -0.9 to 0.5), and 2.1 ms less than with all of them (1.5 to 2.9) | kept. More solid clouds in its place: from 50 to 100 % they already double from 0.37 to 1.0 million triangles for 88 % of the area with overlaps, so without a gap it would take several times that *(estimate)* |
| Wind moves cars up to 700 m away instead of 80, the closest 40 of them (`MovablesWind.cs`), so that nothing starts as the player comes near | costs about 2 ms of physics a frame in an EF3, nothing in light wind | new. Tenjin in traffic, 65 m/s, 40 cars blown far away, 1280 x 720 hidden, on an Intel Arc laptop that other programs kept busy. Moving everything: 0.7 to 0.8 ms before, 2.5 to 3.1 after; the frame 53 to 63 ms before, 57 to 70 after, which is mostly the other programs |
| Roads, walks and freeways are found by squares of 16 m, instead of going through all of a town for each wheel and corner (`GroundMap.cs`, `Curve.Squares`, `LandWays`) | little time: 0 to 10 % of moving everything in that storm; a second pair of runs under twice the load was too uneven to tell | kept. Every car ends in the same place, bit for bit, in 8 storms through Tenjin and Sakura. Counted for each step of the physics: straight pieces looked at 20 600 to 25 500 before and 2 100 to 2 700 now in Tenjin, 28 600 to 33 600 and 1 270 to 2 830 in Sakura; bent ones 11 500 to 13 000 and 330 to 1 030, 40 700 to 44 000 and 2 870 to 5 330. Most were turned away by one comparison, so time falls less than looks. Moving everything 2.4 to 2.7 ms before, 2.4 to 2.6 now. The rest is walls and the solver |
| One look with a larger circle to find that a blown car has no wall near, and no ground looks for the roof of a car on its wheels | not recorded | dropped: some cars ended elsewhere |
| Wind on the closest 10 or 20 cars instead of 40 (`MostBlown`) | about 1.3 ms of moving everything in that storm, on the same laptop | dropped: with 20, parked cars stood still in the storm as close as 7 m, against 185 m with 40 (Tenjin at 100 km/h, 65 m/s). Tenjin in traffic, 25 s into the storm, 300 frames each in two turns, middle of each half. 10 cars: 1.96, 1.34, 1.80 and 1.78 ms with 18 to 23 cars awake. 20: 1.46, 1.83, 2.14 and 1.64, 23 to 24 awake. 40: 3.05, 2.91, 2.74 and 3.77, 36 to 41 awake |
| Profile of those 40 cars, one run with timers | nothing: a measurement | the physics of things takes 3.6 ms a frame, 2 steps: walls 1.28, ground 1.02, solver 0.90, cars against cars 0.21, moving them 0.06. Each car asks about 23 times for the ground and 17 times for walls in a step. Beside it: clouds, people, rain and leaves 0.62, drawn cars 0.28, traffic 0.12 |
| Houses, walls and bridge pieces near a blown car written down once per step, for all of its looks (`CloseWorld.cs`) | 0.65, 0.37 and 0.24 ms of the physics of things in that storm: 2.70 to 2.05, 2.12 to 1.75 and 1.80 to 1.56, three turns of 300 frames each | open, on the branch `close-world`. All 1333 cars end in the same place, bit for bit, in 8 storms through Tenjin and Sakura. The gain isn't sure: the list always ran second while the load of the computer fell, and was slower in one half. Missing: turns in the other order too, a test, the car and traffic tests, a check that no step allocates memory, and removing the switch and the timers |
| `Tests/full.py`: `CityCli/Tests` in two processes beside `Tests`. All 339 tests ran once, and the same ones failed as in one process | both sets together 436 to 376 s, on a Windows PC with an Intel Arc, one run each | kept. Tests in each half take longer when more run at once. The first half was through after 211 s, so moving a class from the second to it (`HALF`) may save more; not tried |
| A full storm against calm weather: 100 % clouds and rain, 38 m/s at the ground, on Tenjin's avenue at 14:00, the car standing (`3dbcc2d`) | nothing: a measurement. As played 11.6 ms calm and 17.6 in the storm, main thread 10.5 and 16.4; with a wait for the card 13.8 and 18.3 | the largest parts, as played: blown cars and things about 2.2 ms of physics with 30 awake, 1.1 once 10 are left; rain 1.4 (1.8 with the wait); wind on trees 0.8 (1.8 with the wait), as culling leaves room for the bend: 5.9 million triangles in place of 4.9. Clouds under 0.5. Leaves not measurable. About 1.5 ms is not explained; the haze and gray sky of the rain were not switched off. *(1280 x 720, Ryzen 7 260 and RTX 5060 while other work ran. Calm and storm: middle of three blocks of 300 frames each, in turns, 10.6 to 11.6 and 16.9 to 18.3. Rain, clouds, trees and leaves: off for 12 frames at a time, 30 rounds. Blown things: stopwatch, two blocks without)* |
| The camera beside buildings (`CameraOrbit.cs`) looks up the buildings around the car once a frame instead of for each of its up to a hundred questions, and `World.Sight` goes through them without LINQ | main thread, median: 0.23 to 0.03 ms for a car pinned at a wall, 0.040 to 0.028 in the open; 64 KB a frame to 1 KB at the wall | kept. It costs 0.03 ms more at a wall than the camera without it, and nothing in the open. The 1 to 3 KB a frame that are left come from asking for the ground's height |
| A budget for each place (`budget.txt`, `Costs.cs`): `CostTests` counts draws, triangles and allocated bytes of a frame at four places, two of them also at 17:42, and fails when one is over its number | nothing: a guard | kept. 15 to 19 s beside the other tests: 8 for loading the city, 7 for the land around four places, the rest for 12 pictures at each. Three runs counted the same to the byte, so the room above today's numbers is small. It sees nothing that only makes a shader or the main thread slower |
| Jokamachi and its two roads took the freeway place from under 2.97 to 3.01 million triangles; draws are the same. Fewer trees in the town (`trees=.5`) changed nothing there | cost 0.04 million or more | the budget there is 3.05 now |
| Prototype: `zakkyo` put together from a shared floor and a shared roof for each width, cut out of its models while loading (`Floors.cs`, branch `shared-floors`, `CITY_FLOORS=zakkyo`), issue 31 | `--costs`: Sakura 540 to 519 draws, Tenjin 641 to 623, triangles the same. Main thread for drawing on a PC with Intel Arc, in turns, 24 rounds, other programs ran: 0.05 ms less in Sakura and 0.09 in Tenjin, both within the noise (up to 0.3), of it 0.04 to 0.06 more for culling, as 4 times as many copies are drawn. Offices and apartments too: only 8 draws fewer in Sakura and 17 more in Tenjin, as they have few heights there | not on `main`, no gain in speed. It buys variety: at the busiest place found (Ekimae at 722, 653 draws) two more heights cost 31 draws today and none with it, another kind of floor for half of the houses 45 and 22. Floors hide less behind them than one wall does, which costs a few draws of other things |
| Idea: one model for each width of `zakkyo`, with the height as a number of the copy that the vertex shader reads | counted with the highest model sunk into the ground, which looks wrong at the street: Sakura 540 to 469 draws, Tenjin 641 to 604, no more copies than now *(estimate for the real thing)* | not built. Better than shared floors, if the draws are needed |
| Idea: shop fronts share models. 8 kinds in 3 widths, each with its own colors and wares, take 97 draws on average on a drive through Sakura and 135 at most: 26 outlines, 23 solids, 15 glass, 34 in the shadow maps | at most 51 draws on average with one model for each kind, 76 with one for each width, 89 with a single one *(upper limits, counted)* | not built |
| The lights of cars fill the same two lists for every picture (`NightLights.Cars` in `Night.cs`), and the lookup of the ground on a road between towns has no lambda (`LandWays.At` in `LandTile.cs`) | memory on the main thread for a frame: 103 to 4 KB in Tenjin and 53 to 4 KB at Yatsuda north, both at 17:42, and 12 to 2 KB in Sakura and on the freeway. ms not measured | kept, the same picture. Both were there on 30 December already |
| The dials add all ticks first and then all numbers (`Dashboard.Dial`), as Gum changes between shapes and text for each | 23 draws of 62 that the interface takes. ms not measured | kept, the same picture to the pixel |
| At most two frames wait for the graphics card (`FrameQueue.cs`, Windows only). Without a limit, a card slower than the main thread takes up to 15 frames, and then one frame waits for all of them | Sakura street, Core Ultra 9 185H with its Intel Arc, 1280 x 720, hidden window without vsync, blocks of 100 frames while no other program drew: 2x mean 17.7 ms in place of 21 to 22, worst 1 % 42 to 45 in place of 147 to 198. 1x mean 10.2 to 12 in place of 11.7, worst 1 % 34 to 42 in place of 154 | kept. The median showed 15 ms and hid the stops, so the runs print the mean and the worst 1 %. With one frame the mean is 23.5: processor and card take turns. Not measured in a visible window |

### Starting the game

From Enter after `dotnet run -c Release` until the car can be driven, on a Ryzen with 16 threads and an RTX 5060, while somebody played on it *(rough)*.

| What | Saved | Kept? |
|---|---|---|
| Gum's source generator `GumElementRootGenerator` is left out of the build (`CityCelTest.csproj`). It looks up every name in the code twice, for `gumcli pack`, which needs a Gum project | build after a changed line of the game's C#: 12.1, 10.2 and 13.4 s to 5.5, 7.4 and 5.0, in turns | kept. Gum's hints about renamed things (GUM001 to GUM003) go with it |
| Building the region: a town asks for the lots and streets near a place (`Taken`, `Touch` in `CityBuilder.cs`) instead of going through all of them, and the towns, tree rows and railings are made side by side (`Beside.Each`) | the region 10.3 to about 4.5 s, the whole start about 5 s *(hidden starts in turns, 3 each)* | kept. The same city, bit for bit |
| Each shader is drawn once out of sight while the city loads (`FirstDraws.cs`), because the driver compiles it at its first draw. Mostly while the game waits for the city; the ones for the night and hail only then | with a driver that has none of them yet: the frame of the first crash 195 to 17 and 22 ms, the worst frame of the first night 1377 to 88. The start gets 0.05 to 0.27 s longer then, 0 s when the driver has them *(3 starts each; only what ran on after the wait)* | kept. The vertices must have the same format as in the drive, or the driver compiles again. After a change of `Cel.fx` the first start may leave some of the night for the second |
| `citycli check <hub>` estimates the most draws of a frame in a town (`DrawEstimate.cs`, `DrawCount.cs`): the game's own culling without a graphics card, every 25 m of its streets, and 65 more for traffic, people and clouds | nothing: a warning before anybody drives there | kept. 12 drives through 8 towns at 14:00, 1144 frames: the real count was 15 to 100 over the culling alone in 90 % of them, 66 in the middle, -46 to 131 at most. The estimate against the drive at the worst place of each: Sakura 719 and 753 (Ekimae at 1227 back), Tenjin 593 and 617, Jokamachi 508 and 516. At four places that were not used to fit it: 744 and 729, 670 and 668, 664 and 672, 590 and 630. Left out: 24 frames in which the car stood and had 199 to 448 more: the mirror was out in the one that was looked at, and it draws the town a second time |
| `varied` on a hub line (`Varied.cs`) goes through the houses within 61 m of each house that it may change | costs time while a town with the word is built, not measured alone; its five tests build 14 small towns in 0.5 s. No draws: 505 against 504 estimated in Jokamachi | kept, only for towns with the word |
| The ground around the car: the blocks of each square, the squares of the far land, the roads between the towns and their railings are made side by side while the game starts (`Sections` in `LandMesh.cs`, `Own` in `SceneArea.cs`); one of these jobs kept all others waiting for 2 s | this part 7.4 to about 4.3 s, the whole start about 2.5 s *(hidden starts in turns, 3 each, one pair in a busy moment)* | kept. The same triangles in the same order |
| Settings of .NET for the start: larger first generation, server or not concurrent garbage collector, `RetainVM`, no `TieredPGO`, `QuickJitForLoops` | within the noise, the last one 2 to 3 s slower *(2 turns)* | dropped |
| The ways of the roads between the towns are found side by side (`Way` in `RegionBuilder.cs`) | the region about 4.6 to 3.8 s *(hidden starts in turns, 3 each, the last pair in a busy moment)* | kept. The same city |

What the far world costs at Yatsuda north, 17:42, by the same repeated draws, on a busy Mac *(rough)*. Vertices: the same into a picture of 32 x 18.

| Part | Million triangles | ms | Of that vertices |
|---|---|---|---|
| Trees 250 to 500 m | 0.15 | 0.2 | 0.2 |
| Trees 500 to 1000 m | 0.26 | 0.2 | 0.2 |
| Trees from 1000 m on, on squares with their own ground | 1.1 | 1.2 | 0.6 |
| Woods beyond those (`LandWoods.cs`) | 0.54 | 1.1 | 0.7 |
| Land 250 to 500 m | 0.2 | 0.4 | 0.3 |
| Land 500 to 1000 m | 0.3 | 0.3 | 0.2 |
| Land from 1000 m on | 0.95 | 0.9 | 0.8 |

## Where to look next

In this order. Each saving is for the place named.

| # | Change | Saving | Look | Work |
|---|---|---|---|---|
| 1 | Picture at 1.5x instead of 2x | 0.35 to 0.45 ms, 0.8 ms full screen, measured | stills look the same; check thin far lines in motion first | small |

Near land in the shadow maps without the cuts for colors was on this list: 0.2 to 0.5 million triangles fewer. That is under 0.05 ms, see the shadow maps above.

Not broken down yet: the "rest" of 1.0 to 1.6 ms, and the mirror in reverse.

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

Not covered yet: the browser version and weaker computers, a visible window that waits for the display, frames while driving and the slowest of them, night, the mirror, and a high-DPI window.
