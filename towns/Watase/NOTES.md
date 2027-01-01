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
