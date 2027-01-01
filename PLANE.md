# The plane

A start on airplane physics: plain code in `PlanePhysics/` and its tests in `Tests/PlaneTests.cs`. **Nothing of it is in the game yet**: no key, no model, no sound. The game's project doesn't
refer to it, so it changes neither what players get nor the "same world" check of playing together. What has to be decided before it can be flown is at the end.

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
- **Houses, trees and wires.** It meets only the ground. `IWorld.PushOut` and `Inside` are there for it.
- Water: it lands on the ground below it.
- Damage: after any crash it is whole and could fly on. `Touch` is there to decide that from.
- Left and right brakes are one. On the ground it steers with the nose wheel, 10 degrees each side, so it needs a circle of about 19 m in diameter.

## Questions for Vic

1. **Which plane, and how does it look?** (a) a high-wing plane like the Cessna, under a name of our own; (b) a low-wing sport plane; (c) a biplane. *Recommended: (a).* The numbers are for it, one sees the city below the wing, and it is slow enough for the map.
2. **Where does it start and land?** (a) one small airfield outside the first town, with a paved strip of 800 m x 20 m and a hangar; (b) one at each town; (c) any straight road or field. *Recommended: (a) first, and (c) allowed from the beginning*, since the physics doesn't mind. It needs about 540 m from standing to 15 m height, and 180 m of rolling after the touchdown.
3. **How is it flown?** (a) easy: the stick sets bank and climb, the game holds height, adds rudder and prevents the stall; (b) real: the stick moves the surfaces; (c) easy, with real as a setting. *Recommended: (c).*
   Gamepad: left stick roll and pitch, triggers throttle up and down, shoulder buttons rudder, D-pad up and down flaps, B brakes on the ground. Keys: A D roll, W S nose down and up, Shift and Ctrl throttle, Q E rudder, F flaps, Space brakes. Which of these are free has to be checked with `KeyHints.cs`. Should pulling the stick back lift the nose, as in a plane, or pushing it? *Recommended: pulling, with a switch.*
4. **The camera?** (a) behind the plane, level with the horizon and a bit late in turns; (b) from the cabin; (c) both, on the camera key. *Recommended: (a) first.*
5. **What happens in a crash?** Nothing may suggest that somebody was hurt. (a) a parachute for the whole plane opens before it hits, as some real small planes have, and it floats down; (b) the plane bounces, bends and stands there, and a key puts it back on the strip; (c) the picture fades and the plane stands on the strip again. *Recommended: (a) when it is about to hit hard, (b) for a bad landing.*
6. **Do others see it?** (a) from the first version; (b) alone first. *Recommended: (b), then send* position with origin, height, attitude, velocity, turning, throttle, the three surfaces and flaps, about 80 bytes each time, as a new kind of vehicle. Every computer needs the same version then. Should players be able to ride along?
7. **How far does one see from up there?** From 300 m the whole town and the land behind it are in view, which the Lenovo with its 30 frames a second can't draw as from a car. (a) a ceiling of about 300 m and haze; (b) simple far towns and land, made for the view from above; (c) no limit. *Recommended: (a) first, and measure on the Lenovo what (b) would cost.*
   At 125 knots the plane needs 16 s for a kilometer, about twice as fast as most cars at full speed, so the land also has to load sooner.
