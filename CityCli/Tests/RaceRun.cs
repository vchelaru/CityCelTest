using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Online;
using Flat = System.Numerics.Vector2;

/// <summary>
/// A race that the host makes up, in the game that the tests share: the row in the window of Esc with the keys and with the gamepad, the map that asks for the start and the end, what it
/// refuses, the page that asks whether to start, each step back, the grid, the countdown, what is off, the end and the times. First alone, then with a second player who is made up. A line for every step.
/// </summary>
static class RaceRun
{
    static System.Net.SocketAddress At(int port) => new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port).Serialize();
    static string F(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>folder: for pictures, or none.</summary>
    public static string Play(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.ChangeTo("kei");
        game.At(13);
        var hubs = game.Region.Plan.Hubs;
        Flat Hub(string name) => hubs.First(h => h.Name == name) is var h ? new((float)h.X, (float)h.Y) : default;
        Flat start = Hub("Alpha") + new Flat(30, 0), end = Hub("Alpha") + new Flat(300, 0);
        game.JumpTo(Hub("Alpha") + new Flat(60, 40));
        var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
        var lines = new List<string>();
        Joining? ann = null;
        Round? told = null;                                              // what the guest heard of the round
        bool carSaid = false;
        Flat? annAt = null;                                              // where the guest says it is; null: at the place that the round gave it
        void Frame()
        {
            if (ann != null)
            {
                if (ann.Joined && !carSaid) { ann.Say(Kind.Car, "cars/kei.txt"u8); carSaid = true; }
                var place = annAt is { } there ? new Place(there, 0) : told?.Begins(ann.Number) ?? new(Hub("Alpha") + new Flat(60, 60), 0);
                ann.Drives(new Pose(place.At.X, place.At.Y, game.Car.Height, place.Heading, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
                ann.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
                while (ann.Next(out var h)) if (h.Kind == Kind.Event && h.From == 0) told = Round.Read(h.Data, game.Events);
            }
            game.RunOneFrame();
        }
        void Frames(double seconds) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < seconds; ) Frame(); }
        bool Wait(Func<bool> until, double most = 20) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < most && !until(); ) Frame(); return until(); }
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Press(Keys key, double seconds = 0) { down.Add(key); Frame(); Frames(seconds); down.Remove(key); Frame(); }
        void Push(Buttons button)
        {
            game.HandPad = new GamePadState(default, default, new GamePadButtons(button), default);
            Frame();
            game.HandPad = default;
            Frame();
        }
        void PushDown()
        {
            game.HandPad = new GamePadState(default, default, default, new GamePadDPad(default, ButtonState.Pressed, default, default));
            Frame();
            game.HandPad = default;
            Frame();
        }
        void Click(Flat place)
        {
            var at = game.OnMap(place);
            foreach (var button in new[] { ButtonState.Released, ButtonState.Pressed, ButtonState.Released })
            {
                game.Hand = new(at.X, at.Y, 0, button, default, default, default, default);
                Frame();
            }
            Frames(.5);                                                  // and no double click with the next one
        }
        string Stage() => game.Round is { } r ? $"{r.Stage}" : "none";
        string Menu() => game.Pause.Open ? game.Pause.Seen : "closed";
        string Off(Place place) => F($"{Flat.Distance(game.Car.InWorld, place.At):F1} m and {MathF.Abs(MathF.IEEERemainder(game.Car.Heading - place.Heading, MathF.Tau)) * 180 / MathF.PI:F0} degrees off");
        // down the window of Esc to a row, with the keys or the D-pad
        bool Row(string row, bool pad)
        {
            for (int i = 0; i < 12 && game.Pause.Seen != $"Main {row}"; i++) { if (pad) PushDown(); else Press(Keys.S); }
            return game.Pause.Seen == $"Main {row}";
        }
        void See(string name, string caption)
        {
            if (folder == null) return;
            _ = caption;                                                 // the sheet of the steps writes it under each picture
            for (int i = 0; i < 3; i++) Frame();
            var see = new Seen(game, () => Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
            game.Components.Add(see);
            Frame();
            game.Components.Remove(see);
            game.Caption = null;
        }
        var notice = typeof(CityGame).GetField("_notice", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        string Tried(Action tries)
        {
            notice.SetValue(game, null);
            tries();
            return game.Noticed ?? "nothing";
        }
        // from the window of Esc to the page that asks whether to start
        void MakeUp()
        {
            Press(Keys.Escape);
            Row("Create a race", false);
            Press(Keys.Enter);
            Click(start);
            Wait(() => game.RaceShown.StartsWith("End,"), 20);
            Click(end);
            Wait(() => game.RaceMade != null, 30);
        }
        try
        {
            Frames(.5);
            // ---- alone: the row, the map that asks, and each step back, with the keys
            Press(Keys.Escape);
            lines.Add($"row: {Row("Create a race", false)}, {Menu()}");
            See("1-menu", "1  Esc: the host creates a race");
            Press(Keys.Enter);
            lines.Add($"asked: menu {Menu()}, map {game.ShowsMap}, {game.RaceShown}");
            Press(Keys.M);
            lines.Add($"M: map {game.ShowsMap}, {game.RaceShown.Split(',')[0]}");
            Press(Keys.Escape);
            lines.Add($"Esc: menu {Menu()}, map {game.ShowsMap}, race {game.RaceShown}");
            Press(Keys.Escape);
            lines.Add($"Esc Esc: menu {Menu()}");
            // ---- with the gamepad: Start, down to the row, A; A chooses where the ring is, B goes back
            Push(Buttons.Start);
            lines.Add($"pad row: {Row("Create a race", true)}");
            Push(Buttons.A);
            lines.Add($"pad asked: map {game.ShowsMap}, {game.RaceShown}");
            Push(Buttons.A);
            Push(Buttons.A);
            Wait(() => game.RaceShown.StartsWith("End,"), 20);
            lines.Add($"pad A: {game.RaceShown.Split(',')[0]}");
            Push(Buttons.B);
            lines.Add($"pad B: {game.RaceShown.Split(',')[0]}, map {game.ShowsMap}");
            Push(Buttons.B);
            lines.Add($"pad B B: menu {Menu()}, map {game.ShowsMap}, race {game.RaceShown}");
            Push(Buttons.B);
            // ---- the start and the end with the mouse, and what is refused
            Press(Keys.Escape);
            Row("Create a race", false);
            Press(Keys.Enter);
            See("2-start", "2  The map asks for the start");
            Click(start);
            Wait(() => game.RaceShown.StartsWith("End,"), 20);
            lines.Add($"start chosen: {game.RaceShown}");
            lines.Add($"end too close: {Tried(() => { Click(start + new Flat(40, 0)); Wait(() => !game.RaceShown.Contains("looks"), 20); })}, {game.RaceShown.Split(',')[0]}");
            See("3-end", "3  Then for the end");
            Click(end);
            Wait(() => game.RaceMade != null, 30);
            var made = game.RaceMade!.Value;
            lines.Add(F($"sure: {game.RaceShown.Split(',')[0]}, menu {Menu()}, says {string.Join(" | ", game.Pause.Said)}"));
            lines.Add(F($"made: start {Flat.Distance(made.Start.At, start):F0} m from the click, end {Flat.Distance(made.End, end):F0} m from the click, grid of {made.Grid.Length}"));
            See("4-sure", "4  The page asks whether to start");
            Press(Keys.Escape);
            lines.Add($"sure Esc: menu {Menu()}, {game.RaceShown.Split(',')[0]}, flags{game.RaceShown.Split("flags")[1].Split(',')[0]}");
            Press(Keys.Escape);
            lines.Add($"sure Esc Esc: {game.RaceShown.Split(',')[0]}");
            Press(Keys.Escape);
            Press(Keys.Escape);
            lines.Add($"left: menu {Menu()}, map {game.ShowsMap}, race {game.RaceShown}");
            // ---- alone it begins too: on the grid, held while it counts down
            MakeUp();
            made = game.RaceMade!.Value;
            Press(Keys.Enter);
            lines.Add($"Start: round {Stage()}, menu {Menu()}, map {game.ShowsMap}");
            Wait(() => game.Jumps, 3);
            Wait(() => !game.Jumps && game.Cover == 0, 20);
            down.Add(Keys.W);
            Frames(.5);
            lines.Add(F($"placed: {Off(made.Grid[0])}, stage {Stage()}, says {game.EventSays.Split(" in ")[0]} in, with W {MathF.Abs(game.Car.Speed):F1} m/s, line to the end {(game.LineTo == made.End ? "yes" : "no")}"));
            See("5-grid", "5  On the grid, while it counts down");
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            Frames(1);
            down.Remove(Keys.W);
            lines.Add(F($"go: stage {Stage()}, moves {(game.Car.Speed > 1 ? "yes" : "no")}, says {game.EventSays.Split("   ")[0]}"));
            lines.Add($"F: says {Tried(() => Press(Keys.F))}");
            // ---- at the end: the time, and it is over; the car stays where it is
            game.Put(made.End + new Flat(-30, 0), 0);
            lines.Add($"before the end: stage {Stage()}");
            game.Put(made.End, 0);
            Wait(() => game.Round is { Stage: Online.Stage.Over }, 5);
            lines.Add($"at the end: stage {Stage()}, winner {game.Round?.Winner}, says {game.Noticed}, lines {System.Text.RegularExpressions.Regex.Replace(game.EventSays, @"\d+:\d\d\.\d", "T")}");
            See("6-end", "6  At the end: who won, and the times");
            var stood = game.Car.InWorld;
            Wait(() => game.Round == null, 15);
            Frames(.5);
            lines.Add(F($"after: round {Stage()}, moved {Flat.Distance(stood, game.Car.InWorld):F0} m, jumps {game.Jumps}"));
            // ---- with a guest: both on the grid beside or behind each other, the guest arrives first, the host after it
            var host = new Host(new LineInMemory(net, At(1)), game.Made(), "Host");
            game.Begin(host);
            ann = new Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "Ann", 2);
            Wait(() => ann.Joined && game.Dashboard.OthersShown != "");
            int a = ann.Number;
            MakeUp();
            made = game.RaceMade!.Value;
            Press(Keys.Enter);
            Wait(() => told != null && !game.Jumps && game.Cover == 0 && game.Round != null, 20);
            var (mine, theirs) = (told!.Begins(0), told.Begins(a));
            var (sin, cos) = MathF.SinCos(mine.Heading);
            var by = theirs.At - mine.At;
            lines.Add(F($"two placed: {Off(mine)}, the guest {MathF.Abs(by.X * cos + by.Y * sin):F1} m behind and {MathF.Abs(by.Y * cos - by.X * sin):F1} m beside, {MathF.Abs(MathF.IEEERemainder(theirs.Heading - mine.Heading, MathF.Tau)) * 180 / MathF.PI:F0} degrees off, its end {Flat.Distance(Race.End(told), made.End):F1} m off"));
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            lines.Add($"map jump: {Tried(() => { Press(Keys.M); var at = game.OnMap(game.Car.InWorld + new Flat(60, 0)); foreach (var b in new[] { ButtonState.Pressed, default, ButtonState.Pressed, default }) { game.Hand = new(at.X, at.Y, 0, b, default, default, default, default); Frame(); } })}, jumps {game.Jumps}");
            if (game.ShowsMap) Press(Keys.M);
            annAt = made.End;
            Wait(() => game.Round is { } r && r.Time[a] > 0, 5);
            lines.Add($"the guest is there: stage {Stage()}, first {game.Round?.First == a}, says {System.Text.RegularExpressions.Regex.Replace(game.Noticed ?? "", @"\d+:\d\d\.\d", "T")}, ends in {(game.Round?.Clock <= TheGrace ? "the grace" : "more")}, lines {System.Text.RegularExpressions.Regex.Replace(game.EventSays, @"\d+:\d\d\.\d|\d+ s", "T")}");
            game.Put(made.End, 0);
            Wait(() => game.Round is { Stage: Online.Stage.Over } && told is { Stage: Online.Stage.Over }, 5);
            lines.Add($"both there: stage {Stage()}, winner {(game.Round?.Winner == a ? "the guest" : $"{game.Round?.Winner}")}, says {game.Noticed}, lines {System.Text.RegularExpressions.Regex.Replace(game.EventSays, @"\d+:\d\d\.\d", "T")}, the guest heard {told?.Stage} {(told?.Winner == a ? "itself" : "another")}");
            Wait(() => game.Round == null, 15);
            // ---- the host stops one from the window of Esc
            annAt = null;
            told = null;
            MakeUp();
            Press(Keys.Enter);
            Wait(() => game.Round is { Stage: Online.Stage.On } && !game.Jumps, 30);
            Press(Keys.Escape);
            lines.Add($"stop row: {Row("Stop the race", false)}, no row to create one {!Row("Create a race", false)}");
            Row("Stop the race", false);
            Press(Keys.Enter);
            Frames(.3);
            lines.Add($"stopped: stage {Stage()}, winner {game.Round?.Winner}, says {game.Noticed}, menu {Menu()}");
            return string.Join('\n', lines);
        }
        finally
        {
            down.Clear();
            game.HandPad = default;
            game.Hand = default;
            game.Caption = null;
            ann?.Dispose();
            if (game.Pause.Open) game.Pause.Show(false);
            ((ITogether)game).Leave();
            for (int i = 0; i < 3; i++) game.RunOneFrame();
        }
    }
    static readonly float TheGrace = new Race().Grace;
}
