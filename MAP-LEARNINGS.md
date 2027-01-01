# What we learned from building this map

For a possible new map. The current land is described in `land.txt`, the towns and their road links in `city.txt`. *(inferred)* marks advice that follows from the work but was never tried.

## Build in this order

Check each step before the next one. After every step, look from the driver's seat at noon, at sunset and at night, close up as well as from afar.

1. **Size and edges.** Check: physics and drawing hold at the far corners, and the land goes on past its edge.
2. **Coast and mountain ranges.** Check on the map: no range as straight as a ruler, no large empty plain, no odd flat shelves.
3. **Rivers, then side valleys.** Check: every river only falls, and ends in the sea, a lake or another river.
4. **Town sites, each for a reason.** Check: level ground, and an exit for every road that will come.
5. **Roads, with their final width.** Check: the slowest car keeps its speed up every climb and bend, and two cars pass each other easily.
6. **Bridges and tunnels, with the water level known.** Check: water runs under every bridge, a fast car stays on the road at every crest, and the camera stays inside every tunnel.
7. **Ground near and far.** Check: no teeth at borders, no sky between squares, mountains throw shade.
8. **Woods, things on the ground, moving water.** Check: no bare or solid stretch, no visible change as the car comes closer, nothing solid where cars land or leave the road.
9. **Map, route line, traffic, quests.** Check: every town can be reached from every other, and every sign can be read.

Measure frame time and browser loading after steps 7, 8 and 9, while the cause of a slowdown is still clear.

## What went wrong

The tests are in `Tests` and `CityCli/Tests`.

### Land and water

| What and why | Next time | Guarded by |
|---|---|---|
| Borders between grass, rock and water were jagged. Each square of the ground had one color, so borders followed the grid. | Cut the triangles along the border. A finer grid alone only makes smaller teeth. | `LandCut.cs`, `LandGroundTests.BordersOfTheGroundHaveNoTeeth` |
| Water lay in the middle of a hill, because small ravines were wet only in places. | Only named rivers carry water. | `LandGroundTests.EveryRiverRunsDownToSomething` |
| Blue lines ran across mountains. Near and far ground differ in height, and the sky showed between them. | Give both kinds of ground a wall down at their edges. | `LandGroundTests.NoSkyBetweenTheSquaresOfTheLand` |
| A dead straight strip of dirt ran through grass and ended at a river. Every field had a lane along its edge, whatever lay beside it, and rice and meadow are the same green from a road. | A line on the ground needs a visible reason on both sides and must lead somewhere. Only wheat and stubble are cut out as fields; the greens change in round patches. Leave out what a border cuts too small. | `LandGroundTests.NoLineRunsThroughTheGreen`, `NoWheatFieldIsASliver` |
| A short fence stood alone in a meadow. Pieces were strewn beside the roads at random: 267, of which 25 are left. | Decoration needs a reason to stand where it does: a fence stands along a field that one can see. | `LandGroundTests.EveryFenceStandsAlongAField` |
| Mountains threw no shade at sunset. Shadow maps reach only about 400 m and the land wasn't in them. | Work out the shade of the land separately, from its heights. | `HillShade.cs`, `HillShadeTests` |
| A hill beside the road threw no shade, but the trees on it did. The separate shade begins 64 m behind a hill, and the land close by still wasn't in the shadow maps. | The two are one pair: far land uses its heights, near land the shadow maps. Check where one way ends that the other has begun. | `HillShadeTests.A_hill_shades_the_ground_right_beside_it` |
| Sunny rock was speckled with its own shade once the land was in the shadow maps. Its normals are made up, so the bias that follows them doesn't fit. | Move the land in the shadow maps a little down the beam. The outline of its shadow stays the same. | `Batch.SetLand`, same test |
| A sunny stripe ran between the dark bank of a road and its shadow. The land lay 1 m down the beam in the shadow maps, so its shadow began a meter behind the foot. | Move only the sides that the sun shines on. Water has its current in place of a normal, and rock a made-up one: move those too. Look from beside the road, on land and on water, as the road itself shows none of it. | `CasterVS` in `Content/Cel.fx`, `HillShadeTests.The_shadow_of_a_bank_begins_at_its_foot` |
| A gentle bank was dark in full sun. Its normal was that of a bank that falls 2 to 1, whatever the road. | Take the normal from the same numbers as the height. | `LandGround.Falls`, `LandGroundTests.ABankIsLitAsSteepAsItIs` |
| The sea turned as orange as the ground at sunset and looked like sand. | Judge water colors at sunset too. Orange belongs only in shallows and glints. | `Rippled` in `Content/Cel.fx` |
| No street of the section riverside in Watase shows more than a thin line of water. The level ground of the town, at 7 m, covers the lake Hebi at 0.5 m, and the Tatsugawa runs too low and too far south to be seen from Dote. The view is from the bridge of Furumichi. | Look from the roads for the water before you name a section after it. | no test |

### Roads

| What and why | Next time | Guarded by |
|---|---|---|
| Every town was a square grid, because a street had one fixed coordinate, and houses, crossings and traffic counted on it. | Let a street be a line through points from the start. | `BentTownTests` |
| Rivers rose beside four towns. The land goes up or down to a town's level ground over 170 m, and the rivers lay within that. | Look where the rivers run before choosing the height and the box of a town, and let the slope end before them: `slope=80` on its line in `land.txt`. `citycli check` names the river and the longest slope that spares it. | `RegionTests.No_town_lifts_a_river_over_the_ground_beside_it` |
| The edge of narrow rivers had teeth. The ground has a corner every 4 m, and a river 5 m wide fell between them. | Whatever is narrower than about 10 m needs the smaller squares of `LandTile.cs`. Look at a new river from its bank. | `LandGroundTests.NarrowRiversAreDrawnAsWideAsTheyAre`, `SmallSquaresMeetAtTheirEdges` |
| 12 rivers stood up to 4 m over the ground on one side: on mountainsides, and where their level was evened over a dip. Moving their lines up to 40 m to lower ground did not help: beside the Yamaura and the Hatagawa it falls on for more than 250 m. | In a rework of the map, draw a river along the bottom of a valley, not along a mountainside. `Land.Lower` only cuts its bed deeper, after the roads are laid, because their height follows the water. | `RegionTests.No_river_stands_over_the_ground_beside_it`, `citycli check` |
| Thin green walls, 14 cm high, stood across two streets. Squares of the land have a wall down at their edges, and one edge ran through the larger town. | What is made for the open land has to stop at a town. Look at every place where a border of the land crosses one. | `LandGroundTests.TheEdgeOfASquareOfLandDoesNotCrossATown` |
| Fields lay over a road and hung up to 9.5 m over the land around two towns. They are strewn a little past the box of a town and drawn flat at its height, but beyond the box the land falls and roads go down with it. | Whatever a town lays flat on the ground ends where the land is no longer level with it, and at a road. Compare what is drawn with the land, not only the land with the road. | `LandGroundTests.NoGroundOfATownLiesOverARoadOrHangsOverTheLand` |
| Straight railings stood around a town that thins out into fields. With those gone, an invisible wall behind them still stopped cars. | Railings only where something drops off. Drive out over the fields after taking a border away, not only up to it. | `RegionTests.A_car_drives_out_of_an_open_town_over_the_land` |
| Traffic crawled at 17 km/h on a long street. Lanes swing out around parking places 28 m apart and back, and each corner in between slowed every car. | A new kind of street shows faults that short ones hide. Drive all of it behind the traffic. | `RoadMapTests.Traffic_need_not_brake_for_the_lane_between_parking_places` |
| On a land the sky showed at the edge of a town with bent streets: the land leaves towns out in whole meters, and is dug out under a road that leaves at an angle. | Put the edge of such a town on whole meters, and give its ground a wall down where a road leaves. | `BentFreewayPlaceTests.On_a_land_no_sky_shows_at_the_edge_of_the_town` |
| Roads between towns were narrow and dangerous. Four later got two lanes each way and the pass got wider lanes. | Decide `lanes` and `lane` before laying a road: a change touches bridges, tunnels, traffic and the map. | `TrafficTests.CarsUseBothLanesOfARoadOverTheLand` |
| Cars fell to about 60 km/h uphill, in bends even lower: the engines had almost no pull left. They now get help uphill (`climb` in `cars/`). | Drive every road in simulation with the slowest car, with bends, before fixing its grade. | `FourCarsTests` for the cars. No test drives the real climbs. |
| Nobody could turn around on a freeway for kilometers: its divider had no opening. | Leave out 28 m of it every 500 to 800 m, on level and straight road, midway between two lamps so that no light is missing. Plan them together with bridges and tunnels: a long climb between tunnels has room for none. | `CityGen/Openings.cs`, `OpeningsTests`, `OpeningEndsTests` in `CityCli/Tests` |
| A road ran up to 6 m lower than the river beside it, another up to 11 m. Only crossings looked at the water, and a river in a valley falls more steeply than the road may. | Keep a road 1.5 m above all water within 60 m beside it. Raise it by climbing a quarter more steeply just before, not by lifting kilometers of it: that turned the open bank along the river into a bridge with walls. A steep stream that comes down across the road is no fault. | `LandGroundTests.NoRoadLiesLowerThanTheWaterBesideIt` |
| A road dropped 1.1 m within 5 m where it left a town. Its tops are cut round near a low bridge, and its first point counted as such a top. | A road is as high as the town at both ends, whatever smooths it in between. | `StreetRoadTests.It_begins_as_high_as_the_town_also_when_a_low_bridge_follows` |
| The big bridge over the bay sank to 2 m above the sea when its road got a new end at Watase. The bend out of a town replaced the last of its course and forgot that it was a bridge, and only a bridge of over 1 km gets an arch. | After moving the end of a road with a big bridge, look at the bridge. | `OpeningsTests`, which wants an opening on the big bridge |
| A road began under the fields of a town, whose ground covers its whole box. | Lead the street to the edge of the box before the road begins. | `check`, and `StreetRoadTests.A_road_that_begins_inside_the_ground_of_an_open_town_is_found` |
| Over a flat plain a slow road showed nothing new for 65 s at 40 km/h, though it bent all the time. | Something new every 20 to 30 s, straight ahead where the road turns away: the camera looks along the road, and what stands on the inner side of a bend is never seen. The next thing shows before the last one is gone. `stands` and `trees ... from= to=` in `land.txt` do this. | Look at `citycli drive --every 5` |
| A house beside a road landed on it: its place was worked out from the points of the road in `land.txt`, and the finished road runs smoother than those. | Never work out by hand a place beside a road. `stands <what> on <road> at <m> <left\|right>` measures from the finished road, and `citycli check` names what reaches into a road or a town. | `StreetRoadTests.What_stands_beside_a_road_faces_it_and_is_clear_of_it`, `Check_names_what_reaches_into_a_road_or_a_town` |
| Farms on the open land were drawn, but cars drove through them. | What is new on the land has to reach the physics too, and a test should count it in both. | `PushedCarsTests` in `CityCli/Tests` |
| Hairpins came out as a tangle of kinks. | Give a pass even slopes to climb on and mark its `hairpins` in `land.txt`. | `CityGen/LandRoads.cs` |
| A car hung over the edge of a road with two wheels. A bank up to 1.6 m high fell as steeply as a wall, with no railing. Deeper ditches had none either: the check looked at one point 6 m out, and before the off-road valley had changed the ground beside a road. | A bank without a railing falls 1 in 3. A railing stands where the ground anywhere on that way is too low for it, or is water. Place railings after everything that changes the ground. | `CityGen/LandRails.cs`, `LandGroundTests.WhereNoRailStandsACarCanDriveOffARoadAndBack`, `ACarThatLeavesTheRoadDrivesBack` |
| Cuts and fills ended in steps, and ground stuck out through roads. | Let them run out in a slope. Test the ground that is drawn, near and far. | `LandGroundTests.CutsAndFillsDoNotEndInAStep`, `NoGroundSticksThroughARoad` |

### Bridges and tunnels

| What and why | Next time | Guarded by |
|---|---|---|
| At 12 of 17 crossings the river ended at the road, which was laid without looking at the water level. Some roads were raised, some rivers lowered. | Give the road finder the water level and the room a deck needs, and the level of water beside the road too (see Roads). Measure a bridge over the full width of the road. Keep crests round enough for the fastest car. | `LandGroundTests.EveryRiverPassesUnderEveryRoad`, `BridgeTests` |
| 6.1 of 57 km of road stood on a bank with a rail on both sides and nothing below: a bridge over nothing to the driver. Roads were kept 2.5 m over the sea also kilometers from it, a road stayed at its town's height for 160 m while the land fell away, and wherever the land lay 1.6 m lower a rail stood on a bank as steep as a wall. | A road is as high as the land beside it, unless something visible lifts it: water, a bridge, another road. Keep it over the sea only within 80 m of the shore, and let it come down with the ground of its town. A bank comes down 1 in 4 until it meets the land, and a rail stands only where it doesn't get there or ends in water. After changing how roads get their height, run `citycli check`. | `RegionTests.No_road_stands_on_a_bank_without_a_reason`, `CityChecks.Banks` |
| A car that drove across a country road was thrown into the air. The ground beside every road began 25 cm below it and rose as steeply as the side of a cutting, also where the land lay only 10 cm higher. Banks had been made gentle, and cuts were forgotten. | Where a road lies on the land, the land comes to its edge over 10 m. Only land over 2 m higher is cut steeply. At a town the strip beside the road climbs to the ground of the town, from 20 m before it. Drive across a road as well as along it, and look at what stands beside it: it stands on the ground as the road leaves it. | `LandGround.Flush`, `FlushLandTests` |
| 15 road bridges crossed nothing: the road finder saw a river wherever a ravine runs, and most ravines are drawn dry. | A bridge stays over water that is drawn, rails, a road or a drop of over 6 m. Over any other ravine the road lies on a bank with a pipe through it. `citycli check` names the rest. | `RavineTests`, `CityChecks.OverNothing` |
| Tunnels had gaps at the mouths, cars could drive through the walls there, and sun leaked in at their foot. | End every piece exactly at the mouth. Make the wall around it solid and reach into the ground. Put a hidden shell around the tunnel that casts shadow, as the hill casts none. | `TunnelMouthTests` |
| Dark green pieces of the hill cut through the ceiling of a tunnel, though the hill lay 45 m over it. Each square of the land has a wall down below its edges, which hides gaps to the rougher land, and one made 8 m deeper for a cliff elsewhere reached into the tunnel. The tests looked only at the height of the ground, and at tunnels only near their mouths. | What hides under the ground ends over a tunnel (`LandGround.Floor`). Test all triangles that are drawn, along the whole tunnel. | `TunnelGroundTests` |
| The camera jumped onto the hill above, because it knew the ceiling only near the road. | Build the camera's limits together with the tunnel. | `CameraEye.cs`, `CameraEyeTests` |
| The bends of the ceiling are written in three places: `Tube` and `Lamps` in `LandMesh.cs`, and `CameraEye.cs`. | Keep the cross-section in one place that all three read *(inferred)*. | Nothing yet: change all three together |

### Woods

| What and why | Next time | Guarded by |
|---|---|---|
| Woods looked uniform and clumped, with sharp borders between kinds. Every piece held the same five trees. | Vary size and green per tree, mix kinds where they meet, add clearings. Keep cherries to a few small groups. | `LandGroundTests.WoodsAreMixed` |
| Slopes were packed solid from 300 to 1,100 m, then bare. | Thin woods out with height, more on ridges than in gullies, with rock and openings. | `LandGroundTests.WoodsThinOutUpTheMountains` |
| Far slopes were bare above a hard line, which was the loading distance and not the height. | Plan the far version of the woods from the start: the same trees at the same places, only simpler. | `LandWoods.cs`, `LandGroundTests.WoodsFarAwayAreThoseCloseBy` |
| Trees visibly changed as the car came closer. Far models had other shapes and shading, and all switched at one distance. | Match shape, color and shade. Let each tree fade at a distance of its own. | `TreeSwitchTests` |
| Trees floated on slopes, because a 12 m piece stood at one height. | Tilt a piece with the ground, or use a single tree where the ground is uneven. | `LandGroundTests.NoTrunkEndsInTheAir` |
| New trees stood where cars leave the playground. | Keep 100 m around such places free of anything solid. Every new kind of object follows the same rule. | `LandGroundTests.NothingStopsACarAroundThePlaygroundOrRightBesideARoad` |
| The playground grew 130 m west for the derby, and its free ground took most of two rows of trees that land.txt orders along Shiromi and Minami. | Whoever makes a place larger that keeps its surroundings free looks at what the plan orders within reach, and moves it. | `LandGroundTests.ARowOfTreesAlongAPartOfARoadHasNoGapsAndEndsThere` |
| After a jump the simple far trees filled tunnels for a moment, because they still faded out while the real land was there. | Fade only what the player saw before. Whatever stands in for far land has to be gone at once after a jump. | `LargeWorldTests.Far_trees_fade_on_a_drive_and_are_gone_after_a_jump` |

### Ground

| What and why | Next time | Guarded by |
|---|---|---|
| Grass, sand and water were empty for long stretches, and rock at road cuts was a flat gray face. | Plan it in layers: painted patches, clusters of things, moving water, broken rock. Keep calm ground between clusters, and room for a car between solid things. | `GroundPaintTests`, `LandGroundTests.OpenRoadsHaveThingsBesideThemAndClearBends`, `ThingsStandWhereTheyMayAndNoCarGetsStuck` |
| Far ridges had the same colors as near ones and ran together. | Put light air between them from the start: with the distance, colors turn a little toward the sky near the horizon, 14 % at 200 m and up to 45 %. With a yellow sun take the violet higher up, since yellow over dark green turns gray. Lit windows and lamps keep their brightness. | `FarAirTests` |

### Towns

| What and why | Next time | Guarded by |
|---|---|---|
| On a street without a sidewalk, vending machines stood where people walk and cut their way, and the first rule against it took the hedges, cars and plants of every home that stands back: what a lot puts "before the house" is counted from the house, not from the edge of the lot. Old streets also still got zebra crossings. | A new kind of road is checked for everything that counts on a sidewalk: pieces of lots, poles, people, zebras, lights, parking. Count from the edge of the lot when asking what stands on the road. Look at before and after pictures of a street that already had gardens. | `FlushRoadTests` |
| A skyline tower stood across a street in Shinto, and another in two houses. The ring of towers is an ellipse around the town, drawn without asking what is there, and the corners of a large town reach past it. Towers had no size either, so a car drove into them and `check` saw nothing. | What is set out by a formula asks for streets and houses first, and moves on when something is there. Everything that looks solid gets its size in `Catalog.Solids`; `check` then names whatever stands on a carriageway. | `HorizonTests`, `CommandTests.Check_names_what_stands_on_a_carriageway_beside_the_lanes` |
| Moving and raising the towns broke whatever had a fixed place or height: lamps, saved spots, marks and tests. | Count every position from its town, heights included. | `RegionTests.A_moved_hub_takes_its_contents_along_and_nothing_else` |
| Cars could leave a town over open ground. | Close every gap when a town is placed. | `RegionTests.No_car_gets_out_of_a_town` |
| A power pole stood in the lane of the freeway above Tenjin, and wires crossed it, at six places. Trees, lots and lawns ask what deck is above them; the poles never did. | Whatever is put along a street asks for decks with its own height, and so does what hangs between two of them. | `PoleTests` |
| Roads weren't level where they enter a town, and two lanes ran into one without merging. | Plan each entrance as a piece of its own, with level ground and matching lanes. | `RegionTests.Every_freeway_can_be_driven_both_ways_at_full_speed` |
| Streets were full of houses to their last meter, and the town looked like a pattern. | Give it a `center` line. Leave open whole lengths of a street, wide enough to look meant, and let some show the land behind. | `DensityTests` |
| Low floors looked drivable but stopped the car. | Make such a place drivable, or clearly tall. | `CommandTests.Low_ground_that_stops_a_car_is_a_mistake` in `CityCli/Tests` |
| Shinto's radio tower was in the plan but not in the game. The town is built alone first, then a freeway took the tower off its plot, and only lots with a building were reported. | Whatever takes something from the plan away reports its line. After laying a road into a town, run `check`. | `StreetRoadTests.What_the_plan_puts_on_a_road_over_the_land_is_a_mistake` |
| In Shinto's lanes of 3 m, crates, banners, signs and flowers of shops and homes stood where a car drives. | Give a narrow lane an `area` of its own with plain homes, without shops and without `homes=`, and let it meet a wide road squarely, so that no planted corner is left. | `NarrowLaneTests` in `CityCli/Tests` |
| Where a main road goes on as an avenue, the traffic lights for the main road stood in the outer lanes of the avenue, in Shinto and in Tenjin. | The corner of a crossing is the corner of its widest road, also where a road bends. | `CrossingLightTests` |
| The gutters of two old streets ran on past the corner of the block, through each other and into the road, and flickered where they crossed, at 470 of 485 meetings of an old street with another one without a sidewalk. They ended at the crossing's `Half`, which is the farthest corner of the two carriageways, while a gutter lies at the outer edge, where the other road's asphalt begins a meter earlier, and on each side at another place when the roads meet at an angle. | What lies beside a road ends where its own two edges meet the other road's surface, worked out for that side (`Mouth` in `Flush.cs`), and never at a length that was measured for the carriageway. | `GutterTests` |
| A tree from the yards came through the ramp of the elevated road, where it is 2 m high. Each kind of planting asked about decks by itself, and the yards didn't. | What may not reach into a deck is taken away once, after everything is planted. | `UnderDeckTests` |
| The way onto the road overhead was a crossing, which the user called weird: a deck could only begin on a road, so its ramp met the street at a T. | A ramp is a `ramp` line: a lane of its own from the side of one road to the side of the other (WORLD.md 31). It keeps left, lies 60 m beside each road, and a bend of 120 m radius is driven at 60 km/h. | `RampTests` |
| The lane of a ramp began and ended as a step of the wall, so whoever had not merged drove into its end, and the solid edge line of a road on the ground ran on between the road and the lane. The ramp was built as a deck of one width, and only the deck beside it knew about the shared stretch. | A lane that leaves or joins narrows to nothing over 30 m of its 60 m, with its wall and its line (`Deck.Tapers`), and the road beside it has dashes for all 60 m. Look at both ends from the driver's seat, on a deck and on the ground. | `RampTests.The_lane_of_a_ramp_narrows_to_nothing_over_30_m_where_it_begins_and_where_it_ends`, `RampTests.Beside_a_ramp_the_edge_line_of_the_road_is_dashes` |
| The railing that closes a town with a freeway ran across a deck that crossed open land. | A deck and the land below it are inside the town like a street (`TownEdge`). | `RampTests.A_car_drives_up_one_ramp_and_down_the_other_at_60_without_touching_anything` |
| Three red lights stood within 75 m where Yunagi enters Shinto, because streets from the left and the right met the avenue 25 m apart. | Let streets from both sides meet a main road at one crossing, or 100 m apart. Drive in on every road before calling a town done. | No test |
| Paving of two colors showed through each other in wedges at 480 lots and landmarks, most of them on bends in Sakura and Tenjin. A lot lies over the sidewalk that fills the bend in front of it and over the edges of its neighbors, all at one height and with one lift. | A new kind of paving gets its own lift in `CityMesh.Over`. Don't change its height: a step shows a line of grass. | `PavingTests` |
| Wide landmarks beside a bend stood a few cm on the sidewalk, and only a test after the merge said so. The bend was looked at every 3 m, and `check` allowed 10 cm where the test allows none. | `check` is as strict as the tests. | `CityTests.No_building_overlaps_another_or_a_road` |
| One touch pushed two things at two places in Watase: a corner's vending machine stood in the truck of a yard, and the machines of two short stretches crossed at a T. A corner measured the room beside its lot only as deep as the lot, and put the second machine behind its back, at 34 corners on land of another street, six times in a house. Lots, corners, gaps and curbs each put their cars and machines without looking at what the others put. | What is put beside a lot looks at all the land it stands on, also behind the lot. What a car pushes away is gone through once at the end, and the later of two in one place gives way (`CityBuilder.GiveWay`). | `GiveWayTests`, and `PushedCarsTests` in `CityCli/Tests` for the real city |
| Rows of up to six vending machines stood where a stretch of a street was too short for a house, 250 in 129 such stretches, one row alone at the corner of a field and one machine in a house of the next street. The comment said "a fence and a tree", the code put a machine every 1.3 m, and it put them while the lots of later streets had no place yet. | What fills a leftover is put when all lots have their place, and each piece asks what is there (`CloseShort` in `Gaps.cs`, as `EdgeLanes` does). A wall only in a row of houses, one machine at most and only on a sidewalk beside a house. Count what a filler puts over the whole city before calling it done. | `GapTests` |

### Map and navigation

| What and why | Next time | Guarded by |
|---|---|---|
| Tunnels, landmarks, hills and sea were missing on the map (M), and the line with the keys covered a town. | Let the map read the same land and roads as the game, and keep a strip free for the keys. | `MapTests` |
| Sidewalks were painted over the streets of the towns on the map (M), because each road comes with its sidewalks after it. | Paint by kind: all ground first, then all roads. | `BentStreetTests.On_the_map_no_sidewalk_lies_over_a_road` |
| The route line takes the shortest way, not the fastest, so it leads over the hairpins. Still so. | Give roads a speed and search by time *(inferred)*. | `RouteTests` pins the shortest way: change it too |
| After a car turned around on a freeway, the route line still led back along the other side, 5 m away. | Being close to the line is not enough: look for a new way when the car drives against it. | `RouteTests.After_a_car_has_turned_around_in_an_opening_of_a_freeway_the_line_leads_the_way_it_drives` |

### The map on M

| What and why | Next time | Guarded by |
|---|---|---|
| A sign or name that has room beside a town on the whole land covers something once the map can be zoomed: a temple under the name of its town, icons in the middle of a street. | Place names and signs anew for each zoom. Look at a town, a road and the whole land. | `MapTests.Every_town_and_name_of_the_land_is_on_the_map_no_landmark_or_bridge_has_a_sign_and_nothing_covers_another` for the whole land; close by only pictures |
| Watase had 52 signs on the map: about 25 P signs, towers, torii, chicks and hammers that covered the town, and under the ring names such as "Emptyplot", "Greenhouse" and "Reedbank". Every `landmark` line of `city.txt` became a sign, a type without a drawing got the tower, and its name was the file name with a capital. A fresh agent that was shown the 22 signs without names could name 11. The user: "look at this garbage, what value does this have?" | **A sign is on the map only where the player can do something today:** a shop where something can be bought (the mod shops), a place where a quest starts or that the running quest names, and whatever else the game really lets them use (fuel, repair, paint). Car parks, towers, shrines, schools, factories, restaurants, workshops: no sign, until something can be done there. The town's name stays. The drawn streets, rails and water orient the player. Never two signs that overlap: at the zoom where they would, the less important one goes. So signs come from the spots of `talks/` that open a place or start a talk and whose `if` holds, and never from a building type; the spot's `action` line says what the player does there and is what the ring shows. The names of the land (a pass, a cape, a volcano) stay as text. A new sign is drawn as a plain pictogram and goes through the naming test of the `citycli` skill. | `MapTests.A_sign_stands_only_where_a_spot_waits_and_of_two_that_would_overlap_the_more_important_one_keeps_its_place`, `MapTests.Everything_that_a_spot_opens_and_a_talk_has_a_sign_that_looks_like_no_other_and_the_sheet_has_them_all`, `StoryTests.Mistakes_in_a_spot_that_opens_a_place` (no `action`: refused, also by `check`), and in the game `PictureTests.The_map_that_M_opens_has_a_sign_where_a_place_opens_or_a_talk_waits_and_none_for_a_landmark` |
| The map showed `lake Hebi` of `land.txt` in the middle of Watase, where one drives over grass: the map asked only where a lake is, and a town brings its own level ground over it. | Ask whether the ground of a town lies over the water before painting it (`MapWater.cs`). To have a lake in a town, leave it outside of its bounds or give the plan a canal. | `MapWaterTests` in `CityCli/Tests` |

### Performance

| What and why | Next time | Guarded by |
|---|---|---|
| Tenjin has the least room left. Its trees were the largest cost until hidden woods were skipped by group. Now it is mostly buildings. | Group everything by place, and skip a hidden group before looking at its parts. Plan simple far buildings before a larger city *(inferred)*. | `OcclusionTests`, and `--bench` with the limits in `FrameTimer.cs` |
| Low sun was the heaviest time of day, because far trees cast full shadows. | Measure at sunset too. Far trees cast simple shadows, and none where a mountain shades them. | `HillShadeTests` |
| The browser loaded slowly. It interprets LINQ and generic calls over structs. | Use plain loops in code that runs for every square of the land. | No test. `CityWeb/check.mjs` prints the time. |
| Each file of `Content/Land` began with the hash of the code that made it. Any branch that touched land code rewrote all 15, and two such branches met in 15 files that git can't merge, on most merges of a day. | A made file that is committed holds only its result. What it was made from goes into a text file beside it (`hashes.txt`, one line a file, merged by git with `merge=union`), with a hash of the file, so that a line and a file that don't belong together are found. | `KeptTests.Other_code_with_the_same_result_changes_a_line_of_text_and_no_file`, and `SameWorldTests.The_lands_files_are_those_of_this_code` for a merge that left them out of date |

## Keep

- **The layout as a whole**, built from large to small. The user loves it: ranges in the west, sea in the east, rivers between, and a reason for every town.
- **Variety between roads:** a pass with hairpins, a mountain tunnel, a big bridge, a coast road, a freeway.
- **Night,** above all a lit city seen from far away.
- **The water** as it moves now, blue-violet at sunset. The user wants another pass later.
- **The density of the woods** as it is now.
- **The playground and the off-road valley** as places in the world.
- **A land described in text.** `land.txt` can be changed by hand, and everything on it follows.

## Open ideas

- A world perhaps 20 times as large, with places the user designs.
- One really large city with tall buildings and streets that look grown, in place of small grids.
- Scenic routes between cities.
- Buildings modeled on real ones in Japan.
- A road to the off-road valley, which has none.
