using CarPhysics;
using CityCelTest;
using Stories;
using Traffic;

namespace CityCli.Commands;

/// <summary>
/// Plays a quest of quests/ in a hidden game, and the quests that begin at its end, and saves a picture of each line, of each drive, of each failure with the drive that begins again after it,
/// and one of each move of the camera that shows it from its start to its end.
/// All of them are on one sheet too, each with its number, its point and its row in the spreadsheet.
/// </summary>
static class QuestShow
{
    const float Speed = 40 / 3.6f;
    const int Columns = 4;
    const float End = 14;                                                       // m before the place: the last picture of a drive, before the car is slow in the circle and the next row begins
    /// <summary>The player's name on the sheet: a line says it as it does for somebody who typed one.</summary>
    internal const string Example = "Alex";
    const float Near = 40;                                                      // m around the car that a picture of it can show
    /// <summary>The game of the run before, in a game that stays open, while it is still in the same city.</summary>
    internal static CityGame? _game;
    static readonly float[] OnTheWay = [.02f, .5f, .96f];                       // shares of a drive: its start, its middle and its end, each at the hour that it has there
    static readonly float[] OfAMove = [0, 1 / 3f, 2 / 3f];                      // shares of a move of the camera; its end comes last

    /// <summary>Where on a drive the street lights come on, for a line that somebody says about them: the shares of the way at which they begin to glow and are fully on, each with its hour.
    /// way: the share of the way that was driven and the hour there, from the start of the drive to its end.</summary>
    internal static string Lights(IReadOnlyList<(float Share, double Hour)> way)
    {
        static string At((float Share, double Hour) w) { int minutes = (int)Math.Round(w.Hour * 60); return FormattableString.Invariant($"{w.Share * 100:0} % of the way ({minutes / 60}:{minutes % 60:00})"); }
        if (way.Count == 0) return "";
        if (Night.Lamps(way[0].Hour) > 0) return Night.Lamps(way[^1].Hour) > 0 ? "the street lights are on from the start" : $"the street lights are on at the start and off from {At(way.First(w => Night.Lamps(w.Hour) == 0))}";
        int first = Enumerable.Range(0, way.Count).FirstOrDefault(i => Night.Lamps(way[i].Hour) > 0, -1);
        if (first < 0) return "the street lights are never on";
        int full = Enumerable.Range(first, way.Count - first).FirstOrDefault(i => Night.Lamps(way[i].Hour) >= 1, -1);
        return $"the street lights come on at {At(way[first])} and are {(full < 0 ? "not fully on at the arrival" : $"fully on at {At(way[full])}")}";
    }

    /// <summary>What a quest opens is reached from where it leaves the car: nobody is sent back where they just were. far: meters from the car to the spot that is there after the quest. radius: of its circle.</summary>
    internal static string Reached(float far, float radius) => far <= radius ? "and the car stands in its circle"
        : FormattableString.Invariant($"{far:0} m from where the quest leaves the car{(far < 60 ? ": SO CLOSE THAT THE PLAYER IS SENT BACK, end the quest in its circle" : "")}");

    /// <summary>A hidden game of this city as a new game has it. again: it is the one of the run before, in a game that stays open, and no city was loaded.</summary>
    internal static (CityGame Game, bool Again) Game(CityGen.Region region, Microsoft.Xna.Framework.Point size)
    {
        bool again = OpenGame.Same && _game != null && _game.AsNew();
        var game = _game!;
        if (!again)
        {
            Blender.Export(City.ToExport(region));
            game = CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 0, 0, 0, Map: true)], "out", null, size: size) { Traffic = true });
            game.ShowMap(false);
            game.Runs = new CityRuns(Array.Empty<string>());
        }
        _game = OpenGame.Serves ? game : null;
        return (game, again);
    }

    /// <summary>from: the point that it begins at, or null for its first row. only: it ends where that point does. pad: as a player with a gamepad sees it, and not one with keys. timed: the last line says where the seconds of the run went.</summary>
    public static string Run(CityGen.Region region, string name, string folder, Microsoft.Xna.Framework.Point size, string? from = null, bool only = false, bool pad = false, bool timed = false)
    {
        Directory.CreateDirectory(folder);
        var (times, phase, since0) = (new Dictionary<string, double>(), "the game", System.Diagnostics.Stopwatch.StartNew());     // where the seconds of the run went
        string Phase(string next)
        {
            times[phase] = times.GetValueOrDefault(phase) + since0.Elapsed.TotalSeconds;
            since0.Restart();
            (string was, phase) = (phase, next);
            return was;
        }
        var (game, again) = Game(region, size);
        Phase("rows");
        var (story, taken, cells, panned, failed) = (game.Story, new List<string>(), new List<Microsoft.Xna.Framework.Color[]>(), 1f, 0);
        var (moved, movedAt) = (new List<Microsoft.Xna.Framework.Color[]>(), "");    // the move of the camera that is on its way: what it showed so far, and its row
        var playing = story.Book.Played.Find(q => q.Quest.Name == name)!;
        string? fails = null;                                                   // the failure that shows now
        if (again && from == null) game.ToStart();                              // where a new game has the car
        game.ButtonsLast = pad;
        bool asks = playing.Rows.Any(r => r.Action is SceneActions.Ask);        // it asks the name itself: the player has none until then, as at the first start
        if (!asks) game.Name(Example);
        if (playing.Opens is { } open) Fit(open);
        var later = story.Book.Spots.Where(s => s.Asks && s.After.Contains(name)).ToList();    // spots of talks/ that are there only after it
        string Of(Stories.Spot s) => $"spot {s.Name}{(s.Opens == null ? "" : $" (opens {s.Opens})")}";
        foreach (var s in later) taken.Add($"{Of(s)} waits for {name}: {(story.Waiting.Contains(s) ? "it is THERE before it" : "not there before it")}");
        int jumped = game.Jumped;
        if (playing.Opens is { WithoutAsking: true } && from == null)           // it begins where the car stopped, with no offer, as for a player
        {
            if (story.Playing == null) story.Begin(playing);
            taken.Add(game.Pause.Open ? $"{name} ASKS, though it opens without asking: {game.Pause.Words}" : $"{name} begins without asking");
        }
        else if (playing.Opens != null && from == null)                         // it asks first, as for a player
        {
            if (!game.Pause.Open) story.Begin(playing);
            Picture($"the offer: {game.Pause.Words}");
            Accept();
        }
        else game.PlayQuest(playing, from);
        playing = story.Playing ?? playing;                                     // one with customers: for the one that it goes to
        for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Passes; game.RunOneFrame())
            if (since.Elapsed.TotalMinutes > 3) throw new CliError($"{name} stopped in the rows above {from}");
        if (again && from != null && game.Jumped == jumped && playing.Opens == null)                     // no row above put the car anywhere: it stands where the run before left it
        {
            game.ToStart();
            for (int i = 0; i < 30; i++) game.RunOneFrame();
        }
        int lastRow = -1;
        for (var since = System.Diagnostics.Stopwatch.StartNew(); story.Playing is { } now; game.RunOneFrame())
        {
            if (story.Row != lastRow) { lastRow = story.Row; since.Restart(); }     // what counts is one row: on a busy computer a whole quest takes longer
            if (story.Passes) continue;
            if (only && (now != playing || now.Rows[story.Row].Point != from)) break;
            if (now != playing)
            {
                (playing, failed) = (now, 0);
                since.Restart();
                taken.Add($"the quest {now.Quest.Name} begins");
            }
            if (since.Elapsed.TotalMinutes > 3) throw new CliError($"{now.Quest.Name} stopped at {Where()}");
            if (moved.Count > 0 && game.Panned >= 1) Moved();
            if (game.QuestShop)
            {
                Picture($"the repair shop: {game.BillMenu.Seen}");
                if (game.DamagePercent > 0)                                     // as the player does: the real key, and the car as it is then
                {
                    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
                    if (pad) game.HandPad = new(default, default, 0, 0, [Microsoft.Xna.Framework.Input.Buttons.A]);
                    else down.Add(Microsoft.Xna.Framework.Input.Keys.Enter);
                    game.RunOneFrame();
                    down.Remove(Microsoft.Xna.Framework.Input.Keys.Enter);
                    game.HandPad = default;
                    game.RunOneFrame();
                    while (game.BillMenu.Fills) game.RunOneFrame();              // the bar fills before the panel says that the car is whole
                    Picture($"the repair shop, after {(pad ? "A" : "Enter")}: {game.BillMenu.Seen}");
                }
                game.LeaveShop();
            }
            else if (game.Pause.Open)
            {
                Picture($"asks the name{(game.Pause.Letter != null ? " with letters to choose" : "")}");
                game.Pause.Answer(Example);
            }
            else if (game.Panned < 1)
            {
                if (game.Panned < panned && moved.Count > 0) Moved();           // another move right after the one before
                panned = game.Panned;
                if (moved.Count == 0) movedAt = Where();
                if (game.Cover == 0 && moved.Count < OfAMove.Length && panned >= OfAMove[moved.Count]) moved.Add(Moment(panned));       // covered: the car was just put there
            }
            else if (story.Doing!.Drives)
            {
                if (game.Jumps || game.Cover > 0 || game.Darkens) continue;
                if (fails is { } after)
                {
                    fails = null;
                    Picture($"the drive begins again after {after}");
                }
                if (failed < story.Watched)
                {
                    fails = $"the failure of row {now.Lines[Enumerable.Range(0, story.Row).Where(r => now.Rows[r].Point == now.Rows[story.Row].Point && now.Rows[r].Action is QuestWatch).ElementAt(failed)]}";
                    story.FailNow(failed++);
                }
                else
                {
                    Drive();
                    failed = 0;
                }
            }
            else if (game.StoryView.Talks)
            {
                game.StoryView.Finish();
                Picture($"{(fails == null ? "" : $"{fails}, made to happen: ")}{story.Speaker}{(story.Mood == "" ? "" : $" ({story.Mood})")}: {story.Text}{(game.BoxCutsCar ? ", THE BOX CUTS THE CAR" : "")}");
                game.StoryView.Press();
            }
        }
        if (moved.Count > 0) Moved();
        bool ended = story.Playing == null;
        story.Leave();                                                          // after one point alone: the tests share a game, and what a quest hides would stay hidden
        for (int i = 0; i < 3 || game.Darkens || game.Cover > 0; i++) game.RunOneFrame();
        if (ended) foreach (var s in later) taken.Add($"{Of(s)}: {(story.Waiting.Contains(s) ? $"there after it, {Reach(s)}" : "NOT there after it: what else does it wait for?")}");
        if (ended) Picture("after it");
        game.Name("");
        game.ButtonsLast = false;
        if (playing.Opens != null || story.Book.Played.Find(q => q.Quest.Name == name)!.Opens != null) game.Repair();        // the damage that it waited for: the tests share a game
        Phase("the sheet");
        string sheet = Path.Combine(folder, $"{name}_sheet.png");
        var all = new Sheet(sheet, Columns, cells.Count);
        for (int i = 0; i < cells.Count; i++) all.Add(game.GraphicsDevice, i, cells[i]);
        taken.Add($"{sheet}  all {cells.Count} pictures, each with its number, point and row");
        Phase("");
        if (timed) taken.Add(FormattableString.Invariant($"seconds: {string.Join(", ", times.Where(t => t.Value >= .5).Select(t => $"{t.Key} {t.Value:0}"))}"));
        return string.Join('\n', taken);

        // with the real key or button: the row Accept is the first
        void Accept()
        {
            var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            if (pad) game.HandPad = new(default, default, 0, 0, [Microsoft.Xna.Framework.Input.Buttons.A]);
            else down.Add(Microsoft.Xna.Framework.Input.Keys.Enter);
            game.RunOneFrame();
            down.Remove(Microsoft.Xna.Framework.Input.Keys.Enter);
            game.HandPad = default;
            if (story.Playing == null) throw new CliError($"{name} doesn't begin after its offer: {game.Pause.Seen}");
        }

        // A quest that lies in wait begins where the player's own car stopped, in the state that it waits for. First the car stops there as a new game has it, and nothing may begin.
        // It is wrecked where a new game begins and carried to the place then: what it lost lies there, as a player's car lost it on the way.
        void Fit(QuestActions.Open open)
        {
            void Carry()
            {
                game.CarryTo(open.Spot.Place);
                for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Jumps || game.Cover > 0; game.RunOneFrame())
                    if (since.Elapsed.TotalMinutes > 1) throw new CliError($"{name}: the car never came to {open.Spot.Name}, where it waits");
            }
            if (open.Text != "")
            {
                Carry();
                for (int i = 0; i < 30; i++) game.RunOneFrame();
                taken.Add($"a whole car stops at {open.Spot.Name} with no quest finished: {((story.Playing?.Quest.Name ?? (game.Pause.Open ? game.Pause.Words.Split(" | ")[0] : null)) is { } began ? $"{began} BEGINS, though {name} waits for: {open.Text}" : $"nothing begins, as {name} waits for: {open.Text}")}");
                story.Leave();
                game.Pause.Show(false);
                game.ToStart();
            }
            foreach (var (what, over, _) in open.States)
                for (int hits = 0; what == "damage" && game.DamagePercent <= over; hits++)
                {
                    float was = game.Condition;
                    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 7, 9, 9));
                    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == was && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
                    if (game.Condition == was || hits > 60) throw new CliError($"{name}: the car never got {what} over {over}, which it waits for");
                }
            Carry();
            taken.Add($"the car stands at {open.Spot.Name}{(open.Text == "" ? "" : $", where {name} waits for: {open.Text}")}, with damage {game.DamagePercent} %{(game.LostNear < Near ? FormattableString.Invariant($", and a part that it lost lies {game.LostNear:0} m from it, in the pictures") : "")}");
        }

        string Reach(Stories.Spot s) => Reached(System.Numerics.Vector2.Distance(game.Car.InWorld, s.Place), s.Radius);

        string Where() => story.Playing is { } q ? $"{q.Rows[story.Row].Point}, row {q.Lines[story.Row]}" : "the end";

        // The file is what the player sees. On the sheet it has its number and where it is in the table.
        void Picture(string what)
        {
            string before = Phase("pictures");
            for (int i = 0; i < 12; i++) game.RunOneFrame();                    // the picture is that of the frame before, and rain shows only after some
            string file = Path.Combine(folder, $"{name}_{cells.Count + 1:00}.png");
            Capture.Save(game.GraphicsDevice, file);
            string where = Where(), dark = game.Dark >= 1 ? ", the scene is dark" : "";
            game.Caption = $"{cells.Count + 1:00} {story.Playing?.Quest.Name ?? name}: {where}{(fails != null ? ", FAILS" : what.StartsWith("the drive begins again") ? ", AGAIN" : "")}{(dark == "" ? "" : ", DARK")}";
            for (int i = 0; i < 2; i++) game.RunOneFrame();
            cells.Add(Capture.Pixels(game.GraphicsDevice));
            game.Caption = null;
            taken.Add($"{file}  {where}: {what}{dark}");
            Phase(before);
        }

        // What the camera shows now on its way, with how far it is written on it.
        Microsoft.Xna.Framework.Color[] Moment(float share)
        {
            game.Caption = $"{cells.Count + 1:00} {story.Playing?.Quest.Name ?? name}: {movedAt}, MOVES {share * 100:0} %";
            for (int i = 0; i < 2; i++) game.RunOneFrame();
            game.Caption = null;
            return Capture.Pixels(game.GraphicsDevice);
        }

        // A move of the camera is one picture of four: its start, a third and two thirds of its way, and its end, each at half its size.
        void Moved()
        {
            moved.Add(Moment(1));
            var device = game.GraphicsDevice;
            int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight;
            var all = new Microsoft.Xna.Framework.Color[w * h];
            Array.Fill(all, Microsoft.Xna.Framework.Color.Black);
            for (int c = 0; c < moved.Count; c++)
                for (int y = 0; y < h / 2; y++)
                    for (int x = 0; x < w / 2; x++)
                    {
                        int i = y * 2 * w + x * 2;
                        Microsoft.Xna.Framework.Color p = moved[c][i], q = moved[c][i + 1], r = moved[c][i + w], t = moved[c][i + w + 1];
                        all[(c / 2 * (h / 2) + y) * w + c % 2 * (w / 2) + x] = new((p.R + q.R + r.R + t.R + 2) / 4, (p.G + q.G + r.G + t.G + 2) / 4, (p.B + q.B + r.B + t.B + 2) / 4);
                    }
            string file = Path.Combine(folder, $"{name}_{cells.Count + 1:00}.png");
            using (var picture = new Microsoft.Xna.Framework.Graphics.Texture2D(device, w, h))
            {
                picture.SetData(all);
                using var to = File.Create(file);
                picture.SaveAsPng(to, w, h);
            }
            cells.Add(all);
            taken.Add($"{file}  {movedAt}: the camera moves: {moved.Count} moments of it in one picture, from its start to its end");
            moved.Clear();
            panned = 1;
        }

        void Drive()
        {
            string before = Phase("driving");
            var (quest, goal) = (story.Current!, story.Active(story.Current!)!.Place);
            var driver = new Driver(new RoadMap(game.Region), game.Cars, goal, Speed, game.CarNow);
            for (int i = 0; i < 120; i++) game.RunOneFrame();
            float all = 0, driven = 0, hardest = 0, stood = 0;
            int next = 0;
            var way = new List<(float Share, double Hour)>();                   // for Lights
            var to = story.DrivesTo;                                          // the next row can be a drive too, to another place
            while (story.Doing is { Drives: true } && story.DrivesTo == to)
            {
                game.Drive(driver.Next(game.CarNow), (float)Car.Step, false);   // the frames before each picture put everything where it is
                driven += (float)Car.Step;
                all = Math.Max(all, driver.Left);
                if (all > 0) way.Add((1 - driver.Left / all, game.Day.Hour));
                if (next < OnTheWay.Length && all > 0 && (1 - driver.Left / all >= OnTheWay[next] || next == OnTheWay.Length - 1 && driver.Left < End)) { next++; Picture(FormattableString.Invariant($"driving, {driven:0} s on the way, at {(int)game.Day.Hour}:{(int)(game.Day.Hour % 1 * 60):00}")); }
                if (driver.Lost || driven > Math.Max(400, 3 * all / Speed)) throw new CliError($"{quest.Title}: the way to {goal} ends at {game.Car.InWorld}: {(driver.Lost ? "no road leads there" : driver.Why)}{(driver.Arrived ? "the car stands there, and the quest doesn't go on" : "")}");
                if (driver.Arrived && (stood += (float)Car.Step) > 20) throw new CliError($"{quest.Title}: the car stands at {goal} and the quest doesn't go on: {game.WhyNotThere()}");
                if (driver.Arrived) game.RunOneFrame();                       // after a long way the circle of the place is still on the ground that was loaded at the last picture
                story.Drive(game.Car.InWorld, game.Car.Speed);
                game.FollowWay();
                game.StepQuest((float)Car.Step);
                hardest = Math.Max(hardest, game.DamagePercent);
                if (story.Talk is { Radio: true } && story.Doing is { Drives: true })        // a row "on the way": the drive goes on under it
                {
                    game.StoryView.Finish();
                    Picture(FormattableString.Invariant($"on the way: {story.Speaker}{(story.Mood == "" ? "" : $" ({story.Mood})")}: {story.Text}"));
                    game.StoryView.Press();
                }
                if (story.Talk != null && story.Doing is { Drives: true }) throw new CliError(FormattableString.Invariant($"{quest.Title}: on the way to {goal} the drive failed by itself at {game.Car.InWorld} after {driven:0} s, with {hardest:0} % of damage: {story.Speaker}: {story.Text}"));
            }
            taken.Add(FormattableString.Invariant($"arrived after {driven:0} s at 40 km/h with the traffic, {all:0} m, damage {hardest:0} %"));
            if (Lights(way) is { Length: > 0 } lights) taken.Add(lights);
            Phase(before);
        }
    }
}
