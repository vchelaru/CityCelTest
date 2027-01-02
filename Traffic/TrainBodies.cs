using System.Numerics;
using CarPhysics;
using CityGen;

namespace Traffic;

/// <summary>
/// What the trains and the closed barriers near the car are for the physics: things that nothing moves. They are where the seconds of the drive put them, like what is drawn, so a
/// recorded drive hits them at the same places. A barrier that closes while the car is under it or behind it lets the car out first, so that
/// nobody is shut in or shoved onto the rails.
/// </summary>
public sealed class TrainBodies
{
    /// <summary>A car of the train. Its nose is at -X.</summary>
    public static readonly MovableKind Car = new("traincar", 1, Solid.Box(14, 2.7f, 3.55f)) { Fixed = true, Grip = .2f, Bounce = .1f };
    /// <summary>A barrier that is down, and the room below it: no car gets through there.</summary>
    public static readonly MovableKind Barrier = new("railboom", 1, Solid.Box(3.4f, .12f, 1.15f)) { Fixed = true, Grip = .2f, Bounce = .1f };
    /// <summary>The other cars that run over the land, by their model: as wide and high as that one. Wagons that differ only in what they carry are one kind.</summary>
    static readonly Dictionary<string, MovableKind> Long = TrainKind.All.SelectMany(k => k.Cars).Where(c => c.Half != Timetable.Apart / 2).DistinctBy(c => c.Model).GroupBy(c => Catalog.Kind(c.Model))
        .Select(g => (Cars: g.ToArray(), Kind: new MovableKind(g.Key, 1, Solid.Box((float)(2 * g.First().Half) - .5f, 2.7f, 3.55f)) { Fixed = true, Grip = .2f, Bounce = .1f }))
        .SelectMany(g => g.Cars.Select(c => (c.Model, g.Kind))).ToDictionary(p => p.Model, p => p.Kind);
    static MovableKind Of(TrainCar car) => Long.GetValueOrDefault(car.Model, Car);
    public static IEnumerable<MovableKind> Kinds => Long.Values.Distinct().Prepend(Barrier).Prepend(Car);
    const int Barriers = 8, Near = 6;                       // of the crossings around the car; and of each kind of car, where trains run over the land
    const double Reach = 150;                               // m from the car: what is farther away can't be hit in the next step
    const float Nowhere = -1000, Closed = .7f, Outside = .5f;   // Closed: how far down it stops a car. Outside: m before it that the middle of the car is then

    /// <summary>For the things of a land with railways.</summary>
    public static IEnumerable<Placed> Bodies => Enumerable.Repeat(Car.Name, Timetable.Cars).Concat(Enumerable.Repeat(Barrier.Name, Barriers)).Select(k => new Placed(k, default, Nowhere, 0));

    /// <summary>The same for these regions. With trains over the land there are more: two can pass each other beside the car, and they are longer.</summary>
    public static IEnumerable<Placed> For(IEnumerable<RegionPlan> plans)
    {
        var all = plans.ToList();
        if (!all.Exists(p => p.Rails.Count > 0 || p.Hubs.Exists(h => h.Railways.Count > 0))) return [];
        var cars = all.SelectMany(p => p.Rails).SelectMany(r => r.Trains).SelectMany(t => t.Cars).Select(c => Of(c).Name).Distinct().Order(StringComparer.Ordinal).ToList();
        return cars.Count == 0 ? Bodies : Bodies.Concat(cars.SelectMany(name => Enumerable.Repeat(name, name == Car.Name ? Near - Timetable.Cars : Near)).Select(name => new Placed(name, default, Nowhere, 0)));
    }

    /// <summary>A railway of a town that stands at X, Y, so high.</summary>
    public readonly record struct Rails(Railway Way, double X, double Y, float Rise);
    public static IEnumerable<Rails> Of(Region region) => region.Plan.Hubs.Zip(region.Hubs).SelectMany(h => h.Second.Railways.Select(w => new Rails(w, h.First.X, h.First.Y, (float)h.Second.Rise)));

    readonly record struct Post(IWarns Times, int Crossing, double X, double Y, float Height, float Heading, bool Left, double OutX, double OutY);
    readonly Movables _bodies;
    readonly int[] _barriers;
    /// <summary>The bodies of one kind of car. Cars: which car each of them is now, or null. Found: the closest ones, and how far they are.</summary>
    sealed record Pool(MovableKind Kind, int[] Bodies, Which?[] Cars, (double Far, Which Car)[] Found);
    /// <summary>A car of a train. Line: over the land. Else Rails: of a town.</summary>
    readonly record struct Which(int Line, int Rails, int Train, int Number);
    readonly Pool[] _pools;
    readonly bool[] _here;                                  // of the bodies
    readonly (double Far, int Post)[] _near = new (double, int)[Barriers];
    Rails[] _rails = [];                                    // where the town's own train runs
    RailLine[] _lines = [];
    Post[] _posts = [];
    bool[] _lets = [];                                      // of the posts: lets the car out

    public TrainBodies(Movables bodies)
    {
        _bodies = bodies;
        int[] All(MovableKind kind) => Enumerable.Range(0, bodies.Count).Where(i => bodies.Kind(i) == kind).ToArray();
        (_barriers, _here) = (All(Barrier), new bool[bodies.Count]);
        _pools = Kinds.Where(k => k != Barrier).Select(k => (Kind: k, Bodies: All(k))).Where(p => p.Bodies.Length > 0)
            .Select(p => new Pool(p.Kind, p.Bodies, new Which?[p.Bodies.Length], new (double, Which)[p.Bodies.Length])).ToArray();
    }

    /// <summary>The railways that there are around the car from now on.</summary>
    public void Use(params IEnumerable<Region> regions) => Use(regions.SelectMany(Of), regions.SelectMany(r => r.Rails).Where(r => r.Times != null));

    public void Use(IEnumerable<Rails> towns, IEnumerable<RailLine>? lines = null)
    {
        var rails = towns.ToArray();
        _lines = lines?.ToArray() ?? [];
        foreach (var p in _pools) Array.Clear(p.Cars);
        var let = _posts.Where((_, p) => _lets[p]).Select(p => (p.X, p.Y)).ToHashSet();
        _rails = rails.Where(r => r.Way.Through == null).ToArray();
        Post Stand(IWarns times, int crossing, Piece p, double x, double y, float height)
        {
            // the middle of the barrier: that of the signal reaches to the right of its driver, and the other one to the left
            bool left = Catalog.Kind(p.Name) == "railsignal";
            var (dx, dy) = Piece.Rotate(left ? .4 + 1.7 : -.02 - 1.7, -.28, p.Turn);
            // away from the rails: the driver sees both of them from there
            var (outX, outY) = Piece.Rotate(0, -1, p.Turn);
            return new(times, crossing, p.X + dx + x, p.Y + dy + y, height, p.Turn * MathF.PI / 180, left, outX, outY);
        }
        _posts = rails.SelectMany(r => r.Way.Posts.Select(p => Stand(r.Way.Warns, p.Crossing, p.Piece, r.X, r.Y, r.Rise)))
            .Concat(_lines.SelectMany(l => l.Crossings.SelectMany((c, i) => c.Posts.Select(p => Stand(l.Warns, i, p, 0, 0, (float)p.Base!))))).ToArray();
        _lets = Array.ConvertAll(_posts, p => let.Contains((p.X, p.Y)));
    }

    /// <summary>After every step of the car, which is at x, y.</summary>
    public void Move(double seconds, double x, double y)
    {
        if (_pools.Length == 0) return;
        // ---- of the cars of all trains the closest ones
        foreach (var p in _pools) Array.Fill(p.Found, (Reach, default));
        for (int r = 0; r < _rails.Length; r++)
            for (int i = 0; i < Timetable.Cars; i++)
                if (_rails[r].Way.Times.Car(i, seconds) is { } c) Find(Car, new(-1, r, 0, i), Math.Abs(c.X + _rails[r].X - x) + Math.Abs(c.Y + _rails[r].Y - y));
        for (int l = 0; l < _lines.Length; l++)
        {
            var times = _lines[l].Times!;
            for (int t = 0; t < times.Trains.Count; t++)
            {
                // most are far away
                var (kind, at) = (times.Trains[t].Kind, _lines[l].At(times.At(t, seconds).S, 0));
                if (Math.Abs(at.X - x) + Math.Abs(at.Y - y) > 1.5 * kind.Length + Reach) continue;
                for (int i = 0; i < kind.Cars.Length; i++) { var c = times.Car(t, i, seconds); Find(Of(kind.Cars[i]), new(l, -1, t, i), Math.Abs(c.X - x) + Math.Abs(c.Y - y)); }
            }
        }
        foreach (var p in _pools)
        {
            // a body stays the same car for as long as that one is near
            for (int i = 0; i < p.Cars.Length; i++)
                if (p.Cars[i] is { } car && !Has(p.Found, car)) p.Cars[i] = null;
            foreach (var (far, car) in p.Found)
            {
                if (far >= Reach || Array.IndexOf(p.Cars, car) >= 0) continue;
                int at = car.Number % p.Cars.Length;
                while (p.Cars[at] != null) at = (at + 1) % p.Cars.Length;
                p.Cars[at] = car;
            }
            for (int i = 0; i < p.Cars.Length; i++)
            {
                if (p.Cars[i] is not { } car) { Away(p.Bodies[i]); continue; }
                if (car.Line >= 0)
                {
                    var c = _lines[car.Line].Times!.Car(car.Train, car.Number, seconds);
                    Put(p.Bodies[i], c.X, c.Y, (float)(c.Z + Railway.Stands), Turn(c.WayX, c.WayY, c.WayZ), new((float)(c.WayX * c.Speed), (float)(c.WayY * c.Speed), (float)(c.WayZ * c.Speed)));
                }
                else if (_rails[car.Rails] is var on && on.Way.Times.Car(car.Number, seconds) is { } c)
                    Put(p.Bodies[i], c.X + on.X, c.Y + on.Y, on.Rise + (float)Railway.Stands, Turn(c.WayX, c.WayY, 0), new((float)(c.WayX * c.Speed), (float)(c.WayY * c.Speed), 0));
            }
        }
        // ---- the closest barriers that are down
        Array.Fill(_near, (double.MaxValue, -1));
        for (int p = 0; p < _posts.Length; p++)
        {
            ref readonly var post = ref _posts[p];
            bool closed = post.Times.At(post.Crossing, seconds) is var now && (post.Left ? now.Left : now.Down) >= Closed;
            _lets[p] = (x - post.X) * post.OutX + (y - post.Y) * post.OutY < Outside && (!closed || _lets[p]);
            double far = Math.Abs(post.X - x) + Math.Abs(post.Y - y);
            if (!closed || _lets[p] || far > 100 || far >= _near[^1].Far) continue;
            int at = Barriers - 1;
            for (; at > 0 && _near[at - 1].Far > far; at--) _near[at] = _near[at - 1];
            _near[at] = (far, p);
        }
        for (int i = 0; i < _barriers.Length; i++)
            if (_near[i].Post < 0) Away(_barriers[i]);
            else if (_posts[_near[i].Post] is var p) Put(_barriers[i], p.X, p.Y, p.Height, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, p.Heading), default);
    }

    void Find(MovableKind kind, Which car, double far)
    {
        foreach (var p in _pools)
        {
            if (p.Kind != kind || far >= p.Found[^1].Far) continue;
            int at = p.Found.Length - 1;
            for (; at > 0 && p.Found[at - 1].Far > far; at--) p.Found[at] = p.Found[at - 1];
            p.Found[at] = (far, car);
        }
    }

    static bool Has((double Far, Which Car)[] found, Which car)
    {
        foreach (var (far, c) in found) if (far < Reach && c == car) return true;
        return false;
    }

    /// <summary>How a car stands whose front looks that way: the nose of each model is at -X, and on a climb it points up.</summary>
    public static Quaternion Turn(double wayX, double wayY, double wayZ) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2((float)-wayY, (float)-wayX)) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Asin((float)Math.Clamp(wayZ, -1, 1)));

    void Put(int body, double x, double y, float height, Quaternion turn, Vector3 velocity)
    {
        var origin = CarPhysics.Car.Near(new((float)x, (float)y));
        _bodies.Drive(body, origin, new((float)(x - origin.X), (float)(y - origin.Y), height), turn, velocity);
        _here[body] = true;
    }

    void Away(int body)
    {
        if (!_here[body]) return;
        _bodies.Drive(body, default, new(0, 0, Nowhere), Quaternion.Identity, default);
        _here[body] = false;
    }
}
