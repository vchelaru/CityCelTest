using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Online;
using Flat = System.Numerics.Vector2;

/// <summary>
/// The demolition derby in the bowl, hosted in the game that the tests share, with a second player who is made up: the circle alone and with two, the question with keys and with the gamepad,
/// the places, the countdown, the wall, what is off during a round, damage that both tell, the wreck, the winner and the place afterwards. Then the guest starts one. A line for every step.
/// </summary>
static class DerbyRun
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
        var derby = game.Events[0];
        game.JumpTo(derby.Circle);
        game.Put(derby.Circle, 0);
        var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
        var lines = new List<string>();
        Joining? ann = null;
        Round? told = null;                                              // what the guest heard of the round
        bool carSaid = false;
        var annAt = (At: derby.Circle + new Flat(0, 14), Heading: 0f);
        (Flat By, float Turn)? beside = null;                            // or from the own car, in its directions
        void Frame()
        {
            if (ann != null)
            {
                if (ann.Joined && !carSaid) { ann.Say(Kind.Car, "cars/kei.txt"u8); carSaid = true; }
                var (at, heading) = annAt;
                if (beside is var (by, turn))
                {
                    var (sin, cos) = MathF.SinCos(game.Car.Heading);
                    (at, heading) = (game.Car.InWorld + new Flat(cos * by.X - sin * by.Y, sin * by.X + cos * by.Y), game.Car.Heading + turn);
                }
                ann.Drives(new Pose(at.X, at.Y, game.Car.Height, heading, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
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
        string Stage() => game.Round is { } r ? $"{r.Stage}" : "none";
        string Off(Place place) => F($"{Flat.Distance(game.Car.InWorld, place.At):F1} m and {MathF.Abs(MathF.IEEERemainder(game.Car.Heading - place.Heading, MathF.Tau)) * 180 / MathF.PI:F0} degrees off");
        string Dented() => game.Condition < 100 ? "dented" : "whole";
        int Bars() => game.HealthShown.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
        string Wreck(int player)
        {
            var w = game.WreckSeen(player);
            return !w.Wreck ? "whole" : w.FireAhead is { } ahead ? $"a wreck that burns {(ahead > 0 ? "ahead of" : "behind")} the windshield" : "a wreck";
        }
        void See(string name, string caption)
        {
            if (folder == null) return;
            game.Caption = caption;
            for (int i = 0; i < 3; i++) Frame();
            var see = new Seen(game, () => Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
            game.Components.Add(see);
            Frame();
            game.Components.Remove(see);
            game.Caption = null;
        }
        var side = new Knock(new(0, -1), 0, new(-1, 0), 20);             // the host's nose into the guest's left side
        var wall = new CarPhysics.Blow(new(0, .7f, .5f), new(0, -1, 0), 9, 1, 1);           // something solid into the own left side
        try
        {
            // ---- alone
            Wait(() => game.EventShown != "", 10);
            lines.Add($"alone: {game.EventShown}");
            Press(Keys.Enter);
            lines.Add($"alone Enter: {game.EventShown}, round {Stage()}, says {game.Noticed}");
            // ---- with a guest
            var host = new Host(new LineInMemory(net, At(1)), game.Made(), "Host");
            game.Begin(host);
            ann = new Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "Ann", 2);
            Wait(() => ann.Joined && game.Dashboard.OthersShown != "");
            int a = ann.Number;
            Press(Keys.Enter);
            lines.Add($"Enter: {game.EventShown}, round {Stage()}");
            Press(Keys.Escape);
            lines.Add($"Esc: {game.EventShown}, round {Stage()}, menu {(game.Pause.Open ? "open" : "closed")}");
            Push(Buttons.A);
            lines.Add($"A: {game.EventShown}, round {Stage()}");
            See("question", "The question in the circle, with a gamepad");
            Push(Buttons.B);
            lines.Add($"B: {game.EventShown}, round {Stage()}");
            Push(Buttons.A);
            Push(Buttons.A);
            Wait(() => game.Round != null, 3);
            lines.Add($"A A: round {Stage()}, in {string.Join("", game.Round?.In.Select(i => i ? 1 : 0) ?? [])}, wall {(game.GateStands ? "stands" : "none")}");
            Wait(() => told != null, 3);
            if (told != null) annAt = (told.Begins(a).At, told.Begins(a).Heading);
            Wait(() => game.Jumps, 2);
            Wait(() => !game.Jumps && game.Cover == 0, 10);
            Press(Keys.W, .5);
            lines.Add(F($"placed: {Off(game.Round!.Begins(0))}, the guest {Flat.Distance(annAt.At, game.Car.InWorld):F0} m away, {Dented()}, stage {Stage()}, with W {MathF.Abs(game.Car.Speed):F1} m/s"));
            See("countdown", "The countdown, all in their places");
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            lines.Add($"go: stage {Stage()}, hints {game.Dashboard.Hints}");
            // ---- what is off, with a dent to repair
            game.Struck(wall);
            Wait(() => game.Condition < 100 && game.Round!.Health[0] < 1, 5);
            lines.Add(F($"wall: health {game.Round!.Health[0]:F3}, {Dented()}"));
            foreach (var key in new[] { Keys.F, Keys.R, Keys.G, Keys.H })
            {
                var before = game.Car.InWorld;
                Press(key);
                Frames(.2);
                lines.Add(F($"{key}: {Dented()}, moved {Flat.Distance(before, game.Car.InWorld):F1} m, cars {(game.CarsOpen ? "open" : "closed")}, says {game.Noticed}"));
            }
            Push(Buttons.DPadDown);
            Push(Buttons.X);
            lines.Add($"D-pad down, X: {Dented()}, cars {(game.CarsOpen ? "open" : "closed")}");
            // ---- at the wall: it stops the car
            var gate = derby.Gate!.Value;
            var middle = (gate.A + gate.B) / 2;
            game.Put(middle - new Flat(14, 0), 0);
            Press(Keys.W, 4);
            lines.Add(F($"against the wall: the car's middle {gate.A.X - game.Car.InWorld.X:F1} m before it, health {game.Round!.Health[0]:F3}"));
            game.Put(middle - new Flat(16, 1.5f), .25f);
            // ---- the guest is hit, beside the own car
            beside = (new(8, 4.5f), -.6f);
            ann.Say(Kind.Knock, side.Bytes());
            Wait(() => game.Round!.Health[a] < 1, 5);
            Wait(() => told is { } t && t.Health[a] < 1, 3);
            lines.Add(F($"guest hit: health {game.Round!.Health[a]:F3}, told {told?.Health[a]:F3} and {told?.Health[0]:F3}, bars {Bars()}"));
            Frames(1);
            See("bars", "Derby: two cars with health bars, the wall closes the way out");
            ann.Say(Kind.Knock, (side with { Way = new(-1, 0), Theirs = new(0, 1) }).Bytes());           // its nose into a side: nothing
            Frames(1);
            float nose = game.Round!.Health[a];
            ann.Say(Kind.Knock, (side with { Way = new(-1, 0), Theirs = new(-1, 0) }).Bytes());        // nose to nose: a quarter
            Frames(1);
            lines.Add(F($"guest's nose: into a side {nose:F3}, into a nose {game.Round!.Health[a]:F3}"));
            for (int i = 0; i < 3; i++) { ann.Say(Kind.Knock, side.Bytes()); Frames(.6); }
            Wait(() => game.Round is { Stage: Online.Stage.Over }, 5);
            Frames(.2);
            lines.Add($"out: stage {Stage()}, winner {game.Round?.Winner}, why {game.Round?.Why[a]} by {game.Round?.By[a]}, says {game.Noticed}, bars {Bars()}, wall {(game.GateStands ? "stands" : "none")}");
            Wait(() => game.WreckSeen(a).FireAhead != null && game.WreckSeen(a).Balls > 20, 6);
            lines.Add($"wreck: the guest is {Wreck(a)}, the own car {Wreck(0)}");
            Frames(1);
            See("wreck", "Derby: who is out burns, outside the cabin");
            // ---- afterwards
            Wait(() => game.Round == null && !game.Jumps && game.Cover == 0, 15);
            Frames(.5);
            lines.Add(F($"after: round {Stage()}, {Off(derby.After(0, 2))}, {Dented()}, the guest is {Wreck(a)}, hints {game.Dashboard.Hints}"));
            game.Struck(wall);
            Wait(() => game.Condition < 100, 5);
            Press(Keys.F);
            Frames(.3);
            lines.Add($"F afterwards: {Dented()}");
            // ---- the guest starts one: from afar the host doesn't hear, in the circle it does
            beside = null;
            annAt = (derby.Circle + new Flat(40, 0), 0);
            Frames(1);
            ann.Say(Kind.Event, [derby.Number]);
            Frames(1.5);
            lines.Add($"the guest asks from afar: round {Stage()}");
            annAt = (derby.Circle, 0);
            Frames(1.5);
            ann.Say(Kind.Event, [derby.Number]);
            Wait(() => game.Round != null, 4);
            lines.Add($"the guest asks in the circle: round {Stage()}");
            Wait(() => game.Jumps, 3);
            Wait(() => !game.Jumps && game.Cover == 0, 10);
            lines.Add(F($"placed again: {Off(game.Round?.Begins(0) ?? default)}, health {game.Round?.Health[0]:F1} {game.Round?.Health[a]:F1}, {Dented()}"));
            // the guest leaves the game: the host has won
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            ann.Dispose();
            ann = null;
            Wait(() => game.Round is { Stage: Online.Stage.Over }, 20);
            lines.Add($"the guest left: stage {Stage()}, winner {game.Round?.Winner}, why {game.Round?.Why[a]}");
            return string.Join('\n', lines);
        }
        finally
        {
            game.HandPad = default;
            game.Caption = null;
            ann?.Dispose();
            ((ITogether)game).Leave();
            for (int i = 0; i < 3; i++) game.RunOneFrame();
        }
    }
}
