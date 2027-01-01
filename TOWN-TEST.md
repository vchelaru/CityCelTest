# Grown towns: results, plans and logs

| Town | Planned | First drive | Finished | Buildings | Twins: same model and colors within 60 m | Same model within 60 m | Most draws | The user's verdict |
|---|---|---|---|---|---|---|---|---|
| Sakura 桜町 | 2026-12-30 12:28 | | 16:33 | 1103 | 49 % | 92 % | 700 | "not good enough", 18:10 |
| Jokamachi 城下町 | 2026-12-31 07:32 | 08:08 | 09:22 | 295 | 0 % | 89 % | 516, and 643 where its second road meets Sakura | |
| Shinto 新都心 | 2026-12-31 12:03 | 13:10 | 14:06 | 1700 | 9 % | 85 % | 679, on Yunagi | "some good things, some bad things … an improvement" |
| Watase 渡瀬 | 2026-12-31 | 18:45 | | 4750 | 15 % | 96 % | 717, on Showa_dori | "the map looks great!" |

# Watase, the largest city

**Watase's layout stays as it is** (user, 1 January 2027): "Stop all work to fix watase layout from a design pov, this feedback is for the next town." The remarks below are lessons for the next town, and its rules are in the grow-town skill.

**The user's verdict after driving it (1 January 2027):** "The street organization is great. It feels organic, there is variety in the buildings. It seems to have lower density on the outside, more density on the inside. I like a lot of it." What they don't like: the marks listed below, the signs on the map, and "there isn't a huge downtown high skyscraper area that would usually be in the middle of a city. This is our biggest city yet, so if any city should have it, it's this one."

## What the user said when driving it (1 January 2027). Recorded only, not worked on

The marks are in `marks.txt` of the play folder; `citycli mark <number>` draws the view.

- **108, Hon_kaido at 633 left, seen from 50 m:** "look at this weird road how it's straight then unnecessarily curves probably to match the city layout, not sure". The rule about bends is in the grow-town skill. Not yet known: what the bend there was drawn for.

An old road from Sakura to Shinto met the old arm of the Tatsugawa here. Everything since then was added to it: 2.2 x 1.5 km, 3.5 times the area of Shinto.

The ages, in order: the old road with its inns, the river and the shrine; the railway and the quarter at its station; homes planned at once in the sixties; what filled the gaps later; a village in the east that the city reached.

One section is one file in `towns/Watase/`, for one agent. The streets in all of them are settled, and two sections meet only across a street of `city.txt`, so nobody waits for anybody. Build them in this order, by "One section" in the grow-town skill:

| | Section | What the driver finds | Recognizable place, with room to stop | Sends out | Needs | State |
|---|---|---|---|---|---|---|
| 1 | center | The station, towers and the avenue Ekimae | The square before the station | Parcels, letters | Lunches, goods for the stores | built |
| 2 | inns | Low wooden fronts in closed rows along Hon_kaido | The largest inn, where Hon_kaido meets Uo_kaido | Guests | Sake, fish | built |
| 3 | merchants | Storehouses and narrow lanes | A kimono store on Higashi_Ogawa | Rice, cloth | Dyed cloth | built |
| 4 | shrine | The shrine below its wooded hill, and its lanes | The shrine on Yamate | Charms | Offerings, flowers | finished |
| 5 | east | Shops on the way to the freeway, apartments behind | A large store with a car park on Showa_dori | Groceries | Vegetables from the village | built |
| 6 | village | Farmhouses on bent lanes, shops on Uo_kaido | A farm with its yard on Mura_michi | Vegetables | Tools | built |
| 7 | sixties | Wide even streets, all of one age | The school on Yamate | People to work | Groceries | built |
| 8 | craftsmen | Workshops with small yards | The dyer at the old arm of the river | Dyed cloth, tools | Rice | built |
| 9 | riverside | The first houses from Sakura, and the old river arm as a green strip | The green strip at Naka_bashi | | Parcels | built |
| 10 | south | Homes that end at the fields | The last house on Kashiwa | | Groceries | built |
| 11 | west | Small factories and homes between fields | A factory on Showa_dori | Goods for the freeway | Parts | built |
| 12 | between | Fields with a few houses between shrine and village | A farm stand on Nishi_Inari | Crops | | built |

What each should be. Nothing is above 3 floors outside center and east, except where it says so. The one building of each that people recognize may need a new type.

- **inns:** An old road that stayed narrow because nobody could widen it. Closed rows of dark wood, no two alike side by side, with lamps and curtains. Place: the largest inn at the fork of Hon_kaido and Uo_kaido, straight ahead for whoever comes from Shinto, with a small car park opposite. Avoid: glass fronts, gaps, trees on the street.
- **merchants:** They sold to the inns. Storehouses in the lanes, shop fronts on Higashi_Ogawa, the old bank on a corner. New houses between the old ones get more toward Ekimae. Place: the kimono store with its long curtain. Avoid: a row of storehouses only, they all look the same.
- **shrine:** Lanes that lead up to the wood. The shrine stands on Yamate with the hill behind it, and tea and sweets are sold on the last 100 m before it. Place: its gate, with room for cars. Avoid: modern homes in view of the gate, and anything on the hill, which lies outside the level ground.
- **east:** Where people with cars shop. Every front stands back behind its own car park, with a large sign at the road; 4 to 6 floors near the center, 2 at the freeway. Place: the large store, seen from the end of the ramp. Avoid: closed rows.
- **village:** Older than the railway. Farmhouses stand across the bends, with sheds, persimmon trees and vegetable beds between them; new homes only along Uo_kaido. Place: a farm with an open yard on Mura_michi. Avoid: straight rows and equal distances.
- **sixties:** One plan, one year. The same few homes again and again on purpose, each with another garden, and flats in rows along Yamate. Place: the school with its yard. Avoid: old houses, and more than one corner with shops.
- **craftsmen:** Workshops with open doors, small trucks, timber and barrels in the yards. Place: the dyer at the edge of the old river arm, with cloth hanging outside. Avoid: fine fronts as in merchants, and gardens.
- **riverside:** The first minute of the city from Sakura, so it promises more: few houses, the green strip, the towers behind it. Place: Naka_bashi, where the road crosses the strip, with room to stop. On the strip only reeds, a path and a bench. Avoid: large trees in front of the towers.
- **south:** Where the city ends today. Homes get fewer, then an empty plot with a sign, a greenhouse, fields. Place: the last house on Kashiwa, with the whole city behind it. Avoid: a street that stops for no reason.
- **west:** What nobody wants in the middle: a sawmill, a scrap yard, a depot, between fields and a few homes. Place: the factory with its chimney on Showa_dori, seen from the road to Shinto. Avoid: fronts as in the center.
- **between:** Fields that were never sold, with five to ten houses, a rented car park and a farm stand. Place: the stand on Nishi_Inari, with both old quarters in view. Avoid: filling it. Its lanes need `built=` of .2 or less.

Not as in the plan: one track has one station, so the second center in the east has none. The ground of a town is level, so the old arm of the river holds no water, and the hill stands just outside. One ramp leads in from Sakura; the other ways between the freeway and the city use crossings.

## Where the time went

Minutes are from the log below, unless it says otherwise.

| Section | Minutes | What took longest |
|---|---|---|
| center | not logged; at most 57 by commit times (inferred) | not logged |
| inns | 25 | Drives and looking at their sheets |
| merchants | 35 | Going back over lots: the row of storehouses |
| shrine | 32 | Going back over a lot: room for the bath, five tries. Then `review`, 2 to 3 minutes each time |
| east | 25 | `check`: four runs to find what a truck touched. Then positions read off the map |
| village | 30, and 10 later for farm and smith | Reading, about 15 minutes. Then the farm, three maps |
| sixties | 35 | `review`, three runs of 3 minutes |
| craftsmen | 25 | Five new models, half of the time |
| riverside | 40 | Going back over a landmark: the bed of the river arm on both sides of the road |
| south | 55 | not logged |
| west | 38 | `review`, 5.5 minutes |
| between | 30 | Drives and pictures |

**The largest cost over all sections was `review`:** two sections name it first and one second, because it took the whole town to learn which streets of one section are boring. Now `citycli review Watase/west --quick` names them in 11 s and with pictures in 20 s, where `review Watase` takes 57 to 66 s on the same computer. The minutes in the table come from computers that built other things too.

## Log

- The sketch tool drew the map after four rounds with remarks. Each round was 1 to 2 hours of changing the tool, and seconds of drawing.
- From the agreed map to a city that `check` accepts took 14 runs of `check`, 10 to 48 s each. By hand: the points of 12 streets, where the sections end, which streets stay empty.
- `check` found late, only with the land: a freeway that begins inside the level ground, a street of 7 m that no road over the land may join, a delivery truck at the end of an avenue.
- Only tests found that the big bridge of Wangan had sunk to 2 m above the sea, and that a click on the map was slow.
- `check` didn't find: 15 M triangles, 5 M over the limit. Row houses, homes and storehouses have no far models. The same happened in Shinto.
- A drive said HIT without what. It names it now.
- The most time went into the map, with its four rounds, and then into what only drives and tests found: triangles, the bridge, the clicks. `check` should count triangles in its estimate, as issue 54 wants.
- Center: 10 runs of `check`, 4 drives, and a station of its own. The plan left no room behind the sidewalk, since the rails run 11 m from it, so the car park went into the square. Rows of large trees on the avenue hid all its towers, and only the drive showed it: trees on both sides suit low streets.
- shrine, 32 minutes. The most went into finding room for a bath of 24 m (five tries: `check` gives the free length of a street, and a bend or the houses of a side street make it shorter), then into `review`, which takes 2 to 3 minutes each time and is the only one that names dull streets. The tools didn't tell that a tree and a house hid half of the shrine's gate from its street, or that `area park` plants no wood in a town with `trees=.15`.
- inns, 25 minutes. Drives and looking at their sheets took the most. The tools didn't tell that on a shared street the section whose name comes first decides: Hon_kaido, Uo_kaido and Higashi_Kitano south of y -400 get their houses from craftsmen, except for ordered lots.
  - The largest inn is the landmark `grandinn`, set back behind a court, so that its gable is in view from 45 m. Uo_kaido bends, so it first shows about 60 m before the end.
  - Models name no town: `name=` at the end of a lot or landmark line writes the sign of an inn, bath, workshop or school (`name` in `buildings/<type>.txt`).

- east, 31 December, 25 minutes: from the ramp the filling station and the family restaurant on Showa_higashi, the supermarket with its car park on Showa_dori at 1560 left, shops under billboards along the wide road, the shopping streets Yoshino, Tokiwa and Miyuki, flats on the quiet streets with a bath on Higashi_Sakura, a small park and a rented lot on Suzuki. Places: `east_store`, `east_gasstand`, `east_bath`.
  - The store is the `supermarket` now, `landmark supermarket on Showa_dori at 1560 left`, in place of a `depato` and a separate car park. Its windows are lit at night and no pole stands in its way in. It adds 44 draws where the view was over the limit already: Higashi_Hon at 24 back had about 735 with the `depato` and has 779 now, 7.6 M triangles; on Showa_dori past the store 435.
  - Cost the most: a delivery truck that touched "shop" at the end of Higashi_Azuma, four runs of `check` to find that it meant the goods of the house across Uo_kaido (issue 65), and reading positions along Showa_dori off the map, 100 m wrong the first time.
  - The tools didn't tell: `check Watase/east` lists free lengths only for the section's own streets, though its store stands on a shared one. `compare out/before Watase/east` counts 405 changes outside its streets and lists none; without the section it shows them on Uo_kaido, Showa_dori, Bypass and Higashi_Kaji, and 3 each on a few streets of neighbors. Which kinds add draws in a view, no tool says: Showa_dori at 1757 looking west had 701 draws before and has 707 to 713 now, 782 at night; triangles there went from 14.0 M to 12.6 M.
  - The ramp from the freeway joins Showa_higashi at 740 heading west, so the filling station and the restaurant at 775 and 845 north are seen across the road from the ramp and then lie behind the driver. They face those who leave the city.
- west, 31 December, 38 minutes: the factory at the corner of Showa_dori, seen over the field from Shinto, the depot and the truck drivers' restaurant after it, the sawmill on Higashi_Ota, the scrap yard on Nishi_Maruta, the workers' flats on Nishi_Kashiwa, a haulier on Hama, a shrine between the fields on Midori. Places: `west_factory`, `west_depot`, `west_diner`, `west_gasstand`, `west_sawmill`, `west_scrapyard`, `west_flats`, `west_shrine`, `west_doctor`.
  - The factory is the landmark `factory`, on Showa_dori at 64 right, on the inner side of a bend. The far end of Higashi_Shimizu moved 10 m east to make room for its 31 m of depth. The car park across from it stays.
  - The scrap yard is a `yard`, so it shows containers instead of scrap.
  - Cost the most: `review`, 5.5 minutes while others built too.
  - The tools didn't tell: how much longer a lot gets on the inner side of a bend before it is ordered (a front of 16 m took 22 m). `check Watase/west` gives the repeats of the section alone (0 %), `check Watase` only those of the whole town.
- merchants, 31 December, 35 minutes: shops of black and white plaster under gray tiles, so that nobody takes it for Jokamachi. The kimono store across the end of Renge with its car park on Ogawa, the storehouses on Minato with their owner's house between them, a brewery at the end of Nishiki and one on Tomoe, a bath on Hashiba, the doctor on Fuji, the bank on the corner of Ekimae. Places: `merchants_kimono`, `merchants_brewery`, `merchants_storehouse`.
  - The kimono store is the type `kimono`, one lot at 128.5 right on Higashi_Ogawa. Its entrance is straight ahead for whoever comes down Renge.
  - Cost the most: the row of storehouses. All `kura` looked like one house copied, a mixed `area` left only single ones, since `varied` never puts two alike side by side. Groups of two and three are ordered now.
  - Draws: at most 631 on the drives in and through. Two long views elsewhere were over 700 before and have 20 to 24 more now: Nishi_Zaimoku at 95 back 782, Showa_dori at 1690 back 765. Fewer kinds on Ekimae and Showa_dori changed nothing there.
  - The tools didn't tell: the twins were at 6 % while that row looked bad. `review --quick` leaves out the boring streets without saying so.

- riverside, 31 December, 40 minutes: the filling station before the first houses, then Dote, and from its corner the towers over the strip for the whole of Naka_bashi, with nothing built on its eastern side. The river shrine, an inn under cherries on Dote, a bath on Nishi_Nagai. Places: `riverside_strip`, `riverside_ferryman`, `riverside_gasstand`, `riverside_store`, `riverside_shrine`, `riverside_inn`, `riverside_bath`, `riverside_last_house`. In from Sakura: something new at least every 9 s, at most 656 draws, 683 at night.
  - The strip is the landmark `reedbank`: reeds that cars drive through, a path, a bench, a place to stop. Two that look at each other from two streets about 150 m apart meet with their ends. Its left side has the place to stop.
  - Cost the most: lining up the bed on both sides of the road. A landmark 64 m deep on the inside of a bend runs into its own street.
  - The tools didn't tell: an open side needs `area park ... built=0`. With `area houses ... built=0` a farm came into the gap, in the middle of the view. `trees=0` on it keeps single trees out of the view.
  - For south: the fronts of Kawara are left to it. The boxes here stop before them in steps.
- village, 31 December, 30 minutes: older shops on Uo_kaido from Sugi to the Bypass, the old street Hiyoshi with a brewery at Yoshino, Kobiki under cherries to the shrine and its grove at the end, the one car park at Kobiki 42, farmhouses out of line with yards, sheds and small trucks on the lanes, fields where Takeya, Ogawa and Nishi_Yoko end, and the farm on Mura_michi at 192 right. Places: `village_farm`, `village_shrine`, `village_smith`. 242 buildings, were 301; twins 0 %, were 27 %; the same model within 60 m 91 %, was 100 %; about 459 draws at most by `check`, 428 and 4.3 M triangles in the drives.
  - The farm is ordered now: `lot on Mura_michi centered at 192 right = farm` (issue 68), with house, storehouse, shed and yard. At 188 `check` said that Sugi lies within its 20 m and named 189.5. `village_farm` moved to 192.
  - Cost the most: reading (about 15 minutes), then the farm, three maps to learn that no line makes one.
  - The tools didn't tell: which buildings carry a name of another town. The `workshop` says 桜町製作所 on its front, so the village has none. `drive` from Uo_kaido into Sugi touches a car of the traffic that waits at the line, every time, and `check` has no mistake there (issue 69). `compare out/before Watase/village` counts 108 changes outside its streets: on Uo_kaido, Mura_michi and the Bypass beside it, and 4 at the end of Yaoya. `drive --plan out/before/city.txt` printed nothing in 8 minutes, so the triangles before are not measured.
  - The smith: a `kajiya` on Sugi at 72 right, across the end of Bancho, so that it shows all the way down that lane. Place: `village_smith`. 10 minutes for farm and smith.
- craftsmen, 31 December, 25 minutes, half of it on five new models: the gate at the edge of the city, the timber yard `zaimokuya` straight ahead in the bend of Hon_kaido, the dyer `somemonoya` across the end of Nishi_Nunoya, a brewery and a smith at the ends of Nishi_Motomachi and Nishi_Nando. `okeya`, `kajiya` and `tateguya` are one open workshop in three variants, for any `homes=craft`. Places: `craftsmen_timber`, `craftsmen_dyer`, `craftsmen_brewer`, `craftsmen_smith`.
  - Whatever closes a street is seen from all of it, so each street inside ends at what its people make.
  - Two rows of cloth at two heights looked like colored squares. Long strips of one color, all from one height, read as cloth.
  - The area's deepest kind decides how much room a corner has: `okeya` near Higashi_Kitano left the inn there 40 cm short. `check Watase/craftsmen` only said "1 outside of it"; `check Watase` names it.
- between, 31 December, 30 minutes: the farm stand on Nishi_Inari with a car park opposite, cherry trees on Kitano before it, farms alone in their fields, rice stores on Tenma, a packing shed across the end of Sanno, a workshop on Yaoya, a few houses toward the shrine. Places: `between_stand`, `between_packing`, `between_workshop`.
  - About 30 houses, farms included, on 500 x 350 m. The plan said five to ten, but even so one drive had 22 s with nothing new, until the packing shed closed it.
  - Draws, before and after: Yaoya at 190 back 769 and 762, the drive along Tenma 687 and 720. Both look at the towers.
  - Cost the most: drives and pictures. The tools didn't tell that a patch without an `area` got modern houses, or that every `warehouse` has the sign of a harbor.

- sixties, 31 December, 35 minutes: the school with its yard on Yamate at 182 left, across the end of Edo, with a car park beside it; flats in rows along Yamate; the food store of the quarter (`supermarket`) on Hachiman at the corner of Kita_machi, with the one corner of shops around that crossing; cherry trees and a small park on Sakura; a mast at the end of Kita_machi that the whole street drives toward; a small shrine at the fields of Wakaba; rented car parks on Edo, Kiku and Hagi. Homes are `homes=suburb`, with larger plots in Wakaba and narrow homes along Kita_machi. Places: `sixties_school`, `sixties_store`.
  - Numbers: no mistakes, no hit on 9 drives, 3 % twins (95 % have the same model near, which is the idea here). Draws as `check` estimates them for the section: 488 before, 580 now, at Nishi_Wakaba 413; the drives had at most 562 draws and 5.5 M triangles.
  - Cost the most: `review`, 3 minutes each time and the only tool that names the dull streets, run three times. Six of the section's streets were dull for 16 to 29 s, because homes of one kind are never new to the count. Still over 20 s: the north end of Kita_machi (23 s) and Hagi (26 s, the drive keeps to 20 km/h there and I don't know why).
  - The tools didn't tell: `name=` on the school needs a lettering model, so Blender; this computer has none, and the school says only 小学校. On a computer with Blender: `landmark school on Yamate at 182 left name=渡瀬北小学校`. `review --quick` leaves the list of dull streets of the last full run in `out/review/Watase_wrong.txt`, as if they were still so. A car park ordered in the middle of Hagi didn't shorten its dull stretch, and the drive doesn't say what it counted. A farm with a `machiya` and a `kura` came by itself on Nishi_Wakaba at 160 left, where the town thins out: an old house in a quarter that should have none.
  - The mast is higher than 3 floors, which the plan allows nowhere outside center and east. It is the only thing that shows from far where the section lies.
- south, 31 December, 55 minutes: a bath across the end of Komeya, a doctor on Teppo, workshops and old houses on Koyama and Kawara, a landowner's house and storehouse on Kaji, cherry trees on Yanagi, then greenhouses, plots for sale and fields, and the last house on Kashiwa. The four open ends have a railing. Places: `south_last_house`, `south_greenhouse`, `south_landowner`, `south_bath`, `south_doctor`. New models: `greenhouse` and `emptyplot`, whose open front leaves room to turn a car.
  - Numbers: no mistakes, twins 1 %. At most 679 draws on the section's own routes; Nishi_Zaimoku at 105 back had 790 until a row of homes hid the city from there.
  - Left: in from Wangan 718 draws, on Showa_dori at 1661 back. Dull for 15 to 17 s: Kaji, Koyama, Hinode, Teppo, Komeya.
  - Left: `drive "Watase.Kashiwa at 330" --from "Watase.Showa_dori at 1500 back"` touches a car of the traffic in Kashiwa at 0:30, every time, and didn't before this section. It looks like issue 69; the cause isn't found.
  - The tools didn't tell: ordered low lots on a straight street count as one surprise when they are all in view at once. Spread them out.

# Shinto, the big city

## What the user said when driving it (1 January 2027). Recorded only, not worked on

The marks are in `marks.txt` of the play folder; `citycli mark <number>` draws the view.

- **104, Nishi_dori at -358 west:** a tower (`pencil`) beside a grass field. "Why does a city START with huge buildings. The reason huge buildings exist is to fill density because land is valuable. If it were so valuable, why would there be a literal grass field next to it?" The rule is in the grow-town skill.
- **106, Chuo_dori at 142 left, seen from 28.5 m:** "wtf is this pole doing in the middle of the town?" The mark hit the road beside it, so it doesn't say what the pole is.
- **107, the old road Furumichi_nishi at 643 toward Shinto, seen from 66 m:** "streets shouldn't unnecessarily wind like this. They would never in the real world". The rule is in the grow-town skill.

The one idea: a road on columns runs through the middle of the city between the signs, from one arriving road to the other, and the radio tower stands at its end. It is a route of its own, highest above the great crossing.

In ten seconds the driver sees fronts of 8 floors and more without a gap, six lanes that bend out of sight, and a road overhead. Tenjin is a hill with one straight avenue, and the old Shinto was four blocks.

| Section | Purpose | Its streets | Recognizable place, with room to stop | Sends out | Needs |
|---|---|---|---|---|---|
| Station side (Ekimae) | Trains, department stores | One wide street | The station where the avenue ends | Parcels from the train, passengers | Everything for the stores |
| Offices | Work by day | A strict grid of 120 m under trees | The ginkgo street, Hibiya_dori | Letters, papers | Lunches |
| Amusement | Shops, restaurants, cinemas | Run together toward the crossing, with lanes between | The great crossing below the road overhead | Guests to drive home, lunches | Fish, vegetables |
| Market | Wholesale halls and workshops | Long, straight and parallel | Its car parks on Uogashi | Fish, vegetables, tools | The catch from Minato, crops from Sakura |
| Homes | Where the people of the city live | Crooked lanes that end at each other | The shrine on Ido, and the rented lot on Ura | People to work | Groceries, parcels |

Through traffic: Kita and Aozora arrive on Nishi_dori and Asahi on Higashi_dori, and the road overhead joins the two. Yunagi arrives on the main avenue, and the old road Furumichi in the market. The trains stop at the northern end of the avenue and cross no street.

## What the user said is bad, and what the plan says

- **Too much of a grid, Japan isn't like that.** 63 % of the street length runs in one direction or square to it, 20 % in Sakura. The plan asked for "a strict grid" and "long, straight and parallel".
- **Long, boring, straight roads.** 51 % of the street length is in straight runs of more than 250 m, the longest 770 m.
- **The road overhead mirrors the avenue below, so it is pointless.** 66 % of it lies within 25 m of a street that runs the same way.
- **Its ramp begins at an intersection, which is weird.** A real one leaves the side of a road and joins another in a lane of its own.

No tool measured any of this: they only said whether the streets can be driven.

## Log

- 12:03 to 14:06, and the plan on level ground before that. Waiting for commands took more than half of it: drives 48 minutes, `check`, `map` and `compare` 32, tests 18, pictures 14, builds 12, with the plan before 12:03 in these numbers.
- Angles, crossings and "too close beside" came one after another from `check`, each round 30 to 60 s.
- The estimate of draws was right within 50. Triangles were 15 M at the first drive in, and `check` said nothing about them: shop fronts, narrow houses and signs had no far models.
- Drives found what `check` and pictures didn't: three red lights within 75 m on one way in, and a tree in the ramp.
- Freeway meters count from the hub that the plan names first. Two pictures of ways in were taken at the wrong end of the road.

# Jokamachi, the castle town

Three sections in `towns/Jokamachi/`, on streets of 50 to 200 m that end at a house of another street. The castle (`Castle.cs`, `stands castle` in `land.txt`) stands 800 m north, and the long streets run toward it.

| Section | Purpose | Recognizable place, with room to stop | Sends out | Needs |
|---|---|---|---|---|
| Merchants | Shops and inns | The old bank where Ote ends, with the car park on Ote | Rice, kimono | Sake, dyed cloth |
| Samurai | Houses with gardens, the shrine | The shrine on Yagura | Tea, letters | Rice, offerings |
| Craftsmen | Smiths, dyers, brewers by the lake | The lake shore on Hama, with its car park | Sake, dyed cloth, tools | Rice |

First deliveries: rice from Kome to a brewery on Bizen, sake from there to the inn on Naka, dyed cloth from Aoya to Gofuku, offerings from Honmachi to the shrine.

## Log

- `check` 10 to 14 s, `map` 10 s, 9 pictures 60 s, a drive of 2:30 about 2 minutes, a new building type 1 to 2 minutes with its pictures.
- The first plan took 25 minutes. Turning the streets to the castle, new fronts and three versions of the road in took the rest.
- 07:32 to 09:23 is 1:51. From 08:52 on, half an hour went into faults that `check` doesn't report and tests do (issue 36). Run the map tests as soon as the roads are laid.
- The castle was in none of the first 11 pictures through town. It shows now because it stands where the streets point and is twice the real size.
- Four plain new fronts did more against repetition than colors: with 0 % twins, a row of one model in many colors still looked alike.
- A script gave each lot its kind and colors: another kind when its neighbor has the same one, other colors when a house within 60 m has them. `varied` on the hub line does that now, and the 134 lines of the script are gone: 0 % twins, and no pair of the same kind side by side where the script left three.

# Sakura as a grown town: plan and log

A test on one town. The other towns stay exactly as they are. Each phase ends with something the user looks at, and what we learn goes into the log below. Rules that hold for every map go to `MAP-LEARNINGS.md`.

## The goal

Towns stop being square grids. Sakura gets larger, with streets that bend, a dense center that thins out along the roads, and more roads that lead out. Each section can be changed without touching the others.

## Phases

1. **Map from above.** A sketch to agree on. Draft 1: `pictures/`, topic towns.
2. **One bent street**, on made-up ground: an angled crossing, turned houses, a car that hits them where they are, and traffic that follows. This is the risky part.
3. **Sections in files of their own.** The streets between sections are shared, and everything else belongs to one section.
4. **The center.** Drive it before going on.
5. **The other sections**, one at a time.
6. **The roads out**, with houses that thin out into fields.
7. **Judge it** with `citycli drive` at 40 km/h, by day and at night, and decide whether other towns follow.

## What each section is for

The user wants every section to have its own purpose, and test deliveries between them. Only deliveries for now. The purposes below are a first proposal.

| Section | Purpose | Sends out | Needs |
|---|---|---|---|
| 1 Center | Station and shopping street | Parcels from the train, flowers | Food for the shops |
| 2 Shrine side | Shrine, old houses, craftspeople | Handmade things | Flowers, tea |
| 3 North side | Farms toward the river | Vegetables, rice | Tools, parts |
| 4 West side | School and family homes | Children's forgotten things | Lunches, books |
| 5 South side | Workshops, garage, sawmill | Repaired things, wood | Parts from the train |
| 6 East side | Roadside shops, on the way to the coast | Fish | Vegetables, wood |

First test deliveries, which together cross every section:

1. Vegetables from the farms (3) to the shopping street (1), past the shrine side.
2. Parts from the station (1) to the garage (5).
3. Wood from the sawmill (5) to the shrine (2), past the east side.
4. Lunches from the shopping street (1) to the school (4).

So every section gets one place that people recognize from the road and that shows its purpose, with room to stop a car beside it. Phase 7 also drives these deliveries.

## Streets of draft 1

The sketch, in coordinates of the whole land. The streets as they are now stand in `city.txt` and `towns/Sakura/`; a smooth line runs through the points.

```
main   Ekimae      2900,-1003 3050,-1012 3180,-995 3300,-985 3400,-990 3490,-975 3600,-935 3700,-905 3800,-860
street Old_road    3270,-30 3285,-150 3300,-270 3325,-400 3300,-520 3335,-640 3390,-740 3385,-850 3400,-990 3440,-1100 3510,-1210 3590,-1330 3700,-1450 3850,-1560 4080,-1650
street Shotengai   3240,-990 3255,-900 3310,-820 3390,-740
street River_road  2980,-490 3120,-410 3325,-400 3480,-370 3620,-385 3720,-460
street East_loop   3385,-850 3480,-830 3570,-850 3600,-935
lane   Shrine_lane 3335,-640 3430,-620 3510,-660 3480,-740 3480,-830
lane   -           3510,-660 3620,-610 3680,-530 3720,-460
street West_side   3310,-820 3200,-780 3110,-700 3090,-590 3120,-410
lane   -           3200,-780 3130,-860 3110,-1005
street South_road  3180,-995 3170,-1110 3090,-1230 3000,-1380 2900,-1520 2780,-1690
street South_arc   3170,-1110 3290,-1130 3440,-1100 3560,-1090 3640,-1010 3600,-935
lane   -           3290,-1130 3310,-1240 3400,-1290 3510,-1210
lane   -           3255,-900 3320,-905 3388,-900
lane   -           3310,-820 3385,-850
lane   -           3320,-905 3300,-985
```

## The user's verdict after playing it

Not good enough, and probably nowhere near final. Sakura stays as it is for now, as a test to learn from.

- Long curved roads are boring.
- The long ways into town are boring too, and just straight.
- The same buildings come again and again.

So a bend by itself doesn't make a road interesting. We judged the town from above and by single pictures, which hide how long nothing new happens. The next version has to solve these three before it grows.

Why buildings repeat, counted in the finished town of 1103 buildings:

- Few models: 299 houses share 2, 165 townhouses share 1, 162 old wooden houses share 3. In all, 43 models, or 184 with their colors.
- Half of the buildings have a twin of the same model and color within 60 m, and 92 % have one of the same model.
- Each lot is drawn at random by itself. Nothing looks at the other side of the street or at what is in view (`Fill` and `Mixed` in `CityGen/CityBuilder.cs`).
- Every model in view costs a draw of its own, and the town is already at the limit of 700. So more variety first needs a cheaper way to draw it.

## Log

### What works

- A new straight street is one line in `city.txt`. Four edited lines gave Sakura a new block; `check` took 12 s and `map` 3 s.
- Buildings, parked cars, poles and crossings follow by themselves.
- In that trial, new buildings appeared along the new streets and otherwise only those on the street they joined changed.
- Sakura has room: level plain on all sides, and a river 700 m to the north.

### What doesn't

- Slopes, decks and canals need streets straight along x or y. `check` says so.
- Two crossings on a main road about 25 m apart leave part of the town without traffic, and `check` doesn't say so (issue 13). Look at `map <hub> --lanes`.
- Positions along a bent street shift when an earlier point of it changes.
- Cars parked on both sides of a narrow street leave a squeeze to drive through. Towns that thin out park on one side at a time.
- Freeways begin at the ends of main roads, so a longer main road means moving the freeway's end too.

### Phase 2, the bent street

- A bent street is one line: `road Magari street 50,0 -> 52,45 -> 80,95 -> 135,120`. `Tests/bent_town.txt` has bends both ways, T crossings and full crossings at an angle.
- `Curve` and `Strip` from the freeways carry the surface and the lines. Lots, crossings, curbs, collision, lanes and walkways each needed work, since all of them counted on straight streets.
- On the inside of a bend the backs of the lots come together, so lots are measured where they are closest (`Measure` in `CityBuilder.cs`).
- Turns at a crossing were the hardest part: cars cut the curb until the turn began at the crossing instead of the stop line.
- 60 random bent towns found no overlaps and no lane off the road. `check` refused 19 of them, mostly for streets that met at under 40 degrees.
- Times: `check` 1 s, `map` 2 s, six pictures 7 s, a drive with 18 pictures 10 s, the tests of the bent town 1 s.

### Phase 2, the freeway on a bent road

- The end of a bent or angled road is `ahead` (its last point) or `back` (its first): `freeway Wangan 湾岸線 Sakura.Ekimae ahead -> Minato.Kaigan south`. In `land.txt` nothing changes.
- `Tests/bent_freeway.txt` has two towns joined in a loop, with one end of a main road where a street crosses at an angle.
- `FreewayEnd.Place` in `CityGen/Region.cs` says where a freeway begins and which way. The surface, railings, lanes and maps all follow it.
- The freeway leaves in the direction of the road's last meters, and needs a radius of 250 m from there. Turn the end of the main road toward where the freeway goes before laying it.
- Tried with the real town and not kept: Ekimae as `0,0 -> 60,-6 -> 130,-6 -> 190,8`, both freeways on it (`ahead` and `back`). Shotengai and Higashi have to end on the new line, and the station's side becomes `right`. `check` then writes `road_Wangan.bin` and `road_Yunagi.bin` in `Content/Land` again, which belong in the commit.
- On a land, the sky showed through a strip up to half a meter wide around a town with bent streets. The flat pictures didn't show it, so look at a town on its land too.

### Phase 3, sections

- A section is a file, `towns/<hub>/<section>.txt`. The top of `city.txt` explains it.
- Most shops of the center stand on shared streets, so work on the center also changes those.
- `drawn.txt` still knows the old streets, so a straight new street with an old name gets the old lengths.
- Times for the whole draft with 1627 buildings: `check` 4 s, `map` 9 s, four pictures 17 s, a drive of 90 s 14 s.

### The station

- It stands on Ekimae at 625, just east of Old_road. One line, `railway`, leads its rails over South_road, Ekiminami, Old_road and South_arc, and `Tests/RailwayTests.cs` guards the rules.
- The rails run on behind houses and trees at both ends. No end can be seen from the outer crossings, so there are no buffer stops.
- The rails lie as low as the road, so a car feels nothing: 0.6 cm on its springs at 40 km/h.
- Slow: the points of the railway took several tries, because the first ones bent too tightly beside the station.
- Old_road's crossing is 27 m from the middle of Ekimae, so cars that wait at the light can stand on the rails.

### Density and the insides of blocks

- One line thins out the whole town: `center 45,110 dense=130 reach=820`. The hamlet in the north and the shrine side have a small one of their own. 1627 buildings became 1046, the station included.
- Gaps, fields, farms, yards and the end of the sidewalk come from code (`CityGen/Density.cs`). The eight lanes with a second row are written in the sections.
- Single missing houses looked like mistakes. A side of a street is now built or left open in lengths of about 34 m.
- Fields in a grid looked laid out. Groups of them now lie at different angles, in uneven rows.
- People still walk beside the road where the sidewalk has ended (issue 20).
- Times: `check` 4.3 s of processor time, 3.6 s before; `map` 7 s, as before; a drive with 25 pictures about 25 s.

### On the real land

- The town stands in `city.txt` in place of the old one. Other towns, their roads and the rivers came out byte for byte the same. Only the freeways to Minato (its first 1300 m) and to Shinto (its first 450 m) run differently.
- Height 6, between the natural 9 in the south-west and 0.6 in the north-east. The level ground ends before the river, with a slope of 80 m.
- Ekimae got longer at both ends, up to the edge of the level ground, so the freeways begin outside the houses. Everything on it moved by 161 m, because the new first point comes before the old one.
- Old_road ends 100 m before the river in the north. The sketch went on beyond it.
- What pointed at the old streets: 63 places and the bench route in `CityRuns.cs`, examples in the help and the skill, four tests that knew only straight streets. The player's start, the quests and `marks.txt` had nothing there.
- Slow: finding that the land walled off two streets, and finding why traffic crawled.
- Dull: the hamlet in the north, where many houses look alike.
- Lanes of two sections end 4 m apart on East_loop. A car that waited there and one that crossed in front of it stopped each other for over a minute. A car now waits farther back where that happens (`Crossing.Clears`).

### Arrival, heights, the south and the corners

Made before the user played it, so the verdict above counts for this too.

- The way in from Shinto has a gate (`gate`), a filling station, a restaurant with parking, shops and 126 m of cherry trees. Trees along the whole way hid everything else.
- `highest 62,25 floors=9 reach=300` gathers the tall houses around the station. Offices and lit signs that were ordered there show from every road.
- Two lanes along the rails and one through the eastern lawn, with workshops, bicycle and car parking.
- Angled corners get a shop on the side wall, and paving, machines, a tree or a small shrine in the triangle (`CityGen/Corners.cs`).
- The limits cost variety: to stay under 700 draws, shop signs use 6 words of 16 and shops 6 heights of 8. Every other word or height is one more model to draw, and from the end of Ekimae most of the town is in view.
- Of 1103 buildings, 49 % have one with the same model and colors within 60 m, and 92 % one with the same model.
- Slow: finding what goes over the limits, since only a recorded drive says it.

### Phase 6, the roads out

- Three roads with one lane each way: `Renshu` to the playground, `Kojima` along the lagoon to the shrine island, `Furumichi` past two lakes to Shinto. A road over the land can now begin at the end of a `street`.
- Works: the bent bridge with the island coming into view, the torii in a grove ahead of a bend, the cherry row, and the stream beside the road.
- Dull: `Furumichi` from 400 to 1350 m, where only the lake and one grove show. A bend alone gives the driver nothing.
- A dead end on the island made cars wait over a minute to turn around. A small loop of streets fixed it.
- Old lakes lay 8 m above the plain behind dykes, so no road could look at them. Two were lowered.

### Can be reused

- `Curve` and `Strip`, which carry the freeways, already draw roads and lines along a bend.
