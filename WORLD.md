# How the world works

[WORLD-LOOK.md](WORLD-LOOK.md) says how each kind of place looks, from photos. Rules for everyone who builds a town, a road or a scene.
[check]: a tool can tell from the plan. [look]: a person has to look. Distances are starting points.

## First of all

1. Everything stands where somebody had a reason to build it. The builder can say in one sentence who uses it and how they get there. [look]
2. A pretty scene in the country follows all the rules below: it has a road to it and a use. [check]

## Access

3. From every building a car can get to the rest of the world by road. [check]
4. A building's front is at a street, or its land reaches a street or track with a way in at least 3 m wide. [check]
5. The way in meets the road where there is no guard rail or wall, and is no steeper than 1 in 8. It crosses a ditch or a small stream on a slab. [check]
6. Outside towns, no building stands within 15 m of the end of a road bridge or on a bank, unless it has a way in of its own. [check]
7. Wherever a delivery or a passenger can go, a car can stop within 30 m of the door without blocking the road. [check]

## Living in the city

8. Whether and where a home has a car is drawn for each by itself, from the mix of its kind of place in WORLD-LOOK.md. Old and dense places mostly have none or rent a space, newer suburbs often have an open corner, farms a yard. A closed garage is the exception everywhere. The parents of the player have no garage. [check]
9. Nobody keeps a car at the curb. It may stand on the strip between house and road. Cars at the curb are short stops at shops. [check]
10. Around the station of a large town: shops wall to wall, homes above and behind them, small parking lots with a keeper, and bicycles. In a small town: two floors, gaps, some shops shut. [look]
11. Shops with parking in front stand on the wide road at the edge of the town, not in the shopping street. This includes the filling station and the family restaurant. [check]
12. Every town mixes wide, middle and small streets, with the shares in WORLD-LOOK.md. Small ones never make up more than half of a town. An old quarter has one main street of 5 to 7 m, lanes of about 3 m, and gutters instead of sidewalks. [check]

## Living in the country

13. Most people in the country live in hamlets of 5 to 15 houses, in a row on the dry edge of the fields: at the foot of a hill, often on a stone terrace. The flat, wet land is left to rice. [look]
14. A farm standing alone is the exception. It has fields around it and a track to the road. [check]
15. A farm is a house, a yard open toward its way in, a shed, often a storehouse, and a small truck in the yard. [check]
16. A hamlet has one lane through it that joins the road, and its houses stand on that lane. [check]
17. A shrine stands at the edge of the woods or of its hamlet, with a path from the lane. [check]

## Roads and what each kind is for

18. Every road joins two places that somebody goes between, or ends at a place somebody goes to. A dead end has a house, a field gate or a landmark at its end, and room to turn. [check]
19. Two roads between the same two places need two purposes, such as the old road through the hamlets and the new one past them. [look]
20. Each road leads into one of the next kind up or down: track or lane, street, main road, road between towns. A house never opens onto a freeway. [check]
21. A road between towns has a side road at least every 1 km where people live or farm. A freeway has none between its exits. [check]
22. The width fits the use: 3 m for a farm track, 4 to 5 m for a lane of homes, 7 m for a street with traffic both ways, four lanes and more in the center of large towns. Between towns either two wide lanes, as most real ones have, or four, because our narrow ones once felt dangerous (MAP-LEARNINGS.md, Roads). [check]
    A route that everybody has to take is comfortable to drive. Tight lanes and blind corners are places a driver chooses to go into, with something worth finding there. [look]
23. Raised sidewalks belong to town centers and to the wide road with shops. Streets of homes have a painted line or a gutter. All of it ends where the buildings end. [check]
24. Every road bridge joins two places somebody goes between, over something that has to be crossed: water, rails, a road, or a drop of over 6 m. A ditch gets a slab or a pipe. [check]
25. In a small town the shopping street may be the old through road. A larger town has a newer road around it. [check]

## Traffic through the day

26. Every trip starts and ends where somebody has a reason to be: home, work, shop, school, station, field. Large towns draw more trips than small ones. [check]
27. Morning: from homes to work and to the station. Midday: deliveries and shopping. Evening: back home. Night: almost empty, except in the center. Strong in a suburb, weak in a hamlet. [check]

## The shape of a town's streets

`check` measures a town against them; its limits are in `TownShape.Limits` (`CityGen/TownShape.cs`).

28. Streets follow what was there first: an old road, a river, a slope, the edge of the fields, the way to a shrine or a station. They bend and meet at uneven angles. A grid is one part that was planned at one time, and the next part lies at another angle. In one grid direction lie 20 to 35 % of a big city's streets, and up to half of an old or castle town's. 50 to 75 % of the crossings are T-junctions. [check]
29. No street in a town runs straight for more than about 250 m of view. A bend, a T-junction or a building closes the view, and something new comes into sight every few seconds. A long curve with nothing new is just as boring. Up to about 400 m is fine once in a town, where it ends at something worth seeing: a tower, a castle, a station. At most 15 % of the streets lie in such long runs. This is our choice: real towns have more of them, see `WORLD-NOTES.md`. [check]
30. A road overhead has a line of its own: it crosses over streets, blocks, rails or water, and is a faster way between two places far apart. It never follows the street below it for long. [check]
31. Its ramp leaves the side of a road in a lane of its own and joins the other road beside the traffic, not at a crossing. [check]

## What a place of each size has

| Place | Has | Doesn't have |
|---|---|---|
| Hamlet, 5 to 15 houses | one lane, a small shrine, a vending machine, fields | shops, sidewalks, traffic lights |
| Village, 30 to 100 buildings | the above, a few shops, a shrine with a grove, one place to park | tall buildings, a road with four lanes |
| Small town, 100 to 400 | the above, a school, a filling station, a shopping street, monthly parking lots | offices over four floors |
| Town, over 400 | the above, a station, sections that each have a purpose, shops with parking at its edge | |
| Big city | the above, a downtown with avenues of six lanes and an elevated road, offices, department stores, several stations, homes within reach of them | farms |

Every town is somebody's home: a place with offices has homes too. [check]
Stations: one line joins all towns over 400 buildings. A smaller place that it passes has a small station of its own. [check]
Every town shows within ten seconds something that no other town has. [look]

## What does not exist

- Cell phones, and anything that needs one. [look]
- Parking machines that nobody attends. A lot has a keeper's hut or is rented by the month. [look]
- Homes without a way in, bridges over nothing, streets into an empty field, stairs or gates that lead nowhere. [check]

## Missing in the tools

- A track or side road that leaves a road between towns, and a gap in its guard rail.
- A way in for what `stands` in `land.txt`, and for the valley in `Countryside.cs`.
- Parking lots that traffic parks in. It uses only the curb.
- Trips that know the hour, the size of a town, or what a building is for.
