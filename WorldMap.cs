using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The map that M opens: the whole land in the whole window, with the names of the hubs and the car.</summary>
sealed class WorldMap
{
    public bool Open;
    RenderTarget2D? _picture;                        // without names and car
    Texture2D? _arrow;
    Region[]? _drawn;                                // what is on the picture in full. Of the others, only the roads of their plans
    Point _size;                                     // of the window it was made for

    public static MapView View(IWorldSource source, Around around, Point window)
    {
        if (source.Regions.Count == 1) return MapView.Fit(MapView.Around(around.Regions[0].Built.Region), window.X, window.Y);
        var all = source.Regions.Select(r => r.Land).Aggregate((a, b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1)));
        return MapView.Fit(all, window.X, window.Y);
    }

    public void Draw(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, Texture2D dot, IWorldSource source, Around around, Vector2 car, float heading, (Vector2 Place, string Name)? goal = null)
    {
        var window = new Point(device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        var there = around.Regions.Select(r => r.Built.Region).ToArray();
        if (_drawn == null || !there.SequenceEqual(_drawn) || _size != window)
        {
            _picture?.Dispose();
            int fine = Math.Max(window.X, window.Y) <= 2560 ? 2 : 1;            // drawn larger, so that thin roads are smooth
            _picture = new RenderTarget2D(device, window.X * fine, window.Y * fine);
            CityMap.Paint(device, sprites, dot, source.Regions.Select((r, i) => (r, i)).Where(r => around.Regions.All(b => b.Index != r.i)).SelectMany(r => CityMap.Shapes(r.r.Plan)).Concat(there.SelectMany(CityMap.Shapes)), _picture, View(source, around, _picture.Bounds.Size));
            device.SetRenderTarget(null);
            (_drawn, _size) = (there, window);
        }
        var view = View(source, around, window);
        float unit = Math.Min(window.X / 1280f, window.Y / 720f);
        sprites.Begin(samplerState: SamplerState.LinearClamp);
        sprites.Draw(_picture, new Rectangle(Point.Zero, window), Color.White);
        foreach (var region in there)
        for (int i = 0; i < region.Hubs.Count; i++)
        {
            var b = region.Hubs[i].Bounds;
            Text(region.Plan.Hubs[i].Name, (Vector2)view.ToPicture((b.X0 + b.X1) / 2, b.Y0) + new Vector2(0, 16 * unit), 1.3f * unit);
        }
        Text("Click: put the car on the nearest road     M: close the map", new(window.X / 2f, window.Y - 20 * unit), 1.1f * unit);
        if (goal is var (place, name))
        {
            var at = (Vector2)view.ToPicture(place.X, place.Y);
            for (int i = 0; i < 2; i++) sprites.Draw(dot, at, null, i == 0 ? new Color(26, 28, 44) : new Color(244, 136, 44), MathHelper.PiOver4, new Vector2(.5f), (i == 0 ? 22 : 14) * unit, SpriteEffects.None, 0);
            Text(new string(name.Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray()), at + new Vector2(0, 26 * unit), 1.1f * unit);
        }
        _arrow ??= Arrow(device);
        sprites.Draw(_arrow, view.ToPicture(car.X, car.Y), null, Color.White, -heading, new Vector2(_arrow.Width / 2f), 30 * unit / _arrow.Width, SpriteEffects.None, 0);
        sprites.End();

        void Text(string s, Vector2 at, float size)
        {
            var half = font.MeasureString(s) * size / 2;
            sprites.Draw(dot, new Rectangle((int)(at.X - half.X - 5 * unit), (int)(at.Y - half.Y - 2 * unit), (int)(half.X * 2 + 10 * unit), (int)(half.Y * 2 + 4 * unit)), Color.Black);
            sprites.DrawString(font, s, at - half, Color.White, 0, Vector2.Zero, size, SpriteEffects.None, 0);
        }
    }

    /// <summary>A yellow arrowhead with a dark edge that points right.</summary>
    public static Texture2D Arrow(GraphicsDevice device)
    {
        const int size = 64, parts = 4;
        // inside when it is behind the side that runs back from the tip, and ahead of the notch at the back
        static bool Inside(float x, float y, float edge)
        {
            y = Math.Abs(y);
            return Vector2.Dot(new Vector2(x - 28, y), Vector2.Normalize(new(1, 2.4f))) < -edge && Vector2.Dot(new Vector2(x + 14, y), Vector2.Normalize(new(-1, -.6f))) < -edge;
        }
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            var sum = Vector4.Zero;
            for (int k = 0; k < parts * parts; k++)
            {
                float x = i % size + (k % parts + .5f) / parts - size / 2, y = i / size + (k / parts + .5f) / parts - size / 2;
                if (Inside(x, y, 0)) sum += (Inside(x, y, 5) ? new Color(255, 220, 40) : new Color(26, 28, 44)).ToVector4();
            }
            pixels[i] = new Color(sum / (parts * parts));
        }
        var arrow = new Texture2D(device, size, size);
        arrow.SetData(pixels);
        return arrow;
    }
}
