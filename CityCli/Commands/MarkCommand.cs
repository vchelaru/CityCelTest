using System.Globalization;
using CityCelTest;
using Microsoft.Xna.Framework;

namespace CityCli.Commands;

/// <summary>Looks at a place marked with Z again, and measures how much flickers there.</summary>
static class MarkCommand
{
    const int Frames = 16, Around = 40;
    const float Step = .003f;                    // meters per frame: so little that edges stay put, and only what flickers changes

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("mark", argv, 0, 1);
        City.Open();
        var marks = ZMark.Read();
        if (args.Positional.Count == 0) return (marks.Length == 0 ? "no marks: press Z in the game to make one" : string.Join("\n", marks.Select(m => $"{m.Number} {m.State} - {m.Under}")), 0);
        var mark = marks.FirstOrDefault(m => m.Number.ToString(CultureInfo.InvariantCulture) == args.Positional[0]) ?? throw args.Wrong($"there is no mark {args.Positional[0]}. \"citycli mark\" lists them");
        var region = City.Build();
        Blender.Export(City.ToExport(region));
        var frames = new List<Color[]>();
        var path = ZMark.Picture(mark.Number);
        path = Path.Combine(Path.GetDirectoryName(path)!, $"{mark.Number}_again.png");
        CityGame.Take(new CityRuns(Shots(mark), Path.GetDirectoryName(path)!, mark.Hour, frames.Add, mark.Size) { Picture = path, Built = CityGame.Play(region) });
        var (count, all) = Flickering(frames, mark.Size, mark.Mouse);
        return ($"{mark.Number} {mark.State} - {mark.Under}\n{count} of {all} pixels within {Around} of the mark flicker\n{(mark.Weather is { } w ? $"weather: {w}{(w.Flashes.Length > 0 ? "\nits lightning is not drawn again" : "")}" : "the mark doesn't say its weather: drawn with that of clouds.txt")}\n{path}", 0);
    }

    /// <summary>The view of the mark in its weather, then a slow move ahead.</summary>
    public static CityRuns.Shot[] Shots(ZMark m) => Enumerable.Range(0, Frames).Select(i => m.Eye + m.Way * Step * i)
        .Select(eye => new CityRuns.Shot("", $"mark {m.Number}", m.Car.X, m.Car.Y, m.Car.Z, Eye: eye, Target: eye + m.Way, Talk: g =>
        {
            if (m.Weather is { } w) g.Restore(w);
            if (m.Shades is { } around) g.Renderer.ShadesAround = around;
            return true;
        })).ToArray();

    /// <summary>Pixels near the mark that change and then change back.</summary>
    public static (int Count, int All) Flickering(IReadOnlyList<Color[]> frames, Point size, Point at, int around = Around)
    {
        static int Apart(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        int count = 0, all = 0;
        for (int y = 0; y < size.Y; y++)
            for (int x = 0; x < size.X; x++)
            {
                if ((long)(x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y) > (long)around * around) continue;
                all++;
                int i = y * size.X + x;
                for (int k = 2; k < frames.Count; k++)
                    if (Apart(frames[k - 2][i], frames[k - 1][i]) > 40 && Apart(frames[k - 1][i], frames[k][i]) > 40 && Apart(frames[k - 2][i], frames[k][i]) < 16) { count++; break; }
            }
        return (count, all);
    }
}
