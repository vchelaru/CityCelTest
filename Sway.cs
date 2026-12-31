using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// How the wind at the ground moves what grows and hangs, for Swayed and Swung in Cel.fx: the picture, its lines and its shadows alike. Nothing here: all is still.
/// Breeze: how far a tree leans, to the east and to the north for each meter that it is high, how much it swings, and how much more low plants bend. Rhythm: see CloudSkyNow.Swung. Ends: where it fades out. Wires: the wind, from how many m/s across a wire on it swings, and how much for each more.
/// Fronts, Gusts: the waves that run over fields: the ways of two of them, in radians for each m, how far each has come, in radians, and how strong it is.
/// </summary>
public readonly record struct Sway(Vector4 Breeze, Vector3 Rhythm, Vector2 Ends, Vector4 Wires, Vector4 Fronts = default, Vector4 Gusts = default)
{
    /// <summary>What the lean comes close to in any storm, so that no tree lies flat.</summary>
    const float Limit = .9f;

    /// <summary>m. Gusts repeat after this, as positions count from multiples of it, see Car.Near.</summary>
    internal const int Tile = 1024;
    /// <summary>So many waves in a Tile, in each of so many ways.</summary>
    const int Waves = 45, Ways = 12;

    /// <summary>
    /// The two ways next to that of the wind, each stronger the closer it is, so that nothing jumps when the wind turns. Whole numbers of waves, so that they fit the Tile.
    /// </summary>
    static (Vector4 Fronts, Vector4 Gusts) Running(System.Numerics.Vector2 wind, System.Numerics.Vector2 gusts)
    {
        float way = MathF.Atan2(wind.Y, wind.X) / MathF.Tau * Ways, first = MathF.Floor(way), second = way - first;
        (float X, float Y, float At) Wave(float k)
        {
            var (sin, cos) = MathF.SinCos(k * MathF.Tau / Ways);
            float x = MathF.Round(Waves * cos), y = MathF.Round(Waves * sin);
            float at = (x * gusts.X + y * gusts.Y) / Tile;
            return (x * MathF.Tau / Tile, y * MathF.Tau / Tile, (at - MathF.Floor(at)) * MathF.Tau);
        }
        var (a, b) = (Wave(first), Wave(first + 1));
        return (new(a.X, a.Y, b.X, b.Y), new(a.At, b.At, 1 - second, second));
    }

    /// <summary>wind: at the ground, in m/s. gusts: see CloudSkyNow.Gusts.</summary>
    public static Sway Of(CloudPlan plan, System.Numerics.Vector2 wind, System.Numerics.Vector3 rhythm, System.Numerics.Vector2 gusts = default)
    {
        var lean = wind * (plan.Sway.Leans / (1 + wind.Length() * plan.Sway.Leans / Limit));
        float ends = Math.Max(lean.Length() * plan.Sway.Seen, 1);                 // and it fades over the second half of the way there
        var (fronts, running) = Running(wind, gusts);
        return new(new(lean.X, lean.Y, plan.Sway.Swings, plan.Sway.Low), new(rhythm.X, rhythm.Y, rhythm.Z), new(2 / ends, ends),
            new(wind.X, wind.Y, plan.Wires.From, plan.Wires.Swings), fronts, running);
    }

    /// <summary>The most that a tree moves, for each meter that it is high.</summary>
    internal float Most => new Vector2(Breeze.X, Breeze.Y).Length() * (1 + Breeze.Z) * 1.35f;
}
