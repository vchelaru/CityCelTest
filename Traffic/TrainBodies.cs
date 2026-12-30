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
    const int Barriers = 8;                                 // of the crossings around the car
    const float Nowhere = -1000, Closed = .7f, Outside = .5f;   // Closed: how far down it stops a car. Outside: m before it that the middle of the car is then

    /// <summary>For the things of a land with railways.</summary>
    public static IEnumerable<Placed> Bodies => Enumerable.Repeat(Car.Name, Timetable.Cars).Concat(Enumerable.Repeat(Barrier.Name, Barriers)).Select(k => new Placed(k, default, Nowhere, 0));

    /// <summary>A railway of a town that stands at X, Y, so high.</summary>
    public readonly record struct Rails(Railway Way, double X, double Y, float Rise);
    public static IEnumerable<Rails> Of(Region region) => region.Plan.Hubs.Zip(region.Hubs).SelectMany(h => h.Second.Railways.Select(w => new Rails(w, h.First.X, h.First.Y, (float)h.Second.Rise)));

    readonly record struct Post(Timetable Times, int Crossing, double X, double Y, float Height, float Heading, double OutX, double OutY);
    readonly Movables _bodies;
    readonly int[] _cars, _barriers;
    readonly bool[] _here;                                  // of the bodies
    readonly (double Far, int Post)[] _near = new (double, int)[Barriers];
    Rails[] _rails = [];
    Post[] _posts = [];
    bool[] _lets = [];                                      // of the posts: lets the car out

    public TrainBodies(Movables bodies)
    {
        _bodies = bodies;
        int[] All(MovableKind kind) => Enumerable.Range(0, bodies.Count).Where(i => bodies.Kind(i) == kind).ToArray();
        (_cars, _barriers, _here) = (All(Car), All(Barrier), new bool[bodies.Count]);
    }

    /// <summary>The railways that there are around the car from now on.</summary>
    public void Use(IEnumerable<Rails> rails)
    {
        var let = _posts.Where((_, p) => _lets[p]).Select(p => (p.X, p.Y)).ToHashSet();
        _rails = rails.ToArray();
        _posts = _rails.SelectMany(r => r.Way.Posts.Select(p =>
        {
            // the middle of the barrier: that of the signal reaches to the right of its driver, and the other one to the left
            double x = Catalog.Kind(p.Piece.Name) == "railsignal" ? .4 + 1.7 : -.02 - 1.7;
            var (dx, dy) = Piece.Rotate(x, -.28, p.Piece.Turn);
            var (atX, atY) = (p.Piece.X + dx, p.Piece.Y + dy);
            // away from the rails
            var on = r.Way.Crossings[p.Crossing];
            var (midX, midY) = on.Road.At(on.U, 0);
            var (outX, outY) = Piece.Rotate(0, 1, p.Piece.Turn);
            int side = Math.Sign((atX - midX) * outX + (atY - midY) * outY);
            return new Post(r.Way.Times, p.Crossing, atX + r.X, atY + r.Y, r.Rise, p.Piece.Turn * MathF.PI / 180, side * outX, side * outY);
        })).ToArray();
        _lets = Array.ConvertAll(_posts, p => let.Contains((p.X, p.Y)));
    }

    /// <summary>After every step of the car, which is at x, y.</summary>
    public void Move(double seconds, double x, double y)
    {
        if (_cars.Length == 0) return;
        // ---- of all trains the closest one
        var (train, least) = (-1, double.MaxValue);
        for (int r = 0; r < _rails.Length; r++)
            for (int i = 0; i < Timetable.Cars; i++)
                if (_rails[r].Way.Times.Car(i, seconds) is { } c && Math.Abs(c.X + _rails[r].X - x) + Math.Abs(c.Y + _rails[r].Y - y) is var far && far < least) (train, least) = (r, far);
        for (int i = 0; i < _cars.Length; i++)
        {
            if (train < 0 || _rails[train].Way.Times.Car(i, seconds) is not { } c) { Away(_cars[i]); continue; }
            var on = _rails[train];
            Put(_cars[i], c.X + on.X, c.Y + on.Y, on.Rise + (float)Railway.Stands, MathF.Atan2((float)-c.WayY, (float)-c.WayX), new((float)(c.WayX * c.Speed), (float)(c.WayY * c.Speed), 0));
        }
        // ---- the closest barriers that are down
        Array.Fill(_near, (double.MaxValue, -1));
        for (int p = 0; p < _posts.Length; p++)
        {
            ref readonly var post = ref _posts[p];
            bool closed = post.Times.At(post.Crossing, seconds).Down >= Closed;
            _lets[p] = (x - post.X) * post.OutX + (y - post.Y) * post.OutY < Outside && (!closed || _lets[p]);
            double far = Math.Abs(post.X - x) + Math.Abs(post.Y - y);
            if (!closed || _lets[p] || far > 100 || far >= _near[^1].Far) continue;
            int at = Barriers - 1;
            for (; at > 0 && _near[at - 1].Far > far; at--) _near[at] = _near[at - 1];
            _near[at] = (far, p);
        }
        for (int i = 0; i < _barriers.Length; i++)
            if (_near[i].Post < 0) Away(_barriers[i]);
            else if (_posts[_near[i].Post] is var p) Put(_barriers[i], p.X, p.Y, p.Height, p.Heading, default);
    }

    void Put(int body, double x, double y, float height, float heading, Vector3 velocity)
    {
        var origin = CarPhysics.Car.Near(new((float)x, (float)y));
        _bodies.Drive(body, origin, new((float)(x - origin.X), (float)(y - origin.Y), height), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, heading), velocity);
        _here[body] = true;
    }

    void Away(int body)
    {
        if (!_here[body]) return;
        _bodies.Drive(body, default, new(0, 0, Nowhere), Quaternion.Identity, default);
        _here[body] = false;
    }
}
