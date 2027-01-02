using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

/// <summary>
/// A flight in the game that the tests share, with the keys and then the gamepad: into the plane, gas until it flies, a turn, down again, and back into the car. A line for every step.
/// Between the frames that read a key, time passes without pictures, with the stick as that frame had it.
/// </summary>
static class FlyRun
{
    static string F(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>Frames until it is so. Not a number of them: a fast computer draws hundreds before a fade of the game is over.</summary>
    static bool Wait(CityGame game, Func<bool> done, double most = 20)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !done() && since.Elapsed.TotalSeconds < most;) game.RunOneFrame();
        return done();
    }

    /// <summary>From a damaged car with a blinker on and hardly any gas into the plane, through a crash's fade, and back in each way. What is seen of the car at each step.</summary>
    public static string Wreck(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.At(13);
        game.Put(new(-600, -600), 3.9f);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Press(Keys key) { down.Add(key); Frames(1); down.Clear(); Frames(1); }
        void To(int card)
        {
            game.Choose(card);
            Wait(game, () => !game.Searches && game.Flies == (card == game.PlaneCard));
        }
        void Say(string step)
        {
            int made = game.CarEffects.Puffs.Made;
            bool blinks = false, dial = false;
            bool flies = game.Flies;
            game.CarEffects.Off = true;                     // no exhaust: only steam is left
            var beat = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 40 || beat.Elapsed.TotalSeconds < .7; i++)      // a beat of the blinker
            {
                Frames(1);
                blinks |= game.BlinkerDrawn;
                dial |= game.SignalShown != "none";
            }
            game.CarEffects.Off = false;
            lines.Add(F($"{step}: flies {flies}, steams {game.CarEffects.Puffs.Made > made}, blinks {blinks}, dial {dial}, condition {game.Condition:F1}, lamps out {game.HeadlampsOut}, wheels {game.WheelsBent}, signal {game.Signal}, {game.GasLiters:F1} l"));
            if (!string.IsNullOrEmpty(folder)) Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"wreck-{step.Replace(' ', '-')}.png"));
        }
        void Hit(float aside) => game.Struck(new CarPhysics.Blow(new(1.5f, aside, .5f), new(-1, 0, 0), 14, 1, 1));
        void Up()
        {
            To(game.PlaneCard);
            var s = game.Plane!.Latest;
            game.Plane.Place(s with { Height = s.Height + 200, Velocity = new(40 * MathF.Cos(s.Heading), 40 * MathF.Sin(s.Heading), 0) });
        }
        try
        {
            Frames(20);
            for (int i = 0; i < 3; i++) { Hit(i * .4f - .4f); Frames(20); }
            Wait(game, () => game.Condition <= 45);
            game.TakeGas(1.52);
            Press(Keys.Q);
            Say("car");
            To(game.PlaneCard);
            Say("plane");
            game.Crash(.3f, "asked");
            Wait(game, () => game.PlaneFades is { Dark: 0, Coming: false });      // in the dark it can't be left
            Say("after the fade");
            To(game.Driven);
            Say("back on the ground");
            Up();
            To(game.Driven);
            Say("back from the air");
            To(game.PlaneCard);
            Press(Keys.R);
            Say("back with R");
            // hit in the moment of the change
            float before = game.Condition;
            game.Choose(game.PlaneCard);
            Hit(.5f);
            Wait(game, () => game.Flies);
            float there = game.Condition;
            Frames(30);
            lines.Add($"a last hit is shown before: {there < before && there == game.Condition}");
            To(game.Driven);
            return string.Join('\n', lines);
        }
        finally { down.Clear(); game.Repair(); game.FillTank(); if (game.Signal > 0) Press(Keys.Q); }
    }

    /// <summary>Pictures of the propeller as it stands, at half and at full throttle, by day and at night: from the front quarter, from the side, from right behind it and
    /// as the player sees it from behind. The plane stays where it is. folder: for the pictures. Says how much of blades and disc each shows.</summary>
    public static string Prop(string folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.Put(new(-600, -600), 3.9f);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Press(Keys key) { down.Add(key); Frames(1); down.Clear(); Frames(1); }
        void To(int card)
        {
            game.Choose(card);
            Wait(game, () => !game.Searches && game.Flies == (card == game.PlaneCard));
        }
        try
        {
            To(game.PlaneCard);
            Frames(200);
            var stands = game.Plane!.Latest;
            var origin = (Flat)typeof(CityGame).GetField("_origin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(game)!;
            var from = stands.Origin + stands.Position - origin;
            Microsoft.Xna.Framework.Vector3 On(float ahead, float left, float up)
            {
                var p = System.Numerics.Vector3.Transform(new(ahead, left, up), stands.Attitude);
                return new(from.X + p.X, from.Y + p.Y, stands.Height + p.Z);
            }
            var views = new (string Name, Microsoft.Xna.Framework.Vector3 Eye, Microsoft.Xna.Framework.Vector3 To)[]
            {
                ("front", On(6.2f, 2.6f, .9f), On(1.2f, 0, .1f)), ("side", On(2.03f, 13, .2f), On(1.2f, 0, .1f)), ("seat", On(.35f, .25f, .62f), On(3, .1f, .45f)), ("behind", default, default),
            };
            foreach (float hour in new[] { 13, 4.9f })
            {
                game.At(hour);
                foreach (var (name, eye, to) in views)
                {
                    bool free = name != "behind";
                    if (free) Press(Keys.C);
                    foreach (float throttle in new[] { 0, .5f, 1 })
                    {
                        if (name is "seat" or "behind" && throttle != 1) continue;
                        for (int i = 0; i < 12; i++)
                        {
                            game.Plane.Place(stands with { Throttle = throttle });
                            if (free) game.Fly.LookAt(eye, to);
                            Frames(1);
                        }
                        Capture.Save(game.GraphicsDevice, Path.Combine(folder, F($"prop-{(hour > 6 ? "day" : "night")}-{name}-{throttle * 100:F0}.png")));
                        if (hour > 6 && name == "front") lines.Add(F($"throttle {throttle}: blades {PropLook.Blades(PropLook.Turns(throttle)):F2}, disc {PropLook.Disc(PropLook.Turns(throttle)):F2}, {game.Renderer.DrawCalls} draws"));
                    }
                    if (free) Press(Keys.C);
                }
            }
            game.Plane.Place(stands);
            return string.Join('\n', lines);
        }
        finally { down.Clear(); To(game.Driven); }
    }

    /// <summary>The dials of the car, and then those of the plane at a few heights over the sea: what the needle and the digits show there. folder: for pictures, or none.</summary>
    public static string Dial(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.At(13);
        game.Put(new(-600, -600), 3.9f);
        var lines = new List<string>();
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void To(int card)
        {
            game.Choose(card);
            Wait(game, () => !game.Searches && game.Flies == (card == game.PlaneCard));
        }
        void See(string name)
        {
            var see = new Seen(game, () =>
            {
                if (game.Flies) lines.Add($"{name}: {game.Dashboard.HeightShown}");
                if (!string.IsNullOrEmpty(folder)) Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"dial-{name}.png"));
            });
            game.Components.Add(see);
            Frames(1);
            game.Components.Remove(see);
        }
        try
        {
            Frames(200);                                    // until its letters have the size of the window
            See("car");
            To(game.PlaneCard);
            Frames(200);
            foreach (float high in new[] { 120, 640, 2350 })
            {
                var s = game.Plane!.Latest;
                game.Plane.Place(s with { Height = high + .5f + game.Plane.Stands, Velocity = new(45 * MathF.Cos(s.Heading), 45 * MathF.Sin(s.Heading), 0) });
                See(F($"{high:F0}"));
            }
            return string.Join('\n', lines);
        }
        finally { To(game.Driven); }
    }

    /// <summary>Crashes at each of these places with the real keys, and says where the plane stands again. places: x,y,degrees of each, with ";" between them, and in the fourth place, in any order:
    /// u takes off again from there, o comes upside down, 2 crashes again at once, p takes a picture. from: where the car begins.</summary>
    public static string Crash(string? folder, string from, string places)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.At(13);
        float[] Of(string text) => text.Split(',').Take(3).Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var at = Of(from);
        game.Put(new(at[0], at[1]), at[2]);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        bool Until(double seconds, Func<bool> done, params Keys[] keys)
        {
            down.AddRange(keys);
            for (int i = 0; i < seconds * 60 && !done(); i++) { game.RunOneFrame(); game.Drive(default, 1 / 60f, seen: false); }
            down.Clear();
            Frames(1);
            return done();
        }
        void Press(Keys key) { down.Add(key); Frames(1); down.Clear(); Frames(1); while (game.Searches) Frames(1); }
        bool Up()
        {
            Press(Keys.Up);
            Until(60, () => game.Plane!.Latest.Velocity.Length() > 28 || game.PlaneFades.Coming);
            return Until(30, () => game.PlaneHeight > 15 || game.PlaneFades.Coming, Keys.S) && !game.PlaneFades.Coming;
        }
        string Crashes(float[] v, bool rolled = false)
        {
            if (v.Length > 2)
            {
                var way = v[2] / 57.29578f;
                PlanePhysics.PlaneState High(float height, bool over = false) => new(new(v[0], v[1]), height, over ? System.Numerics.Quaternion.Normalize(PlanePhysics.PlaneState.Facing(way, 0, MathF.PI)) : PlanePhysics.PlaneState.Facing(way), new(40 * MathF.Cos(way), 40 * MathF.Sin(way), 0), default);
                game.Plane!.Place(High(1500));
                Until(.3, () => false);                                                  // until the land is there
                game.Plane!.Place(High(game.Plane.Below.Height + 45, rolled));
            }
            game.PlaneStoodAgain = null;
            if (v.Length == 0) game.Crash(.3f, "asked");
            if (!Until(60, () => game.PlaneFades.Coming || game.PlaneFades.Dark > 0, Keys.W)) return "no crash";
            string what = game.PlaneFades.What ?? "";
            double worst = 0;
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 30 && game.PlaneStoodAgain == null;) { var t = System.Diagnostics.Stopwatch.StartNew(); Frames(1); worst = Math.Max(worst, t.Elapsed.TotalMilliseconds); }
            string said = game.PlaneStoodAgain ?? "stands nowhere";
            Frames(3);
            said += F($" eye={game.EyeFromCar.Z:F1}");
            Until(5, () => game.PlaneFades.Dark == 0);
            return F($"{what}: {said} worst={worst:F0} fades {game.PlaneFades.Coming}, {game.Plane!.Latest.Velocity.Length():F1} m/s, {game.PlaneHeight:F1} m high");
        }
        try
        {
            Frames(20);
            Press(Keys.G);
            for (int i = 0; i < 20 && game.CarMenu.Chosen != game.PlaneCard; i++) Press(Keys.A);
            Press(Keys.Enter);
            if (!game.Flies) return $"no plane: {game.Noticed}";
            lines.Add(F($"began at {game.Plane!.Latest.InWorld.X:F0},{game.Plane.Latest.InWorld.Y:F0}"));
            int shot = 0;
            foreach (string place in places.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string does = place.Split(',').ElementAtOrDefault(3) ?? "";
                lines.Add($"{place}: {Crashes(Of(place), does.Contains('o'))}");
                if (does.Contains('p') && !string.IsNullOrEmpty(folder))
                {
                    Frames(60);
                    var see = new Seen(game, () => Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"crash-{++shot}.png")));
                    game.Components.Add(see);
                    Frames(1);
                    game.Components.Remove(see);
                }
                if (does.Contains('2')) lines.Add($"second: {Crashes([])}");
                if (does.Contains('u')) lines.Add($"up again: {Up()}, {game.PlaneHeight:F0} m high, {game.PlaneFades.What}");
            }
            return string.Join('\n', lines);
        }
        finally { down.Clear(); }
    }

    /// <summary>At full speed at a house with the real keys: straight on, and past its corner with a turn that begins .6 s before. A line for each, with every picture from the moment that a hit comes: how dark it is, how bright the
    /// picture is, and whether the plane is in the house. folder: for those pictures, or none.</summary>
    public static string Late(string? folder)
    {
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.At(13);
        game.Put(new(-600, -600), 3.9f);
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
        void Press(Keys key) { down.Add(key); Frames(1); down.Clear(); Frames(1); }
        void To(int card)
        {
            for (int i = 0; i < 600 && game.PlaneFades.Dark > 0; i++) Frames(1);
            game.Choose(card);
            for (int i = 0; i < 1800 && (game.Searches || game.Flies != (card == game.PlaneCard)); i++) Frames(1);
        }
        try
        {
            Frames(20);
            To(game.PlaneCard);
            if (!game.Flies) return "no plane";
            var ahead = new PlanePhysics.PlaneAhead(game.Plane!.Values);
            const float High = 14, Run = 130;
            // the first place, going west to east, where the whole plane would be in something, and how far to the side it is before only a wing is
            float? Meets(float y, float from, float to)
            {
                var world = game.Plane!.World;
                for (float x = from; x < to; x += .5f)
                    foreach (var (at, radius) in PlanePhysics.PlaneAhead.Covers)
                        if (world.PushOutFlying(new(x + at.X, y + at.Y), radius, High + at.Z) != Flat.Zero) return x;
                return null;
            }
            (float X, float Y)? wall = null, corner = null;
            for (float y = -100; y < 250 && (wall == null || corner == null); y += 1)
            {
                if (Meets(y, -260, 400) is not { } x || Meets(y, x - Run, x - 1) != null) continue;
                wall ??= (x, y);
                // to the left the way is free for the turn, and straight on only the right wing is in the house
                if (corner == null && Meets(y + 1, x - Run, x + 40) == null && Meets(y + 12, x - 40, x + 60) == null) corner = (x, y);
            }
            lines.Add($"places: wall {wall}, corner {corner}");
            foreach (var (name, place, key) in new[] { ("wall", wall, (Keys?)null), ("wall with a turn", wall, Keys.D), ("corner", corner, Keys.A), ("corner without a turn", corner, null) })
            {
                if (place is not { } to) continue;
                To(game.PlaneCard);
                for (int i = 0; i < 600 && game.PlaneFades.Dark > 0; i++) Frames(1);
                Frames(1);
                var s = game.Plane!.Latest;
                game.Plane.Place(new(new(to.X - Run - s.Origin.X, to.Y - s.Origin.Y), High, PlanePhysics.PlaneState.Facing(0, .01f), new(65, 0, 0), default, 1, Origin: s.Origin));
                int seen = 0;
                bool hits = false, came = false;
                float passed = 0, light = 0;
                var pictures = new List<string>();
                var pixels = new Microsoft.Xna.Framework.Color[1280 * 720];
                var see = new Seen(game, () =>
                {
                    if (game.Plane is not { } p) return;
                    passed = Math.Max(passed, p.Latest.InWorld.X - to.X);
                    var (dark, coming, what) = game.PlaneFades;
                    bool near = p.Latest.InWorld.X > to.X - 30 && p.Latest.InWorld.X < to.X + 20;
                    came |= coming;
                    if (!near || seen > 300) return;          // a fast computer draws one every .5 m
                    bool inside = ahead.Hit(p.Latest, p.World.From(p.Latest.Origin), out _) > PlanePhysics.PlaneAhead.Hard;
                    hits |= inside;
                    game.GraphicsDevice.GetBackBufferData(pixels);
                    light = (float)pixels.Where((_, i) => i % 97 == 0).Average(c => (c.R + c.G + c.B) / 3.0);
                    pictures.Add(F($"{to.X - p.Latest.InWorld.X:F1} m dark {dark:F2} light {light:F0}{(inside ? " inside" : "")}"));
                    if (!string.IsNullOrEmpty(folder)) Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name.Replace(' ', '-')}-{seen:00}.png"));
                    seen++;
                });
                game.Components.Add(see);
                for (int i = 0; i < 4000 && passed < 40 && !(came && seen > 0 && light == 0); i++)
                {
                    down.Clear();
                    if (key is { } k && game.Plane.Latest.InWorld.X > to.X - 65 * .6f) down.Add(k);
                    Frames(1);
                }
                Frames(4);
                down.Clear();
                game.Components.Remove(see);
                if (!came) lines.Add(F($"{name} ended at {game.Plane?.Latest.InWorld} {game.PlaneHeight:F1} {game.Plane?.Latest.Velocity} {game.PlaneFades}"));
                lines.Add(F($"{name}: crash {came}, passed {passed:F0} m, {string.Join("; ", pictures)}"));
            }
            if (!string.IsNullOrEmpty(folder)) File.WriteAllLines(Path.Combine(folder, "late.txt"), lines);
            return string.Join('\n', lines);
        }
        finally { down.Clear(); To(game.Driven); }
    }

    /// <summary>folder: for pictures, or none. at: where it begins, as x,y. Nothing: where the car stands at the start.</summary>
    public static string Play(string? folder, string? at)
    {
        if (folder == "") folder = null;
        City.Open();
        var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
        game.Runs = new CityRuns(Array.Empty<string>());
        game.At(13);
        if (at?.Split(';')[0].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() is { Length: >= 2 } place) game.Put(new(place[0], place[1]), place.ElementAtOrDefault(2));
        var lines = new List<string>();
        var down = (List<Keys>)typeof(Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        void Frame() => game.RunOneFrame();
        // the keys are down for so many seconds of the game
        void Hold(double seconds, params Keys[] keys) => Until(seconds, () => false, keys);
        bool Until(double seconds, Func<bool> done, params Keys[] keys)
        {
            down.AddRange(keys);
            Frame();
            for (int i = 0; i < seconds * 60 && !done(); i++) { game.Drive(default, 1 / 60f, seen: false); if (i % 300 == 299) Frame(); }
            Frame();
            down.Clear();
            Frame();
            return done();
        }
        void Press(Keys key) { down.Add(key); Frame(); down.Clear(); Frame(); while (game.Searches) Frame(); }
        void Pad(Buttons button, Flat stick = default, float gas = 0, double seconds = 0)
        {
            game.HandPad = new GamePadState(new(new(stick.X, stick.Y), default), new(0, gas), new GamePadButtons(button), default);
            Frame();
            for (int i = 0; i < seconds * 60; i++) game.Drive(default, 1 / 60f, seen: false);
            game.HandPad = default;
            Frame();
            while (game.Searches) Frame();
        }
        // with G and the keys of that screen to this card, or with X, the d-pad and A
        void Choose(int card, bool pad = false, string? see = null)
        {
            if (pad) Pad(Buttons.X); else Press(Keys.G);
            if (!game.CarsOpen) { lines.Add($"the screen with the cars is closed, {game.Noticed}"); return; }
            lines.Add($"marked: {(game.CarMenu.Chosen == game.PlaneCard ? "plane" : game.CarMenu.Chosen)}");
            for (int i = 0; i < 20 && game.CarMenu.Chosen != card; i++) if (pad) Pad(Buttons.DPadLeft); else Press(Keys.A);
            if (see != null) See(see);
            if (pad) Pad(Buttons.A); else Press(Keys.Enter);
        }
        string Kept() => F($"car {game.Driven}, condition {game.Condition:F1}, {game.GasLiters:F1} l");
        string Now() => game.Plane is not { } p ? F($"car at {game.Car.InWorld.X:F0}, {game.Car.InWorld.Y:F0}")
            : F($"{p.Latest.InWorld.X:F0}, {p.Latest.InWorld.Y:F0}, {game.PlaneHeight:F1} m high, {new Flat(p.Latest.Velocity.X, p.Latest.Velocity.Y).Length():F1} m/s, heading {p.Latest.Heading * 57.3f:F0}, bank {p.Latest.BankLeft * 57.3f:F0}, climbs {p.Latest.Velocity.Z:F1}");
        int shot = 0;
        void See(string name)
        {
            if (folder == null) return;
            for (int i = 0; i < 20; i++) Frame();
            var see = new Seen(game, () => Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{++shot:00}-{name}.png")));
            game.Components.Add(see);
            Frame();
            game.Components.Remove(see);
        }
        try
        {
            for (int i = 0; i < 20; i++) Frame();
            lines.Add($"car: {Now()}, hints {game.Hints}");
            var left = game.Car.InWorld;
            if (at?.Contains(';') != true && at?.EndsWith("time") != true)
            {
                // L and B were for the plane once
                Press(Keys.L);
                Pad(Buttons.B);
                lines.Add($"L, B: flies {game.Flies}, cars {game.CarsOpen}");
                game.Struck(new CarPhysics.Blow(new(0, .7f, .5f), new(0, -1, 0), 9, 1, 1));
                game.AddGas(-10);
                Wait(game, () => game.Condition < 100);
                lines.Add($"before: {Kept()}");
            }
            Choose(game.PlaneCard, see: "choice");
            lines.Add(F($"G: flies {game.Flies}, {game.Noticed ?? "no notice"}, {Now()}, car was {Flat.Distance(left, game.Car.InWorld):F0} m away"));
            if (at?.EndsWith("time") == true)
            {
                // the same place from the car and from 300 m: ms of a frame with the card's work, draws, for PLANE.md
                string Time(string what)
                {
                    var pixel = new Microsoft.Xna.Framework.Color[1280 * 720];
                    var took = new List<double>();
                    long draws = 0;
                    var see = new Seen(game, () => { draws = game.GraphicsDevice.Metrics.DrawCount; game.GraphicsDevice.GetBackBufferData(pixel); });
                    game.Components.Add(see);
                    for (int i = 0; i < 260; i++) { var t = System.Diagnostics.Stopwatch.StartNew(); Frame(); if (i >= 60) took.Add(t.Elapsed.TotalMilliseconds); }
                    game.Components.Remove(see);
                    took.Sort();
                    return F($"time {what}: median {took[took.Count / 2]:F1} ms, p95 {took[took.Count * 95 / 100]:F1} ms, {draws} draws, {Now()}");
                }
                game.IsFixedTimeStep = false;
                Choose(game.Driven);
                Hold(1);
                for (int i = 0; i < 100; i++) Frame();
                lines.Add(Time("car"));
                Choose(game.PlaneCard);
                var s = game.Plane!.Latest;
                game.Plane.Place(new(new(left.X - s.Origin.X - 300, left.Y - s.Origin.Y), s.Height + 300, PlanePhysics.PlaneState.Facing(0), new(45, 0, 0), default, Origin: s.Origin));
                Press(Keys.Up);
                for (int i = 0; i < 60; i++) { Frame(); }
                lines.Add(Time("plane"));
                See("time");
                return string.Join('\n', lines);
            }
            if (at?.Contains(';') == true)
            {
                foreach (string one in at.Split(';').Skip(1))
                {
                    var v = one.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    game.Put(new(v[0], v[1]), v[2]); lines.Add($"at {game.Car.InWorld}");
                    for (int i = 0; i < 5; i++) Frame();
                    game.Choose(game.PlaneCard);
                    for (int i = 0; i < 400 && !game.Flies && game.Searches; i++) Frame();
                    lines.Add(F($"{one}: {game.Flies} {game.PlaneFound} {game.Noticed}"));
                }
                return string.Join('\n', lines);
            }
            if (!game.Flies) return string.Join('\n', lines);
            Hold(1);
            lines.Add($"hints: {game.Hints}");
            See("ground");
            Press(Keys.Up);
            bool up = Until(40, () => game.PlaneHeight > 15 || game.PlaneFades.Coming);
            lines.Add($"Up: up {up && !game.PlaneFades.Coming}, {Now()}, fades {game.PlaneFades}");
            See("up");
            Hold(3, Keys.S);
            lines.Add($"S: {Now()}");
            See("climbs");
            Hold(3, Keys.A);
            lines.Add($"A: {Now()}");
            down.Add(Keys.A); See("banks"); down.Clear();
            Hold(3);
            float height = game.PlaneHeight + 0;
            lines.Add($"nothing: {Now()}");
            lines.Add(F($"dial: {game.Status}; {game.Plane!.Latest.Height - game.Plane.Stands:F0} over the sea, {game.PlaneHeight:F0} over the ground"));
            // at full engine down to the ground and along it, and up again (#100)
            bool landed = Until(60, () => game.PlaneHeight < .3f || game.PlaneFades.Coming, Keys.W);
            lines.Add($"full W: down {landed && !game.PlaneFades.Coming}, {Now()}");
            See("full-down");
            float high = 0;
            Until(2, () => { high = Math.Max(high, game.PlaneHeight); return game.PlaneFades.Coming; }, Keys.W);
            lines.Add(F($"full W held: up to {high:F1} m, {Now()}, fades {game.PlaneFades}"));
            Until(20, () => game.PlaneHeight > 60 || game.PlaneFades.Coming, Keys.S);
            lines.Add($"full S: {Now()}, fades {game.PlaneFades}");
            Press(Keys.Down);
            lines.Add($"low: {Now()}");
            Press(Keys.Down);
            Hold(4);
            lines.Add($"Down: {Now()}");
            Until(90, () => game.PlaneHeight < .1f || game.PlaneFades.Coming, Keys.W);
            lines.Add($"W: {Now()}, fades {game.PlaneFades}");
            See("down");
            Until(30, () => game.Plane?.Latest.Velocity.Length() < .1f || game.PlaneFades.Coming, Keys.Down);
            Hold(1, Keys.Down);
            lines.Add($"Down brakes: {Now()}, fades {game.PlaneFades}");
            Choose(game.PlaneCard);
            lines.Add($"plane to plane: flies {game.Flies}");
            Choose(game.Driven);
            lines.Add($"after: {Kept()}");
            lines.Add($"G back: flies {game.Flies}, {Now()}, {(game.CarNow.Blocked() ? "in something" : "free")}");
            See("car");

            // the same with the gamepad, and out of it in the air
            left = game.Car.InWorld;
            Choose(game.PlaneCard, pad: true);
            lines.Add(F($"X: flies {game.Flies}, {game.Noticed ?? "no notice"}, {Now()}"));
            for (int i = 0; i < 40 && game.Flies && game.PlaneHeight < 15 && !game.PlaneFades.Coming; i++) Pad(0, gas: 1, seconds: 1);
            lines.Add($"RT: {Now()}, hints {game.Hints}");
            Pad(0, new(0, -1), 1, 5);
            lines.Add($"stick back: {Now()}");
            Pad(0, new(1, 0), .5f, 4);
            lines.Add($"stick right: {Now()}");
            for (int i = 0; i < 240 && game.PlaneHeight > .3f && !game.PlaneFades.Coming; i++) Pad(0, new(0, 1), 1, .25);
            lines.Add($"stick forward, RT: {Now()}, fades {game.PlaneFades}");
            Pad(0, new(0, 1), 1, 1);
            lines.Add($"stick forward held: {Now()}, fades {game.PlaneFades}");
            Pad(0, new(0, -1), 1, 6);
            lines.Add($"stick back again: {Now()}, fades {game.PlaneFades}");
            Choose(game.Driven, pad: true);
            Wait(game, () => !game.Flies);                  // left in the air: a jump, under its dark cover
            for (int i = 0; i < 90; i++) Frame();
            lines.Add(F($"X back: flies {game.Flies}, {Now()}, {Flat.Distance(left, game.Car.InWorld):F1} m from where the car was, {(game.CarNow.Blocked() ? "in something" : "free")}"));

            // out of it into another car, on the ground and in the air, and then the first car as it was
            int own = game.Driven, other = own == 1 ? 2 : 1;
            Choose(game.PlaneCard);
            var stood = game.Plane!.Latest.InWorld;
            Choose(other);
            lines.Add(F($"other on the ground: flies {game.Flies}, {Kept()}, {Flat.Distance(stood, game.Car.InWorld):F1} m from the plane, {(game.CarNow.Blocked() ? "in something" : "free")}"));
            left = game.Car.InWorld;
            Choose(game.PlaneCard);
            Press(Keys.Up);
            Until(40, () => game.PlaneHeight > 15 || game.PlaneFades.Coming);
            Choose(own);
            Wait(game, () => !game.Flies);                  // left in the air: a jump, under its dark cover
            for (int i = 0; i < 90; i++) Frame();
            lines.Add(F($"own in the air: flies {game.Flies}, {Flat.Distance(left, game.Car.InWorld):F1} m from where the car was, {(game.CarNow.Blocked() ? "in something" : "free")}"));
            lines.Add($"at the end: {Kept()}");
            return string.Join('\n', lines);
        }
        finally { down.Clear(); game.HandPad = default; }
    }
}
