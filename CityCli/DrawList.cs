using CityCelTest;
using CityGen;
using MathHelper = Microsoft.Xna.Framework.MathHelper;
using Vector2 = System.Numerics.Vector2;

namespace CityCli;

/// <summary>What the draws of a picture are made of, with the lines of the plan that ask for it. For "shot --draws".</summary>
static class DrawList
{
    const int Most = 20, Places = 3;                        // kinds, and lines of the plan for each

    public static string Of(BuiltRegion built, string folder, double? hour, CityRuns.Shot[] shots)
    {
        var tally = new DrawTally { Alone = true };
        var found = new Dictionary<int, string>();
        CelRenderer.Tally = tally;
        try
        {
            CityGame.Take(new CityRuns(shots.Select((s, i) => s with { Drawn = r => found[i] = Text(s, r.DrawCalls, r.Triangles, tally.Kinds(), built.Region) }), folder, hour) { Built = built, Traffic = true });
        }
        finally { CelRenderer.Tally = null; }
        return string.Join("\n", shots.Select((_, i) => found[i]));
    }

    static string Text(CityRuns.Shot shot, int draws, int triangles, List<DrawTally.Of> kinds, Region region)
    {
        var lines = new List<string>
        {
            FormattableString.Invariant($"{shot.Label}: {draws} draws and {triangles / 1e6:0.0} M triangles, with its traffic. A frame may have {FrameTimer.MostDraws}, and a drive adds some 50."),
            "Each model costs its draws once, however many of it are in view: fewer different models help, fewer houses of the same model don't.",
            "  kind                 draws = solid + outlines + shadows   M triangles   models   the plan's lines with the most models of it in view",
        };
        var seen = Seen(shot, region);
        foreach (var k in kinds.Take(Most))
        {
            var models = k.Models.ToHashSet();
            var from = seen.Where(s => models.Contains(s.Model)).GroupBy(s => s.From).Select(g => (From: g.Key, Models: g.Select(s => s.Model).Distinct().Count())).OrderByDescending(g => g.Models).ThenBy(g => g.From, StringComparer.Ordinal).ToList();
            string where = string.Join(", ", from.Take(Places).Select(g => $"{g.From} ({g.Models})")) + (from.Count > Places ? $" and {from.Count - Places} more" : "");
            lines.Add(FormattableString.Invariant($"  {k.Kind,-20} {k.Draws,5} = {k.Solid,5} + {k.Lines,8} + {k.Shadows,7}   {k.Triangles / 1e6,11:0.00}   {k.Models.Length,6}   {where}").TrimEnd());
        }
        var rest = kinds.Skip(Most).ToList();
        if (rest.Count > 0) lines.Add(FormattableString.Invariant($"  {$"{rest.Count} other kinds",-20} {rest.Sum(k => k.Draws),5}"));
        lines.Add(FormattableString.Invariant($"  {"no model",-20} {draws - kinds.Sum(k => k.Draws),5}   the sky, clouds, far towns, lights and effects"));
        return string.Join("\n", lines);
    }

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
