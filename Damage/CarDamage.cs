using System.Numerics;

namespace Damage;

/// <summary>
/// One hit. At: the place on the body, Way: where the push goes, into the car, both seen from the car. Speed: how much of it the car loses or gains, in m/s.
/// Wide: of what was hit, a post .2, a car 1.4, a wall 9. High: its top above the ground.
/// </summary>
public readonly record struct Hit(Vector3 At, Vector3 Way, float Speed, float Wide = 9, float High = 9);

/// <summary>What the paint looks like at a mark. Own: the color of what lies there.</summary>
public enum Tone : byte { Own, Bare, Scraped, Crack, Broken }

/// <summary>A flat shape on a triangle, which goes with it when it bends. Corners: shares of the triangle's second and third corner. Rank: a repair takes the highest first.</summary>
public readonly record struct Mark(int Triangle, Vector2 A, Vector2 B, Vector2 C, Tone Tone, float Lift, float Rank);

/// <summary>
/// What has happened to one car, and its shape because of that. The state is only the list of hits and repairs: the same ones in the same order always give the same car.
/// </summary>
public sealed class CarDamage
{
    public const float Harmless = 10 / 3.6f;            // m/s. A softer hit leaves nothing
    const float PerSpeed = .0215f;                      // m of dent for each m/s above that
    const float Bend = .62f;                            // cosine of the angle from which on a bend is a crease

    /// <summary>Of a hit, or a repair with the share of the damage that it takes away.</summary>
    public readonly record struct Event(Hit Hit, float Repair);

    readonly List<Event> _events = [];
    readonly List<Mark> _marks = [];
    readonly Vector3[] _shift;                          // of each corner
    readonly bool[] _touched;                           // corners that a hit has moved
    float _strength = 1;                                // of marks, which a repair takes away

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
    /// <summary>100 to 0.</summary>
    public float Condition { get; private set; } = 100;

    public CarDamage(CarBody body, IEnumerable<Event>? events = null)
    {
        Body = body;
        (_shift, _touched) = (new Vector3[body.Rest.Length], new bool[body.Rest.Length]);
        (Now, Faces, Normals) = ((Vector3[])body.Rest.Clone(), (Vector3[])body.FaceNormals.Clone(), (Vector3[])body.Normals.Clone());
        foreach (var e in events ?? [])
            if (e.Repair > 0) Repair(e.Repair, false); else Take(e.Hit, false);
        Pose();
    }

    public bool Touched(int corner) => _touched[corner];
    public bool Shown(in Mark m) => m.Rank < _strength;

    /// <summary>Takes away a share of all damage, 1 for all of it.</summary>
    public void Repair(float share) => Repair(share, true);

    void Repair(float share, bool pose)
    {
        _events.Add(new(default, share));
        float left = Math.Clamp(1 - share, 0, 1);
        for (int i = 0; i < _shift.Length; i++) _shift[i] *= left;
        for (int i = 0; i < Loose.Length; i++) Loose[i] *= left;
        foreach (int k in Lamps.Keys) Lamps[k] *= left;
        Condition = 100 - (100 - Condition) * left;
        _marks.RemoveAll(m => m.Rank >= left);
        for (int i = 0; i < _marks.Count; i++) _marks[i] = _marks[i] with { Rank = _marks[i].Rank / Math.Max(left, .001f) };
        if (left < .01f)
        {
            _events.Clear();
            Array.Clear(_touched);
            Condition = 100;
        }
        if (pose) Pose();
    }

    /// <summary>False: too soft to leave anything.</summary>
    public bool Take(in Hit hit) => Take(hit, true);

    bool Take(in Hit hit, bool pose)
    {
        float over = hit.Speed - Harmless;
        if (over <= 0) return false;
        int seed = _events.Count * 7919 + 17;
        _events.Add(new(hit, 0));
        Condition = Math.Max(0, Condition - .5f * MathF.Pow(over, 1.5f));
        var dent = new Dent(this, hit, over, seed);
        dent.Push();
        dent.Stiff();
        dent.Loosen();
        Shape();
        dent.Scratch();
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
        readonly float _depth, _half, _skirt, _long, _front;
        readonly int _seed;

        public Dent(CarDamage car, in Hit hit, float over, int seed)
        {
            (_car, _body, _hit, _seed) = (car, car.Body, hit, seed);
            _way = Vector3.Normalize(hit.Way);
            _across = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, _way));
            _up = Vector3.Cross(_way, _across);
            bool narrow = hit.Wide < .6f;
            _depth = over * PerSpeed * (narrow ? 1.35f : 1);
            _half = hit.Wide / 2;
            _skirt = narrow ? .16f + 1.1f * _depth : .12f + .8f * _depth;
            _long = .12f + 2.6f * _depth;
            // where it touches first
            _front = float.MaxValue;
            for (int i = 0; i < _body.Rest.Length; i++)
                if (_body.PartOf[i] is not (Part.LeftMirror or Part.RightMirror) && Beside(car.Body.Rest[i] + car._shift[i]) > .99f)
                    _front = Math.Min(_front, Vector3.Dot(car.Body.Rest[i] + car._shift[i] - hit.At, _way));
            if (_front == float.MaxValue) _front = 0;
        }

        /// <summary>1 in the way of what was hit, and less beside and above it.</summary>
        float Beside(Vector3 p)
        {
            float t = MathF.Abs(Vector3.Dot(p - _hit.At, _across)) - _half, z = p.Z - _hit.High;
            float a = t <= 0 ? 1 : Math.Max(0, 1 - t / _skirt), b = z <= 0 ? 1 : Math.Max(0, 1 - z / (_skirt + .1f));
            return a * MathF.Sqrt(a) * b;
        }

        /// <summary>How far a place gives way at most, in m.</summary>
        float Limit(Vector3 p)
        {
            var f = _body.Form;
            float end = p.X > 0 ? .46f * Smooth(p.X, f.FrontAxle - .3f, f.Length / 2 - .1f) : .40f * Smooth(-p.X, -f.RearAxle - .5f, f.Length / 2 - .1f);
            float low = Math.Max(end, .20f);
            return low + (.15f - low) * Smooth(p.Z, f.Belt - .06f, f.Belt + .25f);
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
                float push = _depth * beside * (1 - back) * (1 - back) * (.45f + .55f * firm);
                // the same place gives less every time
                float had = Math.Max(0, Vector3.Dot(_car._shift[i], _way));
                push *= 1 - Math.Min(had / limit, 1) * .75f;
                var move = _way * push;
                // the panels beside fold outward: the hood up, the sides out
                var n = _body.Out[i];
                float along = Vector3.Dot(n, _way), side = 1 - along * along;
                float fold = back < .38f ? back / .38f : (1 - back) / .62f;
                move += n * (side * fold * beside * _depth * (n.Z > .5f ? .42f : .22f) * firm);
                move += n * (Noise(rest, .19f, _seed) * .30f * push);
                var shift = _car._shift[i] + move;
                float far = shift.Length();
                if (far > limit) shift *= limit / far;
                _car._shift[i] = Clear(rest, rest + shift) - rest;
                _car._touched[i] = true;
            }
        }

        /// <summary>Mirrors and the tailpipe don't bend, they are pushed as a whole.</summary>
        public void Stiff()
        {
            foreach (var part in new[] { Part.LeftMirror, Part.RightMirror, Part.Pipe })
            {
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

        public void Loosen()
        {
            Span<float> most = stackalloc float[_car.Loose.Length];
            Span<float> side = stackalloc float[_car.Loose.Length];
            for (int i = 0; i < _body.Rest.Length; i++)
            {
                int part = (int)_body.PartOf[i];
                float near = Beside(_body.Rest[i] + _car._shift[i]) * Math.Max(0, 1 - (Vector3.Dot(_body.Rest[i] + _car._shift[i] - _hit.At, _way) - _front) / _long);
                if (near > most[part]) (most[part], side[part]) = (near, _body.Rest[i].Y);
            }
            for (int k = 1; k < most.Length; k++)
            {
                float give = (Part)k is Part.LeftMirror or Part.RightMirror ? 6 : (Part)k == Part.Hood ? 2.6f : 3;
                _car.Loose[k] += most[k] * _depth * give;
                // a hit on one side tears it off there; in the middle, one side goes first by chance
                _car._side[k] += (_half > 1 && MathF.Abs(_way.Y) < .2f ? Random(_seed, k) - .5f : side[k]) * most[k] * _depth;
            }
            foreach (var g in Enumerable.Range(0, _body.Triangles).Where(t => _body.StuffOf[t] == Stuff.Lamp).GroupBy(t => _body.Piece[t]))
            {
                float moved = 0;
                foreach (int t in g) moved = Math.Max(moved, Beside(_car._shift[_body.Corners[t * 3]] + _body.Rest[_body.Corners[t * 3]]) * Math.Max(0, 1 - (Vector3.Dot(_body.Rest[_body.Corners[t * 3]] + _car._shift[_body.Corners[t * 3]] - _hit.At, _way) - _front) / _long));
                if (moved > 0) _car.Lamps[g.Key] = _car.Lamps.GetValueOrDefault(g.Key) + moved * _depth * 7;
            }
        }

        public void Scratch()
        {
            // on what faces the thing that was hit, and close to where it ended
            var near = new List<int>();
            float deepest = float.MaxValue, left = 9, right = -9, low = 9, high = -9;
            for (int i = 0; i < _body.Rest.Length; i++)
                if (_car._touched[i] && Beside(_car.Now[i]) > .8f) deepest = Math.Min(deepest, S(_car.Now[i]));
            for (int t = 0; t < _body.Triangles; t++)
            {
                if (_body.StuffOf[t] is Stuff.Glint or Stuff.Dark || Vector3.Dot(_car.Faces[t], _way) > -.35f) continue;
                var p = _car.Now[_body.Corners[t * 3]];
                if (Beside(p) <= .15f || S(p) > deepest + .10f + _depth * .5f) continue;
                near.Add(t);
                var at = Flat(p);
                (left, right, low, high) = (Math.Min(left, at.X), Math.Max(right, at.X), Math.Min(low, at.Y), Math.Max(high, at.Y));
            }
            if (near.Count == 0) return;
            bool post = _hit.Wide < .6f;
            int count = post ? 6 : 9;
            float size = Math.Clamp(_depth / .2f, .5f, 1.3f);
            for (int k = 0; k < count; k++)
            {
                float a = Random(_seed, k * 5 + 100), b = Random(_seed, k * 5 + 101), c = Random(_seed, k * 5 + 102), d = Random(_seed, k * 5 + 103);
                Vector2 at, along;
                if (post) (at, along) = (new((a - .5f) * (_hit.Wide + .06f), low + (high - low) * (.1f + .8f * b)), new((c - .5f) * .4f, 1));
                else (at, along) = (new(left + (right - left) * (.08f + .84f * a), low + (high - low) * (.15f + .7f * b)), new(1, (c - .5f) * .6f));
                along = Vector2.Normalize(along);
                Vector2 wide = new(-along.Y, along.X);
                float l = (.07f + .13f * d) * size, w = .012f + .016f * c;
                Vector2[] scrape = [at - along * l * 1.4f, at - along * l * .3f - wide * w * 1.9f, at + along * l * 1.1f - wide * w * 1.1f, at + along * l * 1.5f, at + along * l * .4f + wide * w * 2, at - along * l * .7f + wide * w * 1.4f];
                Vector2[] bare = [at - along * l, at - wide * w * .8f, at + along * l * 1.1f, at + along * l * .1f + wide * w];
                Stamp(near, scrape, Tone.Scraped, .008f, .3f + .7f * a);
                if (k % 3 != 2) Stamp(near, bare, Tone.Bare, .016f, .1f + .8f * a);
            }
            Glass();
        }

        void Glass()
        {
            // cracks run from the pane's place closest to the hit
            foreach (var pane in Enumerable.Range(0, _body.Triangles).Where(t => _body.StuffOf[t] == Stuff.Glass).GroupBy(t => _body.Piece[t]))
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
                var facing = _body.FaceNormals[pane.First()];
                Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, facing)), up = Vector3.Cross(facing, side), at = _body.Rest[from];
                var middle = pane.Aggregate(Vector3.Zero, (s, t) => s + _body.Rest[_body.Corners[t * 3]]) / pane.Count();
                at = Vector3.Lerp(at, middle, .25f);
                var c = new Vector2(Vector3.Dot(at, side), Vector3.Dot(at, up));
                var all = pane.ToList();
                int rays = 7;
                for (int k = 0; k < rays; k++)
                {
                    float turn = (k + Random(_seed, k + 300) * .7f) / rays * MathF.Tau, far = (.14f + .3f * Random(_seed, k + 320)) * Math.Clamp(most / .08f, .6f, 1.6f);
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
                Vector2 P(int i) { var p = _body.Rest[_body.Corners[t * 3 + i]]; return new(Vector3.Dot(p, side), Vector3.Dot(p, up)); }
                Cover(t, P(0), P(1), P(2), shape, Tone.Crack, .028f, .2f + .7f * Random(_seed, k + 340));
            }
        }

        float S(Vector3 p) => Vector3.Dot(p - _hit.At, _way) - _front;
        Vector2 Flat(Vector3 p) => new(Vector3.Dot(p - _hit.At, _across), Vector3.Dot(p - _hit.At, _up));

        /// <summary>Presses a flat shape onto the triangles along the way of the hit.</summary>
        void Stamp(List<int> on, Vector2[] shape, Tone tone, float lift, float rank)
        {
            foreach (int t in on)
                if (_body.StuffOf[t] is not (Stuff.Glass or Stuff.Lamp))
                    Cover(t, Flat(_car.Now[_body.Corners[t * 3]]), Flat(_car.Now[_body.Corners[t * 3 + 1]]), Flat(_car.Now[_body.Corners[t * 3 + 2]]), shape, tone, _body.Lift[t] + lift, rank);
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
            bool moved = _touched[i];
            for (int k = 0; !moved && k < 3; k++) moved = _touched[b.Corners[t * 3 + k]];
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

    /// <summary>Lets the loose parts hang.</summary>
    void Pose()
    {
        Shape();
        var b = Body;
        var f = b.Form;
        for (int k = 1; k < Loose.Length; k++)
        {
            float open = Math.Clamp((Loose[k] - .45f) / .75f, 0, 1);
            if (open <= 0) continue;
            float side = _side[k] >= 0 ? 1 : -1;
            var middle = Vector3.Zero;
            int count = 0;
            for (int i = 0; i < Now.Length; i++) if (b.PartOf[i] == (Part)k) { middle += Now[i]; count++; }
            if (count == 0) continue;
            middle /= count;
            var (hinge, turn) = (Part)k switch
            {
                Part.Hood => (new Vector3(f.HoodBack, 0, f.Belt), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.42f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, .05f * side * open)),
                Part.FrontBumper or Part.RearBumper => (middle with { Y = -side * f.Width * .42f }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -side * .15f * open) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, side * ((Part)k == Part.FrontBumper ? -.06f : .06f) * open)),
                Part.LeftMirror => (middle with { Y = f.Width / 2 }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -1.0f * open)),
                Part.RightMirror => (middle with { Y = -f.Width / 2 }, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.0f * open)),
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
