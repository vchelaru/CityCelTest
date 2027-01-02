# The plane

A small plane that the player can fly: physics in `PlanePhysics/`, the game's side in `CityPlane.cs`. What was decided, what is provisional and what is missing is at the end.

**Try it:** **G** (gamepad X) opens the screen with the cars, and the plane is the last card. The same key leads from the plane to any car. Free Mode only. With the keys: Arrow up gives full power with one press. Arrow down takes one step less, from full to low to off, and held on the ground it also brakes. A D turns, S lifts the nose and W lowers it.
On the ground S brakes too, unless the engine is at full, and then goes back. Arrow left and right look to the sides. With the gamepad: RT gas, LT less gas, and on the ground the brake and back; the left stick turns, and pulled back it climbs. The engine alone takes it off after about 150 m.

- `PlaneKeys` makes a `Stick` of what is held. **S during the take-off run doesn't brake** at full power: who pulls early takes off as soon as it is fast enough. To stop, hold Arrow down. S still held at the touchdown
  turns into the brake over 0.8 s. The engine is off after choosing the plane and after a crash's fade (R leads back to the car). In low it taxis at 5 m/s, uphill and downhill, and never takes off; in the air it sinks gently. What a press does is in `More` and `Less`. Off in the air, the plane glides down by itself with its flaps out and doesn't stall. A trigger of the gamepad takes the gas over from the keys.
- Braked with Arrow down from the touchdown on, on grass: from 38 m/s (engine off) 129 m and 7 s, from 43 m/s (low) 154 m, from 55 m/s (flown onto the ground at full) 291 m and 10 s. While it brakes faster than it could fly, the flaps
  are in and the nose is pressed down: otherwise it skipped along on its nose wheel for a kilometer. A skip of under 2 s doesn't end the braking.
- The propeller stands while there is no gas, for the other players too.

- `EasyPilot` turns stick and gas into what the surfaces do: bank and climb from the stick, level and at its height without it, rudder, flaps, no stall, no steep climb. On the ground it keeps straight and
  helps the engine with 1.5 m/s² at full gas in a start: the engine alone needs 300 m of rolling, more than most places have. It also helps the brakes after the touchdown. `Tests/EasyPilotTests.cs`
- A held turn keeps its bank whatever the nose does (#90). Pulled in a turn, it stays as fast as the bank needs, so it climbs a little less there. A start, and a landing (brake, or engine low or off), still level the wings below 8 m. Otherwise a full turn low over the ground can touch it with a wing tip. Without power up a hill it still banks less rather than stall.
- **The plane flies where it is pointed, and the ground is the player's business (#100).** With the stick at rest it holds its height above the sea, so it flies into a mountain. Nothing raises the nose or turns it away.
  - Only a **start** is helped off the ground (`EasyPilot.Starts`). With the engine at full it climbs alone to 20 m above the ground, and then the help fades out within 4 s, at about 25 m. 20 m is what it always climbed alone, over trees and low roofs, 7 s after it lifts off. The stick pushed by more than .3 in the air ends the help at once; less doesn't, because a thumb that steers moves the stick by .1. That switched the help on and off and pitched the plane.
  - The help **comes back** once the plane rolls slower than 15 m/s, or when it is pulled off the ground. After a fast touchdown it stays on the ground at full engine, with the nose down or at rest.
  - The **touchdown gets softer by the stick**. At rest it sinks with .7 m/s at the ground and .35 more for each meter above. Pushed all the way it comes down at 12 degrees and rounds out as late as it can, for a firm landing: the last 10 m take 2 to 3 s at every step of the engine. This only takes from a sink and never climbs. Flat ground is therefore no crash with the nose held down; a slope, a house or a wing tip is. Above about 66 m/s only the nose wheel touches until it is slower.
  - In a dive the top speed no longer raises the nose. The engine gives less from 73 m/s on, so that it stays within the dial's 280 km/h.
- The recording has a line with `~` for each step of the plane: the keys, the gamepad, what the easy flying asks for and the most bank that it allows. When a bank goes back, `turn` says whether the key was let go, and `most` whether the easy flying did it.
- The dial of the height counts from the sea, so that it stays in level flight over mountains. Landing and everything else use the height above the ground. Its needle goes around once in 500 m and keeps going, and four digits show all of the height, up to the ceiling of 4000 m (`HeightText.cs`). A range of 0 to 2000 m would have made the needle too slow to see in a climb. Below the sea both stay at 0.
- `PlaneAhead` flies a copy of the plane 0.2 s ahead (`Darkens`) with the stick as it is. A hit at more than 4.5 m/s ends the flight only if four ways out hit too: a full pull to the left, to the right and straight, and a full push. Each has to be free for 0.25 s longer than the hit is away. From 0.13 s on no way out is tried, because no hand is that fast.
  The flight ends about 12.5 m before a wall at 65 m/s and 7.3 m at 40, and the picture is black 0.03 s before the contact. It was 0.75 s and 49 m before (#101): a player who began to turn in that time was ended although the turn cleared the wall. 0.2 s is the shortest that still gets dark over four pictures at 30 a second.
  What is never foreseen, as a car from the side, makes the picture black in the step of the contact, so that isn't seen either. `Tests/PlaneAheadTests.cs`
- `PlaneSpot` finds the place where the plane stands once it is chosen: level, in nothing, with up to 400 m free ahead. Close to the car if it can, otherwise on the next field within 700 m.
- After a crash the plane stands on the nearest place from which it can take off (`PlaneAgain`, #99), facing the way with the most free ground. The search goes outward from the crash, in rings of 10 m and from 100 m on of 20 m:
  1. **near:** up to 650 m away. 210 m of run with at most 6 % up, 10 % down and 5 % across, no step, no water, no sidewalk or railway, and free as wide as the wings. Behind it nothing rises by more than 1 m in 10 m, up to 450 m from the plane. Then a copy of the plane takes off from there in the
     wind of the moment, and has to be 12 m high at the end without a touch. A place on a road counts only when no field is found within 150 m more, because of the traffic. The same once more with slopes up to 10 %, 14 % and 8 % (**uneven**).
  2. **field:** up to 6 km away, by the plan of the land (`LandGround`, `LandLook`), then by the ground and trees there, made beside the game without what is drawn. Only then the land is made there. **road:** around up to four of the closest roads, where the plan has nothing.
  3. **back:** where the plane stood last. That always works. It begins when nothing was found after 5 s.
  The picture is black for 0.4 s as before, and longer when the search or the land needs it: 2 to 5 s from the mountains. Of 30 crashes within 1.5 km of a town 27 took 0.4 s and 2 more than 2 s; of 30 anywhere on the land, mountains included, 16 and 9. None went back to where the plane stood last. It uses at most about 6 ms of a frame. `PlaneSpot.Search`, for the plane that was just chosen, takes the place with the most free ground instead of the nearest, and doesn't look at what the plane has to climb over.
  The line `plane again` in the recording has the crash, the place, the distance, the free length, the step, and by which second of black each part was done. `Tests/PlaneAgainTests.cs`, and `FlyRun.Crash` crashes at any places of the real city.
- `PlaneCamera` holds the eye behind it. The camera of a car takes every house for higher than itself, and jumped by meters over roofs and between towers (#89). Here only a house that reaches up to the plane brings the eye closer
  and higher, and a slope lifts it, both seen 1 s ahead and at no more than about 13 m/s. Rather than jump, the eye goes through the corner of a house. The recording's `plane at` says what holds it.
- What is no crash but touches something, such as a wing in the crown of a tree, moves the plane aside by at most 5 cm in a step (`AsideAtMost`).
- `PlaneLook` draws it: `art/planes.py` makes the eight pieces in Blender. The propeller stands as `plane_prop`; as it turns, `plane_blades` fades into `plane_disc` by the rule in `PropLook.cs`, which goes by the throttle alone, so the other players see the same. Both are see-through by themselves (`Batch.Sheer`, materials that begin with `blur`) and are drawn after the lines, 2 draws for a plane whose propeller turns. `Tests/PropLookTests.cs`; pictures: the run `fly-prop` of `CityCli/Tests/FlyRun.cs`.
- Playing together: a plane is a `Pose` like a car, with `Flies` set, and has its player's color. Before a crash `Away` is set while the picture here is still getting dark, so the others see the plane vanish in the air and stand
  again at its place. To their cars it is a body of its own, `Movables.GuestPlane`. A computer that shows the plane also hides it when it is about to touch something there (`OtherCars.HitsSoon`): close by it guesses where the plane is by now, and what the pilot didn't see coming is told only with the hit. `Tests/PlaneOnlineTests.cs`, and three real copies with `python3 Tests/together.py FOLDER 1.1 --plane`.
- The plane takes nothing over from the car: no steam or fire of a damaged one, no blinker, brake lamps, sparks or gas. The car comes back as it was left. What is new on a car and is drawn or made where the car is asks `Flies` or `HidesCar`.
  `CityCli/Tests/FlyTests.cs`, "A_wreck_of_a_car...".
- While flying, the car is `Carried`: it has no physics and goes along, so loading the land, traffic, weather and map follow the plane without knowing of it.
- `CityCli/Tests/FlyRun.cs` plays a whole flight with keys and gamepad.
- The recording has `plane on`, `plane at` (each second), `plane crash` (with what it would have hit, in how many seconds and meters, the stick that the foresight held, the way out that came the farthest, how many seconds later that hits, and how many meters deep it is in the solid: `best`, `gains`, `short`), `plane crash unseen` when the contact came first, `plane again` and `plane off`.

`Airplane` works as `Car` does: `Place`, then `Advance(PilotInput, seconds)` in steps of 1/120 s, on the same `IWorld`, with the same moving origin and the same `Wind`. `PlaneState` holds all that
the next step depends on, so a recording can start anywhere. `Steady` and `Level` calculate the trim for a speed, for a start in the air or an autopilot. `Touch` says which part besides the wheels
hit the ground and how fast. Left is 1 for roll and yaw, as for a car's `Steer`.

## The numbers

The plane is a Cessna 172P (1981 to 1986, 160 HP) at its full weight of 1089 kg. In the game it has no name. Each number in `PlaneValues.cs` has its source beside it:

- **[POH]** [Pilot's Operating Handbook, Cessna 172P](https://www.ncas.aero/siteart/rentals/rental-pages/015-N9837L/POH-Sections-1-5.pdf): weight, wing area, wheelbase, nose wheel steering, and all figures in the table below.
- **[JSB]** [the c172p of JSBSim](https://github.com/JSBSim-Team/jsbsim/blob/master/aircraft/c172p/c172p.xml), an open flight simulator, whose authors made it from public data and estimates: inertia,
  lift slope, side force, moments, damping, ranges of the controls, springs of the wheels.
- **[fit]** calculated so that the plane reaches a figure of the handbook: stall angle, lift of the flaps, drag, thrust.
- **[est]** our estimate: how sharp the stall is, lift after it, drag of 20 degrees of flaps, how fast controls and throttle move, rolling drag and brakes, tire stiffness, scraping, where roof and tail touch.

The figures of the model are those that `Steady` calculates, and the runs on the ground are flown by the tests. Knots are calibrated. The dial of the real plane shows less when slow: 51 on the dial with 10 degrees of flaps are 54 here.

| | real 172P | model | |
|---|---|---|---|
| Stall, flaps up / 10 / 30 degrees | 51.5 / 48.5 / 46 knots | 52.3 / - / 46.7 flown | fitted |
| Fastest level flight, sea level | 123 knots | 123.3 | fitted |
| Climb at 75.4 knots, sea level | 700 ft/min | 700 | fitted |
| Best glide | about 9 : 1 at 66 knots | 9.15 : 1 | fitted |
| Ground run, flaps 10 | 890 ft | 956 ft, lift-off at 55.6 knots | not fitted, 7 % long |
| Distance to 50 ft height | 1625 ft | 1715 ft | not fitted, 6 % long |
| Landing roll, full brakes | 540 ft | 501 ft | brakes estimated |
| Climb at 10,000 ft | about 340 ft/min, between two lines of the table | 311 at most | not fitted |
| Start with 9 knots of headwind | 10 % shorter | 28 % shorter | see below |

- The 9 : 1 is [what guides give](https://rotatepilot.com/guides/cessna-172-guide) for the handbook's figure 3-1, which is a drawing. A model with exact physics has to get a 31 % shorter run from that headwind, (1 - 9 / 54)².
  The handbook's 10 % is a cautious rule for pilots, so the test expects the physics.
- It climbs best at 81 knots instead of 75, but at 75 it is only 5 % slower.

**Where the game leaves these figures**, for an easy and lively flight. `PlaneValues` stays as it is, the help is in `EasyPilot`:

- `ClimbHelps`: with the stick pulled at more than half power it is pushed forward by up to 0.7 m/s² besides its engine. At full gas it climbs at 9 degrees and 5 m/s for as long as the stick is held, instead of 5 degrees and 3 m/s,
  and is 300 m high 67 s after standing instead of 105 s. Level flight, turns without climbing and the landing get nothing of it. 12 degrees (`Steepest`) stay the most that the stick asks for.
- `Helps`: 1.5 m/s² at the take-off, see above.

## Left out

- **Spins, and a wing that drops in the stall.** Both wings always stall together. The nose drops and it recovers.
- **The pull to the left** of a real propeller, and its wind over the tail: elevator and rudder don't get stronger with the throttle.
- Engine speed (needed later for the sound), mixture, fuel, weight that changes, ice.
- Gusts and wind that differs by height or behind houses. `Wind` may change in each step, so the game can add them.
- Damage: it is always whole.
- Left and right brakes are one. On the ground it steers with the nose wheel, 10 degrees each side, so it needs a circle of about 19 m in diameter.

## Decided

1. A small high-wing plane of no real make. Its numbers are those of the 172P.
2. No airfield. The player chooses it anywhere, as one more car on the screen that G opens, with no key of its own, drives it on the ground and takes off when fast enough.
3. Only the easy way of flying. There is no realistic setting.
4. Pulling back lifts.
5. The camera is behind it as behind the car, and tilts with the plane with some delay. None in the cabin.
6. No accident is shown: the picture fades out before the contact. A light bump or a bad landing rolls out.
7. Other players see it. They are like cars: each has their own. Whatever the car already answers, the plane does the same way.
8. The view from above is drawn as from the car, and the haze hides the rest.

## From above

`PushOutFlying` lets what flies pass over houses, trees, rails and parked cars: their height is that of their model. For a car they have no top. A plane that fades out high over a town means that this failed.

A frame over the same town at about 300 m and from the car, in ms (median, 1280 x 720, fast laptop, with the picture read back, so only the comparison counts):

| | car | plane |
|---|---|---|
| The first village | 8.5 | 6.9 |
| Sakura | 5.6 | 9.0 |
| Shinto, downtown | 12.1 | 13.5 |

Not measured on the Lenovo. No ceiling is needed for it here.

## Provisional

- After a fade the plane stands whole near the crash, see `PlaneAgain` above.
- A car chosen on the ground stands where the plane is. In the air, it is where the player left the car before. Each car keeps its color, mods, dents and gas.
- No plane in Story Mode, where G is off.
- On its card, speed is level flight at full throttle, acceleration is the start with `EasyPilot` to 50 km/h, grip is that of its brakes on grass. None of them is the most of all, so the bars of the cars are as before.
- Who joins a game while flying arrives in the car, beside the host. If the host flies, on the closest road below.
- No plane while a quest or an event plays.
- It flies at most 4000 m high, because a place sent to other players can't be above 5000 m. Wind counts up to 8 m/s.

## Missing

- The sound of the engine.
