using System.Numerics;
using CarPhysics;

namespace Effects;

/// <summary>What flies off in a crash. Glass: a small cube, as the panes of cars break. Chip: of paint. Splinter: of dark plastic. Spark: of metal that scrapes.</summary>
public enum ShardKind { Glass, Chip, Splinter, Spark }

/// <summary>
/// A hit on a car, counted from the origin. At: the place. Out: away from what the car hit, level. Velocity: of the car. Speed: how much of it the hit took or gave, in m/s. Along: how far the place reaches to both sides, in m.
/// Light, Shade: the color of its paint in the sun and in the shade, as RGBA. Own: it is the driven car.
/// </summary>
public readonly record struct Smash(Vector3 At, Vector3 Out, Vector3 Velocity, float Speed, float Along, uint Light, uint Shade, bool Own = true);

/// <summary>
/// The small bits of a crash. They fly in an arc, bounce once and stay where they come to rest, until new ones need their places or the car is far away. Only to look at: they push nothing.
/// Two rings, of those that fly and of those that lie: a new one takes the place of the oldest. Nothing is done for those that lie. Steps with the car, so a recorded drive has the same. No graphics.
/// </summary>
/// <param name="lying">How many may lie: a hard crash of two cars leaves about 500.</param>
public sealed class Shards(int capacity, int lying)
{
    struct Shard
    {
        public Vector3 At, Velocity;
        public Quaternion Turn;
        public Vector3 Axis;                                    // that it tumbles around, times radians a second
        public float Size, Left, Under;                         // m; seconds until it is gone; height of the ground there, as far as it knows
        public ShardKind Kind;
        public uint Light, Shade;
        public bool Bounced;
    }

    const float Gravity = 9.8f;                                 // m/s2
    const float Longest = 4;                                    // seconds in the air, for one that falls off a bridge
    const float Farthest = 100;                                 // m from the car, and from the eye: a chip is about one pixel there
    const int Looks = 60;                                       // steps between two looks for those that are farther
    const float SparksFrom = 6, SparksFull = 20;                // m/s that a car slides along a wall
    const uint Pane = 0xFFF4FFE6, PaneShade = 0xFFB4A070, Dark = 0xFF5C4E4A, DarkShade = 0xFF281C1A, Hot = 0xFF8CF4FF, Glows = 0xFF30A8FF;
    /// <summary>From which speed of a hit on, in m/s, how many for each m/s more, and at most.</summary>
    static readonly (float From, float Each, int Most) Chips = (2.5f, 4.6f, 40), Splinters = (4, 3.4f, 24), Dust = (4, .4f, 5);

    readonly Shard[] _all = new Shard[capacity];
    readonly BitCopy[] _lie = new BitCopy[lying];               // the oldest one is at _nextLying when all places are taken, or else at 0
    int _next, _alive, _nextLying, _lying, _steps;
    uint _made;
    float _sparks;                                              // share of the next one that is due
    (Vector3 At, Vector3 Slides, Vector3 Off, float Much, float Left) _scrape;      // Left: seconds

    public int Capacity => _all.Length;
    /// <summary>How many fly.</summary>
    public int Count => _alive;
    /// <summary>Those that lie, ready to draw. Changed: goes up when there are others.</summary>
    public ReadOnlySpan<BitCopy> Lying => _lie.AsSpan(0, _lying);
    /// <summary>The array that has them, for SetData.</summary>
    public BitCopy[] LyingPlaces => _lie;
    public int MostLying => _lie.Length;
    public int Changed { get; private set; }
    /// <summary>How many there have been so far.</summary>
    public uint Made => _made;
    /// <summary>For tests.</summary>
    public IEnumerable<(ShardKind Kind, Vector3 At, Vector3 Velocity)> All => _all.Where(s => s.Size > 0).Select(s => (s.Kind, s.At, s.Velocity));

    public void Clear()
    {
        Array.Clear(_all);
        (_next, _alive, _made, _sparks, _scrape, _nextLying, _lying) = (0, 0, 0, 0, default, 0, 0);
        Changed++;
    }

    /// <summary>As Marks.MoveOrigin.</summary>
    public void MoveOrigin(Vector2 by)
    {
        _scrape.At -= new Vector3(by, 0);
        if (_alive > 0) foreach (ref var s in _all.AsSpan()) s.At -= new Vector3(by, 0);
        foreach (ref var s in _lie.AsSpan(0, _lying)) s.Place -= new Vector4(by, 0, 0);
        Changed++;
    }

    static int Many((float From, float Each, int Most) of, float speed, float amount) => (int)Math.Min(Math.Max(speed - of.From, 0) * of.Each * amount, of.Most * amount);

    /// <summary>Chips and splinters at the place of a hit, and a puff of dust. The harder, the more; none for a bump.</summary>
    public void Crash(in Smash s, EffectSettings settings, Puffs puffs, float time)
    {
        var side = new Vector3(-s.Out.Y, s.Out.X, 0);
        float wild = MathF.Sqrt(s.Speed);
        for (int k = Many(Chips, s.Speed, settings.ChipsAmount); k > 0; k--) One(s, ShardKind.Chip, .037f + .058f * Luck(8), s.Light, s.Shade);
        for (int k = Many(Splinters, s.Speed, settings.ChipsAmount); k > 0; k--) One(s, ShardKind.Splinter, .05f + .08f * Luck(8), Dark, DarkShade);
        for (int k = Many(Dust, s.Speed, settings.CrashDust); k > 0; k--)
        {
            _made++;
            (s.Own ? puffs : puffs.Others ?? puffs).Add(s.At + side * (s.Along * (Luck(1) * 2 - 1)) + new Vector3(0, 0, -.25f + .3f * Luck(2)), s.Out * (.6f + Luck(3)) + side * (Luck(4) * 2 - 1) + new Vector3(0, 0, .5f), PuffKind.Exhaust, .7f + .4f * Luck(5), .10f + .012f * s.Speed, time);
        }

        void One(in Smash s, ShardKind kind, float size, uint light, uint shade)
        {
            _made++;
            var at = s.At + side * (s.Along * (Luck(1) * 2 - 1)) + new Vector3(0, 0, .5f * Luck(2) - .2f);
            New(kind, at, s.Velocity * (.3f + .5f * Luck(3)) + s.Out * (wild * (.2f + .9f * Luck(4)) * Reach(Luck(4))) + side * (wild * (Luck(5) - .5f) * 1.3f * Reach(MathF.Abs(Luck(5) * 2 - 1))) + new Vector3(0, 0, .5f + wild * .9f * Luck(6)), size, Longest, light, shade, s.At.Z - .6f);
        }
    }

    /// <summary>A lamp or a pane breaks into cubes. half: its size along the car's axes, turned as the car. velocity: of the car.</summary>
    public void Break(Vector3 middle, Vector3 half, Quaternion turn, Vector3 velocity, int many, EffectSettings settings)
    {
        var out_ = Vector3.Transform(half.X < half.Y ? new Vector3(1, 0, 0) : new(0, 1, 0), turn);
        for (int k = (int)(many * settings.GlassAmount); k > 0; k--)
        {
            _made++;
            var at = middle + Vector3.Transform(half * new Vector3(Luck(1) * 2 - 1, Luck(2) * 2 - 1, Luck(3) * 2 - 1), turn);
            New(ShardKind.Glass, at, velocity * (.5f + .4f * Luck(4)) + (out_ * (3 * (Luck(5) - .5f)) + new Vector3(Luck(6) - .5f, Luck(7) - .5f, 0) * 2) * Reach(MathF.Abs(Luck(5) * 2 - 1)) + new Vector3(0, 0, 2 * Luck(8)), .017f + .015f * Luck(9), Longest, Pane, PaneShade, middle.Z - .8f);
        }
    }

    /// <summary>One step of metal that slides along something hard. slides: how fast, over it. off: away from it.</summary>
    public void Scrape(Vector3 at, Vector3 slides, Vector3 off, EffectSettings settings)
    {
        float much = settings.SparksAmount * Math.Clamp((slides.Length() - SparksFrom) / (SparksFull - SparksFrom), 0, 1);
        if (much <= 0) return;
        // a car that scrapes along a wall leaves it for some steps and comes back
        _scrape = (at, slides, off, much, .08f);
    }

    void Sparkle(float dt)
    {
        ref var s = ref _scrape;
        _sparks += 190 * s.Much * dt;
        for (; _sparks >= 1; _sparks--)
        {
            _made++;
            New(ShardKind.Spark, s.At + new Vector3(0, 0, .3f * (Luck(1) - .5f)), s.Slides * (.35f + .45f * Luck(2)) + s.Off * (.4f + 2 * Luck(3)) + new Vector3(0, 0, 2.8f * Luck(4) - .1f), .13f + .16f * Luck(5), .2f + .3f * Luck(6), Hot, Glows, s.At.Z - .6f);
        }
        s.At += s.Slides * dt;
        s.Left -= dt;
    }

    /// <summary>0 to 1, always the same for the same one.</summary>
    float Luck(uint what) => Leaves.Chance(_made, what);

    /// <summary>How much faster one flies off for its luck. 1 for most, over 1.3 for one in ten, and up to 2.5. Taken from the luck that already sends it far, so that the middle one lands where it would without.</summary>
    static float Reach(float luck) => MathF.Pow(2.5f, MathF.Pow(luck, 12));

    void New(ShardKind kind, Vector3 at, Vector3 velocity, float size, float lasts, uint light, uint shade, float under)
    {
        ref var s = ref _all[_next];
        _next = (_next + 1) % _all.Length;
        if (s.Size == 0) _alive++;
        var axis = new Vector3(Luck(20) - .5f, Luck(21) - .5f, Luck(22) - .5f);
        s = new() { At = at, Velocity = velocity, Kind = kind, Size = size, Left = lasts, Light = light & 0xFFFFFF | (uint)kind << 24, Shade = shade, Under = under, Axis = axis * 40, Turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis + new Vector3(.01f)), Luck(23) * MathF.Tau) };
    }

    void Lay(in Shard s)
    {
        var ahead = Vector3.Transform(Vector3.UnitX, s.Turn);
        float half = MathF.Atan2(ahead.Y, ahead.X) / 2;
        _lie[_nextLying] = new() { Place = new(s.At, s.Size), Turn = new(0, 0, MathF.Sin(half), MathF.Cos(half)), Light = s.Light, Shade = s.Shade };
        _nextLying = (_nextLying + 1) % _lie.Length;
        _lying = Math.Min(_lying + 1, _lie.Length);
        Changed++;
    }

    /// <summary>Takes away those that lie far from the car. The others keep their order.</summary>
    void Leave(Vector2 car)
    {
        if (_lying == _lie.Length && _nextLying > 0)                 // the oldest one first
        {
            _lie.AsSpan(0, _nextLying).Reverse();
            _lie.AsSpan(_nextLying).Reverse();
            _lie.AsSpan().Reverse();
        }
        int left = 0;
        for (int i = 0; i < _lying; i++) if (!Far(_lie[i], car)) _lie[left++] = _lie[i];
        (_lying, _nextLying) = (left, left % _lie.Length);
        Changed++;
    }

    static bool Far(in BitCopy c, Vector2 car) => Vector2.DistanceSquared(new(c.Place.X, c.Place.Y), car) > Farthest * Farthest;

    /// <summary>One step of all of them. origin: what they count from. car: where it is, from there.</summary>
    public void Step(IWorld world, Vector2 origin, Vector2 car)
    {
        const float dt = (float)Car.Step;
        if (_scrape.Left > 0) Sparkle(dt);
        if (_lying > 0 && ++_steps % Looks == 0)
            foreach (ref readonly var c in _lie.AsSpan(0, _lying))
                if (Far(c, car)) { Leave(car); break; }
        if (_alive == 0) return;
        foreach (ref var s in _all.AsSpan())
        {
            if (s.Size == 0) continue;
            if ((s.Left -= dt) <= 0) { s = default; _alive--; continue; }
            // light things lose their speed in the air
            s.Velocity *= 1 - (s.Kind == ShardKind.Chip ? 1.6f : .5f) * dt;
            s.Velocity.Z -= Gravity * dt;
            s.At += s.Velocity * dt;
            var spin = s.Axis * (dt / 2);
            s.Turn = Quaternion.Normalize(s.Turn + new Quaternion(spin, 0) * s.Turn);
            if (s.At.Z > s.Under + .02f || s.Velocity.Z > 0) continue;
            // the ground is looked up only where one may have reached it
            s.Under = world.GroundAt(origin + new Vector2(s.At.X, s.At.Y), s.At.Z + .5f).Height;
            if (s.At.Z > s.Under + .02f) continue;
            if (s.Kind == ShardKind.Spark && s.Bounced) { s = default; _alive--; continue; }
            s.At.Z = s.Under + .02f;
            if (!s.Bounced)
            {
                s.Bounced = true;
                s.Velocity = new(s.Velocity.X * .45f, s.Velocity.Y * .45f, -s.Velocity.Z * .3f);
                s.Axis *= .6f;
                continue;
            }
            Lay(s);
            s = default;
            _alive--;
        }
    }

    /// <summary>Writes all that fly and show, and returns how many. Turn: how it is turned.</summary>
    /// <param name="late">Seconds that the picture of the car is behind the last step.</param>
    public int Write(Span<BitCopy> copies, Vector3 eye, float late = 0)
    {
        if (_alive == 0) return 0;
        int n = 0;
        foreach (ref readonly var s in _all.AsSpan())
        {
            if (s.Size == 0) continue;
            var at = s.At - s.Velocity * late;
            float far = Vector3.Distance(at, eye);
            if (far is > Farthest or < .3f) continue;
            float size = Math.Min(s.Size, far * .02f) * Math.Min(s.Left / .1f, 1);
            var q = s.Kind == ShardKind.Spark ? Along(s.Velocity) : s.Turn;
            copies[n++] = new() { Place = new(at, size), Turn = new(q.X, q.Y, q.Z, q.W), Light = s.Light, Shade = s.Shade };
        }
        return n;
    }

    /// <summary>Turns the way ahead to this one.</summary>
    static Quaternion Along(Vector3 way)
    {
        way = Vector3.Normalize(way);
        return way.X < -.999f ? new(0, 0, 1, 0) : Quaternion.Normalize(new(Vector3.Cross(Vector3.UnitX, way), 1 + way.X));
    }
}
