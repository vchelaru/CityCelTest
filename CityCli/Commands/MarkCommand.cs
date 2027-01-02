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
        var args = new Arguments("mark", argv, 0, 1, "drive", "back", "step");
        City.Open();
        var marks = ZMark.Read();
        if (args.Positional.Count == 0) return (marks.Length == 0 ? "no marks: press Z in the game to make one" : string.Join("\n", marks.Select(Line)), 0);
        var mark = marks.FirstOrDefault(m => m.Number.ToString(CultureInfo.InvariantCulture) == args.Positional[0]) ?? throw args.Wrong($"there is no mark {args.Positional[0]}. \"citycli mark\" lists them");
        var region = City.Build();
        Blender.Export(City.ToExport(region));
        if (args.Get("drive") is { } far) return Drive(mark, region, Number(far), Number(args.Get("back") ?? "0"), Number(args.Get("step") ?? ".1"));
        var frames = new List<Color[]>();
        var path = ZMark.Picture(mark.Number);
        path = Path.Combine(Path.GetDirectoryName(path)!, $"{mark.Number}_again.png");
        CityGame.Take(new CityRuns(Shots(mark), Path.GetDirectoryName(path)!, mark.Hour, frames.Add, mark.Size) { Picture = path, Built = CityGame.Play(region) });
        var (count, all) = Flickering(frames, mark.Size, mark.Mouse);
        return ($"{Line(mark)}\n{count} of {all} pixels within {Around} of the mark flicker\n{(mark.Weather is { } w ? $"weather: {w}{(w.Flashes.Length > 0 ? "\nits lightning is not drawn again" : "")}" : "the mark doesn't say its weather: drawn with that of clouds.txt")}\n{path}", 0);
    }

    /// <summary>A mark in a list, and under it what the player wrote about it.</summary>
    static string Line(ZMark m) => $"{m.Number} {m.State} - {m.Under}{(m.Over is { } over ? $", over {over}" : "")}{(m.Note is { } note ? $"\n  note: {note}" : "")}";

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>
    /// What happens to the marked place in each frame while the eye moves: the window around it, which follows it through the picture, which lists of the culling
    /// had its model and in which level of detail, and where depth began. A mark is made standing, and what comes and goes only while driving doesn't show there.
    /// </summary>
    sealed class Watch
    {
        const int Half = 64, Across = 30, Sheet = 600;
        readonly ZMark _mark;
        readonly Vector3 _hit, _stands;
        readonly string _model;
        readonly List<Color[]> _crops = new();
        readonly List<int> _differ = new();
        readonly List<string> _lines = new(), _draws = new();
        public readonly string Folder;
        public CityGame? Game;

        public Watch(ZMark mark)
        {
            _mark = mark;
            var at = System.Text.RegularExpressions.Regex.Matches(mark.Under, @"(?: at|, hit) ([-\d.]+),([-\d.]+),([-\d.]+)");
            if (at.Count < 2) throw new CliError($"mark {mark.Number} has nothing under it: {mark.Under}");
            static Vector3 Point(System.Text.RegularExpressions.Match m) => new(Number(m.Groups[1].Value), Number(m.Groups[2].Value), Number(m.Groups[3].Value));
            (_stands, _hit, _model) = (Point(at[0]), Point(at[1]), mark.Under.Split(" at ")[0]);
            Folder = Path.Combine(Path.GetDirectoryName(ZMark.Picture(mark.Number))!, $"{mark.Number}_drive");
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
        }

        /// <summary>After a frame is in the window. says: what this frame is.</summary>
        public void Drawn(CelRenderer r, string says)
        {
            var device = r.Device;
            int wide = device.PresentationParameters.BackBufferWidth, high = device.PresentationParameters.BackBufferHeight;
            var crop = new Color[4 * Half * Half];
            var at = r.InWindow(_hit);
            if (at is { } p && p.X >= Half && p.Y >= Half && p.X < wide - Half && p.Y < high - Half)
            {
                device.GetBackBufferData(new Rectangle((int)MathF.Round(p.X) - Half, (int)MathF.Round(p.Y) - Half, 2 * Half, 2 * Half), crop, 0, crop.Length);
                for (int i = 0; i < crop.Length; i++) crop[i].A = 255;
            }
            int n = 0;
            if (_crops.Count > 0) for (int i = 0; i < crop.Length; i++) if (Apart(crop[i], _crops[^1][i]) > 40) n++;
            string draws = string.Join(" + ", r.Draws(Game!.Batches, _stands));
            _lines.Add(string.Create(CultureInfo.InvariantCulture, $"{_crops.Count} {says}: place at {at?.X:0},{at?.Y:0} {at?.Z:0.0} m ahead, depth from {r.DepthBegins:0.000} m, {n} pixels differ, drawn by {(draws == "" ? "NOTHING" : draws)}"));
            _differ.Add(n);
            _draws.Add(draws);
            _crops.Add(crop);
        }

        public (string, int) Report(string what)
        {
            File.WriteAllLines(Path.Combine(Folder, "frames.txt"), _lines);
            for (int s = 0; s * Sheet < _crops.Count; s++)
            {
                var part = _crops.Skip(s * Sheet).Take(Sheet).ToList();
                Png.Save(Path.Combine(Folder, $"{s * Sheet:D5}.png"), MarkFilm.Sheet(part, 2 * Half, Across), Across * 2 * Half, (part.Count + Across - 1) / Across * 2 * Half);
            }
            var runs = new List<string>();
            for (int i = 0, from = 0; i <= _draws.Count; i++)
                if (i == _draws.Count || _draws[i] != _draws[from])
                {
                    runs.Add($"{from} to {i - 1}: {(_draws[from] == "" ? "NOTHING" : _draws[from])}");
                    from = i;
                }
            return ($"{_mark.Number} {_mark.State} - {_mark.Under}\n{_crops.Count} frames, {what}.\nWhat drew {_model} there, as model:level of detail:\n  {string.Join("\n  ", runs.Take(60))}{(runs.Count > 60 ? $"\n  and {runs.Count - 60} more changes" : "")}\n"
                + $"Each frame is a line in frames.txt, and {2 * Half} pixels around the place in the sheets, {Across} in a row:\n{Folder}", 0);
        }
    }

    /// <summary>Where the car and the eye of a mark are as they drive along the ground in a straight line, the way the eye looks: from so far back before the mark's place, for so many meters.</summary>
    internal static IEnumerable<(Vector3 Car, Vector3 Eye)> Along(ZMark mark, Func<System.Numerics.Vector2, float> ground, float far, float back, float step)
    {
        var along = Vector3.Normalize(new Vector3(mark.Way.X, mark.Way.Y, 0));
        float from = ground(new(mark.Car.X, mark.Car.Y));
        for (int i = 0; i <= (int)MathF.Round(far / step); i++)
        {
            var by = along * (i * step - back);
            yield return (new(mark.Car.X + by.X, mark.Car.Y + by.Y, mark.Car.Z), mark.Eye + by + new Vector3(0, 0, ground(new(mark.Car.X + by.X, mark.Car.Y + by.Y)) - from));
        }
    }

    /// <summary>The view of the mark from a camera that drives, at the sharpness of the mark (sharp= in its view line), or of a browser for a mark that doesn't say it.</summary>
    static (string, int) Drive(ZMark mark, CityGen.Region region, float far, float back, float step)
    {
        var built = CityGame.Play(region);
        var world = new World(built);
        var watch = new Watch(mark);
        var shots = Along(mark, p => world.GroundAt(p).Height, far, back, step).Select((at, i) =>
            new CityRuns.Shot("", $"mark {mark.Number}", at.Car.X, at.Car.Y, at.Car.Z, Eye: at.Eye, Target: at.Eye + mark.Way, Drawn: r => watch.Drawn(r, string.Create(CultureInfo.InvariantCulture, $"at {i * step - back:0.00} m")), Talk: g =>
            {
                watch.Game = g;
                if (i == 0 && mark.Weather is { } w) g.Restore(w);
                if (mark.Shades is { } around) g.Renderer.ShadesAround = around;
                return true;
            })).ToArray();
        CityGame.Take(new CityRuns(shots, watch.Folder, mark.Hour, null, mark.Size) { Built = built, Film = true, Super = mark.Sharp ?? Sharpness.Playing });
        return watch.Report(string.Create(CultureInfo.InvariantCulture, $"{step} m apart, from {back} m before the mark"));
    }

    static int Apart(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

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
