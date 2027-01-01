# The plane

A small plane that the player can fly: physics in `PlanePhysics/`, the game's side in `CityPlane.cs`. What was decided, what is provisional and what is missing is at the end.

**Try it:** **L** (gamepad B) changes from the car to the plane and back. W (RT) gas, S (LT) less gas, and on the ground the brake and back. A D or the left stick turns. Arrow down, or the stick pulled back, climbs;
Arrow up sinks. Gas alone takes it off after about 150 m.

- `EasyPilot` turns stick and gas into what the surfaces do: bank and climb from the stick, level and at its height without it, rudder, flaps, no stall, no steep climb, a soft touchdown. On the ground it keeps straight and
  helps the engine with 1.5 m/s² at full gas up to 20 m, fading out at 40 m: the engine alone needs 300 m of rolling, more than most places have. It also helps the brakes after the touchdown. `Tests/EasyPilotTests.cs`
- `PlaneAhead` flies a copy of the plane 0.75 s ahead. If that hits something at more than 4.5 m/s, the picture goes black before the contact.
- `PlaneSpot` finds the place where the plane stands after L: level, in nothing, with up to 400 m free ahead. Close to the car if it can, otherwise on the next field within 700 m.
- `PlaneLook` draws it: `art/planes.py` makes the six pieces in Blender.
- Playing together: a plane is a `Pose` like a car, with `Flies` set, and has its player's color. Before a crash `Away` is set while the picture here is still getting dark, so the others see the plane vanish in the air and stand
  again at its place. To their cars it is a body of its own, `Movables.GuestPlane`. `Tests/PlaneOnlineTests.cs`, and three real copies with `python3 Tests/together.py FOLDER 1.1 --plane`.
- While flying, the car is `Carried`: it has no physics and goes along, so loading the land, traffic, weather and map follow the plane without knowing of it.
- `CityCli/Tests/FlyRun.cs` plays a whole flight with keys and gamepad.
- The recording has `plane on`, `plane at` (each second), `plane crash` with what it would have hit, `plane again` and `plane off`.

`Airplane` works as `Car` does: `Place`, then `Advance(PilotInput, seconds)` in steps of 1/120 s, on the same `IWorld`, with the same moving origin and the same `Wind`. `PlaneState` holds all that
the next step depends on, so a recording can start anywhere. `Steady` and `Level` calculate the trim for a speed, for a start in the air or an autopilot. `Touch` says which part besides the wheels
hit the ground and how fast. Left is 1 for roll and yaw, as for a car's `Steer`.

## The numbers

The plane is a Cessna 172S at its full weight of 1157 kg. Each number in `PlaneValues.cs` has its source beside it:

- **[POH]** [Pilot's Operating Handbook, Cessna 172S](https://www.befa.org/wp-content/uploads/2019/12/POH-Cessna-172S.pdf): weight, wing area, wheelbase, nose wheel steering, and all figures in the table below.
- **[JSB]** [the c172p of JSBSim](https://github.com/JSBSim-Team/jsbsim/blob/master/aircraft/c172p/c172p.xml), an open flight simulator, whose authors made it from public data and estimates: inertia,
  lift slope, side force, moments, damping, ranges of the controls, springs of the wheels. It is an older 172, a bit lighter and weaker.
- **[fit]** calculated so that the plane reaches a figure of the handbook: stall angle, lift of the flaps, drag, thrust.
- **[est]** our estimate: how sharp the stall is, lift after it, drag of 20 degrees of flaps, how fast controls and throttle move, rolling drag and brakes, tire stiffness, scraping, where roof and tail touch.

The figures of the model are those that `Steady` calculates, and the runs on the ground are flown by the tests. Knots are calibrated. The dial of the real plane shows less when slow: 51 on the dial are 57.6 here.

| | real 172S | model | |
|---|---|---|---|
| Stall, flaps up / 10 / 30 degrees | 53 / 50 / 48 knots | 53.0 / 50.1 / 48.2 | fitted |
| Fastest level flight, sea level | 126 knots | 125.5 | fitted |
| Climb at 73 knots, sea level | 730 ft/min | 735 | fitted |
| Best glide | about 9 : 1 at 68.4 knots | 9.1 : 1 at 68.5 | fitted |
| Ground run, lift-off at 57.6 knots | 960 ft | 998 ft at 57.3 knots | not fitted |
| Distance to 50 ft height | 1630 ft | 1756 ft | not fitted, 8 % long |
| Landing roll, full brakes | 575 ft | 547 ft | brakes estimated |
| Climb at 10,000 ft | about 420 ft/min, between two lines of the table | 325 | not fitted, 23 % low |
| Start with 9 knots of headwind | 10 % shorter | 27 % shorter | see below |

- The 9 : 1 is [what guides give](https://rotatepilot.com/guides/cessna-172-guide) for the handbook's figure 3-1, which is a drawing. A model with exact physics has to get a 29 % shorter run from that headwind, (1 - 9 / 57.6)².
  The handbook's 10 % is a cautious rule for pilots, so the test expects the physics.
- It climbs best at 82 knots instead of 73, but at 73 it is only 4 % slower.

## Left out

- **Spins, and a wing that drops in the stall.** Both wings always stall together. The nose drops and it recovers.
- **The pull to the left** of a real propeller, and its wind over the tail: elevator and rudder don't get stronger with the throttle.
- Engine speed (needed later for the sound), mixture, fuel, weight that changes, ice.
- Gusts and wind that differs by height or behind houses. `Wind` may change in each step, so the game can add them.
- Damage: it is always whole.
- Left and right brakes are one. On the ground it steers with the nose wheel, 10 degrees each side, so it needs a circle of about 19 m in diameter.

## Decided

1. A small high-wing plane of no real make. The numbers become those of the 172P, in a later change.
2. No airfield. The player changes to it anywhere, drives it on the ground and takes off when fast enough.
3. Only the easy way of flying. There is no realistic setting.
4. Pulling back lifts.
5. The camera is behind it as behind the car, and tilts with the plane with some delay. None in the cabin.
6. No accident is shown: the picture fades out before the contact. A light bump or a bad landing rolls out.
7. Other players see it. They are like cars: each has their own. Whatever the car already answers, the plane does the same way.
8. The view from above is drawn as from the car, and the haze hides the rest.

## Provisional

- After a fade the plane stands whole where it took off last, or where the player changed to it.
- Changing back on the ground puts the car where the plane is. In the air, the car is back where the player left it.
- Who joins a game while flying arrives in the car, beside the host. If the host flies, on the closest road below.
- No plane while a quest or an event plays.
- It flies at most 4000 m high, because a place sent to other players can't be above 5000 m. Wind counts up to 8 m/s.

## Missing

- The sound of the engine, and the numbers of the 172P.
