using System.Numerics;
using CityCelTest;
using CityCli;
using static System.FormattableString;

/// <summary>
/// MOCK: the three looks of the arrow for the next turn (TurnMock.cs), in the real city, with a car that drives to a place by itself at 40 km/h.
/// "scan x,y [x,y ...]": drives from where a game begins to each place, each this far from there, and says where the way turns and by how much.
/// "film folder x,y [from x,y,heading]": one drive, and every moment of it drawn in each look: of each turn a film (look1_turn0.raw, 640x360 rgb24, 15 pictures a second)
/// and four pictures (far, near, corner, after).
/// </summary>
static class TurnArrowRun
{
    const int Wide = 1280, High = 720, Steps = 8;               // of the physics to a picture

    public static string Play(string[] a)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(Wide, High)) { Traffic = true });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Load(GameState.Parse("state turn\nhour 13:00\nmode free\n")[0]);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.StateComes || game.Cover != 0 || game.Jumps) && since.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
        for (int i = 0; i < 30; i++) game.RunOneFrame();
        var lines = new Said();
        var home = game.Car.InWorld;
        float homeHeading = game.Car.Heading;
        Vector2 Read(string text) => text.Split(',') is var p ? new(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)) : default;
        lines.Add(Invariant($"begins at {home.X:0},{home.Y:0} heading {homeHeading:0.00}"));
        bool film = a[0] == "film";
        string folder = film ? a[1] : "";
        if (film) Directory.CreateDirectory(folder);
        foreach (string place in film ? [a[2]] : a[1..])
        {
            var (from, heading) = (home, homeHeading);
            if (film && a.Length > 4) (from, heading) = (Read(a[4]), float.Parse(a[4].Split(',')[2], System.Globalization.CultureInfo.InvariantCulture));
            game.Put(from, heading, "test");
            for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.Cover != 0 || game.Jumps) && since.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
            var goal = (film && a.Length > 4 ? Vector2.Zero : home) + Read(place);
            game.LeadTo(goal);
            game.TurnLook = 1;
            game.TurnStill = true;
            if (film && a.Length > 3) game.TurnPretend = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.LineFound && since.Elapsed.TotalSeconds < 30;) game.RunOneFrame();
            lines.Add(Invariant($"to {goal.X:0},{goal.Y:0}: line {(game.LineFound ? "found" : "NOT found")}"));
            var driver = new Traffic.Driver(new Traffic.RoadMap(game.Region), game.Cars, goal, 40 / 3.6f, game.CarNow);
            Vector2? turnAt = null;
            int turn = -1, since_ = 0, gone = -1, draws = 0, went = -1;
            bool shown = false, near = false, corner = false;
            var files = new FileStream?[4];
            var tails = new (FileStream? File, int Left)[4];            // the film of the turn before, which goes on for two seconds
            var before = new Queue<byte[]>[4];
            for (int i = 1; i < 4; i++) before[i] = new();
            for (int step = 0; step < 120 * 240 && !driver.Arrived && !driver.Lost; step++)
            {
                game.Drive(driver.Next(game.CarNow), (float)CarPhysics.Car.Step, step % Steps == Steps - 1);
                game.FollowWay();
                if (step % Steps != Steps - 1) continue;
                var at = game.Car.InWorld;
                game.RunOneFrame();
                if (step < Steps) lines.Add(Invariant($"a picture moves the car by {Vector2.Distance(at, game.Car.InWorld):0.000} m"));
                var now = game.TurnNow;
                bool shows = now is { Shown: true }, fresh = shows && (!shown || Vector2.Distance(now!.Value.Turn.At, turnAt!.Value) > 10);
                var stills = new List<string>();
                if (shown && (!shows || fresh))
                {
                    (gone, went) = (0, turn);
                    lines.Add(Invariant($"turn {turn}: gone at second {step / 120f:0.0}, {Vector2.Distance(at, turnAt!.Value):0} m from its corner, {draws} draws more at most"));
                    if (film) for (int look = 1; look < 4; look++) { tails[look].File?.Dispose(); tails[look] = (files[look], 30); files[look] = null; }
                }
                if (fresh)
                {
                    (turn, turnAt, since_, near, corner) = (turn + 1, now!.Value.Turn.At, 0, false, false);
                    lines.Add(Invariant($"turn {turn}: {now.Value.Turn.Angle * 180 / MathF.PI:0} degrees (left is +) at {turnAt.Value.X:0},{turnAt.Value.Y:0}, shows {now.Value.Turn.Meters:0} m before it at {game.Car.Speed * 3.6f:0} km/h, second {step / 120f:0.0}, car {at.X:0.0},{at.Y:0.0},{game.Car.Heading:0.00}"));
                    if (film) for (int look = 1; look < 4; look++) { files[look] = File.Create(Path.Combine(folder, $"look{look}_turn{turn}.raw")); foreach (var old in before[look]) files[look]!.Write(old); before[look].Clear(); }
                }
                if (shows) since_++;
                if (shows && since_ == 8) stills.Add($"turn{turn}_1far");
                if (shows && !near && now!.Value.Turn.Meters <= 35) { near = true; stills.Add($"turn{turn}_2near"); }
                if (shows && !corner && now!.Value.Turn.Meters <= 6) { corner = true; stills.Add($"turn{turn}_3corner"); }
                if (gone >= 0 && ++gone == 14) stills.Add($"turn{went}_4after");
                shown = shows;
                if (!film) { draws = Math.Max(draws, game.TurnDraws); continue; }
                for (int look = 1; look < 4; look++)
                {
                    // what is read is the picture before the last one
                    game.TurnLook = Math.Min(look + 1, 3);
                    game.RunOneFrame();
                    draws = Math.Max(draws, game.TurnDraws);
                    if (look == 1 && step % 240 == Steps - 1) lines.Add(Invariant($"second {step / 120f:0}: car {at.X:0.0},{at.Y:0.0},{game.Car.Heading:0.00} {game.Car.Speed * 3.6f:0} km/h, next {(now is { } n ? Invariant($"{n.Turn.Angle * 180 / MathF.PI:0} degrees in {n.Turn.Meters:0} m") : "none")}"));
                    var all = Capture.Pixels(game.GraphicsDevice);
                    foreach (string moment in stills) Png.Save(Path.Combine(folder, $"look{look}_{moment}.png"), all, Wide, High);
                    var half = new byte[Wide / 2 * (High / 2) * 3];
                    for (int y = 0, o = 0; y < High / 2; y++)
                        for (int x = 0; x < Wide / 2; x++)
                        {
                            Microsoft.Xna.Framework.Color p = all[2 * y * Wide + 2 * x], q = all[2 * y * Wide + 2 * x + 1], r = all[(2 * y + 1) * Wide + 2 * x], s = all[(2 * y + 1) * Wide + 2 * x + 1];
                            half[o++] = (byte)((p.R + q.R + r.R + s.R) / 4);
                            half[o++] = (byte)((p.G + q.G + r.G + s.G) / 4);
                            half[o++] = (byte)((p.B + q.B + r.B + s.B) / 4);
                        }
                    // a second before it shows, and two after it went
                    if (tails[look] is { File: { } tail, Left: var left })
                    {
                        tail.Write(half);
                        tails[look] = left > 1 ? (tail, left - 1) : default;
                        if (left <= 1) tail.Dispose();
                    }
                    if (files[look] is { } open) open.Write(half);
                    else { before[look].Enqueue(half); if (before[look].Count > 15) before[look].Dequeue(); }
                }
                game.TurnLook = 1;
                if (went >= 1 && gone > 45) break;                       // two turns are enough for a film
            }
            foreach (var t in tails) t.File?.Dispose();
            foreach (var f in files) f?.Dispose();
            lines.Add(Invariant($"{(driver.Arrived ? "arrived" : driver.Lost ? "LOST" : "still on the way")} at {game.Car.InWorld.X:0},{game.Car.InWorld.Y:0}"));
        }
        game.TurnLook = 0;
        game.TurnStill = false;
        game.TurnPretend = 0;
        game.LeadTo(null);
        return string.Join('\n', lines);
    }
}

/// <summary>Lines that are also written to turn-arrow.log in the folder of the run as they come, for a run that is stopped.</summary>
sealed class Said : List<string>
{
    public new void Add(string line) { base.Add(line); File.AppendAllText(Path.Combine(Path.GetTempPath(), "turn-arrow.log"), line + "\n"); }
}
