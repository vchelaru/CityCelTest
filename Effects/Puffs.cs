using System.Numerics;

namespace Effects;

/// <summary>Wisp: steam from a hood, so small that a full outline would make a bubble of every puff. Fire: of a wreck that burns, and higher up its black smoke.</summary>
public enum PuffKind { Smoke, Exhaust, Steam, LowSteam, Wisp, Fire }

/// <summary>What to draw: Place is the middle and the radius. Info: kind, and a number to tell them apart, or for a fire the height that it burns from. Light, Shade: its own colors as RGBA, 0 for those of its kind.</summary>
public struct PuffCopy
{
    public Vector4 Place;
    public Vector2 Info;
    public uint Light, Shade;
}

/// <summary>Puffs that slow down where they were made, drift with the wind, swell and shrink to nothing. A ring: a new one takes the place of the oldest.</summary>
/// <param name="others">Room for those of other cars. They have a ring of their own, so that they never take the place of the driven car's.</param>
/// <param name="fires">And for fires, which go on for long and would take the places of all others.</param>
/// <param name="wrecks">How many can burn, each with two balls that stay, see Stay.</param>
public sealed class Puffs(int capacity, int others = 0, int fires = 0, int wrecks = 0)
{
    struct Puff
    {
        public Vector3 At, Velocity;
        public PuffKind Kind;
        public float Born, Life, Radius;
        public Vector2 Wind;
        public uint Light, Shade;
        public float From;
        public int Wreck;
    }

    /// <summary>What a fire stays in front of: the foot of the windshield, and the top of the car. Foot, Under: see Guard.</summary>
    struct Cabin
    {
        public Vector3 At, Ahead, Foot, Under;
        public float Top;
    }

    const float Drag = 3;                       // 1/s
    readonly Puff[] _all = new Puff[capacity];
    int _made;
    const float Dark = 1.7f;                    // m above where it burns from: a ball whose lower side is up here is all smoke, see BallPS
    const float Cools = .7f;                    // how much of the way that the wind takes a ball counts as height: it gets as dark there
    const float Up = .35f;                      // m that a ball goes up for each that the windshield holds it back
    const float Gap = .05f;                     // m between fire and windshield, for the outline
    readonly Cabin[] _cabins = new Cabin[wrecks];
    readonly (Vector4 Place, float From, int Wreck)[] _still = new (Vector4, float, int)[wrecks * 2];
    int _stills;
    float _stilled = float.NegativeInfinity;    // when those were told

    public readonly Puffs? Others = others > 0 ? new(others) : null;
    public readonly Puffs? Fires = fires > 0 ? new(fires, wrecks: wrecks) : null;
    public int Capacity => _all.Length + _still.Length + (Others?.Capacity ?? 0) + (Fires?.Capacity ?? 0);
    /// <summary>How many there have been so far.</summary>
    public int Made => _made;
    /// <summary>How many balls of this wreck's fire stay where it burns now, see Stay: two while it burns, none while it only smokes.</summary>
    public int Stays(int wreck) { int n = 0; foreach (var s in _still.AsSpan(0, _stills)) if (s.Wreck == wreck) n++; return n; }

    /// <summary>What blows on the puffs from now on, in m/s: Car.WindHere. One keeps the wind that it was made in, since it lives for a second or so.</summary>
    public Vector2 Wind { get => _wind; set { _wind = value; if (Others != null) Others.Wind = value; if (Fires != null) Fires.Wind = value; } }
    Vector2 _wind;
    /// <summary>Each new puff asks it for the wind at its own place, which counts from the origin of its Latest. Null: all have Wind.</summary>
    public CarPhysics.Car? Car { get => _car; set { _car = value; if (Others != null) Others.Car = value; if (Fires != null) Fires.Car = value; } }
    CarPhysics.Car? _car;

    public void Clear()
    {
        Array.Clear(_all);
        _made = _stills = 0;
        Others?.Clear();
        Fires?.Clear();
    }

    /// <summary>As Marks.MoveOrigin.</summary>
    public void MoveOrigin(Vector2 by)
    {
        foreach (ref var p in _all.AsSpan()) p.At -= new Vector3(by, 0);
        foreach (ref var s in _still.AsSpan(0, _stills)) s.Place -= new Vector4(by, 0, 0);
        foreach (ref var c in _cabins.AsSpan()) (c.At, c.Foot) = (c.At - new Vector3(by, 0), c.Foot - new Vector3(by, 0));
        Others?.MoveOrigin(by);
        Fires?.MoveOrigin(by);
    }

    /// <summary>radius: in meters, when it is biggest. No two puffs in a row come out the same.</summary>
    /// <param name="from">The height that a fire burns from: the further from there, the darker.</param>
    public void Add(Vector3 at, Vector3 velocity, PuffKind kind, float life, float radius, float time, uint light = 0, uint shade = 0, float from = 0, int wreck = 0)
    {
        float a = Vary(.618f), b = Vary(.755f), c = Vary(.570f);
        _all[_made++ % _all.Length] = new()
        {
            At = kind == PuffKind.Smoke ? at + new Vector3(b, c, 0) * radius : at, Velocity = velocity * (1 + (kind == PuffKind.Wisp ? .06f : .4f) * c) + new Vector3(a, b, 0) * (kind == PuffKind.Fire ? .2f : .35f), Kind = kind, Born = time, Life = life * (1 + .25f * b), Radius = radius * (1 + (kind == PuffKind.Fire ? .2f : .35f) * a), Wind = _car?.WindAt(new(at.X, at.Y)) ?? _wind, Light = light, Shade = shade, From = from, Wreck = wreck,
        };
        float Vary(float pace) => _made * pace % 1 * 2 - 1;
    }

    /// <summary>A ball of a fire that stays: to be told again in every step, and gone soon after the last one.</summary>
    public void Stay(Vector3 at, float radius, float from, int wreck, float time)
    {
        if (time != _stilled) (_stills, _stilled) = (0, time);
        if (_stills < _still.Length) _still[_stills++] = (new(at, radius), from, wreck);
    }

    /// <summary>Where the cabin of a wreck begins now. No fire of it gets behind there, also none that burns already: people sit there. Only smoke goes over the roof.</summary>
    /// <param name="ahead">Of length 1.</param>
    /// <param name="top">The height of the highest part of the car.</param>
    /// <param name="foot">A point of a second plane that the cabin is behind too, if there is one: what is in front of either is outside.</param>
    /// <param name="under">Where that one faces, of length 1: ahead and down, so that smoke can come from below what hangs over.</param>
    public void Guard(int wreck, Vector3 at, Vector3 ahead, float top, Vector3 foot = default, Vector3 under = default) => _cabins[wreck] = new() { At = at, Ahead = ahead, Top = top, Foot = foot, Under = under };

    /// <param name="wind">Against the windshield it takes a ball up, and over the roof once that is all smoke.</param>
    Vector3 InFront(Vector3 at, float radius, float from, int wreck, Vector2 wind = default)
    {
        ref readonly var c = ref _cabins[wreck];
        float behind = radius + Gap - Vector3.Dot(at - c.At, c.Ahead);
        if (behind <= 0 || c.Ahead == default) return at;
        // level, so that it keeps its height, unless the car stands on its nose or its tail
        float steep = Math.Clamp(MathF.Abs(c.Ahead.Z) * 10 - 8.5f, 0, 1);
        var way = c.Ahead with { Z = c.Ahead.Z * steep };
        // how far it has to go for the second plane
        float under = c.Under == default ? float.MaxValue : Math.Max(radius + Gap - Vector3.Dot(at - c.Foot, c.Under), 0) / Math.Max(Vector3.Dot(way, c.Under), .01f);
        var below = at + way * under;
        float dark = at.Z - radius - from - Dark, back = Math.Max(-Vector2.Dot(wind, new(c.Ahead.X, c.Ahead.Y)), 1);
        if (steep == 0)
        {
            float up = Up * behind * (1 - 1 / back);
            at.Z += up;
            behind -= up * c.Ahead.Z;
        }
        // up there it goes on from where it was held, as fast as the wind, so that the smoke has no gap
        float free = steep > 0 ? 0 : Math.Max(Math.Min(dark, at.Z - radius - c.Top), 0) * back / (Climb(PuffKind.Fire) + Up * back);
        float held = Math.Max(behind - free, 0) / Vector3.Dot(way, c.Ahead);
        return under < held ? below : at + way * held;
    }

    /// <summary>In m/s: how fast the heat of a fire takes a puff up.</summary>
    static float Climb(PuffKind kind) => kind switch { PuffKind.Fire => 1.35f, _ => 0 };

    /// <summary>As Steam.Bulk. One of a fire comes out of the others, and grows until it is thin smoke.</summary>
    static float Bulk(PuffKind kind, float age)
    {
        if (kind != PuffKind.Fire) return Steam.Bulk(age);
        float grown = Math.Min(.35f + age * 9, 1), gone = Math.Max(age - .72f, 0) / .28f;
        return grown * (.52f + .48f * MathF.Pow(age, .8f)) * (1 - gone * gone);
    }

    /// <summary>Writes every puff that shows at a time, oldest first, and returns how many. Those right in front of the eye are smaller.</summary>
    /// <param name="smoke">Only tire smoke, or all but that.</param>
    public int Write(Span<PuffCopy> copies, float time, Vector3 eye, bool? smoke = null)
    {
        int n = 0;
        for (int i = Math.Max(_made - _all.Length, 0); i < _made; i++)
        {
            ref readonly var p = ref _all[i % _all.Length];
            if (smoke is { } only && only != (p.Kind == PuffKind.Smoke)) continue;
            float t = time - p.Born, age = t / p.Life;
            if (age is < 0 or >= 1) continue;
            // the air stops it, and takes it along where it blows
            float own = (1 - MathF.Exp(-Drag * t)) / Drag;
            var blown = p.Wind * (t - own);
            var at = p.At + p.Velocity * own + new Vector3(blown, Climb(p.Kind) * t);
            float radius = p.Radius * Bulk(p.Kind, age);
            if (p.Kind == PuffKind.Smoke) at.Z += radius * .7f;             // it sits on the ground
            radius *= Steam.NearEye(at, eye, p.Radius);
            if (radius < .005f) continue;
            float tell = i % 97;
            if (p.Kind == PuffKind.Fire)
            {
                float from = p.From - Cools * blown.Length();
                var front = InFront(at, radius, from, p.Wreck, p.Wind);
                (tell, at) = (from + front.Z - at.Z, front);            // it stays as dark as it was
            }
            copies[n++] = new() { Place = new(at, radius), Info = new((float)p.Kind, tell), Light = p.Light, Shade = p.Shade };
        }
        if (smoke != true && time - _stilled < .1f)
            foreach (var (place, from, wreck) in _still.AsSpan(0, _stills))
            {
                float radius = place.W * Steam.NearEye(new(place.X, place.Y, place.Z), eye, place.W);
                if (radius >= .005f) copies[n++] = new() { Place = new(InFront(new(place.X, place.Y, place.Z), radius, from, wreck), radius), Info = new((float)PuffKind.Fire, from) };
            }
        n += Others?.Write(copies[n..], time, eye, smoke) ?? 0;
        return n + (Fires?.Write(copies[n..], time, eye, smoke) ?? 0);
    }
}
