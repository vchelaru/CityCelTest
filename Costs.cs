using System.Globalization;
using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// --costs: stands with traffic at the places of budget.txt and counts what a frame there draws and allocates, with the interface and the shadow maps.
/// Exit code 1 when a place is over its budget. The same version always counts the same, however busy the computer is: frame times are --bench.
/// </summary>
public sealed class Costs
{
    readonly record struct Place(string Name, string Time, double Draws, double Triangles, double Bytes, double Colored, double Calls);

    const string Budget = "budget.txt";
    int Warm => Reverse ? 40 : 8;            // the mirror takes a quarter of a second to come down
    const int Counted = 4;                 // after a jump both far shadow maps are drawn at once, and things are made at their first use. Later the maps take turns, so an even number
    readonly Place[] _places = Read(File.ReadAllLines(Path.Combine(CityFiles.FindRoot(), Budget)));
    int _place = -1, _n = 1000;                 // past the last frame of a place
    OcclusionQuery? _colored;
    /// <summary>--list: also what each pass draws, by kind of model, and so many kinds of each pass.</summary>
    public bool List;
    /// <summary>--reverse: the car backs up slowly, so that the mirror is there. Its draws are counted too, and listed as passes of their own. Not what the budget is for.</summary>
    public bool Reverse;
    /// <summary>--gl: also the calls into OpenGL of a frame by name, see GlCalls. Their number is counted in any case, on a desktop.</summary>
    public bool Gl;
    public int Most = 12;
    readonly DrawTally _tally = new();
    long _before, _bytes, _draws, _triangles;
    readonly long[] _left = new long[OwnDraws.LeftTo.Length];

    static Place[] Read(string[] lines) => lines.Select(l => l.Split('#')[0]).Where(l => l.Trim().Length > 0).Select(l =>
    {
        var w = l.Split(',', StringSplitOptions.TrimEntries);
        double N(int i) => double.Parse(w[i], CultureInfo.InvariantCulture);
        return new Place(w[0], w[1], N(2), N(3) * 1e6, N(4), N(5), w.Length > 6 ? N(6) : 0);
    }).ToArray();

    /// <summary>Before each frame. False: all places are counted.</summary>
    public bool Next(CityGame game)
    {
        if (++_n >= Warm + Counted)
        {
            if (++_place == _places.Length) return false;
            _n = 0;
            var p = _places[_place];
            game.At(Day.Clock(p.Time) ?? throw new FormatException($"{Budget}: {p.Time} is no time"));
            var (at, heading) = CityRuns.Standing(p.Name, game.Region);
            game.Put(at, heading);
            game.Wait(2);
            game.Settle();
        }
        if (_n == Warm) _bytes = _draws = _triangles = 0;
        if (_n == Warm)
        {
            OwnDraws.LeftTo.CopyTo(_left, 0);
            GlCalls.Begin();
            GlCalls.Mark();
        }
        if (List) CelRenderer.Tally = _n >= Warm ? _tally : null;
        if (_n == Warm + Counted - 1) game.Renderer.Coloring = _colored ??= new(game.GraphicsDevice);
        _before = GC.GetAllocatedBytesForCurrentThread();
        game.Drive(Reverse ? new(-.25f, 0) : default, 1 / 60f);
        return true;
    }

    public void AfterDraw(GraphicsDevice device, CelRenderer renderer)
    {
        _bytes += GC.GetAllocatedBytesForCurrentThread() - _before;
        _draws += device.Metrics.DrawCount + renderer.Own.Draws;
        _triangles += device.Metrics.PrimitiveCount + renderer.Own.Triangles;
        if (CelRenderer.Tally != null) _tally.Frame();
        if (_n != Warm + Counted - 1) return;
        renderer.Coloring = null;
        // before the wait: each question whether the card has counted is a call into OpenGL too, thousands of them and another number in every run, and none of them is the game's
        GlCalls.Hold();
        long counted = GlCalls.Since();
        while (!_colored!.IsComplete) Thread.Yield();
        if (GlCalls.Since() != counted) throw new InvalidOperationException("--costs counts its own questions to the graphics card among the game's calls into OpenGL");
        double colored = _colored.PixelCount * renderer.Colorings;
        var p = _places[_place];
        double draws = _draws / (double)Counted, triangles = _triangles / (double)Counted, bytes = _bytes / (double)Counted;
        // as a line of the file, so that a new budget can be read off
        double calls = GlCalls.On ? GlCalls.Since() / (double)Counted / Math.Max(draws, 1) : 0;
        Console.WriteLine(FormattableString.Invariant($"{p.Name + ",",-15} {p.Time}, {draws,6:0}, {triangles / 1e6,9:0.00}, {bytes,7:0}, {colored,7:0.00}, {calls,6:0.0}"));
        if (List) foreach (string line in _tally.Lines(Most)) Console.WriteLine(line);
        if (List && renderer.Night is { } lights && Night.At(Day.Clock(_places[_place].Time)!.Value)) Console.WriteLine(FormattableString.Invariant($"  lights of far towns: {lights.FarQuads * 2 / 1e6:0.000} M triangles"));
        // a place over its budget of calls says by itself what was called and why OwnDraws left draws to MonoGame: it happens on one computer and not on the next
        bool many = p.Calls > 0 && OwnDraws.On && calls > p.Calls;
        if (Gl || many) foreach (string line in GlCalls.Lines(Counted, draws, many ? 24 : 14)) Console.WriteLine(line);
        if (Gl || many) Console.WriteLine($"  {OwnDraws.Told(_left, Counted)}; {renderer.Own.Draws} own draws in the last frame, asked OpenGL {OwnDraws.Learned} times so far");
        Tell("draws", draws, p.Draws, "0");
        Tell("million triangles", triangles / 1e6, p.Triangles / 1e6, "0.00");
        Tell("bytes", bytes, p.Bytes, "0");
        Tell("times that a pixel is colored", colored, p.Colored, "0.00");
        if (p.Calls > 0 && OwnDraws.On) Tell("calls into OpenGL for each draw", calls, p.Calls, "0.0");
    }

    static void Tell(string what, double now, double most, string form)
    {
        if (now <= most) return;
        Console.WriteLine($"  OVER THE BUDGET of {most.ToString(form, CultureInfo.InvariantCulture)} {what}");
        Environment.ExitCode = 1;
    }
}
