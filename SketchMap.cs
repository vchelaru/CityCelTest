using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The streets of several plans side by side, all at one scale, north up. For the sketch command.</summary>
public static class SketchMap
{
    /// <summary>Facts: a few lines under the title. Lines: rivers and slopes. Places: a station, a shrine. Names: of the roads that arrive, where they do.</summary>
    public sealed record Cell(string Title, IReadOnlyList<string> Facts, Plan Plan, IReadOnlyList<(string Sort, IReadOnlyList<(double X, double Y)> Line)> Lines, IReadOnlyList<(string Name, double X, double Y)> Places, IReadOnlyList<(string Name, double X, double Y)> Names);

    const int Wide = 760, Head = 110, Edge = 34;                // px of a cell, of its text, and around its streets

    public static void Save(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, IReadOnlyList<Cell> cells, string path)
    {
        var boxes = cells.Select(c => c.Plan.Roads.SelectMany(r => new[] { r.At(r.A, 0), r.At((r.A + r.B) / 2, 0), r.At(r.B, 0) }.Concat(Along(r))).ToList()).Select(p => (X0: p.Min(q => q.X), Y0: p.Min(q => q.Y), X1: p.Max(q => q.X), Y1: p.Max(q => q.Y))).ToList();
        float scale = (float)Math.Min((Wide - 2 * Edge) / boxes.Max(b => b.X1 - b.X0), 1.6);
        int columns = Math.Min(cells.Count, cells.Count > 6 ? 4 : 3), high = Head + 2 * Edge + (int)(boxes.Max(b => b.Y1 - b.Y0) * scale);
        int w = columns * Wide, h = (cells.Count + columns - 1) / columns * high;
        using var target = new RenderTarget2D(device, w, h);
        using var dot = new Texture2D(device, 1, 1);
        dot.SetData(new[] { Color.White });
        device.SetRenderTarget(target);
        device.Clear(new Color(244, 240, 232));
        sprites.Begin();
        for (int i = 0; i < cells.Count; i++)
        {
            var (cell, box) = (cells[i], boxes[i]);
            var corner = new Vector2(i % columns * Wide, i / columns * high);
            Vector2 At((double X, double Y) p) => corner + new Vector2(Edge + (float)(p.X - box.X0) * scale, Head + Edge + (float)(box.Y1 - p.Y) * scale);
            void Line(IReadOnlyList<(double X, double Y)> line, Color color, float wide)
            {
                for (int k = 1; k < line.Count; k++)
                {
                    Vector2 a = At(line[k - 1]), b = At(line[k]);
                    // half a width more at both ends, or a bend shows a gap
                    float length = Vector2.Distance(a, b), more = wide / 3;
                    if (length > 0) sprites.Draw(dot, a - (b - a) / length * more, null, color, MathF.Atan2(b.Y - a.Y, b.X - a.X), new Vector2(0, .5f), new Vector2(length + 2 * more, wide), SpriteEffects.None, 0);
                }
            }
            void Text(string s, Vector2 at, float size, Color? back = null)
            {
                var room = font.MeasureString(s) * size;
                // inside of its own cell
                at.X = Math.Clamp(at.X, corner.X + 4, corner.X + Wide - room.X - 4);
                if (back is { } b) sprites.Draw(dot, new Rectangle((int)at.X - 4, (int)at.Y - 1, (int)room.X + 8, (int)room.Y + 2), b);
                sprites.DrawString(font, s, at, Color.Black, 0, Vector2.Zero, size, SpriteEffects.None, 0);
            }
            foreach (var (sort, line) in cell.Lines) Line(line, sort == "river" ? new(110, 170, 225) : new(160, 130, 90), sort == "river" ? 12 : 6);
            foreach (var r in cell.Plan.Roads.OrderBy(r => r.Half)) Line(Along(r), Of(r.Class), Math.Max((float)r.Half * 2 * scale, 3));
            foreach (var (name, x, y) in cell.Places)
            {
                var at = At((x, y));
                sprites.Draw(dot, new Rectangle((int)at.X - 8, (int)at.Y - 8, 16, 16), Color.Black);
                Text(name, at + new Vector2(12, -9), 1, Color.White * .85f);
            }
            foreach (var (name, x, y) in cell.Names) Text(name, At((x, y)) + new Vector2(-font.MeasureString(name).X / 2, y > (box.Y0 + box.Y1) / 2 ? -24 : 6), 1, Color.White * .85f);
            Text(cell.Title, corner + new Vector2(16, 8), 1.6f);
            for (int k = 0; k < cell.Facts.Count; k++) Text(cell.Facts[k], corner + new Vector2(16, 40 + k * 20), 1);
        }
        sprites.End();
        device.SetRenderTarget(null);
        using var f = File.Create(path);
        target.SaveAsPng(f, w, h);
    }

    static List<(double X, double Y)> Along(Road r) => [.. Enumerable.Range(0, (int)((r.B - r.A) / 5) + 1).Select(i => r.At(r.A + i * 5, 0)), r.At(r.B, 0)];

    static Color Of(string type) => type switch { "avenue" => new(196, 56, 42), "main" => new(222, 134, 42), "street" => new(45, 95, 145), "quiet" => new(95, 145, 90), _ => new(140, 110, 165) };
}
