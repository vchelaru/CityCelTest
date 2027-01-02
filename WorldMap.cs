using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Another player on a map. Place: in the world.</summary>
public readonly record struct OnMap(System.Numerics.Vector2 Place, float Heading, Color Color, string Name);

/// <summary>The map that M opens: the town around the car or the way to the closest one, and all the way out the whole land. MapHand moves and zooms it.</summary>
sealed class WorldMap
{
    /// <summary>The gamepad in use, for the names of its buttons.</summary>
    public PadKind Kind { get; set; }
    static readonly string[] PadKeys = Enum.GetValues<PadKind>().Select(k => $"Left stick: move     Right stick: zoom     A: set or remove your destination     {PadJump}B or {PadNames.Of("Back", k)}: close the map").ToArray();
    const string PadJump = "X: go there at once     ", MouseJump = "Double click: go there at once     ";
    /// <summary>Story Mode: nothing puts the car where the player points, so the keys don't offer it.</summary>
    public bool Story;
    bool _open, _byPad;
    public bool Open { get => _open; set { _open = value; if (!value) _shows = false; } }
    /// <summary>Opens or closes it. pad: with a gamepad.</summary>
    public void Toggle(bool pad) => (Open, _byPad) = (!Open, pad);
    /// <summary>Meters from left to right that it opens with, for pictures. 0: as always.</summary>
    public double Wide;
    bool _shows;                                     // it has a view

    /// <summary>What the player is asked to choose on it, as for a race: it stands at the top, and the keys below say how to choose and how to go back. Null: it is the map as ever.</summary>
    public string? Asks;
    /// <summary>Places that were chosen so, each with a flag and its name.</summary>
    public readonly List<(System.Numerics.Vector2 Place, string Name)> Flags = [];
    internal const string AskKeys = "Click: choose     Drag or W A S D: move     Wheel or + and -: zoom     Esc: back";
    static readonly string AskPadKeys = "Left stick: move     Right stick: zoom     A: choose     B: back";
    /// <summary>For tests: the line of keys at the bottom.</summary>
    internal string Keys => Asks != null ? Hand.Pad ? AskPadKeys : AskKeys : (Hand.Pad ? PadKeys[(int)Kind] : MapKeys) is var keys && Story ? keys.Replace(PadJump, "").Replace(MouseJump, "") : keys;
    const string MapKeys = "Click: set or remove your destination     " + MouseJump + "Drag or W A S D: move     Wheel or + and -: zoom     M: close the map";

    public readonly MapHand Hand = new();
    public MapView Now => Hand.View;
    /// <summary>What a click or the ring can choose, as it was drawn last.</summary>
    public IReadOnlyList<MapTarget> Targets { get; private set; } = [];

    RenderTarget2D? _picture;                        // the whole land without names and car
    MapDetail? _detail;                              // the part in view
    MapStreet[] _streets = [];
    Texture2D? _arrow, _white;
    RouteLine? _route;
    Region[]? _drawn;                                // what is on the picture in full. Of the others, only the roads of their plans
    MapWater? _water;                                // of the first of them
    MapView _view;                                   // of the picture
    Point _size, _window;                            // of the window that the picture and the view were made for

    MapLabels? _labels;
    MapView _labeled;                                // the view that the labels were made for
    Sight[] _places = [];
    (Vector2 Place, string Name)? _goal;             // that the labels were made for
    readonly Dictionary<string, Texture2D> _signs = new();

    /// <summary>Gives the map its view when it was just opened, or when the window changed. Before anything asks for a place on it.</summary>
    public void Look(IWorldSource source, Around around, Point window, Vector2 car)
    {
        if (_shows && window == _window) return;
        var whole = Whole(source, around, window);
        if (_shows) Hand.Resize(whole, window.X, window.Y);
        else
        {
            var view = MapLabels.Opening(around.Regions.SelectMany(r => r.Built.Region.Hubs.Zip(r.Built.Region.Plan.Hubs, MapSights.Around)).ToArray(), whole, car.ToNumerics(), window.X, window.Y);
            if (Wide > 0) view = new MapView(car.X - Wide / 2, car.Y + Wide / 2 * window.Y / window.X, window.X / Wide).Within(whole, window.X, window.Y);
            Hand.Open(view, whole, window.X, window.Y, _byPad);
        }
        (_shows, _window) = (true, window);
    }

    static MapView Whole(IWorldSource source, Around around, Point window)
    {
        if (source.Regions.Count == 1) return MapLabels.View(around.Regions[0].Built.Region, window.X, window.Y);
        var all = source.Regions.Select(r => r.Land).Aggregate((a, b) => new(Math.Min(a.X0, b.X0), Math.Min(a.Y0, b.Y0), Math.Max(a.X1, b.X1), Math.Max(a.Y1, b.Y1)));
        return MapLabels.View(all, window.X, window.Y);
    }

    public void Draw(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, Texture2D dot, IWorldSource source, Around around, Vector2 car, float heading, (Vector2 Place, string Name)? goal = null, Traffic.Route? route = null, IReadOnlyList<OnMap>? others = null, IEnumerable<Sight>? places = null, System.Numerics.Vector2? destination = null, bool wait = false, Action? into = null, Matrix? fromWindow = null)
    {
        var window = new Point(device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        var there = around.Regions.Select(r => r.Built.Region).ToArray();
        float unit = MapLabels.Unit(window.X, window.Y);
        Look(source, around, window, car);
        var now = Now;
        if (there.Length > 0 && (_water?.Region != there[0] || _water.Hills != around.Hills)) _water = new(there[0], around.Hills);
        bool other = _drawn == null || !there.SequenceEqual(_drawn) || _size != window;
        if (other)
        {
            _view = Whole(source, around, window);
            _picture?.Dispose();
            int fine = Math.Max(window.X, window.Y) <= 2560 ? 2 : 1;            // drawn larger, so that thin roads are smooth
            _picture = new RenderTarget2D(device, window.X * fine, window.Y * fine);
            var view = _view with { Scale = _view.Scale * fine };
            using var land = Land(device, source, around, window);
            CityMap.Paint(device, sprites, dot, source.Regions.Select((r, i) => (r, i)).Where(r => around.Regions.All(b => b.Index != r.i)).SelectMany(r => CityMap.Shapes(r.r.Plan)).Concat(there.SelectMany(CityMap.Shapes)), _picture, view, land);
            sprites.Begin();
            if (land != null) MapRelief.Rivers(Stroke, there[0].Plan.Land!.Land, view, unit * fine, _water!);
            Ways(Stroke, there, view, unit * fine, new(_picture.Width, _picture.Height));
            sprites.End();
            device.SetRenderTarget(null);
            foreach (var sign in _signs.Values) sign.Dispose();
            _signs.Clear();
            _streets = there.SelectMany(MapStreet.In).OrderByDescending(s => s.Half).ToArray();
        }
        bool close = now.Scale > _view.Scale * 1.6 && there.Length == 1;             // the picture of the whole land is twice as fine as the window
        if (close)
        {
            _detail ??= new MapDetail(device);
            if (wait) _detail.Finish(now, window, around.Maps, _water!, unit);
            else _detail.Prepare(now, window, Hand.Moves, around.Maps, _water!, unit);
        }
        var spots = places?.ToArray() ?? [];
        // the names keep their places while the map moves a little, and find new ones when it has moved more or stands still
        double by = now.Scale / _labeled.Scale;
        if (other || goal != _goal || !spots.SequenceEqual(_places) || now != _labeled && (!Hand.Moves || by is < .88 or > 1.14 || Vector2.Distance(now.ToPicture(_labeled.X0, _labeled.Y1), Vector2.Zero) > 90 * unit))
        {
            _labels = new MapLabels(there, now, window.X, window.Y, s => font.MeasureString(Plain(s)).ToNumerics(), goal is { } g ? (g.Place.ToNumerics(), g.Name) : null, spots, _streets, car.ToNumerics());
            (_drawn, _size, _goal, _places, _labeled) = (there, window, goal, spots, now);
        }
        Box On(Box b) => _labeled.ToLand(b.Middle) is var p ? Box.At(now.ToPicture(p.X, p.Y), b.Size) : b;
        var targets = _labels!.Signs.Select(s => new MapTarget(On(s.At).Middle, new((float)s.Sight.X, (float)s.Sight.Y), s.Sight.Name)).ToList();
        if (goal is { } aim) targets.Insert(0, new(now.ToPicture(aim.Place.X, aim.Place.Y), aim.Place.ToNumerics(), aim.Name));
        if (destination is { } own) targets.Add(new(now.ToPicture(own.X, own.Y), own, "Destination"));
        Targets = targets;

        into?.Invoke();                                                         // after the pictures that are made above, each of which is drawn into by itself
        sprites.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: fromWindow);
        sprites.Draw(_picture, (Vector2)now.ToPicture(_view.X0, _view.Y1), null, Color.White, 0, Vector2.Zero, (float)(now.Scale / _view.Scale * window.X / _picture!.Width), SpriteEffects.None, 0);
        if (close) _detail!.Draw(sprites, now, there[0]);
        sprites.End();
        if (route != null) (_route ??= new RouteLine(device)).Draw(route, now, 8 * unit, window);
        sprites.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: fromWindow);
        foreach (var (sight, was) in _labels.Signs)
        {
            var at = On(was);
            sprites.Draw(Sign(device, sight.Kind, (int)at.Size.X), new Vector2(MathF.Round(at.X0), MathF.Round(at.Y0)), Color.White);
        }
        if (goal is var (place, _))
            for (int i = 0; i < 2; i++) sprites.Draw(dot, now.ToPicture(place.X, place.Y), null, i == 0 ? Ink : new Color(244, 136, 44), MathHelper.PiOver4, new Vector2(.5f), (i == 0 ? 22 : 14) * unit, SpriteEffects.None, 0);
        foreach (var name in _labels.Names)
        {
            var text = Plain(name.Text);
            var at = On(name.At);
            Vector2 middle = at.Middle, half = font.MeasureString(text) / 2;
            // on whole pixels, or the letters are blurred
            if (name.Angle == 0) middle = new(MathF.Round(middle.X - half.X * name.Size) + half.X * name.Size, MathF.Round(middle.Y - half.Y * name.Size) + half.Y * name.Size);
            if (name.Style is MapLabels.Style.Town or MapLabels.Style.Goal) sprites.Draw(dot, new Rectangle((int)at.X0, (int)at.Y0, (int)at.Size.X, (int)at.Size.Y), Color.Black);
            else for (int i = 0; i < 8; i++) sprites.DrawString(font, text, middle + new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4)) * 2 * unit, Ink, name.Angle, half, name.Size, SpriteEffects.None, 0);
            sprites.DrawString(font, text, middle, Color.White, name.Angle, half, name.Size, SpriteEffects.None, 0);
        }
        if (destination is { } to) Flag(now.ToPicture(to.X, to.Y));
        foreach (var (where, called) in Flags)
        {
            var foot = now.ToPicture(where.X, where.Y);
            Flag(foot);
            var from = new Vector2(MathF.Round(foot.X + 26 * unit), MathF.Round(foot.Y - (FlagHigh + 2) * unit));
            sprites.Draw(dot, new Rectangle((int)from.X, (int)from.Y, (int)(font.MeasureString(called).X * unit + 10 * unit), (int)(19 * unit)), Ink);
            sprites.DrawString(font, called, from + new Vector2(5, 1) * unit, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        }
        if (Asks is { } asks)
        {
            float big = 1.8f * unit;
            var all = font.MeasureString(asks) * big;
            var top = new Vector2(MathF.Round((window.X - all.X) / 2), MathF.Round(104 * unit));
            sprites.Draw(dot, new Rectangle((int)(top.X - 14 * unit), (int)(top.Y - 6 * unit), (int)(all.X + 28 * unit), (int)(all.Y + 12 * unit)), Ink);
            sprites.DrawString(font, asks, top, Color.White, 0, Vector2.Zero, big, SpriteEffects.None, 0);
        }
        _arrow ??= Arrow(device);
        foreach (var o in others ?? [])
        {
            var at = now.ToPicture(o.Place.X, o.Place.Y);
            var half = font.MeasureString(o.Name) * unit / 2;
            sprites.Draw(_white ??= Arrow(device, Color.White), at, null, o.Color, -o.Heading, new Vector2(_arrow.Width / 2f), 30 * unit / _arrow.Width, SpriteEffects.None, 0);
            var from = new Vector2(at.X - half.X, at.Y + 14 * unit);
            for (int i = 0; i < 8; i++) sprites.DrawString(font, o.Name, from + new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4)) * 2 * unit, Ink, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
            sprites.DrawString(font, o.Name, from, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        }
        sprites.Draw(_arrow, now.ToPicture(car.X, car.Y), null, Color.White, -heading, new Vector2(_arrow.Width / 2f), 30 * unit / _arrow.Width, SpriteEffects.None, 0);
        if (Hand.Pad || Hand.On != null) Circle(sprites, dot, font, unit, window, _labels.Signs.Select(s => On(s.At)).Concat(_labels.Names.Select(n => On(n.At))).ToList());
        // below the land
        int below = (int)MapLabels.Free(window.X, window.Y).Y1;
        sprites.Draw(dot, new Rectangle(0, below, window.X, window.Y - below), Color.Black);
        string keys = Keys;
        var wide = font.MeasureString(keys);
        float size = Math.Min(1.1f * unit, (window.X - 16) / wide.X);
        sprites.DrawString(font, keys, new Vector2((window.X - wide.X * size) / 2, (below + window.Y - wide.Y * size) / 2), Color.White, 0, Vector2.Zero, size, SpriteEffects.None, 0);
        sprites.End();

        // on its pole, whose foot is the place
        void Flag(Vector2 at)
        {
            at = new(MathF.Round(at.X), MathF.Round(at.Y));
            void Bar(float x, float y, float wide, float high, Color color) => sprites.Draw(dot, at + new Vector2(x, y) * unit, null, color, 0, Vector2.Zero, new Vector2(wide, high) * unit, SpriteEffects.None, 0);
            Bar(-3.5f, -FlagHigh - 2, 7, FlagHigh + 4, Ink);
            Bar(-3.5f, -FlagHigh - 2, 27, 19, Ink);
            Bar(-1.5f, -FlagHigh, 3, FlagHigh, Color.White);
            Bar(1.5f, -FlagHigh, 20, 15, new Color(236, 0, 140));                    // as the line
        }
        void Stroke(Vector2 a, Vector2 b, float wide, Color color) =>
            sprites.Draw(dot, (a + b) / 2, null, color, MathF.Atan2(b.Y - a.Y, b.X - a.X), new Vector2(.5f), new Vector2(Vector2.Distance(a, b), wide), SpriteEffects.None, 0);
    }

    const float FlagHigh = 32;

    /// <summary>Whether a pixel is on the flag of the destination, which stands at another one.</summary>
    public static bool OnFlag(System.Numerics.Vector2 foot, System.Numerics.Vector2 pixel, Point window)
    {
        var off = (pixel - foot) / MapLabels.Unit(window.X, window.Y);
        return off.X is > -10 and < 26 && off.Y is > -FlagHigh - 4 and < 10;
    }

    /// <summary>The ring of a gamepad, as the circles on the ground that open a place. On something it is larger and says what that is called. Under the mouse a sign says it without a ring.</summary>
    void Circle(SpriteBatch sprites, Texture2D dot, SpriteFont font, float unit, Point window, List<Box> labels)
    {
        const int sides = 48;
        Vector2 middle = Hand.Pad ? Hand.Ring : Hand.On!.Value.At;
        float radius = (!Hand.Pad ? 16 : Hand.On == null ? 20 : 27) * unit;
        if (Hand.Pad) foreach (var (wide, color) in new[] { (9f, Ink), (4.5f, new Color(255, 150, 40)) })
            for (int i = 0; i < sides; i++)
            {
                float a = i * MathF.Tau / sides;
                sprites.Draw(dot, middle + radius * new Vector2(MathF.Cos(a), MathF.Sin(a)), null, color, a, new Vector2(.5f), new Vector2(wide * unit, radius * MathF.Tau / sides * 1.2f), SpriteEffects.None, 0);
            }
        if (Hand.On is not { } on) return;
        var text = Plain(on.Name);
        var size = font.MeasureString(text) * 1.1f * unit;
        // above, below, or beside the ring: where it covers the fewest signs and names
        float up = size.Y / 2 + radius + 12 * unit, aside = size.X / 2 + radius + 14 * unit;
        var free = MapLabels.Free(window.X, window.Y);
        var from = new Vector2[] { new(0, -up), new(0, up), new(aside, 0), new(-aside, 0) }.Select(by => Vector2.Clamp(middle + by, new Vector2(free.X0, free.Y0) + size / 2 + new Vector2(8 * unit), new Vector2(free.X1, free.Y1) - size / 2 - new Vector2(8 * unit)))
            .MinBy(at => labels.Count(l => l.Overlaps(Around(at, size + new Vector2(12, 4) * unit))) + (Around(at, size).Overlaps(Around(middle, new(2 * radius))) ? 100 : 0)) - size / 2;
        static Box Around(Vector2 at, Vector2 size) => Box.At(at.ToNumerics(), size.ToNumerics());
        from = new(MathF.Round(from.X), MathF.Round(from.Y));
        sprites.Draw(dot, new Rectangle((int)(from.X - 6 * unit), (int)(from.Y - 2 * unit), (int)(size.X + 12 * unit), (int)(size.Y + 4 * unit)), Ink);
        sprites.DrawString(font, text, from, new Color(255, 190, 90), 0, Vector2.Zero, 1.1f * unit, SpriteEffects.None, 0);
    }

    /// <summary>The ground of the only region. Null where it is level, or not there yet.</summary>
    Texture2D? Land(GraphicsDevice device, IWorldSource source, Around around, Point window)
    {
        if (source.Regions.Count > 1 || around.Hills is not { } hills) return null;
        var size = MapRelief.Size(window);
        var land = new Texture2D(device, size.X, size.Y);
        land.SetData(MapRelief.Paint(hills, _view with { Scale = _view.Scale * size.Y / window.Y }, size, _water));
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

    /// <summary>The roads over the land and its railways, each over what it runs over.</summary>
    public static void Ways(Action<Vector2, Vector2, float, Color> stroke, IReadOnlyList<Region> regions, MapView view, float unit, Point size)
    {
        Rails(stroke, regions, view, unit, size, false);
        Roads(stroke, regions.SelectMany(r => r.Freeways).ToArray(), view, unit, size);
        Rails(stroke, regions, view, unit, size, true);
    }

    /// <summary>The railways over the land, two tracks twice as wide as one, and dashes in a tunnel. over: only where they cross a road on it or above it.</summary>
    static void Rails(Action<Vector2, Vector2, float, Color> stroke, IReadOnlyList<Region> regions, MapView view, float unit, Point size, bool over)
    {
        float Wide(double half) => Math.Max((float)(half / Railway.Half) * 2 * unit, (float)((half + .8) * 2 * view.Scale));
        // from far away through the towns too, where their own rails are too thin to see
        bool far = Wide(Railway.Half) > (Railway.Half + .8) * 2 * view.Scale;
        double step = Math.Max(2 * unit / view.Scale, 3);
        foreach (var region in regions)
            foreach (var rail in region.Rails)
                foreach (var (from, to) in far ? [(0, rail.Length)] : region.Open(rail))
                {
                    int n = Math.Max((int)Math.Ceiling((to - from) / step), 1);
                    for (int i = 0; i < n; i++)
                    {
                        double a = from + (to - from) * i / n, b = from + (to - from) * (i + 1) / n, s = (a + b) / 2;
                        Vector2 p = On(a), q = On(b);
                        float wide = Wide(rail.Bed.HalfAt(s)), off = Math.Max(Math.Max(-q.X, q.X - size.X), Math.Max(-q.Y, q.Y - size.Y)) - wide;
                        if (off > step * view.Scale) { i += (int)(off / (step * view.Scale)) - 1; continue; }       // it can't be back in the picture sooner
                        // as wide as the map draws the road, which from far away is more than it is
                        if (p == q || over && !rail.OverRoad(s, 4 * unit / view.Scale) || rail.Over.Kind(s) == "tunnel" && i % 4 > 1) continue;
                        var past = Vector2.Normalize(q - p) * Math.Max(.6f * unit, wide * .05f);
                        stroke(p - past, q + past, wide, CityMap.Rails);
                    }
                    Vector2 On(double s) => rail.Line.At(s) is var (x, y) ? view.ToPicture(x, y) : default;
                }
    }

    /// <summary>The roads between the towns, wide enough to follow from far above, and their tunnels as on a road map: pale, with broken edges, between two mouths.</summary>
    /// <summary>From close by a road is as wide as it is. stroke: draws a line of a width in pixels. size: of the picture.</summary>
    public static void Roads(Action<Vector2, Vector2, float, Color> stroke, IReadOnlyList<Freeway> roads, MapView view, float unit, Point size)
    {
        float Wide(Freeway f) => Math.Max((1.55f + (float)f.Half * .218f) * unit, (float)((f.Half * 2 + 2) * view.Scale));         // 2.6 with one lane each way, 3.6 for a freeway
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
            double step = Math.Max(2 * unit / view.Scale, 3);
            int n = Math.Max((int)Math.Ceiling((to - from) / step), 1);
            var a = On(f, from);
            for (int i = 1; i <= n; i++)
            {
                var b = On(f, from + (to - from) * i / n);
                Stroke(a, b, wide, color, n > 1 ? .6f * unit : 0);
                a = b;
                float off = Math.Max(Math.Max(-b.X, b.X - size.X), Math.Max(-b.Y, b.Y - size.Y)) - wide;
                if (off <= step * view.Scale) continue;
                i += (int)(off / (step * view.Scale));                              // it can't be back in the picture sooner
                a = On(f, from + (to - from) * Math.Min(i, n) / n);
            }
        }
        // more: at least so much longer at both ends, so that no gap opens in a bend
        void Stroke(Vector2 a, Vector2 b, float wide, Color color, float more = 0)
        {
            var past = a == b || more == 0 ? default : Vector2.Normalize(b - a) * Math.Max(more, wide * .05f);
            stroke(a - past, b + past, wide, color);
        }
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
