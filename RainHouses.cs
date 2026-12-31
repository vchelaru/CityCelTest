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
    const int Many = 160;                              // squares of 4 m on each side
    const float Cell = 4;
    readonly float[] _tops = new float[Many * Many];
    int _x, _y;                                        // the first of them
    public float Highest { get; private set; }

    void IRainHouses.Around(Vector2 at, Vector2 origin)
    {
        double x = (double)at.X + origin.X, y = (double)at.Y + origin.Y;
        if (_at is { } was && Math.Abs(was.X - x) < Moves && Math.Abs(was.Y - y) < Moves) return;
        _at = (x, y);
        _close.Clear();
        Array.Fill(_tops, float.MinValue);
        Highest = float.MinValue;
        (_x, _y) = ((int)Math.Floor(x / Cell) - Many / 2, (int)Math.Floor(y / Cell) - Many / 2);
        foreach (var b in _houses)
        {
            var from = new Vector2((float)(x - b.From.X), (float)(y - b.From.Y));
            bool Close(Microsoft.Xna.Framework.Vector3 center, float radius, float reach = Many * Cell / 2) => Vector2.Distance(new(center.X, center.Y), from) < radius + reach;
            if (b.Groups.Length == 0) { Take(0, b.Count); continue; }
            foreach (var g in b.Groups) if (Close(g.Center, g.Radius)) Take(g.Start, g.Count);

            void Take(int start, int count)
            {
                for (int i = start; i < start + count; i++) if (Close(b.Centers[i], b.Radius))
                    {
                        if (Close(b.Centers[i], b.Radius, Reach)) _close.Add((b, i, new(b.Centers[i].X, b.Centers[i].Y)));
                        Stands(b, i);
                    }
            }
        }
    }

    /// <summary>Puts the box of a house into the squares that it touches.</summary>
    void Stands(Batch b, int copy)
    {
        var place = b.Places[copy];
        var (box, back, center) = (b.Model.Of(place).Box, place.Back, b.Centers[copy]);
        float top = place.Place.Z + box.Max.Z, more = Cell / 2;
        Highest = Math.Max(Highest, top);
        double x = b.From.X / Cell - _x, y = b.From.Y / Cell - _y;
        int x0 = Math.Max((int)Math.Floor(x + (center.X - b.Radius) / Cell), 0), x1 = Math.Min((int)(x + (center.X + b.Radius) / Cell), Many - 1), y0 = Math.Max((int)Math.Floor(y + (center.Y - b.Radius) / Cell), 0), y1 = Math.Min((int)(y + (center.Y + b.Radius) / Cell), Many - 1);
        for (int j = y0; j <= y1; j++)
            for (int i = x0; i <= x1; i++)
            {
                if (_tops[j * Many + i] >= top) continue;
                var p = Microsoft.Xna.Framework.Vector3.TransformNormal(new((float)((i + .5 - x) * Cell) - place.Place.X, (float)((j + .5 - y) * Cell) - place.Place.Y, 0), back);
                if (p.X > box.Min.X - more && p.X < box.Max.X + more && p.Y > box.Min.Y - more && p.Y < box.Max.Y + more) _tops[j * Many + i] = top;
            }
    }

    float IRainHouses.Far(Vector2 at, Vector2 origin)
    {
        int i = (int)Math.Floor(((double)at.X + origin.X) / Cell) - _x, j = (int)Math.Floor(((double)at.Y + origin.Y) / Cell) - _y;
        return i >= 0 && j >= 0 && i < Many && j < Many ? _tops[j * Many + i] : float.MinValue;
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
