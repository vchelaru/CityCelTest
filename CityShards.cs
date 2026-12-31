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
    }

    void Shatter(Shatter[] broken, Vector3 at, Quaternion turn, Vector3 velocity)
    {
        foreach (var s in broken) _effects.Shards.Break(at + Vector3.Transform(s.At, turn), s.Half, turn, velocity, s.Many, _effects.Settings);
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
