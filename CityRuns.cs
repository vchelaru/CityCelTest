using Traffic;
using System.Diagnostics;
using CarPhysics;
using CityGen;
using Daylight;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Automatic runs, for checking the city without a person. --shots DIR saves a labeled frame of every place below;
/// --bench measures frame times along fixed routes, with vsync off, and --drive FILE at every 240th step (--every) of a recorded drive.
/// With --shots too, it saves those places as pictures without a label.
/// The clock stands still, at the start of daylight.txt or at --hour.
/// </summary>
public sealed class CityRuns
{
    /// <summary>
    /// Drive from a place for some seconds, then with other inputs for some more, then take the picture: from the driving camera,
    /// from Eye (with the car at X, Y if they are given, and after its drive if it has a throttle), or from Beside the car (meters ahead, left and up).
    /// Arrows: the arrow keys held for the driving camera, right and ahead from -1 to 1.
    /// Height: of the deck that the car stands on. Cars: with the screen open where a car is chosen. To: after a change to this car on the spot.
    /// Or of the Map, with the car where the last picture left it, or of the car after a Click on the map at a place on the land.
    /// In: the place on the land that X, Y, Eye and Target count from. Null: from its 0,0.
    /// Talk: what happens in the story just before the picture. False: there is nothing to show, and no picture.
    /// Street: a road of that town instead, the meters along it, and whether it drives toward smaller ones. Then X is how far left of its lane's middle, and Degrees counts from the way of the road.
    /// Wide: with the map, so many meters from left to right. 0: as M opens it.
    /// Stays: the car is where the last picture left it, and Talk drives it on.
    /// Hits: Beside is from the car of the traffic that was hit last.
    /// Trains: the seconds of the drive at which they are where the picture shows them.
    /// Drawn: gets what each of some frames took to draw this place, of which there is no picture then. Not all frames draw the same.
    /// </summary>
    public sealed record Shot(string Name, string Label, float X, float Y, float Degrees, float Seconds = 0, float Throttle = 0, float Steer = 0, Vector3? Eye = null, Vector3 Target = default,
        float Seconds2 = 0, float Throttle2 = 0, float Steer2 = 0, Vector3? Beside = null, Vector3? Fire = null, (string Freeway, double Share, bool Back)? On = null,
        bool Map = false, Flat? Click = null, Flat Arrows = default, float Height = 0, bool Cars = false, string? To = null, double? Trains = null, Func<CityGame, bool>? Talk = null, bool Paused = false, string? In = null, bool Stays = false, (string Road, double At, bool Back)? Street = null, Action<CelRenderer>? Drawn = null, double Wide = 0, bool Hits = false);

    static readonly Shot[] Places =
    {
        new("start", "start, shopping street", 0, 0, 0, Street: ("Shotengai", 14, false)),
        new("shopping", "shopping street", 0, 0, 0, 1.2f, 1, Street: ("Shotengai", 27, false)),
        new("main", "main road", 0, 0, 0, 1.2f, 1, Street: ("Ekimae", 740, true)),
        new("crossing", "main road, arriving at the shopping street", 0, 0, 0, .8f, .6f, Street: ("Ekimae", 528, true)),
        new("station", "station", 0, 0, -20, .8f, .6f, Street: ("Ekimae", 596, false)),
        new("houses", "quiet houses", 0, 0, 0, 1, .7f, Street: ("West_side", 210, false)),
        new("lane", "lane between houses", 0, 0, 0, 1, .5f, Street: ("Yaoya", 12, false)),
        new("konbini", "corner store", 0, 0, 20, .1f, .3f, Street: ("Ekimae", 1052, false)),
        new("oldtown", "old lane", 0, 0, 0, 1, .5f, Street: ("Yokocho", 10, false)),
        new("shrine", "shrine gate", 0, 0, 0, .3f, .3f, Street: ("Shrine_lane", 82, false)),
        new("turn", "turning at speed", 0, 0, 0, 1.6f, 1, .5f, Street: ("Old_road", 560, true)),
        new("wall", "against a wall, full throttle", 0, 0, 35, 2.0f, 1, Street: ("Shotengai", 32, false)),
        new("curb", "one side on the sidewalk", 2.6f, 0, 0, .3f, .3f, Street: ("Shotengai", 40, false)),
        new("corner_main", "corner of the main road, from the shopping street", 0, 0, 0, .3f, .3f, Street: ("Shotengai", 14, true)),
        new("corner_east", "end of the east street", 0, 0, 0, .3f, .3f, Street: ("East_loop", 262, false)),
        new("corner_north", "hamlet in the north, at the crossing", 0, 0, 0, .3f, .3f, Street: ("River_road", 330, false)),
        new("corner_old", "old town corner", 0, 0, 0, .3f, .3f, Street: ("Yokocho", 62, false)),
        new("dash_still", "dashboard: standing still", 0, 0, 0, Street: ("Ekimae", 10, false)),
        new("dash_second", "dashboard: mid-pull in second gear", 0, 0, 0, 1.5f, 1, Street: ("Ekimae", 10, false)),
        new("dash_shift", "dashboard: just before the shift to third", 0, 0, 0, 2.05f, 1, Street: ("Ekimae", 10, false)),
        new("dash_top", "dashboard: flat out on the main road", 0, 0, 0, 8.5f, 1, Street: ("Ekimae", 5, false)),
        new("dash_reverse", "dashboard: reverse", 0, 0, 0, 2.5f, -1, Street: ("Ekimae", 100, false)),
        new("slide", "slide: off the gas in a turn at speed", 1, 0, 0, 4.6f, 1, 0, Seconds2: 1.1f, Steer2: -1, Street: ("Ekimae", 12, false)),
        new("slide_side", "slide: off the gas in a turn at speed", 1, 0, 0, 4.6f, 1, 0, Seconds2: 1.1f, Steer2: -1, Beside: new(5.5f, 3.5f, 1.6f), Street: ("Ekimae", 12, false)),
        new("brake_turn", "braking in a corner", 1, 0, 0, 4.6f, 1, 0, Seconds2: .8f, Throttle2: -1, Steer2: -1, Beside: new(4.5f, 3.8f, 1.2f), Street: ("Ekimae", 12, false)),
        new("curb_half", "halfway over a curb", -2.1f, 0, 17, 2.28f, 1, Beside: new(-4.6f, -.8f, 1.0f), Street: ("Shotengai", 20, false)),
        new("curb_kick", "in the kick after a curb", 0, 0, 0, 3.95f, 1, Beside: new(1.8f, -4.8f, .8f), Street: ("Shotengai", 26, true)),
        new("tilt_left", "body tilt: hard left", 0, 0, 0, On: ("Wangan", .7, false), Seconds2: .55f, Throttle2: .6f, Steer2: 1),
        new("tilt_right", "body tilt: hard right", 0, 0, 0, On: ("Wangan", .7, false), Seconds2: .55f, Throttle2: .6f, Steer2: -1),
        new("tilt_brake", "body tilt: full brakes", 0, 0, 0, On: ("Wangan", .7, false), Seconds2: .45f, Throttle2: -1),
        new("tilt_gas", "body tilt: full gas", 0, 0, 0, .35f, 1, Street: ("Shotengai", 13.5, false)),
        new("tilt_brake_side", "body tilt: full brakes, side", 0, 0, 0, On: ("Wangan", .7, false), Seconds2: .45f, Throttle2: -1, Beside: new(0, -4.2f, .8f)),
        new("tilt_gas_side", "body tilt: full gas, side", 0, 0, 0, .35f, 1, Beside: new(0, -4.6f, .8f), Street: ("Ekimae", 100, false)),
        new("tilt_left_low", "body tilt: hard left, low", 0, 0, 0, On: ("Wangan", .7, false), Seconds2: .55f, Throttle2: .6f, Steer2: 1, Beside: new(-1, -4.2f, .5f)),
        new("skid", "long skid, off the gas in a turn", 1, 0, 0, 4.6f, 1, 0, Seconds2: 1.35f, Steer2: -1, Beside: new(-7, 1.5f, 3), Street: ("Ekimae", 12, false)),
        new("skid_follow", "long skid, from the driving camera", 1, 0, 0, 4.6f, 1, 0, Seconds2: 1.35f, Steer2: -1, Street: ("Ekimae", 12, false)),
        new("skid_street", "skid in the shopping street", 0, 0, 0, 2.6f, 1, 0, Seconds2: .9f, Throttle2: 1, Steer2: -1, Beside: new(-6, 1.5f, 2.6f), Street: ("Shotengai", 100, false)),
        new("curb_marks", "after hopping a curb at speed", 0, 0, 0, 4.6f, 1, Beside: new(-7.5f, 1.2f, 2.4f), Street: ("Shotengai", 26, true)),
        new("stop", "hard stop", 0, 0, 0, 4.6f, 1, 0, Seconds2: 1.1f, Throttle2: -1, Beside: new(-9, 1.5f, 2.6f), Street: ("Ekimae", 12, false)),
        new("stop_early", "hard stop, just after hitting the pedal", 0, 0, 0, 4.6f, 1, 0, Seconds2: .3f, Throttle2: -1, Beside: new(-4, 3.5f, 1.6f), Street: ("Ekimae", 12, false)),
        new("idle", "exhaust at idle", 0, 0, 0, 2, Beside: new(-4.2f, -1.6f, 1), Street: ("Shotengai", 13.5, false)),
        new("full_gas", "exhaust at full gas", 0, 0, 0, 1.3f, 1, Beside: new(-5.5f, -1.8f, 1.2f), Street: ("Shotengai", 13.5, false)),
        new("full_follow", "full gas, from the driving camera", 0, 0, 0, 1.3f, 1, Street: ("Shotengai", 13.5, false)),
        new("look_ahead", "no arrow key: ahead", 0, 0, 0, 1.2f, 1, Street: ("Ekimae", 740, true)),
        new("look_right", "right arrow: to the car's right", 0, 0, 0, 1.2f, 1, Arrows: new(1, 0), Street: ("Ekimae", 740, true)),
        new("look_behind", "down arrow: behind", 0, 0, 0, 1.2f, 1, Arrows: new(0, -1), Street: ("Ekimae", 740, true)),
        new("look_left", "left arrow: to the car's left", 0, 0, 0, 1.2f, 1, Arrows: new(-1, 0), Street: ("Ekimae", 740, true)),
        new("car_behind", "from behind", 0, 0, 0, On: ("Wangan", .7, false)),
        new("car_front", "front quarter", 0, 0, 0, On: ("Wangan", .7, false), Beside: new(5.2f, -4.4f, 1.9f)),
        new("car_side", "side", 0, 0, 0, On: ("Wangan", .7, false), Beside: new(0, -7, 1.1f)),
        new("car_back", "rear quarter", 0, 0, 0, On: ("Wangan", .7, false), Beside: new(-5.2f, -4.4f, 1.9f)),
        new("cars", "the cars that G shows", 0, 0, 0, 1.2f, 1, Cars: true, Street: ("Ekimae", 740, true)),
        new("pause", "paused", 0, 0, 0, 1.2f, 1, Paused: true, Street: ("Ekimae", 740, true)),
        new("to_sun", "main road, toward the evening sun", 0, 0, 0, Street: ("Ekimae", 800, true)),
        new("from_sun", "main road, toward the morning sun", 0, 0, 0, Street: ("Ekimae", 560, false)),
        new("fw_ramp", "from Sakura onto the freeway", 0, 0, 0, On: ("Wangan", .042, false)),
        new("fw_sign", "freeway to Watase, first sign", 0, 0, 0, On: ("Wangan", .19, false)),
        new("fw_mid", "freeway to Watase, half way", 0, 0, 0, On: ("Wangan", .5, false)),
        new("fw_arrive", "arriving at Minato", 0, 0, 0, On: ("Wangan_kita", .61, false)),
        new("fw_enter", "from the freeway into Minato", 0, 0, 0, On: ("Wangan_kita", .94, false)),
        new("fw_back", "freeway to Sakura, half way", 0, 0, 0, On: ("Wangan", .5, true)),
        new("fw_home", "arriving at Sakura", 0, 0, 0, On: ("Wangan", .15, true)),
        new("asahi", "freeway to Shinto", 0, 0, 0, On: ("Asahi", .5, false)),
        new("shinto_far", "arriving at Shinto", 0, 0, 0, On: ("Asahi", .84, false)),
        new("shinto_in", "from the freeway into Shinto", 0, 0, 0, On: ("Asahi", .985, false)),
        new("kita", "freeway to Teramachi", 0, 0, 0, On: ("Kita", .5, false)),
        new("tera_far", "arriving at Teramachi", 0, 0, 0, On: ("Kita", .88, false)),
        new("yamate", "freeway to Midori", 0, 0, 0, On: ("Yamate", .5, false)),
        new("midori_far", "arriving at Midori", 0, 0, 0, On: ("Yamate", .88, false)),
        new("nishi", "freeway to Sakura from Midori", 0, 0, 0, On: ("Nishi", .5, false)),
        new("sakura_far", "arriving at Sakura from the west", 0, 0, 0, On: ("Nishi", .93, false)),
        new("tunnel_in", "Aozora, into the first tunnel", 0, 0, 0, On: ("Aozora", .24, false)),
        new("tunnel", "Aozora, in the tunnel", 0, 0, 0, On: ("Aozora", .5, false)),
        new("tunnel_out", "Aozora, out of the tunnel toward Tenjin", 0, 0, 0, On: ("Aozora", .67, false)),
        new("tunnel_sea", "Asahi, in the second tunnel", 0, 0, 0, On: ("Asahi", .55, false)),
        new("tenjin_far", "arriving at Tenjin", 0, 0, 0, On: ("Aozora", .85, false)),
        new("pass_south", "Tatsumi, up to the pass", 0, 0, 0, On: ("Tatsumi", .4, false)),
        new("pass", "Tatsumi, at the pass", 0, 0, 0, On: ("Tatsumi", .5, false)),
        new("hairpins", "Tatsumi, down the switchbacks", 0, 0, 0, On: ("Tatsumi", .6, false)),
        new("yunagi", "Yunagi, over the plain to Shinto", 0, 0, 0, On: ("Yunagi", .5, false)),
        new("minato_street", "Minato, main road", -3.4f, 30, 90, .8f, .6f, In: "Minato"),
        new("minato_quay", "Minato, quay street", 78, 50, 90, .8f, .6f, In: "Minato"),
        new("shinto_street", "Shinto, below the elevated road", 0, 0, 0, .8f, .6f, In: "Shinto", Street: ("Showa_dori", 480, false)),
        new("shinto_ginza", "Shinto, Chuo_dori", 0, 0, 0, .8f, .6f, In: "Shinto", Street: ("Chuo_dori", 60, false)),
        new("shinto_tower", "Shinto, toward the radio tower", 0, 0, 0, .4f, .6f, In: "Shinto", Street: ("Showa_dori", 760, false)),
        new("tera_street", "Teramachi, main road", 150, -3.4f, 180, .8f, .6f, In: "Teramachi"),
        new("tera_sando", "Teramachi, toward the pagoda", 88.3f, 15, 90, .4f, .5f, In: "Teramachi"),
        new("midori_street", "Midori, main road", -3.4f, 150, 270, .8f, .6f, In: "Midori"),
        new("midori_school", "Midori, school street", -20, 126.6f, 180, .3f, .4f, In: "Midori"),
        new("over_minato", "Minato from above", 0, 0, 0, Eye: new(-90, -70, 80), Target: new(30, 80, 0), In: "Minato"),
        new("over_shinto", "Shinto from above", 0, 0, 0, Eye: new(-260, -330, 170), Target: new(150, 20, 10), In: "Shinto"),
        new("over_tera", "Teramachi from above", 0, 0, 0, Eye: new(-20, -100, 65), Target: new(90, 40, 0), In: "Teramachi"),
        new("over_midori", "Midori from above", 0, 0, 0, Eye: new(110, -40, 75), Target: new(-20, 90, 0), In: "Midori"),
        new("over_merge", "where the freeway leaves Sakura", 0, 0, 0, Eye: new(740, 60, 65), Target: new(850, 245, 6)),
        new("over_shopping", "shopping street from above", 0, 0, 0, Eye: new(-95, -40, 45), Target: new(-35, 90, 4)),
        new("over_old", "old town from above", 0, 0, 0, Eye: new(120, 90, 40), Target: new(45, 150, 4)),
        new("parked", "a parked car, before a hit", .9f, 0, 0, .3f, Street: ("Old_road", 436, false)),
        new("parked_hit", "a parked car, just hit", .9f, 0, 0, 3.1f, 1, Street: ("Old_road", 436, false)),
        new("parked_after", "a parked car, after a hit", .9f, 0, 0, 3.1f, 1, Seconds2: 1.5f, Throttle2: -.6f, Street: ("Old_road", 436, false)),
        new("parked_truck", "a parked truck in Tenjin, before a hit", 147.45f, -150, 90, .3f, In: "Tenjin"),
        new("parked_truck_hit", "a parked truck in Tenjin, just hit", 147.45f, -150, 90, 2.9f, 1, In: "Tenjin"),
        new("parked_truck_after", "a parked truck in Tenjin, after a hit", 147.45f, -150, 90, 2.9f, 1, Seconds2: 1.5f, Throttle2: -.6f, In: "Tenjin"),
        new("tree_before", "just before a tree", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Leaf, 28, -3.2f, 0)),
        new("tree_hit", "a tree, 0.5 s after the hit", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Leaf, 28, 9, .5f)),
        new("tree_after", "a tree, 2 s after the hit", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Leaf, 28, 9, 2)),
        new("tree_soft", "a tree, 1 s after a slow hit", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Leaf, 5, 9, 1)),
        new("tree_driver", "a tree, 1.5 s after the hit, from the driving camera", 0, 0, 0, On: ("Yunagi", .5, false), Talk: g => g.DriveInto(BitKind.Leaf, 28, 9, 1.5f)),
        new("cedar_driver", "a cedar, 1.5 s after the hit, from the driving camera", -18.5f, -140, 100, Talk: g => g.DriveInto(BitKind.Needle, 24, 9, 1.5f), In: "Yatsuda"),
        new("cherry_before", "just before a cherry tree", -100, -208, 0, Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Petal, 28, -3.2f, 0), In: "Tenjin"),
        new("cherry_hit", "a cherry tree, 1.5 s after the hit", -100, -208, 0, Beside: new(-14, 9, 2), Talk: g => g.DriveInto(BitKind.Petal, 28, 9, 1.5f), In: "Tenjin"),
        new("cherry_driver", "a cherry tree, 1.5 s after the hit, from the driving camera", -100, -208, 0, Talk: g => g.DriveInto(BitKind.Petal, 28, 9, 1.5f), In: "Tenjin"),
        new("bush_before", "just before a bush", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-7, 5, 2.2f), Talk: g => g.DriveInto(null, 28, -3.2f, 0)),
        new("bush_past", "just past a bush", 0, 0, 0, On: ("Yunagi", .5, false), Beside: new(-7, 5, 2.2f), Talk: g => g.DriveInto(null, 28, 4, 0)),
        new("bush_driver", "just past a bush, from the driving camera", 0, 0, 0, On: ("Yunagi", .5, false), Talk: g => g.DriveInto(null, 28, 4.5f, 0)),
        new("wreck", "after six hard hits", 0, 0, 0, 1.2f, 1, Talk: Wrecked, Street: ("Shotengai", 13.5, false)),
        new("wreck_front", "after six hard hits, from the front", 0, 0, 0, 1.2f, 1, Beside: new(4.2f, 3, 1.8f), Talk: Wrecked, Street: ("Ekimae", 100, false)),
        new("wreck_parts", "parts that fell off", 0, 0, 0, 1.2f, 1, Beside: new(10, .6f, 2.4f), Talk: Shed, Street: ("Shotengai", 13.5, false)),
        new("vending_before", "a vending machine, before the hit", 0, 0, 0, Beside: new(8.5f, -5.5f, 2.8f), Talk: g => g.DriveIntoMachine(35, 5, 0), Street: ("Shotengai", 13.5, false)),
        new("vending_after", "a vending machine, 3 s after a hit", 0, 0, 0, Beside: new(8.5f, -5.5f, 2.8f), Talk: g => g.DriveIntoMachine(35, 0, 3), Street: ("Shotengai", 13.5, false)),
        new("vending_push", "a vending machine, 3 s after a slow hit", 0, 0, 0, Beside: new(8.5f, -5.5f, 2.8f), Talk: g => g.DriveIntoMachine(12, 0, 3), Street: ("Shotengai", 13.5, false)),
        new("vending_0", "a vending machine, before a hard hit", 0, 0, 0, To: "sports", Talk: g => g.DriveIntoMachine(60, 3.5f, 0), Street: ("Shotengai", 13.5, false)),
        new("vending_1", "0.1 s after the hit", 0, 0, 0, To: "sports", Talk: g => g.DriveIntoMachine(60, 0, .1f), Street: ("Shotengai", 13.5, false)),
        new("vending_2", "0.3 s after the hit", 0, 0, 0, Talk: g => g.After(.2f), Stays: true),
        new("vending_3", "0.6 s after the hit", 0, 0, 0, Talk: g => g.After(.3f), Stays: true),
        new("vending_4", "1.0 s after the hit", 0, 0, 0, Talk: g => g.After(.4f), Stays: true),
        new("vending_5", "3.0 s after the hit", 0, 0, 0, Talk: g => g.After(2f), Stays: true),
        new("loose_bench_before", "a planter and a bench before the hit", 0, 0, 0, Eye: new(42.8f, 132.5f, 3f), Target: new(44.6f, 121.5f, 0f), In: "Jokamachi", Street: ("Honmachi", 88, false)),
        new("loose_planter_before", "a planter before the hit", 0, 0, 0, Eye: new(44.5f, 129, 3.4f), Target: new(50.5f, 124, 0), In: "Jokamachi", Street: ("Honmachi", 80, false)),
        new("loose_planter", "a planter, 2 s after a hit at 35 km/h", 0, 0, 0, Eye: new(44.5f, 129, 3.4f), Target: new(50.5f, 124, 0), Talk: g => g.DriveIntoMachine(35, 0, 2, "planter", 0), In: "Jokamachi", Street: ("Honmachi", 95, false)),
        new("loose_bench", "a bench, 2 s after a hit at 35 km/h", 0, 0, 0, Eye: new(42.8f, 132.5f, 3f), Target: new(44.6f, 121.5f, 0f), Talk: g => g.DriveIntoMachine(35, 0, 2, "shopbench", 0), In: "Jokamachi", Street: ("Honmachi", 103, false)),
        new("traffic_front", "a car of the traffic, after seven hard hits in front", 0, 0, 0, Beside: new(5.2f, -4.2f, 2.0f), Talk: g => Ruined(g, "carbody", false), Hits: true, Street: ("Ekimae", 740, true)),
        new("traffic_side", "a car of the traffic, after hard hits on its right side", 0, 0, 0, Beside: new(2.2f, -5.2f, 1.7f), Talk: g => Ruined(g, "carbody", true), Hits: true, Street: ("Ekimae", 740, true)),
        new("traffic_far", "a car of the traffic, after seven hard hits in front, from the road", 0, 0, 0, Beside: new(-12, -4.5f, 3.2f), Talk: g => Ruined(g, "carbody", false), Hits: true, Street: ("Ekimae", 740, true)),
        new("taxi_front", "a taxi that is a wreck, hit in front", 0, 0, 0, Beside: new(5.8f, -4.4f, 2.1f), Talk: g => Ruined(g, "taxibody", false), Hits: true, Street: ("Ekimae", 740, true)),
        new("taxi_side", "a taxi that is a wreck, hit on its right side", 0, 0, 0, Beside: new(2.2f, -5.8f, 1.8f), Talk: g => Ruined(g, "taxibody", true), Hits: true, Street: ("Ekimae", 740, true)),
        new("truck_front", "a small truck that is a wreck, hit in front", 0, 0, 0, Beside: new(5.4f, -4.2f, 2.1f), Talk: g => Ruined(g, "truckbody", false), Hits: true, Street: ("Ekimae", 740, true)),
        new("truck_side", "a small truck that is a wreck, hit on its right side", 0, 0, 0, Beside: new(2.2f, -5.4f, 1.8f), Talk: g => Ruined(g, "truckbody", true), Hits: true, Street: ("Ekimae", 740, true)),
        new("boxtruck_front", "a delivery truck that is a wreck, hit in front", 0, 0, 0, Beside: new(8.6f, -5.6f, 2.6f), Talk: g => Ruined(g, "carbody_boxtruck", false), Hits: true, Street: ("Ekimae", 740, true)),
        new("boxtruck_side", "a delivery truck that is a wreck, hit on its right side", 0, 0, 0, Beside: new(3.2f, -8.6f, 2.4f), Talk: g => Ruined(g, "carbody_boxtruck", true), Hits: true, Street: ("Ekimae", 740, true)),
        new("mirror", "reversing", 0, 0, 0, 1.6f, -1, Street: ("Naka", 60, false)),
        new("mirror_quest", "quest", 0, 0, 0, 1.6f, -1, Talk: WithQuest, Street: ("Naka", 60, false)),
        new("mirror_brake", "brake let go while it rolls: reverse gear, no mirror", 0, 0, 0, 3, 1, Seconds2: .8f, Throttle2: -.004f, Street: ("Naka", 60, false)),
        new("mirror_off", "forward again", 0, 0, 0, 1.6f, -1, Seconds2: 3, Throttle2: 1, Street: ("Naka", 60, false)),
        new("quest_town", "a quest that leads through the town", 0, 0, 0, .5f, .5f, Talk: WithQuest, Street: ("Shotengai", 100, true)),
        new("quest_land", "a quest that leads across the land", 0, 0, 0, On: new("Tatsumi", .4f, false), Talk: WithQuest),
        new("quest_goal", "close to where a quest leads", 5.3f, -150, 270, .5f, .5f, Talk: WithQuest, In: "Tenjin"),
        new("map", "the map that M opens", 0, 0, 0, Map: true),
        new("night_avenue", "Tenjin, avenue", -5.3f, -190f, 90, 1.2f, .7f, In: "Tenjin"),
        new("night_fires", "Tenjin, avenue, six wrecks that burn", -5.3f, -190f, 90, Talk: SixBurn, In: "Tenjin"),
        new("fire_catch", "3 s after it caught fire", 0, 0, 0, On: ("Yunagi", .5, false), Talk: g => Catches(g, 3), Fire: new(24, .5f, 4)),
        new("fire_full", "in full fire, 20 s", 0, 0, 0, Talk: g => Wild(g, 17), Stays: true, Fire: new(24, .5f, 4)),
        new("fire_out", "burnt, still smoking, 60 s", 0, 0, 0, Talk: g => Wild(g, 40), Stays: true, Fire: new(24, .5f, 4)),
        new("fire_burnt", "burnt", 0, 0, 0, Talk: g => Wild(g, 100), Stays: true, Fire: new(24, .5f, 4)),
        new("fire_wreck", "a wreck that burns close to a tree, 8 s", 0, 0, 0, On: ("Yunagi", .5, false), Talk: g => BurnsAtTree(g), Beside: new(-9, -9, 4), Hits: true),
        new("fire_wreck2", "and 20 s later", 0, 0, 0, Talk: g => Wild(g, 20), Stays: true, Beside: new(-9, -9, 4), Hits: true),
        new("smoke_ahead", "wreck, wind 3.6 m/s from ahead", 0, 0, 0, On: ("Yunagi", .5, false), Talk: g => BurnsAtTree(g, 30) && Smokes(g, 3.6f, 180), Beside: new(-2, -10, 3), Hits: true),
        new("smoke_ahead_strong", "wreck, wind 12 m/s from ahead", 0, 0, 0, Talk: g => Smokes(g, 12, 180), Stays: true, Beside: new(-2, -10, 3), Hits: true),
        new("smoke_behind", "wreck, wind 3.6 m/s from behind", 0, 0, 0, Talk: g => Smokes(g, 3.6f, 0), Stays: true, Beside: new(3, -10, 3), Hits: true),
        new("smoke_behind_strong", "wreck, wind 12 m/s from behind", 0, 0, 0, Talk: g => Smokes(g, 12, 0), Stays: true, Beside: new(3, -10, 3), Hits: true),
        new("smoke_side", "wreck, wind 3.6 m/s from its right", 0, 0, 0, Talk: g => Smokes(g, 3.6f, 90), Stays: true, Beside: new(10, 2, 3), Hits: true),
        new("smoke_side_strong", "wreck, wind 12 m/s from its right", 0, 0, 0, Talk: g => Smokes(g, 12, 90), Stays: true, Beside: new(10, 2, 3), Hits: true),
        new("smoke_calm", "wreck, wind 1 m/s from its right", 0, 0, 0, Talk: g => Smokes(g, 1, 90), Stays: true, Beside: new(10, 2, 3), Hits: true),
        new("smoke_truck", "a small truck that is a wreck, from its left", 0, 0, 0, Beside: new(6.6f, 4.6f, 2.3f), Talk: g => Ruined(g, "truckbody", true) && Smokes(g, 3, -90) && Smokes(g, .3f, -90), Hits: true, Street: ("Ekimae", 740, true)),
        new("smoke_truck_side", "the same, from its right", 0, 0, 0, Talk: g => Smokes(g, .3f, -90), Stays: true, Beside: new(1.6f, -6.4f, 1.8f), Hits: true),
        new("smoke_truck_front", "the same, from ahead", 0, 0, 0, Talk: g => Smokes(g, .3f, -90), Stays: true, Beside: new(6, -2.6f, 2), Hits: true),
        new("smoke_truck_down", "the same, on its left side", 0, 0, 0, Talk: g => Lies(g, -90), Stays: true, Beside: new(5.5f, -5, 2.6f), Hits: true),
        new("smoke_boxtruck", "a delivery truck that is a wreck", 0, 0, 0, Beside: new(8.6f, -5.6f, 2.6f), Talk: g => Ruined(g, "carbody_boxtruck", false) && Smokes(g, 3, -90) && Smokes(g, .3f, -90), Hits: true, Street: ("Ekimae", 740, true)),
        new("smoke_hood", "a car with a hood that is a wreck", 0, 0, 0, Beside: new(5.2f, -4.2f, 2), Talk: g => Ruined(g, "carbody", true) && Smokes(g, .3f, -90), Hits: true, Street: ("Ekimae", 740, true)),
        new("smoke_hood_down", "the same, on its left side", 0, 0, 0, Talk: g => Lies(g, -90), Stays: true, Beside: new(5.5f, -5, 2.6f), Hits: true),
        new("wild_0", "before", 0, 0, 0, On: ("Tatsumi", .625, true), Talk: g => Catches(g, 0, 20, true)),
        new("wild_1", "10 s", 0, 0, 0, Talk: g => Wild(g, 10), Stays: true),
        new("wild_2", "25 s", 0, 0, 0, Talk: g => Wild(g, 15), Stays: true),
        new("wild_3", "45 s", 0, 0, 0, Talk: g => Wild(g, 20), Stays: true),
        new("wild_4", "70 s", 0, 0, 0, Talk: g => Wild(g, 25), Stays: true),
        new("wild_5", "110 s", 0, 0, 0, Talk: g => Wild(g, 40), Stays: true),
        new("wild_6", "200 s", 0, 0, 0, Talk: g => Wild(g, 90), Stays: true),
        new("wild_near", "burnt woods from 60 m", 0, 0, 0, Talk: g => Wild(g, 0), Stays: true, Fire: new(60, -.4f, 22)),
        new("wild_far", "burnt woods from 500 m", 0, 0, 0, Talk: g => Wild(g, 0), Stays: true, Fire: new(490, -.4f, 110)),
        new("night_avenue2", "Tenjin, avenue, further up", -5.3f, -70f, 90, 1.2f, .7f, In: "Tenjin"),
        new("night_avenue3", "Tenjin, avenue, down the hill", 5.3f, 190f, 270, 1.2f, .7f, In: "Tenjin"),
        new("night_shops", "Tenjin, side street", 148.2f, -80f, 90, 1.2f, .7f, In: "Tenjin"),
        new("night_cross", "Tenjin, side street to the avenue", 100f, 71.7f, 180, 1.2f, .7f, In: "Tenjin"),
        new("night_kawabata", "Tenjin, river road", -100f, -208f, 0, 1.2f, .7f, In: "Tenjin"),
        new("night_dark", "quiet road in Yatsuda", -33.5f, -88, 92, Seconds: 1.5f, Throttle: .6f, In: "Yatsuda"),
        new("night_moon", "Yatsuda, toward the moon", 40, -60, 140, In: "Yatsuda"),
        new("night_traffic", "Tenjin, in traffic", -1.6f, -258.4f, 90, Talk: InTraffic, In: "Tenjin"),
        new("night_traffic2", "Tenjin, in traffic", 5.3f, 90f, 270, Talk: InTraffic, In: "Tenjin"),
        new("night_traffic3", "Shinto, in traffic", 0, 0, 0, Talk: InTraffic, In: "Shinto", Street: ("Showa_dori", 300, false)),
        new("night_traffic4", "Tenjin, in traffic", 148.2f, 40f, 90, Talk: InTraffic, In: "Tenjin"),
        new("night_freeway", "freeway to Tenjin", 0, 0, 0, On: ("Aozora", .9, false)),
        new("night_far", "Tenjin, from above the pass", 0, 0, 0, Eye: new(-220, -2700, 430), Target: new(0, 0, 0), In: "Tenjin"),
        new("night_far1", "Shinto, 3 km away, from above Teramachi", 0, 0, 0, Eye: new(-1900, -2700, 190), Target: new(100, 0, 20), In: "Shinto"),
        new("night_far3", "Sakura, 5 km away, over the plain", 0, 0, 0, Eye: new(-4900, 100, 260), Target: new(0, 0, 0), In: "Sakura"),
        new("night_far4", "Shinto, 4.7 km away: only boxes and points", 0, 0, 0, Eye: new(3500, -3100, 230), Target: new(0, 0, 0), In: "Shinto"),
        new("dust_sand", "dust on the beach", 2030, -780, 90, 5f, 1),
        new("dust_sand_side", "dust on the beach, from the side", 2030, -780, 90, 5f, 1, Beside: new(-5, 9, 2.8f)),
        new("over_all", "Sakura from the southwest", 0, 0, 0, Eye: new(-230, -260, 150), Target: new(40, 70, 0)),
    };

    /// <summary>In the playground, counted from its own 0,0.</summary>
    static readonly Shot[] Slopes =
    {
        new("things", "THINGS TO PUSH, at the playground's start", -60, 0, 0),
        new("things_above", "things to push, from above", -60, 0, 0, Eye: new(-60, -14, 9), Target: new(-37, 0, 0)),
        new("things_south", "things to push, toward the south field", -60, 0, 0, Eye: new(-16, -66, 9), Target: new(6, -83, 0)),
        new("things_crates", "into the crates", -60, -8, 0, 3.1f, 1, Beside: new(-4, -6, 2.4f)),
        new("things_car", "into the back of a parked car", -52, 7, 0, 2.45f, 1, Beside: new(-3, -6, 2.4f)),
        new("things_side", "into the side of a parked car", -38, 8.4f, 0, 2.7f, 1, Beside: new(-3, -6, 2.4f)),
        new("things_car_after", "a parked car, hit from behind", -60, 7, 0, 3.05f, 1, Seconds2: 1.9f, Throttle2: -1, Eye: new(-37.2f, 3.8f, 2.2f), Target: new(-33.2f, 7, .7f)),
        new("things_side_after", "a parked car, hit from the side", 2, 8.9f, 180, 3.35f, 1, Seconds2: 1.9f, Throttle2: -1, Eye: new(-27.6f, 12.6f, 1.5f), Target: new(-27.4f, 8f, .5f)),
        new("roof", "off a ramp, onto the roof", -2, 30, 180, 3.5f, 1, Beside: new(-5, -3, 2.6f)),
        new("roof_after", "after a fall on the roof", -2, 30, 180, 3.6f, 1, Seconds2: 3, Beside: new(3.2f, 2.6f, 3.2f)),
        new("things_cones", "into the cones", -64, -6.5f, 0, 2.45f, 1, Beside: new(-3, -5, 2)),
        new("things_barrels", "into the barrels", -21.5f, 6.6f, 0, 1.75f, 1, Beside: new(-4, -6, 2.6f)),
        new("things_deck", "barrels and crates on the first deck", -60, 0, 0, Eye: new(-30, 104, 11), Target: new(-14, 126, 3)),
        new("things_wall", "into the wall of crates", -24, -82, 0, 3.45f, 1, Beside: new(-6, -5, 3)),
        new("overview", "playground", -60, 0, 0, Eye: new(-8, -128, 66), Target: new(38, -18, 0)),
        new("playground_land", "playground and the land around it", -60, 0, 0, Eye: new(-120, -330, 210), Target: new(50, 20, 0)),
        new("field", "SOUTH FIELD and north edge of the playground", -60, 0, 0, Eye: new(45, -365, 205), Target: new(53, -112, 0)),
        new("field_driver", "south field from the driver", -72, -203, 0, 1.2f, .6f),
        new("stairs", "on the stairs", -40, 62, 0, 4.2f, .5f, Beside: new(-3, -9, 2.5f)),
        new("twist", "off the twisted ramp", 78, -125, 0, 4.05f, 1, Beside: new(5, -8, 2)),
        new("wall", "up the wall", 90, 82, 0, 5.6f, 1, Beside: new(-3, -14, 3)),
        new("levels", "LEVELS, from above", -60, 0, 0, Eye: new(48, 8, 118), Target: new(50, 142, 0)),
        new("levels_side", "LEVELS, from the side", -60, 0, 0, Eye: new(-25, 70, 13), Target: new(12, 150, 5)),
        new("levels_top", "on the high road, from the driver", 14, 134, 0, 1.5f, .7f, Height: 10.2f),
        new("levels_under", "under the first deck, from the driver", -44, 124, 0, 2.2f, .5f),
        new("climb", "climbing 14 degrees", -45, 27, 0, 3.95f, 1, Beside: new(-1, -7.5f, 1.6f)),
        new("climb_follow", "climbing 20 degrees, from the driving camera", -45, 38, 0, 3.7f, 1),
        new("air", "in the air", -60, 0, 0, 7.75f, 1, Beside: new(1.5f, -8, .8f)),
        new("air_follow", "in the air, from the driving camera", -60, 0, 0, 7.75f, 1),
        new("landing", "landing", -60, 0, 0, 8.25f, 1, Beside: new(1.5f, -8, 1.2f)),
        new("big_jump_follow", "in the air after the big jump, from the driving camera", -60, -145, 0, 6.0f, 1),
        new("small_jump", "small jump, landing on level ground", -60, -16, 0, 5.75f, 1, Beside: new(1.5f, -8, 1.2f)),
        new("over", "on the overpass", -68, -45, 0, 4.4f, .6f, Beside: new(-6, -10, 3)),
        new("over_follow", "on the overpass, from the driving camera", -68, -45, 0, 4.4f, .6f),
        new("under", "under the overpass", -25.8f, -75, 90, 3.75f, .6f, Beside: new(-9, 2, 2.2f)),
        new("under_follow", "under the overpass, from the driving camera", -25.8f, -75, 90, 3.75f, .6f),
        new("hill", "over the hill", 75, -50, 0, 3.6f, .7f, Beside: new(-4, -8, 2)),
        new("tipped", "tipping over the side of a ramp", 34, -14, 69, 2.85f, 1, Beside: new(-6, 2.2f, 1.8f)),
        new("bank", "in the banked curve", 100, 0, 0, 3, 1, 0, Seconds2: 2.2f, Throttle2: .5f, Steer2: .27f, Beside: new(-9, 6, 3.5f)),
    };

    /// <summary>In the countryside, counted from its own 0,0. Eyes stand where the photos named in Countryside.cs were taken from.</summary>
    static readonly Shot[] Valley =
    {
        new("valley", "YATSUDA, from above, looking north", -18.5f, -140, 100, Eye: new(30, -290, 150), Target: new(0, 0, 0)),
        new("valley_top", "Yatsuda, straight from above", -18.5f, -140, 100, Eye: new(0, -40, 380), Target: new(0, 5, 0)),
        new("valley_start", "Yatsuda, from the driver, at the start", -18.5f, -140, 100),
        new("valley_drive", "Yatsuda, from the driver, along the ditch", -33.5f, -88, 92, 1.5f, .6f),
        new("valley_photo", "standpoint of Jike photo (6): lane, racks, woods, far hill", -18.5f, -140, 100, Eye: new(-32, -101, 5.3f), Target: new(-18, -40, 4.2f)),
        new("valley_terraces", "terraces, as at Oyama Senmaida", -18.5f, -140, 100, Eye: new(-104, 104, 21.5f), Target: new(-52, 66, 8)),
        new("valley_lane", "lane cut through the ridge, as at Jike (kiritoshi)", 71, 46.3f, -24, 1.6f, .5f),
        new("valley_farm", "farm at the foot of the hill, as in Jike photo (9)", -18.5f, -140, 100, Eye: new(22, -26, 6), Target: new(62, -8, 6)),
        new("valley_ford", "through the ford", -2, 112.3f, -11, 2.2f, .5f, Beside: new(4, -6, 2.0f)),
        new("valley_bridge", "on the plank bridge", -7, -40.2f, 6, 2.1f, .5f, Beside: new(4.5f, -6, 1.8f)),
        new("valley_jump", "off the natural jump", -104, 118, 25, 2.35f, 1, Beside: new(1, -8, 1.2f)),
        new("valley_rise", "above the terraces, from the driver", -123.6f, 77, 87, 2.0f, .5f),
        new("dust", "dust on a dirt track", 47.6f, -12, 86, 4.8f, 1),
        new("dust_side", "dust on a dirt track, from the side", 47.6f, -12, 86, 4.8f, 1, Beside: new(-5, 9, 2.8f)),
        new("dust_spin", "dust on a dirt track, sliding in a turn", 47.6f, -12, 86, 2.6f, 1, Seconds2: .7f, Throttle2: 1, Steer2: 1, Beside: new(-5, -6, 2.6f)),
    };

    /// <summary>Its first talk is over, so that a quest shows.</summary>
    static bool WithQuest(CityGame game)
    {
        if (game.Story.Current == null) game.Story.Start("genzo");
        while (game.Story.Talk != null) if (game.Story.Choices.Count > 0) game.Story.Pick(0); else game.Story.Next();
        return true;
    }

    /// <summary>Waits until cars drive toward the car and before it.</summary>
    static bool InTraffic(CityGame game)
    {
        var (sin, cos) = MathF.SinCos(game.Car.Heading);
        for (int most = 4; most > 0; most--)
            for (int n = 0; n < 400; n++)
            {
                var at = game.Car.InWorld;
                int seen = game.Cars!.All.Count(o => o.Speed > 2 && (o.X - at.X) * cos + (o.Y - at.Y) * sin is > 7 and < 45 && Math.Abs((o.Y - at.Y) * cos - (o.X - at.X) * sin) < 9);
                if (seen >= most) return true;
                for (int k = 0; k < 6; k++) game.Drive(default, 1 / 60f);
            }
        return true;
    }

    /// <summary>Damage from all sides, and some time for the steam. The car keeps it while another one is driven.</summary>
    static bool Wrecked(CityGame game)
    {
        for (int i = 0; i < 6; i++)
        {
            float side = i % 2 == 0 ? .5f : -.5f;
            game.Struck(new(new(i < 4 ? 1.5f : -1.5f, side, .5f), new(i < 4 ? -1 : 1, 0, 0), 11, i < 2 ? .2f : 1.4f, i < 2 ? 9 : .75f));
            game.Drive(new(.5f, 0), 1 / 60f);
        }
        game.ChangeTo("sports");
        game.ChangeTo("kei");
        for (int i = 0; i < 90; i++) game.Drive(new(.5f, 0), 1 / 60f);
        return true;
    }

    /// <summary>Loses its mirrors and what is loose in front, and comes to a stop next to it.</summary>
    static bool Shed(CityGame game)
    {
        foreach (float side in new[] { 1f, -1, 1, -1 }) game.Struck(new(new(.5f, side * .74f, .5f), new(0, -side, 0), 9, 1.4f, .75f));
        for (int i = 0; i < 5; i++) game.Struck(new(new(1.5f, i % 2 == 0 ? .5f : -.5f, .5f), new(-1, 0, 0), 13, 1.4f, .75f));
        for (int i = 0; i < 150; i++) game.Drive(new(game.Car.Speed > .5f ? -1 : 0, 0), 1 / 60f);
        return true;
    }

    /// <summary>Stands in the way of a car of the traffic, backs into it, and hits it harder than that from the front or from its right. Then the car drives out of the picture.</summary>
    static bool Ruined(CityGame game, string kind, bool side)
    {
        for (int i = 0; i < 120; i++) game.Drive(default, 1 / 60f);
        var at = game.Car.InWorld;
        var c = game.Cars!.Nearest(at.X, at.Y, o => o.Doing == Doing.Driving && o.Kind.Model == kind && o.Speed > 5 && o.On is { Kind: LinkKind.Lane } on && on.Length - o.Along > 30);
        if (c == null) return false;
        c.Keep = true;                                                   // when the car jumps to it
        Flat way = new(MathF.Cos(c.Heading), MathF.Sin(c.Heading));
        game.Put(new Flat((float)c.X, (float)c.Y) + way * 18, c.Heading, "shot");
        for (int i = 0; i < 600 && c.Speed > .05f; i++) game.Drive(default, 1 / 60f);
        for (int i = 0; i < 300 && c.Doing != Doing.Hit; i++) game.Drive(new(-1, 0), 1 / 60f);
        for (int i = 0; i < 7; i++)
        {
            float off = i % 2 == 0 ? .35f : -.35f;
            game.Bash(c, side && i > 0 ? new(new(c.Kind.Front - (i % 2 == 0 ? .1f : .5f), -c.Kind.Half, .5f), new(0, 1, 0), 16, 1.4f, .75f) : new(new(c.Kind.Nose, off, .5f), new(-1, 0, 0), 16, 1.4f, .75f));
            for (int k = 0; k < 6; k++) game.Drive(new(1, 0), 1 / 60f);
        }
        for (int i = 0; i < 270; i++) game.Drive(new(1, 0), 1 / 60f);
        return true;
    }

    /// <summary>The car goes on along its freeway until so many trees that can burn stand around a point ahead of it, and stands still there. Gives the one closest to that point, and its place in the world.</summary>
    static (Fuel Tree, Flat At) ToTrees(CityGame game, int many, bool back)
    {
        var tour = new Tour(game.Region, !back, 1);
        int from = Enumerable.Range(0, tour.Path.Count).MinBy(i => Flat.DistanceSquared(tour.Path[i], game.Car.InWorld));
        for (int i = 0; i < tour.Path.Count; i += 10)
        {
            int k = (from + i) % tour.Path.Count;
            game.Put(tour.Path[k], tour.Heading(k), "shot");
            game.Drive(default, 1 / 60f);
            var at = game.Car.InWorld + 45 * new Flat(MathF.Cos(game.Car.Heading), MathF.Sin(game.Car.Heading));
            if (game.CanBurn(at, 25) is var trees && trees.Length >= many) return (trees[0], at + new Flat(trees[0].At.X, trees[0].At.Y));
        }
        throw new InvalidOperationException($"no freeway has {many} trees beside it that can burn");
    }

    /// <summary>One of so many trees ahead, beside the freeway, catches fire, and so much time passes.</summary>
    static bool Catches(CityGame game, float seconds, int many = 1, bool back = false)
    {
        var (tree, _) = ToTrees(game, many, back);
        game.Burn(new(tree.X, tree.Y, tree.Trunk, new(3.3f, 1.3f)));
        return Wild(game, seconds);
    }

    /// <summary>So much time passes for what burns.</summary>
    static bool Wild(CityGame game, float seconds)
    {
        for (float t = 0; t < seconds; t += 1 / 60f) game.Drive(default, 1 / 60f);
        return game.Wildfires.Count > 0;
    }

    /// <summary>The wind blows this way for 5 s, in degrees from where the wreck looks.</summary>
    static bool Smokes(CityGame game, float speed, float degrees)
    {
        var (sin, cos) = MathF.SinCos(game.Bashed!.Heading + degrees * MathF.PI / 180);
        game.Blow(new Flat(cos, sin) * speed);
        for (int i = 0; i < 300; i++) game.Drive(default, 1 / 60f);
        return true;
    }

    /// <summary>The last one that was hit is turned over, so many degrees to its right, and smokes for 5 s.</summary>
    static bool Lies(CityGame game, float degrees)
    {
        var hold = game.TurnOver(game.Bashed!, degrees * MathF.PI / 180);
        for (int i = 0; i < 300; i++) { game.Drive(default, 1 / 60f); hold(); }
        return true;
    }

    /// <summary>A car of the traffic becomes a wreck and is put beside a tree, 4 m from it or so many, and burns there for 8 s.</summary>
    static bool BurnsAtTree(CityGame game, float far = 4)
    {
        var (x, y) = ToTrees(game, 1, false).At is var at ? (at.X, at.Y) : default;
        for (int i = 0; i < 1200; i++)
        {
            game.Drive(default, 1 / 60f);
            if (game.Cars!.Nearest(x, y, o => o.Kind.Model == "carbody" && o.Doing != Doing.Parked) is not { } c || Flat.Distance(new(x, y), new((float)c.X, (float)c.Y)) > 60) continue;
            for (int k = 0; k < 6; k++) game.Bash(c, new(new(c.Kind.Nose, 0, .5f), new(-1, 0, 0), 16, 1.4f, .75f));
            for (int k = 0; k < 120; k++) game.Drive(default, 1 / 60f);
            game.Push(c, new(x + far, y));                                 // now it moves by itself
            for (float t = 0; t < 8; t += 1 / 60f) game.Drive(default, 1 / 60f);
            return game.Wildfires.Count == 0;
        }
        return false;
    }

    /// <summary>The first six cars of the traffic that come close before the car burn.</summary>
    static bool SixBurn(CityGame game)
    {
        var at = game.Car.InWorld;
        var ahead = at + 28 * new Flat(MathF.Cos(game.Car.Heading), MathF.Sin(game.Car.Heading));
        int burn = 0;
        for (int n = 0; n < 60 * 120 && burn < 6; n++)
        {
            game.Drive(default, 1 / 60f);
            if (game.Cars!.Nearest(ahead.X, ahead.Y, o => !o.Wrecked && o.Doing != Doing.Parked) is not { } c || Flat.Distance(ahead, new((float)c.X, (float)c.Y)) > 20) continue;
            for (int i = 0; i < 6; i++) game.Bash(c, new(new(c.Kind.Nose, 0, .5f), new(-1, 0, 0), 16, 1.4f, .75f));
            burn++;
        }
        for (int i = 0; i < 180; i++) game.Drive(default, 1 / 60f);
        return burn == 6;
    }

    /// <summary>Counted from the 0,0 of the whole land.</summary>
    static (Shot Shot, float Rise) OnLand(Shot s, Region region)
    {
        if (s.In == null || region.Plan.Hubs.Find(h => h.Name == s.In) is not { } hub) return (s, 0);
        var at = new Vector3((float)hub.X, (float)hub.Y, (float)hub.Rise);
        if (s.Street is { } on)
        {
            var road = hub.Roads.Find(r => r.Name == on.Road)!;
            int way = on.Back ? -1 : 1;
            var (x, y) = road.At(on.At, 0);
            var (dx, dy) = road.Way(on.At);
            double left = s.X + road.Class switch { "main" => 3, "street" => 1.6, "quiet" or "old" => 1.25, _ => .95 };
            s = s with { X = (float)(x - dy * way * left), Y = (float)(y + dx * way * left), Degrees = s.Degrees + (float)(Math.Atan2(dy * way, dx * way) * 180 / Math.PI) };
        }
        return (s with { X = s.X + at.X, Y = s.Y + at.Y, Eye = s.Eye + at, Target = s.Target + at }, at.Z);
    }

    /// <summary>Round the middle of Sakura for the bench, on the left side of every road, counted from the 0,0 of the land.</summary>
    static Flat[] Round(Region region)
    {
        var at = new List<Flat>();
        foreach (var (road, from, to) in new[] { ("Ekimae", 520, 655), ("Old_road", 670, 440), ("Shotengai", 295, 12) })
            for (int u = from; from < to ? u <= to : u >= to; u += from < to ? 12 : -12)
            {
                var (s, _) = OnLand(new("", "", 0, 0, 0, In: "Sakura", Street: (road, u, from > to)), region);
                at.Add(new(s.X, s.Y));
            }
        at.Add(at[0]);
        return at.ToArray();
    }

    /// <summary>Where the car stands to measure or count: in a street of Sakura, on an avenue of Shinto or Tenjin, on a freeway, or in Yatsuda's valley with a view over the towns to the big city.</summary>
    internal static (Flat At, float Heading) Standing(string place, Region region)
    {
        switch (place)
        {
            case "Sakura":
                var (s, _) = OnLand(new("", "", 0, 0, 0, In: "Sakura", Street: ("Ekimae", 520, false)), region);
                return (new(s.X, s.Y), MathHelper.ToRadians(s.Degrees));
            case "Shinto":
                var (d, _) = OnLand(new("", "", 0, 0, 0, In: "Shinto", Street: ("Showa_dori", 480, false)), region);
                return (new(d.X, d.Y), MathHelper.ToRadians(d.Degrees));
            case "Tenjin":
                var hub = region.Plan.Hubs.Find(h => h.Name == "Tenjin")!;
                return (new((float)hub.X - 5.3f, (float)hub.Y - 190), MathF.PI / 2);
            case "freeway":
                // on Asahi, between towns: a place where a whole city is in view measures that city, and has a line of its own in budget.txt
                return Standing("Asahi at 1100 toward Shinto", region);
            case "Yatsuda north": return (Countryside.Start.Position + Countryside.InCity, MathF.PI / 2);
            // a street of a town, as in Sakura.Nishi_ura 50 ahead
            case var _ when place.Split('.', ' ') is [var town, var street, var at, "ahead" or "back"]:
                var (t, _) = OnLand(new("", "", 0, 0, 0, In: town, Street: (street, float.Parse(at, System.Globalization.CultureInfo.InvariantCulture), place.EndsWith("back"))), region);
                return (new(t.X, t.Y), MathHelper.ToRadians(t.Degrees));
            // a road between towns, as in Asahi at 8560 toward Shinto: in its outer lane, meters from the town that the plan names first
            case var _ when place.Split(' ') is [var road, "at", var m, "toward", var to] && region.Freeways.Find(f => f.Plan.Name == road) is { } f:
                double along = double.Parse(m, System.Globalization.CultureInfo.InvariantCulture);
                bool on = to == f.Plan.To.Hub.Name;
                var way = f.Line.Way(along);
                var (x, y) = f.Line.At(along, on ? f.Lane(1, along) : -f.Lane(1, along));
                return (new((float)x, (float)y), MathF.Atan2((float)(on ? way.Y : -way.Y), (float)(on ? way.X : -way.X)));
            default: throw new FormatException($"no place is called {place}");
        }
    }

    readonly string? _dir;
    readonly Action<Color[]>? _seen;
    public string? Picture { get; init; }
    /// <summary>A city that is not the one in city.txt.</summary>
    public Region? City { get; init; }
    /// <summary>The city of the files in the current folder, from CityGame.Play, when whoever asks for the pictures has built it already.</summary>
    public BuiltRegion? Built { get; init; }
    /// <summary>Takes the pictures instead of files. Cell: where each goes.</summary>
    public Sheet? Sheet { get; init; }
    public Func<int, int> Cell { get; init; } = i => i;
    /// <summary>With several sheets: on which one each picture goes, in place of Sheet.</summary>
    public Func<int, Sheet>? On { get; init; }
    /// <summary>Without dials, map and keys, as "plain" in a file of stage.</summary>
    public bool Plain { get; init; }
    internal Sheet? SheetNow => On != null && _shot >= 0 && _shot < _shots.Length ? On(_shot) : Sheet;
    /// <summary>With a sheet: also each picture as a file.</summary>
    public bool Singles { get; init; }
    readonly string[]? _only;
    readonly Shot[] _shots;
    /// <summary>Cars drive around. The pictures of citycli stay without, so that they show the city alone and come out the same again.</summary>
    public bool Traffic { get => _withTraffic ?? !Ordered && !_alone; init => _withTraffic = value; }
    readonly bool? _withTraffic;
    readonly bool _alone;
    readonly string? _follow;                // --follow: pictures of one car of the traffic, for a whole trip
    TrafficCar? _followed;
    float _since;
    /// <summary>--large: twenty copies of the region, each built on its own, to try a larger world. Where they stand; empty: only the real one.</summary>
    public readonly Flat[] World = [];
    public readonly bool Ordered;
    /// <summary>Every shot is the next frame, as when someone plays. Otherwise each stands still for three, so nothing that is left from the frame before shows.</summary>
    public bool Film { get; init; }
    public readonly bool Bench;
    /// <summary>The one to drive, a file in cars/. Null: the one in handling.txt.</summary>
    public string? Car { get; init; }
    public readonly double? Hour;
    /// <summary>--sharpness: how many pixels of the scene for each one of the picture. Null: as many as in the game.</summary>
    public float? Super { get; set; }
    public readonly int[] Size = { 1280, 720 };
    readonly FrameTimer _timer = new(120, 600);
    static readonly string[] Benches = { "Sakura", "Sakura", "Shinto", "Shinto", "freeway", "freeway", "Yatsuda", "Yatsuda", "Tenjin", "Tenjin", "Yatsuda north", "Yatsuda north", "Yatsuda north, 17:42", "Yatsuda north, 17:42" };
    Flat[] _round = [];
    int _toward, _along;
    Tour? _tour;
    int _shot = -1, _wait, _n = -1;

    /// <summary>Takes these pictures. Name: the file, without .png. Label: written on the picture as it is. seen: gets the
    /// pixels of each, and only the first is saved, as Picture.</summary>
    public CityRuns(IEnumerable<Shot> shots, string folder, double? hour, Action<Color[]>? seen = null, Point? size = null)
    {
        _seen = seen;
        if (size is { } z) Size = new[] { z.X, z.Y };
        (_shots, _dir, Hour, Ordered) = (shots.ToArray(), folder, hour, true);
        Directory.CreateDirectory(folder);
    }

    /// <summary>For every car in cars/ one picture after changing to it, and one of the van with one side on the sidewalk. The last ones, since the car stays.</summary>
    static IEnumerable<Shot> Changes() => CityFiles.Cars(CityFiles.FindRoot()).Select(f => Path.GetFileNameWithoutExtension(f))
        .Select(n => new Shot("change_" + n, "changed to " + n, 0, 0, 0, 1.2f, 1, To: n, In: "Sakura", Street: ("Ekimae", 740, true)))
        .Append(new("change_curb", "changed to the van, one side on the sidewalk", 2.6f, 0, 0, .3f, .3f, To: "van", In: "Sakura", Street: ("Shotengai", 40, false)));

    /// <summary>A state of states.txt that the game begins in, with a story and a purse of its own. Or null.</summary>
    public string? State { get; }

    public CityRuns(string[] args)
    {
        if (Array.IndexOf(args, "--drive") is >= 0 and var d) _driveFile = args[d + 1];
        if (Array.IndexOf(args, "--car") is >= 0 and var c) Car = args[c + 1];
        if (Array.IndexOf(args, "--state") is >= 0 and var st && st + 1 < args.Length) State = args[st + 1];
        _alone = args.Contains("--no-traffic") || _driveFile != null && !Session.Read(_driveFile).Events.Exists(e => e.Kind == "traffic");
        if (Array.IndexOf(args, "--follow") is >= 0 and var t) Directory.CreateDirectory(_follow = args[t + 1]);
        if (Array.IndexOf(args, "--every") is >= 0 and var e) _every = int.Parse(args[e + 1]);
        if (args.Contains("--large")) World = Enumerable.Range(0, 20).Select(i => new Flat(i % 5 * 4600, i / 5 * 5000)).ToArray();
        if (Array.IndexOf(args, "--cross") is >= 0 and var x) _cross = Array.ConvertAll(args[x + 1].Split(','), float.Parse);
        if (Array.IndexOf(args, "--night-drive") is >= 0 and var nd) { Directory.CreateDirectory(_nightDrive = args[nd + 1]); if (args.Length > nd + 2 && double.TryParse(args[nd + 2], System.Globalization.CultureInfo.InvariantCulture, out double sec)) _nightSeconds = sec; }
        _nightBench = args.Contains("--night-bench");
        if (args.Contains("--costs")) _costs = new() { Reverse = args.Contains("--reverse"), Gl = args.Contains("--gl"), List = args.Contains("--list"), Most = Array.IndexOf(args, "--list") is >= 0 and var l && l + 1 < args.Length && int.TryParse(args[l + 1], out int most) ? most : 12 };
        if (args.Contains("--alone")) CityGen.Beside.BeAlone();              // as in a browser
        if (Array.IndexOf(args, "--memory") is >= 0 and var m) _memory = new(args.Length > m + 1 && !args[m + 1].StartsWith("--") ? args[m + 1] : null);
        _sharpBench = args.Contains("--sharpness-bench");
        if (Array.IndexOf(args, "--rounds") is >= 0 and var r) _rounds = int.Parse(args[r + 1]);
        if (Array.IndexOf(args, "--way") is >= 0 and var wy) CityCelTest.Turns.Way = int.Parse(args[wy + 1]);          // the other way all the time, for pictures of it
        _plain = args.Contains("--no-msaa");
        if (Array.IndexOf(args, "--msaa") is >= 0 and var ms) Samples = int.Parse(args[ms + 1]);
        if (args.Contains("--own-draws")) OwnDraws.On = true;
        if (args.Contains("--monogame-draws")) OwnDraws.On = false;
        if (Array.IndexOf(args, "--weather") is >= 0 and var we) _weather = MarkWeather.Parse(args[we + 1]);       // as a mark has it in marks.txt, for any run
        if (args.Contains("--turns")) _turns = new(Array.IndexOf(args, "--places") is >= 0 and var ps ? args[ps + 1].Split(',') : ["Sakura", "Tenjin"], Array.IndexOf(args, "--rounds") >= 0 ? _rounds : 24, args.Contains("--wait"), args.Contains("--own-draws"), _plain ? 0 : Samples);
        Bench = _turns != null || _sharpBench || _costs != null || _memory != null || _nightBench || args.Contains("--bench") || _driveFile != null || _cross != null;
        _shots = Places.Select(s => s with { In = s.In ?? "Sakura" }).Concat(Slopes.Select(s => s with { In = "Playground" })).Concat(Valley.Select(s => s with { In = "Yatsuda" })).Concat(Changes()).ToArray();
        int i = Array.IndexOf(args, "--shots");
        if (i >= 0) Directory.CreateDirectory(_dir = args[i + 1]);
        if (Array.IndexOf(args, "--size") is >= 0 and var z) Size = Array.ConvertAll(args[z + 1].Split('x'), int.Parse);
        if (Array.IndexOf(args, "--hour") is >= 0 and var h) Hour = Day.Clock(args[h + 1]) ?? throw new ArgumentException("--hour needs a time as 14:00");
        if (Array.IndexOf(args, "--sharpness") is >= 0 and var u) Super = float.Parse(args[u + 1], System.Globalization.CultureInfo.InvariantCulture);
        if (Array.IndexOf(args, "--only") is >= 0 and var o) _only = args[o + 1].Split(',');
        // --turn night_far1,24,0.01: so many pictures from that place's eye, each turned so many degrees further to the right, as <name>_00 and on. A fourth number: each is taken so many seconds later than the one before, for what moves by itself
        if (Array.IndexOf(args, "--turn") is >= 0 and var tu && args[tu + 1].Split(',') is [var from, var count, var step, ..] turn && Array.Find(_shots, s => s.Name == from) is { Eye: { } eye } turned)
        {
            var more = Enumerable.Range(0, int.Parse(count)).Select(k =>
            {
                var (sin, cos) = Math.SinCos(-k * double.Parse(step, System.Globalization.CultureInfo.InvariantCulture) * Math.PI / 180);
                var to = turned.Target - eye;
                return turned with { Name = $"{from}_{k:D2}", Seconds = turn.Length > 3 ? k * float.Parse(turn[3], System.Globalization.CultureInfo.InvariantCulture) : 0, Target = eye + new Vector3((float)(to.X * cos - to.Y * sin), (float)(to.X * sin + to.Y * cos), to.Z) };
            }).ToArray();
            (_shots, _only) = (_shots.Concat(more).ToArray(), more.Select(s => s.Name).ToArray());
        }
    }

    // ---- --drive: a recorded drive again, from which every so many steps a place is drawn some times
    const int Times = 5;
    readonly Costs? _costs;                  // --costs
    readonly Turns? _turns;                  // --turns
    readonly TownMemory? _memory;            // --memory
    readonly string? _driveFile;
    public const int Every = 240;
    readonly int _every = Every;
    readonly double[] _ms = new double[Times], _cpu = new double[Times];
    Again? _drive;
    int _time = Times - 1;
    long _began;

    /// <summary>Drives a recording again in the game.</summary>
    public sealed class Again(Session session)
    {
        int _event;
        public int Step { get; private set; }

        /// <summary>So many steps more. False: it ended before.</summary>
        public bool Go(CityGame game, int steps)
        {
            if (Step == 0) { game.Blow(default(Flat)); game.TakeGas(null); }     // a recording from before there was wind or gas says nothing about it
            for (int k = 0; k < steps; k++)
            {
                if (Step == session.Steps.Count) return false;
                var s = session.Steps[Step++];
                for (; _event < session.Events.Count && session.Events[_event].Step <= s.Number; _event++)
                {
                    var e = session.Events[_event];
                    if (e.Kind == "placed") game.Put(e.Place.Position, e.Place.Heading, height: e.Place.Height);
                    else if (e.Kind == "car") game.DriveFile(e.Files[1].Name);
                    else if (e.Kind == "wind") game.Blow(e.Wind);
                    else if (e.Kind == "gas") game.TakeGas(e.Liters);
                }
                game.Drive(s.Input, (float)CarPhysics.Car.Step);
            }
            return true;
        }
    }

    bool NextPlace(CityGame game)
    {
        if (++_time < Times) return true;
        _time = 0;
        _drive ??= new(Session.Read(_driveFile!));
        if (!_drive.Go(game, _every)) return false;
        game.Settle();
        return true;
    }

    // ---- --night-drive DIR: along the freeway into Tenjin and up a side street, ten pictures a second of driving
    readonly string? _nightDrive;
    readonly double _nightSeconds = 33;

    bool NextOfNightDrive(CityGame game)
    {
        _n++;
        if (_n == 0)
        {
            _tour = new Tour(game.Region, true, 1);
            var leg = _tour.Legs.First(l => l.Freeway.Plan.Name == "Aozora");
            _tour.Begin(leg.From + (int)((leg.To - leg.From) * .7));
            // with --night the game itself has begun there
            if (!game.BeganAtNight) { game.Put(_tour.Path[_tour.At], _tour.Heading(_tour.At)); game.At(Hour ?? 21); }
        }
        if (_n == 26 * 60) 
        {
            var (s, _) = OnLand(Array.Find(_shots, s => s.Name == "night_cross")!, game.Region);
            game.Put(new(s.X, s.Y), MathF.PI);
        }
        game.Drive(_n < 26 * 60 ? _tour!.Follow(game.Car, 20) : new(.5f, 0), 1 / 60f);
        return _n < _nightSeconds * 60;
    }

    // ---- --night-bench: day and night in turns at the same places, and the night without one of its parts. The car stands still
    readonly bool _nightBench;
    string[] NightPlaces => _only ?? AllNightPlaces;
    static readonly string[] AllNightPlaces = { "night_avenue", "night_avenue3", "night_cross", "night_dark", "night_freeway", "night_far1", "night_far4", "night_fires" };
    static readonly string[] Ways = { "day 14:00", "night 21:00", "without windows", "without lamp light", "without headlights", "without far towns", "only the moon", "without light of fires" };
    const int Turns = 8, InTurn = 14, Skipped = 4;
    readonly List<double>[] _nightMs = Enumerable.Range(0, 8 * 2).Select(_ => new List<double>()).ToArray();
    readonly int[] _nightDraws = new int[8];
    int _nightAt = -1;

    bool NextOfNight(CityGame game)
    {
        _n++;
        int one = Ways.Length * InTurn, all = one * Turns, place = _n / all, i = _n % all;
        if (place >= NightPlaces.Length) return false;
        if (place != _nightAt)
        {
            _nightAt = place;
            var (s, _) = OnLand(Array.Find(_shots, s => s.Name == NightPlaces[place])!, game.Region);
            if (s.On is { } on)
            {
                var tour = new Tour(game.Region, !on.Back, 1);
                var leg = tour.Legs.First(l => l.Freeway.Plan.Name == on.Freeway);
                tour.Begin(leg.From + (int)((leg.To - leg.From) * on.Share));
                game.Put(tour.Path[tour.At], tour.Heading(tour.At));
            }
            else if (s.X != 0) game.Put(new(s.X, s.Y), MathHelper.ToRadians(s.Degrees));
            game.Drive(default, .02f);
            s.Talk?.Invoke(game);
            game.Look(s.Eye, s.Target);
        }
        int way = i / InTurn % Ways.Length;
        game.At(way == 0 ? 14 : 21);
        (Night.Windows, Night.Pools, Night.Beam, Night.Far, Night.Fires) = (way is not (2 or 6), way is not (3 or 6), way is not (4 or 6), way is not (5 or 6), way != 7);
        return true;
    }

    void NightFrame(long start, CelRenderer renderer, CityGame game)
    {
        int one = Ways.Length * InTurn, all = one * Turns, i = _n % all, turn = i / one, way = i / InTurn % Ways.Length;
        bool wait = turn % 2 == 1;
        if (wait) FrameTimer.Finish();
        long now = Stopwatch.GetTimestamp();
        if (i % InTurn >= Skipped && turn > 1) _nightMs[way * 2 + (wait ? 1 : 0)].Add(Stopwatch.GetElapsedTime(_began, now).TotalMilliseconds);
        _nightDraws[way] = renderer.DrawCalls;
        _began = now;
        if (i != all - 1) return;
        Console.WriteLine($"{NightPlaces[_nightAt]}  {game.NightCount}");
        for (int w = 0; w < Ways.Length; w++)
        {
            string Of(int k) { var l = _nightMs[k]; l.Sort(); return FormattableString.Invariant($"mean {l.Average():F2} ms, median {l[l.Count / 2]:F2}, worst 1 % {l[^(1 + l.Count / 100)]:F1}"); }       // a median alone hides frames that pile up
            Console.WriteLine(FormattableString.Invariant($"  {Ways[w],-20} {Of(w * 2)}, with glFinish {Of(w * 2 + 1)}, {_nightDraws[w]} draws"));
        }
        foreach (var l in _nightMs) l.Clear();
    }

    // ---- --sharpness-bench: the steps of Sharpness in turns, some of them without MSAA or with another limit for the frames that wait for the card. The car stands still, and the traffic runs.
    // Each block has its time of day, so that those in which other programs drew can be left out. Windows counts that as "GPU Engine".
    readonly bool _sharpBench;
    readonly int _rounds = 4;
    static readonly (float Super, int Samples, int Queue)[] SharpWays = [.. Sharpness.Steps.Select(s => (s, 4, 2)), (2, 2, 2), (2, 0, 2), (1, 0, 2), (.5f, 0, 2), (2, 4, 1), (2, 4, 100), (1, 4, 1), (1, 4, 100)];
    static readonly string[] SharpPlaces = { "Sakura", "Tenjin", "Yatsuda north" };
    const int SharpBlock = 120, SharpSkipped = 20;
    readonly double[] _sharpMs = new double[SharpBlock - SharpSkipped];
    double _sharpMain;
    DateTime _sharpFrom;

    bool NextOfSharp(CityGame game)
    {
        _n++;
        int one = SharpWays.Length * SharpBlock, place = _n / one % SharpPlaces.Length;
        if (_n >= one * SharpPlaces.Length * _rounds) return false;
        if (_n % one == 0)
        {
            var (at, heading) = Standing(SharpPlaces[place], game.Region);
            game.Put(at, heading);
            game.Wait(2);
            game.Settle();
        }
        game.Drive(default, 1 / 60f);
        (Super, game.Renderer.OtherSamples, var queue) = SharpWays[_n / SharpBlock % SharpWays.Length];
        game.Queue.Most = queue;
        return true;
    }

    void SharpFrame(long start)
    {
        long now = Stopwatch.GetTimestamp();
        int i = _n % SharpBlock - SharpSkipped;
        if (i == 0) (_sharpFrom, _sharpMain) = (DateTime.Now, 0);
        if (i >= 0)
        {
            _sharpMs[i] = Stopwatch.GetElapsedTime(_began, now).TotalMilliseconds;
            _sharpMain += Stopwatch.GetElapsedTime(start, now).TotalMilliseconds;
        }
        _began = now;
        if (i != _sharpMs.Length - 1) return;
        var (super, samples, queue) = SharpWays[_n / SharpBlock % SharpWays.Length];
        Console.WriteLine(FormattableString.Invariant($"{_sharpFrom:HH:mm:ss.f} to {DateTime.Now:HH:mm:ss.f}, {SharpPlaces[_n / (SharpWays.Length * SharpBlock) % SharpPlaces.Length]}, {super}x, MSAA {samples}, at most {queue} frames wait: mean {_sharpMs.Average():F2} ms, worst 1 % {_sharpMs.Max():F1} ms, main thread drawing {_sharpMain / _sharpMs.Length:F2} ms"));
    }

    // ---- --cross 120,3000,60: 120 km/h to the east from x 3000 for 60 real seconds, through everything, and then a jump on the map. How long the frames took
    readonly float[]? _cross;
    readonly List<(double Ms, double Moving, double Drawing, float X, double Paused, string Beside)> _crossed = new();
    long _crossBegan, _lastFrame;
    Flat _crossFrom;
    double _moving;
    TimeSpan _paused;
    readonly List<string> _slow = new();

    bool NextOfCrossing(CityGame game)
    {
        long now = Stopwatch.GetTimestamp();
        if (_crossed.Count == 0)
        {
            // five numbers: the drive begins where a jump on the map to the last two has put the car, with only the ground there that a jump waits for
            if (_cross!.Length > 4) { game.JumpTo(new(_cross[3], _cross[4])); (_crossFrom, now) = (game.Car.InWorld, Stopwatch.GetTimestamp()); }
            else _crossFrom = new(_cross[1], 153.5f);
            game.NeedRoads(_crossFrom);                                    // as a jump does
            game.DrawAhead();
            (_crossBegan, _lastFrame) = (now, now);
            (SlowFrames.Tells, SlowFrames.TellsFrom) = (line => _slow.Add(FormattableString.Invariant($"  x {game.Car.InWorld.X:F0} {line}")), 0);
        }
        float seconds = (float)Stopwatch.GetElapsedTime(_crossBegan, now).TotalSeconds;
        if (seconds > _cross![2])
        {
            Told(game);
            long before = Stopwatch.GetTimestamp();
            game.JumpTo(new(9200 - 600, 10000 + 150));
            Console.WriteLine($"a jump to {game.Car.InWorld}: {Stopwatch.GetElapsedTime(before).TotalMilliseconds:F0} ms");
            return false;
        }
        float took = _crossed.Count == 0 ? 0 : (float)_crossed[^1].Ms / 1000;
        game.Glide(_crossFrom + new Flat(seconds * _cross[0] / 3.6f, 0), took);
        _moving = Stopwatch.GetElapsedTime(now).TotalMilliseconds;
        return true;
    }

    void Told(CityGame game)
    {
        var all = _crossed.Skip(Math.Min(120, _crossed.Count / 2)).ToArray();
        var by = all.OrderBy(f => f.Ms).ToArray();
        Console.WriteLine(FormattableString.Invariant($"{all.Length} frames to x {all[^1].X:F0}: median {by[by.Length / 2].Ms:F2} ms, 99% {by[by.Length * 99 / 100].Ms:F2} ms, worst {by[^1].Ms:F2} ms; over 8.3 ms: {by.Count(f => f.Ms > 8.33)}, over 16.7 ms: {by.Count(f => f.Ms > 16.7)}"));
        foreach (var f in by.TakeLast(8).Reverse()) Console.WriteLine(FormattableString.Invariant($"  {f.Ms:F2} ms at x {f.X:F0}: moving {f.Moving:F2}, drawing {f.Drawing:F2}, of all of it the collector {f.Paused:F0}; {f.Beside}"));
        foreach (string line in _slow) Console.WriteLine(line);
        Console.WriteLine($"memory {Environment.WorkingSet / 1048576} MB, of it managed {GC.GetTotalMemory(false) / 1048576} MB, in use {GC.GetTotalMemory(true) / 1048576} MB");
    }

    public bool Active => _nightDrive != null || Bench || _dir != null || _follow != null;
    /// <summary>What the picture shows; the hour is added.</summary>
    public string? Label => _follow != null ? _told : _driveFile == null && _dir != null && _shot >= 0 ? (Ordered ? "" : "REAL TIME - ") + _shots[Math.Min(_shot, _shots.Length - 1)].Label : null;

    string _told = "";
    int _trips;
    const float Between = .5f;               // seconds from one picture to the next

    /// <summary>A car that is parked in the hub of the start until it sets off to another hub, and from there until it has parked again.</summary>
    bool NextOfTrip(CityGame game)
    {
        var traffic = game.Cars!;
        if (_followed == null)
        {
            var near = game.Car.InWorld;
            game.Drive(default, 1 / 60f);
            _followed = traffic.Nearest(near.X, near.Y, c => c.Doing == Doing.Parked)!;
            _followed.Keep = true;
            string hub = traffic.Map.Plan(traffic.Map.From(_followed.GoalHub).First().To).Name;
            if (!traffic.Send(_followed, hub)) throw new InvalidOperationException($"no way to {hub}");
            _trips = _followed.Trips;
        }
        game.FollowTraffic(_followed, Between);
        _n++;
        if (_followed.Trips > _trips) _since += Between;
        _told = $"{_n * Between:0} s, to {traffic.HubOf(_followed)}, {_followed.Speed * 3.6f:0} km/h, {_followed.Why}";
        return _since < 4 && _n * Between < 600;
    }

    readonly MarkWeather? _weather;
    readonly bool _plain;
    /// <summary>--msaa: so many samples of MSAA for the scene, for pictures and runs. Null: as many as in the game.</summary>
    public int? Samples { get; init; }
    bool _restored;

    public bool Next(CityGame game)
    {
        if (Samples is { } samples && _turns == null) game.Renderer.OtherSamples = samples;          // --msaa 2: any run with so many
        if (_plain && _turns == null) game.Renderer.OtherSamples = 0;          // --no-msaa: any run without it, for pictures. With --turns: against four samples
        if (_weather != null && !_restored)
        {
            game.Restore(_weather);
            _restored = true;
        }
        if (_costs != null) return _costs.Next(game);
        if (_turns != null) return _turns.Next(game);
        if (_memory != null) return _memory.Next(game);
        if (_driveFile != null) return NextPlace(game);
        if (_follow != null) return NextOfTrip(game);
        if (_cross != null) return NextOfCrossing(game);
        if (_nightBench) return NextOfNight(game);
        if (_sharpBench) return NextOfSharp(game);
        if (_nightDrive != null) return NextOfNightDrive(game);
        if (Bench)
        {
            _n++;
            int run = _n / _timer.Length, i = _n % _timer.Length;
            if (run >= Benches.Length) return false;
            if (run < 2)
            {
                if (i == 0) { _round = Round(game.Region); game.Put(_round[0], MathF.Atan2(_round[1].Y - _round[0].Y, _round[1].X - _round[0].X)); _toward = 1; }
                game.Drive(Follow(game.Car), 1 / 20f);                // three times as fast as real, to see more of the city
                return true;
            }
            if (run is 6 or 7)
            {
                var loop = CityGame.Valley.Tracks[0];
                if (i == 0) { game.Put(Countryside.Start.Position + Countryside.InCity, Countryside.Start.Heading); _along = loop.Closest(Countryside.Start.Position); }
                while (Flat.Distance(game.Car.InWorld - Countryside.InCity, loop.On(_along).At) < 6) _along++;
                game.Drive(Toward(game.Car, loop.On(_along).At + Countryside.InCity, 9), 1 / 20f);
                return true;
            }
            if (run >= 10)
            {
                // a car that stands. A low sun puts more into the shadow maps
                if (i == 0 && Standing("Yatsuda north", game.Region) is var (at, heading)) game.Put(at, heading);
                if (i == 0 && run >= 12) game.At(17.7);
                return true;
            }
            if (run >= 8)
            {
                // up the avenue of the big city, with most of it in view
                var hub = game.Region.Plan.Hubs.Find(h => h.Name == "Tenjin")!;
                if (i == 0) game.Put(new((float)hub.X - 5.3f, (float)hub.Y - 190), MathF.PI / 2);
                float side = (float)hub.X - 5.3f - game.Car.InWorld.X;
                game.Drive(new(Math.Clamp((14 - game.Car.Speed) * 3, -1, 1), Math.Clamp((MathF.PI / 2 - side * .1f - game.Car.Heading) * 3, -1, 1)), 1 / 30f);
                return true;
            }
            if (i == 0)
            {
                _tour = new Tour(game.Region, true, 1);
                _tour.Begin(run < 4 ? _tour.Legs[1].To - 25 : _tour.Legs[0].From + 90);          // into the densest hub, and along a freeway
                game.Put(_tour.Path[_tour.At], _tour.Heading(_tour.At));
            }
            game.Drive(_tour!.Follow(game.Car, 20), 1 / 20f);
            return true;
        }
        if (_wait-- > 0) return true;
        do _shot++; while (_shot < _shots.Length && _only != null && !_only.Contains(_shots[_shot].Name));
        if (_shot >= _shots.Length) return false;
        var (s, rise) = OnLand(_shots[_shot], game.Region);
        Stage.Now?.Take(s.Name);
        game.ShowMap(s.Map || s.Click != null, s.Wide);
        game.ShowCars(s.Cars);
        game.Pause.Show(s.Paused);
        if (s.Click is { } click) game.JumpTo(click);
        else if (s.Map || s.Stays) { }
        else if (s.On is { } on)
        {
            var tour = new Tour(game.Region, !on.Back, 1);
            var leg = tour.Legs.First(l => l.Freeway.Plan.Name == on.Freeway);
            tour.Begin(leg.From + (int)((leg.To - leg.From) * (on.Back ? 1 - on.Share : on.Share)));
            game.Put(tour.Path[tour.At], tour.Heading(tour.At));
            for (float t = 0; t < (s.Seconds2 > 0 ? 7 : 1); t += 1 / 60f) game.Drive(tour.Follow(game.Car, 20), 1 / 60f);
            for (float t = 0; t < s.Seconds2; t += 1 / 60f) game.Drive(new(s.Throttle2, s.Steer2), 1 / 60f);
        }
        else if (s.Eye == null || s.Throttle != 0)
        {
            game.Put(new(s.X, s.Y), MathHelper.ToRadians(s.Degrees), height: s.Height == 0 ? null : s.Height + rise);
            for (float t = 0; t < s.Seconds; t += 1 / 60f) game.Drive(new(s.Throttle, s.Steer), 1 / 60f);
            for (float t = 0; t < s.Seconds2; t += 1 / 60f) game.Drive(new(s.Throttle2, s.Steer2), 1 / 60f);
        }
        else
        {
            if (_shots[_shot].X != 0 || _shots[_shot].Y != 0 || rise != 0) game.Put(new(s.X, s.Y), MathHelper.ToRadians(s.Degrees));
            game.Wait(s.Seconds);
        }
        if (s.To != null) game.ChangeTo(s.To);
        if (s.Talk != null && !s.Talk(game)) return Next(game);
        game.LookAround(s.Arrows.X, s.Arrows.Y, 1);
        game.TrainsAt = s.Trains;
        game.Drive(default, 0);
        var eye = s.Eye;
        var target = s.Target;
        if (s.Beside is { } b)
        {
            var car = game.Car;
            var (at, heading) = (new Vector3(car.InWorld.X, car.InWorld.Y, car.Height), car.Heading);
            if (s.Hits && game.Bashed is { } hit) (at, heading) = (new((float)hit.X, (float)hit.Y, hit.Height), hit.Heading);
            var (sin, cos) = MathF.SinCos(heading);
            target = at + new Vector3(0, 0, .45f);
            eye = at + new Vector3(b.X * cos - b.Y * sin, b.X * sin + b.Y * cos, b.Z);
        }
        if (s.Fire is { } from)                                          // toward its first tree, from so far away on the side of the car, turned by so much, and so high
        {
            var first = game.FirstTree;
            var (sin, cos) = MathF.SinCos(MathF.Atan2(game.Car.InWorld.Y - first.Y, game.Car.InWorld.X - first.X) + from.Y);
            (target, eye) = (first + new Vector3(0, 0, Math.Min(from.Z + 2, 8)), first + new Vector3(cos * from.X, sin * from.X, from.Z));
        }
        game.Look(eye, target);
        _wait = Film ? 0 : 2;
        return true;
    }

    static DriverInput Toward(CarState car, Flat to, float speed)
    {
        var d = to - car.InWorld;
        return new(Math.Clamp(speed - car.Speed, -1, 1), Math.Clamp(MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - car.Heading, 2 * MathF.PI) * 2, -1, 1));
    }

    /// <summary>Steers toward the next point of the route.</summary>
    DriverInput Follow(CarState car)
    {
        if (Flat.Distance(car.InWorld, _round[_toward]) < 8) _toward = _toward % (_round.Length - 1) + 1;
        var d = _round[_toward] - car.InWorld;
        float off = MathF.IEEERemainder(MathF.Atan2(d.Y, d.X) - car.Heading, 2 * MathF.PI);
        return new(MathF.Abs(off) > .4f && car.Speed > 6 ? -1 : .8f, Math.Clamp(off * 3, -1, 1));
    }

    public void AfterDraw(GraphicsDevice device, CelRenderer renderer, long start, CityGame game)
    {
        if (_costs != null) { _costs.AfterDraw(device, renderer); return; }
        if (_turns != null) { _turns.AfterDraw(start); return; }
        if (_memory != null) return;
        if (_driveFile != null)
        {
            double cpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            FrameTimer.Finish();
            long now = Stopwatch.GetTimestamp();
            (_ms[_time], _cpu[_time], _began) = (Stopwatch.GetElapsedTime(_began, now).TotalMilliseconds, cpu, now);
            if (_time < Times - 1) return;
            if (_dir != null) Capture.Save(device, Path.Combine(_dir, $"{_drive!.Step:D6}.png"));
            Array.Sort(_ms);
            Array.Sort(_cpu);
            Console.WriteLine(FormattableString.Invariant($"step {_drive!.Step} at {game.Car.InWorld.X:F0},{game.Car.InWorld.Y:F0}: {_ms[1]:F2} ms, cpu {_cpu[1]:F2} ms, {renderer.DrawCalls} draws, {renderer.Triangles / 1e6:F2} M triangles"));
        }
        else if (_follow != null)
        {
            if (_n >= 0) Capture.Save(device, Path.Combine(_follow, $"{_n:D4}.png"));
        }
        else if (_nightDrive != null) { if (_n % 6 == 0) Capture.Save(device, Path.Combine(_nightDrive, $"{_n / 6:D4}.png")); }
        else if (_nightBench) NightFrame(start, renderer, game);
        else if (_sharpBench) SharpFrame(start);
        else if (_cross != null)
        {
            double drawing = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            FrameTimer.Finish();
            long now = Stopwatch.GetTimestamp();
            var paused = GC.GetTotalPauseDuration();
            _crossed.Add((Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds, _moving, drawing, game.Car.InWorld.X, (paused - _paused).TotalMilliseconds, CityGen.Beside.Since(_lastFrame)));
            _paused = paused;
            _lastFrame = now;
        }
        else if (Bench)
        {
            int run = _n / _timer.Length;
            if (run < Benches.Length) _timer.Frame(_n % _timer.Length, Benches[run], run % 2 == 1, start, renderer);
        }
        else if (_dir != null && _shot >= 0 && _shot < _shots.Length && _shots[_shot].Drawn is { } drawn) { if (_wait < 2) drawn(renderer); }        // the first after a jump draws more than any while driving
        else if (_dir != null && _wait == (Film ? 0 : 1) && _shot < _shots.Length)
        {
            _seen?.Invoke(Capture.Pixels(device));
            if (SheetNow is { } sheet) sheet.Add(device, Cell(_shot), Capture.Pixels(device));
            if (SheetNow != null && !Singles) { }
            else if (_seen == null) Capture.Save(device, Path.Combine(_dir, _shots[_shot].Name + ".png"));
            else if (_shot == 0) Capture.Save(device, Picture!);
            if (!Ordered) Console.WriteLine($"{_shots[_shot].Name}: {renderer.DrawCalls} draws, {renderer.Triangles / 1e6:F1} M triangles, {game.Status}{(game.NightCount is { Length: > 0 } night ? "; " + night : "")}");
        }
    }
}
