using System.Numerics;
using CarPhysics;
using PlanePhysics;

namespace CityCelTest;

/// <summary>Where the plane stands again after a crash: the nearest place from which it can take off. No graphics.</summary>
public static class PlaneAgain
{
    /// <summary>m from the crash that are searched, and m that are looked at from a place. Together no more than Surroundings.Solid: farther away the land may not be there, and would look level and empty.</summary>
    public const float Reach = 650, Looks = 450;
    /// <summary>m that it has to itself on the ground: on level grass it lifts off after 169.</summary>
    public const float Run = 210;
    const float Rises = .1f;                                // from Run on, what is ahead may be so much higher with each m: the plane stays 9 m over that, and after the steepest run 1.6 m
    const float Close = 100, Apart = 10, FarApart = 20;     // m from one place to the next, up to Close and beyond
    /// <summary>m that a place beside the road may be farther away than one on it, where the traffic is.</summary>
    public const float OffRoad = 150;
    const int Ways = 16;
    const float Piece = 5;                                  // m from one look ahead to the next
    const float OtherPlayer = 15;                           // m

    /// <summary>Slopes along the run, up and down, and across it: on .05 across, the plane drifts 6 m aside until it is 40 m high. Bend: the most change of slope from one piece to the next.</summary>
    readonly record struct Ground(float Up, float Down, float Across, float Bend);
    static readonly Ground Good = new(.06f, .1f, .05f, .05f), Poor = new(.1f, .14f, .08f, .08f);

    /// <summary>Position counts from the origin of the search. Free: m ahead on the ground, 400 at most. Away: m from where it was looked for. Step: near, or uneven where nothing better is.</summary>
    public readonly record struct Place(Vector2 Position, float Heading, float Height, float Free, float Away, bool Road, string Step);

    /// <summary>In short steps, null in each but the last. Null in that one too: there is none. world: counted from 0,0. at, others: counted from origin. land: whether there is land of the map at a place. reach: m from there that are searched.</summary>
    public static IEnumerable<Place?> Search(IWorld world, Movables? things, Vector2 origin, Vector2 at, float heading, PlaneValues plane, Vector2 wind = default, IReadOnlyList<Vector2>? others = null, Func<Vector2, bool>? land = null, float reach = Reach)
    {
        var near = world.From(origin);
        var free = new List<(float Free, float Heading)>();
        foreach (var ground in new[] { Good, Poor })
        {
            Place? road = null;
            int looked = 0;
            for (float far = 0; far <= reach && !(road is { } r && far > r.Away + OffRoad); far += far < Close ? Apart : FarApart)
            {
                int around = far == 0 ? 1 : (int)MathF.Ceiling(far * MathF.Tau / (far < Close ? Apart : FarApart));
                for (int i = 0; i < around; i++)
                {
                    if (++looked % 32 == 0) yield return null;
                    var on = at + far * Way(heading + i * MathF.Tau / around);
                    if (Stands(near, on, ground, land) is not { } stands || road != null && stands.Road || others?.Any(o => Vector2.Distance(o, on) < OtherPlayer) == true) continue;
                    free.Clear();
                    for (int k = 0; k < Ways; k++)
                    {
                        float way = heading + k * MathF.Tau / Ways;
                        if (!Clear(near, on, way, stands.Height, ground, land)) continue;
                        free.Add((PlaneSpot.Free(near, on, way, stands.Height), way));
                    }
                    if (free.Count > 0) yield return null;
                    // the longest way first, and of two the one closer to how it flew
                    foreach (var (ahead, way) in free.OrderByDescending(f => f.Free).ThenBy(f => MathF.Abs(MathF.IEEERemainder(f.Heading - heading, MathF.Tau))).ToArray())
                    {
                        if (PlaneSpot.Stands(near, things, origin, on, way, stands.Height, plane) is not { } height) continue;
                        bool? up = null;
                        foreach (var flown in TakesOff(world, near, things, origin, on, way, height, plane, wind))
                        {
                            up = flown;
                            yield return null;
                        }
                        if (up != true) continue;
                        var place = new Place(on, MathF.IEEERemainder(way, MathF.Tau), height, ahead, far, stands.Road, ground == Good ? "near" : "uneven");
                        if (!stands.Road) { yield return place; yield break; }
                        road = place;
                        break;
                    }
                }
            }
            if (road != null) { yield return road; yield break; }
        }
        yield return null;
    }

    const float Widest = 6000, Coarse = 70, FieldsApart = 300;      // m
    const int MostFields = 4;

    /// <summary>Beyond Reach, where the land isn't made yet: what the plan of the land says is level, dry and long enough, the closest first. Each has to be looked at with Search once its land is there.
    /// at: in the world. ground: the height there, or null in water, in a town and beyond the map. open: whether no wood is there, asked only where the ground is good. In short steps, null in each but the last.</summary>
    public static IEnumerable<Vector2[]?> Fields(Func<Vector2, float?> ground, Vector2 at, Func<Vector2, bool>? open = null)
    {
        var found = new List<Vector2>();
        int looked = 0;
        for (float far = Reach; far <= Widest && found.Count < MostFields; far += Coarse)
        {
            int around = (int)(far * MathF.Tau / Coarse);
            for (int i = 0; i < around && found.Count < MostFields; i++)
            {
                if (++looked % 32 == 0) yield return null;
                var on = at + far * Way(i * MathF.Tau / around);
                if (found.Exists(f => Vector2.Distance(f, on) < FieldsApart) || ground(on) is not { } height) continue;
                for (int k = 0; k < 8; k++)
                {
                    var (way, last, level) = (Way(k * MathF.Tau / 8), height, true);
                    for (float m = Run / 3; m <= Run + 1 && level; m += Run / 3)
                        if (level = ground(on + way * m) is { } z && z - last < Good.Up * Run / 3 && last - z < Good.Down * Run / 3) last = ground(on + way * m)!.Value;
                    if (!level || ground(on + way * (Run + Looks) / 2) > last + (Looks - Run) / 2 * Rises || ground(on + way * Looks) > last + (Looks - Run) * Rises) continue;
                    yield return null;
                    if (!Even(ground, on, way, height)) continue;
                    yield return null;
                    bool free = true;
                    for (float m = 0; m <= Looks && free; m += Run / 6) free = open?.Invoke(on + way * m) != false;
                    if (!free) continue;
                    found.Add(on);
                    break;
                }
            }
        }
        yield return [.. found];
    }

    /// <summary>The same closer up, with what Clear asks of the ground.</summary>
    static bool Even(Func<Vector2, float?> ground, Vector2 at, Vector2 way, float height)
    {
        const float piece = 2 * Piece;
        var side = new Vector2(-way.Y, way.X) * piece / 2;
        float slope = 0;
        for (float m = piece; m <= Run; m += piece)
        {
            var p = at + way * m;
            if (ground(p) is not { } z || ground(p + side) is not { } left || ground(p - side) is not { } right) return false;
            float rises = (z - height) / piece;
            if (rises > Good.Up || rises < -Good.Down || m > piece && MathF.Abs(rises - slope) > Good.Bend || MathF.Abs(left - right) / piece > Good.Across) return false;
            (height, slope) = (z, rises);
        }
        return true;
    }

    static Vector2 Way(float heading) => new(MathF.Cos(heading), MathF.Sin(heading));

    /// <summary>Most places are ruled out here, whatever way the plane would look.</summary>
    static (float Height, bool Road)? Stands(IWorld near, Vector2 on, in Ground ground, Func<Vector2, bool>? land)
    {
        if (land?.Invoke(on) == false) return null;
        var g = near.GroundAt(on, float.MaxValue);
        // the sidewalk is also the bed of a railway
        if (g.Surface == Surface.Sidewalk || g.Slope.Length() > ground.Down || near.WaterAt(on) is { } wet && wet.Height > g.Height) return null;
        if (near.PushOutFlying(on, 1.4f, g.Height + 1) != Vector2.Zero) return null;
        if (near.GroundAt(on, g.Height - .3f).Height < g.Height - 1) return null;             // a bridge, or the roof of a tunnel
        return (g.Height, g.Surface == Surface.Road);
    }

    /// <summary>Whether nothing is in the way of the run, and nothing so high in the way of the climb after it.</summary>
    static bool Clear(IWorld near, Vector2 at, float heading, float height, in Ground ground, Func<Vector2, bool>? land)
    {
        var way = Way(heading);
        var side = new Vector2(-way.Y, way.X);
        float slope = 0, began = height;
        // the ground alone first: it costs a tenth
        for (float m = Piece; m <= Run; m += Piece)
        {
            var p = at + way * m;
            var g = near.GroundAt(p, float.MaxValue);
            float rises = (g.Height - height) / Piece;
            if (rises > ground.Up || rises < -ground.Down || m > Piece && MathF.Abs(rises - slope) > ground.Bend || MathF.Abs(Vector2.Dot(g.Slope, side)) > ground.Across) return false;
            if (g.Surface == Surface.Sidewalk || near.WaterAt(p) is { } wet && wet.Height > g.Height || land?.Invoke(p) == false) return false;
            (height, slope) = (g.Height, rises);
        }
        float end = height;
        for (float m = Run + Piece; m <= Looks; m += Piece)
            if (near.GroundAt(at + way * m, float.MaxValue).Height > end + (m - Run) * Rises) return false;
        height = began;
        for (float m = Piece; m <= Looks; m += Piece)
        {
            var p = at + way * m;
            float next = m > Run ? end + (m - Run) * Rises : near.GroundAt(p, float.MaxValue).Height;
            if (!PlaneSpot.Passes(near, p - way * Piece / 2, way, (height + next) / 2)) return false;
            height = next;
        }
        return true;
    }

    /// <summary>Flies it from there as a player would: full gas, and the stick pulled once it is fast. True: it is well up in the air at the end of Looks, and hit nothing.</summary>
    static IEnumerable<bool?> TakesOff(IWorld world, IWorld near, Movables? things, Vector2 origin, Vector2 on, float heading, float height, PlaneValues values, Vector2 wind)
    {
        const int longest = 40 * 120, turn = 120, every = 4;        // steps
        const float up = 12;                                        // m
        var plane = new Airplane(values, world) { Wind = wind };
        plane.Place(on, heading, height, origin);
        var pilot = new EasyPilot();
        var ahead = new PlaneAhead(values);
        for (int i = 1; i <= longest; i++)
        {
            bool pulls = plane.Latest.Velocity.Length() > EasyPilot.LiftsOff;
            plane.Next(pilot.Fly(plane, new(pulls ? 1 : 0, 0, 1, 0), plane.Below, (float)Airplane.Step));
            float sinks = 0;
            foreach (var w in plane.Wheels) sinks = Math.Max(sinks, w.Sinks);
            var s = plane.Latest;
            if (sinks > PlaneAhead.Hard || s.Up.Z < .5f) break;
            if (i % every == 0)
            {
                if (ahead.Hit(s, s.Origin == origin ? near : world.From(s.Origin), out _) > PlaneAhead.Hard) break;
                if (things != null && EasyPilot.Clear(plane, plane.Below) < 5 && PlaneSpot.Meets(things, s, values)) break;
                if (Vector2.Distance(s.Position + (s.Origin - origin), on) > Looks)
                {
                    yield return EasyPilot.Clear(plane, plane.Below) > up;
                    yield break;
                }
            }
            if (i % turn == 0) yield return null;
        }
        yield return false;
    }
}
