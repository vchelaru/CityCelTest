# Notes to WORLD.md

## What the map breaks today

Counted on 31 December 2026 in the finished map (commit ceea3ed), with a throwaway program that read the same layout as the game. "Seen" means also looked at in pictures.

| Fault | How often | Cause |
|---|---|---|
| Homes with no place for a car (seen) | 1,057 of 1,323. 264 are `townhouse`, which has a shut garage front on every copy, and two are farms in Sakura with a truck in the yard | `PlaceBuilding` in `CityGen/CityBuilder.cs`: lots are as wide as the house, 9 to 11 m, and closed by a wall |
| Homes with no parking lot within 150 m | 733 of 1,323: half of Sakura (336 of 668), and all homes in Midori, Teramachi, Yunohana and Minato | Lots come only from gaps (`Density.cs`) or `landmark carpark` |
| Farms and hamlets on the open land with nothing leading there (seen) | 11 of 11, from 17 to 142 m from the middle of the road | `Stand` in `CityGen/RegionBuilder.cs` puts down buildings only. 3 of 11 also face away from the road by more than 50 degrees |
| Teahouses and shrines on the land without a path or a place to stop | 8 of 8 | the same |
| A farm behind a guard rail (seen) | 1: 2118,-2217 on Minami | rails follow the ground, and nothing asks for a gap |
| Road bridges over no water and no drop of 6 m (seen: 4) | 16 of 46: Asahi 6, Tatsumi 5, Yamate 3, Nishi 2 | `River` in `CityGen/LandRoads.cs` asks `Land.Ground`, which gives water in small ravines. They are drawn dry |
| A whole scene that no road reaches (seen) | 1: the valley at Yatsuda, with a farm, tracks and a wooden bridge. The nearest road is 285 m from the farm | `Countryside.cs` was built as a place to test driving |
| Roads between towns without any junction | 13 of 13, 57 km | `freeway` lines join two ends of streets, nothing else |
| Two roads for the same trip | Shiromi and Minami (1.1 and 1.2 km). Nishi and Yamate also run within 250 m of each other for 2.4 km | `city.txt`, `land.txt` |
| Four lanes between small towns | Asahi, Kita, Yamate, Nishi: 25 km. Midori and Yunohana have about 130 buildings each | `lanes=2` in `land.txt`, set because narrow roads felt dangerous |
| Streets that end at nothing (seen: 2) | 3: River_road and Tanbo_michi in Sakura, Sando on Shima. Tanbo_michi exists so that cars can turn | `towns/Sakura/`, `city.txt` |
| A town street with curbs and poles but no house (seen) | Minami_michi in Sakura, 180 m | `towns/Sakura/south.txt` |
| Old quarters with wide streets (seen) | Jokamachi: all 291 buildings stand on streets of 11.8 m with their sidewalks | `Road.Half` and `Road.Walk` in `CityGen/Plan.cs`; it has no lanes |
| Convenience stores without parking | 8 of 8 | their lot is 12.8 by 9 m |
| Through traffic along the shopping street | Sakura: the freeways from Shinto and Minato both end in Ekimae, the station's street | `city.txt` |
| Offices without homes | Shinto and Tenjin: no house or apartment among 664 buildings | `area downtown` |

Buildings on slopes: in Tenjin, 163 of 568 stand on ground that differs by over 1 m under them, 4.2 m at worst. They have doors at the street, so this is only a matter of looks.

No building of a town, and nothing that `stands` on the land, is within 130 m of a road bridge. The house beside a bridge that the user saw is therefore probably the valley farm, 60 m past the wooden bridge. In Tenjin, 12 tall buildings stand within 16 m of the canal, all on streets. Not confirmed until the user's mark is read.

### Traffic (read in the code)

- 45 % of trips go to another town (`far_trips` in `traffic.txt`), one or two roads away. Each road out is as likely as the next, so Shima with 13 buildings draws as many as Minato with 93 (`NewTrip` in `Traffic/Cars.cs`).
- The goal is a random free space at the curb, out of 452 in all towns. No car goes to a parking lot, a shop or a home.
- A car stays 20 to 90 seconds, then takes another random trip. The hour changes nothing.

## Streets of ten real districts

For WORLD.md 28 and 29. Measured on 1 x 1 km each, on all streets that cars may use in OpenStreetMap (© OpenStreetMap contributors, read through Overpass in December 2026). Only these numbers are kept.

| District | In one grid direction | In views over 250 m | Longest view | T-junctions | Blocks: a quarter, half and three quarters are smaller than |
|---|---|---|---|---|---|
| Shibuya | 22 % | 16 % | 757 m | 74 % | 0.25, 0.47, 0.78 ha |
| Aobadai, suburb | 24 % | 25 % | 530 m | 74 % | 0.36, 0.72, 1.01 ha |
| Yanaka, old Tokyo | 27 % | 15 % | 573 m | 73 % | 0.21, 0.31, 1.13 ha |
| Shinjuku | 33 % | 24 % | 684 m | 66 % | 0.21, 0.30, 0.48 ha |
| Setagaya, suburb | 38 % | 33 % | 607 m | 56 % | 0.27, 0.45, 0.65 ha |
| Kanazawa, castle town | 47 % | 33 % | 599 m | 73 % | 0.20, 0.63, 1.51 ha |
| Takayama, old town | 50 % | 60 % | 983 m | 50 % | 0.52, 0.70, 0.89 ha |
| Chichibu | 53 % | 43 % | 628 m | 61 % | 0.35, 0.76, 1.11 ha |
| Hirosaki, planned | 70 % | 49 % | 862 m | 75 % | 0.58, 0.93, 1.63 ha |
| Namba, planned | 84 % | 69 % | 986 m | 48 % | 0.30, 0.55, 0.82 ha |

- So no grid is not the rule in Japan: planned centers are grids, and every district has views over 500 m. Our limits are stricter on purpose.
- A view ends where the line leaves the street. Widths are guessed from the kind of street in OpenStreetMap: 9.4, 5.9 and 3.5 m from the middle to the houses.
- The share of long views counts every meter that lies in one. `TownShape` counts runs that don't overlap, which gives a little less.

## Sources

| Fact | Rules | Source |
|---|---|---|
| Building land has to touch a road for at least 2 m, and a road counts from 4 m width, with exceptions | 3, 4 | [Building Standards Act, articles 42 and 43](https://www.japaneselawtranslation.go.jp/en/laws/view/4024/en) |
| Since 1962 a car owner has had to prove a parking space off the street, at first in large cities. A rented one is enough. Parking on the street overnight is banned | 8, 9 | [Parking Reform Atlas](https://www.parkingreformatlas.org/parking-reform-cases-1/japan's-proof-of-parking-rule-(shako-shomeisho)) |
| The first unattended coin lot of the largest chain opened in December 1991, so around 1990 they were not yet usual | What does not exist | [the-shashi.com](https://the-shashi.com/tse/4666/decisions/times-parking-shift-1991/) |
| Clustered villages are common at the foot of hills, at the edges of basins and on slightly higher ground; scattered farms are typical of certain plains only | 13, 14 | [Wikibooks, school geography](https://ja.wikibooks.org/wiki/高等学校_地理探究/村落と都市) |
| Farmhouses often stand at the north of their land, facing south over a yard; a work shed often doubles as the truck's garage | 15 | [University of Tsukuba](https://tsukuba.repo.nii.ac.jp/record/23575/files/13.pdf) (search summary only, the file didn't open) |
| Village shrines often stand in a grove | 17 | [Satoyama, web-japan.org](https://web-japan.org/niponica/niponica30/en/feature/feature03.html) (search summary only) |
| About 70 % of the length of Japan's roads is under 5.5 m wide | 12, 22 | [Residential roads, PATREC](https://patrec.org/wp-content/uploads/21-YO-Redesigning-residential-roads-6Feb26.pdf) (search summary only) |
| The smallest class of country road is 4 m wide, 3 m at the least | 22 | [Road Structure Ordinance](https://www.mlit.go.jp/road/sign/pdf/kouzourei_3.pdf) (search summary only) |
| Roadside shops with parking grew along new trunk roads, away from stations, while station streets declined | 11 | [Nippon.com on shopping districts](https://www.nippon.com/en/in-depth/d00466/) and other results (search summaries only) |
| In 2000, 44 % commuted by car only, 7 points more than in 1990. In Tokyo it was 12 %, in Yamagata 72 % | 26, 27, station rule | [2000 census](https://www.stat.go.jp/english/data/kokusei/2000/jutsu1/00/04.html) |
| Elementary schools are to be within 4 km, and most children walk | sizes table | [AJPH 2012](https://pmc.ncbi.nlm.nih.gov/articles/PMC3477970) (search summary only) |

**Guesses, with no source found:** all other distances and sizes (150 m to a rented space, 30 m to a door, 15 m from a bridge, 1 km between side roads, 1 in 8, 6 m drop, 5 to 15 houses, the sizes table), how rare closed garages were, the shape of a day's traffic, and through traffic kept out of shopping streets.
