using System.Numerics;

namespace Effects;

/// <summary>A streak of light on the screen, in heights of the picture from its middle, y up. Bright: 0 to 1. Wide: half its width where it begins, and how much it gains for each height.</summary>
public struct Ray
{
    public Vector2 Begins, Along;
    public float Length, Wide, Widens, Bright, Wing;                 // wing: the side of its soft edge, -1 or 1
    public bool Inside;                                               // it begins softly in the picture, and not at its edge
}

/// <summary>
/// Thin streaks of light that come in from where the sun is, also when it is outside the picture, as anime backgrounds have them.
/// They flicker off when the car gets into the shade, and on again in the sun. No graphics.
/// </summary>
public sealed class SunRays
{
    public const int Most = 6;
    const float FullTo = 100, GoneAt = 135;                          // degrees between the view and the sun
    const float Settles = .15f, Quickly = .06f, Softly = .5f;        // seconds: to a new view, and to shade or sun without blinking, and when that would flash
    const float Shades = .35f, Lights = .65f;                        // share of the car in the sun, below and above which it changes
    const float BlinkTime = .32f;
    // (seconds, how far on the way), uneven
    static readonly (float At, float Way)[] Blinks = { (0, 0), (.05f, .85f), (.11f, .2f), (.17f, 1), (.24f, .5f), (BlinkTime, 1) }, Short = { (0, 0), (.07f, .85f), (.14f, .2f), (BlinkTime, 1) };       // short: when it changed not long ago

    // angle from the middle one in degrees, half width, widening, length, brightness, wing
    static readonly (float Angle, float Wide, float Widens, float Length, float Bright, float Wing)[]
        Outside = { (-4.2f, .0075f, .012f, .56f, .75f, 1), (-.8f, .0135f, .013f, .62f, 1, -1), (5.6f, .0085f, .004f, .42f, .95f, -1) },
        Around = { (38, .008f, .018f, .50f, .95f, -1), (56, .005f, .010f, .36f, .80f, 1), (141, .007f, .014f, .44f, .90f, 1) };     // of a sun in the picture

    public readonly Ray[] Rays = new Ray[Most];
    /// <summary>1 in the sun, 0 in the shade, and what is in between while it changes.</summary>
    public float Shown { get; private set; }
    // It may flash no more than 3 times in a second, because fast flashing harms some people: when it got brighter lately, newest first
    readonly double[] _flashes = { -9, -9, -9 };
    float _view, _from, _blinking = BlinkTime, _pace = Quickly, _busy;
    bool _sunny, _fresh = true;
    (float At, float Way)[] _blinks = Blinks;
    double _time;

    /// <summary>The next Step takes everything as it is, for a car or a camera that was put somewhere else.</summary>
    public void Jump() => _fresh = true;

    /// <summary>1 with the sun in view or to the side, 0 behind. ahead: cosine of the angle between the view and the sun.</summary>
    public static float Strength(float ahead) => 1 - Smooth(FullTo, GoneAt, MathF.Acos(Math.Clamp(ahead, -1, 1)) * 180 / MathF.PI);

    /// <summary>lit: share of the car in the sun. sun: where it is for the camera: right, up, ahead. half: of the picture, 1 m ahead. flicker: 0 to 1, how deep it blinks.</summary>
    public void Step(float lit, Vector3 sun, Vector2 half, float flicker, float seconds)
    {
        _time += seconds;
        float view = Strength(sun.Z);
        if (_fresh)
        {
            (_fresh, _sunny, _view, _blinking, _busy) = (false, lit > .5f, view, BlinkTime, 0);
            Shown = _sunny ? 1 : 0;
        }
        _view += (view - _view) * (1 - MathF.Exp(-seconds / Settles));
        Shade(lit, flicker, seconds);
        Aim(sun, half);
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

    void Aim(Vector3 sun, Vector2 half)
    {
        float wide = half.X / half.Y / 2;                             // half the picture
        var way = new Vector2(sun.X, sun.Y);
        way = way.LengthSquared() < 1e-8f ? Vector2.UnitY : Vector2.Normalize(way);
        float edge = 1 / Math.Max(MathF.Abs(way.X) / wide, MathF.Abs(way.Y) * 2);          // from the middle to where the way to the sun leaves the picture
        float far = sun.Z > .02f ? new Vector2(sun.X, sun.Y).Length() / sun.Z / half.Y / 2 : 99;
        float all = _view * Shown;
        // the sun outside: from its side, never from farther than this, or the streaks would be parallel
        var source = way * (edge + Math.Clamp(far - edge, 0, .62f));
        var middle = new Vector2(.5f * (1 - Smooth(.1f, .6f, MathF.Abs(way.X))), .30f - .32f * Smooth(.15f, .6f, way.Y)) - source;
        float turn = MathF.Atan2(middle.Y, middle.X), outside = all * Smooth(-.02f, .12f, far - edge);
        for (int i = 0; i < Outside.Length; i++) Rays[i] = Live(i, source, turn, Outside[i], outside, wide);
        // and in the picture: from its rim to the sides, and up, or down when it stands near the top, where they would leave the picture
        float inside = all * (1 - Smooth(-.08f, .06f, far - edge));
        source = way * Math.Min(far, 9);
        float up = 1 - 2 * Smooth(0, .3f, source.Y);
        for (int i = 0; i < Around.Length; i++)
        {
            var s = Around[i];
            s.Angle = s.Angle < 90 ? s.Angle * up : 180 - (180 - s.Angle) * up;
            Rays[Outside.Length + i] = Live(Outside.Length + i, source, 0, s, inside, null);
        }
    }

    /// <summary>Each lives in its own rhythm. frame: half the width of the picture, for a streak that begins at its edge.</summary>
    Ray Live(int i, Vector2 source, float turn, (float Angle, float Wide, float Widens, float Length, float Bright, float Wing) s, float bright, float? frame)
    {
        float angle = turn + (s.Angle + .9f * Wave(i, .31)) * MathF.PI / 180;
        var along = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float begins = .095f;
        if (frame is { } wide)
        {
            // where it comes into the picture
            float x0 = (-wide - source.X) / along.X, x1 = (wide - source.X) / along.X, y0 = (-.5f - source.Y) / along.Y, y1 = (.5f - source.Y) / along.Y;
            begins = Math.Max(Math.Max(Math.Min(x0, x1), Math.Min(y0, y1)), 0);
            if (!(begins < Math.Min(Math.Max(x0, x1), Math.Max(y0, y1)))) bright = 0;
        }
        float swells = 1 + .22f * Wave(i + 7, .43);
        return new Ray
        {
            Begins = source + along * begins, Along = along, Length = s.Length * (1 + .16f * Wave(i + 13, .37)), Wide = s.Wide * swells, Widens = s.Widens * swells,
            // livelier along trees
            Bright = s.Bright * bright * (.80f + .20f * Wave(i + 19, .62)) * (1 - _busy * .3f * (1 + Wave(i + 29, 1.4))), Wing = s.Wing, Inside = frame == null,
        };
    }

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
