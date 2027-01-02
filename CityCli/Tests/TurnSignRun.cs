using System.Numerics;
using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using static System.FormattableString;
using Color = Microsoft.Xna.Framework.Color;

/// <summary>
/// The arrow for the next turn (TurnSign.cs), with a car that drives along the line by itself at 40 km/h. The goal of each drive is a click on the map.
/// "town [folder]": in the town of TurnSignTests, a drive with a turn to the left and one to the right, one with two turns close together, one around a bend without a
/// crossing, and a race, whose notice and plate go under the sign. A line for each thing that a test reads. folder: for pictures.
/// "scan x,y [x,y ...]": in the real city, from where a game begins to each place, each this far from there: where the way turns and by how much.
/// "film folder x,y from x,y,heading [hour] [km/h]": one drive in the real city, and of each turn a film (turn0.raw, 640x360 rgb24, 15 pictures a second, from a
/// second before it shows until two after it went) and pictures (far, near, corner, after).
/// </summary>
static class TurnSignRun
{
    const int Wide = 1280, High = 720, Steps = 8;               // of the physics to a picture
    static readonly System.Globalization.CultureInfo Plain = System.Globalization.CultureInfo.InvariantCulture;

    sealed class Drive(CityGame game)
    {
        public readonly CityGame Game = game;
        readonly List<Keys> _down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        public Action<string>? Picture;                                  // takes one, under a name
        public Color[]? Seen;                                            // the last picture, when Sees

        public bool Sees;
        /// <summary>km/h that it drives at.</summary>
        public float Speed = 40;

        public void Frame()
        {
            if (!Sees) { Game.RunOneFrame(); return; }
            var see = new Seen(Game, () => Seen = Capture.Pixels(Game.GraphicsDevice));
            Game.Components.Add(see);
            Game.RunOneFrame();
            Game.Components.Remove(see);
        }
        public void Frames(double seconds) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < seconds;) Frame(); }
        public bool Wait(Func<bool> until, double most = 30) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < most && !until();) Frame(); return until(); }
        public void Press(Keys key) { _down.Add(key); Frame(); _down.Remove(key); Frame(); }
        public void Hold(Keys key, bool down) { if (down) _down.Add(key); else _down.Remove(key); }

        public void Click(Vector2 place)
        {
            var at = Game.OnMap(place);
            foreach (var button in new[] { ButtonState.Released, ButtonState.Pressed, ButtonState.Released })
            {
                Game.Hand = new(at.X, at.Y, 0, button, default, default, default, default);
                Frame();
            }
            Frames(.5);                                                  // and no double click with the next one
        }

        /// <summary>The car stands at a place, and the line leads to another: M, a click on the map, M.</summary>
        public bool Lead(Vector2 from, float heading, Vector2 to)
        {
            Game.Put(from, heading, "test");
            Wait(() => Game.Cover == 0 && !Game.Jumps, 60);
            Press(Keys.M);
            Click(to);
            Press(Keys.M);
            return Wait(() => Game.LineFound && Game.Destination != null, 30);
        }

        /// <summary>Drives along the line until the car is there, or until one says to stop. each: after every picture, with the seconds of the drive.</summary>
        public string Along(Vector2 goal, Func<float, bool> each, float most = 240)
        {
            var driver = new Traffic.Driver(new Traffic.RoadMap(Game.Region), Game.Cars, goal, Speed / 3.6f, Game.CarNow);
            for (int step = 0; step < most * 120 && !driver.Arrived && !driver.Lost; step++)
            {
                var input = driver.Next(Game.CarNow);
                // below 9 km/h the brake is the reverse gear, which brings the mirror: it rolls there, and waits with the brake that holds
                if (input.Throttle < 0 && MathF.Abs(Game.Car.Speed) < 2.5f) input = input with { Throttle = 0, Stop = input.Throttle < -.3f };
                Game.Drive(input, (float)CarPhysics.Car.Step, step % Steps == Steps - 1);
                Game.FollowWay();
                if (step % Steps != Steps - 1) continue;
                Frame();
                if (!each(step / 120f)) return "stopped";
            }
            return driver.Arrived ? "arrived" : driver.Lost ? "LOST" : "still on the way";
        }
    }

    static Vector2 Read(string text) => text.Split(',') is var p ? new(float.Parse(p[0], Plain), float.Parse(p[1], Plain)) : default;
    static string Side(float angle) => angle > 0 ? "left" : "right";

    public static string Play(string[] a) => a.Length > 0 && a[0] is "scan" or "film" ? City(a) : Town(a.ElementAtOrDefault(1));

    // ------------------------------------------------------------ the town of the test

    static string Town(string? folder)
    {
        CityCli.City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(Wide, High)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.ChangeTo("kei");
        game.At(13);
        var hub = game.Region.Plan.Hubs.First(h => h.Name == "Alpha");
        Vector2 At(float x, float y) => new((float)hub.X + x, (float)hub.Y + y);
        var drive = new Drive(game) { Sees = folder != null };
        if (folder != null) Directory.CreateDirectory(folder);
        void Save(string name) { if (folder != null && drive.Seen is { } seen) Png.Save(Path.Combine(folder, name + ".png"), Array.ConvertAll(seen, c => new Microsoft.Xna.Framework.Color(c, 255)), Wide, High); }
        var lines = new List<string>();

        // one drive: each turn that showed, from where, what the sign said first and last, where its meters were 0, and the pictures without a sign between two turns
        string Driven(string name, Vector2 from, float heading, Vector2 to, Func<bool>? also = null)
        {
            if (!drive.Lead(from, heading, to)) return "no line";
            var goal = game.Destination!.Value;
            var turns = new List<string>();
            (Vector2 Ends, float Angle, float From, float Speed, string First, string Last, float Zero)? now = null;
            int gap = 0, between = -1, shots = 0;
            float begins = float.NaN, last = 0;                          // degrees that the arrow points to the left where the turn begins, and when it goes
            bool falls = false;
            float before = float.MaxValue;
            void Close()
            {
                if (now is not { } n) return;
                turns.Add(Invariant($"{Side(n.Angle)} {MathF.Abs(n.Angle) * 180 / MathF.PI:0} degrees from {n.From:0} m at {n.Speed * 3.6f:0} km/h, says {n.First} to {(n.Last == "" ? "nothing" : n.Last)}, 0 m {(n.Zero < 0 ? "never" : Invariant($"{n.Zero:0} m before it begins"))}, gone {Vector2.Distance(game.Car.InWorld, n.Ends):0} m after its end, points {begins:0} where it begins and {last:0} at last{(falls ? "" : ", METERS GREW")}"));
                begins = float.NaN;
                (now, between, before) = (null, 0, float.MaxValue);
            }
            string ended = drive.Along(goal, _ =>
            {
                var shown = game.TurnShown;
                if (shown is not { } s)
                {
                    Close();
                    if (between >= 0) between++;
                    return also?.Invoke() ?? true;
                }
                if (now is { } old && Vector2.Distance(old.Ends, s.Turn.Ends) > 1) Close();
                if (now == null)
                {
                    if (between > 0 && s.Turn.Meters < Panels.Turn.AtLeast - 5) gap = Math.Max(gap, between);       // it was close enough to show right away
                    (now, falls, shots) = ((s.Turn.Ends, s.Turn.Angle, s.Turn.Meters, game.Car.Speed, s.Says, s.Says, -1), true, 0);
                }
                if (s.Turn.Meters > before + .01f) falls = false;
                before = s.Turn.Meters;
                var n = now!.Value;
                float to = Vector2.Distance(game.Car.InWorld, s.Turn.Begins);
                now = n with { Last = s.Says, Zero = n.Zero < 0 && s.Turn.Meters == 0 ? to : n.Zero };
                if (float.IsNaN(begins) && s.Turn.Meters == 0) begins = s.Points;
                last = s.Points;
                if (shots == 0) { shots = 1; Save($"{name}_turn{turns.Count}_far"); }
                if (shots == 1 && s.Turn.Meters < 12) { shots = 2; Save($"{name}_turn{turns.Count}_corner"); }
                return also?.Invoke() ?? true;
            });
            Close();
            return $"{(turns.Count == 0 ? "no turn" : string.Join("; ", turns))}; {(gap == 0 ? "never without a sign between two" : $"{gap} PICTURES WITHOUT A SIGN BETWEEN TWO")}; {ended}";
        }
        try
        {
            drive.Frames(.5);
            // east on Main, left into Side, right into Mid
            lines.Add("left and right: " + Driven("drive", At(15, 3), 0, At(250, 60)));
            // north on Side, right into Mid, and 34 m further left into Up
            lines.Add("close together: " + Driven("close", At(98.4f, 12), MathF.PI / 2, At(134, 105)));
            // north on Side past Mid, and around the corner where Side ends and Back begins: no crossing
            lines.Add("bend without a crossing: " + Driven("bend", At(98.4f, 75), MathF.PI / 2, At(250, 120)));
            // the goal on the road straight ahead
            lines.Add("straight to the goal: " + Driven("goal", At(15, 3), 0, At(300, 0)));
            // in reverse the mirror takes the place of the sign
            drive.Lead(At(15, 3), 0, At(250, 60));
            drive.Frames(.3);
            string forward = game.TurnShown?.Says ?? "no sign";
            drive.Hold(Keys.S, true);
            drive.Wait(() => game.Car.Gear < 0 && game.TurnShown is { Says: "" }, 6);
            lines.Add($"reverse: forward the sign says {forward}, with the mirror {(game.TurnShown is { } r ? r.Says == "" ? "no sign" : "THE SIGN " + r.Says : "no turn")}");
            drive.Hold(Keys.S, false);
            // a race along Main and into Side: its notice and its plate go under the sign
            game.Put(At(15, 3), 0, "test");
            drive.Frames(.5);
            drive.Press(Keys.Escape);
            for (int i = 0; i < 12 && game.Pause.Seen != "Main Create a race"; i++) drive.Press(Keys.S);
            drive.Press(Keys.Enter);
            drive.Click(At(20, 0));
            drive.Wait(() => game.RaceShown.StartsWith("End,"), 20);
            drive.Click(At(300, 60));
            drive.Wait(() => game.RaceMade != null, 30);
            drive.Press(Keys.Enter);
            drive.Wait(() => game.Jumps, 3);
            drive.Wait(() => !game.Jumps && game.Cover == 0, 20);
            drive.Wait(() => game.Round is { Stage: Online.Stage.On }, 15);
            drive.Wait(() => game.TurnShown != null, 5);
            drive.Frames(.2);
            Save("race");
            static string Top(string plate) => plate.Split(" at ") is { Length: 2 } parts ? "at " + parts[1] : "none";
            lines.Add($"race: sign {(game.TurnShown is { } t ? Side(t.Turn.Angle) + " " + t.Says : "none")}, notice {Top(game.NoticePlate)}, plate of the event {Top(game.EventPlate)}");
        }
        catch (Exception e) { lines.Add("FAILED: " + e); }
        return string.Join('\n', lines);
    }

    // ------------------------------------------------------------ the real city

    static string City(string[] a)
    {
        CityCli.City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(Wide, High)) { Traffic = true });
        game.Runs = new CityRuns(Array.Empty<string>());
        bool film = a[0] == "film";
        string hour = film && a.Length > 5 ? a[5] : "13:00";
        game.Load(GameState.Parse($"state turn\nhour {hour}\nmode free\n")[0]);
        var drive = new Drive(game) { Sees = film, Speed = film && a.Length > 6 ? float.Parse(a[6], Plain) : 40 };
        drive.Wait(() => !game.StateComes && game.Cover == 0 && !game.Jumps, 60);
        for (int i = 0; i < 30; i++) game.RunOneFrame();
        var lines = new Said();
        var home = game.Car.InWorld;
        float homeHeading = game.Car.Heading;
        lines.Add(Invariant($"begins at {home.X:0},{home.Y:0} heading {homeHeading:0.00}"));
        string folder = film ? a[1] : "";
        if (film) Directory.CreateDirectory(folder);
        foreach (string place in film ? [a[2]] : a[1..])
        {
            var (from, heading) = film ? (Read(a[4]), float.Parse(a[4].Split(',')[2], Plain)) : (home, homeHeading);
            var to = film ? Read(place) : home + Read(place);
            if (!drive.Lead(from, heading, to)) { lines.Add(Invariant($"to {to.X:0},{to.Y:0}: no line")); continue; }
            var goal = game.Destination!.Value;
            lines.Add(Invariant($"to {goal.X:0},{goal.Y:0}"));
            Vector2? ends = null;
            int turn = -1, gone = -1, went = -1, pictures = 0;
            bool near = false, corner = false;
            FileStream? file = null;
            (FileStream? File, int Left) tail = default;                 // the film of the turn before, which goes on for two seconds
            var before = new Queue<byte[]>();
            string ended = drive.Along(goal, seconds =>
            {
                var at = game.Car.InWorld;
                var shown = game.TurnShown;
                bool fresh = shown is { } s && (ends is not { } e || Vector2.Distance(s.Turn.Ends, e) > 1);
                var stills = new List<string>();
                if (ends != null && (shown == null || fresh))
                {
                    (gone, went) = (0, turn);
                    lines.Add(Invariant($"turn {turn}: gone at second {seconds:0.0}, {Vector2.Distance(at, ends.Value):0} m after its end"));
                    tail.File?.Dispose();
                    (tail, file, ends) = ((file, 30), null, null);
                }
                if (fresh)
                {
                    var t = shown!.Value.Turn;
                    (turn, ends, pictures, near, corner) = (turn + 1, t.Ends, 0, false, false);
                    lines.Add(Invariant($"turn {turn}: {Side(t.Angle)} {MathF.Abs(t.Angle) * 180 / MathF.PI:0} degrees, begins at {t.Begins.X:0},{t.Begins.Y:0}, shows {t.Meters:0} m before it at {game.Car.Speed * 3.6f:0} km/h, second {seconds:0.0}, car {at.X:0.0},{at.Y:0.0},{game.Car.Heading:0.00}"));
                    if (film) { file = File.Create(Path.Combine(folder, $"turn{turn}.raw")); foreach (var old in before) file.Write(old); before.Clear(); }
                }
                if (shown is { } now)
                {
                    if (++pictures == 3) stills.Add($"turn{turn}_1far");
                    if (!near && now.Turn.Meters <= 80) { near = true; stills.Add($"turn{turn}_2near"); }
                    // in the middle of the turn: the arrow has half of what it had
                    if (!corner && now.Turn.Meters == 0 && MathF.Abs(now.Points) < MathF.Abs(now.Turn.Angle) * 90 / MathF.PI) { corner = true; stills.Add($"turn{turn}_3corner"); }
                }
                if (gone >= 0 && ++gone == 14) stills.Add($"turn{went}_4after");
                if (!film || drive.Seen is not { } all) return true;
                foreach (string moment in stills) Png.Save(Path.Combine(folder, moment + ".png"), Array.ConvertAll(all, c => new Microsoft.Xna.Framework.Color(c, 255)), Wide, High);
                var half = new byte[Wide / 2 * (High / 2) * 3];
                for (int y = 0, o = 0; y < High / 2; y++)
                    for (int x = 0; x < Wide / 2; x++)
                    {
                        Microsoft.Xna.Framework.Color p = all[2 * y * Wide + 2 * x], q = all[2 * y * Wide + 2 * x + 1], r = all[(2 * y + 1) * Wide + 2 * x], s2 = all[(2 * y + 1) * Wide + 2 * x + 1];
                        half[o++] = (byte)((p.R + q.R + r.R + s2.R) / 4);
                        half[o++] = (byte)((p.G + q.G + r.G + s2.G) / 4);
                        half[o++] = (byte)((p.B + q.B + r.B + s2.B) / 4);
                    }
                if (tail is { File: { } ends2, Left: var left })
                {
                    ends2.Write(half);
                    tail = left > 1 ? (ends2, left - 1) : default;
                    if (left <= 1) ends2.Dispose();
                }
                if (file != null) file.Write(half);
                else { before.Enqueue(half); if (before.Count > 15) before.Dequeue(); }
                return !(went >= 1 && gone > 45);                        // two turns are enough for a film
            });
            tail.File?.Dispose();
            file?.Dispose();
            lines.Add(Invariant($"{ended} at {game.Car.InWorld.X:0},{game.Car.InWorld.Y:0}"));
        }
        return string.Join('\n', lines);
    }
}

/// <summary>Lines that are also written to turn-sign.log in the folder for temporary files as they come, for a run that is stopped.</summary>
sealed class Said : List<string>
{
    public new void Add(string line) { base.Add(line); File.AppendAllText(Path.Combine(Path.GetTempPath(), "turn-sign.log"), line + "\n"); }
}
