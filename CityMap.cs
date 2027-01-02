using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Traffic;

namespace CityCelTest;

/// <summary>A labeled picture of the layout from above, north up. Needs no 3D pieces.</summary>
public static class CityMap
{
    public static void Save(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, Plan plan, Layout layout, Layout around, string path, Network? lanes = null, TownGround? ground = null)
    {
        var land = layout.Bounds.Grow(4);
        foreach (var r in Reach(layout))
            land = new(Math.Min(land.X0, r.X0 - 4), Math.Min(land.Y0, r.Y0 - 4), Math.Max(land.X1, r.X1 + 4), Math.Max(land.Y1, r.Y1 + 4));
        if (ground != null) land = land.Grow(TownGround.Around);
        float scale = Math.Min(7, (ground != null ? TownGround.Size : 8000) / (float)Math.Max(land.X1 - land.X0, land.Y1 - land.Y0));      // no graphics card takes a much larger picture
        int w = (int)((land.X1 - land.X0) * scale), h = (int)((land.Y1 - land.Y0) * scale) + 40;
        using var target = new RenderTarget2D(device, w, h);
        using var dot = new Texture2D(device, 1, 1);
        dot.SetData(new[] { Color.White });
        Vector2 At(double x, double y) => new((float)(x - land.X0) * scale, (float)(land.Y1 - y) * scale + 40);
        void Box(Rect r, Color c)
        {
            Vector2 a = At(r.X0, r.Y1), b = At(r.X1, r.Y0);
            sprites.Draw(dot, a, null, c, 0, Vector2.Zero, Vector2.Max(b - a, Vector2.One), SpriteEffects.None, 0);
        }
        void Lie(Plot p, Color c)
        {
            if (p.Straight) { Box(p.Box, c); return; }
            var (x, y) = p.ToLand((p.Box.X0 + p.Box.X1) / 2, (p.Box.Y0 + p.Box.Y1) / 2);
            sprites.Draw(dot, At(x, y), null, c, -(float)Math.Atan2(p.Sin, p.Cos), new Vector2(.5f), Vector2.Max(new Vector2((float)(p.Box.X1 - p.Box.X0), (float)(p.Box.Y1 - p.Box.Y0)) * scale, Vector2.One), SpriteEffects.None, 0);
        }
        void Text(string s, Vector2 at, Color c, float angle = 0, float size = 1)
        {
            var half = font.MeasureString(s) / 2;
            sprites.DrawString(font, s, at, c, angle, half, size, SpriteEffects.None, 0);
        }
        device.SetRenderTarget(target);
        device.Clear(new Color(112, 184, 100));
        sprites.Begin();
        using var water = ground?.Water(device, land);
        if (water != null) sprites.Draw(water, new Rectangle(0, 40, w, h - 40), Color.White);
        foreach (var kind in new[] { "field_rice", "field_green", "field_wheat", "field_soil", "walk", "pave_sidewalk", "pave_concrete", "pave_sand", "pave_stone", "pave_asphalt", "road", "line", "dash", "zebra_x", "zebra_y", "ballast", "deck" })
        {
            foreach (var m in layout.Lands(kind))
                Lie(m, kind switch { "walk" => new(217, 221, 208), "pave_sidewalk" or "pave_concrete" => new(200, 204, 190), "pave_sand" => new(232, 208, 150), "pave_stone" => new(236, 220, 190), "pave_asphalt" => new(120, 176, 176), "field_rice" => new(150, 214, 90), "field_wheat" => new(236, 204, 96), "field_soil" => new(170, 128, 90), "field_green" => new(90, 170, 70), "road" => new(46, 156, 156), "dash" => new(200, 235, 230), "ballast" or "deck" => Rails, _ => Color.White });
            // the streets of each section in its color, and over their ends those that all share
            if (kind == "road" && plan.Sections.Count > 0)
                foreach (var r in plan.Roads.OrderBy(r => r.Section == ""))
                    foreach (var p in r.Plots(r.A, r.B, -r.Half, r.Half)) Lie(p.Moved(plan.X, plan.Y), r.Section == "" ? new(46, 156, 156) : SectionColor(plan.Sections.IndexOf(r.Section)));
        }
        foreach (var m in layout.Marks) if (Ramp(m) is { } ramp) Box(m.Area, ramp);
        foreach (var m in around.Marks.Where(m => m.Kind == "road")) Box(m.Area, new(46, 156, 156));
        Strips(sprites, dot, around.Strips, At, scale, land.Grow(40));
        foreach (var m in layout.Marks.Where(m => m.Kind == "pave_stone" && layout.Marks.Any(r => r.Kind == "road" && r.Area.Contains((m.Area.X0 + m.Area.X1) / 2, (m.Area.Y0 + m.Area.Y1) / 2))))
            Box(m.Area, new(236, 220, 190));
        foreach (var c in layout.Canals) foreach (var r in layout.Marks.Where(m => m.Kind == "walk").Aggregate(new List<Rect> { c.Area }, (left, m) => left.SelectMany(l => RegionBuilder.Without(l, m.Area)).ToList())) Box(r, new(60, 130, 210));
        foreach (var p in layout.Pieces)
        {
            string kind = Catalog.Kind(p.Name);
            if (kind is "crown") { float wide = int.Parse(p.Name.Split('_')[3]) * .3f; Box(new(p.X - wide, p.Y - wide, p.X + wide, p.Y + wide), p.Name.Contains("cherry") ? new(250, 160, 200) : new(40, 120, 50)); }
            if (kind is "track") Lie(p.ToPlot(new(-20, -1.6, 20, 1.6)), new(150, 130, 110));
            if (kind is "train") Lie(p.ToPlot(new(-7, -1.35, 36, 1.35)), new(240, 120, 60));
            Color? c = kind switch
            {
                "zakkyo" => new(230, 150, 90), "ramen" => new(250, 200, 40), "konbini" => new(240, 110, 170), "house" or "home" => new(150, 170, 220), "townhouse" or "rowhome" => new(110, 130, 200),
                "apartment" => new(150, 110, 190), "machiya" => new(130, 85, 60), "kura" => new(250, 250, 250), "shed" => new(110, 80, 60), "station" or "shrine" or "pagoda" or "school" or "radiotower" or "crane" => new(220, 40, 40), "office" => new(90, 150, 200), "warehouse" => new(170, 130, 110), "containers" => new(200, 90, 50), "tree" => new(40, 120, 50),
                "car" or "truck" or "taxi" => new(30, 30, 40), "torii" or "arch" => new(220, 40, 40), "vending" => new(200, 0, 60), "pole" or "light" => Color.Black,
                "guardrail" or "railfence" => new(90, 100, 110), "railsignal" or "railgate" => new(230, 190, 0), "lantern" => new(110, 110, 110), _ when Catalog.OwnType(kind)?.IsLandmark == true => new(220, 40, 40), _ when Catalog.IsBuilding(p.Name) => new(200, 110, 200), _ => null,
            };
            if (c == null) continue;
            if (kind == "tree") Box(new(p.X - 1.1, p.Y - 1.1, p.X + 1.1, p.Y + 1.1), p.Paint is ["blossom"] ? new(250, 160, 200) : c.Value);
            else foreach (var r in p.Solids()) Lie(kind is "pole" or "light" ? r.Grow(.2) : r, c.Value);
            if (kind is "radiotower" or "crane" && ground == null) Text(kind, At(p.X, p.Y), Color.Black);
            if (!Catalog.IsBuilding(p.Name) || ground != null) continue;
            var body = p.ToWorld(Catalog.Walls(p.Name));
            Lie(p.ToPlot(new(-Catalog.Width(p.Name) / 2, -.05, Catalog.Width(p.Name) / 2, .6)), new Color(40, 30, 40));     // the front
            Text(kind is "zakkyo" or "office" ? "x" + p.Name.Split('x')[1].TrimEnd('a', 'b', 'c') : kind == "townhouse" ? "town" : kind == "apartment" ? "flats" : kind,
                At((body.X0 + body.X1) / 2, (body.Y0 + body.Y1) / 2), kind is "kura" or "ramen" ? Color.Black : Color.White, 0, .8f);
        }
        foreach (var r in layout.Fences)
        {
            Vector2 a = At(r.X0, r.Y0), b = At(r.X1, r.Y1);
            sprites.Draw(dot, a, null, new Color(150, 30, 160), MathF.Atan2(b.Y - a.Y, b.X - a.X), new Vector2(0, .5f), new Vector2(Vector2.Distance(a, b), 4), SpriteEffects.None, 0);
        }
        foreach (var x in layout.Wires)
        {
            double l = Math.Sqrt((x.X1 - x.X0) * (x.X1 - x.X0) + (x.Y1 - x.Y0) * (x.Y1 - x.Y0));
            Lie(x.X0 == x.X1 || x.Y0 == x.Y1 ? Rect.Of(x.X0, x.Y0, x.X1, x.Y1).Grow(.05) : new Plot(new(-.05, -.05, l + .05, .05), x.X0, x.Y0, (x.X1 - x.X0) / l, (x.Y1 - x.Y0) / l), Color.Black);
        }
        if (layout.Relief is { } hills)
        {
            foreach (var (vertical, from, to) in hills.Walls())
                for (double u = vertical ? hills.Land.Y0 : hills.Land.X0; u < (vertical ? hills.Land.Y1 : hills.Land.X1); u++)
                    if (Math.Abs(vertical ? hills.At(from, u) - hills.At(to, u) : hills.At(u, from) - hills.At(u, to)) > .5)
                        Box(vertical ? new(from - .4, u, to + .4, u + 1) : new(u, from - .4, u + 1, to + .4), new(120, 90, 60));
            foreach (var r in plan.Roads)
                foreach (var o in plan.Roads.Where(o => r.Vertical && !o.Vertical && o.C >= r.A && o.C <= r.B && r.C >= o.A && r.C <= o.B))
                {
                    var spot = At(r.C + plan.X, o.C + plan.Y);
                    sprites.Draw(dot, new Rectangle((int)spot.X - 30, (int)spot.Y - 11, 60, 22), new Color(200, 40, 60));
                    Text($"+{hills.At(r.C + plan.X, o.C + plan.Y):0.#} m", spot, Color.White, 0, .9f);
                }
        }
        Decks(layout, sprites, dot, At, scale);
        if (lanes != null) Lanes(lanes, sprites, dot, At, scale);
        var crossings = new Crossings(plan);
        foreach (var r in ground == null ? plan.Roads : [])          // the numbers of the land take that room
        {
            bool Free(double u) => crossings[r].TrueForAll(c => Math.Abs(c.U - u) > c.Half + 3);
            // between two of the numbers below, and not on a crossing
            double u = Enumerable.Range((int)Math.Floor(r.A / 20), (int)((r.B - r.A) / 20) + 2).Select(i => i * 20 + 10.0).Where(m => m > r.A && m < r.B && Free(m)).OrderBy(m => Math.Abs(m - r.A - (r.B - r.A) * .28)).FirstOrDefault((r.A + r.B) / 2);
            var (x, y) = r.At(u, 0);
            (x, y) = (x + plan.X, y + plan.Y);
            Text($"{r.Name} ({r.Class})", At(x, y), Color.Black, r.Vertical ? -MathHelper.PiOver2 : r.Way(u) is var (wx, wy) ? -MathF.Atan((float)(wy / wx)) : 0, .85f);
            // the positions along it, as the plan counts them
            for (double at = Math.Ceiling(r.A / 20) * 20; at <= r.B; at += 20)
            {
                if (!Free(at)) continue;
                (x, y) = r.At(at, 0);
                var spot = At(x + plan.X, y + plan.Y);
                sprites.Draw(dot, new Rectangle((int)spot.X - 13, (int)spot.Y - 8, 26, 16), Color.Black);
                Text($"{at:0}", spot, Color.Yellow, 0, .8f);
            }
        }
        foreach (var (name, i) in plan.Sections.Select((s, i) => (s, i)))
        {
            // on the middle one of its streets
            var middles = plan.Roads.Where(r => r.Section == name).Select(r => r.At((r.A + r.B) / 2, 0)).ToArray();
            if (middles.Length == 0) middles = plan.Areas.Where(a => a.Line.Section == name).Select(a => ((a.Land.X0 + a.Land.X1) / 2, (a.Land.Y0 + a.Land.Y1) / 2)).ToArray();      // all of its streets are shared
            if (middles.Length == 0) continue;
            var (mx, my) = middles.MinBy(p => middles.Sum(q => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y))));
            var spot = At(mx + plan.X, my + plan.Y);
            float size = Math.Max(w / 1100f, 2);
            var half = font.MeasureString(name) * size / 2 + new Vector2(12, 4);
            sprites.Draw(dot, new Rectangle((int)(spot.X - half.X), (int)(spot.Y - half.Y), (int)half.X * 2, (int)half.Y * 2), SectionColor(i));
            Text(name, spot, Color.White, 0, size);
        }
        ground?.Draw(sprites, dot, font, At, scale, land, plan);
        sprites.Draw(dot, new Rectangle(0, 0, w, 40), Color.Black);
        sprites.DrawString(font, ground != null ? $"{plan.Name} on its land, north up. Numbers: height of the ground without the town, blue: of the water. Red: made level in land.txt. Orange: its slope ends." : lanes != null ? $"{plan.Name}: the lanes that traffic uses, north up. Blue: lane, with its direction. Orange: turn. Green: into and out of a parking space (white square). Red square: crossing with traffic lights." : $"{plan.Name} from above, north up. Yellow: position along a road, as in city.txt. Dark edge of a building: its front. x5: five floors. Orange: zakkyo, blue: office, red: landmarks. Purple line: railing.", new Vector2(10, 10), Color.White);
        sprites.End();
        device.SetRenderTarget(null);
        using var f = File.Create(path);
        target.SaveAsPng(f, w, h);
    }

    static Color SectionColor(int i) => new[] { new Color(196, 60, 110), new(200, 110, 20), new(110, 80, 200), new(60, 120, 40), new(30, 90, 170), new(140, 90, 50), new(170, 50, 170), new(110, 110, 20) }[i % 8];

    /// <summary>What may stand further back than the lots of the usual depth: landmarks, and buildings of our own.</summary>
    public static IEnumerable<Rect> Reach(Layout layout) => layout.Sections.Where(s => s.Title.StartsWith("landmark ") || s.Title.StartsWith("lot "))
        .SelectMany(s => s.Marks.Select(m => m.Area).Concat(s.Pieces.SelectMany(p => Catalog.IsBuilding(p.Name) ? new[] { p.ToWorld(Catalog.Footprint(p.Name)) } : p.Solids().Select(r => r.Around))));

    /// <summary>The shapes of the playground, in the colors of their stripes.</summary>
    static Color? Ramp(Mark m) => m.Kind switch
    {
        "ramp_orange" => new(244, 136, 44), "ramp_yellow" => new(250, 210, 60), "ramp_green" => new(90, 200, 90), "ramp_red" => new(220, 50, 50),
        "ramp_blue" => new(80, 120, 230), "ramp_vermilion" => new(230, 90, 60), "ramp_field" => new(90, 170, 70),
        "land_water" => new(60, 140, 220), "land_crop" => new(236, 204, 96), "land_green" => new(150, 214, 90), "land_wood" => new(40, 120, 50), "land_grass" => new(100, 190, 84), _ => null,
    };

    static void Lanes(Network net, SpriteBatch sprites, Texture2D dot, Func<double, double, Vector2> at, float scale)
    {
        void Stroke(Vector2 a, Vector2 b, float wide, Color c) =>
            sprites.Draw(dot, (a + b) / 2, null, c, MathF.Atan2(b.Y - a.Y, b.X - a.X), new Vector2(.5f), new Vector2(Vector2.Distance(a, b) + 1, wide), SpriteEffects.None, 0);
        foreach (var c in net.Crossings.Where(c => c.Lights)) sprites.Draw(dot, at(c.X, c.Y), null, new Color(220, 30, 60), 0, new Vector2(.5f), 3 * scale, SpriteEffects.None, 0);
        foreach (var s in net.Spaces) if (s.In.At(s.In.Length) is var p) sprites.Draw(dot, at(s.In.X + p.X, s.In.Y + p.Y), null, Color.White, 0, new Vector2(.5f), 1.6f * scale, SpriteEffects.None, 0);
        foreach (var l in net.Links.OrderByDescending(l => l.Kind))
        {
            var color = l.Kind switch { LinkKind.Lane => new Color(20, 40, 170), LinkKind.Turn => new(255, 120, 0), _ => new(0, 150, 40) };
            Vector2 Spot(float s) => l.At(s) is var p ? at(l.X + p.X, l.Y + p.Y) : default;
            int n = Math.Max((int)l.Length, 1);
            for (int i = 0; i < n; i++) Stroke(Spot(l.Length * i / n), Spot(l.Length * (i + 1) / n), l.Kind == LinkKind.Lane ? 4 : 2.5f, color);
            int arrows = l.Kind == LinkKind.Lane ? Math.Max((int)(l.Length / 14), 1) : 1;
            for (int i = 0; i < arrows; i++)
            {
                float s = l.Length * (i + .5f) / arrows;
                var way = new Vector2(l.Way(s).X, -l.Way(s).Y);
                foreach (int k in new[] { -1, 1 }) Stroke(Spot(s) + way * 6, Spot(s) - way * 5 + new Vector2(-way.Y, way.X) * k * 7, 3.5f, color);
            }
        }
    }

    static void Decks(Layout layout, SpriteBatch sprites, Texture2D dot, Func<double, double, Vector2> at, float scale)
    {
        foreach (var d in layout.Decks)
            foreach (var (half, color) in new[] { (d.Edge + .8, new Color(60, 60, 70)), (d.Edge, new Color(240, 170, 60)) })
                for (double s = 0; s < d.Line.Length; s += 2)
                {
                    var (x, y) = d.Line.At(s + 1);
                    var way = d.Line.Way(s + 1);
                    sprites.Draw(dot, at(x, y), null, color, MathF.Atan2(-(float)way.Y, (float)way.X), new Vector2(.5f), new Vector2(2.2f * scale + 1, Math.Max((float)half * 2 * scale, 1)), SpriteEffects.None, 0);
                }
    }

    static void Strips(SpriteBatch sprites, Texture2D dot, IEnumerable<Strip> strips, Func<double, double, Vector2> at, float scale, Rect inside)
    {
        foreach (var kind in new[] { "road", "line" })
            foreach (var t in strips.Where(t => t.Kind == kind))
                for (double s = t.S0; s < t.S1; s += 4)
                {
                    double e = Math.Min(s + 4, t.S1), f = ((s + e) / 2 - t.S0) / (t.S1 - t.S0), right = t.Right0 + (t.Right1 - t.Right0) * f, left = t.Left0 + (t.Left1 - t.Left0) * f;
                    var (x, y) = t.Line.At((s + e) / 2, (left + right) / 2);
                    if (!inside.Contains(x, y)) continue;
                    var d = t.Line.Way((s + e) / 2);
                    sprites.Draw(dot, at(x, y), null, kind == "road" ? new Color(46, 156, 156) : Color.White, MathF.Atan2(-(float)d.Y, (float)d.X), new Vector2(.5f),
                        new Vector2((float)(e - s) * scale + 1, Math.Max((float)(left - right) * scale, 1)), SpriteEffects.None, 0);
                }
    }

    /// <summary>All hubs and freeways, without any text. land: a picture of the ground below them. The target stays set.</summary>
    public static void Paint(GraphicsDevice device, SpriteBatch sprites, Texture2D dot, IEnumerable<Shape> shapes, RenderTarget2D target, MapView view, Texture2D? land = null)
    {
        device.SetRenderTarget(target);
        device.Clear(Grass);
        sprites.Begin();
        if (land != null) sprites.Draw(land, target.Bounds, Color.White);
        foreach (var s in shapes)
            sprites.Draw(dot, view.ToPicture(s.X, s.Y), null, s.Color, -MathF.Atan2(s.Way.Y, s.Way.X), new Vector2(.5f), Vector2.Max(new Vector2(s.Length, s.Width) * (float)view.Scale, Vector2.One), SpriteEffects.None, 0);
        sprites.End();
    }

    public static readonly Color Grass = new(112, 184, 100), Road = new(46, 156, 156), Tunnel = new(150, 206, 190);

    public enum On { Ground, Track, Road, Line, Tree, Grove, Building }

    /// <summary>A rectangle around X, Y, as long as Length along Way. Top: what it is above the ground.</summary>
    public readonly record struct Shape(On On, double X, double Y, Vector2 Way, float Length, float Width, Color Color, Slab? Top = null);

    /// <summary>The roads and freeways of a region that is only planned so far.</summary>
    public static IEnumerable<Shape> Shapes(RegionPlan plan)
    {
        foreach (var s in plan.Seas) yield return Between((s.X0, (s.Y0 + s.Y1) / 2), (s.X1, (s.Y0 + s.Y1) / 2), (float)(s.Y1 - s.Y0), On.Ground, Sea);
        foreach (var f in plan.Freeways)
            foreach (var (a, b) in f.Via.Prepend(End(f.From)).Zip(f.Via.Append(End(f.To)))) yield return Between(a, b, 19, On.Road, Road);
        foreach (var r in plan.Rails)
            foreach (var (a, b) in r.Stops.Zip(r.Stops.Skip(1))) if (Stop(a) != Stop(b)) yield return Between(Stop(a), Stop(b), 2 * (float)Wide(Railway.Half), On.Road, Rails);
        foreach (var h in plan.Hubs)
            foreach (var r in h.Roads)
                for (int i = 0, n = r.Course == null ? 1 : (int)Math.Ceiling((r.B - r.A) / 8); i < n; i++)
                    yield return Between(At(h, r, r.A + (r.B - r.A) * i / n), At(h, r, i == n - 1 ? r.B : r.A + (r.B - r.A) * (i + 1) / n), (float)r.Half * 2, On.Road, Road);

        static (double X, double Y) At(Plan h, Road r, double u) => r.At(u, 0) is var (x, y) ? (x + h.X, y + h.Y) : default;
        static (double X, double Y) Stop(RailStop s) => s.Town is { } h ? (h.X, h.Y) : (s.At.X, s.At.Y);
        static (double X, double Y) End(FreewayEnd e) => At(e.Hub, e.Road, e.Side > 0 ? e.Road.B : e.Road.A);
        static Shape Between((double X, double Y) a, (double X, double Y) b, float wide, On on, Color c)
        {
            var way = new Vector2((float)(b.X - a.X), (float)(b.Y - a.Y));
            return new(on, (a.X + b.X) / 2, (a.Y + b.Y) / 2, Vector2.Normalize(way), way.Length(), wide, c);
        }
    }
    public static readonly Color Rails = new(92, 70, 66);
    /// <summary>Half of what the map shows of a bed with that half: a little wider, or the map of the whole land loses it.</summary>
    static double Wide(double half) => half + .8;

    /// <summary>The railways over the land, outside of the towns, which have their own. A road that they run under lies over them. over: only where they cross one on it or above it. In a tunnel: pale dashes.</summary>
    static IEnumerable<Shape> Beds(Region region, bool over)
    {
        const double step = 4;
        foreach (var rail in region.Rails)
            foreach (var (from, to) in region.Open(rail))
                for (double a = from; a < to; a += step)
                {
                    double b = Math.Min(a + step, to), s = (a + b) / 2;
                    bool tunnel = rail.Over.Kind(s) == "tunnel";
                    if (rail.OverRoad(s, 4) != over || tunnel && (int)((a - from) / step) % 4 > 1) continue;
                    var (x, y) = rail.Line.At(s);
                    var way = rail.Line.Way(s);
                    yield return new(On.Road, x, y, new((float)way.X, (float)way.Y), (float)(b - a) + 1.2f, 2 * (float)Wide(rail.Bed.HalfAt(s)), tunnel ? Color.Lerp(Rails, Color.White, .4f) : Rails);
                }
    }
    static readonly Color Sea = new(60, 130, 210);

    /// <summary>All that a map of the land shows, in the order to paint it. The map that M opens and the small one on the dashboard both draw this.</summary>
    public static IEnumerable<Shape> Shapes(Region region)
    {
        static Shape Box(On on, Rect r, Color c, Slab? top = null) => new(on, (r.X0 + r.X1) / 2, (r.Y0 + r.Y1) / 2, Vector2.UnitX, (float)(r.X1 - r.X0), (float)(r.Y1 - r.Y0), c, top);
        static Shape Lie(On on, Plot p, Color c, Slab? top = null) => p.Straight ? Box(on, p.Box, c, top)
            : p.ToLand((p.Box.X0 + p.Box.X1) / 2, (p.Box.Y0 + p.Box.Y1) / 2) is var (x, y) ? new(on, x, y, new((float)p.Cos, (float)p.Sin), (float)(p.Box.X1 - p.Box.X0), (float)(p.Box.Y1 - p.Box.Y0), c, top) : default;
        static Shape Square(On on, Piece p, double half, Color c) => Box(on, new(p.X - half, p.Y - half, p.X + half, p.Y + half), c);
        foreach (var s in region.Plan.Seas) yield return Box(On.Ground, s, Sea);
        foreach (var p in region.All.SelectMany(l => l.Pieces).Where(p => p.Name == "hill"))
            for (int i = 0; i < 12; i++) yield return Box(On.Ground, new(p.X - 60 * Math.Cos(i * .13), p.Y - 60 * Math.Sin(i * .13), p.X + 60 * Math.Cos(i * .13), p.Y + 60 * Math.Sin(i * .13)), new(84, 150, 84));
        foreach (var p in Bent("walk")) yield return Lie(On.Ground, p, new(217, 221, 208));
        foreach (var p in Bent("pave_sidewalk")) yield return Lie(On.Ground, p, new(200, 204, 190));
        // the sidewalks of a road lie under it as well, so all that is ground comes before the roads
        foreach (var m in region.All.SelectMany(l => l.Marks).OrderBy(m => m.Top != null || m.Kind is "road" or "line" or "dash" or "zebra_x" or "zebra_y" or "wave"))
            yield return Lie(m.Kind switch { "road" => On.Road, "line" or "dash" or "zebra_x" or "zebra_y" or "wave" => On.Line, _ => On.Ground }, m.Plot, m.Kind switch
            {
                "road" => Road, "walk" => new(217, 221, 208), "field_rice" => new(150, 214, 90), "field_wheat" => new(236, 204, 96), "field_soil" => new(170, 128, 90), "field_green" => new(90, 170, 70),
                "pave_stone" => new(236, 220, 190), "pave_asphalt" => new(120, 176, 176), "line" or "dash" or "zebra_x" or "zebra_y" => Road, _ => Ramp(m) ?? new(200, 204, 190),
            }, m.Top);
        foreach (var p in Bent("road")) yield return Lie(On.Road, p, Road);                  // over the sidewalks of the straight ones that it crosses
        foreach (var p in Bent("ballast").Concat(Bent("deck"))) yield return Lie(On.Road, p.Grow(Wide(0)), Rails);
        foreach (var s in Beds(region, false)) yield return s;
        IEnumerable<Plot> Bent(string kind) => region.Hubs.SelectMany(h => h.Strips).Where(t => t.Kind == kind).SelectMany(t => t.Plots());
        foreach (var kind in new[] { "road", "line" })
            foreach (var t in region.Land.Strips.Where(t => t.Kind == kind))
            {
                var over = region.Freeways.Find(f => f.Line == t.Line)?.Over;
                for (double s = t.S0; s < t.S1; s += 4)
                {
                    double e = Math.Min(s + 4, t.S1), f = ((s + e) / 2 - t.S0) / (t.S1 - t.S0), right = t.Right0 + (t.Right1 - t.Right0) * f, left = t.Left0 + (t.Left1 - t.Left0) * f;
                    var (x, y) = t.Line.At((s + e) / 2, (left + right) / 2);
                    var d = t.Line.Way((s + e) / 2);
                    yield return new(kind == "road" ? On.Road : On.Line, x, y, new((float)d.X, (float)d.Y), (float)(e - s) + 1.6f, (float)(left - right), kind != "road" ? Color.White : over?.Kind((s + e) / 2) == "tunnel" ? (int)((s - t.S0) / 8) % 2 == 0 ? Tunnel : Grass : Road);     // over the next one, so that no gap opens in a bend
                }
            }
        foreach (var s in Beds(region, true)) yield return s;
        // under the bridges, which are where sidewalks cross it
        foreach (var c in region.Hubs.SelectMany(h => h.Canals))
            foreach (var r in region.All.SelectMany(l => l.Marks).Where(m => m.Kind == "walk").Aggregate(new List<Rect> { c.Area }, (left, m) => left.SelectMany(l => RegionBuilder.Without(l, m.Area)).ToList())) yield return Box(On.Ground, r, new(60, 130, 210));
        foreach (var t in region.All.SelectMany(l => l.Tracks))
            for (int i = 0; i + 1 < t.Points.Length; i++)
            {
                var (a, b) = (t.Points[i], t.Points[i + 1]);
                var way = new Vector2((float)(b.X - a.X), (float)(b.Y - a.Y));
                yield return new(On.Track, (a.X + b.X) / 2, (a.Y + b.Y) / 2, Vector2.Normalize(way), way.Length() + 1.2f, (float)t.Width, new(250, 240, 212));
            }
        foreach (var p in region.All.SelectMany(l => l.Pieces))
        {
            string kind = Catalog.Kind(p.Name);
            if (kind is "grove") yield return Square(On.Grove, p, 6, new(40, 120, 50));
            else if (kind is "tree" or "crown") yield return Square(On.Tree, p, 1.5, new(40, 120, 50));
            else if (kind is "gantry") yield return Square(On.Line, p, 7, new(0, 90, 40));
            else if (kind is "tower") yield return Square(On.Building, p, 7, new(130, 130, 150));
            else if (Catalog.OwnType(p.Name) is { Solids.Count: > 0 } open && !open.Solids.Exists(o => o.Tall))      // a square: only what stands on it
            {
                foreach (var r in Catalog.Solids(p.Name).Where(r => Math.Min(r.X1 - r.X0, r.Y1 - r.Y0) > 2)) yield return Lie(On.Building, p.ToPlot(r), new(230, 150, 90));
            }
            else if (Catalog.IsBuilding(p.Name) || kind is "radiotower" or "crane")
                yield return Lie(On.Building, p.ToPlot(kind == "radiotower" ? new(-12, -12, 12, 12) : kind == "crane" ? new(-9, -7, 9, 7) : Catalog.Footprint(p.Name)), kind is "station" or "shrine" or "pagoda" or "school" or "radiotower" or "crane" || Catalog.OwnType(kind)?.IsLandmark == true ? Landmark : kind is "office" ? new(90, 110, 200) : new(230, 150, 90));
        }
        foreach (var hub in region.Hubs)
            foreach (var d in hub.Decks)
                foreach (bool edge in new[] { true, false })
                {
                    int n = (int)Math.Ceiling(d.Line.Length / 4);
                    double part = d.Line.Length / n;
                    for (int i = 0; i < n; i++)
                    {
                        var (x, y) = d.Line.At((i + .5) * part);
                        var way = d.Line.Way((i + .5) * part);
                        yield return new(edge ? On.Line : On.Building, x, y, new((float)way.X, (float)way.Y), (float)part + 1.6f, (float)(d.Edge + (edge ? .8 : 0)) * 2, edge ? new(60, 60, 70) : new(240, 170, 60),
                            edge ? null : new Slab(Corner(i, -1), Corner(i + 1, -1), Corner(i + 1, 1), Corner(i, 1), false));
                    }
                    System.Numerics.Vector3 Corner(int i, int side)
                    {
                        var (x, y) = d.Line.At(i * part, side * d.Edge);
                        var (mx, my) = d.Line.At(i * part);
                        return new((float)x, (float)y, (float)d.At(i * part).Z - (hub.Relief?.Drawn(mx, my) ?? 0));
                    }
                }
    }
    public static readonly Color Landmark = new(220, 40, 40);

    /// <summary>All hubs and freeways in one picture.</summary>
    public static void Save(GraphicsDevice device, SpriteBatch sprites, SpriteFont font, Region region, string path)
    {
        const float scale = .62f;
        var land = MapView.Around(region);
        int w = (int)((land.X1 - land.X0) * scale), h = (int)((land.Y1 - land.Y0) * scale);
        using var target = new RenderTarget2D(device, w, h);
        using var dot = new Texture2D(device, 1, 1);
        dot.SetData(new[] { Color.White });
        var view = new MapView(land.X0, land.Y1, scale);
        Vector2 At(double x, double y) => view.ToPicture(x, y);
        void Box(Rect r, Color c) => sprites.Draw(dot, At(r.X0, r.Y1), null, c, 0, Vector2.Zero, Vector2.Max(At(r.X1, r.Y0) - At(r.X0, r.Y1), Vector2.One), SpriteEffects.None, 0);
        void Text(string s, Vector2 at, float size)
        {
            var half = font.MeasureString(s) * size / 2;
            sprites.Draw(dot, new Rectangle((int)(at.X - half.X) - 4, (int)(at.Y - half.Y) - 2, (int)(half.X * 2) + 8, (int)(half.Y * 2) + 4), Color.Black);
            sprites.DrawString(font, s, at - half, Color.White, 0, Vector2.Zero, size, SpriteEffects.None, 0);
        }
        Paint(device, sprites, dot, Shapes(region), target, view);
        sprites.Begin();
        foreach (var f in region.Freeways)
        {
            var (x, y) = f.Line.At(f.Line.Length / 2, 60);
            var (r, _) = f.Line.Tightest();
            Text($"{f.Plan.Name}: {f.Line.Length:0} m, {f.Line.Length / (100 / 3.6):0} s at 100 km/h, tightest bend {r:0} m", At(x, y), .95f);
        }
        foreach (var r in region.Rails)
        {
            // beside its longest part outside of the towns
            var (from, to) = region.Open(r).DefaultIfEmpty((0, r.Length)).MaxBy(o => o.Item2 - o.Item1);
            var (x, y) = r.Line.At((from + to) / 2, 60);
            Text($"{r.Plan.Name}: railway, {r.Length:0} m, two tracks on {r.Doubles.Sum(d => d.To - d.From):0} m, tightest bend {r.Line.Tightest().Item1:0} m", At(x, y), .95f);
        }
        // the coordinates of the whole land, for hubs, via points and seas
        void Number(string s, Vector2 at) => sprites.DrawString(font, s, at + new Vector2(3, 1), Color.Black, 0, Vector2.Zero, .8f, SpriteEffects.None, 0);
        for (double x = Math.Ceiling(land.X0 / 200) * 200; x < land.X1; x += 200)
        {
            Box(new(x, land.Y0, x, land.Y1), Color.Black * .25f);
            Number($"x {x:0}", At(x, land.Y1) + new Vector2(0, 30));
        }
        for (double y = Math.Ceiling(land.Y0 / 200) * 200; y < land.Y1; y += 200)
        {
            Box(new(land.X0, y, land.X1, y), Color.Black * .25f);
            Number($"y {y:0}", At(land.X0, y));
        }
        for (int i = 0; i < region.Hubs.Count; i++)
        {
            var b = region.Hubs[i].Bounds;
            Text($"{i + 1}  {region.Plan.Hubs[i].Name}", At((b.X0 + b.X1) / 2, b.Y0 - 22), 1.4f);
        }
        Text("The plan from above, north up. Red: landmarks. Green squares on the road: signs. White line at the bottom: 500 m", new(w / 2, 14), 1);
        Box(new(land.X0 + 60, land.Y0 + 40, land.X0 + 560, land.Y0 + 46), Color.White);
        sprites.End();
        device.SetRenderTarget(null);
        using var file = File.Create(path);
        target.SaveAsPng(file, w, h);
    }
}
