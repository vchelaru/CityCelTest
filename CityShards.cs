using System.Numerics;
using CarPhysics;
using Damage;
using Effects;

namespace CityCelTest;

/// <summary>The small bits that fly off in a crash, of the driven car and of the others near it.</summary>
public sealed partial class CityGame
{
    const float ShardsWithin = 80;                                       // m from the driven car

    /// <summary>A hit on a car of this size that is here, counted from its middle on the ground.</summary>
    void Smash(in Blow b, float length, float width, Vector3 at, Quaternion turn, Vector3 velocity, (uint Light, uint Shade) paint, bool own)
    {
        var way = Vector3.Transform(b.Way, turn);
        var off = way with { Z = 0 };
        var (hit, along) = b.On(length, width);
        _effects.Shards.Crash(new(at + Vector3.Transform(hit, turn), off.LengthSquared() < .01f ? Vector3.UnitX : Vector3.Normalize(off), velocity, b.Speed, along, paint.Light, paint.Shade, own), _effects.Settings, _effects.Puffs, _effects.Time);
        Shake(b, at, turn, velocity);
    }

    /// <summary>A trunk is narrow and high. at: the car, which has gone on for up to 8 steps since it touched it.</summary>
    void Shake(in Blow b, Vector3 at, Quaternion turn, Vector3 velocity)
    {
        if (b.Slides != null || b.High < CarPhysics.Car.Endless || b.Wide > 4) return;
        _effects.Leaves.Shake(_leafWorld!, _effects.Settings, at + Vector3.Transform(b.At, turn), .9f + .07f * velocity.Length(), b.Speed);
    }

    /// <summary>The driven car and those that were hit and still roll, in the bushes.</summary>
    internal void BrushBushes()
    {
        var (leaves, moves) = (_effects.Leaves, _car.Motion.Velocity);
        leaves.Brush(_leafWorld!, _effects.Settings, leaves.Body.At, leaves.Body.Half, leaves.Body.Heading, moves);
        if (_car.Things is not { } things) return;
        for (int k = 0; k < things.Awake; k++)
        {
            int i = things.AwakeOne(k);
            if (things.Kind(i).Spring == 0) continue;
            var (at, turn) = things.Place(i, _effects.Origin);
            var (solid, ahead, speed) = (things.Kind(i).Solid, Vector3.Transform(Vector3.UnitX, turn), things.Motion(i).Velocity);
            leaves.Brush(_leafWorld!, _effects.Settings, at, new(solid.Long, solid.Wide, .8f), MathF.Atan2(ahead.Y, ahead.X), new(speed.X, speed.Y));
        }
    }

    /// <summary>For pictures: drives into the closest tree that loses this, or through the closest bush, from so many m away, and on until it is so many m past the place where it was. False: there is none.</summary>
    internal bool DriveInto(BitKind? falls, float from, float past, float seconds)
    {
        Look(null, default);                                              // leaves far from the eye go, and it may still be where the last picture was
        List<Crown> all = [];
        var start = _car.Latest;
        if (falls == null) _leafWorld!.Bushes(start.Position, 400, all); else _leafWorld!.Crowns(start.Position, 400, all);
        foreach (var c in all.Where(c => c.Falls == (falls ?? c.Falls)).OrderBy(c => Vector2.Distance(new(c.At.X, c.At.Y), start.Position)))
            for (int k = 0; k < 24; k++)
            {
                var way = new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24));
                var trunk = new Vector2(c.At.X, c.At.Y);
                float ground = _near.GroundAt(trunk, c.At.Z).Height;
                bool free = _near.PushOut(trunk, .05f, ground + .6f) != Vector2.Zero != (falls == null);
                for (float d = 1.6f; free && d < from + 2; d += .5f)
                {
                    float high = _near.GroundAt(trunk - way * d, ground + 1).Height;
                    free = MathF.Abs(high - ground) < .4f && _near.PushOut(trunk - way * d, 1, high + .5f) == Vector2.Zero && (falls != null || _near.PushOut(trunk + way * d, 1, high + .5f) == Vector2.Zero);
                }
                // and nothing before the camera beside it
                var side = new Vector2(-way.Y, way.X) * 9 - way * 16;
                for (float d = .3f; free && d <= 1; d += .05f) free = _near.PushOut(trunk + side * d, 1, ground + 2) == Vector2.Zero;
                if (!free) continue;
                Put(trunk - way * from + _origin, MathF.Atan2(way.Y, way.X));
                var to = trunk + _origin;
                float speed = 0;
                for (int n = 0; n < 1200 && Vector2.Dot(_car.Latest.InWorld - to, way) < past && _car.Latest.Speed > speed - 2; n++)
                {
                    speed = _car.Latest.Speed;
                    var on = to - _car.Latest.InWorld;
                    Drive(new(1, Vector2.Dot(on, way) < 2 ? 0 : Math.Clamp(3 * MathF.IEEERemainder(MathF.Atan2(on.Y, on.X) - _car.Latest.Heading, MathF.Tau), -1, 1)), 1 / 60f);
                }
                for (float t = 0; t < seconds; t += 1 / 60f) Drive(default, 1 / 60f);
                Console.WriteLine($"into {falls?.ToString() ?? "a bush"} at {to}, {speed * 3.6f:0} km/h, {_effects.Leaves.All.Count(b => b.Kind == (falls ?? BitKind.Leaf) && Vector2.Distance(new Vector2(b.At.X, b.At.Y) + _origin, to) < 7)} within 7 m");
                return true;
            }
        return false;
    }

    /// <summary>For pictures: drives at this speed into the closest vending machine, or another kind that stands in the world, with room before it and so many meters behind it, until it is so many meters away or so many seconds after the hit. False: there is none.</summary>
    internal bool DriveIntoMachine(float kmh, float away, float after, string kind = "vending", float behind = 14)
    {
        Look(null, default);
        List<Standing> all = [];
        _world.Standing(_car.State.InWorld, 900, all);
        float run = 12 + kmh * .25f;
        foreach (var s in all.Where(s => s.Kind.StartsWith(kind, StringComparison.Ordinal)).OrderBy(s => Vector2.Distance(new((float)s.X, (float)s.Y), _car.State.InWorld)))
            for (int k = 0; k < 24; k++)
            {
                var way = new Vector2(MathF.Cos(k * MathF.Tau / 24), MathF.Sin(k * MathF.Tau / 24));
                var to = new Vector2((float)s.X, (float)s.Y) + new Vector2(-MathF.Sin(s.Heading), MathF.Cos(s.Heading)) * (kind == "vending" ? .36f : 0);
                bool free = true;
                for (float d = -run - 2; free && d < behind; d += .5f)
                {
                    if (MathF.Abs(d) < 1.8f) continue;
                    var p = to + way * d - _origin;
                    float high = _near.GroundAt(p, s.Height + 1).Height;
                    free = MathF.Abs(high - s.Height) < .4f && _near.PushOut(p, .9f, high + .5f) == Vector2.Zero;
                }
                if (!free) continue;
                Put(to - way * run, MathF.Atan2(way.Y, way.X));
                int pushed = _car.Things!.PushedCount;
                float speed = 0;
                for (int n = 0; n < 1200 && _car.Things.PushedCount == pushed && Vector2.Dot(to - _car.State.InWorld, way) > away; n++)
                {
                    speed = _car.State.Speed;
                    var on = to - _car.State.InWorld;
                    Drive(new(Math.Clamp(kmh / 3.6f - speed, -1, 1), Vector2.Dot(on, way) < 2 ? 0 : Math.Clamp(3 * MathF.IEEERemainder(MathF.Atan2(on.Y, on.X) - _car.State.Heading, MathF.Tau), -1, 1)), 1 / 60f);
                }
                if (speed * 3.6f < kmh * .75f) continue;                    // something else was in the way
                if (after > 0) After(after);
                Console.WriteLine($"{s.Kind} at {to}, {speed * 3.6f:0} km/h");
                return true;
            }
        return false;
    }

    /// <summary>The same drive goes on, with the brakes on.</summary>
    internal bool After(float seconds)
    {
        for (int n = (int)MathF.Round(seconds * 60); n > 0; n--) Drive(new(_car.State.Speed > .5f ? -.6f : 0, 0), 1 / 60f);
        return true;
    }

    void Shatter(Shatter[] broken, Vector3 at, Quaternion turn, Vector3 velocity)
    {
        foreach (var s in broken) _effects.Shards.Break(at + Vector3.Transform(s.At, turn), s.Half, turn, velocity, s.Many, _effects.Settings);
    }

    /// <summary>Of a vending machine.</summary>
    void ShatterPane(int body)
    {
        var things = _car.Things!;
        if (things.FromCar(body) > ShardsWithin) return;
        var (at, turn) = things.Place(body, _effects.Origin);
        _effects.Shards.Break(at + Vector3.Transform(new(0, -.05f, 1.28f), turn), new(.44f, .02f, .43f), turn, things.Motion(body).Velocity, 60, _effects.Settings);
    }

    /// <summary>Where the driven car is, how it is turned, and how it moves.</summary>
    (Vector3 At, Quaternion Turn, Vector3 Velocity) Pose()
    {
        var s = _car.Latest.Drawn(_car.Values);
        var m = _car.Motion;
        return (new(s.Position, s.Height), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, s.Roll), new(m.Velocity, m.Rising));
    }

    void Smash(in Blow b)
    {
        var (at, turn, velocity) = Pose();
        Smash(b, _car.Values.Length, _car.Values.Width, at, turn, velocity, ChipsOf(_driven, OwnCoat(_driven)?.Body), true);
    }

    void SmashOther(int body, Blow b, (uint, uint) paint)
    {
        var things = _car.Things!;
        if (things.FromCar(body) > ShardsWithin) return;
        var (at, turn) = things.Place(body, _effects.Origin);
        var solid = things.Kind(body).Solid;
        Smash(b, 2 * solid.Long, 2 * solid.Wide, at, turn, things.Motion(body).Velocity, paint, false);
    }

    void ShatterOther(int body, Shatter[] broken)
    {
        var things = _car.Things!;
        if (things.FromCar(body) > ShardsWithin) return;
        var (at, turn) = things.Place(body, _effects.Origin);
        Shatter(broken, at, turn, things.Motion(body).Velocity);
    }
}
