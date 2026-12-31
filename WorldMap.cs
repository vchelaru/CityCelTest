using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Another player on a map. Place: in the world.</summary>
public readonly record struct OnMap(System.Numerics.Vector2 Place, float Heading, Color Color, string Name);

/// <summary>The map that M opens: the whole land in the whole window, with the names of the hubs and the car.</summary>
sealed class WorldMap
{
    public bool Open;
    RenderTarget2D? _picture;                        // without names and car
    Texture2D? _arrow, _white;
    RouteLine? _route;
    Region[]? _drawn;                                // what is on the picture in full. Of the others, only the roads of their plans
    MapView _view;
    Point _size;                                     // of the window it was made for

    MapLabels? _labels;
    (Vector2 Place, string Name)? _goal;             // that the labels were made for
    readonly Dictionary<string, Texture2D> _signs = new();

    public static MapView View(IWorldSource source, Around around, Point window)
    {
        if (source.Regions.Count == 1) return MapLabels.View(around.Regions[0].Built.Region, window.X, window.Y);
        var all = source.Regions.Select(r => r.Land).Aggregate((a, b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1)));
        return MapLabels.View(all, window.X, window.Y);
    }

    public void Draw(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, Texture2D dot, IWorldSource source, Around around, Vector2 car, float heading, (Vector2 Place, string Name)? goal = null, Traffic.Route? route = null, IReadOnlyList<OnMap>? others = null)
    {
        var window = new Point(device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        var there = around.Regions.Select(r => r.Built.Region).ToArray();
        float unit = MapLabels.Unit(window.X, window.Y);
        bool other = _drawn == null || !there.SequenceEqual(_drawn) || _size != window;
        if (other)
        {
            _view = View(source, around, window);
            _picture?.Dispose();
            int fine = Math.Max(window.X, window.Y) <= 2560 ? 2 : 1;            // drawn larger, so that thin roads are smooth
            _picture = new RenderTarget2D(device, window.X * fine, window.Y * fine);
            var view = _view with { Scale = _view.Scale * fine };
            using var land = Land(device, source, around, window);
            CityMap.Paint(device, sprites, dot, source.Regions.Select((r, i) => (r, i)).Where(r => around.Regions.All(b => b.Index != r.i)).SelectMany(r => CityMap.Shapes(r.r.Plan)).Concat(there.SelectMany(CityMap.Shapes)), _picture, view, land);
            sprites.Begin();
            if (land != null) MapRelief.Rivers(sprites, dot, there[0].Plan.Land!.Land, view, unit * fine);
            Roads(sprites, dot, there.SelectMany(r => r.Freeways).ToArray(), view, unit * fine);
            sprites.End();
            device.SetRenderTarget(null);
            foreach (var sign in _signs.Values) sign.Dispose();
            _signs.Clear();
        }
        if (other || goal != _goal)
        {
            _labels = new MapLabels(there, _view, window.X, window.Y, s => font.MeasureString(Plain(s)).ToNumerics(), goal is { } g ? (g.Place.ToNumerics(), g.Name) : null);
            (_drawn, _size, _goal) = (there, window, goal);
        }
        sprites.Begin(samplerState: SamplerState.LinearClamp);
        sprites.Draw(_picture, new Rectangle(Point.Zero, window), Color.White);
        sprites.End();
        if (route != null) (_route ??= new RouteLine(device)).Draw(route, _view, 8 * unit);
        sprites.Begin(samplerState: SamplerState.LinearClamp);
        foreach (var (sight, at) in _labels!.Signs) sprites.Draw(Sign(device, sight.Kind, (int)at.Size.X), new Vector2(MathF.Round(at.X0), MathF.Round(at.Y0)), Color.White);
        if (goal is var (place, _))
            for (int i = 0; i < 2; i++) sprites.Draw(dot, _view.ToPicture(place.X, place.Y), null, i == 0 ? Ink : new Color(244, 136, 44), MathHelper.PiOver4, new Vector2(.5f), (i == 0 ? 22 : 14) * unit, SpriteEffects.None, 0);
        foreach (var name in _labels.Names)
        {
            var text = Plain(name.Text);
            Vector2 from = name.At.Middle, half = font.MeasureString(text) * name.Size / 2;
            from = new(MathF.Round(from.X - half.X), MathF.Round(from.Y - half.Y));
            if (name.Style != MapLabels.Style.Sight) sprites.Draw(dot, new Rectangle((int)name.At.X0, (int)name.At.Y0, (int)name.At.Size.X, (int)name.At.Size.Y), Color.Black);
            else for (int i = 0; i < 8; i++) sprites.DrawString(font, text, from + new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4)) * 2 * unit, Ink, 0, Vector2.Zero, name.Size, SpriteEffects.None, 0);
            sprites.DrawString(font, text, from, Color.White, 0, Vector2.Zero, name.Size, SpriteEffects.None, 0);
        }
        _arrow ??= Arrow(device);
        foreach (var o in others ?? [])
        {
            var at = _view.ToPicture(o.Place.X, o.Place.Y);
            var half = font.MeasureString(o.Name) * unit / 2;
            sprites.Draw(_white ??= Arrow(device, Color.White), at, null, o.Color, -o.Heading, new Vector2(_arrow.Width / 2f), 30 * unit / _arrow.Width, SpriteEffects.None, 0);
            var from = new Vector2(at.X - half.X, at.Y + 14 * unit);
            for (int i = 0; i < 8; i++) sprites.DrawString(font, o.Name, from + new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4)) * 2 * unit, Ink, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
            sprites.DrawString(font, o.Name, from, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        }
        sprites.Draw(_arrow, _view.ToPicture(car.X, car.Y), null, Color.White, -heading, new Vector2(_arrow.Width / 2f), 30 * unit / _arrow.Width, SpriteEffects.None, 0);
        // below the land
        int below = (int)MapLabels.Free(window.X, window.Y).Y1;
        sprites.Draw(dot, new Rectangle(0, below, window.X, window.Y - below), Color.Black);
        const string keys = "Click: put the car on the nearest road     M: close the map";
        var wide = font.MeasureString(keys);
        float size = Math.Min(1.1f * unit, (window.X - 16) / wide.X);
        sprites.DrawString(font, keys, new Vector2((window.X - wide.X * size) / 2, (below + window.Y - wide.Y * size) / 2), Color.White, 0, Vector2.Zero, size, SpriteEffects.None, 0);
        sprites.End();
    }

    /// <summary>The ground of the only region. Null where it is level, or not there yet.</summary>
    Texture2D? Land(GraphicsDevice device, IWorldSource source, Around around, Point window)
    {
        if (source.Regions.Count > 1 || around.Hills is not { } hills) return null;
        var size = MapRelief.Size(window);
        var land = new Texture2D(device, size.X, size.Y);
        land.SetData(MapRelief.Paint(hills, _view with { Scale = _view.Scale * size.Y / window.Y }, size));
        return land;
    }

    /// <summary>The font has only these letters.</summary>
    static string Plain(string s) => new(s.Select(c => c is >= ' ' and <= '~' ? c : '?').ToArray());

    Texture2D Sign(GraphicsDevice device, string kind, int size)
    {
        if (_signs.TryGetValue(kind, out var known)) return known;
        var sign = new Texture2D(device, size, size);
        sign.SetData(MapSigns.Paint(kind, size).Select(p => new Color(p.X, p.Y, p.Z, p.W)).ToArray());
        return _signs[kind] = sign;
    }

    /// <summary>The roads between the towns, wide enough to follow from far above, and their tunnels as on a road map: pale, with broken edges, between two mouths.</summary>
    static void Roads(SpriteBatch sprites, Texture2D dot, Freeway[] roads, MapView view, float unit)
    {
        float Wide(Freeway f) => (1.55f + (float)f.Half * .218f) * unit;         // 2.6 with one lane each way, 3.6 for a freeway
        var tunnels = roads.SelectMany(f => MapSights.Parts(f, "tunnel").Select(t => (Road: f, t.From, t.To))).ToArray();
        foreach (bool edge in new[] { true, false })
            foreach (var f in roads) Line(f, 0, f.Line.Length, Wide(f) + (edge ? 2.6f * unit : 0), edge ? Ink : f.Narrow ? Color.White : new Color(255, 214, 92));
        foreach (var f in roads)
            foreach (var (from, to) in MapSights.LongBridges(f)) Line(f, from, to, Wide(f), new Color(240, 84, 68));
        foreach (var (f, from, to) in tunnels)
        {
            float wide = Wide(f) + 4.6f * unit;
            Line(f, from, to, wide + 2 * unit, CityMap.Grass);
            double dash = 5 * unit / view.Scale;
            int n = Math.Max((int)Math.Round((to - from) / dash), 1) * 2 + 1;     // begins and ends with a dash
            for (int i = 0; i < n; i += 2) Line(f, from + (to - from) * i / n, from + (to - from) * (i + 1) / n, wide, Ink);
            Line(f, from, to, wide - 3.6f * unit, new Color(206, 226, 214));
            foreach (var (s, way) in new[] { (from, -1), (to, 1) })
            {
                var at = On(f, s);
                var d = f.Line.Way(s);
                Vector2 along = new Vector2((float)d.X, -(float)d.Y) * way, across = new(-along.Y, along.X);
                foreach (int side in new[] { -1, 1 })
                {
                    var corner = at + across * side * (wide / 2 + 1 * unit);
                    Stroke(at, corner, 2.6f * unit, Ink);
                    Stroke(corner, corner + (along + across * side) * 3.5f * unit, 2.6f * unit, Ink);
                }
            }
        }

        Vector2 On(Freeway f, double s) => f.Line.At(s) is var (x, y) ? view.ToPicture(x, y) : default;
        void Line(Freeway f, double from, double to, float wide, Color color)
        {
            int n = Math.Max((int)Math.Ceiling((to - from) * view.Scale / (2 * unit)), 1);
            var a = On(f, from);
            for (int i = 1; i <= n; i++)
            {
                var b = On(f, from + (to - from) * i / n);
                Stroke(a, b, wide, color, n > 1 ? .6f * unit : 0);
                a = b;
            }
        }
        // more: so much longer at both ends, so that no gap opens in a bend
        void Stroke(Vector2 a, Vector2 b, float wide, Color color, float more = 0) =>
            sprites.Draw(dot, (a + b) / 2, null, color, MathF.Atan2(b.Y - a.Y, b.X - a.X), new Vector2(.5f), new Vector2(Vector2.Distance(a, b) + 2 * more, wide), SpriteEffects.None, 0);
    }

    public static readonly Color Ink = new(26, 28, 44), Yellow = new(255, 220, 40);

    /// <summary>A yellow arrowhead with a dark edge that points right.</summary>
    public static Texture2D Arrow(GraphicsDevice device, Color? color = null)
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
                if (Inside(x, y, 0)) sum += (Inside(x, y, 5) ? color ?? Yellow : Ink).ToVector4();
            }
            pixels[i] = new Color(sum / (parts * parts));
        }
        var arrow = new Texture2D(device, size, size);
        arrow.SetData(pixels);
        return arrow;
    }
}
