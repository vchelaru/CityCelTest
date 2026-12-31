using System.Numerics;

namespace Effects;

/// <summary>A streak of light on the screen, in heights of the picture from its middle, y up. Bright: 0 to 1. Wide: half its width where it begins, and how much it gains for each height.</summary>
public struct Ray
{
    public Vector2 Begins, Along;
    public float Length, Wide, Widens, Bright, Wing;                 // wing: the side of its soft edge, -1 or 1
}

/// <summary>
/// Thin streaks of light that come in nearly flat from a sun at the side, outside of the picture, as anime backgrounds have them.
/// Three make a fan. It never turns: it is fixed to a direction in the world, slides with the scenery, and when it no longer fits the view it fades while the next one comes.
/// They flicker off when the car gets into the shade, and on again in the sun. No graphics.
/// </summary>
public sealed class SunRays
{
    public const int Most = 6;                                        // two fans
    const float FullTo = 100, GoneAt = 135;                          // degrees between the view and the sun
    const float Settles = .15f, Quickly = .06f, Softly = .5f;        // seconds: to a new view, and to shade or sun without blinking, and when that would flash
    const float Shades = .35f, Lights = .65f;                        // share of the car in the sun, below and above which it changes
    const float BlinkTime = .32f;
    // (seconds, how far on the way), uneven
    static readonly (float At, float Way)[] Blinks = { (0, 0), (.05f, .85f), (.11f, .2f), (.17f, 1), (.24f, .5f), (BlinkTime, 1) }, Short = { (0, 0), (.07f, .85f), (.14f, .2f), (BlinkTime, 1) };       // short: when it changed not long ago

    // angle in degrees, half width, widening, length, brightness, wing
    static readonly (float Angle, float Wide, float Widens, float Length, float Bright, float Wing)[]
        Three = { (-4.2f, .0075f, .012f, .56f, .75f, 1), (-.8f, .0135f, .013f, .62f, 1, -1), (5.6f, .0085f, .004f, .42f, .95f, -1) };
    const float Fades = .5f;                                          // seconds, to come or to go
    const float Steepest = 35, Off = 17;                             // degrees: from level, and from the angle that it would have now
    const float Slides = .28f;                                        // heights of the picture. Farther in, they would cross and reach across all of it
    const float Slow = 3;                                             // degrees in a second. Below, a fan that slid toward its side makes room for one that shows whole
    const float Fast = 35;                                            // degrees in a second that the view turns, above which none comes: it would be gone at once

    public readonly Ray[] Rays = new Ray[Most];
    /// <summary>1 in the sun, 0 in the shade, and what is in between while it changes.</summary>
    public float Shown { get; private set; }
    /// <summary>How often they got brighter in the last second.</summary>
    public int Flashed => _rises.Count(t => _time - t < Second);
    const double Second = 1.1;
    // It may flash no more than 3 times in a second, because fast flashing harms some people: when it got brighter lately, newest first
    readonly double[] _flashes = { -9, -9, -9 };
    readonly double[] _rises = { -9, -9, -9 };                       // the same for the light of all fans together
    float _light, _high, _low;
    bool _rose, _waits;
    float _view, _from, _blinking = BlinkTime, _pace = Quickly, _busy;
    bool _sunny, _fresh = true;
    (float At, float Way)[] _blinks = Blinks;
    double _time;

    sealed class Fan
    {
        public readonly Vector3[] Ends = new Vector3[3];              // directions in the world
        public readonly Vector2[] Along = new Vector2[3];
        public Vector2 Before;                                        // where the middle one ended when it came
        public float Way;                                             // 0 to 1, of coming
        public bool Lives, Leaves;
    }
    readonly Fan[] _fans = { new(), new() };
    Vector3 _ahead;
    float _gap, _nears, _turns;                                       // degrees from the rings of the sun to the picture, how fast that gets less, and how fast the view turns

    /// <summary>The next Step takes everything as it is, for a car or a camera that was put somewhere else.</summary>
    public void Jump() => _fresh = true;

    /// <summary>1 with the sun in view or to the side, 0 behind. ahead: cosine of the angle between the view and the sun.</summary>
    public static float Strength(float ahead) => 1 - Smooth(FullTo, GoneAt, MathF.Acos(Math.Clamp(ahead, -1, 1)) * 180 / MathF.PI);

    /// <summary>lit: share of the car in the sun. sun: the way to it in the world. rings: how far its rings reach, in radians. view: from the world to the camera. half: of the picture, 1 m ahead. flicker: 0 to 1, how deep it blinks. still: they get no brighter, because something else flashes.</summary>
    public void Step(float lit, Vector3 sun, float rings, in Matrix4x4 view, Vector2 half, float flicker, float seconds, bool still = false)
    {
        _time += seconds;
        var seen = Vector3.TransformNormal(sun, view);
        seen.Z = -seen.Z;                                              // right, up, ahead
        float strength = Strength(seen.Z);
        bool fresh = _fresh;
        if (_fresh)
        {
            (_fresh, _sunny, _view, _blinking, _busy) = (false, lit > .5f, strength, BlinkTime, 0);
            Shown = _sunny ? 1 : 0;
            foreach (var f in _fans) f.Lives = false;
        }
        _view += (strength - _view) * (1 - MathF.Exp(-seconds / Settles));
        Shade(lit, flicker, seconds);
        Aim(seen, rings, view, half, fresh, seconds);
        Calm(fresh, seconds, still);
    }

    /// <summary>Blinking and fans that come and go can meet. The light of all of them together may still get brighter only 3 times in a second: the fourth time it waits.</summary>
    void Calm(bool fresh, float seconds, bool still)
    {
        const float Much = .22f;                                      // of all their light, what counts as brighter or darker
        float wanted = Rays.Sum(r => r.Bright) / Three.Sum(t => t.Bright);
        if (fresh && !still) (_light, _high, _low, _rose) = (wanted, wanted, wanted, wanted > .5f);
        float light = still ? Math.Min(wanted, _light) : wanted;
        if (_rose)
        {
            _high = Math.Max(_high, light);
            if (light < _high - Much) (_rose, _low) = (false, light);
        }
        if (!_rose)
        {
            _low = Math.Min(_low, light);
            if (light > _low + Much)
            {
                if (_time - _rises[2] < Second) light = _low + Much;
                else (_rose, _high, _rises[2], _rises[1], _rises[0]) = (true, light, _rises[1], _rises[0], _time);
            }
        }
        // after it waited it comes softly
        if (_waits && light > _light) light = Math.Min(light, _light + seconds / Fades);
        _waits = light < wanted;
        _light = light;
        if (_waits) for (int i = 0; i < Most; i++) Rays[i].Bright *= light / wanted;
    }

    void Shade(float lit, float flicker, float seconds)
    {
        _busy *= MathF.Exp(-seconds / .8f);
        if (_sunny ? lit < Shades : lit > Lights)
        {
            _sunny = !_sunny;
            // coming on brightens it once more than going off does: with all blinks 3 times, with the short ones twice, without any once
            int plain = _sunny ? 1 : 0, flashes = plain;
            _blinking = BlinkTime;
            if (flicker > 0 && (May(3) || May(1 + plain))) (_blinking, _blinks, flashes) = May(3) ? (0, Blinks, 2 + plain) : (0, Short, 1 + plain);
            (_from, _pace) = (Shown, (_sunny ? May(1) : _time - _flashes[2] > 1) ? Quickly : Softly);
            for (int n = flashes; n > 0; n--) (_flashes[2], _flashes[1], _flashes[0]) = (_flashes[1], _flashes[0], _time);
            _busy = Math.Min(_busy + .35f, 1);
        }
        float to = _sunny ? 1 : 0;
        if (_blinking >= BlinkTime)
        {
            Shown += (to - Shown) * (1 - MathF.Exp(-seconds / _pace));
            return;
        }
        _blinking = Math.Min(_blinking + seconds, BlinkTime);
        int i = 1;
        while (_blinks[i].At < _blinking) i++;
        var (a, b) = (_blinks[i - 1], _blinks[i]);
        float blink = a.Way + (b.Way - a.Way) * (_blinking - a.At) / (b.At - a.At), even = _blinking / BlinkTime;
        Shown = _from + (to - _from) * (even + (blink - even) * Math.Min(flicker, 1));
    }

    /// <summary>So many flashes more, with those of the last second and the time that blinking takes?</summary>
    bool May(int more) => _time - _flashes[3 - more] > 1 + BlinkTime;

    void Aim(Vector3 sun, float rings, in Matrix4x4 view, Vector2 half, bool fresh, float seconds)
    {
        float wide = half.X / half.Y / 2;                             // half the picture
        var way = new Vector2(sun.X, sun.Y);
        way = way.LengthSquared() < 1e-8f ? Vector2.UnitY : Vector2.Normalize(way);
        float edge = 1 / Math.Max(MathF.Abs(way.X) / wide, MathF.Abs(way.Y) * 2);          // from the middle to where the way to the sun leaves the picture
        float far = sun.Z > .02f ? new Vector2(sun.X, sun.Y).Length() / sun.Z / half.Y / 2 : 99;
        Motion(sun, way * far, rings, view, half, wide, fresh, seconds);

        // from the side of the sun, never from farther than this, or they would be parallel
        var source = way * (edge + Math.Clamp(far - edge, 0, .62f));
        var middle = new Vector2(.5f * (1 - Smooth(.1f, .6f, MathF.Abs(way.X))), .30f - .32f * Smooth(.15f, .6f, way.Y)) - source;
        float turn = Degrees(middle);
        bool flat = Three.All(t => MathF.Abs(MathF.IEEERemainder(turn + t.Angle, 180)) <= Steepest);
        foreach (var f in _fans)
            if (f.Lives) Move(f, flat, turn, view, half, seconds);
        if (flat && _turns < Fast && _gap > 5 + 2 * Fades * _nears && _view > .1f && !_fans.Any(f => f.Lives && !f.Leaves) && Array.Find(_fans, f => !f.Lives) is { } next)
        {
            Come(next, source, turn, view, half, wide);
            next.Way = fresh ? 1 : 0;
        }
        for (int i = 0; i < Most; i++) Rays[i] = _fans[i / 3].Lives ? Live(i, _fans[i / 3], view, half, wide) : default;
    }

    /// <summary>at: the sun, in heights of the picture from its middle.</summary>
    void Motion(Vector3 sun, Vector2 at, float rings, in Matrix4x4 view, Vector2 half, float wide, bool fresh, float seconds)
    {
        var closest = Vector3.Normalize(new(Math.Clamp(at.X, -wide, wide) * 2 * half.Y, Math.Clamp(at.Y, -.5f, .5f) * 2 * half.Y, 1));
        var ahead = new Vector3(-view.M13, -view.M23, -view.M33);
        float gap = (Between(sun, closest) - rings) * 180 / MathF.PI;
        if (fresh) (_nears, _turns) = (0, 0);
        else if (seconds > 0)
        {
            float share = 1 - MathF.Exp(-seconds / .1f);
            _nears += (Math.Max(_gap - gap, 0) / seconds - _nears) * share;
            _turns += (Between(ahead, _ahead) * 180 / MathF.PI / seconds - _turns) * share;
        }
        (_gap, _ahead) = (gap, ahead);
    }

    void Move(Fan f, bool flat, float turn, in Matrix4x4 view, Vector2 half, float seconds)
    {
        var end = Vector3.TransformNormal(f.Ends[1], view);
        float slid = end.Z < -.05f ? Vector2.Dot(Seen(end, half) - f.Before, f.Along[1]) : 9;
        // early enough to be gone when the rings come into the picture
        f.Leaves |= !flat || _gap < Math.Max(3, _nears * Fades + 1) || slid > Slides || slid < (_turns < Slow ? -.1f : -Slides) || MathF.Abs(MathF.IEEERemainder(turn + Three[1].Angle - Degrees(f.Along[1]), 360)) > Off;
        f.Way = Math.Clamp(f.Way + (f.Leaves ? -seconds : seconds) / Fades, 0, 1);
        if (f.Leaves) f.Way = Math.Min(f.Way, (_gap - 1) / 2);
        f.Lives = !f.Leaves || f.Way > 0;
    }

    static void Come(Fan f, Vector2 source, float turn, in Matrix4x4 view, Vector2 half, float wide)
    {
        (f.Lives, f.Leaves) = (true, false);
        Matrix4x4.Invert(view, out var back);
        for (int i = 0; i < 3; i++)
        {
            var (sin, cos) = MathF.SinCos((turn + Three[i].Angle) * MathF.PI / 180);
            f.Along[i] = new(cos, sin);
            var end = source + f.Along[i] * ((Enters(source, f.Along[i], wide) ?? 0) + Three[i].Length);
            f.Ends[i] = Vector3.Normalize(Vector3.TransformNormal(new(end.X * 2 * half.Y, end.Y * 2 * half.Y, -1), back));
            if (i == 1) f.Before = end;
        }
    }

    /// <summary>One of a fan, as it stands now. Each lives in its own rhythm.</summary>
    Ray Live(int i, Fan f, in Matrix4x4 view, Vector2 half, float wide)
    {
        var s = Three[i % 3];
        var along = f.Along[i % 3];
        var end = Vector3.TransformNormal(f.Ends[i % 3], view);
        if (end.Z > -.05f) return default;
        const float Back = 9;                                         // it began far outside of the picture
        var from = Seen(end, half) - along * Back;
        if (Enters(from, along, wide) is not { } begins || begins >= Back) return default;
        float swells = 1 + .22f * Wave(i + 7, .43);
        return new Ray
        {
            Begins = from + along * begins, Along = along, Length = (Back - begins) * (1 + .16f * Wave(i + 13, .37)), Wide = s.Wide * swells, Widens = s.Widens * swells,
            // livelier along trees
            Bright = s.Bright * _view * Shown * Smooth(0, 1, f.Way) * (.80f + .20f * Wave(i + 19, .62)) * (1 - _busy * .3f * (1 + Wave(i + 29, 1.4))), Wing = s.Wing,
        };
    }

    /// <summary>How far from there it comes into the picture, if it does.</summary>
    static float? Enters(Vector2 from, Vector2 along, float wide)
    {
        float x0 = (-wide - from.X) / along.X, x1 = (wide - from.X) / along.X, y0 = (-.5f - from.Y) / along.Y, y1 = (.5f - from.Y) / along.Y;
        float begins = Math.Max(Math.Max(Math.Min(x0, x1), Math.Min(y0, y1)), 0);
        return begins < Math.Min(Math.Max(x0, x1), Math.Max(y0, y1)) ? begins : null;
    }

    /// <summary>Where the camera sees a direction, in heights of the picture from its middle.</summary>
    static Vector2 Seen(Vector3 way, Vector2 half) => new Vector2(way.X, way.Y) / (-way.Z * half.Y * 2);
    static float Degrees(Vector2 way) => MathF.Atan2(way.Y, way.X) * 180 / MathF.PI;
    /// <summary>The angle, also a very small one.</summary>
    static float Between(Vector3 a, Vector3 b) => 2 * MathF.Atan2((a - b).Length(), (a + b).Length());

    /// <summary>-1 to 1. Two waves that never meet the same way again. speed: of the slower one, in turns per second.</summary>
    float Wave(int i, double speed)
    {
        speed *= 1 + .13 * (i % 5);
        return (float)(.6 * Math.Sin(Math.Tau * (speed * _time + i * .37)) + .4 * Math.Sin(Math.Tau * (speed * 1.73 * _time + i * .61)));
    }

    static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
