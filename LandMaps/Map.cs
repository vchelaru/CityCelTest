using CityGen;
using SkiaSharp;

/// <summary>One picture of the land from above, with its labels. All sizes on the picture are for 1600 pixels of width.</summary>
sealed class Map(Land land, LandRoad[] roads, int level, int width, Rect view)
{
    readonly float _u = width / 1600f;                               // one pixel of a picture 1600 wide
    readonly double _m = (view.X1 - view.X0) / width;                            // meters per pixel
    int Height => (int)((view.Y1 - view.Y0) / _m);
    const int Super = 2;
    readonly List<SKRect> _taken = new();

    static readonly SKTypeface Face = SKFontManager.Default.MatchCharacter("Hiragino Sans", SKFontStyle.Bold, null, '桜') ?? SKTypeface.Default;
    static readonly (double Z, uint Color)[] Tints =
        [(0, 0xB9DC8C), (20, 0xA6D27E), (60, 0x8FC873), (130, 0x86BE6A), (220, 0xB4CC74), (330, 0xDCD282), (480, 0xE8C478), (650, 0xDCA468), (850, 0xC48A62), (1100, 0xB08478), (1350, 0xC8B4B4), (1650, 0xFFFFFF)];

    SKPoint At(Spot p) => new((float)((p.X - view.X0) / _m), (float)((view.Y1 - p.Y) / _m));

    public void Draw(string path)
    {
        using var ground = Ground();
        using var surface = SKSurface.Create(new SKImageInfo(width, Height));
        var c = surface.Canvas;
        using (var img = SKImage.FromBitmap(ground)) c.DrawImage(img, new SKRect(0, 0, width, Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        Rivers(c);
        if (level > 2) Roads(c);
        Labels(c);
        if (level < 5) Frame(c);
        using var png = surface.Snapshot().Encode(SKEncodedImageFormat.Png, 90);
        using var f = File.Create(path);
        png.SaveTo(f);
        Console.WriteLine(path);
    }

    SKBitmap Ground()
    {
        int w = width * Super, h = Height * Super;
        double m = _m / Super;
        var z = new float[(w + 1) * (h + 1)];
        var wet = new bool[(w + 1) * (h + 1)];
        Parallel.For(0, h + 1, j =>
        {
            for (int i = 0; i <= w; i++)
            {
                var (g, water) = land.Ground(view.X0 + i * m, view.Y1 - j * m, true);
                z[j * (w + 1) + i] = (float)g;
                wet[j * (w + 1) + i] = g < 0 || water > g && water > -50 && land.Lakes.Any(l => l.Z == water);
            }
        });
        var pixels = new uint[w * h];
        Parallel.For(0, h, j =>
        {
            for (int i = 0; i < w; i++)
            {
                int q = j * (w + 1) + i;
                double a = z[q], dx = (z[q + 1] - a) / m, dy = (z[q] - z[q + w + 1]) / m;
                double r, g, b;
                if (wet[q])
                {
                    double d = a < 0 ? -a : 6;
                    uint blue = d < 5 ? 0x9CDCF0u : d < 14 ? 0x7CC8ECu : d < 28 ? 0x60B2E4u : 0x4A9CDAu;
                    (r, g, b) = Split(blue);
                }
                else
                {
                    int t = 0;
                    while (t + 2 < Tints.Length && a > Tints[t + 1].Z) t++;
                    double s = Math.Clamp((a - Tints[t].Z) / (Tints[t + 1].Z - Tints[t].Z), 0, 1);
                    var (r0, g0, b0) = Split(Tints[t].Color);
                    var (r1, g1, b1) = Split(Tints[t + 1].Color);
                    (r, g, b) = (r0 + (r1 - r0) * s, g0 + (g1 - g0) * s, b0 + (b1 - b0) * s);
                    // the sun stands in the northwest, as on every map
                    double n = Math.Sqrt(dx * dx + dy * dy + 1), lit = (dx * .5 - dy * .5 + .707) / n;
                    double k = lit > .707 ? 1 + (lit - .707) * .75 : 1 - (.707 - lit) * .72;
                    (r, g, b) = (r * k, g * k, b * (k * .8 + .2));
                    int step = level == 5 ? 10 : 50;
                    int here = (int)Math.Floor(a / step), right = (int)Math.Floor(z[q + 1] / step), below = (int)Math.Floor(z[q + w + 1] / step);
                    if (here != right || here != below)
                    {
                        int line = Math.Max(here, Math.Max(right, below));
                        double dark = line % 4 == 0 ? .58 : .82;
                        (r, g, b) = (r * dark, g * dark * .97, b * dark * .95);
                    }
                }
                static uint Byte(double v) => (uint)Math.Clamp(v, 0, 255);
                pixels[j * w + i] = 0xFF000000 | Byte(r) << 16 | Byte(g) << 8 | Byte(b);
            }
        });
        var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
        unsafe { fixed (uint* from = pixels) Buffer.MemoryCopy(from, (void*)bitmap.GetPixels(), pixels.Length * 4L, pixels.Length * 4L); }
        return bitmap;
        static (double, double, double) Split(uint c) => (c >> 16 & 255, c >> 8 & 255, c & 255);
    }

    static SKPaint Stroke(uint color, float w, bool round = true) => new() { Color = new(color), Style = SKPaintStyle.Stroke, StrokeWidth = w, IsAntialias = true, StrokeCap = round ? SKStrokeCap.Round : SKStrokeCap.Butt, StrokeJoin = SKStrokeJoin.Round };
    static SKPaint Fill(uint color) => new() { Color = new(color), IsAntialias = true };

    void Rivers(SKCanvas c)
    {
        foreach (var r in land.Rivers.OrderByDescending(r => r.Level))
        {
            if (r.Level == 4 || r.Level == 3 && level < 2) continue;
            for (int i = 0; i + 1 < r.Nodes.Length; i++)
            {
                float s = (float)(r.From + (r.To - r.From) * i / (r.Nodes.Length - 1));
                using var pen = Stroke(r.Level == 3 ? 0x8C2F86D6 : 0xFF2F7FD0, r.Level == 3 ? .9f * _u : Math.Max(1.6f, s / 12) * _u);
                c.DrawLine(At(r.Nodes[i].At), At(r.Nodes[i + 1].At), pen);
            }
        }
    }

    static uint Color(string name) => name switch
    {
        "Wangan" or "Wangan_kita" => 0xFF1668C8, "Asahi" => 0xFFE8463C, "Yunagi" => 0xFF7A3CC0, "Aozora" => 0xFF0E8C5A,
        "Kojima" => 0xFF8A5A14, "Kita" => 0xFF8A5A14, "Yamate" => 0xFFD0368C, "Nishi" => 0xFF1C98A8, _ => 0xFFE07A00,
    };

    void Roads(SKCanvas c)
    {
        foreach (bool top in new[] { false, true })
            foreach (var r in roads)
                for (int i = 1; i < r.Points.Length;)
                {
                    int k = i;
                    string kind = r.Points[i].Kind;
                    using var way = new SKPath();
                    way.MoveTo(At(r.Points[i - 1].At));
                    for (; k < r.Points.Length && r.Points[k].Kind == kind; k++) way.LineTo(At(r.Points[k].At));
                    i = k;
                    float w = (r.Plan.Kind == "freeway" ? 5 : 3.4f) * _u;
                    if (kind == "tunnel")
                    {
                        using var dash = Stroke(top ? Color(r.Plan.Name) : 0xFFFFFFFF, top ? w * .6f : w * 1.1f, false);
                        if (top) dash.PathEffect = SKPathEffect.CreateDash([5 * _u, 4 * _u], 0);
                        c.DrawPath(way, dash);
                    }
                    else
                    {
                        using var pen = Stroke(top ? Color(r.Plan.Name) : kind == "bridge" ? 0xFF101820 : 0xFFFFFFFF, top ? w : w + (kind == "bridge" ? 5 : 3) * _u, kind != "bridge");
                        c.DrawPath(way, pen);
                    }
                }
        foreach (var t in land.Towns)
        {
            var (a, b) = (At(new(t.Level.X0 + 40, t.Level.Y1 - 40)), At(new(t.Level.X1 - 40, t.Level.Y0 + 40)));
            var r = new SKRect(a.X, a.Y, b.X, b.Y);
            using var body = Fill(t.Name == "Yatsuda" ? 0xFFF4DC50 : 0xFFFF5040);
            using var edge = Stroke(0xFF301018, 1.6f * _u);
            c.DrawRoundRect(r, 3 * _u, 3 * _u, body);
            c.DrawRoundRect(r, 3 * _u, 3 * _u, edge);
            _taken.Add(r);
        }
    }

    /// <summary>Text with a white rim, at the first of some places around a point where it covers no other label.</summary>
    void Label(SKCanvas c, Spot at, string text, float size, uint color, float away = 8, string? small = null, bool center = false)
    {
        using var font = new SKFont(Face, size * _u);
        using var little = new SKFont(Face, size * .74f * _u);
        var p = At(at);
        float w = Math.Max(font.MeasureText(text), small == null ? 0 : small.Split('\n').Max(s => little.MeasureText(s))), line = size * 1.12f * _u, h = line + (small == null ? 0 : small.Split('\n').Length * size * .86f * _u);
        float d = away * _u;
        SKPoint[] tries = center ? [new(p.X - w / 2, p.Y - h / 2)] : [new(p.X + d, p.Y - h / 2), new(p.X - d - w, p.Y - h / 2), new(p.X - w / 2, p.Y - d - h), new(p.X - w / 2, p.Y + d), new(p.X + d, p.Y - d - h), new(p.X + d, p.Y + d), new(p.X - d - w, p.Y - d - h), new(p.X - d - w, p.Y + d),
            new(p.X + 3 * d, p.Y - h / 2), new(p.X - w / 2, p.Y + 3 * d), new(p.X - w / 2, p.Y - 3 * d - h)];
        var spot = tries.Select(t => (T: t, R: new SKRect(t.X, t.Y, t.X + w, t.Y + h))).OrderBy(t => _taken.Sum(o => { var x = SKRect.Intersect(o, t.R); return x.IsEmpty ? 0 : x.Width * x.Height; }) + (t.R.Left < 0 || t.R.Right > width || t.R.Top < 0 || t.R.Bottom > Height ? 1e6 : 0)).First();
        _taken.Add(spot.R);
        using var rim = Stroke(0xE8FFFFFF, 3.6f * _u);
        using var ink = Fill(color);
        c.DrawText(text, spot.T.X, spot.T.Y + size * .9f * _u, font, rim);
        c.DrawText(text, spot.T.X, spot.T.Y + size * .9f * _u, font, ink);
        float y = spot.T.Y + line;
        if (small != null)
            foreach (var s in small.Split('\n'))
            {
                y += size * .72f * _u;
                c.DrawText(s, spot.T.X, y, little, rim);
                c.DrawText(s, spot.T.X, y, little, ink);
                y += size * .14f * _u;
            }
    }

    static readonly Dictionary<string, (string Is, string Why)> Towns = new()
    {
        ["Sakura"] = ("station town", "dry ground between two rivers"), ["Minato"] = ("harbor", "deep bay between two capes"), ["Shinto"] = ("the big city", "where the river leaves the gorge"),
        ["Teramachi"] = ("temples", "terrace at the foot of the holy hill"), ["Midori"] = ("suburb", "on the crest of low hills"), ["Yunohana"] = ("hot springs", "last flat ground up the valley"),
        ["Tenjin"] = ("big city", "alone in a basin"), ["Watase"] = ("the largest city", "where the old road left the river"), ["Yatsuda"] = ("rice valley", ""), ["Playground"] = ("practice ground", ""), ["Shima"] = ("shrine island", ""),
    };
    static readonly Dictionary<string, (string Text, double Share)> Ways = new()
    {
        ["Wangan"] = ("big bridge", .7), ["Asahi"] = ("coast road", .3), ["Yunagi"] = ("freeway with offramps", .5), ["Aozora"] = ("freeway, long tunnel", .52),
        ["Kita"] = ("foot of the mountains", .5), ["Yamate"] = ("high bridge, ridge road", .6), ["Nishi"] = ("river gorge", .5), ["Kojima"] = ("coast and shrine island", .6), ["Renshu"] = ("to the practice ground", .5), ["Furumichi"] = ("the slow old way", .4), ["Tatsumi"] = ("switchbacks over the pass", .88),
    };

    void Labels(SKCanvas c)
    {
        if (level > 2)
        {
            foreach (var t in land.Towns)
            {
                var (kind, why) = Towns.GetValueOrDefault(t.Name, ("", ""));
                Label(c, new((t.Level.X0 + t.Level.X1) / 2, (t.Level.Y0 + t.Level.Y1) / 2), $"{t.Name} {t.Title}  {t.Z:0} m", t.Name == "Yatsuda" ? 14 : 19, 0xFF7A0C10, (float)((t.Level.X1 - t.Level.X0) / 2 / _m / _u) + 6, why == "" ? kind : $"{kind}: {why}");
            }
        }
        foreach (var m in land.Marks)
        {
            var p = At(m.At);
            double z = land.Height(m.At.X, m.At.Y);
            if (m.Kind == "peak")
            {
                // the highest point close by, since the ravines move it a little
                var best = m.At;
                for (int i = -40; i <= 40; i++) for (int k = -40; k <= 40; k++) { var q = m.At + new Spot(i * 10, k * 10); if (land.Height(q.X, q.Y) > land.Height(best.X, best.Y)) best = q; }
                p = At(best);
                using var t = new SKPath();
                t.MoveTo(p.X, p.Y - 7 * _u); t.LineTo(p.X + 6 * _u, p.Y + 4 * _u); t.LineTo(p.X - 6 * _u, p.Y + 4 * _u); t.Close();
                using var ink = Fill(0xFF38201C);
                c.DrawPath(t, ink);
                Label(c, best, $"{m.Name} {m.Title}", 15, 0xFF38201C, 9, $"{land.Height(best.X, best.Y):0} m");
            }
            else if (m.Kind == "pass" && level > 1)
            {
                using var pen = Stroke(0xFFB02800, 2.6f * _u);
                c.DrawArc(new SKRect(p.X - 7 * _u, p.Y - 12 * _u, p.X + 7 * _u, p.Y - 1 * _u), 20, 140, false, pen);
                c.DrawArc(new SKRect(p.X - 7 * _u, p.Y + 1 * _u, p.X + 7 * _u, p.Y + 12 * _u), 200, 140, false, pen);
                Label(c, m.At, $"{m.Name} {m.Title}", 14, 0xFFB02800, 12, $"pass {(roads.FirstOrDefault(r => r.Plan.Name == "Tatsumi") is { } r ? r.Points.Max(q => q.Z) : z):0} m");
            }
            else if (m.Kind == "place" && level > 1)
            {
                using var ink = Fill(0xFF8C1C5C);
                c.DrawRect(new SKRect(p.X - 5 * _u, p.Y - 5 * _u, p.X + 5 * _u, p.Y + 5 * _u), ink);
                Label(c, m.At, $"{m.Name} {m.Title}", 13, 0xFF8C1C5C, 9);
            }
            else if (m.Kind == "view" && level > 2) View(c, m);
            else if (m.Kind == "onward" && level > 2)
            {
                c.Save();
                c.Translate(p.X, p.Y);
                c.RotateDegrees(-(float)m.To.X);
                using var arrow = new SKPath();
                arrow.MoveTo(-26 * _u, -5 * _u); arrow.LineTo(4 * _u, -5 * _u); arrow.LineTo(4 * _u, -13 * _u); arrow.LineTo(24 * _u, 0); arrow.LineTo(4 * _u, 13 * _u); arrow.LineTo(4 * _u, 5 * _u); arrow.LineTo(-26 * _u, 5 * _u); arrow.Close();
                using var body = Fill(0xE0FFFFFF);
                using var edge = Stroke(0xFF303848, 1.4f * _u);
                c.DrawPath(arrow, body); c.DrawPath(arrow, edge);
                c.Restore();
                _taken.Add(new SKRect(p.X - 26 * _u, p.Y - 26 * _u, p.X + 26 * _u, p.Y + 26 * _u));
                Label(c, m.At, m.Name, 12, 0xFF303848, 28);
            }
        }
        if (level > 2)
            foreach (var r in roads)
            {
                var (what, share) = Ways.GetValueOrDefault(r.Plan.Name, ("", .5));
                Label(c, r.Points[(int)(r.Points.Length * share)].At, $"{r.Plan.Name} {r.Plan.Title}", 14, Color(r.Plan.Name), 10, $"{what}\n{r.Length / 1000:0.0} km, up {r.Climb.Up:0} m, down {r.Climb.Down:0} m");
            }
        foreach (var r in land.Rivers)
            if (r.Level == 1 || r.Level == 2 && level is 2 or > 3 && r.Name != "") Label(c, r.Nodes[r.Level == 1 ? r.Nodes.Length - 4 : r.Nodes.Length / 2].At, $"{r.Name} {r.Title}", r.Level == 1 ? 15 : 12, 0xFF1450A0, 7);
        if (level < 3)
            foreach (var r in land.Ranges)
                if (r.Power is > 1 and < 2 && r.Name is "Shirane" or "Tatsumi" or "Minami" or "Midori" or "Shiomi" or "Kitamisaki") Label(c, r.Nodes[r.Name is "Tera" or "Kitamisaki" ? 1 : r.Nodes.Length / 2 + (r.Name == "Shirane" ? -1 : 0)].At, $"{r.Name} {r.Title}", 17, 0xFF5A3018, 2);
    }

    void View(SKCanvas c, Land.Mark m)
    {
        var p = At(m.At);
        float a = MathF.Atan2(At(m.To).Y - p.Y, At(m.To).X - p.X) * 180 / MathF.PI;
        using var cone = new SKPath();
        cone.MoveTo(p); cone.ArcTo(new SKRect(p.X - 46 * _u, p.Y - 46 * _u, p.X + 46 * _u, p.Y + 46 * _u), a - 24, 48, false); cone.Close();
        using var body = Fill(0x90FFF050);
        using var edge = Stroke(0xFFB88A00, 1.2f * _u);
        c.DrawPath(cone, body); c.DrawPath(cone, edge);
        using var dot = Fill(0xFFFFE000);
        using var ink = Stroke(0xFF201808, 1.6f * _u);
        c.DrawCircle(p, 5 * _u, dot); c.DrawCircle(p, 5 * _u, ink);
        _taken.Add(new SKRect(p.X - 7 * _u, p.Y - 7 * _u, p.X + 7 * _u, p.Y + 7 * _u));
    }

    void Frame(SKCanvas c)
    {
        var (title, lines) = level switch
        {
            1 => ("LEVEL 1: THE WHOLE LAND", new[] { "Ranges lift it, two rivers drain it to a sea in the east.", "The first river crosses a basin, cuts a gorge and spreads", "into a plain." }),
            2 => ("LEVEL 2: VALLEYS AND RIDGES", ["Side streams and ravines cut the ranges.", "What stays between two of them is a ridge.", "Valleys get narrower and steeper upstream."]),
            _ => (level == 3 ? "LEVEL 3: TOWNS, AND ROADS AS LINES" : "THE LAND", ["Towns are 3 to 5 km apart.", "Two loops meet in Shinto: lowland in the east, mountains in the west.", "Yellow: viewpoint, and where it looks.  Arrow: the world can go on."]),
        };
        using var big = new SKFont(Face, 24 * _u);
        using var font = new SKFont(Face, 13.5f * _u);
        using var small = new SKFont(Face, 12 * _u);
        using var ink = Fill(0xFF182030);
        float w = Math.Max(big.MeasureText(title), lines.Max(l => font.MeasureText(l))) + 28 * _u, h = (50 + lines.Length * 18) * _u;
        using var paper = Fill(0xF4FFFFFF);
        using var edge = Stroke(0xFF182030, 1.6f * _u);
        var box = new SKRect(12 * _u, Height - h - 12 * _u, 12 * _u + w, Height - 12 * _u);
        c.DrawRect(box, paper); c.DrawRect(box, edge);
        c.DrawText(title, box.Left + 14 * _u, box.Top + 31 * _u, big, ink);
        for (int i = 0; i < lines.Length; i++) c.DrawText(lines[i], box.Left + 14 * _u, box.Top + (53 + i * 18) * _u, font, ink);

        // scale bar, north, heights
        float x = width - 345 * _u, y = Height - 118 * _u, km = (float)(1000 / _m);
        var key = new SKRect(x - 16 * _u, y - 12 * _u, width - 12 * _u, Height - 12 * _u);
        c.DrawRect(key, paper); c.DrawRect(key, edge);
        for (int i = 0; i < 3; i++) { using var b = Fill(i % 2 == 0 ? 0xFF182030 : 0xFFFFFFFF); var bar = new SKRect(x + i * km, y + 8 * _u, x + (i + 1) * km, y + 15 * _u); if (bar.Right < key.Right - 44 * _u) { c.DrawRect(bar, b); c.DrawRect(bar, edge); } }
        int shown = 0; while (shown < 3 && x + (shown + 1) * km < key.Right - 44 * _u) shown++;
        for (int i = 0; i <= shown; i++) c.DrawText(i == shown ? $"{i} km" : $"{i}", x + i * km - 4 * _u, y + 31 * _u, small, ink);
        c.DrawText("N", key.Right - 21 * _u, y + 31 * _u, small, ink);
        using (var n = new SKPath()) { float a = key.Right - 16.5f * _u; n.MoveTo(a, y - 5 * _u); n.LineTo(a + 6 * _u, y + 17 * _u); n.LineTo(a, y + 12 * _u); n.LineTo(a - 6 * _u, y + 17 * _u); n.Close(); c.DrawPath(n, ink); }
        float s = (key.Width - 32 * _u) / Tints.Length;
        for (int i = 0; i < Tints.Length; i++)
        {
            using var b = Fill(0xFF000000 | Tints[i].Color);
            c.DrawRect(new SKRect(x + i * s, y + 46 * _u, x + (i + 1) * s, y + 60 * _u), b);
            if (i % 2 == 0) c.DrawText($"{Tints[i].Z:0}", x + i * s, y + 74 * _u, small, ink);
        }
        c.DrawText("height in meters; a line every 50 m, dark every 200 m", x, y + 92 * _u, new SKFont(Face, 10.5f * _u), ink);
    }
}
