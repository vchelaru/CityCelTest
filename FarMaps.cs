using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// The far shadow maps take turns: each frame draws one of them and reads the others as they were drawn, see "Taking turns" in PERFORMANCE.md. No graphics.
/// What stands still looks the same, as a map lies still in the world and moves in whole texels. The shadow of what moves there is late by a frame. So it falls only on what stands still, see Batch.Moves:
/// a car that drives away from the sun would be in its own shadow in every second frame.
/// A map is drawn for a view that is a little wider than the picture. When the picture leaves that, or the light or the city changes, it is drawn at once.
/// </summary>
sealed class FarMaps
{
    /// <summary>The first map that takes turns, and in which frame each one from there on has its turn.</summary>
    internal const int First = 2;
    static readonly int[] Turn = { 0, 1 };
    static readonly int Frames = Turn.Max() + 1;
    /// <summary>How far the next sharper map can move until a map is drawn again, in meters. What is well inside of that one is left out of this one.</summary>
    internal const float Moves = 4;
    const float Wider = 1.12f, Back = 5;         // the view for these maps: 2 to 3 degrees more on each side, and from so many meters farther back

    /// <summary>For comparisons: every map in every frame.</summary>
    internal static bool AllAtOnce;

    /// <summary>What the picture of a map depends on, but for where the camera is.</summary>
    internal readonly record struct World(Matrix Light, System.Numerics.Vector2 Origin, Batch[] Batches, int? Shade, bool Night);

    World _world;
    int _frame;
    readonly (Vector4 Square, Vector4 Sharper, Vector3[] View)[] _drawn = Array.ConvertAll(Turn, _ => (default(Vector4), default(Vector4), new Vector3[5]));

    internal static bool Has(int c) => c >= First;

    /// <summary>Whether each map is read as it was drawn. Its square is put into cascades, which has those of this picture. view: the eye and the four far corners.</summary>
    public void Choose(in World world, ReadOnlySpan<Vector3> view, Vector4[] cascades, bool[] old)
    {
        bool same = world == _world && !AllAtOnce;
        _world = world;
        _frame = (_frame + 1) % Frames;
        for (int c = First; c < cascades.Length; c++)
        {
            ref var was = ref _drawn[c - First];
            var sharper = cascades[First - 1];
            old[c] = same && Turn[c - First] != _frame && Math.Max(Math.Abs(sharper.X - was.Sharper.X), Math.Abs(sharper.Y - was.Sharper.Y)) < Moves && Holds(was.View, view);
            if (old[c]) { cascades[c] = was.Square; continue; }
            (was.Square, was.Sharper) = (cascades[c], sharper);
            Widen(view, was.View);
        }
    }

    /// <summary>The same pyramid, but wider, and from farther back.</summary>
    internal static void Widen(ReadOnlySpan<Vector3> view, Span<Vector3> into)
    {
        var ahead = (view[1] + view[2] + view[3] + view[4]) / 4 - view[0];
        into[0] = view[0] - Vector3.Normalize(ahead) * Back;
        for (int i = 1; i < 5; i++) into[i] = into[0] + (ahead + (view[i] - view[0] - ahead) * Wider) * 1.05f;
    }

    /// <summary>Whether a view lies between the sides of another one.</summary>
    internal static bool Holds(ReadOnlySpan<Vector3> wide, ReadOnlySpan<Vector3> view)
    {
        for (int i = 1; i < 5; i++)
        {
            var away = Vector3.Cross(wide[i] - wide[0], wide[i % 4 + 1] - wide[0]);
            if (Vector3.Dot(away, wide[(i + 1) % 4 + 1] - wide[0]) > 0) away = -away;
            foreach (var p in view) if (Vector3.Dot(away, p - wide[0]) > 0) return false;
        }
        return true;
    }
}
