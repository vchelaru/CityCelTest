using System.Numerics;
using CityCli.Tests;
using CityCelTest;
using CityGen;
using Xunit;

/// <summary>The ends of the barrier at the openings of the freeways.</summary>
public class OpeningEndsTests
{
    static readonly Lazy<Region> Real = new(() =>
    {
        CityFiles.FindRoot();
        return CityFiles.Read(CityFiles.CityTexts(), new Playground(Playground.InCity), new Countryside(Countryside.InCity));
    });

    /// <summary>The barrier as it is drawn, against what stops a car.</summary>
    [Fact]
    public void What_is_drawn_and_what_stops_a_car_end_at_the_same_place()
    {
        var palette = new Palette(Path.Combine(Folder.Real, "Content", "Models", "City", "palette.txt"));
        var drawn = new CityMesh(Real.Value, palette).Alongside(null).Where(m => m != null).SelectMany(m => m!.Corners.Select(v => (X: (double)v.Position.X + m.From.X, Y: (double)v.Position.Y + m.From.Y, v.Position.Z))).ToArray();
        var ground = new World(Real.Value);
        foreach (var f in Real.Value.Freeways.Where(f => !f.Narrow))
        {
            var foot = new List<(double S, double Off)>();
            foreach (var p in drawn) if (f.Line.Locate(p.X, p.Y, out double s, out double off) && Math.Abs(off) < .4 && Math.Abs(p.Z - f.Z(s)) < .05) foot.Add((s, off));
            foreach (var (from, to) in f.Openings)
            {
                Assert.InRange(foot.Where(p => p.S < (from + to) / 2).Max(p => p.S), from - .02, from + .02);
                Assert.InRange(foot.Where(p => p.S > (from + to) / 2).Min(p => p.S), to - .02, to + .02);
                bool Stops(double s, double off) => f.Line.At(s, off) is var (x, y) && ground.PushOut(new((float)x, (float)y), .01f, (float)f.Z(s) + .3f) != Vector2.Zero;
                for (double s = from + .05; s < to - .04; s += .25) foreach (double off in new[] { -.25, 0, .25 }) Assert.False(Stops(s, off), $"something stops a car in the opening of {f.Plan.Name} at {s:0.0}");
                foreach (var (end, way) in new[] { (from, -1), (to, 1) })
                {
                    Assert.True(Stops(end + way * .05, 0) && Stops(end + way * .4, .25) && Stops(end + way * .4, -.25), $"a car drives through the barrier of {f.Plan.Name} at {end:0}");
                    Assert.False(Stops(end + way * .02, .25), "its corner is round");
                }
            }
        }
    }
}
