using System.Globalization;
using System.Text;
using Damage;
using Microsoft.Xna.Framework;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>Where the wheels of a whole car are, from its middle on the ground: both axles ahead, how far to the side, and how high their middle is.</summary>
public readonly record struct Hubs(float Front, float Rear, float Side, float Radius)
{
    public static Hubs Of(CarForm f) => new(f.FrontAxle, f.RearAxle, f.WheelSide, f.WheelRadius);
    public static Hubs Of(CarPhysics.CarValues v) => new(v.AxlesAhead + v.Wheelbase / 2, v.AxlesAhead - v.Wheelbase / 2, v.Track / 2, v.WheelRadius);
}

/// <summary>
/// For the recording: where the wheels of one car are drawn and where their arches are after the bend, read from the copies that are drawn. It tells once when the car has come to
/// lie on its side or roof or stands on its nose, and once when a wheel gets beside its arch. Of a whole car that stands it costs a few multiplications.
/// </summary>
public sealed class WheelWatch
{
    /// <summary>m beside or before the arch from which on it is written down. CarState.WheelAside is less.</summary>
    public const float Far = .15f;
    const float Tipped = .6f;                            // of the way up that its top points
    static readonly string[] Names = ["fl", "fr", "rl", "rr"];
    bool _beside, _lay;
    int _still;
    Vector4 _was;

    /// <summary>The line, or null when there is nothing new. car, number: its name. arches: how far each has moved, null for a whole car. off: the wheels that have fallen off.</summary>
    public string? Seen(string car, int number, in Hubs hubs, in Copy body, ReadOnlySpan<Copy> wheels, Flat3[]? arches, bool[]? off)
    {
        float up = MathF.Cos(body.Paint.W) * MathF.Cos(body.Lean);
        bool tipped = up < Tipped;
        _still = tipped && Vector4.DistanceSquared(body.Place, _was) < 1e-4f ? _still + 1 : 0;
        _was = body.Place;
        if (!tipped) _lay = false;
        if (!tipped && arches == null) { _beside = false; return null; }
        bool lies = _still > 20 && !_lay;
        _lay |= lies;
        float most = 0;
        for (int i = 0; i < 4; i++)
        {
            if (off?[i] == true) continue;
            var away = Drawn(body, wheels[i]) - Arch(hubs, arches, i, false);
            most = Math.Max(most, Math.Max(MathF.Abs(away.X), MathF.Abs(away.Y)));
        }
        bool beside = most > Far && !_beside;
        _beside = most > (_beside ? Far * .7f : Far);
        if (!lies && !beside) return null;
        var text = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"wheels car={car}{number} why={(lies ? "lies" : "beside")} up={up:0.00} beside={most:0.00}"));
        for (int i = 0; i < 4; i++)
            if (off?[i] == true) text.Append($" {Names[i]}=off");
            else
            {
                var (at, arch) = (Drawn(body, wheels[i]), Arch(hubs, arches, i, true));
                text.Append(CultureInfo.InvariantCulture, $" {Names[i]}={at.X:0.00},{at.Y:0.00},{at.Z:0.00}/{arch.X:0.00},{arch.Y:0.00},{arch.Z:0.00}");
            }
        return text.ToString();
    }

    /// <summary>The middle of a wheel, seen from the body that is drawn.</summary>
    public static Flat3 Drawn(in Copy body, in Copy wheel) =>
        Vector3.Transform(new Vector3(wheel.Place.X - body.Place.X, wheel.Place.Y - body.Place.Y, wheel.Place.Z - body.Place.Z), body.Back).ToNumerics();

    /// <summary>Where the middle of a wheel belongs, after the bend. all: or else only as far to the side as the wheel goes along.</summary>
    public static Flat3 Arch(in Hubs h, Flat3[]? arches, int i, bool all)
    {
        var moved = arches?[i] ?? default;
        return new Flat3(i < 2 ? h.Front : h.Rear, i % 2 == 0 ? h.Side : -h.Side, h.Radius) + (all ? moved : new(0, moved.Y, 0));
    }
}
