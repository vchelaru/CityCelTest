---
name: build-railway
description: "Laying a railway over the land and through towns, with stations, trains, platforms, freight yards and level crossings. Triggers: 'rails' or 'railway' line in city.txt, citycli rails, RailLine, RailTimes, double track, level crossing."
---

# Building a railway

A railway is two kinds of line in the plan: `railway` under a hub is the track through that town, and `rails` at the end of the plan joins those towns over the land. The comments at the top of `city.txt` explain every word of both. The code finds the way, the heights, bridges, crossings and times. What is left to decide is where it goes, where trains pass each other, and how it looks. Towns themselves are in the `grow-town` skill, and the commands for pictures in `citycli`.

## Working order

1. **Look at the land:** `citycli map` for the towns and roads with coordinates, and a `shot` of `"map wide <meters>"` for water. Each town needs level ground.
2. **Give every town its `railway` line,** through the word `station`. `check` names what is in the way.
3. **Write the `rails` line with the towns only,** without trains, and run `check`, then `rails`. A loop of two towns needs the points of its way back at once. Move the line with `x,y` places until its bridges, tunnels and roads are ones you want.
4. **Add trains and double parts.** `check` says when a part with one track is too long, and `rails` which one sets how often trains come.
5. **Add platforms and freight yards,** which push the track aside or need room, so `check` again.
6. **Look at it** (below).

`Tests/rail_world.txt` (a loop, hills, a river, platforms), `crossing_world.txt` (roads at grade) and `freight_town.txt` are small worlds to copy from. `--plan` and `--land` take them in every command.

## Where it should go

- A station is where people live and shop. A freight yard is at the harbor or the factories, beside a wide road.
- Trains leave a town at the other end of its `railway` line than the one they came in at. Put the towns of a loop in the order in which those ends point at each other. A wrong order is no mistake, only a far longer line.
- Follow the valleys, and cross rivers and roads square. Double parts lie on level, straight land, at equal times from each other and not at equal meters.
- `rails` ends with what is under the standard for real railways (`RailRules` in `CityGen/RailLine.cs`). That is allowed, but each one needs a reason.

## Traps

- **The two kinds of line count from different places:** `railway` from its hub, `rails` from the whole land.
- **The ends of a town's `railway` line set where the line over the land goes on, and in which direction.** They stay inside the town as built (`check` gives its box, which is smaller than the one in `land.txt`), close to its edge and pointing out of it, and not right behind a street. The track behind a station lies about 25 m from the middle of its road: `map <hub>` shows it, and ends in line with it leave the town straight.
- **To turn back, a line needs a half circle twice its `radius=` wide,** with two or three points on it. `finds no way from` names the two towns, and the fault can be anywhere between them.
- **An `x,y` place is only passed.** Between two of them the line goes around water, even if it crosses the same road twice for that. Read `Roads over the land` after each change. A place on the right side of the road, or `bridge` with a small `within=` before the far shore, sets it right.
- **A road is crossed at grade only if** it has one lane each way, is almost flat there and is met at 45 degrees or more, away from its ends. Otherwise the line goes over or under it. To get a level crossing, move the place where they meet.
- **Trains follow from the clock alone** (`RailTimes`, `Timetable`), so that all players see the same ones. Nothing about a train may depend on a car or be sent.
- **Heights in `shot "<hub> eye ..."` count from the sea,** and barriers and trains only move in the picture with `at <seconds>` behind the spot. `rails` says when each crossing first shuts. Trains are numbered by direction, not in the order of `trains=`.
- **Tests, rules and tools use the small worlds** and never a town or a place of `city.txt`.

## Look at it

`shot` takes `"<rails> at <meters>"`, with `back` or `from above`, and `"<rails> train <n> at <seconds>"`. Look at each bridge, tunnel mouth, road crossing, double part and station, and at the line on the `map`. `drive` once through each town with a crossing. `map` replaces its picture in `out/` unless `--out` names another.

## Where the code is

| File | What it does |
|---|---|
| `CityGen/Railway.cs`, `CityBuilder.PlaceRailways` | the track in a town, its crossings, `PlacePlatform`, `PlaceSidings` |
| `CityGen/LandRailway.cs` | finds the way and the heights, and how each road is met |
| `CityGen/RailLine.cs` | the line as built, and `RailRules`, the limits |
| `CityGen/RailTimes.cs`, `TrainKind` | where every train is, and when a place is taken |
| `CityGen/RoadCrossing.cs`, `RailCrossings.cs`, `Warning` in `Timetable.cs` | level crossings and when they are shut |
| `CityGen/RailCheck.cs` | the mistakes of a finished line |
| `RailMesh.cs`, `Trains.cs`, `Traffic/TrainBodies.cs` | the track and trains as drawn, and as solid things |
