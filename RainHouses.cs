using System.Numerics;

namespace CityCelTest;

/// <summary>The roofs of the houses as they are drawn, and the bridges, for RainRoofs. Trees, signs and other small things let the rain through.</summary>
sealed class RainHouses(Around around) : IRainHouses
{
    const float Reach = 80, Moves = 16;                // m: how far around, and after how much of a move again
    public Around Of => around;
    /// <summary>The world that counts from the origin of now.</summary>
    public World Near = null!;
    readonly Batch[] _houses = around.Batches.Where(b => !b.Trees && b.Full == 0 && FarTowns.Has(b.Model.Name)).ToArray();
    readonly List<(Batch Batch, int Copy, Vector2 Middle)> _close = new();          // Middle: from its batch's point
    (double X, double Y)? _at;

    void IRainHouses.Around(Vector2 at, Vector2 origin)
    {
        double x = (double)at.X + origin.X, y = (double)at.Y + origin.Y;
        if (_at is { } was && Math.Abs(was.X - x) < Moves && Math.Abs(was.Y - y) < Moves) return;
        _at = (x, y);
        _close.Clear();
        foreach (var b in _houses)
        {
            var from = new Vector2((float)(x - b.From.X), (float)(y - b.From.Y));
            bool Close(Microsoft.Xna.Framework.Vector3 center, float radius) => Vector2.Distance(new(center.X, center.Y), from) < radius + Reach;
            if (b.Groups.Length == 0) { Take(0, b.Count); continue; }
            foreach (var g in b.Groups) if (Close(g.Center, g.Radius)) Take(g.Start, g.Count);

            void Take(int start, int count)
            {
                for (int i = start; i < start + count; i++) if (Close(b.Centers[i], b.Radius)) _close.Add((b, i, new(b.Centers[i].X, b.Centers[i].Y)));
            }
        }
    }

    float IRainHouses.Top(Vector2 at, Vector2 origin)
    {
        float top = float.MinValue;
        foreach (var (b, copy, middle) in _close)
        {
            var p = at + (origin - b.From);
            if (Vector2.DistanceSquared(p, middle) < b.Radius * b.Radius) top = Math.Max(top, b.Model.Top(b.Places[copy], p.X, p.Y));
        }
        return top;
    }

    (float Top, float Bottom)? IRainHouses.Deck(Vector2 at, Vector2 origin) => Near.DeckAt(at);
}
