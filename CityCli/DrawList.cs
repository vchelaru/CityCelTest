using CityCelTest;
using CityGen;
using MathHelper = Microsoft.Xna.Framework.MathHelper;
using Vector2 = System.Numerics.Vector2;

namespace CityCli;

/// <summary>What the draws of a picture are made of, with the lines of the plan that ask for it. For "shot --draws" and "drive --draws".</summary>
static class DrawList
{
    const int Places = 3;                                   // lines of the plan for each kind
    /// <summary>So many kinds are listed, the rest in one row: --kinds.</summary>
    internal static int Most = 15;

    /// <summary>Reads --kinds, which needs --draws.</summary>
    internal static void Rows(Arguments args)
    {
        if (args.Get("kinds") is not { } kinds) return;
        if (args.Get("draws") == null) throw args.Wrong("--kinds is for the list of --draws");
        Most = kinds == "all" ? int.MaxValue : int.TryParse(kinds, out int n) && n > 0 ? n : throw args.Wrong($"--kinds needs a number above 0 or all, not '{kinds}'");
    }


    public static string Of(BuiltRegion built, string folder, double? hour, CityRuns.Shot[] shots)
    {
        var tally = new DrawTally { Alone = true };
        var found = new Dictionary<int, string>();
        CelRenderer.Tally = tally;
        try
        {
            CityGame.Take(new CityRuns(shots.Select((s, i) => s with { Drawn = r => found[i] = Text(s, r.DrawCalls, r.Triangles, new(tally), built.Region) }), folder, hour) { Built = built, Traffic = true });
        }
        finally { CelRenderer.Tally = null; }
        return string.Join("\n", shots.Select((_, i) => found[i]));
    }

    /// <summary>For "drive --draws": keeps the frame with the most draws of all that are drawn while it lives, and lists that one.</summary>
    internal sealed class Worst : IDisposable
    {
        readonly DrawTally _tally = new() { Alone = true };
        (CityRuns.Shot At, int Draws, int Triangles, Frame Frame)? _most;

        public Worst() => CelRenderer.Tally = _tally;
        public void Dispose() => CelRenderer.Tally = null;

        /// <summary>After a frame from this place.</summary>
        public void Drawn(CelRenderer r, Vector2 at, float heading, Func<string> name)
        {
            if (r.DrawCalls > (_most?.Draws ?? -1)) _most = (new("", name(), at.X, at.Y, MathHelper.ToDegrees(heading)), r.DrawCalls, r.Triangles, new(_tally));
        }

        public string Text(Region region, string between) => _most is var (at, draws, triangles, frame) ? DrawList.Text(at, draws, triangles, frame, region, between) + "\n" : "";
    }

    /// <summary>The frame that a tally holds now, to be written later.</summary>
    internal sealed record Frame(List<DrawTally.Of> Kinds, List<DrawTally.Of> Others)
    {
        public Frame(DrawTally tally) : this(tally.Kinds(), tally.Others()) { }
    }

    /// <summary>draws, triangles: of the whole frame, as the renderer counts them. What the rows don't add up to is a row too, so the list never says less than the frame has.</summary>
    internal static string Text(CityRuns.Shot shot, int draws, int triangles, Frame frame, Region region, string between = "with its traffic")
    {
        var (kinds, others) = frame;
        var lines = new List<string>
        {
            FormattableString.Invariant($"{shot.Label}: {draws} draws and {triangles / 1e6:0.0} M triangles, {between}. A frame may have {FrameTimer.MostDraws}, and a drive adds some 50."),
            "Each model costs its draws once, however many of it are in view: fewer different models help, fewer houses of the same model don't.",
            "\"shared\" draws hold the copies of several kinds at once, named at the end of the row with their copies in view: such a draw goes only when all of them are out of view.",
            "  kind                 draws = solid + outlines + shadows   M triangles   models   in view   the plan's lines with the most models of it in view",
        };
        var seen = Seen(shot, region);
        foreach (var k in kinds.Take(Most))
        {
            string where;
            if (k.Shared is { } shared) where = string.Join(", ", shared.Select(m => $"{m.Kind} ({m.InView})"));
            else
            {
                var models = k.Models.ToHashSet();
                var from = seen.Where(s => models.Contains(s.Model)).GroupBy(s => s.From).Select(g => (From: g.Key, Models: g.Select(s => s.Model).Distinct().Count())).OrderByDescending(g => g.Models).ThenBy(g => g.From, StringComparer.Ordinal).ToList();
                where = string.Join(", ", from.Take(Places).Select(g => $"{g.From} ({g.Models})")) + (from.Count > Places ? $" and {from.Count - Places} more" : "");
            }
            lines.Add(Row(k.Shared == null ? k.Kind : $"shared by {k.Shared.Length} kinds", k, FormattableString.Invariant($"{k.Models.Length,6}   {(k.Shared == null ? k.InView : ""),7}   {where}")));
        }
        var rest = kinds.Skip(Most).ToList();
        if (rest.Count > 0) lines.Add(Row($"{rest.Count} other kinds", new("", rest.Sum(k => k.Solid), rest.Sum(k => k.Lines), rest.Sum(k => k.Shadows), rest.Sum(k => k.Triangles), []), ""));
        lines.Add("  of no kind:");
        foreach (var o in others) lines.Add(Row(o.Kind, o, ""));
        var all = kinds.Concat(others).ToList();
        int counted = all.Sum(k => k.Draws);
        if (counted != draws) lines.Add(FormattableString.Invariant($"  {"NOT IN THIS LIST",-20} {draws - counted,5}"));
        lines.Add(Row("all rows", new("", all.Sum(k => k.Solid), all.Sum(k => k.Lines), all.Sum(k => k.Shadows), all.Sum(k => k.Triangles), []), rest.Count > 0 ? "--kinds all lists every kind" : ""));
        return string.Join("\n", lines);
    }

    static string Row(string name, DrawTally.Of k, string more) =>
        FormattableString.Invariant($"  {name,-20} {k.Draws,5} = {k.Solid,5} + {k.Lines,8} + {k.Shadows,7}   {k.Triangles / 1e6,11:0.00}   {more}").TrimEnd();

    /// <summary>The pieces of the towns in front of the camera, by the names of their models, and the line of the plan that each comes from: its lot or landmark, or else the road that it stands on.</summary>
    static List<(string Model, string From)> Seen(CityRuns.Shot shot, Region region)
    {
        var at = shot.Eye is { } e ? new Vector2(e.X, e.Y) : new Vector2(shot.X, shot.Y);
        var ahead = shot.Eye is { } eye ? Vector2.Normalize(new Vector2(shot.Target.X - eye.X, shot.Target.Y - eye.Y)) : new(MathF.Cos(MathHelper.ToRadians(shot.Degrees)), MathF.Sin(MathHelper.ToRadians(shot.Degrees)));
        var seen = new List<(string, string)>();
        foreach (var (s, plan) in region.Hubs.Zip(region.Plan.Hubs).SelectMany(h => h.First.Sections.Select(s => (s, h.Second))))
        {
            if ((s.Order?.Line ?? s.Landmark?.Line ?? s.Over?.Line ?? s.On?.Road.Line ?? plan.Roads.Find(r => s.Title == "road " + r.Name)?.Line) is not { } line) continue;
            string from = $"{(line.File == "" ? "city.txt" : line.File)}:{line.Line}";
            foreach (var p in s.Pieces)
            {
                var to = new Vector2((float)p.X, (float)p.Y) - at;
                if (to.LengthSquared() < FarTowns.From * FarTowns.From && Dull.Ahead(to, ahead)) seen.Add((Tall.Model(p.Name), from));
            }
        }
        return seen;
    }
}
