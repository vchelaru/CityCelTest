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
        // the own car has a ram bar, and how many triangles more than a bare one the cars have
        int bare = 0;
        string Noses() => $"own {game.HasBar} {game.Scene.Cars[game.Driven].Body.Model.Triangles - bare}, guest {game.Scene.Others[5 * ann!.Number].Model.Triangles - bare}";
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
        // what the game says to the next thing that is tried, and not to the one before
        var notice = typeof(CityGame).GetField("_notice", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        string Tried(Action tries)
        {
            notice.SetValue(game, null);
            tries();
            return notice.GetValue(game) is ValueTuple<string, double> said ? said.Item1 : "nothing";          // also when a slow frame took longer than the words stay
        }
        // Enter at the spot of a shop, as somebody who stands there
        string Shop(string opens)
        {
            if (game.Story.Book.Spots.FirstOrDefault(p => p.Opens == opens) is not { } spot) return "no such shop";
            game.Put(spot.Place, 0, "place");
            Frames(.3);
            Wait(() => game.Story.Inside == spot && game.Story.SlowEnough, 10);          // on a busy computer that time is a frame or two
            string says = Tried(() => Press(Keys.Enter));
            Frames(.2);
            return $"{(game.PaintMenu.Open || game.BillMenu.Open ? "open" : "closed")}, says {says}";
        }
        // a double click on the open map, which is its jump: 100 m east of the car
        string MapJump()
        {
            var before = game.Car.InWorld;
            int tries = 0;
            Press(Keys.M);
            var at = game.OnMap(before + new Flat(100, 0));
            string says = "nothing";
            for (bool slow = true; slow && says == "nothing"; )
            {
                var clicks = System.Diagnostics.Stopwatch.StartNew();
                says = Tried(() =>
                {
                    foreach (var button in new[] { ButtonState.Pressed, default, ButtonState.Pressed, default })
                    {
                        game.Hand = new(at.X, at.Y, 0, button, default, default, default, default);
                        Frame();
                    }
                });
                slow = clicks.Elapsed.TotalSeconds > .3 && ++tries < 20;            // on a busy computer they can be two clicks for the game
            }
            Frames(.3);
            bool jumps = game.Jumps;
            if (game.ShowsMap) Press(Keys.M);
            return F($"{(jumps ? "jumps" : "no jump")}, moved {Flat.Distance(before, game.Car.InWorld):F1} m, says {says}");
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
            // ---- a ram bar that the guest has bought, and nobody else
            Frames(1);
            bare = game.Scene.Cars[game.Driven].Body.Model.Triangles;
            lines.Add($"noses before: {Noses()}");
            ann.Say(Kind.Load, new Extras(null, true).Bytes());
            Wait(() => game.Scene.Others[5 * ann!.Number].Model.Triangles > bare, 5);
            lines.Add($"noses, the guest bought one: {Noses()}");
            ann.Say(Kind.Load, []);
            Wait(() => game.Scene.Others[5 * ann!.Number].Model.Triangles == bare, 5);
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
            lines.Add($"A A: round {Stage()}, in {string.Join("", game.Round?.In.Select(i => i ? 1 : 0) ?? []).TrimEnd('0')}, wall {(game.GateStands ? "stands" : "none")}");
            Wait(() => told != null, 3);
            if (told != null) annAt = (told.Begins(a).At, told.Begins(a).Heading);
            // the clock of a round is the real one: on a busy computer the countdown could be over before the car is there, and W would drive
            void Again(Online.Stage stage, float clock) { if (game.Round is { } round && round.Stage == stage) typeof(Round).GetProperty(nameof(Round.Clock))!.SetValue(round, clock); }
            void CountAgain() => Again(Online.Stage.Ready, derby.Counts);
            Wait(() => { CountAgain(); return game.Jumps; }, 2);
            Wait(() => { CountAgain(); return !game.Jumps && game.Cover == 0; }, 10);
            Press(Keys.W, .5);
            lines.Add(F($"placed: {Off(game.Round!.Begins(0))}, the guest {Flat.Distance(annAt.At, game.Car.InWorld):F0} m away, {Dented()}, stage {Stage()}, with W {MathF.Abs(game.Car.Speed):F1} m/s"));
            See("countdown", "The countdown, all in their places");
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            lines.Add($"noses in the round: {Noses()}");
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
            for (int i = 0; i < 3; i++) { Frames(Round.Once + .5); ann.Say(Kind.Knock, side.Bytes()); }          // each a crash of its own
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
            lines.Add($"noses afterwards: {Noses()}");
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
            // ---- a shop and the paint shop while it counts down, and the map's jump while it runs: for somebody in it
            lines.Add($"in it, repair shop: {Shop("repair_shop")}");
            lines.Add($"in it, paint shop: {Shop("paint_shop")}");
            lines.Add($"in it, the repair of a quest: {(Tried(() => game.RepairShop(true)) is var refused && game.BillMenu.Open ? "open" : "closed")}, says {refused}");
            game.Put(game.Round!.Begins(0).At, game.Round.Begins(0).Heading, "place");
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            lines.Add($"in it, map jump: {MapJump()}, stage {Stage()}, out {game.Round?.Out[0]}");
            // ---- nobody gets around the wall on the ground: over the low end of the bank beside the floor in the south, and along the end of the bank into the corner in the north
            var edge = Playground.InCity + Playground.OnDerby(Derby.GateHalf);                  // where the bank begins north of the way in
            string Drove() => F($"{gate.A.X - game.Car.InWorld.X:F1} m before the wall, far {derby.Far(game.Car.InWorld):F2}, {(game.Round is { } r && r.Plays(0) ? "plays" : "out")}");
            game.Put(new Flat(edge.X - 4, 2 * derby.Circle.Y - edge.Y - 1), .1f, "place");
            Press(Keys.W, 3.5);
            lines.Add($"over the bank's low end: {Drove()}");
            game.Put(new Flat(gate.B.X - 12, gate.B.Y - 1.6f), .05f, "place");
            Press(Keys.W, 3);
            lines.Add($"into the corner: {Drove()}");
            // ---- the own car leaves the bowl and is out: the shops and the jump stay off until the round is gone
            game.Put(derby.Circle + new Flat(150, 0), 0, "place");
            Wait(() => game.Round is { Stage: Online.Stage.Over }, 5);
            annAt = (derby.After(1, 2).At, 0);                            // where the guest would stand afterwards: beside the own car's place
            lines.Add($"left the bowl: stage {Stage()}, winner {(game.Round?.Winner == a ? "the guest" : "another")}, why {game.Round?.Why[0]}");
            Again(Online.Stage.Over, derby.Shows);                         // or the result is gone before all three were tried
            lines.Add($"out, repair shop: {Shop("repair_shop")}");
            Again(Online.Stage.Over, derby.Shows);
            lines.Add($"out, paint shop: {Shop("paint_shop")}");
            Again(Online.Stage.Over, derby.Shows);
            lines.Add($"out, map jump: {MapJump()}");
            Wait(() => game.Round == null && !game.Jumps && game.Cover == 0, 15);
            Frames(.5);
            lines.Add(F($"after the second: round {Stage()}, {Off(derby.After(0, 2))}, {Dented()}"));
            // ---- a third one
            annAt = (derby.Circle, 0);
            Frames(1.5);
            ann.Say(Kind.Event, [derby.Number]);
            Wait(() => game.Round != null, 4);
            Wait(() => game.Jumps, 3);
            Wait(() => !game.Jumps && game.Cover == 0, 10);
            // the guest leaves the game: the host has won
            Wait(() => game.Round is { Stage: Online.Stage.On }, 8);
            // ---- the plate of the round makes room for the mirror
            string Top() => game.EventPlate.Split(" at ")[^1];
            lines.Add($"plate: top {Top()}");
            down.Add(Keys.S);
            Wait(() => game.Car.Gear < 0, 6);
            Frames(.5);
            lines.Add($"plate in reverse: top {Top()}, gear {game.Car.Gear}");
            down.Remove(Keys.S);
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
