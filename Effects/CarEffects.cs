using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>The numbers of effects.txt.</summary>
public sealed class EffectSettings
{
    public float MarkDarkness, MarkSensitivity, MarkLifetime;
    public float SmokeAmount, SmokeFrom, SmokeBuildup, BrakeSmoke, CornerSmoke, HitSmoke, WheelDust, GlassAmount, ChipsAmount, SparksAmount, CrashDust, PartsAmount, CansAmount, WheelsAmount, FireAmount, FireSmoke, ExhaustAmount, StreakStrength, StreakLasts, SprayAmount, SteamAmount, RaysStrength, RaysFlicker;
    /// <summary>What the wind takes along, see Leaves.</summary>
    public float LeavesAmount, LeavesSize, GustsFrom, SteadyFrom, StormFrom, GustEvery, GustLasts, LeavesSingle, LeavesGust, LeavesSteady, LeavesStorm, TwigsShare, DustAmount, PaperAmount, GroundLeaves, HitLeaves, BushLeaves, SlideFrom, SlideSpeed, LiftFrom;

    /// <summary>What a burning wreck sets on fire, see Wildfire.</summary>
    public float WildfireFrom, WildfireAfter, WildfireSpread, WildfireFades, WildfireReach, WildfireCatch, WildfireBurns, WildfireSmoke, WildfireWind, WildfireLargest, WildfireClear;

    public static EffectSettings Parse(string text) => TextFile.Parse<EffectSettings>(text, "effects");
}

/// <summary>The end of a tailpipe on the car, and the way that it points.</summary>
public readonly record struct Outlet(Vector3 At, Vector3 Way);

/// <summary>
/// Tire marks, tire smoke and exhaust of one car, and marks and smoke of the cars that it shoves. They come only from what the tires and the engine report after each step of the
/// physics, so anything that makes a tire slide or presses it down shows, whatever the cause. No graphics.
/// </summary>
public sealed class CarEffects
{
    const float Heavy = 1.8f, Press = 1.5f;                 // from what load a tire scrubs even without sliding, and how much
    const float MarkFrom = 1.1f, Soft = 4;   // in m/s of a tire that slides under its normal load
    const float SmokeRate = 24, IdleRate = 6, FullRate = 17;        // per second: clusters of a tire at its hottest, and puffs of the exhaust
    /// <summary>How many wrecks can burn at a time.</summary>
    public const int Wrecks = 24;
    /// <summary>And how many cars of players on top of those, whose numbers come after them.</summary>
    public const int PlayerWrecks = 8;
    const float FireRate = 5;                                // per second, of one wreck
    const float FireWide = .48f;                            // m, half the width of the fire of a small car. Larger ones have larger balls
    const int Cluster = 3;
    const float UsualTire = .13f;                           // m wide: a wider one makes bigger puffs
    const float Cooling = .5f;                              // seconds from the hottest to cold
    const float BrakeFrom = .05f, BrakeFull = .1f;          // slip of a braking tire, as a share of the speed and times its load, that begins to heat it and that heats it most
    const float CornerFrom = .1f, CornerFull = .14f;        // the same for its slip sideways in a turn. Half steering reaches .1, full steering .13 to .2
    const float GripHeat = .6f, GripPace = .4f;             // how hot braking and turning get it, and how fast compared with a slide
    const float Slow = 2, Fast = 8;                         // m/s between which braking begins to smoke
    const float Town = 15, Open = 21;                       // and turning

    const float DustRate = 34;                              // per second: puffs of a tire that stirs up the most
    const float DustFrom = 3, DustFull = 22;                // m/s of a car from which its tires stir up dust, and at which they do most
    const float DustSlide = 2, DustSpin = 9;                // and of a tire that slides or spins
    const float DustFar = 100;                              // m from the driven car within which others do

    const float HitFrom = 3, HitFull = 10;                 // m/s that a hit takes or gives, from which it smokes and at which it smokes most. Head-on into a parked car: 19 and 65 km/h
    const float HitLasts = .9f;                             // seconds until the smoke of the hardest hit has ended

    public EffectSettings Settings;
    const int Most = 4;                                     // cars that were hit and leave marks and smoke at the same time
    const float Shoved = 2;                                 // m/s sideways from which they do: slower is a nudge while parking
    const float ShovedSmoke = .4f;                          // share of smoke_from that they smoke from. One hit at 30 km/h slides at 5 m/s, for about a second
    const float Settled = 1.5f;                             // the most load that counts: a hit throws a car onto two wheels for a moment

    public readonly Marks Marks = new(4096, 4 + 4 * Most);
    public readonly Puffs Puffs = new(512, 256, 768, Wrecks + PlayerWrecks);
    public readonly Leaves Leaves = new(2500);
    public readonly TireWater Water = new();
    /// <summary>They go on when the car jumps somewhere else, so Clear leaves them.</summary>
    public readonly List<Wildfire> Wildfires = [];
    /// <summary>The cars around the wildfires, as they are drawn.</summary>
    public readonly List<FireproofCar> Fireproof = [];
    public readonly Shards Shards = new(1024, 2500);
    readonly float[] _smoke = new float[4 + 4 * Most];      // share of the next cluster that is due, of the driven car's tires and then of those that were hit
    readonly float[] _heat = new float[4 + 4 * Most];       // of each tire, 0 to 1
    readonly int[] _shoved = new int[Most];                 // their numbers in Movables, and 1 more: 0 is a free place
    readonly float[] _hit = new float[1 + Most];            // what is left of a hit, 0 to 1, of the driven car and then of those others
    readonly float[] _dust = new float[4 + 4 * Most];       // as _smoke, of dust
    float[] _guestDust = [];                                // and of the cars of other players, 4 for each
    /// <summary>The engine is off: no exhaust.</summary>
    public bool Off;
    float _exhaust, _fumes;
    int _pipe, _cloud;                                      // whose turn it is, and puffs of the hood so far
    int _gear;
    long _steps;
    Vector2 _origin;                                        // the car's, which everything here counts from too

    /// <summary>How the body hangs on bent springs, added to its roll and pitch.</summary>
    public Vector2 Sag;
    /// <summary>The ends of the pipes of a car that was hit. Null: where its file has them.</summary>
    public Outlet[]? Pipes;

    public CarEffects(EffectSettings settings) => Settings = settings;

    /// <summary>What a tire stirs up at a point, counted from Origin.</summary>
    public Func<Vector2, Loose>? Ground;

    /// <summary>What everything here counts from.</summary>
    public Vector2 Origin => _origin;

    /// <summary>Seconds of driving so far.</summary>
    public float Time => (float)(_steps * Car.Step);

    /// <summary>How hard a tire rubs on the ground: its sliding, times the weight on it, and the squeeze of a load far above normal.</summary>
    public static float Rub(in WheelContact w) => w.Load * w.Slide + Press * Math.Max(w.Load - Heavy, 0);

    /// <summary>0 to 1.</summary>
    public static float MarkStrength(in WheelContact w, float sensitivity) => Over(Rub(w) * sensitivity, MarkFrom);

    /// <summary>0 to 1. Rubber doesn't smoke on grass.</summary>
    public static float SmokeStrength(in WheelContact w, float from) => w.Surface == Surface.Grass ? 0 : Over(Rub(w), from);

    /// <summary>0 to 1: how hard a tire brakes while it still grips. speed: of the car, along its nose.</summary>
    /// <param name="late">How much harder than usual it must brake.</param>
    public static float BrakeStrength(in WheelContact w, float speed, float late = 1) =>
        w.Lengthwise * speed >= 0 ? 0 : Grips(w, w.Lengthwise, speed, late, BrakeFrom, BrakeFull) * Share(MathF.Abs(speed), Slow, Fast);

    /// <summary>0 to 1: how hard a tire holds the car in a fast turn, before it slides. Nothing at town speed.</summary>
    public static float CornerStrength(in WheelContact w, float speed, float late = 1) =>
        Grips(w, w.Sideways, speed, late, CornerFrom, CornerFull) * Share(MathF.Abs(speed), Town, Open);

    static float Grips(in WheelContact w, float slip, float speed, float late, float from, float full) =>
        !w.Touches || w.Surface == Surface.Grass || speed == 0 ? 0 : Share(w.Load * MathF.Abs(slip / speed) / late, from, full);

    static float Share(float x, float from, float full) => Math.Clamp((x - from) / (full - from), 0, 1);

    /// <summary>0 to 1: how hard a hit was, by the speed that it took or gave. The bodywork takes it, and the tires roll on as before, so their slip doesn't show it.</summary>
    public static float HitStrength(float knocked) => Share(knocked, HitFrom, HitFull);

    /// <summary>One step of what is left of a hit. place: in _hit. The first puffs come at once.</summary>
    float Hit(int place, float knocked)
    {
        ref float hit = ref _hit[place];
        float now = Math.Min(HitStrength(knocked) * Settings.HitSmoke, 1);
        if (now > hit) Array.Fill(_smoke, 1, place * 4, 4);
        return hit = Math.Max(now, hit - (float)Car.Step / HitLasts);
    }

    static float Over(float rub, float from) => rub <= from ? 0 : 1 - MathF.Exp((from - rub) / Soft);

    public void Clear()
    {
        Marks.Clear();
        Puffs.Clear();
        Leaves.Clear();
        Water.Clear();
        Shards.Clear();
        Array.Clear(_smoke);
        Array.Clear(_dust);
        Array.Clear(_guestDust);
        Array.Clear(_heat);
        Array.Clear(_shoved);
        Array.Clear(_hit);
        _exhaust = _steps = 0;
    }

    /// <summary>Marks and puffs stay where they are in the world when the car counts from another point.</summary>
    public void Follow(Vector2 origin)
    {
        if (origin == _origin) return;
        Marks.MoveOrigin(origin - _origin);
        Puffs.MoveOrigin(origin - _origin);
        Leaves.MoveOrigin(origin - _origin);
        Water.MoveOrigin(origin - _origin);
        Shards.MoveOrigin(origin - _origin);
        _origin = origin;
    }

    /// <summary>One step of a tire. Sliding heats it, up to how hard it slides, hard braking and fast turns do so more slowly, and it cools when it grips. The hotter, the more puffs, and the bigger.</summary>
    /// <param name="late">How much harder than usual it must slide.</param>
    /// <param name="big">Size of the puffs.</param>
    /// <param name="grips">What its braking and turning come to, from 0 to 1.</param>
    /// <param name="hit">What is left of a hit, from 0 to 1. It heats the tire at once.</param>
    public void Smoke(int wheel, in WheelContact w, float late = 1, float big = 1, float grips = 0, float hit = 0)
    {
        const float dt = (float)Car.Step;
        float slides = SmokeStrength(w, Settings.SmokeFrom * late);
        ref float heat = ref _heat[wheel];
        float most = Math.Max(slides, Math.Min(grips * GripHeat, 1));
        float pace = heat < slides ? 1 : GripPace;
        heat = heat < most ? Math.Min(heat + pace * dt / Settings.SmokeBuildup, most) : Math.Max(heat - dt / Cooling, most);
        heat = Math.Max(heat, hit);
        if (heat == 0) _smoke[wheel] = 0;                   // short taps don't add up
        if (!w.Touches || w.Surface == Surface.Grass) return;
        _smoke[wheel] += SmokeRate * Settings.SmokeAmount * heat * dt;
        if (_smoke[wheel] < 1) return;
        _smoke[wheel] = 0;
        Puff(Puffs, w, heat, big);
    }

    void Puff(Puffs puffs, in WheelContact w, float heat, float big)
    {
        // it drifts the way the rubber throws it, and up
        var slide = w.Rolls * -w.Lengthwise + new Vector2(-w.Rolls.Y, w.Rolls.X) * w.Sideways;
        for (int i = 0; i < Cluster; i++)
            puffs.Add(new(w.Position, w.Height), new(slide * .22f, .5f), PuffKind.Smoke, .45f + .35f * heat, (.08f + .27f * heat) * big, Time);
    }

    /// <summary>0 to 1: how much dust a tire stirs up. speed: of the car over the ground, if this is one of its last wheels, which throw it up behind the car.</summary>
    public static float DustStrength(in WheelContact w, float speed) =>
        !w.Touches || w.Surface == Surface.Road ? 0 : Math.Max(Share(speed, DustFrom, DustFull), Share(w.Slide, DustSlide, DustSpin));

    /// <summary>One step of the dust of a tire. The ground is looked up only when a puff is due.</summary>
    void Dust(Puffs puffs, ref float due, in WheelContact w, float speed)
    {
        float much = Water.Rain > 0 ? 0 : DustStrength(w, speed);
        due = much == 0 ? 0 : due + DustRate * Settings.WheelDust * much * (float)Car.Step;
        if (due < 1 || Ground == null) return;
        due = 0;
        var loose = Ground(w.Position);
        if (Leaves.Chance((uint)puffs.Made, 12) >= loose.Dust) return;
        // what slides or spins throws it, and the car drags it along a little
        var way = (w.Rolls * -w.Lengthwise + new Vector2(-w.Rolls.Y, w.Rolls.X) * w.Sideways) * .2f + w.Rolls * (speed * .15f);
        puffs.Add(new(w.Position, w.Height), new(way, .5f + .5f * much), PuffKind.Smoke, .7f + .6f * much, .22f + .26f * much, Time, loose.Light, loose.Shade);
    }

    /// <summary>Dust of the cars of other players. While nothing hits them they only show where they are, so what their tires do is worked out from that.</summary>
    void GuestDust(Car car, Movables things)
    {
        if (_guestDust.Length != things.Guests * 4) _guestDust = new float[things.Guests * 4];
        for (int g = 0; g < things.Guests; g++)
        {
            int body = things.GuestAt(g);
            var velocity = things.Motion(body).Velocity;
            float speed = new Vector2(velocity.X, velocity.Y).Length();
            if (things.IsAwake(body) || speed < DustFrom) continue;
            var (at, turn) = things.Place(body, _origin);
            if (Vector3.Distance(at, new(car.Latest.Position, car.Latest.Height)) > DustFar) continue;
            var ahead = Vector3.Transform(Vector3.UnitX, turn);
            var rolls = Vector2.Normalize(new(ahead.X, ahead.Y));
            float along = velocity.X * rolls.X + velocity.Y * rolls.Y, aside = velocity.Y * rolls.X - velocity.X * rolls.Y;
            var wheels = things.Kind(body).Wheels;
            for (int i = 0; i < wheels.Length; i++)
            {
                var p = at + Vector3.Transform(wheels[i], turn);
                var ground = car.World.GroundAt(_origin + new Vector2(p.X, p.Y), p.Z + .5f);
                Dust(Puffs.Others!, ref _guestDust[g * 4 + i], new(new(p.X, p.Y), ground.Height, ground.Surface, rolls, p.Z - ground.Height < .3f ? 1 : 0, aside, 0), Trails(i, along));
            }
        }
    }

    /// <summary>The speed of a car for the wheels that come last, and 0 for the others.</summary>
    static float Trails(int wheel, float along) => wheel < 2 == along < 0 ? MathF.Abs(along) : 0;

    /// <summary>Marks and smoke of the cars that were hit, parked ones and those of the traffic: right after a hard hit, and while they slide sideways.</summary>
    void Shove(Movables things)
    {
        for (int place = 0; place < Most; place++)
            if (_shoved[place] > 0 && !Slides(things, _shoved[place] - 1, place)) End(place);
        for (int k = 0; k < things.Awake; k++)
        {
            int i = things.AwakeOne(k), free = Array.IndexOf(_shoved, 0);
            if (free < 0) return;
            if (Array.IndexOf(_shoved, i + 1) < 0 && Slides(things, i, free)) _shoved[free] = i + 1;
        }
    }

    void End(int place)
    {
        _shoved[place] = 0;
        _hit[1 + place] = 0;
        for (int i = 4 + place * 4; i < 8 + place * 4; i++)
        {
            Marks.Add(i, default, UsualTire, 0, Time);
            _smoke[i] = _heat[i] = _dust[i] = 0;
        }
    }

    /// <summary>One step of the tires of one. A short slide has to show, so it smokes at once and doesn't have to heat up. False, and nothing happens: it doesn't slide, and no hit is left.</summary>
    bool Slides(Movables things, int body, int place)
    {
        if (!things.IsAwake(body)) return false;
        var (velocity, spin) = things.Motion(body);
        float hit = Hit(1 + place, things.Knocked(body));
        if (hit == 0 && velocity.Length() + spin.Length() * things.Kind(body).Solid.Radius < Shoved) return false;
        Span<WheelContact> tires = stackalloc WheelContact[4];
        if (!things.Tires(body, _origin, tires)) return false;
        bool slides = hit > 0;
        foreach (ref readonly var w in tires) slides |= w.Touches && w.Slide >= Shoved;
        if (!slides) return false;
        const float dt = (float)Car.Step;
        for (int i = 0; i < 4; i++)
        {
            var w = tires[i] with { Load = Math.Min(tires[i].Load, Settled) };
            int wheel = 4 + place * 4 + i;
            bool rubs = w.Slide >= Shoved;
            Marks.Add(wheel, w, UsualTire, rubs ? MarkStrength(w, Settings.MarkSensitivity) : 0, Time);
            Dust(Puffs.Others!, ref _dust[wheel], w, 0);
            float smokes = rubs ? SmokeStrength(w, Settings.SmokeFrom * ShovedSmoke) : 0;
            ref float heat = ref _heat[wheel];
            if (heat == 0 && smokes > 0) _smoke[wheel] = 1;
            heat = Math.Max(Math.Max(smokes, hit), heat - dt / Cooling);
            if (smokes == 0 && (hit == 0 || !w.Touches || w.Surface == Surface.Grass)) continue;
            _smoke[wheel] += SmokeRate * Settings.SmokeAmount * heat * dt;
            if (_smoke[wheel] < 1) continue;
            _smoke[wheel] = 0;
            if (Settings.SmokeAmount > 0) Puff(Puffs.Others!, w, heat, 1);
        }
        return true;
    }

    /// <summary>Call after every step of the physics.</summary>
    public void Step(Car car)
    {
        Follow(car.Latest.Origin);
        (Puffs.Car, Puffs.Wind) = (car, car.WindHere);
        _steps++;
        const float dt = (float)Car.Step;
        var wheels = car.Contacts;
        float late = car.Values.SmokeLate, big = MathF.Sqrt(car.Values.TireWidth / UsualTire);
        float hit = Hit(0, car.Knocked);
        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly var w = ref wheels[i];
            Marks.Add(i, w, car.Values.TireWidth, MarkStrength(w, Settings.MarkSensitivity / late), Time);
            float speed = car.Latest.Speed;
            Smoke(i, w, late, big, Math.Max(BrakeStrength(w, speed, late) * Settings.BrakeSmoke, CornerStrength(w, speed, late) * Settings.CornerSmoke), hit);
        }
        for (int i = 0; i < wheels.Length; i++) Dust(Puffs, ref _dust[i], wheels[i], Trails(i, car.Latest.Speed));
        Water.Step(car, Settings, Time);
        if (car.Scrape is var (at, slides, off)) Shards.Scrape(at, slides, off, Settings);
        Shards.Step(car.World, _origin, car.Latest.Position);
        if (car.Things is { Awake: > 0 } things) Shove(things);
        else for (int i = 0; i < Most; i++) if (_shoved[i] > 0) End(i);
        if (car.Things is { Guests: > 0 } others) GuestDust(car, others);

        var v = car.Values;
        var s = Drawn(car);
        float effort = Math.Clamp(s.Rpm / v.Redline, 0, 1) * s.Gas;
        if (Off || car.Tank is { Dry: true }) return;
        _exhaust += (IdleRate + (FullRate - IdleRate) * effort) * Settings.ExhaustAmount * dt;
        if (s.Gear != _gear) _exhaust += 2 * Settings.ExhaustAmount;
        _gear = s.Gear;
        if (_exhaust < 1) return;
        var body = Body(s);
        var along = Vector3.TransformNormal(Vector3.UnitX, body) * (s.Speed * .35f) + new Vector3(0, 0, .22f);
        for (; _exhaust >= 1; _exhaust--)
        {
            // the pipes take turns, so that a car with two doesn't smoke twice as much
            _pipe = (_pipe + 1) % (Pipes?.Length ?? v.ExhaustRight.Length);
            var pipe = Pipes?[_pipe] ?? new(v.Exhaust(_pipe), -Vector3.UnitX);
            Puffs.Add(Vector3.Transform(pipe.At, body), along + Vector3.TransformNormal(pipe.Way, body) * (.5f + 1.3f * effort), PuffKind.Exhaust, .45f + .15f * effort, .06f + .05f * effort, Time);
        }
    }

    CarState Drawn(Car car) => (car.Latest with { Pitch = car.Latest.Pitch + Sag.Y, Roll = car.Latest.Roll + Sag.X }).Drawn(car.Values);

    /// <summary>From the car to the world, as the body is drawn, however far it leans.</summary>
    static Matrix4x4 Body(in CarState s) => Matrix4x4.CreateRotationX(s.Roll) * Matrix4x4.CreateRotationY(s.Pitch) * Matrix4x4.CreateRotationZ(s.Heading) * Matrix4x4.CreateTranslation(new(s.Position, s.Height));

    /// <summary>
    /// One step of a fire on a wreck: one rolling mass of a few large balls. Two stay in the hood and breathe, so that the others come out of a mass and don't stand on
    /// each other. Those rise, left and right in turns, and turn into black smoke. along, across: half the size of the place that burns.
    /// </summary>
    /// <param name="wide">Half the width of the smoke in the end.</param>
    /// <param name="burns">False: it only smokes.</param>
    /// <param name="wreck">Its number, below Wrecks + PlayerWrecks. Its fire stays in front of its cabin, see Puffs.Guard.</param>
    /// <param name="due">Share of the next ball.</param>
    public void Burn(int wreck, Vector3 at, Vector3 along, Vector3 across, float wide, Vector3 velocity, bool burns, ref float due)
    {
        if (Settings.FireAmount <= 0 && Settings.FireSmoke <= 0) return;
        burns &= Settings.FireAmount > 0;
        var fires = Puffs.Fires!;
        float size = across.Length() / FireWide, from = at.Z + (burns ? (Settings.FireAmount - 1) * 2 : -9);      // more fire: the bright part reaches higher
        for (int i = -1; i <= 1 && burns; i += 2)
            fires.Stay(at + across * (i * .52f) + along * (.1f * MathF.Sin(Time * 4 + i)) + new Vector3(0, 0, .025f * MathF.Sin(Time * 5.3f + i)),
                (.32f + .03f * i) * size * (1 + .07f * MathF.Sin(Time * 6.1f + 1.2f * i)), from, wreck, Time);
        // strong wind pulls them apart: more of them then, for a shorter time
        float torn = Math.Max(fires.Wind.Length() / 2, 1);
        due += FireRate * torn * (float)Car.Step;
        if (due < 1) return;
        due -= 1;
        int n = fires.Made;
        // left and right in turns, never as far as the one before, and ahead and behind in pairs: seen from any side they don't stand on each other
        var side = across * ((n % 2 * 2 - 1) * (.35f + 1.3f * (n * .618f % 1))) + along * (.9f * (n / 2 % 2 * 2 - 1));
        fires.Add(at + side * .2f, velocity * .5f + side * 1.05f - new Vector3(0, 0, .5f), PuffKind.Fire, (1.3f + 2.1f * Settings.FireSmoke) / MathF.Pow(torn, .75f), .64f * wide / FireWide, Time, from: from, wreck: wreck);
    }

    /// <summary>One step of the steam from the hood: clouds of a few puffs each, that swell while they rise and then get thin.</summary>
    /// <param name="bad">0 to 1.</param>
    public void Fume(Car car, float bad)
    {
        _fumes += (5 + 3 * bad + MathF.Abs(car.Latest.Speed)) * (float)Car.Step;             // closer together the faster it goes, so that they stay one cloud
        if (_fumes < 1) return;
        _fumes = 0;
        var v = car.Values;
        var s = Drawn(car);
        var body = Body(s);
        // to one side, so that the road ahead stays in view
        var at = Vector3.Transform(new(v.Length * .40f, v.Width * .3f, v.SideHeight), body);
        // it leaves with the car, and the air stops it
        var way = Vector3.TransformNormal(Vector3.UnitX, body) * (s.Speed * .9f) + new Vector3(0, 0, 1.5f + .6f * bad);
        for (int k = 0; k < 3; k++)
        {
            var (y, x) = MathF.SinCos(_cloud++ * 2.4f);
            Puffs.Add(at + new Vector3(x, y, .6f * k / 3) * .11f, way + new Vector3(x, y, 0) * .25f, PuffKind.Wisp, .9f + .5f * bad, (.10f + .10f * bad) * (1 - .15f * k), Time);
        }
    }
}
