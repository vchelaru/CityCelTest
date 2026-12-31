using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>What the map of a town shows of the land: how high the ground is without the town, the water, and what its line in land.txt makes level.</summary>
/// <param name="bare">The same land without the town.</param>
public sealed class TownGround(Land land, Land bare, Land.Town town)
{
    /// <summary>m that the map shows around the town; and how far apart the numbers are.</summary>
    public const double Around = 500, Apart = 100;
    /// <summary>Pixels, so that all of it can be read at once.</summary>
    public const int Size = 2400;

    /// <summary>Null where a plan has no land.</summary>
    public static TownGround? Of(Region region, int hub)
    {
        if (region.Plan.Land is not { } on || on.Town(region.Plan.Hubs[hub].Name) is not { } town) return null;
        var text = CityFiles.CityTexts().First(t => t.Name == "land.txt").Text;
        var without = text.Split('\n').Where(l => l.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not ["town", var name, ..] || name != town.Name);
        return new(on.Land, CityFiles.Aside(() => new Land(string.Join('\n', without))), town);
    }

    /// <summary>The ground at a place if the town weren't there, or the level of the water on it.</summary>
    public (double Z, bool Wet) At(double x, double y) => land.Shaped(x, y) is { Bank: < 0 } wet ? (wet.Water, true) : (bare.Shaped(x, y).Z, false);

    /// <summary>The names and levels of the rivers and lakes in a part of the land, a few hundred meters apart, where there is room for one.</summary>
    public IEnumerable<(string Text, double X, double Y)> Waters(Rect part, Func<double, double, bool> room)
    {
        const double apart = 250;
        static string Text(string name, double level) => FormattableString.Invariant($"{name} {level:0.#} m").Trim();
        foreach (var s in land.Streams)
        {
            Spot? last = null;
            foreach (var (at, level, _) in s.Points)
            {
                if (!part.Contains(at.X, at.Y) || !room(at.X, at.Y) || last is { } l && (at - l).Length < apart) continue;
                last = at;
                yield return (Text(s.Name, level), at.X, at.Y);
            }
        }
        foreach (var l in land.Lakes)
            if (l.Edge.Average(p => p.X) is var x && l.Edge.Average(p => p.Y) is var y && part.Contains(x, y)) yield return (Text(l.Name, l.Z), x, y);
    }

    /// <summary>A picture of the water in a part of the land, clear where it is dry.</summary>
    public Texture2D Water(GraphicsDevice device, Rect part)
    {
        const double step = 2;
        const int block = 16;                               // of points that are looked at one by one only where water is near
        int w = (int)Math.Ceiling((part.X1 - part.X0) / step), h = (int)Math.Ceiling((part.Y1 - part.Y0) / step);
        var colors = new Color[w * h];
        double Bank(double i, double j) => land.Shaped(part.X0 + (i + .5) * (part.X1 - part.X0) / w, part.Y1 - (j + .5) * (part.Y1 - part.Y0) / h).Bank;
        Parallel.For(0, (h + block - 1) / block, row =>
        {
            for (int i0 = 0; i0 < w; i0 += block)
            {
                if (Bank(i0 + block / 2, row * block + block / 2) > block * step) continue;
                for (int j = row * block; j < Math.Min(h, (row + 1) * block); j++)
                    for (int i = i0; i < Math.Min(w, i0 + block); i++) colors[j * w + i] = new Color(60, 130, 210) * (float)Math.Clamp(.5 - Bank(i, j) / step, 0, 1);
            }
        });
        var picture = new Texture2D(device, w, h);
        picture.SetData(colors);
        return picture;
    }

    public void Draw(SpriteBatch sprites, Texture2D dot, SpriteFont font, Func<double, double, Vector2> at, float scale, Rect part, Plan plan)
    {
        void Text(string s, Vector2 spot, Color back, Color front)
        {
            var half = font.MeasureString(s) / 2;
            spot = Vector2.Round(spot - half) + half;           // or a point gets lost between two pixels
            sprites.Draw(dot, new Rectangle((int)(spot.X - half.X) - 4, (int)(spot.Y - half.Y) - 1, (int)(half.X * 2) + 8, (int)(half.Y * 2) + 2), back);
            sprites.DrawString(font, s, spot - half, front);
        }
        // ---- the box, and as far as its slope reaches
        Color box = new(150, 20, 20), slope = new(190, 90, 0);
        Ring(0, box);
        Ring(town.Slope, slope);
        var level = town.Level;
        Text(FormattableString.Invariant($"level in land.txt: {town.Z:0.#} m, {level.X0 - town.At.X:0},{level.Y0 - town.At.Y:0} to {level.X1 - town.At.X:0},{level.Y1 - town.At.Y:0}"), at((level.X0 + level.X1) / 2, level.Y1), box, Color.White);
        Text(FormattableString.Invariant($"its slope ends, {town.Slope:0} m from there"), at((level.X0 + level.X1) / 2, level.Y1 + town.Slope), slope, Color.White);
        // ---- heights, in the coordinates of the town
        for (double y = Math.Ceiling((part.Y0 - plan.Y) / Apart) * Apart + plan.Y; y < part.Y1; y += Apart)
        {
            for (double x = Math.Ceiling((part.X0 - plan.X) / Apart) * Apart + plan.X; x < part.X1; x += Apart)
                if (At(x, y) is var (z, wet)) Text(FormattableString.Invariant($"{z:0.#}"), at(x, y), wet ? new(20, 60, 140) : new(255, 250, 225), wet ? Color.White : new(90, 50, 20));
            Text($"y {y - plan.Y:0}", new(34, at(0, y).Y - 24), Color.Black, Color.Yellow);
        }
        for (double x = Math.Ceiling((part.X0 - plan.X) / Apart) * Apart + plan.X; x < part.X1; x += Apart) Text($"x {x - plan.X:0}", new(at(x, 0).X, 54), Color.Black, Color.Yellow);
        foreach (var (text, x, y) in Waters(part.Grow(-60 / scale), Room)) Text(text, at(x, y), new(20, 60, 140), Color.White);

        // not on one of the numbers
        bool Room(double x, double y) => Math.Abs(Math.IEEERemainder(x - plan.X, Apart)) * scale > 75 || Math.Abs(Math.IEEERemainder(y - plan.Y, Apart)) * scale > 22;
        void Ring(double out_, Color c)
        {
            var b = town.Level;
            var points = new List<Vector2>();
            foreach (var (x, y, from) in new[] { (b.X1, b.Y1, 0), (b.X0, b.Y1, 90), (b.X0, b.Y0, 180), (b.X1, b.Y0, 270) })
                for (int a = 0; a <= 90; a += 5)
                {
                    var (sin, cos) = Math.SinCos((from + a) * Math.PI / 180);
                    points.Add(at(x + cos * out_, y + sin * out_));
                }
            points.Add(points[0]);
            for (int i = 0; i + 1 < points.Count; i++)
            {
                var way = points[i + 1] - points[i];
                float length = way.Length();
                if (length < .01f) continue;
                sprites.Draw(dot, points[i] + way / 2, null, c, MathF.Atan2(way.Y, way.X), new Vector2(.5f), new Vector2(length + 2, 5), SpriteEffects.None, 0);
            }
        }
    }
}
