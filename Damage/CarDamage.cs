using System.Numerics;

namespace Damage;

/// <summary>
/// One hit. At: the place on the body, Way: where the push goes, into the car, both seen from the car. Speed: how much of it the car loses or gains, in m/s.
/// Wide: of what was hit, a post .2, a car 1.4, a wall 9. High: its top above the ground. Slides: only when it fell on its roof or a side, how fast it slid over the ground.
/// </summary>
public readonly record struct Hit(Vector3 At, Vector3 Way, float Speed, float Wide = 9, float High = 9, Vector3? Slides = null)
{
    /// <summary>In m/s. A softer hit leaves nothing. A fall comes down on an edge without a bumper, and scrapes.</summary>
    public float Harmless => Slides == null ? 2 : .5f;
}

/// <summary>What the paint looks like at a mark. Own: the color of what lies there.</summary>
public enum Tone : byte { Own, Bare, Primer, Crack }

/// <summary>A flat shape on a triangle, which goes with it when it bends. Corners: shares of the triangle's second and third corner. Rank: a repair takes the highest first.</summary>
public readonly record struct Mark(int Triangle, Vector2 A, Vector2 B, Vector2 C, Tone Tone, float Lift, float Rank);

/// <summary>A lamp or a pane that broke: its middle and half its size, seen from the car, and how many cubes of glass fall out of it.</summary>
public readonly record struct Shatter(Vector3 At, Vector3 Half, int Many);

/// <summary>
/// What has happened to one car, and its shape because of that. The state is only the list of hits and repairs: the same ones in the same order always give the same car.
/// </summary>
public sealed class CarDamage
{
    static float Deep(float over) => .042f * MathF.Pow(over, .75f);        // m of dent, for the m/s above that
    const float Bend = .62f;                            // cosine of the angle from which on a bend is a crease

    /// <summary>Of a hit, or a repair with the share of the damage that it takes away, or the loss of all boxes.</summary>
    public readonly record struct Event(Hit Hit, float Repair, bool Unload = false);

    readonly List<Event> _events = [];
    readonly List<Mark> _marks = [];
    readonly Vector3[] _shift;                          // of each corner
    readonly bool[] _touched;                           // corners that a hit has moved
    readonly HashSet<int> _shattered = [];               // lamps that have their shards

    public CarBody Body { get; }
    public IReadOnlyList<Event> Events => _events;
    public IReadOnlyList<Mark> Marks => _marks;
    /// <summary>The corners now, with the parts that hang.</summary>
    public Vector3[] Now { get; }
    public Vector3[] Faces { get; }
    public Vector3[] Normals { get; }
    /// <summary>How loose each part is: from .5 on it hangs or stands open, from 1 on as far as it can.</summary>
    public float[] Loose { get; } = new float[Enum.GetValues<Part>().Length];
    readonly float[] _side = new float[Enum.GetValues<Part>().Length];      // and at which end, 1: left
    /// <summary>Of each piece of the model that is a lamp: broken from 1 on.</summary>
    public Dictionary<int, float> Lamps { get; } = [];
    /// <summary>The panes that are cracked, by their piece.</summary>
    public HashSet<int> Cracked { get; } = [];
    /// <summary>The lamps and panes that are broken, by their piece.</summary>
    public HashSet<int> Broken => [.. Cracked, .. Lamps.Where(l => l.Value >= 1).Select(l => l.Key)];
    /// <summary>Those that broke since only the ones in before were.</summary>
    public Shatter[] Shatters(HashSet<int> before)
    {
        var now = Broken;
        now.ExceptWith(before);
        return now.Count == 0 ? [] : Body.Lamps.Concat(Body.Panes).Where(p => now.Contains(p.Piece)).Select(p =>
        {
            Vector3 low = new(9), high = new(-9);
            foreach (int t in p.Triangles)
                for (int k = 0; k < 3; k++) (low, high) = (Vector3.Min(low, Now[Body.Corners[t * 3 + k]]), Vector3.Max(high, Now[Body.Corners[t * 3 + k]]));
            var size = high - low;
            bool lamp = Lamps.ContainsKey(p.Piece), windshield = !lamp && size.Y > Body.Form.Width / 2 && low.X > 0;
            // a windshield is two panes with a film between them, which holds what breaks
            return new Shatter((low + high) / 2, size / 2, lamp ? 24 : windshield ? 16 : 60);
        }).ToArray();
    }
    /// <summary>What each Trim took: from 1 on it has fallen off.</summary>
    public float[] Trims { get; } = new float[(int)Trim.Wing + 1];
    /// <summary>How easily trims and the caps of the wheels fall off, 0 for never.</summary>
    public float Sheds { get; set; } = 1;
    /// <summary>What the bottom of the front corners took, left and right: from 1 on it has fallen off.</summary>
    public float[] Skirts { get; } = new float[2];
    readonly float[] _streaks = new float[5];           // bundles of scratches in front, behind, left and right, and on the roof
    /// <summary>It has fallen off.</summary>
    public bool Gone(int triangle) => Body.TrimOf[triangle] is >= 0 and var trim && Trims[(int)trim] >= 1 || Body.Skirt[triangle] is >= 0 and var k && Skirts[k] >= 1 || Fallen(Body.PartOf[Body.Corners[triangle * 3]]);
    bool Fallen(Part part) => part switch { Part.LeftMirror or Part.RightMirror => Loose[(int)part] >= 1.7f, Part.FrontBumper or Part.RearBumper => Loose[(int)part] >= 1.6f, Part.Hood => Loose[(int)part] >= 1.1f, Part.Pipe => Loose[(int)part] >= 3, >= Part.Box => Loose[(int)part] >= 1, _ => false };
    /// <summary>What has fallen off: of each piece a number, which PieceOf gives for its triangles.</summary>
    public IEnumerable<int> Off => Enum.GetValues<Part>().Where(Fallen).Select(p => (int)p).Concat(Enumerable.Range(0, 2).Where(k => Skirts[k] >= 1).Select(k => Corner + k))
        .Concat(Enumerable.Range(0, Trims.Length).Where(k => Trims[k] >= 1).Select(k => First + k)).Concat(Enumerable.Range(0, 4).Where(k => Sheds > 0 && Wheels[k] >= 1).Select(k => Cap + k)).Concat(Enumerable.Range(0, 4).Where(WheelOff).Select(k => Wheel + k));
    public static bool IsBox(int piece) => piece is >= (int)Part.Box and <= (int)Part.Box4;
    const int Corner = 100, First = 200;
    /// <summary>The number of the first wheel's cap, which is a piece of the wheel.</summary>
    public const int Cap = 300;
    /// <summary>The number of the first wheel.</summary>
    public const int Wheel = 400;
    public int PieceOf(int triangle) => Body.TrimOf[triangle] is >= 0 and var trim && (Trims[(int)trim] >= 1 || Body.PartOf[Body.Corners[triangle * 3]] == Part.Body) ? First + (int)trim : Body.Skirt[triangle] is >= 0 and var k ? Corner + k : (int)Body.PartOf[Body.Corners[triangle * 3]];
    /// <summary>What each wheel took, front left, front right, rear left, rear right: from 1 on its cap is gone.</summary>
    public float[] Wheels { get; } = new float[4];
    /// <summary>How far a wheel leans, its top toward the car, in radians.</summary>
    public float Leans(int wheel) => Math.Min(Wheels[wheel] * .06f, .16f);
    /// <summary>How far a wheel arch has moved on the car, in m: the middle of its rim. The wheel goes along to the side, or a flank that is pushed in leaves it standing beside the car.
    /// Ahead and up it stays, because Clear keeps the metal off it there.</summary>
    public Vector3 Arch(int wheel)
    {
        var rim = Body.Arches[wheel];
        var sum = Vector3.Zero;
        foreach (int i in rim) sum += _shift[i];
        return rim.Length == 0 ? sum : sum / rim.Length;
    }
    /// <summary>In m/s: one hit that changes the car's speed by so much makes a wreck of it, and more of the smaller ones do. 0: none does, as for the driven car.</summary>
    public float GivesUp { get; set; }
    /// <summary>What a wheel of a wreck takes until it falls off, as Wheels.</summary>
    public float Holds { get; set; } = float.MaxValue;
    /// <summary>It can't drive any more.</summary>
    public bool Wreck => Wrecked || Breaks(Strain, GivesUp);
    /// <summary>It is one whatever it took, see MakeWreck.</summary>
    public bool Wrecked { get; private set; }

    /// <summary>
    /// A car that somebody drives is out: it looks as a car of the traffic that can't drive any more. If its hits so far wouldn't have been enough for one of those,
    /// it gets hard ones in front and behind until they are. givesUp, holds: as GivesUp and Holds of the traffic.
    /// </summary>
    public void MakeWreck(float givesUp, float holds)
    {
        const float speed = 18;                         // m/s of each
        var f = Body.Form;
        (Wrecked, Holds) = (true, holds);
        for (int i = 0; i < 24 && !Breaks(Strain, givesUp); i++)
        {
            bool front = i % 3 < 2;
            float side = (i % 2 == 0 ? .3f : -.3f) * f.Width;
            Take(new(new(front ? f.Length / 2 : -f.Length / 2, side, .5f), new(front ? -1 : 1, 0, 0), speed, i < 2 ? .2f : 1.4f, i < 2 ? 9 : .75f));
        }
    }
    /// <summary>What all hits together did to it, see Strains. Condition is at 0 long before one hit is hard enough.</summary>
    public float Strain { get; private set; }
    public bool WheelOff(int wheel) => Wreck && Wheels[wheel] >= Holds;
    /// <summary>How the body lies where wheels are off, added to Sag, and how far its middle is down, in m: as close to the road at those corners as it can be while it stands on the others.</summary>
    public (Vector2 Sag, float Down) Lies
    {
        get
        {
            var f = Body.Form;
            const float drop = .17f;                    // m from a sill to the road, without what it takes to clear it
            float down = 0, left = 0, front = 0;
            for (int k = 0; k < 4; k++)
                if (WheelOff(k)) (down, left, front) = (down + drop / 4, left + (k % 2 == 0 ? drop : -drop) / 4, front + (k < 2 ? drop : -drop) / 4);
            return (new(-left / f.WheelSide, front * 2 / (f.FrontAxle - f.RearAxle)), down);
        }
    }
    /// <summary>How much of Lies.Down counts for a body whose up points so far up, from 1: one that lies on its side or roof has no road below its sills to go down to, and its wheels would stay behind.</summary>
    public static float Lowers(float up) => Math.Clamp((up - .5f) / .3f, 0, 1);
    /// <summary>How the body hangs on its bent springs, in radians. x: left side up, y: nose down.</summary>
    public Vector2 Sag { get; private set; }
    /// <summary>What is left of the hood, from the foot of the windshield, bent or as it was, to the front, as x of the car. A car without one has less than nothing.</summary>
    public (float Back, float Front) Hood
    {
        get
        {
            var (f, back, front) = (Body.Form, float.MinValue, float.MinValue);
            for (int t = 0; t < Body.Triangles; t++)
            {
                if (Gone(t)) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = Body.Corners[t * 3 + k];
                    if (Body.StuffOf[t] is Stuff.Glass or Stuff.Glint && Body.Rest[i].Z > f.Belt - .1f) back = Math.Max(back, Math.Max(Now[i].X, Body.Rest[i].X));
                    else if (Body.PartOf[i] is Part.Body or Part.Hood && MathF.Abs(Body.Rest[i].Y) < f.HoodSide && Body.Rest[i].Z > f.Belt - .25f) front = Math.Max(front, Now[i].X);
                }
            }
            return (back, front);
        }
    }
    /// <summary>
    /// Where one without a hood smokes: the outermost bodywork low at the left front corner, for side 1, or the right one, -1, bent as it is. Two planes keep the smoke off the cab,
    /// which is behind both. Cab: a point of the upright one at its corner. Foot, Under: that one leans out from the smoking place to the cab, because the nose can be pushed in below it.
    /// </summary>
    public (Vector3 At, Vector3 Out, Vector3 Cab, Vector3 Foot, Vector3 Under) FrontCorner(int side)
    {
        const float below = .25f, inside = .15f;        // m, under the lowest pane, and from the skin into the bodywork, so that the smoke touches it
        var way = Vector3.Normalize(new(1, side, 0));
        var drawn = Enumerable.Range(0, Body.Triangles).Where(t => !Gone(t)).ToArray();
        float sill = drawn.Where(t => Body.StuffOf[t] == Stuff.Glass).SelectMany(Of).Min(i => Now[i].Z);
        var skin = drawn.SelectMany(Of).Where(i => Body.PartOf[i] == Part.Body).Select(i => Now[i]).ToArray();
        var at = skin.Where(p => p.Z < sill - below).MaxBy(p => Vector3.Dot(p, way));
        var cab = skin.Where(p => p.Z >= sill).ToArray();
        var foot = at - way * inside;
        float leans = Math.Max(cab.Max(p => Vector3.Dot(p - foot, way) / (p.Z - foot.Z)), 0);
        return (at, way, cab.MaxBy(p => Vector3.Dot(p, way)), foot, Vector3.Normalize(way - Vector3.UnitZ * leans));

        IEnumerable<int> Of(int triangle) => Enumerable.Range(triangle * 3, 3).Select(c => Body.Corners[c]);
    }
    /// <summary>The hood stands open.</summary>
    public bool Open => Loose[(int)Part.Hood] > .45f;
    /// <summary>100 to 0.</summary>
    public float Condition { get; private set; } = 100;

    public CarDamage(CarBody body, IEnumerable<Event>? events = null, float sheds = 1)
    {
        (Body, Sheds) = (body, sheds);
        (_shift, _touched) = (new Vector3[body.Rest.Length], new bool[body.Rest.Length]);
        (Now, Faces, Normals) = ((Vector3[])body.Rest.Clone(), (Vector3[])body.FaceNormals.Clone(), (Vector3[])body.Normals.Clone());
        foreach (var e in events ?? [])
            if (e.Repair > 0) Repair(e.Repair, false); else if (e.Unload) Unload(); else Take(e.Hit, false);
        Pose();
    }

    public bool Touched(int corner) => _touched[corner];

    /// <summary>Takes away a share of all damage, 1 for all of it.</summary>
    public void Repair(float share) => Repair(share, true);

    void Repair(float share, bool pose)
    {
        _events.Add(new(default, share));
        float left = Math.Clamp(1 - share, 0, 1);
        for (int i = 0; i < _shift.Length; i++) _shift[i] *= left;
        for (int i = 0; i < Loose.Length; i++) Loose[i] *= left;
        foreach (int k in Lamps.Keys) Lamps[k] *= left;
        _marks.RemoveAll(m => m.Rank >= left);
        for (int i = 0; i < _marks.Count; i++) _marks[i] = _marks[i] with { Rank = _marks[i].Rank / left };
        _shattered.RemoveWhere(k => Lamps[k] < 1);
        Cracked.RemoveWhere(k => !_marks.Any(m => m.Tone == Tone.Crack && Body.Piece[m.Triangle] == k));
        Sag *= left;
        for (int i = 0; i < Wheels.Length; i++) Wheels[i] *= left;
        for (int i = 0; i < _streaks.Length; i++) _streaks[i] *= left;
        for (int i = 0; i < 2; i++) Skirts[i] *= left;
        for (int i = 0; i < Trims.Length; i++) Trims[i] *= left;
        Condition = 100 - (100 - Condition) * left;
        Strain *= left;
        if (left < .01f)
        {
            _events.Clear();
            Array.Clear(_touched);
            (Condition, Strain) = (100, 0);
        }
        if (pose) Pose();
    }

    /// <summary>A truck loses all its boxes, and nothing else happens to it.</summary>
    public void Unload()
    {
        _events.Add(new(default, 0, true));
        for (var box = Part.Box; box <= Part.Box4; box++) Loose[(int)box] = 1;
    }

    /// <summary>How much a hit does to a car. That of several is added up.</summary>
    public static float Strains(in Hit hit) => MathF.Pow(Math.Max(hit.Speed - hit.Harmless, 0), 1.5f);
    /// <summary>Is this enough for a wreck?</summary>
    public static bool Breaks(float strain, float givesUp) => givesUp > 0 && strain >= Strains(new(default, default, givesUp));

    /// <summary>False: too soft to leave anything.</summary>
    public bool Take(in Hit hit) => Take(hit, true);

    bool Take(in Hit hit, bool pose)
    {
        float over = hit.Speed - hit.Harmless;
        if (over <= 0) return false;
        int seed = _events.Count * 7919 + 17;
        _events.Add(new(hit, 0));
        Condition = Math.Max(0, Condition - .5f * Strains(hit));
        Strain += Strains(hit);
        var dent = new Dent(this, hit, over, seed);
        bool worn = dent.Worn() > .75f;
        dent.Push();
        dent.Stiff();
        dent.Loosen();
        Shape();
        dent.Scratch(worn);
        if (pose) Pose();
        return true;
    }

    static float Random(int seed, int n)
    {
        uint x = (uint)(seed * 374761393 + n * 668265263);
        x = (x ^ x >> 13) * 1274126177;
        return ((x ^ x >> 16) & 0xffffff) / (float)0x1000000;
    }

    /// <summary>From -1 to 1, changes over about cell meters.</summary>
    static float Noise(Vector3 p, float cell, int seed)
    {
        p /= cell;
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        var f = p - new Vector3(x, y, z);
        float At(int i, int k, int m) => Random(seed, (x + i) * 73856 + (y + k) * 19349 + (z + m) * 8349);
        float Lerp(float a, float b, float t) => a + (b - a) * t;
        float Row(int k, int m) => Lerp(At(0, k, m), At(1, k, m), f.X);
        return Lerp(Lerp(Row(0, 0), Row(1, 0), f.Y), Lerp(Row(0, 1), Row(1, 1), f.Y), f.Z) * 2 - 1;
    }

    static float Smooth(float x, float from, float to) { x = Math.Clamp((x - from) / (to - from), 0, 1); return x * x * (3 - 2 * x); }

    /// <summary>What one hit does.</summary>
    sealed class Dent
    {
        readonly CarDamage _car;
        readonly CarBody _body;
        readonly Hit _hit;
        readonly Vector3 _way, _across, _up;
        readonly float _depth, _half, _skirt, _long, _front, _corner;
        readonly int _seed;
        bool Fell => _hit.Slides != null;

        public Dent(CarDamage car, in Hit hit, float over, int seed)
        {
            (_car, _body, _hit, _seed) = (car, car.Body, hit, seed);
            _way = Vector3.Normalize(hit.Way);
            // on the ground the way that it slid, for the scratches
            var slid = hit.Slides ?? default;
            slid -= _way * Vector3.Dot(slid, _way);
            _across = Vector3.Normalize(slid.Length() > .5f ? slid : Vector3.Cross(MathF.Abs(_way.Z) > .7f ? Vector3.UnitX : Vector3.UnitZ, _way));
            _up = Vector3.Cross(_way, _across);
            bool narrow = hit.Wide < .6f;
            _depth = Deep(over) * (narrow ? 1.35f : Fell ? 1.6f : 1);
            _half = hit.Wide / 2;
            _skirt = narrow ? .16f + 1.1f * _depth : .12f + .8f * _depth;
            _long = .12f + 2.6f * _depth;
            // a post close to a corner pushes the whole corner. Which side of it that is
            var end = Vector3.Dot(new Vector3(MathF.Sign(hit.At.X) * _body.Form.Length / 2, MathF.Sign(hit.At.Y) * _body.Form.Width / 2, 0) - hit.At with { Z = 0 }, _across);
            _corner = narrow && MathF.Abs(end) < .35f ? MathF.Sign(end) : 0;
            // where it touches first
            _front = float.MaxValue;
            for (int i = 0; i < _body.Rest.Length; i++)
                if (!Mirror(i) && Beside(car.Body.Rest[i] + car._shift[i]) > .99f)
                    _front = Math.Min(_front, Vector3.Dot(car.Body.Rest[i] + car._shift[i] - hit.At, _way));
            if (_front == float.MaxValue) _front = 0;
        }

        bool Mirror(int corner) => _body.PartOf[corner] is Part.LeftMirror or Part.RightMirror;

        /// <summary>1 in the way of what was hit, and less beside and above it.</summary>
        float Beside(Vector3 p)
        {
            float t = Vector3.Dot(p - _hit.At, _across), z = p.Z - _hit.High;
            bool outside = t * _corner > 0;                                  // the end of a panel goes along as a whole
            t = MathF.Abs(t) - _half;
            float a = t <= 0 ? 1 : Math.Max(0, 1 - t / (outside ? _skirt * 4 : _skirt)), b = z <= 0 ? 1 : Math.Max(0, 1 - z / (_skirt + .1f));
            return a * MathF.Sqrt(a) * b;
        }

        /// <summary>How far a place gives way at most, in m.</summary>
        float Limit(Vector3 p)
        {
            var f = _body.Form;
            float end = p.X > 0 ? .46f * Smooth(p.X, f.FrontAxle - .3f, f.Length / 2 - .1f) : .40f * Smooth(-p.X, -f.RearAxle - .5f, f.Length / 2 - .1f);
            float low = Math.Max(end, .20f);
            return low + ((Fell && _way.Z < -.5f ? .24f : .15f) - low) * Smooth(p.Z, f.Belt - .06f, f.Belt + .25f);
        }

        /// <summary>From 0 at a wheel arch to 1 away from it: the arch is stiff and doesn't wrinkle.</summary>
        float Arch(Vector3 p)
        {
            var f = _body.Form;
            float near = Math.Min(Vector2.Distance(new(p.X, p.Z), new(f.FrontAxle, f.WheelRadius)), Vector2.Distance(new(p.X, p.Z), new(f.RearAxle, f.WheelRadius)));
            return Smooth(near, f.WheelRadius + .08f, f.WheelRadius + .30f);
        }

        public void Push()
        {
            var form = _body.Form;
            for (int i = 0; i < _body.Rest.Length; i++)
            {
                var rest = _body.Rest[i];
                var p = rest + _car._shift[i];
                float beside = Beside(p), s = Vector3.Dot(p - _hit.At, _way) - _front;
                if (beside <= 0 || s >= _long) continue;
                float back = Math.Max(s, 0) / _long;
                float limit = Limit(rest), firm = Math.Min(limit / .4f, 1);
                if (_half > 1 && MathF.Abs(_way.X) > .9f) beside *= 1 - .30f * MathF.Abs(rest.Y) / (form.Width / 2);           // the middle gives most
                if (_way.Z < -.7f) beside *= 1 - .65f * MathF.Pow(MathF.Abs(rest.Y) / (form.Width / 2), 2);                     // and of the roof even more, between its pillars
                float push = _depth * beside * (1 - back) * (1 - back) * (.45f + .55f * firm);
                // the same place gives less every time
                float had = Math.Max(0, Vector3.Dot(_car._shift[i], _way));
                push = Math.Min(push, Math.Max(limit - had, 0) * .6f);
                var move = _way * push;
                // the panels beside fold outward: the hood up, the sides out
                var n = _body.Out[i];
                float along = Vector3.Dot(n, _way), side = 1 - along * along;
                float fold = back < .38f ? back / .38f : (1 - back) / .62f;
                float worn = 1 - Math.Min(had / limit, 1), arch = Arch(rest);
                if (n.Z > -.3f) move += n * (side * fold * beside * _depth * (n.Z > .5f ? .55f : .22f * arch) * firm * (.3f + .7f * worn));
                move += n * (Noise(rest, _half > .3f ? .5f : .3f, _seed) * .28f * push * arch * (.2f + .8f * worn));
                var shift = _car._shift[i] + move;
                float far = shift.Length();
                if (far > limit) shift *= limit / far;
                // folded metal doesn't pile up
                shift.Z = Math.Min(shift.Z, _body.PartOf[i] == Part.Hood ? .13f : .03f);
                _car._shift[i] = Clear(rest, rest + shift) - rest;
                _car._touched[i] = true;
            }
        }

        /// <summary>Mirrors, the tailpipe and boxes don't bend, they are pushed as a whole.</summary>
        public void Stiff()
        {
            foreach (var part in Enum.GetValues<Part>())
            {
                if (part is < Part.LeftMirror or Part.Load || !_body.Has(part)) continue;
                var sum = Vector3.Zero;
                int count = 0;
                for (int i = 0; i < _body.Rest.Length; i++) if (_body.PartOf[i] == part) { sum += _car._shift[i]; count++; }
                for (int i = 0; i < _body.Rest.Length; i++) if (_body.PartOf[i] == part) _car._shift[i] = sum / count * .6f;
            }
        }

        /// <summary>The wheels keep turning: nothing gets into them that wasn't there.</summary>
        Vector3 Clear(Vector3 rest, Vector3 p)
        {
            var f = _body.Form;
            float round = f.WheelRadius + .02f;
            if (MathF.Abs(MathF.Abs(p.Y) - f.WheelSide) > f.TireWidth / 2 + .03f) return p;
            foreach (float x in stackalloc[] { f.FrontAxle, f.RearAxle })
            {
                Vector2 from = new(rest.X - x, rest.Z - f.WheelRadius), to = new(p.X - x, p.Z - f.WheelRadius);
                if (to.Length() >= round || from.Length() < round) continue;
                to = to.LengthSquared() < 1e-6f ? Vector2.UnitY : Vector2.Normalize(to);
                return new(x + to.X * round, p.Y, f.WheelRadius + to.Y * round);
            }
            return p;
        }

        /// <summary>How much of the hit gets to a corner, 0 to 1.</summary>
        float Near(int i) { var p = _body.Rest[i] + _car._shift[i]; return Beside(p) * Math.Clamp(1 - S(p) / _long, 0, 1); }

        public void Loosen()
        {
            Span<float> most = stackalloc float[_car.Loose.Length];
            Span<float> side = stackalloc float[_car.Loose.Length], hit = stackalloc float[2];
            for (int i = 0; i < _body.Rest.Length; i++)
            {
                int part = (int)_body.PartOf[i];
                float near = Near(i);
                if (near > most[part]) (most[part], side[part]) = (near, _body.Rest[i].Y);
            }
            for (int k = 1; k < most.Length; k++)
            {
                float give = (Part)k >= Part.Box ? 0 : (Part)k is Part.LeftMirror or Part.RightMirror ? 14 : (Part)k == Part.Hood ? 2.6f : 3;
                _car.Loose[k] += most[k] * _depth * give;
                // a hit on one side tears it off there; in the middle, one side goes first by chance
                _car._side[k] += (_half > 1 && MathF.Abs(_way.Y) < .2f ? Random(_seed, k) - .5f : side[k]) * most[k] * _depth;
            }
            for (int t = 0; t < _body.Triangles; t++)
                if (_body.Skirt[t] is >= 0 and var k) hit[k] = Math.Max(hit[k], Near(_body.Corners[t * 3]));
            for (int k = 0; k < 2; k++) _car.Skirts[k] += hit[k] * _depth * 1.9f;
            Span<float> trims = stackalloc float[_car.Trims.Length];
            for (int t = 0; t < _body.Triangles; t++)
                if (_body.TrimOf[t] is >= 0 and var trim && !_car.Fallen(_body.PartOf[_body.Corners[t * 3]])) trims[(int)trim] = Math.Max(trims[(int)trim], Near(_body.Corners[t * 3]));
            for (int k = 0; k < trims.Length; k++)
            {
                // some are held better than others
                float give = (Trim)k switch { Trim.RearPlate or Trim.FrontPlate => 7, Trim.Wing => 3, Trim.Grille => 5, Trim.LeftStrip or Trim.RightStrip => 5, _ => 4.4f };
                _car.Trims[k] += trims[k] * _depth * give * (.7f + .6f * Random(_seed, k + 500)) * _car.Sheds;
            }
            // the jolt goes through the whole car, so that a hit in front shows behind too
            float jolt = Math.Max(0, _hit.Speed - 6);
            float leftward = MathF.Abs(_hit.At.Y) < _body.Form.Width * .2f || _half > 1 && MathF.Abs(_way.Y) < .2f ? Random(_seed, 77) - .5f : _hit.At.Y;
            // of a mirror only when the hit is close to it, or very hard
            var mirror = leftward > 0 ? Part.LeftMirror : Part.RightMirror;
            float far = 9;
            for (int i = 0; i < _body.Rest.Length; i++) if (_body.PartOf[i] == mirror) far = Math.Min(far, Vector2.Distance(new(_body.Rest[i].X, _body.Rest[i].Y), new(_hit.At.X, _hit.At.Y)));
            Shake(mirror, Math.Clamp((_hit.Speed - 3) * .2f, 0, .9f) * (1 - Smooth(far, .5f, 1.6f)) + Math.Clamp((_hit.Speed - 14) * .2f, 0, .9f));
            Shake(Part.Pipe, jolt * .17f);
            Shake(Part.RearBumper, jolt * .05f);
            // boxes only stand there: the jolt is all that they feel, and each one stands more or less firmly
            for (var box = Part.Box; box <= Part.Box4; box++) Shake(box, Math.Max(0, _hit.Speed - _hit.Harmless - 1) * (.13f + .27f * Random(_seed, (int)box + 900)));
            void Shake(Part part, float by) { if (_body.Has(part)) _car.Loose[(int)part] += by; }
            if (_car._side[(int)Part.RearBumper] == 0) _car._side[(int)Part.RearBumper] = _hit.At.Y * .01f;
            var f = _body.Form;
            for (int k = 0; k < 4; k++)
            {
                float x = k < 2 ? f.FrontAxle : f.RearAxle, y = k % 2 == 0 ? f.WheelSide : -f.WheelSide;
                Vector3 wheel = new(x, y + MathF.Sign(y) * .1f, f.WheelRadius);
                float near = Beside(wheel) * Math.Max(0, 1 - (Vector3.Dot(wheel - _hit.At, _way) - _front) / (_long + .25f)) * _depth;
                _car.Wheels[k] += near * 9;
                _car.Sag += new Vector2(-MathF.Sign(y), MathF.Sign(x)) * near * new Vector2(.35f, .30f);
            }
            _car.Sag = Vector2.Clamp(_car.Sag, new(-.055f, -.05f), new(.055f, .05f));
            foreach (var (piece, g) in _body.Lamps)
            {
                float moved = 0;
                foreach (int t in g) moved = Math.Max(moved, Beside(_car._shift[_body.Corners[t * 3]] + _body.Rest[_body.Corners[t * 3]]) * Math.Max(0, 1 - (Vector3.Dot(_body.Rest[_body.Corners[t * 3]] + _car._shift[_body.Corners[t * 3]] - _hit.At, _way) - _front) / _long));
                if (moved > 0) _car.Lamps[piece] = _car.Lamps.GetValueOrDefault(piece) + moved * _depth * 7;
            }
        }

        public void Scratch(bool worn)
        {
            // on what faces the thing that was hit, and close to where it ended
            List<int> near = [], over = [];                              // over: what the thing slid along on its way in, the hood or the side beside it
            if (worn) { Lamps(); Glass(); return; }                      // there is no paint left to scratch
            float deepest = float.MaxValue, left = 9, right = -9, low = 9, high = -9;
            for (int i = 0; i < _body.Rest.Length; i++)
                if (_car._touched[i] && !Mirror(i) && Beside(_car.Now[i]) > .8f) deepest = Math.Min(deepest, S(_car.Now[i]));
            for (int t = 0; t < _body.Triangles; t++)
            {
                if (_body.StuffOf[t] is Stuff.Glint or Stuff.Dark or Stuff.Glass) continue;
                var p = _car.Now[_body.Corners[t * 3]];
                if (Vector3.Dot(_car.Faces[t], _way) > -.35f)
                {
                    if (Vector3.Dot(_body.FaceNormals[t], _way) is > -.5f and < .3f && Beside(p) > .3f && S(p) < _long && _body.FaceNormals[t].Z > .4f && p.Z < _body.Form.Belt + .15f) over.Add(t);
                    continue;
                }
                if (Beside(p) <= .15f || S(p) > deepest + .10f + _depth * .5f) continue;
                near.Add(t);
                var at = Flat(p);
                (left, right, low, high) = (Math.Min(left, at.X), Math.Max(right, at.X), Math.Min(low, at.Y), Math.Max(high, at.Y));
            }
            if (near.Count == 0) return;
            bool post = _hit.Wide < .6f;
            // a few bundles of streaks that run side by side, bare metal in the middle of primer
            int bundles = post ? 2 : Fell ? 5 : 3, n = 100;
            float size = Math.Clamp(_depth / .2f, .5f, 1.3f) * (1 + Math.Min((_hit.Slides ?? default).Length() / 8, 1));       // longer the farther it slid
            ref float streaks = ref _car._streaks[_way.Z < -.7f ? 4 : MathF.Abs(_way.X) > MathF.Abs(_way.Y) ? _way.X < 0 ? 0 : 1 : _way.Y < 0 ? 2 : 3];
            bundles = Math.Min(bundles, (int)MathF.Ceiling((Fell ? 10 : 6) - streaks));
            streaks += bundles;
            for (int k = 0; k < bundles; k++)
            {
                float R() => Random(_seed, n++);
                Vector2 at, along;
                bool into = post && k == 0 && over.Count > 0;               // the way of the hit, seen on the hood. What faces the hit has only the scrapes across it
                if (into) (at, along) = (new(_depth * .5f + .12f, (R() - .5f) * _hit.Wide * .8f), new(1, (R() - .5f) * .2f));
                else if (post) (at, along) = (new((R() - .5f) * _hit.Wide * .6f, low + (high - low) * (k + .2f + .5f * R()) / bundles), new(1, (R() - .5f) * .3f));
                else (at, along) = (new(left + (right - left) * (k + .15f + .7f * R()) / bundles, low + (high - low) * (.2f + .6f * R())), new(1, (R() - .5f) * .3f));
                along = Vector2.Normalize(along);
                Vector2 wide = new(-along.Y, along.X);
                float l = (.17f + .12f * R()) * size * (post && !into ? .6f : 1), w = .035f + .02f * R(), rank = .15f + .8f * R();
                int lines = 4 + (int)(R() * 2.5f);
                for (int i = 0; i < lines; i++)
                {
                    float long1 = l * (.5f + .7f * R()), thin = .003f + .005f * R();
                    var from = at + wide * w * 1.8f * ((i + .5f) / lines - .5f + (R() - .5f) * .1f) + along * l * (R() - .5f) * .7f;
                    var (head, tail) = (from + along * long1, from - along * long1);
                    float broad = w / lines * 1.6f;
                    Stamp(into ? over : near, into, [tail - along * .03f, tail + along * long1 * .3f - wide * broad, head - along * long1 * .4f - wide * broad, head + along * .05f, head - along * long1 * .3f + wide * broad, tail + along * long1 * .4f + wide * broad], Tone.Primer, .008f, Math.Min(rank + .1f, .99f));
                    Stamp(into ? over : near, into, [tail, tail + along * long1 * .4f - wide * thin, head - along * long1 * .3f - wide * thin, head, head - along * long1 * .5f + wide * thin, tail + along * long1 * .3f + wide * thin], Tone.Bare, .016f, rank * (.7f + .3f * R()));
                }
            }
            Lamps();
            Glass();
        }

        /// <summary>How much of what it can give the place of the hit has given, 0 to 1.</summary>
        public float Worn()
        {
            float most = 0;
            for (int i = 0; i < _body.Rest.Length; i++)
                if (Beside(_car.Now[i]) > .9f) most = Math.Max(most, Vector3.Dot(_car._shift[i], _way) / Limit(_body.Rest[i]));
            return most;
        }

        /// <summary>Of a lamp that broke, some shards stay in its frame.</summary>
        void Lamps()
        {
            foreach (var (piece, g) in _body.Lamps)
            {
                if (_car.Lamps.GetValueOrDefault(piece) < 1 || !_car._shattered.Add(piece)) continue;
                // all lamps look ahead or back. Without the sides by which this one stands out
                var front = g.Where(t => MathF.Abs(_body.FaceNormals[t].X) > .5f).ToArray();
                var (side, up) = Plane(front[0]);
                Vector2 lo = new(9), hi = new(-9);
                foreach (int t in front)
                    for (int k = 0; k < 3; k++)
                    {
                        var p = _body.Rest[_body.Corners[t * 3 + k]];
                        Vector2 at = new(Vector3.Dot(p, side), Vector3.Dot(p, up));
                        (lo, hi) = (Vector2.Min(lo, at), Vector2.Max(hi, at));
                    }
                Vector2 Spot(float x, float y) => lo + (hi - lo) * new Vector2(x, y);
                float r = Random(_seed, piece + 500) * .25f;
                Vector2[][] shards = [[Spot(0, 0), Spot(.45f + r, 0), Spot(.12f, .55f)], [Spot(1, 0), Spot(1, .5f + r), Spot(.72f, .12f)], [Spot(0, 1), Spot(.1f, .72f), Spot(.5f - r, 1)], [Spot(1, 1), Spot(.62f + r, 1), Spot(.9f, .7f)]];
                foreach (var shard in shards) foreach (int t in front) OnPlane(t, side, up, shard, Tone.Own, _body.Lift[t] + .004f, .99f);
            }
        }

        (Vector3 Side, Vector3 Up) Plane(int triangle)
        {
            var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, _body.FaceNormals[triangle]));
            return (side, Vector3.Cross(_body.FaceNormals[triangle], side));
        }

        void OnPlane(int t, Vector3 side, Vector3 up, Vector2[] shape, Tone tone, float lift, float rank)
        {
            Vector2 P(int i) { var p = _body.Rest[_body.Corners[t * 3 + i]]; return new(Vector3.Dot(p, side), Vector3.Dot(p, up)); }
            Cover(t, P(0), P(1), P(2), shape, tone, lift, rank);
        }

        void Glass()
        {
            // cracks run from the pane's place closest to the hit
            foreach (var (piece, pane) in _body.Panes)
            {
                float most = 0;
                int from = -1;
                foreach (int t in pane)
                    for (int k = 0; k < 3; k++)
                    {
                        int i = _body.Corners[t * 3 + k];
                        float s = S(_car.Now[i]), near = Beside(_car.Now[i]) * Math.Max(0, 1 - s / (_long * 1.6f)) * _depth;
                        if (near > most) (most, from) = (near, i);
                    }
                if (most < .035f) continue;
                // one star for each pane, and its reflections are gone
                if (!_car.Cracked.Add(piece)) continue;
                var (side, up) = Plane(pane[0]);
                var at = _body.Rest[from];
                var middle = pane.Aggregate(Vector3.Zero, (s, t) => s + _body.Rest[_body.Corners[t * 3]]) / pane.Length;
                at = Vector3.Lerp(at, middle, .25f);
                var c = new Vector2(Vector3.Dot(at, side), Vector3.Dot(at, up));
                var all = pane.ToList();
                int rays = 6;
                for (int k = 0; k < rays; k++)
                {
                    float turn = (k + Random(_seed, k + 300) * .7f) / rays * MathF.Tau, far = k % 2 == 0 ? .35f + .4f * Random(_seed, k + 320) : .12f + .1f * Random(_seed, k + 320);
                    Vector2 way = new(MathF.Cos(turn), MathF.Sin(turn)), next = new(MathF.Cos(turn + .45f), MathF.Sin(turn + .45f));
                    Vector2 mid = c + way * far * .5f, end = mid + next * far * .5f;
                    Stroke(all, side, up, c, mid, .008f, .006f, k);
                    Stroke(all, side, up, mid, end, .006f, .001f, k);
                }
            }
        }

        void Stroke(List<int> on, Vector3 side, Vector3 up, Vector2 a, Vector2 b, float w0, float w1, int k)
        {
            var along = Vector2.Normalize(b - a);
            Vector2 wide = new(-along.Y, along.X);
            Vector2[] shape = [a - wide * w0, b - wide * w1, b + wide * w1, a + wide * w0];
            foreach (int t in on)
            {
                OnPlane(t, side, up, shape, Tone.Crack, .028f, .2f + .7f * Random(_seed, k + 340));
            }
        }

        float S(Vector3 p) => Vector3.Dot(p - _hit.At, _way) - _front;
        Vector2 Flat(Vector3 p) => new(Vector3.Dot(p - _hit.At, _across), Vector3.Dot(p - _hit.At, _up));

        /// <summary>Presses a flat shape onto the triangles along the way of the hit, or, for what slid into them, down onto them.</summary>
        void Stamp(List<int> on, bool into, Vector2[] shape, Tone tone, float lift, float rank)
        {
            foreach (int t in on)
            {
                if (_body.StuffOf[t] is Stuff.Glass or Stuff.Lamp || IsBox(_car.PieceOf(t))) continue;
                Vector2 At(int k) { var p = _car.Now[_body.Corners[t * 3 + k]]; return into ? new(S(p), Vector3.Dot(p - _hit.At, _across)) : Flat(p); }
                Cover(t, At(0), At(1), At(2), shape, tone, _body.Lift[t] + lift, rank);
            }
        }

        /// <summary>The common area of a triangle and a shape without dents, both flat.</summary>
        void Cover(int t, Vector2 a, Vector2 b, Vector2 c, Vector2[] shape, Tone tone, float lift, float rank)
        {
            var (lo, hi) = (Vector2.Min(a, Vector2.Min(b, c)), Vector2.Max(a, Vector2.Max(b, c)));
            Vector2 min = shape[0], max = shape[0];
            foreach (var p in shape) (min, max) = (Vector2.Min(min, p), Vector2.Max(max, p));
            if (lo.X > max.X || lo.Y > max.Y || hi.X < min.X || hi.Y < min.Y) return;
            float all = Side(a, b, c);
            if (MathF.Abs(all) < 1e-8f) return;
            Span<Vector2> now = stackalloc Vector2[20], next = stackalloc Vector2[20];
            int count = 3;
            (now[0], now[1], now[2]) = all > 0 ? (a, b, c) : (a, c, b);
            float turn = 0;
            for (int k = 0; k < shape.Length; k++) turn += shape[k].X * shape[(k + 1) % shape.Length].Y - shape[k].Y * shape[(k + 1) % shape.Length].X;
            for (int k = 0; k < shape.Length && count > 0; k++)
            {
                Vector2 p = shape[k], q = shape[(k + 1) % shape.Length];
                if (turn < 0) (p, q) = (q, p);
                int n = 0;
                for (int i = 0; i < count; i++)
                {
                    Vector2 r = now[i], s = now[(i + 1) % count];
                    float x = Side(p, q, r), y = Side(p, q, s);
                    if (x >= 0) next[n++] = r;
                    if (x >= 0 != y >= 0) next[n++] = Vector2.Lerp(r, s, x / (x - y));
                }
                next[..n].CopyTo(now);
                count = n;
            }
            Vector2 Share(Vector2 p) => new(Side(a, p, c) / all, Side(a, b, p) / all);
            for (int i = 1; i + 1 < count; i++)
                _car._marks.Add(all > 0 ? new(t, Share(now[0]), Share(now[i]), Share(now[i + 1]), tone, lift, rank) : new(t, Share(now[0]), Share(now[i + 1]), Share(now[i]), tone, lift, rank));
        }

        static float Side(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
    }

    /// <summary>The corners, faces and their light, without the parts that hang.</summary>
    void Shape()
    {
        var b = Body;
        for (int i = 0; i < Now.Length; i++) Now[i] = b.Rest[i] + _shift[i];
        for (int t = 0; t < b.Triangles; t++)
        {
            Vector3 p = Now[b.Corners[t * 3]], across = Vector3.Cross(Now[b.Corners[t * 3 + 1]] - p, Now[b.Corners[t * 3 + 2]] - p);
            float size = across.Length();
            Faces[t] = size > 1e-9f ? across / size : b.FaceNormals[t];
        }
        for (int c = 0; c < Normals.Length; c++)
        {
            int i = b.Corners[c], t = c / 3;
            bool glass = b.StuffOf[t] is Stuff.Glass or Stuff.Glint;          // hardly bends, and its reflections would bend wildly
            bool moved = _touched[i] && !glass;
            for (int k = 0; !glass && !moved && k < 3; k++) moved = _touched[b.Corners[t * 3 + k]];
            Normals[c] = moved ? Light(i, t, c) : b.Normals[c];
        }
    }

    /// <summary>As bent as the faces around that go on smoothly.</summary>
    Vector3 Light(int corner, int triangle, int at)
    {
        var b = Body;
        var sum = Vector3.Zero;
        var own = Faces[triangle];
        for (int k = b.AroundFrom[corner]; k < b.AroundFrom[corner + 1]; k++)
        {
            int t = b.Around[k];
            if (Vector3.Dot(Faces[t], own) > Bend && Vector3.Dot(b.FaceNormals[t], b.FaceNormals[triangle]) > .5f)
                sum += (Faces[t] - b.FaceNormals[t]) * Area(t);
        }
        float all = 0;
        for (int k = b.AroundFrom[corner]; k < b.AroundFrom[corner + 1]; k++)
        {
            int t = b.Around[k];
            if (Vector3.Dot(Faces[t], own) > Bend && Vector3.Dot(b.FaceNormals[t], b.FaceNormals[triangle]) > .5f) all += Area(t);
        }
        return Vector3.Normalize(b.Normals[at] + sum / Math.Max(all, 1e-9f));

        float Area(int t) => Vector3.Cross(b.Rest[b.Corners[t * 3 + 1]] - b.Rest[b.Corners[t * 3]], b.Rest[b.Corners[t * 3 + 2]] - b.Rest[b.Corners[t * 3]]).Length();
    }

    /// <summary>Where the end of a pipe is now, and which way it points. whole: its middle on the undamaged car. wide: around that, without the next pipe.</summary>
    public (Vector3 At, Vector3 Way) End(Vector3 whole, float wide)
    {
        var b = Body;
        Vector3 at = default, way = default;
        float all = 0;
        for (int t = 0; t < b.Triangles; t++)
        {
            if (b.FaceNormals[t].X > -.9f || !Near(t * 3) || !Near(t * 3 + 1) || !Near(t * 3 + 2)) continue;
            Vector3 x = Now[b.Corners[t * 3]], y = Now[b.Corners[t * 3 + 1]], z = Now[b.Corners[t * 3 + 2]];
            var across = Vector3.Cross(y - x, z - x);
            at += (x + y + z) / 3 * across.Length();
            way += across;
            all += across.Length();
        }
        return (at / all, Vector3.Normalize(way));

        bool Near(int c) => b.Rest[b.Corners[c]] - whole is var d && MathF.Abs(d.X) < .01f && d.Length() < wide;
    }

    /// <summary>Lets the loose parts hang.</summary>
    void Pose()
    {
        Shape();
        var b = Body;
        var f = b.Form;
        for (int k = 1; k < Loose.Length; k++)
        {
            float open = Math.Clamp((Loose[k] - .45f) / .75f, 0, 1);
            if (open <= 0 || (Part)k >= Part.Box || Fallen((Part)k) && (Part)k != Part.Pipe) continue;
            float side = _side[k] >= 0 ? 1 : -1;
            var middle = Vector3.Zero;
            int count = 0;
            for (int i = 0; i < Now.Length; i++) if (b.PartOf[i] == (Part)k) { middle += Now[i]; count++; }
            if (count == 0) continue;
            middle /= count;
            var (hinge, turn) = (Part)k switch
            {
                Part.Hood => (new Vector3(f.HoodBack, 0, f.Belt), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.42f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.06f * side * open)),
                Part.FrontBumper or Part.RearBumper => (middle with { Y = -side * f.Width * .42f }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -side * .15f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, side * ((Part)k == Part.FrontBumper ? -.06f : .06f) * open)),
                Part.LeftMirror => (middle with { Y = f.Width / 2 }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -.75f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .3f * open)),
                Part.RightMirror => (middle with { Y = -f.Width / 2 }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, .75f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.3f * open)),
                _ => (middle + new Vector3(.25f, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.30f * open)),
            };
            // no farther than to the ground
            for (int tries = 0; tries < 6; tries++)
            {
                float lowest = 1;
                for (int i = 0; i < Now.Length; i++) if (b.PartOf[i] == (Part)k) lowest = Math.Min(lowest, (hinge + Vector3.Transform(Now[i] - hinge, turn)).Z);
                if (lowest > .05f) break;
                turn = Quaternion.Slerp(Quaternion.Identity, turn, .75f);
            }
            for (int i = 0; i < Now.Length; i++) if (b.PartOf[i] == (Part)k) Now[i] = hinge + Vector3.Transform(Now[i] - hinge, turn);
            for (int c = 0; c < b.Corners.Length; c++)
                if (b.PartOf[b.Corners[c]] == (Part)k)
                {
                    Normals[c] = Vector3.Transform(Normals[c], turn);
                    if (c % 3 == 0) Faces[c / 3] = Vector3.Transform(Faces[c / 3], turn);
                }
        }
    }
}
