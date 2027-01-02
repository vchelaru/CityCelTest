using System.Globalization;
using CityGen;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// A place where someone saw surfaces flicker: letting go of Z marks what is under the mouse. marks.txt keeps them all, and "citycli mark"
/// looks at one again. The app only adds to the file. State: open, or what became of it.
/// </summary>
public sealed record ZMark(int Number, string State, Vector3 Eye, Vector3 Way, float Wide, Point Size, Point Mouse, double Hour, Vector3 Car, string Under, MarkWeather? Weather = null, System.Numerics.Vector2? Shades = null, string? Note = null, string? Panel = null, string? Over = null, string? Box = null, float? Sharp = null)
{
    const string Intro = """
        # Places marked with Z, where surfaces flicker. The app adds to the end. Each begins with its number and its state:
        # open, fixed: <the cause>, or closed: <why it can't be looked at any more>. "citycli mark <number>" measures one again.
        # drawn: the model under the mark and its level of detail in the lists of that frame, or that the culling left it out, which is a mark on something that comes and goes.
        # frames: the 30 frames after the mark, around it, as the window showed them: which differ from the one before, and the picture of all of them.
        # note: what the player typed about it, with the button that a mark offers.
        # panel, in the line of the view: the windows and panels that were open, the one on top last, so the mark may be about the interface. over: the element of Gum under the mouse.

        """;
    public static string List => Path.Combine(CityFiles.Root, "marks.txt");
    public static string Picture(int number) => Path.Combine(CityFiles.Root, "out", "marks", $"{number}.png");

    /// <summary>
    /// Whether the copy under the mark was in the lists of that frame, see Culling.Draws. A ray hits what stands there, also when the culling left it out:
    /// then the mark is on something that nobody saw in that frame, and that comes and goes.
    /// </summary>
    public static string Drawn(List<string>? draws) => draws == null ? "" : draws.Count == 0 ? ", drawn: NOT in this frame, the culling left it out" : $", drawn: as {string.Join(" + ", draws)}";

    /// <summary>What a ray hits first. Copy: the one that was hit.</summary>
    public sealed record Hit(string Name, Copy Copy, Vector3 At, float Distance);

    /// <summary>What Z does in this frame. Aims: it is down, and a ring shows what it would mark. Marks: it was let go. Neither with the mouse outside the window.</summary>
    public static (bool Aims, bool Marks) Key(bool down, bool letGo, bool inWindow) => (down && inWindow, letGo && inWindow);

    /// <summary>A value in the line of the view, which spaces and = divide.</summary>
    static string Word(string s) => s.Trim().Replace(' ', '_').Replace('=', '_').ReplaceLineEndings("_");
    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    static string Text(Vector3 v, string digits) => string.Join(',', new[] { v.X, v.Y, v.Z }.Select(x => x.ToString(digits, CultureInfo.InvariantCulture)));

    // way: direction. wide: degrees from left to right. car: x, y and degrees. shades: see CelRenderer.ShadesAround.
    public override string ToString() => $"{Number} {State}\n  under: {Under}\n  view: " +
        Text($"eye={Text(Eye, "F4")} way={Text(Way, "F6")} wide={Wide:F2} window={Size.X},{Size.Y} mouse={Mouse.X},{Mouse.Y} hour={Hour:F4} car={Text(Car, "F3")}") + (Shades is { } s ? Text($" shades={s.X:0},{s.Y:0}") : "") + (Panel == null ? "" : $" panel={Word(Panel)}") + (Over == null ? "" : $" over={Word(Over)}") + (Box == null ? "" : $" box={Box}") + (Sharp is { } sharp ? Text($" sharp={sharp}") : "") + "\n" + (Weather == null ? "" : $"  weather: {Weather}\n");

    public static ZMark[] Read()
    {
        var marks = new List<ZMark>();
        if (!File.Exists(List)) return marks.ToArray();
        var lines = File.ReadAllLines(List);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() == "" || lines[i].StartsWith('#')) continue;
            FormatException Bad(int k) => new($"marks.txt:{k + 1}: a mark is a line with its number and state, then one with 'under:', then one with 'view:'");
            var head = lines[i].Split(' ', 2);
            if (head.Length < 2 || !int.TryParse(head[0], out int number)) throw Bad(i);
            if (i + 2 >= lines.Length || !lines[i + 1].StartsWith("  under: ") || !lines[i + 2].StartsWith("  view: ")) throw Bad(Math.Min(i + 1, lines.Length - 1));
            string under = lines[++i]["  under: ".Length..];
            var view = lines[++i]["  view: ".Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).ToDictionary(p => p[0], p => p[^1]);
            float[] Numbers(string name, int count) => view.TryGetValue(name, out var t) && t.Split(',') is var n && n.Length == count
                && n.All(x => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) ? Array.ConvertAll(n, x => float.Parse(x, CultureInfo.InvariantCulture)) : throw Bad(i);
            Vector3 Three(string name) => Numbers(name, 3) is var n ? new(n[0], n[1], n[2]) : default;
            Point Two(string name) => Numbers(name, 2) is var n ? new((int)n[0], (int)n[1]) : default;
            var mark = new ZMark(number, head[1].Trim(), Three("eye"), Three("way"), Numbers("wide", 1)[0], Two("window"), Two("mouse"), Numbers("hour", 1)[0], Three("car"), under, Shades: view.ContainsKey("shades") && Numbers("shades", 2) is var from ? new(from[0], from[1]) : null, Panel: view.GetValueOrDefault("panel"), Over: view.GetValueOrDefault("over"), Box: view.GetValueOrDefault("box"), Sharp: view.ContainsKey("sharp") ? Numbers("sharp", 1)[0] : null);
            // the first marks didn't say it
            if (i + 1 < lines.Length && lines[i + 1].StartsWith("  weather: "))
                try { mark = mark with { Weather = MarkWeather.Parse(lines[++i]["  weather: ".Length..]) }; }
                catch (FormatException e) { throw new FormatException($"marks.txt:{i + 1}: {e.Message}"); }
            if (i + 1 < lines.Length && lines[i + 1].StartsWith("  frames: ")) i++;             // what the window showed right after, see MarkFilm
            if (i + 1 < lines.Length && lines[i + 1].StartsWith(Noted)) mark = mark with { Note = lines[++i][Noted.Length..] };          // only where the player wrote one
            marks.Add(mark);
        }
        return marks.ToArray();
    }

    /// <summary>Writes the mark at the end of the list, with the next number.</summary>
    public ZMark Add()
    {
        var mark = this with { Number = Read().Select(m => m.Number).DefaultIfEmpty().Max() + 1 };
        File.AppendAllText(List, (File.Exists(List) ? "" : Intro) + "\n" + mark);
        return mark;
    }

    const string Noted = "  note: ";
    /// <summary>The line of a note in marks.txt. A line, whatever was pasted.</summary>
    internal static string NoteLine(string note) => Noted + note.ReplaceLineEndings(" ").Trim();

    /// <summary>What the player typed about this mark, the last one of the list: its line comes after those of the mark and of its frames.</summary>
    public ZMark AddNote(string note)
    {
        File.AppendAllText(List, NoteLine(note) + "\n");
        return this with { Note = NoteLine(note)[Noted.Length..] };
    }

    /// <summary>
    /// The surfaces that lie close behind each other where the ray hits, for two that show through each other: the material and the model of each, how much farther away it is than the
    /// first, and its lift.
    /// </summary>
    public static string Faces(IEnumerable<Batch> batches, Vector3 eye, Vector3 way, Hit? hit, Palette palette)
    {
        const float before = .002f, behind = .1f;
        if (hit == null) return "";
        var faces = new SortedSet<(float Far, string Text)>();
        foreach (var b in batches)
        {
            var from = new Vector3(b.From.X, b.From.Y, 0);
            for (int i = 0; i < b.Count; i++)
                if (Vector3.Distance(b.Centers[i] + from, hit.At) < b.Radius + behind)
                    foreach (var (corner, far, _) in b.Model.Of(b.Places[i]).Faces(b.Places[i], eye - from, way, hit.Distance - before, hit.Distance + behind))
                    {
                        float more = MathF.Round(MathF.Max(far - hit.Distance, 0) * 1000);
                        faces.Add((more, Text($"{palette.NameOf(corner.Mid)} of {b.Model.Of(b.Places[i]).Name} +{more:F0} mm lift {corner.Normal.ToVector4().W * 50:F0} mm")));
                    }
        }
        return faces.Count == 0 ? "" : ", surfaces: " + string.Join("; ", faces.Select(f => f.Text));
    }

    /// <summary>
    /// For light that looks wrong: how much the surface faces the sun, by its normal and by how it really lies (1: straight at it), and what stands before the sun there. Something close
    /// by, and the picture is bright: its shadow is missing. The two numbers far apart: the normal is wrong, unless it is a blade of grass, which has the normal of the ground on purpose (NightPaint.Flat). sun: the way to it.
    /// </summary>
    public static string Light(IReadOnlyCollection<Batch> batches, Vector3 eye, Vector3 way, Hit? hit, Vector3 sun)
    {
        const float close = .02f, back = CelRenderer.Near - close;                 // Find sees nothing that is closer than Near
        if (hit == null) return "";
        string faces = "";
        foreach (var b in batches)
        {
            var from = new Vector3(b.From.X, b.From.Y, 0);
            for (int i = 0; i < b.Count && faces == ""; i++)
                if (Vector3.Distance(b.Centers[i] + from, hit.At) < b.Radius + close)
                    foreach (var (corner, _, lies) in b.Model.Of(b.Places[i]).Faces(b.Places[i], eye - from, way, hit.Distance - .002f, hit.Distance + .002f))
                    {
                        var local = Vector3.Normalize(Vector3.TransformNormal(sun, b.Places[i].Back));
                        var n = corner.Normal.ToVector4();
                        faces = Text($"faces the sun {Vector3.Dot(new(n.X, n.Y, n.Z), local):F2}, lies {Vector3.Dot(lies, local):F2}, {(n.Z > .999f && MathF.Abs(lies.Z) < .98f ? "a blade with the normal of the ground, " : "")}");
                        break;
                    }
        }
        var before = Find(batches.Where(b => b.CastsShadow), hit.At - sun * back, sun);
        return $", light: {faces}before the sun: {(before == null ? "nothing" : Text($"{before.Name} after {before.Distance - back:F2} m"))}";
    }

    /// <summary>
    /// For a hole in something: Find also hits a face from behind, which is not drawn, since every model is drawn from its front only. Then the face is turned the wrong way,
    /// and the picture shows what lies behind it.
    /// </summary>
    public static string Back(IEnumerable<Batch> batches, Vector3 eye, Vector3 way, Hit? hit, Palette palette)
    {
        const float close = .002f;
        if (hit == null) return "";
        string back = "";
        foreach (var b in batches)
        {
            var from = new Vector3(b.From.X, b.From.Y, 0);
            for (int i = 0; i < b.Count; i++)
            {
                if (Vector3.Distance(b.Centers[i] + from, hit.At) > b.Radius + close) continue;
                var model = b.Model.Of(b.Places[i]);
                if (model.Faces(b.Places[i], eye - from, way, hit.Distance - close, hit.Distance + close).Any()) return "";
                foreach (var (corner, _, _) in model.Faces(b.Places[i], eye - from, way, hit.Distance - close, hit.Distance + close, true)) { back = $", seen from its back, so not drawn: {palette.NameOf(corner.Mid)} of {model.Name}"; break; }
            }
        }
        return back;
    }

    public static Hit? Find(IEnumerable<Batch> batches, Vector3 eye, Vector3 way)
    {
        Hit? best = null;
        foreach (var b in batches)
        {
            var from = new Vector3(b.From.X, b.From.Y, 0);
            var near = eye - from;                          // from the same point as its places
            for (int i = 0; i < b.Count; i++)
            {
                float ahead = Vector3.Dot(b.Centers[i] - near, way);
                if (Vector3.DistanceSquared(b.Centers[i], near + way * ahead) > b.Radius * b.Radius) continue;
                float d = b.Model.Hit(b.Places[i], near, way);
                if (d < (best?.Distance ?? float.PositiveInfinity)) best = new(b.Model.Of(b.Places[i]).Name, new(b.Places[i].Place + new Vector4(from, 0), b.Places[i].Paint, b.Places[i].Lean), eye + way * d, d);
            }
        }
        return best;
    }

    /// <summary>In words: the model and its place, where on it, how far away, and the closest road as "citycli shot" takes it.</summary>
    internal static string Describe(Hit? hit, Region region, LandFar.Rough? rough = null)
    {
        if (hit == null) return "sky";
        var p = hit.Copy.Place;
        return Text($"{hit.Name} at {p.X:F2},{p.Y:F2},{p.Z:F2} turn {MathHelper.ToDegrees(p.W):F0}, hit {Text(hit.At, "F3")}, {hit.Distance:F1} m away{Spot(hit.At, region)}{(hit.Name == "ground or rail" ? Lies(hit.At, region.All) + Land(hit.At, hit.Distance, rough) : "")}");
    }

    /// <summary>
    /// What the land is where the ground was hit, since far away "ground or rail" is a whole square of it: its kinds of ground there (LandLook.Kinds) with how much of each,
    /// and for a wood which share of its trees is drawn from so far away (LandWoods.Share). With a comma before it, or nothing.
    /// </summary>
    internal static string Land(Vector3 at, float far, LandFar.Rough? rough)
    {
        if (rough == null) return "";
        var kinds = Enumerable.Range(0, LandLook.Kinds.Length).Select(k => (Name: LandLook.Kinds[k], Much: rough.Kind(k, at.X, at.Y))).Where(k => k.Much > .05f).GroupBy(k => k.Name)
            .Select(g => Text($"{g.Key} {g.Max(k => k.Much):F2}")).ToArray();
        bool wood = rough.Kind(LandLook.Woods, at.X, at.Y) > .05f || rough.Kind(LandLook.Cedar, at.X, at.Y) > .05f;
        string trees = !wood ? "" : far <= Surroundings.Tile ? ", its trees are all drawn" : Text($", about {LandWoods.Share(far) * 100:F0} % of its trees are drawn from here and none from {LandWoods.Reach:F0} m on");
        return $", land: {(kinds.Length == 0 ? "grass" : string.Join(", ", kinds))}{trees}";
    }

    /// <summary>
    /// What of the plan lies where the ground was hit, since "ground or rail" is the whole ground of a town: each flat thing there with the part of the town that laid it,
    /// as "pave_stone of plaza -78,44" (in the town's own coordinates) or "road along a curve". With a comma before it, or nothing.
    /// </summary>
    public static string Lies(Vector3 at, IEnumerable<Layout> layouts)
    {
        var found = new List<string>();
        foreach (var layout in layouts)
            foreach (var s in layout.Sections)
            {
                foreach (var m in s.Marks) if (m.Plot.Contains(at.X, at.Y)) found.Add($"{m.Kind} of {s.Title}");
                foreach (var t in s.Strips)
                    if (t.Line.Locate(at.X, at.Y, out double u, out double off) && u >= t.S0 && u <= t.S1 && (t.S1 > t.S0 ? (u - t.S0) / (t.S1 - t.S0) : 0) is var f
                        && off >= t.Right0 + (t.Right1 - t.Right0) * f && off <= t.Left0 + (t.Left1 - t.Left0) * f) found.Add($"{t.Kind} along a curve of {s.Title}");
            }
        return found.Count == 0 ? "" : Text($", lies on: {string.Join("; ", found.Distinct().Take(8))}");
    }

    /// <summary>The closest road, with a comma before it, or nothing.</summary>
    public static string Spot(Vector3 at, Region region)
    {
        double best = 60;
        string text = "";
        foreach (var hub in region.Plan.Hubs)
            foreach (var r in hub.Roads)
            {
                if (!r.Locate(at.X - hub.X, at.Y - hub.Y, out double u, out double off) || Math.Abs(off) >= best) continue;
                best = Math.Abs(off);
                text = Text($", {hub.Name}.{r.Name} at {u:F0} {CityBuilder.SideName(r, off > 0 ? 1 : -1)}");
            }
        foreach (var f in region.Freeways)
            if (f.Line.Locate(at.X, at.Y, out var s, out var off) && Math.Abs(off) < best)
            {
                best = Math.Abs(off);
                text = Text($", {f.Plan.Name} at {s:F0} toward {f.Plan.To.Hub.Name}");
            }
        return text;
    }
}
