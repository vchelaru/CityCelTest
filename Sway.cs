using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// How the wind at the ground moves what grows and hangs close to the eye, for Swayed and Swung in Cel.fx: the picture, its lines and its shadows alike. Nothing here: all is still.
/// Breeze: how far a tree leans, to the east and to the north for each meter that it is high, how much it swings, and how much more low plants bend. Rhythm: see CloudSkyNow.Swung. Ends: where it fades out. Wires: the wind, from how many m/s across a wire on it swings, and how much for each more.
/// </summary>
public readonly record struct Sway(Vector4 Breeze, Vector3 Rhythm, Vector2 Ends, Vector4 Wires)
{
    /// <summary>m from the eye. Trees change their models at 250 m, less what Batch.Counts makes of it, and nothing may move there.</summary>
    public const float Farthest = 170;

    /// <summary>What the lean comes close to in any storm, so that no tree lies flat.</summary>
    const float Limit = .9f;

    /// <summary>wind: at the ground, in m/s.</summary>
    public static Sway Of(CloudPlan plan, System.Numerics.Vector2 wind, System.Numerics.Vector3 rhythm)
    {
        var lean = wind * (plan.Sway.Leans / (1 + wind.Length() * plan.Sway.Leans / Limit));
        return new(new(lean.X, lean.Y, plan.Sway.Swings, plan.Sway.Low), new(rhythm.X, rhythm.Y, rhythm.Z), new(1 / (plan.Sway.To - plan.Sway.From), plan.Sway.To),
            new(wind.X, wind.Y, plan.Wires.From, plan.Wires.Swings));
    }

    /// <summary>The most that a tree moves, for each meter that it is high.</summary>
    internal float Most => new Vector2(Breeze.X, Breeze.Y).Length() * (1 + Breeze.Z) * 1.35f;
}
