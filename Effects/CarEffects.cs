using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>The numbers of effects.txt.</summary>
public sealed class EffectSettings
{
    public float MarkDarkness, MarkSensitivity, MarkLifetime;
    public float SmokeAmount, SmokeFrom, SmokeBuildup, BrakeSmoke, CornerSmoke, ExhaustAmount, SteamAmount, RaysStrength, RaysFlicker;

    public static EffectSettings Parse(string text) => TextFile.Parse<EffectSettings>(text, "effects");
}

/// <summary>
/// Tire marks, tire smoke and exhaust of one car. They come only from what the tires and the engine report after each step of the
/// physics, so anything that makes a tire slide or presses it down shows, whatever the cause. No graphics.
/// </summary>
public sealed class CarEffects
{
    const float Heavy = 1.8f, Press = 1.5f;                 // from what load a tire scrubs even without sliding, and how much
    const float MarkFrom = 1.1f, Soft = 4;   // in m/s of a tire that slides under its normal load
    const float SmokeRate = 24, IdleRate = 6, FullRate = 17;        // per second: clusters of a tire at its hottest, and puffs of the exhaust
    const int Cluster = 3;
    const float UsualTire = .13f;                           // m wide: a wider one makes bigger puffs
    const float Cooling = .5f;                              // seconds from the hottest to cold
    const float BrakeFrom = .05f, BrakeFull = .1f;          // slip of a braking tire, as a share of the speed and times its load, that begins to heat it and that heats it most
    const float CornerFrom = .1f, CornerFull = .14f;        // the same for its slip sideways in a turn. Half steering reaches .1, full steering .13 to .2
    const float GripHeat = .6f, GripPace = .4f;             // how hot braking and turning get it, and how fast compared with a slide
    const float Slow = 2, Fast = 8;                         // m/s between which braking begins to smoke
    const float Town = 15, Open = 21;                       // and turning

    public EffectSettings Settings;
    public readonly Marks Marks = new(4096);
    public readonly Puffs Puffs = new(512);
    readonly float[] _smoke = new float[4];                 // share of the next cluster that is due
    readonly float[] _heat = new float[4];                  // of each tire, 0 to 1
    float _exhaust;
    int _gear;
    long _steps;
    Vector2 _origin;                                        // the car's, which everything here counts from too

    public CarEffects(EffectSettings settings) => Settings = settings;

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

    static float Over(float rub, float from) => rub <= from ? 0 : 1 - MathF.Exp((from - rub) / Soft);

    public void Clear()
    {
        Marks.Clear();
        Puffs.Clear();
        Array.Clear(_smoke);
        Array.Clear(_heat);
        _exhaust = _steps = 0;
    }

    /// <summary>Marks and puffs stay where they are in the world when the car counts from another point.</summary>
    public void Follow(Vector2 origin)
    {
        if (origin == _origin) return;
        Marks.MoveOrigin(origin - _origin);
        Puffs.MoveOrigin(origin - _origin);
        _origin = origin;
    }

    /// <summary>One step of a tire. Sliding heats it, up to how hard it slides, hard braking and fast turns do so more slowly, and it cools when it grips. The hotter, the more puffs, and the bigger.</summary>
    /// <param name="late">How much harder than usual it must slide.</param>
    /// <param name="big">Size of the puffs.</param>
    /// <param name="grips">What its braking and turning come to, from 0 to 1.</param>
    public void Smoke(int wheel, in WheelContact w, float late = 1, float big = 1, float grips = 0)
    {
        const float dt = (float)Car.Step;
        float slides = SmokeStrength(w, Settings.SmokeFrom * late);
        ref float heat = ref _heat[wheel];
        float most = Math.Max(slides, Math.Min(grips * GripHeat, 1));
        float pace = heat < slides ? 1 : GripPace;
        heat = heat < most ? Math.Min(heat + pace * dt / Settings.SmokeBuildup, most) : Math.Max(heat - dt / Cooling, most);
        if (heat == 0) _smoke[wheel] = 0;                   // short taps don't add up
        if (!w.Touches || w.Surface == Surface.Grass) return;
        _smoke[wheel] += SmokeRate * Settings.SmokeAmount * heat * dt;
        if (_smoke[wheel] < 1) return;
        _smoke[wheel] = 0;
        // it drifts the way the rubber throws it, and up
        var slide = w.Rolls * -w.Lengthwise + new Vector2(-w.Rolls.Y, w.Rolls.X) * w.Sideways;
        for (int i = 0; i < Cluster; i++)
            Puffs.Add(new(w.Position, w.Height), new(slide * .22f, .5f), PuffKind.Smoke, .45f + .35f * heat, (.08f + .27f * heat) * big, Time);
    }

    /// <summary>Call after every step of the physics.</summary>
    public void Step(Car car)
    {
        Follow(car.Latest.Origin);
        _steps++;
        const float dt = (float)Car.Step;
        var wheels = car.Contacts;
        float late = car.Values.SmokeLate, big = MathF.Sqrt(car.Values.TireWidth / UsualTire);
        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly var w = ref wheels[i];
            Marks.Add(i, w, car.Values.TireWidth, MarkStrength(w, Settings.MarkSensitivity / late), Time);
            float speed = car.Latest.Speed;
            Smoke(i, w, late, big, Math.Max(BrakeStrength(w, speed, late) * Settings.BrakeSmoke, CornerStrength(w, speed, late) * Settings.CornerSmoke));
        }

        var s = car.Latest;
        var v = car.Values;
        float effort = Math.Clamp(s.Rpm / v.Redline, 0, 1) * s.Gas;
        _exhaust += (IdleRate + (FullRate - IdleRate) * effort) * Settings.ExhaustAmount * dt;
        if (s.Gear != _gear) _exhaust += 2 * Settings.ExhaustAmount;
        _gear = s.Gear;
        if (_exhaust < 1) return;
        var ahead = new Vector2(MathF.Cos(s.Heading), MathF.Sin(s.Heading));
        var left = new Vector2(-ahead.Y, ahead.X);
        var at = s.Position - ahead * v.ExhaustBack - left * v.ExhaustRight;
        for (; _exhaust >= 1; _exhaust--)
            Puffs.Add(new(at.X, at.Y, s.Height + v.ExhaustHeight + v.ExhaustBack * s.Pitch), new(ahead * (s.Speed * .35f - .5f - 1.3f * effort), .22f), PuffKind.Exhaust,
                .45f + .15f * effort, .06f + .05f * effort, Time);
    }
}
