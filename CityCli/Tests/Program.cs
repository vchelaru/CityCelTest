using System.Text.Json;
using System.Text.RegularExpressions;
using CityCelTest;
using CityCli;
using Microsoft.Xna.Framework.Graphics;

// The game that all tests share, in a process of its own since graphics need the main thread. Folder.Draw starts it once.
// Every line that comes in is a folder and a command, and the answer is what the command prints and its exit code.
while (Console.ReadLine() is { } line)
{
    var order = JsonSerializer.Deserialize<string[]>(line)!;
    Directory.SetCurrentDirectory(order[0]);
    string text;
    int code;
    try { (text, code) = order[1] == "ui-guide" ? (UiGuideRun.Play(order[2]), 0) : order[1] == "pump" ? (PumpRun.Play(order[2]), 0) : order[1] == "spend" ? (SpendRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "tip" ? (TipRun.Play(order.ElementAtOrDefault(2), order.ElementAtOrDefault(3)), 0) : order[1] == "dials" ? (DialsRun.Play(order[2], int.Parse(order[3]), int.Parse(order[4]), order[5..]), 0) : order[1] == "clock-money" ? (ClockMoneyRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "weather" ? (WeatherRun.Play(), 0) : order[1] == "plates" ? (PlatesRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "digits" ? (Digits(), 0) : order[1] == "clock-digits" ? (ClockRun.Play(int.Parse(order[2]), int.Parse(order[3]), order.ElementAtOrDefault(4)), 0) : order[1] == "derby-event" ? (DerbyRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "fly" ? (FlyRun.Play(order.ElementAtOrDefault(2), order.ElementAtOrDefault(3)), 0) : order[1] == "fly-crash" ? (FlyRun.Crash(order.ElementAtOrDefault(2), order[3], order[4]), 0) : order[1] == "fly-prop" ? (FlyRun.Prop(order[2]), 0) : order[1] == "fly-dial" ? (FlyRun.Dial(order.ElementAtOrDefault(2)), 0) : order[1] == "fly-late" ? (FlyRun.Late(order.ElementAtOrDefault(2)), 0) : order[1] == "fly-wreck" ? (FlyRun.Wreck(order.ElementAtOrDefault(2)), 0) : order[1] == "side-look" ? (SideLookRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "minimap-view" ? (MiniMapRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "job" ? (JobRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "states" ? (StateRun.Play(order[2..]), 0) : order[1] == "first-job" ? (JobRun.First(order.ElementAtOrDefault(2)), 0) : order[1] == "hired" ? (HireRun.Play(), 0) : order[1] == "pizza-map" ? (HireRun.Map(order[2]), 0) : order[1] == "wakes" ? (WakeRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "race-event" ? (RaceRun.Play(order.ElementAtOrDefault(2)), 0) : order[1] == "talk-again" ? (TalkAgain(), 0) : order[1] == "map-town" ? (MapTown(order[2], order.ElementAtOrDefault(3), order.ElementAtOrDefault(4)), 0) : order[1] == "place-key" ? (PlaceKey(order.ElementAtOrDefault(2) ?? "home", order.ElementAtOrDefault(3)), 0) : order[1] == "health-bars" ? (HealthBars(order[2..]), 0) : order[1] == "others-on-maps" ? (OthersOnMaps(order.ElementAtOrDefault(2)), 0) : order[1] == "thrown-leaves" ? (ThrownLeaves(), 0) : order[1] == "kept-sizes" ? (KeptSizes(), 0) : order[1] == "kept-talk" ? (KeptTalk(), 0) : order[1] == "wildfire" ? (BurnsAndR(), 0) : order[1] == "wildfire-host" ? (BurnsAsHost(), 0) : order[1] == "wildfire-guest" ? (BurnsAsGuest(), 0) : order[1] == "mods" ? (ModShop(order[2..]), 0) : order[1] == "mark-panel" ? (MarkPanel(order.ElementAtOrDefault(2)), 0) : order[1] == "shops" ? (Shops(order[2..]), 0) : order[1] == "sleep" ? (SleepAtHome(order[2..]), 0) : order[1] == "same-world" ? (SameWorlds(order.ElementAtOrDefault(2)), 0) : order[1] == "press-H" ? (PressH(order[2], order[3]), 0) : order[1] == "plan" ? (OtherPlan(order[2], order[3]), 0) : order[1] == "lights-in-rain" ? (LightsInRain(), 0) : order[1] == "hail-far" ? (HailFar(), 0) : order[1] == "between" ? (Between(order[2], order[3..]), 0) : order[1] == "mirror" ? (Mirror(), 0) : order[1] == "mirror-sharpness" ? (MirrorSharpness(), 0) : order[1] == "fade-on-top" ? (FadeOnTop(order.ElementAtOrDefault(2)), 0) : order[1] == "menus-in-picture" ? (MenusInPicture(), 0) : order[1] == "window-text" ? (WindowText(order.ElementAtOrDefault(2)), 0) : order[1] == "resize-sharpness" ? (ResizeSharpness(order.ElementAtOrDefault(2)), 0) : order[1] == "mouse-sharpness" ? (MouseSharpness(order.ElementAtOrDefault(2)), 0) : order[1] == "mark-note" ? (MarkNotes(order.ElementAtOrDefault(2)), 0) : order[1] == "mirror-clouds" ? (MirrorClouds(), 0) : order[1] == "smoke" ? (Smoke(), 0) : order[1] == "dust" ? (Dust(), 0) : order[1] == "tire-water" ? (TireWaterCross(), 0) : order[1] == "circle" ? (Circle(), 0) : order[1] == "hill" ? (Hill(), 0) : order[1] == "clouds" ? (UnderClouds(), 0) : order[1] == "closed-sky" ? (ClosedSky(), 0) : order[1] == "sun-sides" ? (SunSides(), 0) : order[1] == "rain-veil" ? (RainVeil(), 0) : order[1] == "cloud-mist" ? (CloudMist(), 0) : order[1] == "cloud-inside" ? (CloudInside(), 0) : order[1] == "hill-trees" ? (HillTrees(), 0) : order[1] == "far-turns" ? (FarTurns(), 0) : order[1] == "land-shade" ? (LandShade(), 0) : order[1] == "ground" ? (Ground(), 0) : order[1] == "far-air" ? (FarAirs(), 0) : order[1] == "teeth" ? (Teeth(), 0) : order[1] == "wiper" ? (Wiper(), 0) : order[1] == "corners" ? (Corners(ring: false), 0) : order[1] == "corners-ring" ? (Corners(ring: true), 0) : order[1] == "contour" ? (Contour(), 0) : order[1] == "crown" ? (Crown(), 0) : order[1] == "sun-rings" ? (SunRings(), 0) : order[1] == "far-shade" ? (FarShade(), 0) : order[1] == "caster-end" ? (CasterEnd(), 0) : order[1] == "far-car" ? (FarCar(), 0) : order[1] == "far-town" ? (FarTown(), 0) : order[1] == "wind" ? (Wind(), 0) : order[1] == "lightning-key" ? (LightningKey(order[2..]), 0) : order[1] == "rain-key" ? (RainKey(order[2..]), 0) : order[1] == "rain-look" ? (RainLook(order[2..]), 0) : order[1] == "rain-cost" ? (RainCost(order[2..]), 0) : order[1] == "wind-look" ? (WindLook(order[2..]), 0) : order[1] == "tree-switch" ? (TreeSwitch(), 0) : order[1] == "tree-light" ? (TreeLight(), 0) : order[1] == "rock-light" ? (RockLight(), 0) : order[1] == "beach-shade" ? (BeachShade(), 0) : order[1] == "lamp-edge" ? (LampEdge(), 0) : order[1] == "lamp-high" ? (LampHigh(), 0) : order[1] == "glass-light" ? (GlassLight(), 0) : order[1] == "bank-shade" ? (BankShade(), 0) : order[1] == "windows" ? Windows(order[2..]) : order[1] == "train-windows" ? (TrainWindows(order.ElementAtOrDefault(2)), 0) : order[1] == "tree-shade" ? (TreeShade(), 0) : order[1] == "materials" ? (Materials(), 0) : order[1] == "blinker" ? (Blinker(), 0) : order[1] == "oncoming" ? (Oncoming(order[2]), 0) : order[1] == "open-map" ? (OpenMap(order[2]), 0) : order[1] == "playground-H" ? (PlaygroundH(), 0) : order[1] == "story" ? (Story(order[2..]), 0) : order[1] == "car-menu" ? (CarMenus(order[2], order[3..]), 0) : order[1] == "pad-talk" ? (PadTalk(), 0) : order[1] == "stories" ? (StoryList(order[2] == "pad", order.ElementAtOrDefault(3)), 0) : order[1] == "title-screen" ? (TitleScreen(order[2], order.ElementAtOrDefault(3)), 0) : order[1] == "quest" ? (Quest(order[2] == "pad"), 0) : order[1] == "draft" ? (Draft(), 0) : order[1] == "quest-waits" ? (QuestWaits(order.ElementAtOrDefault(2)), 0) : order[1] == "quest-left" ? (QuestLeft(), 0) : order[1] == "quest-after" ? (QuestAfter(), 0) : order[1] == "quest-repair" ? (QuestRepair(order[2], order[3..]), 0) : order[1] == "quest-from" ? (QuestFrom(), 0) : order[1] == "quest-later" ? (QuestLater(), 0) : order[1] == "package" ? (Package(order[2..]), 0) : order[1] == "pause-pad" ? (PausePad(order.ElementAtOrDefault(2)), 0) : order[1] == "sharpness" ? (Sharp(order.ElementAtOrDefault(2)), 0) : order[1] == "orderers" ? (Orderers(), 0) : order[1] == "own-draws" ? (OwnDrawn(), 0) : order[1] == "kept" ? (KeptPicture(), 0) : order[1] == "host-port" ? (HostPort(order.ElementAtOrDefault(2)), 0) : order[1] == "map-pad" ? (MapPad(), 0) : order[1] == "map-ring" ? (MapRing(order[2]), 0) : order[1] == "map-times" ? (MapTimes(order[2..]), 0) : order[1] == "map-goal" ? (MapGoal(), 0) : order[1] == "pad" ? (Pad(order[2..]), 0) : order[1] == "paint-shop" ? (PaintShop(order[2..]), 0) : order[1] == "fuel" ? (Fuel(order[2..]), 0) : order[1] == "signals" ? (Signals(order[2..]), 0) : order[1] == "player-wreck" ? (PlayerWreck(order[2..]), 0) : order[1] == "loading" ? (LoadingRing(), 0) : order[1] == "play" ? (Play(), 0) : order[1] == "real-join" ? (RealJoin(int.Parse(order[2])), 0) : order[1] == "first-name" ? (FirstName(), 0) : order[1] == "join-code" ? (JoinCode(order[2], order.ElementAtOrDefault(3)), 0) : order[1] == "join" ? (Join(order[2], order.ElementAtOrDefault(3), order.ElementAtOrDefault(4) ?? "1280x720"), 0) : order[1] == "tall" ? (TallHouses(), 0) : order[1] == "look-up" ? (LookUp(order[2], order.ElementAtOrDefault(3)), 0) : order[1] == "screen" ? (ScreenLine(order[2]), 0) : order[1] == "beam-top" ? (BeamTop(), 0) : order[1] == "car-lamps" ? (CarLamps(order.ElementAtOrDefault(2)), 0) : order[1] == "brake-lamps" ? (BrakeLamps(order.ElementAtOrDefault(2)), 0) : order[1] == "aunt-home" ? (AuntHome(order.ElementAtOrDefault(2)), 0) : order[1] == "title-story" ? (TitleStory(order[2], order.ElementAtOrDefault(3)), 0) : Cli.Run(order[1..]); }
    catch (Exception e) { (text, code) = (e is CliError ? e.Message : e.ToString(), 2); }
    Directory.SetCurrentDirectory(AppContext.BaseDirectory);              // Windows deletes no folder that a program is in
    Console.WriteLine(JsonSerializer.Serialize(new[] { text, code.ToString() }));
}

// How wide the interface's numbers are in each of its sizes: a text that ends in each digit, and four of a kind. "plain" is Gum's own text beside them.
static string Digits()
{
    City.Open();
    CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    var lines = new List<string>();
    foreach (int size in new[] { 13, 15, 17, 21, 24, 27, 44 })
    {
        var text = Panels.Text(size, Microsoft.Xna.Framework.Color.White);
        var plain = new Gum.GueDeriving.TextRuntime { Font = Panels.Latin, IsBold = true, FontSize = size };
        float Wide(string s) { text.Text = s; return text.GetAbsoluteWidth(); }
        float Plain(string s) { plain.Text = s; return plain.GetAbsoluteWidth(); }
        lines.Add($"{size}: ends {string.Join(" ", "0123456789".Select(d => Wide("8:2" + d)))} | four {string.Join(" ", "0123456789".Select(d => Wide("¥" + new string(d, 4))))} | words {Wide("8 km")} {Plain("8 km")} | plain ends {string.Join(" ", "0123456789".Select(d => Plain("8:2" + d)))}");
    }
    return string.Join("\n", lines);
}

// The line "screen" of a recording, as the hidden game at a spot reads it from SDL and OpenGL.
static string ScreenLine(string spot)
{
    City.Open();
    return CityGame.Take(new CityRuns([Spot.Read(spot, City.Build())], "out", 14, size: new(1280, 720))).Screen.Line;
}

// Puts the car at a spot and takes a picture from above, changes city.txt to another file, loads it as H does, and takes the same picture again.
static string PressH(string spot, string file)
{
    City.Open();
    var shot = Spot.Read(spot, City.Build());
    shot = shot with { Eye = new(shot.X - 10, shot.Y - 10, 25), Target = new(shot.X + 10, shot.Y, 0) };        // with the car at the spot
    var game = CityGame.Take(new CityRuns(new[] { shot }, "out", null));
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    string car = "";
    CityGame.Take(new CityRuns(new[] { shot, shot with { X = 0, Y = 0 } }, "out", null, pixels =>
    {
        pictures.Add(pixels);
        if (pictures.Count > 1) return;
        var before = game.Car;
        File.Copy(file, "city.txt", true);
        game.Reload();
        car = game.Car.Position == before.Position && game.Car.Heading == before.Heading ? "stayed" : "is at the start";
    }) { Picture = Path.Combine("out", "first.png") });
    int different = pictures[0].Zip(pictures[1]).Count(p => p.First != p.Second);
    return $"car {car}\npicture {(different > 20000 ? "changed" : "stayed")}\n{game.Trouble}";
}

// What the game says that its world is made of, while its files change on disk, and after H. Then it joins a host with other land, and hosts for a guest with other land: both are let in, and each game says so. folder: for a picture of both.
static string SameWorlds(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (FreePort(), true);
    var (me, lines, before, recordings) = ((ITogether)game, new List<string>(), game.Session, Directory.CreateTempSubdirectory("same-world").FullName);
    var log = game.Session = new SessionLog(recordings);
    bool Until(Func<bool> done) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !done() && since.Elapsed.TotalSeconds < 8;) game.RunOneFrame(); return done(); }
    void Picture(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    string Differs(Online.Same from) => game.Made().Differs(from) is { Length: > 0 } parts ? parts : "nothing";
    try
    {
        var start = game.Made();
        File.WriteAllText("city.txt", File.ReadAllText("city.txt").Replace("\r", "").Replace("\n", "\r\n"));
        game.LoadFiles();
        lines.Add($"other ends of lines, H: {Differs(start)}");
        File.AppendAllText("city.txt", "\n# pulled");
        CityGen.Kept.Folder = Path.Combine(recordings, "land");          // a real land takes half a minute to make, and this is all that is left of reading one
        CityGen.Kept.Get("ravines", ["another land"], () => [1, 2, 3]);
        CityGen.Kept.Folder = null;
        lines.Add($"changed on disk: {Differs(start)}");
        game.LoadFiles();
        lines.Add($"H: {Differs(start)}{game.Trouble}");

        var here = game.Made();
        var other = new Online.Same(here.Files ^ 1ul << 21);              // the first bit of the land
        var at = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, game.HostPort);
        (me.Typed[PauseMenu.Name], me.Typed[PauseMenu.Address]) = ("Ann", "127.0.0.1");
        var newer = Built.Here with { Time = Built.Here.Time + 86400, Commit = 0x43f7fbc4 };              // a host that has pulled since
        var stood = game.Car.InWorld;
        Online.Pose Beside(float off) => new(stood.X + off, stood.Y + 3, game.Car.Height, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0);
        var hosting = new Online.Host(new Online.UdpWire(at), other, "Victor", "ACDEFGHJ") { Home = new([], []), Built = newer };
        using (new Hosted(hosting, _ => hosting.Drives(Beside(6))))
        {
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
            ToRow(game, "Join a game", () => PressKey(game, Microsoft.Xna.Framework.Input.Keys.Down));
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
            Until(() => me.Games.Any());
            game.RunOneFrame();
            lines.Add($"list: {string.Join(", ", me.Games.Select(g => $"{NearbyGames.Title(g)} ({NearbyGames.Reason(g)})"))}");
            for (int i = 0; i < 9 && !game.Pause.Seen.Contains("Victor"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Down);
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
            Until(() => game.Noticed?.Contains("version") == true);
            lines.Add($"the guest reads: {game.Noticed}");
            var joined = System.Diagnostics.Stopwatch.StartNew();
            Until(() => joined.Elapsed.TotalSeconds > 2);                // beside the host by then
            Picture("note-guest");
        }
        me.Leave();
        var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
        var host = new Online.Host(new LineInMemory(net, At(1)), game.Made(), "Victor");
        game.Begin(host);
        foreach (var (name, n, has) in new[] { ("Ann", 2, other), ("Ben", 3, game.Made()) })
        {
            using var guest = new Online.Joining(new LineInMemory(net, At(n)), At(1), host.Code, has, name, (ulong)n);
            bool Steps()
            {
                guest.Drives(Beside(-7));
                guest.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
                return game.Noticed?.StartsWith($"{name} is here") == true;
            }
            Until(Steps);
            lines.Add($"the host reads: {game.Noticed}");
            if (n == 2) Picture("note-host");
        }
        game.Session = before;
        log.Dispose();
        var recorded = File.ReadLines(log.Path).Where(l => l.Contains(" ! ")).ToArray();
        lines.Add($"worlds recorded: {recorded.Count(l => l.Contains("! world text="))}, the last one is this: {recorded.Last(l => l.Contains("! world ")).Contains(here.ToString())}");
        lines.Add($"search found: {recorded.Any(l => l.Contains("search found") && l.Contains($"joinable=yes differs=land here={here} there={other}"))}");
        lines.Add($"the host has another: {recorded.Any(l => l.Contains("the host has another version differs=land"))}");
        return string.Join('\n', lines);
    }
    finally
    {
        me.Leave();
        if (game.Pause.Open) { PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape); if (game.Pause.Open) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape); }
        game.Session = before;
        log.Dispose();
        Directory.Delete(recordings, true);
    }
}

// The game with --plan and a file: where the car begins, and which models of railways are drawn. Then the same after the file has become another one and H.
static string OtherPlan(string file, string next)
{
    City.Open();
    CityFiles.OtherPlan = Path.GetFullPath(file);
    string text = "";
    try
    {
        CityGame.Take(new CityRuns([new("", "", 0, 0, 0, Stays: true, Talk: game =>
        {
            void Tell() => text += FormattableString.Invariant($"{game.Region.Plan.Hubs[0].Name} {game.Car.InWorld.X:0} {game.Car.InWorld.Y:0} {string.Join(',', game.Drawn.Select(b => Path.GetFileNameWithoutExtension(b)).Where(CityGen.Railway.Moving.Contains))}\n");
            Tell();
            File.Copy(next, file, true);
            game.LoadFiles();
            Tell();
            return true;
        })], "out", null, _ => { }) { Picture = Path.Combine("out", "plan.png") });
        return text;
    }
    finally { CityFiles.OtherPlan = null; }
}

// For every pair of colors such as A8DCDC-FFFFFF: how many pixels of a spot have the most common color that lies well between the two.
static string Between(string spot, string[] pairs)
{
    City.Open();
    Microsoft.Xna.Framework.Color[] picture = [];
    CityGame.Take(new CityRuns(new[] { Spot.Read(spot, City.Build()) }, "out", null, pixels => picture = pixels) { Picture = Path.Combine("out", "between.png") });
    return string.Join('\n', pairs.Select(pair =>
    {
        var ends = pair.Split('-').Select(h => new Microsoft.Xna.Framework.Vector3(Convert.ToInt32(h[..2], 16), Convert.ToInt32(h[2..4], 16), Convert.ToInt32(h[4..], 16))).ToArray();
        var way = ends[1] - ends[0];
        return picture.GroupBy(c => c).Where(g =>
        {
            var from = new Microsoft.Xna.Framework.Vector3(g.Key.R, g.Key.G, g.Key.B) - ends[0];
            float part = Microsoft.Xna.Framework.Vector3.Dot(from, way) / way.LengthSquared();
            return part is > .2f and < .8f && (from - way * part).Length() < 2.5f;
        }).Select(g => g.Count()).DefaultIfEmpty().Max();
    }));
}

// Opens the map, changes city.txt to another file and loads it as H does while the map is open, and puts the car at 960,310. Then opens the map while driving.
static string OpenMap(string file)
{
    var map = new CityRuns.Shot("", "", 0, 0, 0, Map: true);
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { map }, "out", null));
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityGame.Take(new CityRuns(new[] { map, map }, "out", null, pixels =>
    {
        pictures.Add(pixels);
        if (pictures.Count > 1) return;
        File.Copy(file, "city.txt", true);
        game.Reload();
    }) { Picture = Path.Combine("out", "first.png") });
    game.JumpTo(new(960, 310));
    var landed = game.Car;
    static bool Sea(Microsoft.Xna.Framework.Color[] map) => map.Count(p => p == new Microsoft.Xna.Framework.Color(60, 130, 210)) > 5000;

    game.Runs = new CityRuns(Array.Empty<string>());
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    float Moved(bool open)
    {
        game.ShowMap(open);
        var before = game.Car.Position;
        for (int i = 0; i < 10; i++) { Thread.Sleep(5); game.RunOneFrame(); }
        return System.Numerics.Vector2.Distance(before, game.Car.Position);
    }
    return FormattableString.Invariant($"sea on the map: {Sea(pictures[0])}, then {Sea(pictures[1])}\ncar at {landed.InWorld.X:0},{landed.InWorld.Y:0} speed {landed.Speed:0}\nmap open: {(Moved(true) == 0 ? "stands" : "drives")}, closed: {(Moved(false) == 0 ? "stands" : "drives")}");
}

// One row of pixels across each window of the driven car in an empty city, 1 for a stripe (the glass has at most 212 red), while the car turns left by 4 degrees at a time:
// the rear window for a full turn, then the right, left and front ones and, at 12:00, the rear one again for a pair of stripes.
static string Mirror()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    string Rows(double hour, Microsoft.Xna.Framework.Vector3? beside, int turn, int y, int left, int right)
    {
        pictures.Clear();
        var shots = Enumerable.Range(0, turn / 4 + 1).Select(i => new CityRuns.Shot("", "", 160, 50, i * 4, Beside: beside));
        CityGame.Take(new CityRuns(shots, "out", hour, pictures.Add) { City = region, Picture = Path.Combine("out", "mirror.png") });
        return string.Join(' ', pictures.Select(p => string.Concat(p.Skip(y * 1280 + left).Take(right - left).Select(c => c.R > 218 ? '1' : '0'))));
    }
    return string.Join('\n', Rows(14, null, 360, 460, 545, 735), Rows(14, new(0, -4.2f, 1.2f), 52, 180, 505, 725), Rows(14, new(0, 4.2f, 1.2f), 52, 180, 575, 780),
        Rows(14, new(4.5f, 0, 1.5f), 52, 200, 520, 760), Rows(12, null, 52, 460, 545, 735));
}

// Z marks four times, and each time the button for a note is taken another way: with a click, with N while the frames of the mark are still kept, with the left stick of a gamepad and the
// letters on the screen, and with N after the frames. Says what the window of the note shows, whether the game stands behind it, and what marks.txt and "citycli mark" have then.
// With a folder also pictures of the button and of the box.
static string MarkNotes(string? folder)
{
    const Microsoft.Xna.Framework.Input.Keys z = Microsoft.Xna.Framework.Input.Keys.Z, n = Microsoft.Xna.Framework.Input.Keys.N;
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 14, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    var typed = ((ITogether)game).Typed;
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var hand = (Mouse)(object)mouse;
    Gum.Forms.FormsUtilities.SetCursor(mouse);
    var letGo = typeof(CityGame).GetField("_letGoZ", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Picture(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    // the mouse of the game, which its own button takes
    void Hand(Microsoft.Xna.Framework.Point at, bool pressed = false) => game.Hand = new(at.X, at.Y, 0, pressed ? Microsoft.Xna.Framework.Input.ButtonState.Pressed : default, default, default, default, default);
    void Mark(Microsoft.Xna.Framework.Point at)
    {
        Hand(at);
        game.RunOneFrame();
        down.Add(z);
        game.RunOneFrame();
        down.Remove(z);
        letGo.SetValue(game, true);
        game.RunOneFrame();
    }
    // a key with the letter that the window tells Gum of
    void Letter(char c, Microsoft.Xna.Framework.Input.Keys? key = null)
    {
        if (key is { } k) down.Add(k);
        typeof(Microsoft.Xna.Framework.GameWindow).GetMethod("OnTextInput", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [new Microsoft.Xna.Framework.TextInputEventArgs(c)]);
        game.RunOneFrame();
        if (key is { } was) down.Remove(was);
        game.RunOneFrame();
    }
    // on a row of the window, which Gum takes
    void Click(string row)
    {
        var (x, y) = game.Pause.Middle(row);
        hand.At = new(x, y);
        foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; game.RunOneFrame(); }
    }
    void Push(Microsoft.Xna.Framework.Input.Buttons b) => HoldPad(game, 0, button: b);
    string Note() => game.Marked!.Note is { } note ? $"note '{note}'" : "no note";
    bool Stands()
    {
        var before = game.Car.InWorld;
        Frames(5);
        return game.Car.InWorld == before;
    }
    try
    {
        for (int i = 0; i < 120; i++) game.Drive(new(1, 0), 1 / 60f);                      // so that it rolls on, unless the game stands

        var at = new Microsoft.Xna.Framework.Point(400, 420);
        Mark(at);
        var button = game.NoteButton!.Value;
        var film = new Microsoft.Xna.Framework.Rectangle(at.X - MarkFilm.Half, at.Y - MarkFilm.Half, 2 * MarkFilm.Half, 2 * MarkFilm.Half);
        lines.Add($"mark {game.Marked!.Number}: the button is {(button.Y < 360 ? "at the top" : "at the bottom")}, in its frames {button.Intersects(film)}");
        Picture("button");
        Frames(MarkFilm.Frames);
        lines.Add($"rolls: {!Stands()}");
        Hand(button.Center);
        Picture("button-under-mouse");
        Hand(button.Center, true);
        game.RunOneFrame();
        Hand(button.Center);
        game.RunOneFrame();
        lines.Add($"click: {game.Pause.Seen}, {game.Pause.Foot}, the game stands {Stands()}, button {(game.NoteButton == null ? "gone" : "there")}");
        foreach (char c in "flickers when I brake") Letter(c);
        foreach (var k in new[] { z, n, Microsoft.Xna.Framework.Input.Keys.M, Microsoft.Xna.Framework.Input.Keys.R, Microsoft.Xna.Framework.Input.Keys.W }) Letter(char.ToLower(k.ToString()[0]), k);
        letGo.SetValue(game, true);                                                        // as the window says when Z goes up
        lines.Add($"keys of the game in the box: typed '{typed[PauseMenu.Note]}', {ZMark.Read().Length} mark, {game.Pause.Seen}, the game stands {Stands()}");
        for (int i = 0; i < 5; i++) Letter('\b', Microsoft.Xna.Framework.Input.Keys.Back);
        Picture("box");
        lines.Add($"typed: {typed[PauseMenu.Note]}");
        Click("OK");
        lines.Add($"OK: {game.Pause.Seen}, {Note()}, rolls {!Stands()}");

        Mark(new(640, 110));                                                               // where the words were: they go to the bottom
        lines.Add($"mark {game.Marked!.Number}: the button is {(game.NoteButton!.Value.Y < 360 ? "at the top" : "at the bottom")}, in its frames {game.NoteButton.Value.Intersects(new(640 - MarkFilm.Half, 110 - MarkFilm.Half, 2 * MarkFilm.Half, 2 * MarkFilm.Half))}");
        Letter('n', n);
        lines.Add($"N in its frames: {game.Pause.Seen}, frames in the list {File.ReadAllLines(ZMark.List).Count(l => l.StartsWith("  frames: "))}");
        for (int i = 0; i < MarkFilm.Frames && !game.Pause.Open; i++) game.RunOneFrame();
        game.RunOneFrame();
        lines.Add($"after them: {game.Pause.Seen}, typed '{typed[PauseMenu.Note]}', frames in the list {File.ReadAllLines(ZMark.List).Count(l => l.StartsWith("  frames: "))}");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"Esc: {game.Pause.Seen}, {Note()}");

        Mark(at);
        Frames(MarkFilm.Frames);
        HoldPad(game, 0, x: .5f);                                                          // Z is a key: the button names the stick once the gamepad is used again
        Picture("button-pad");
        Push(Microsoft.Xna.Framework.Input.Buttons.LeftStick);
        lines.Add($"left stick: {game.Pause.Seen}, {game.Pause.Foot}");
        Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        Picture("letters");
        lines.Add($"A on two letters: {typed[PauseMenu.Note]}");
        Push(Microsoft.Xna.Framework.Input.Buttons.B);
        lines.Add($"B: {game.Pause.Seen}, {game.Pause.Foot}");
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        lines.Add($"A: {game.Pause.Seen}, {Note()}");

        Mark(at);
        Frames(MarkFilm.Frames);
        Letter('n', n);
        lines.Add($"N after its frames: {game.Pause.Seen}, typed '{typed[PauseMenu.Note]}'");
        Click("Cancel");
        lines.Add($"Cancel: {game.Pause.Seen}, {Note()}");

        var list = File.ReadAllLines(ZMark.List);
        lines.Add($"in the list after: {string.Join(", ", list.Select((l, i) => (l, i)).Where(l => l.l.StartsWith("  note: ")).Select(l => list[l.i - 1].Split(':')[0].Trim()))}");
        lines.Add($"read: {string.Join(", ", ZMark.Read().Select(m => $"{m.Number} {m.Note ?? "-"}"))}");
        lines.Add($"citycli mark: {string.Join(" / ", Cli.Run(["mark"]).Item1.Split('\n').Where(l => !l.Contains(" - ")).Select(l => l.Trim()))}");
    }
    finally
    {
        down.Remove(z);
        down.Remove(n);
        (game.Hand, game.HandPad) = (default, default);
        Gum.Forms.FormsUtilities.SetCursor(real);
        if (game.Pause.Open) game.Pause.Show(false);
    }
    return string.Join('\n', lines);
}

// At 0.5x in a window of 1280 x 720: where the ring of Z is while it aims and after it has marked, beside the mouse. They are drawn into the small picture, the mouse counts in pixels of the window.
// With a folder also pictures of that, of reversing with a turn signal on, of the menu of Esc and of the map, and where the mouse would have to be for Resume and for the car.
static string MouseSharpness(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 14, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>()) { Super = .5f };
    var lines = new List<string>();
    var mouse = new Microsoft.Xna.Framework.Point(400, 420);
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    Microsoft.Xna.Framework.Color[] See(string name)
    {
        Microsoft.Xna.Framework.Color[] seen = [];
        var see = new Seen(game, () => { seen = CityCelTest.Capture.Pixels(game.GraphicsDevice); if (folder != null) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")); });
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
        return seen;
    }
    // the middle of what is yellow within 22 pixels of the mouse: the ring has 18, and the number of a mark begins at 24
    void Ring(string what, Microsoft.Xna.Framework.Color[] p)
    {
        var yellow = (from y in Enumerable.Range(mouse.Y - 22, 45) from x in Enumerable.Range(mouse.X - 22, 45) let c = p[y * 1280 + x] where c.R > 170 && c.G > 170 && c.B < 110 select (x, y)).ToList();
        lines.Add(yellow.Count < 60 ? $"{what}: no ring at the mouse, {yellow.Count} pixels"
            : Math.Max(Math.Abs(yellow.Average(q => q.x) - mouse.X), Math.Abs(yellow.Average(q => q.y) - mouse.Y)) is var off && off <= 2 ? $"{what}: the ring is around the mouse" : FormattableString.Invariant($"{what}: the ring is {off:0.0} pixels off"));
    }
    try
    {
        game.Hand = new(mouse.X, mouse.Y, 0, default, default, default, default, default);
        game.RunOneFrame();
        Ring("before", See("before"));
        down.Add(Microsoft.Xna.Framework.Input.Keys.Z);
        game.RunOneFrame();
        Ring("aiming", See("aiming"));
        down.Remove(Microsoft.Xna.Framework.Input.Keys.Z);
        typeof(CityGame).GetField("_letGoZ", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(game, true);
        game.RunOneFrame();
        // the number is there right away, under the notices at the top, where the frames that are kept around the mouse don't take it. The ring waits for them
        void Number(string what, Microsoft.Xna.Framework.Color[] p) =>
            lines.Add($"{what}: {((from y in Enumerable.Range(95, 50) from x in Enumerable.Range(540, 200) let c = p[y * 1280 + x] where c.R > 170 && c.G > 170 && c.B < 110 select 1).Count() > 60 ? "its number is at the top" : "no number at the top")}");
        var marked = See("marked");
        Ring("marked", marked);
        Number("marked", marked);
        for (int i = 0; i < MarkFilm.Frames; i++) game.RunOneFrame();
        var after = See("after-frames");
        Ring("after its frames", after);
        Number("after its frames", after);
        lines.Add($"mouse of the mark: {ZMark.Read().Single().Mouse.X},{ZMark.Read().Single().Mouse.Y}");
        if (folder != null)
        {
            game.Hand = default;
            // in reverse with the left signal on: the mirror and the arrow over the dials
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Q);
            down.Add(Microsoft.Xna.Framework.Input.Keys.S);
            for (int i = 0, lit = 0; i < 900 && (lit < 3 || i < 150); i++) { game.RunOneFrame(); lit = game.SignalShown == "left" ? lit + 1 : 0; }
            See("reverse-signal");
            down.Remove(Microsoft.Xna.Framework.Input.Keys.S);
            lines.Add($"in reverse: signal {game.SignalShown}");
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
            var (x, y) = game.Pause.Middle("Resume");
            See("pause");
            lines.Add(FormattableString.Invariant($"Resume at {x:0},{y:0}"));
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
            for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 1; ) game.RunOneFrame();
            var car = game.OnMap(new(game.Car.InWorld.X, game.Car.InWorld.Y));
            See("map");
            lines.Add($"car on the map at {car.X},{car.Y}");
        }
    }
    finally { down.Remove(Microsoft.Xna.Framework.Input.Keys.Z); game.Hand = default; }
    return string.Join('\n', lines);
}

// At 0.5x in a window of 1280 x 720, with the menu of Esc, the map and a shop open: how many draws go onto the window after the one picture is there, and whether the marked row of the menu
// and the car on the map are drawn where the mouse finds them.
static string MenusInPicture()
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 14, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>()) { Super = .5f };
    var lines = new List<string>();
    void Wait(double seconds) { for (var waited = System.Diagnostics.Stopwatch.StartNew(); waited.Elapsed.TotalSeconds < seconds; ) game.RunOneFrame(); }
    Microsoft.Xna.Framework.Color[] See(string what)
    {
        Microsoft.Xna.Framework.Color[] seen = [];
        long after = 0;
        var see = new Seen(game, () => { after = game.GraphicsDevice.Metrics.DrawCount - game.Renderer.AtWindow; seen = CityCelTest.Capture.Pixels(game.GraphicsDevice); });
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
        lines.Add($"{what}: {after} draws after the picture");
        return seen;
    }
    // the middle of what has such a color within this many pixels of a point
    void Drawn(string what, Microsoft.Xna.Framework.Color[] p, float x, float y, int wide, int high, Func<Microsoft.Xna.Framework.Color, bool> such, int least)
    {
        var found = (from v in Enumerable.Range((int)y - high, 2 * high + 1) from u in Enumerable.Range((int)x - wide, 2 * wide + 1) where u >= 0 && u < 1280 && v >= 0 && v < 720 && such(p[v * 1280 + u]) select (u, v)).ToList();
        lines.Add(found.Count < least ? $"{what}: not drawn there, {found.Count} pixels"
            : Math.Max(Math.Abs((found.Min(q => q.u) + found.Max(q => q.u)) / 2f - x), Math.Abs((found.Min(q => q.v) + found.Max(q => q.v)) / 2f - y)) is var off && off <= 3 ? $"{what}: drawn where the mouse finds it" : FormattableString.Invariant($"{what}: drawn {off:0.0} pixels off"));
    }
    {
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        Wait(.1);
        var (x, y) = game.Pause.Middle("Resume");
        Drawn("the marked row", See("menu"), x, y, 200, 24, c => c.R > 225 && c.G is > 110 and < 160 && c.B < 80, 2000);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Wait(.1);
        var car = game.OnMap(new(game.Car.InWorld.X, game.Car.InWorld.Y));
        Drawn("the car", See("map"), car.X, car.Y, 18, 18, c => c.R > 215 && c.G > 170 && c.B < 90, 20);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        game.Put(game.Story.Book.Spots.Single(p => p.Opens == "mod_shop").Place, 0, "place");
        Wait(.1);
        for (int i = 0; i < 90; i++) game.RunOneFrame();
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
        See(game.ModMenu.Open ? "shop" : "no shop");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    }
    return string.Join('\n', lines);
}

// 0.5x chosen in the window of Esc at 1280 x 720, then the window gets other sizes, as the game sets them and as a player drags them: how large the scene and the mirror are drawn in reverse at each.
// With a folder also a picture of each.
/// <summary>The lines over the list of Join a game, the short one and the long one of macOS, in a window of Esc at some sizes: how far each text of it reaches beyond the inner edge.</summary>
static string WindowText(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 14, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var graphics = (Microsoft.Xna.Framework.GraphicsDeviceManager)game.Services.GetService(typeof(Microsoft.Xna.Framework.IGraphicsDeviceManager));
    foreach (var (wide, high) in new[] { (612, 460), (800, 500), (1600, 900), (1280, 720) })
    {
        (graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight) = (wide, high);
        graphics.ApplyChanges();
        game.Pause.Ask("Join a game", [NearbyGames.Says(false, false, false), NearbyGames.Says(false, false, true)], [], () => { });
        for (int i = 0; i < 40; i++) { game.RunOneFrame(); Thread.Sleep(10); }          // Gum makes the font of a new size a quarter of a second after it
        if (folder is not (null or ""))
        {
            var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"text-{wide}x{high}.png")));
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
        }
        lines.Add($"{wide} x {high}: {string.Join(" | ", game.Pause.Spills.Select(s => $"{s.Text[..Math.Min(s.Text.Length, 12)]} {s.Over:0}"))}");
        game.Pause.Show(false);
    }
    return string.Join('\n', lines);
}

static string ResizeSharpness(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 14, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var graphics = (Microsoft.Xna.Framework.GraphicsDeviceManager)game.Services.GetService(typeof(Microsoft.Xna.Framework.IGraphicsDeviceManager));
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    for (int i = 0; i < 12 && !game.Pause.Seen.Contains("Sharpness"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.S);
    for (int i = 0; i < 6 && !game.Pause.Seen.Contains("0.5x"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.D);
    string chosen = game.Pause.Seen;
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    void Say(string how)
    {
        down.Add(Microsoft.Xna.Framework.Input.Keys.S);
        try { for (int i = 0; i < 150; i++) game.RunOneFrame(); }
        finally { down.Remove(Microsoft.Xna.Framework.Input.Keys.S); }
        var size = game.GraphicsDevice.PresentationParameters;
        if (folder != null)
        {
            var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{how.Replace(' ', '-')}-{size.BackBufferWidth}x{size.BackBufferHeight}.png")));
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
        }
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        string menu;
        try { game.Pause.Middle("Sharpness: 0.5x"); menu = "the menu says 0.5x"; } catch (InvalidOperationException) { menu = "the menu says something else"; }
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"{how} {size.BackBufferWidth} x {size.BackBufferHeight}: scene {game.Renderer.Drawn.X} x {game.Renderer.Drawn.Y}, mirror {game.Renderer.SmallDrawn.X} x {game.Renderer.SmallDrawn.Y}, {menu}");
    }
    void Set(int wide, int high)
    {
        (graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight) = (wide, high);
        graphics.ApplyChanges();
        Say("set");
    }
    // as SDL tells MonoGame of a window that the player dragged or made as large as the screen
    void Drag(int wide, int high)
    {
        game.Window.GetType().GetMethod("ClientResize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [wide, high]);
        Say("dragged");
    }
    try
    {
        lines.Add(chosen);
        Say("first");
        Set(1920, 1080);
        Drag(2265, 1354);
        Drag(1280, 720);
    }
    finally { (graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight) = (1280, 720); graphics.ApplyChanges(); game.RunOneFrame(); }                 // the other tests share this window
    return string.Join('\n', lines);
}

// In reverse, at each step of Sharpness: how large the scene and the mirror are drawn. Then how far the glass of the mirror at 0.5x is from that at 2x, and from the same the other way round,
// and whether the clock and the dials have hard edges at 1x and at 0.5x.
static string MirrorSharpness()
{
    City.Open();
    var region = City.Build();
    var lines = new List<string>();
    var glasses = new List<int[]>();
    var edges = new List<int>();
    // neighbors that are far apart, on the clock and on the dials
    int Hard(Microsoft.Xna.Framework.Color[] p) => new[] { (1160, 24, 95, 32), (1090, 530, 165, 165) }.Sum(r => Enumerable.Range(r.Item2, r.Item4).Sum(y => Enumerable.Range(r.Item1, r.Item3).Count(x => Math.Abs(p[y * 1280 + x].G - p[y * 1280 + x + 1].G) > 150)));
    foreach (float step in Sharpness.Steps)
    {
        var game = CityGame.Take(new CityRuns([new("", "", 110, 50, 0, Seconds: 1.6f, Throttle: -1)], "out", 14, p => { edges.Add(Hard(p)); glasses.Add([.. Enumerable.Range(40, 126).SelectMany(y => Enumerable.Range(382, 516).Select(x => (int)p[y * 1280 + x].G))]); }) { City = region, Super = step, Picture = Path.Combine("out", "mirror-sharpness.png") });
        lines.Add(FormattableString.Invariant($"{step}x: {game.Renderer.Drawn.X} x {game.Renderer.Drawn.Y}, mirror {game.Renderer.SmallDrawn.X} x {game.Renderer.SmallDrawn.Y}"));
    }
    double Apart(Func<int, int> at) => Enumerable.Range(0, 126 * 516).Average(i => Math.Abs(glasses[^1][i] - glasses[0][at(i)]));
    double same = Apart(i => i), turned = Apart(i => i / 516 * 516 + 515 - i % 516);
    return string.Join('\n', [.. lines, same * 2 < turned ? "the same picture" : $"{same:0.0} apart, turned {turned:0.0}",
        edges[2] > 100 && edges[^1] * 5 < edges[2] ? "dials as coarse as the scene" : $"hard edges of the dials: {string.Join(' ', edges)}"]);
}

// The car in reverse, with the mirror there, and the picture goes dark: the brightest pixel of the mirror, of the clock and of the whole window in the light, half dark and black, and one pixel of the speedometer and of the small map. Then the brightest of the black window at other sharpnesses and sizes. Then a scene that
// talks in the dark: the brightest one of its box, and of the window above it. With a folder it saves the pictures.
static string FadeOnTop(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 110, 50, 0)], "out", 14, size: new(1280, 720)));
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    int Brightest(Microsoft.Xna.Framework.Color[] p, int x, int y, int wide, int high) => Enumerable.Range(y, high).Max(v => Enumerable.Range(x, wide).Max(u => p[v * 1280 + u] is var c ? c.R + c.G + c.B : 0));
    void See(string name, params (string Name, int X, int Y, int Wide, int High)[] places)
    {
        for (int i = 0; i < 2; i++) game.RunOneFrame();                     // what is read is the frame before the last one
        var p = CityCelTest.Capture.Pixels(game.GraphicsDevice);
        lines.Add($"{name}: {string.Join(", ", places.Select(r => $"{r.Name} {Brightest(p, r.X, r.Y, r.Wide, r.High)}"))}");
        if (folder != null) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png"));
    }
    var all = new[] { ("mirror", 382, 40, 516, 126), ("clock", 1160, 24, 95, 32), ("speedometer", 1166, 606, 1, 1), ("map", 95, 556, 1, 1), ("window", 0, 0, 1280, 720) };
    game.HandPad = new(default, new(1, 0), default(Microsoft.Xna.Framework.Input.GamePadButtons), default);
    try
    {
        for (int i = 0; i < 90; i++) game.RunOneFrame();
        See("light", all);
        game.Darken(.5f, 0);
        See("half", all);
        game.Darken(1, 0);
        See("black", all);
        // the whole window, in each of the first frames after a change
        int Most(int count)
        {
            int most = 0;
            var see = new Seen(game, () => most = Math.Max(most, CityCelTest.Capture.Pixels(game.GraphicsDevice).Max(c => c.R + c.G + c.B)));
            game.Components.Add(see);
            for (int i = 0; i < count; i++) game.RunOneFrame();
            game.Components.Remove(see);
            return most;
        }
        var graphics = (Microsoft.Xna.Framework.GraphicsDeviceManager)game.Services.GetService(typeof(Microsoft.Xna.Framework.IGraphicsDeviceManager));
        int Resized(int wide, int high)
        {
            (graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight) = (wide, high);
            graphics.ApplyChanges();
            return Most(30);
        }
        var sizes = new List<string>();
        foreach (float sharpness in new[] { .5f, 2 })
        {
            game.Runs = new CityRuns(Array.Empty<string>()) { Super = sharpness };
            sizes.Add(FormattableString.Invariant($"{sharpness}x {Most(3)}, wider {Resized(1720, 720)}, higher {Resized(1000, 900)}, back {Resized(1280, 720)}"));
        }
        lines.Add($"covered: {string.Join(", ", sizes)}");
        game.Runs = new CityRuns(Array.Empty<string>());
    }
    finally { game.HandPad = default; }
    game.Darken(0, 0);
    game.PlayQuest(game.Story.Book.Played.Single());
    for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Talks && since.Elapsed.TotalSeconds < 8;) game.RunOneFrame();
    game.StoryView.Finish();
    See("talk", ("box", 200, 480, 880, 220), ("above", 0, 0, 1280, 360));
    game.Story.Leave();
    game.Darken(0, 0);
    return string.Join('\n', lines);
}

// The mirror under many clouds that are still white, in an empty city, after the car has left tire marks: how many of its pixels above the horizon are darker than any cloud or sky by day, and how many differ from the bare sky of a second picture.
static string MirrorClouds()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityRuns.Shot Under(float much) => new("", "", 160, 50, 0, Seconds: 2, Throttle: 1, Seconds2: 3, Throttle2: -1, Talk: g => { g.Sky.Begin(new(much, 300, default)); return true; });
    CityGame.Take(new CityRuns([Under(.5f), Under(0)], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "mirror-clouds.png") });
    var sky = Enumerable.Range(30, 40).SelectMany(y => Enumerable.Range(400, 480).Select(x => y * 1280 + x)).ToArray();
    return $"{sky.Count(i => pictures[0][i].B < 150)} {sky.Count(i => pictures[0][i] != pictures[1][i])}";
}

// A small car of the traffic with a lit blinker, close by from behind: how many pixels around the blinker are as dark as an outline.
static string Blinker()
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);        // the signs of the freeway, empty
    CityRuns With(CityRuns.Shot shot, Action<Microsoft.Xna.Framework.Color[]> seen) => new([shot], "out", 14, seen) { Traffic = true, Picture = Path.Combine("out", "blinker.png") };
    int start = 0;
    Microsoft.Xna.Framework.Vector3 eye = default, lamp = default;
    CityGame.Take(With(new("", "", 0, 0, 0, Eye: new(0, 0, 9), Target: new(9, 0, 0), Talk: game =>
    {
        game.Put(default, 0);
        while (lamp == default && ++start < 6000)
        {
            game.Drive(default, 1 / 60f);
            if (game.Cars!.All.FirstOrDefault(c => c.Signal != 0 && game.Cars.Lit(c) && c.Kind.Model == "carbody") is not { } c) continue;
            var (sin, cos) = MathF.SinCos(c.Heading);
            Microsoft.Xna.Framework.Vector3 From(float ahead, float aside, float up) => new((float)c.X + cos * ahead - sin * aside * c.Signal, (float)c.Y + sin * ahead + cos * aside * c.Signal, c.Height + up);
            (eye, lamp) = (From(-4, 1.4f, 1.2f), From(-1.53f, .54f, .65f));
        }
        return true;
    }), _ => { }));
    if (lamp == default) return "no car";
    int dark = 0, orange = 0;
    CityGame.Take(With(new("", "", 0, 0, 0, Eye: eye, Target: lamp, Talk: game =>
    {
        game.Put(default, 0);
        for (int k = start; k > 0; k--) game.Drive(default, 1 / 60f);
        return true;
    }), picture =>
    {
        for (int y = 325; y < 395; y++)
            for (int x = 580; x < 700; x++)
            {
                var c = picture[y * 1280 + x];
                if (Math.Max(c.R, Math.Max(c.G, c.B)) < 60) dark++;
                if (c.R > 225 && c.G is > 110 and < 170 && c.B < 60) orange++;
            }
    }));
    return $"{dark} {orange}";
}

// "citycli flicker" with these arguments, for a plan whose freeway has no signs yet.
static (string, int) Windows(string[] args)
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);
    return Cli.Run([.. args.Prepend("flicker")]);
}

// A car of the traffic at night, always seen from the same point ahead of it while it drives: how many pixels of its front change from one frame to the next, at most,
// and how many of its windshield are red. Then, from above, how many pixels of its light on the road change.
// Every drive goes the same way, so the first one finds the car and where it will be.
static string Oncoming(string model)
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);        // the signs of the freeway, empty
    CityRuns With(IEnumerable<CityRuns.Shot> shots, Action<Microsoft.Xna.Framework.Color[]>? seen) => new(shots, "out", 21, seen) { Traffic = true, Picture = Path.Combine("out", "oncoming.png") };
    const int frames = 12;
    int start = 0, number = -1;
    var way = new List<Microsoft.Xna.Framework.Vector3>();
    float heading = 0;
    CityGame.Take(With([new("", "", 0, 0, 0, Eye: new(0, 0, 9), Target: new(9, 0, 0), Talk: game =>
    {
        game.Put(default, 0);                                                     // the game begins far from this town
        while (number < 0 && ++start < 6000)                                      // on the freeway, in the dark between two lamps
        {
            game.Drive(default, 1 / 60f);
            number = game.Cars!.All.FirstOrDefault(c => c.Speed > 9 && c.Kind.Model == model && c.X is > 211 and < 215)?.Number ?? -1;
        }
        if (number < 0) return false;
        for (int i = 0; i < frames; i++)
        {
            game.Drive(default, 1 / 60f);
            var c = game.Cars!.All.First(c => c.Number == number);
            way.Add(new((float)c.X, (float)c.Y, c.Height));
            heading = c.Heading;
        }
        return true;
    })], _ => { }));
    if (number < 0) return "no car";
    var (sin, cos) = MathF.SinCos(heading);
    float middle = Traffic.CarKind.All.First(k => k.Model == model).Nose + 7.2f;                    // of its light
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    float off = 0;
    CityGame.Take(With(way.SelectMany((at, i) => new[] { new CityRuns.Shot("", "", 0, 0, 0, Eye: at + new Microsoft.Xna.Framework.Vector3(cos * 6, sin * 6, 1.6f), Target: at + new Microsoft.Xna.Framework.Vector3(0, 0, .8f), Talk: game =>
    {
        if (i == 0) game.Put(default, 0);
        for (int k = i == 0 ? start + 1 : 1; k > 0; k--) game.Drive(default, 1 / 60f);
        var c = game.Cars!.All.First(c => c.Number == number);
        off = Math.Max(off, Math.Abs((float)c.X - at.X) + Math.Abs((float)c.Y - at.Y));
        return true;
    }), new CityRuns.Shot("", "", 0, 0, 0, Eye: at + new Microsoft.Xna.Framework.Vector3(cos * middle, sin * middle, 13), Target: at + new Microsoft.Xna.Framework.Vector3(cos * (middle + 1), sin * (middle + 1), 0)) }), pictures.Add));
    var above = pictures.Where((_, i) => i % 2 == 1).ToList();
    pictures = pictures.Where((_, i) => i % 2 == 0).ToList();
    static int Change(List<Microsoft.Xna.Framework.Color[]> of, int x0, int x1, int y0, int y1) => Enumerable.Range(1, of.Count - 1).Max(f =>
    {
        int n = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                var (a, b) = (of[f - 1][y * 1280 + x], of[f][y * 1280 + x]);
                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 30) n++;
            }
        return n;
    });
    int most = Change(pictures, 545, 735, 255, 390);
    int red = Enumerable.Range(265, 75).Sum(y => Enumerable.Range(570, 140).Count(x => pictures[^1][y * 1280 + x] is var c && c.R > c.B));
    return $"{most} {red} {off} {Change(above[..9], 532, 752, 340, 720)}";            // the last box holds the bright middle of its light, and no line of the road. In the tenth picture a lamp shines into it
}

// Every kind of car, side by side in an empty city, drives away from the sun at 14 m/s, and the eye behind them at the same speed, so that they stay where they are in the picture:
// 105 and then 200 m away, how many of the pixels on them change from one frame to the next, the most in any frame.
static string FarShade()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    var cars = Directory.GetFiles(CityFiles.Models, "*body*.mesh").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal).ToArray();
    for (int i = 0; i < cars.Length; i++) pieces.Add(new(cars[i], 160, 60 + (i - cars.Length / 2) * 4, 0, 0));
    var (pictures, changes) = (new List<Microsoft.Xna.Framework.Color[]>(), new List<int>());
    foreach (int away in new[] { 105, 200 })
    {
        pictures.Clear();
        CityGame.Take(new CityRuns(Enumerable.Range(0, 7).Select(i => 160 + i * .23f).Select(x => new CityRuns.Shot("", "", 160, 0, 0, Eye: new(x - away, 60, 2.5f), Target: new(x, 60, .7f), Talk: game =>
        {
            // as the traffic, whose batches may move
            foreach (var b in game.Scene.Areas.Where(b => cars.Contains(b.Model.Name)))
            {
                b.Moves = true;
                b.Move(0, b.Places[0].By(new(x - b.From.X - b.Places[0].Place.X, 0, 0)), b.From);
            }
            return true;
        })), "out", 14, pictures.Add) { City = region, Film = true, Picture = Path.Combine("out", $"far_shade_{away}.png") });
        // from .4 m above the road, which has the shadows of the cars, to the lowest roof, and .6 m to both sides of the middle of each car: beside them the edges of the grass slide by, which is no flicker
        float meter = 640 / .7f / away;
        int Row(float up) => (int)(360 - (up - .7f) * meter);
        var across = Enumerable.Range(0, cars.Length).SelectMany(i => Enumerable.Range((int)(640 + ((i - cars.Length / 2) * 4 - .6f) * meter), (int)(1.2f * meter))).ToArray();
        changes.Add(Enumerable.Range(2, pictures.Count - 2).Max(f => Enumerable.Range(Row(1.2f), Row(.4f) - Row(1.2f)).Sum(y => across.Count(x =>
            pictures[f - 1][y * 1280 + x] is var a && pictures[f][y * 1280 + x] is var b && Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 60))));
    }
    return $"{cars.Length} {string.Join(' ', changes)}";
}

// What a shadow map gets from a triangle half way down the sunbeams and from one far beyond the end of the map, when they stand still and when they move.
// As in the game, the graphics card doesn't cut off what lies beyond.
static string CasterEnd()
{
    City.Open();
    var values = new List<float>();
    CityGame.Take(new CityRuns([new("", "", 160, 50, 0, Talk: game =>
    {
        var device = game.GraphicsDevice;
        using var fx = new Effect(device, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Cel.mgfx")));
        using var map = new RenderTarget2D(device, 4, 4, false, SurfaceFormat.Single, DepthFormat.Depth24);
        using var open = new RasterizerState { CullMode = CullMode.None, DepthClipEnable = false };
        fx.Parameters["LightView"].SetValue(Microsoft.Xna.Framework.Matrix.Identity);
        fx.Parameters["CascadeClip"].SetValue(new Microsoft.Xna.Framework.Vector4(0, 0, 1, 0));
        fx.CurrentTechnique = fx.Techniques["Caster"];
        // position, normal, shade, place, paint, lean
        var form = new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0), new VertexElement(12, VertexElementFormat.Vector4, VertexElementUsage.Normal, 0),
            new VertexElement(28, VertexElementFormat.Vector4, VertexElementUsage.Color, 2), new VertexElement(44, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1),
            new VertexElement(60, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2), new VertexElement(76, VertexElementFormat.Single, VertexElementUsage.TextureCoordinate, 3));
        foreach (float moves in new[] { 0f, 1 })
            foreach (float depth in new[] { .5f, 1.6f })
            {
                using var corners = new VertexBuffer(device, form, 3, BufferUsage.WriteOnly);
                corners.SetData(new[] { (-1, -1), (3, -1), (-1, 3) }.SelectMany(c => new float[] { c.Item1, c.Item2, depth, 0, 0, 1, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 }).ToArray());
                device.SetRenderTarget(map);
                device.Clear(Microsoft.Xna.Framework.Color.White);
                (device.BlendState, device.DepthStencilState, device.RasterizerState) = (BlendState.Opaque, DepthStencilState.Default, open);
                device.SetVertexBuffer(corners);
                fx.Parameters["Riding"].SetValue(moves);
                fx.CurrentTechnique.Passes[0].Apply();
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, 1);
                device.SetRenderTarget(null);
                var got = new float[16];
                map.GetData(got);
                values.Add(got[5]);
            }
        return true;
    })], "out", 14, _ => { }) { City = City.Build(), Picture = Path.Combine("out", "caster_end.png") });
    return string.Join(' ', values.Select(v => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
}

// The red car in an empty city, from behind, 50 and 200 m away: how many pixels are as dark as an outline, and how many are red.
static string FarCar()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityGame.Take(new CityRuns(new[] { 50, 200 }.Select(d => new CityRuns.Shot("", "", 160, 50, 0, Beside: new(-d, 0, 2.4f))), "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "far_car.png") });
    return string.Join('\n', pictures.Select(p =>
    {
        var near = Enumerable.Range(310, 100).SelectMany(y => p.Skip(y * 1280 + 590).Take(100)).ToArray();
        return $"{near.Count(c => c is { R: < 70, G: < 70, B: < 100 })} {near.Count(c => c.R > c.G + 40)}";
    }));
}

// A house and a high tower, by day and at night. How many pixels differ: 1 m before the model begins to turn into its box, between the model and the model with its box, and between the model and nothing.
// 1 m after it has, between the box and the box with its model, and between the box and nothing. Then from 6 of its radius away, when the town isn't loaded: pixels of the box, of the model, and of both.
// Last, the most that differ clearly over a single meter on the way between the two.
static string FarTown()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.Hubs[0].Sections[0].Pieces;
    var palette = new Palette(CityFiles.Materials);
    var lines = new List<string>();
    Night.Far = false;                                                   // the points of its windows, which are there with both
    foreach (var name in new[] { "house_74", "tower_bands_52" })
        foreach (double hour in new[] { 14, 21 })
        {
            pieces.Clear();
            var piece = new CityGen.Piece(name, 160, 90, 0, 30);
            pieces.Add(piece);
            var town = FarTowns.Of(region, palette, default, (hub, p) => new(160, 90, 0, MathF.PI / 6)).First(t => t != null)!;
            var ball = town.Boxes[0].Model;
            var middle = new Microsoft.Xna.Framework.Vector3(ball.X, ball.Y, ball.Z);
            float smallest = 1280 / 2 / CameraAim.Lens / Culling.Smallest, end = Math.Min(FarTowns.From, ball.W * (1 + smallest)), begin = end * (1 - 2 * Batch.Soft);
            // what begins and ends, and each of its 16 steps
            var steps = Enumerable.Range(0, 16).Select(k => (k + .5f) / 16).Append(0).Append(1).SelectMany(s => new[] { -.5f, .5f }.Select(more => begin + (end - begin) * s + more));
            Microsoft.Xna.Framework.Color[][] Pictures(bool model, bool box, bool there = true)
            {
                pieces.Clear();
                if (model) pieces.Add(piece);
                var pictures = new List<Microsoft.Xna.Framework.Color[]>();
                var shots = new[] { begin - 1, end + 1, ball.W * 6 }.Concat(model && box ? steps : []).Select(d => new CityRuns.Shot("", "", 160, 50, 0, Eye: middle + Microsoft.Xna.Framework.Vector3.Normalize(new(-.5f, -1, .3f)) * d, Target: middle, Talk: g =>
                {
                    foreach (var b in g.Batches) if (FarTowns.Has(Path.GetFileNameWithoutExtension(b.Model.Name))) b.Until = FarTowns.From;
                    g.Renderer.Towns.Show(box ? [town] : [], there ? region.Hubs.ToHashSet() : []);
                    return true;
                }));
                CityGame.Take(new CityRuns(shots.ToArray(), "out", hour, pictures.Add) { City = region, Picture = Path.Combine("out", "far_town.png") });
                return pictures.ToArray();
            }
            Microsoft.Xna.Framework.Color[][] none = Pictures(false, false), model = Pictures(true, false), box = Pictures(false, true), both = Pictures(true, true), away = Pictures(false, true, false);
            // the middle of the picture: at night the sky glows over a town that is there
            Microsoft.Xna.Framework.Color[] Middle(Microsoft.Xna.Framework.Color[] p) => Enumerable.Range(300, 120).SelectMany(y => p.Skip(y * 1280 + 580).Take(120)).ToArray();
            bool Other((Microsoft.Xna.Framework.Color A, Microsoft.Xna.Framework.Color B) p) => Math.Abs(p.A.R - p.B.R) + Math.Abs(p.A.G - p.B.G) + Math.Abs(p.A.B - p.B.B) > 6;
            int Differ(Microsoft.Xna.Framework.Color[] a, Microsoft.Xna.Framework.Color[] b) => Middle(a).Zip(Middle(b)).Count(Other);
            var (here, real) = (away[2].Zip(none[2]).Select(Other).ToArray(), model[2].Zip(none[2]).Select(Other).ToArray());
            int most = both.Skip(3).Chunk(2).Max(p => Middle(p[0]).Zip(Middle(p[1])).Count(c => Math.Abs(c.First.R - c.Second.R) + Math.Abs(c.First.G - c.Second.G) + Math.Abs(c.First.B - c.Second.B) > 45));
            // how far apart the average colors of the two are, where both are
            var tint = Enumerable.Range(0, here.Length).Where(i => here[i] && real[i]).Aggregate(Microsoft.Xna.Framework.Vector3.Zero, (sum, i) => sum + away[2][i].ToVector3() - model[2][i].ToVector3()) * 255 / Math.Max(here.Zip(real).Count(p => p.First && p.Second), 1);
            lines.Add($"{Differ(model[0], both[0])} {Differ(model[0], none[0])} {Differ(box[1], both[1])} {Differ(box[1], none[1])} {here.Count(b => b)} {real.Count(b => b)} {here.Zip(real).Count(p => p.First && p.Second)} {most} {tint.Length():0}");
        }
    Night.Far = true;
    return string.Join('\n', lines);
}

// A tree in an empty city, 35 m away. For some hours: how many of its pixels are darker than those one to three pixels to the left and to the right,
// and how many it has. Outlines are among the first, and the stripes of a face that shadows itself.
static string Crown()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("crown_zelkova_1_12", 160, 90, 0, 270));
    return string.Join('\n', new[] { 7, 11.85 }.Select(hour =>
    {
        Microsoft.Xna.Framework.Color[] picture = [];
        var shot = new CityRuns.Shot("", "", 160, 50, 0, Eye: new(160, 55, 2.5f), Target: new(160, 90, 7));
        CityGame.Take(new CityRuns(new[] { shot }, "out", hour, pixels => picture = pixels) { City = region, Picture = Path.Combine("out", "crown.png") });
        bool Leaf(int i) => picture[i] is var c && c.G > c.R + 15 && c.G > c.B + 15;
        float Light(int i) => picture[i].R * .299f + picture[i].G * .587f + picture[i].B * .114f;
        int striped = 0, all = 0;
        for (int y = 40; y < 400; y++)
            for (int x = 400; x < 880; x++)
            {
                int i = y * 1280 + x;
                if (!Leaf(i)) continue;
                all++;
                if (Enumerable.Range(1, 3).Any(k => Leaf(i - k) && Leaf(i + k) && Light(i) < Math.Min(Light(i - k), Light(i + k)) - 12)) striped++;
            }
        return $"{striped} {all}";
    }));
}

// The camera looks right at the sun, and at night at the moon, without clouds: the colors at so many times its radius to the right of its middle.
static string SunRings()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    return string.Join('\n', new[] { 14, 21.0 }.Select(hour =>
    {
        Microsoft.Xna.Framework.Color[] picture = [];
        var disc = hour == 21 ? Night.MoonSeen : (Microsoft.Xna.Framework.Vector3)Daylight.SunPath.Disc(hour);
        var eye = new Microsoft.Xna.Framework.Vector3(160, 50, 60);
        var shot = new CityRuns.Shot("", "", 160, 50, 0, Eye: eye, Target: eye + disc * 100, Talk: g => { g.Sky.Begin(new(0, 680, new(11, 4.5f))); return true; });
        CityGame.Take(new CityRuns(new[] { shot }, "out", hour, pixels => picture = pixels) { City = region, Picture = Path.Combine("out", "rings.png") });
        return string.Join(' ', new[] { .5f, 1.3f, 1.55f, 1.75f, 2.1f, 2.45f, 2.65f, 3 }.Select(r =>
        {
            var c = picture[360 * 1280 + 640 + (int)(MathF.Tan(Daylight.SunPath.Radius(disc.Z) * r) / CameraAim.Lens * 640)];
            return $"{c.R:X2}{c.G:X2}{c.B:X2}";
        }));
    }));
}

static string[] TreeSorts() => ["woods_1", "woods_2", "cedars", "tree_1_14", "crown_camphor_1_12", "crown_zelkova_1_12", "crown_cherry_1_12", "crown_ginkgo_1_12"];

// Every sort of tree in an empty city, at some hours, where its model changes: in four steps, or at once at the third of these distances. From 2 cm before each and 2 cm after it:
// how many pixels change much, at most; how many change at all, at all of them together; how many the tree has; and its triangles before, amid and after the change.
static string TreeSwitch()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    var lines = new List<string>();
    float[] steps = [.125f, .375f, .5f, .625f, .875f];
    CityGame? game = null;
    FarMaps.AllAtOnce = true;                                            // so that the triangles are those of every map
    foreach (var sort in TreeSorts())
    {
        var model = new CelModel(null, CityFiles.Model(sort), new Palette(CityFiles.Materials));
        var middle = new Microsoft.Xna.Framework.Vector3(160 - (model.Box.Min.X + model.Box.Max.X) / 2, 90 - (model.Box.Min.Y + model.Box.Max.Y) / 2, (model.Box.Min.Z + model.Box.Max.Z) / 2);
        float radius = new Batch(model, [default], true, part: true, trees: true).Radius;
        var way = Microsoft.Xna.Framework.Vector3.Normalize(new(-.5f, -1, .16f));
        foreach (float at in new[] { 250f, 500, 1000 }.Where(at => at < 500 || (at < 1000 ? CityFiles.HasFarthest(sort) : LandWoods.For(sort) != null)))
        {
            // turned by half a circle, so its distance counts as it is
            var shots = steps.SelectMany(s => new[] { -.02f, .02f }.Select(more => at / Batch.Sooner * (1 + Batch.Soft * (2 * s - 1)) + more)).Append(at / Batch.Sooner * .9f).Append(at / Batch.Sooner * 1.1f)
                .Select(d => new CityRuns.Shot("", "", 160, 50, 0, Eye: middle + way * (d + radius), Target: middle, Talk: g => { game = g; return true; })).ToArray();
            foreach (double hour in new[] { 14, 17.5 })
            {
                var triangles = new List<int>();
                List<Microsoft.Xna.Framework.Color[]> Pictures()
                {
                    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
                    triangles.Clear();
                    CityGame.Take(new CityRuns(shots, "out", hour, p => { pictures.Add(p); triangles.Add(game!.Renderer.Triangles); }) { City = region, Picture = Path.Combine("out", "tree.png") });
                    return pictures;
                }
                var without = Pictures();
                var bare = triangles.ToArray();
                pieces.Add(new(sort, 160, 90, 0, 180));
                var with = Pictures();
                pieces.Clear();
                int Differ(Microsoft.Xna.Framework.Color[] a, Microsoft.Xna.Framework.Color[] b, int more) => a.Zip(b).Count(p => Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.G - p.Second.G) + Math.Abs(p.First.B - p.Second.B) > more);
                int most = Enumerable.Range(0, steps.Length).Max(i => Differ(with[2 * i], with[2 * i + 1], 45)), any = Enumerable.Range(0, steps.Length).Sum(i => Differ(with[2 * i], with[2 * i + 1], 6));
                lines.Add($"{sort} {hour} {at} {most} {any} {Differ(without[4], with[4], 45)} {triangles[^2] - bare[^2]} {triangles[4] - bare[4]} {triangles[^1] - bare[^1]}");
            }
        }
    }
    FarMaps.AllAtOnce = false;
    return string.Join('\n', lines);
}

// For a tree and woods close by, the shadow of a tree alone, the wires between two poles, and a tree 600 m away: how many pixels a wind that is switched off for them, no wind, a light one, and a storm change, and how many the storm changes in the next half a second.
static string Wind()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    var middle = new Microsoft.Xna.Framework.Vector3(160, 90, 0);
    // where the shadow of its top falls, seen from above and beside it, so that the tree is not in the picture
    var sun = Daylight.SunPath.Light(14);
    var shade = new Microsoft.Xna.Framework.Vector3(-sun.X, -sun.Y, 0) * (7 / sun.Z);
    return string.Join('\n', new[] { ("tree", "tree_1_10", new(0, -14, 3), new(0, 0, 5)), ("woods", "woods_1", new(0, -22, 5), new(0, 0, 5)), ("shadow", "tree_1_10", shade * 1.9f + new Microsoft.Xna.Framework.Vector3(0, 0, 5), shade * 1.2f), ("rice", "ripe", new(0, -5, 1.5f), new(0, 0, .3f)), ("grass", "susuki", new(0, -5, 1.5f), new(0, 0, .8f)), ("stubble", "stubs", new(0, -5, 1.5f), new(0, 0, .1f)), ("wires", "", new(-9, 0, 5), new(0, 0, 9)), ("far", "tree_1_10", new Microsoft.Xna.Framework.Vector3(0, -600, 9), new Microsoft.Xna.Framework.Vector3(0, 0, 5)) }.Select(look =>
    {
        var (name, model, eye, target) = look;
        pieces.Clear();
        if (model != "") pieces.Add(new(model, 160, 90, 0, 20));
        foreach (var section in region.All.SelectMany(l => l.Sections)) section.Wires.Clear();
        if (model == "") region.All.SelectMany(l => l.Sections).First().Wires.Add(new(160, 75, 160, 105));
        CityRuns.Shot Of(float leans, float wind, int steps) => new("", "", 160, 50, 0, Eye: middle + eye, Target: middle + target, Talk: g =>
        {
            g.Renderer.Clouds!.Plan.Sway = (leans, .5f, 2, 10000);
            g.Renderer.Clouds.Plan.Wires = (12, leans * 5);
            g.Sky.Begin(g.Sky.Now.Blowing(g.Renderer.Clouds.Plan.Over(wind)));
            for (int i = 0; i < 300 + steps; i++) g.Sky.Step(1 / 120f, g.Renderer.Clouds.Plan.AtGround(g.Sky.Now.Wind));
            g.Drive(default, 1 / 60f);
            return true;
        });
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        CityGame.Take(new CityRuns([Of(0, 25, 0), Of(0, 25, 0), Of(.02f, 0, 0), Of(.02f, 3.6f, 0), Of(.02f, 25, 0), Of(.02f, 25, 60)], "out", 14, p => pictures.Add(p)) { City = region, Picture = Path.Combine("out", "wind.png") });
        // the first picture after a load can differ in a pixel, so it doesn't count
        int Differ(int a, int b) => pictures[a + 1].Zip(pictures[b + 1]).Count(p => Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.G - p.Second.G) + Math.Abs(p.First.B - p.Second.B) > 12);
        return $"{name} {Differ(0, 1)} {Differ(0, 2)} {Differ(0, 3)} {Differ(3, 4)}";
    }));
}

// Pictures of a place in some winds: the place to count from, x,y,degrees of the car or x,y,height,x,y,height of the eye and what it looks at, the start of the files' names, and for each m/s at the ground:seconds.
// The sliders of the clouds with the real key and a mouse, as Story tries them, and how much of the picture the rain changes. With a folder it saves the pictures.
static string RainKey(string[] folder)
{
    City.Open();
    var region = City.Build();
    var game = CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    game.Put(StoryPlaces.Find(region.Plan, folder.Length > 1 ? folder[1] : "Alpha.Side at 10")!.Value, MathF.PI / 2);
    var lines = new List<string>();
    Sliders(game, lines, "clouds", Microsoft.Xna.Framework.Input.Keys.K, game.CloudPanel, () => game.Sky.Now, new(913, 384 + 80 + 50), name =>
    {
        if (folder.Length == 0 || name is not ("clouds open" or "clouds rain" or "clouds hail" or "clouds reset")) return;
        for (int i = 0; i < 90; i++) game.Drive(default, 1 / 60f);
        game.RunOneFrame();
        game.RunOneFrame();
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], name + ".png"));
    });
    return string.Join('\n', lines);
}

// Pictures of places: a file name for them and the hour, then for each a place, how hard it rains, or hails with an h after it, the wind at the ground, with +n for n frames later, and, for another view than the driving camera's, how many meters the eye is ahead of the car, left of it and up.
static string RainLook(string[] a)
{
    City.Open();
    float N(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    var region = City.Build();
    int n = 0;
    CityGame.Take(new CityRuns(a[2..].Select(w => w.Split('|')).Select(w => Spot.Read(w[0], region) with { Beside = w.Length > 5 ? new(N(w[3]), N(w[4]), N(w[5])) : null, Talk = g =>
    {
        g.Sky.Begin(g.Sky.Now.Blowing(g.Renderer.Clouds!.Plan.Over(N(w[2].Split('+')[0]))) with { Rain = N(w[1].TrimEnd('h')), Hail = w[1].EndsWith('h') });
        g.BeginRain();
        // a speed in km/h may come last
        float way = g.Car.Heading;
        float Straight() => Math.Clamp((way - g.Car.Heading) * 3, -1, 1);
        float fast = w.Length is 4 or 7 ? N(w[^1]) / 3.6f : 0;
        if (fast > 0) g.ChangeTo("sports");
        for (int i = 0; i < 1200 && g.Car.Speed < fast; i++) g.Drive(new(1, Straight()), 1 / 60f);
        for (int i = 0; i < 30 + (w[2].Contains('+') ? N(w[2].Split('+')[1]) : 0); i++) g.Drive(fast > 0 ? new(g.Car.Speed < fast ? 1 : 0, Straight()) : default, 1 / 60f);
        if (fast > 0) Console.Error.WriteLine(g.Status);
        return true;
    } }).ToArray(), "out", N(a[1]), p => File.WriteAllBytes(a[0] + n++ + ".raw", p.SelectMany(c => new[] { c.R, c.G, c.B }).ToArray())) { Picture = Path.Combine("out", "rain.png") });
    return "ok";
}

// What the shelter from the rain costs at a place: for each size of the blocks in a steady wind, in one that turns, and while driving, the ms of a picture for all of the rain and how many blocks were found out.
static string RainCost(string[] a)
{
    City.Open();
    var region = City.Build();
    var lines = new List<string>();
    CityGame.Take(new CityRuns([Spot.Read(a[0], region) with { Talk = g =>
    {
        lines.AddRange(g.RainCosts([.. a[1..].Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture))]));
        lines.AddRange(g.HitCosts());
        lines.AddRange(g.HailCosts());
        return true;
    } }], "out", 14, _ => { }) { Picture = Path.Combine("out", "rain.png") });
    return string.Join('\n', lines);
}

static string WindLook(string[] a)
{
    City.Open();
    float N(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    var at = a[1].Split(',').Select(N).ToArray();
    CityRuns.Shot Of(float wind, float seconds) => new("", "", at.Length > 6 ? at[6] : at[0], at.Length > 6 ? at[7] : at[1], at.Length > 6 ? at[8] : at.Length > 3 ? 90 : at[2], Eye: at.Length > 3 ? new(at[0], at[1], at[2]) : null, Target: at.Length > 3 ? new(at[3], at[4], at[5]) : default, In: a[0], Talk: g =>
    {
        g.Sky.Begin(g.Sky.Now.Blowing(g.Renderer.Clouds!.Plan.Over(wind)));
        // leaves fly around the eye, and need the time that they take to come there
        if (at.Length > 3 && g.Region.Plan.Hubs.Find(h => h.Name == a[0]) is { } hub)
        {
            var from = new Microsoft.Xna.Framework.Vector3((float)hub.X, (float)hub.Y, (float)hub.Rise);
            g.Look(from + new Microsoft.Xna.Framework.Vector3(at[0], at[1], at[2]), from + new Microsoft.Xna.Framework.Vector3(at[3], at[4], at[5]));
        }
        for (int i = 0; i < 60 * seconds; i++) g.Drive(default, 1 / 60f);
        return true;
    });
    int n = 0;
    CityGame.Take(new CityRuns(a[3..].Select(w => w.Split(':')).Select(w => Of(N(w[0]), N(w[1]))).ToArray(), "out", 14, p =>
    {
        File.WriteAllBytes(a[2] + n++ + ".raw", p.SelectMany(c => new[] { c.R, c.G, c.B }).ToArray());
    }) { Picture = Path.Combine("out", "wind.png") });
    return "ok";
}

// Woods of one sort from their shaded side, from 330, 900 and 1400 m away: how bright they are on average with the light models that are drawn there, and with the full ones, in hundredths.
static string TreeLight()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    var lines = new List<string>();
    foreach (var sort in new[] { "woods_1", "woods_2", "cedars", "tree_1_14", "tree_2_14", "crown_cherry_1_8", "crown_camphor_1_12" })
    {
        pieces.Clear();
        for (int x = 0; x < 12; x++)
            for (int y = 0; y < 12; y++) pieces.Add(new(sort, 80 + x * 14, 10 + y * 14, 0, (x * 70 + y * 130) % 360));
        var way = Microsoft.Xna.Framework.Vector3.Normalize(new(.5f, .62f, .12f));
        var shots = new[] { 330, 900, 1400 }.Select(d => new CityRuns.Shot("", "", 160, 50, 0, Eye: new Microsoft.Xna.Framework.Vector3(157, 87, 6) + way * d, Target: new(157, 87, 6))).ToArray();
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        foreach (float far in new[] { float.MaxValue, 200 })
        {
            Batch.Farthermost = far;
            CityGame.Take(new CityRuns(shots, "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "tree.png") });
        }
        Batch.Farthermost = float.MaxValue;
        // where the trees stand in the picture
        int Bright(Microsoft.Xna.Framework.Color[] p, int wide, int high) => (int)(Enumerable.Range(360 - high, 2 * high).Average(y => Enumerable.Range(640 - wide, 2 * wide).Average(x => p[y * 1280 + x] is var c ? c.R + c.G + c.B : 0)) * 100);
        lines.Add($"{sort} {Bright(pictures[0], 150, 14)} {Bright(pictures[3], 150, 14)} {Bright(pictures[1], 60, 5)} {Bright(pictures[4], 60, 5)} {Bright(pictures[2], 38, 3)} {Bright(pictures[5], 38, 3)}");
    }
    return string.Join('\n', lines);
}

// Every sort of tree in an empty city, where its light models throw the shadows: how many pixels of it and of the ground around it are much darker than with
// the shadows of the full one, from 100 and from 200 m away.
static string TreeShade()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    var lines = new List<string>();
    foreach (var sort in TreeSorts())
    {
        pieces.Clear();
        pieces.Add(new(sort, 160, 90, 0, 180));
        // seen from the side of the sun, where its light lies on it. 100 m: in the third map, 200 m: in the last
        foreach (int hour in new[] { 8, 16 })
        {
            var sun = Daylight.SunPath.Light(hour);
            var way = Microsoft.Xna.Framework.Vector3.Normalize(new(sun.X, sun.Y, sun.Z * .3f));
            var shots = new[] { 100, 200 }.Select(d => new CityRuns.Shot("", "", 160, 50, 0, Eye: new Microsoft.Xna.Framework.Vector3(160, 90, 6) + way * d, Target: new(160, 90, 6))).ToArray();
            List<Microsoft.Xna.Framework.Color[]> Pictures(bool full)
            {
                var pictures = new List<Microsoft.Xna.Framework.Color[]>();
                Batch.FullShadows = full;
                CityGame.Take(new CityRuns(shots, "out", hour, pictures.Add) { City = region, Picture = Path.Combine("out", "tree.png") });
                Batch.FullShadows = false;
                return pictures;
            }
            var (light, full) = (Pictures(false), Pictures(true));
            static int Sum(Microsoft.Xna.Framework.Color c) => c.R + c.G + c.B;
            lines.Add($"{sort} {hour} " + string.Join(' ', light.Zip(full, (l, f) => l.Zip(f).Count(p => Sum(p.First) < Sum(p.Second) - 60))));
        }
    }
    return string.Join('\n', lines);
}

// Two buildings that are lower than the model of all heights, close by and so far away that their lines fade: how many pixels differ from the same with a model for
// each height, and how many the buildings have.
static string TallHouses()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.Hubs[0].Sections[0].Pieces;
    Microsoft.Xna.Framework.Vector3 middle = new(160, 90, 8), way = Microsoft.Xna.Framework.Vector3.Normalize(new(-.5f, -1, .4f));
    var shots = new[] { 30, 1100 }.Select(d => new CityRuns.Shot("", "", 160, 50, 0, Eye: middle + way * d, Target: middle)).ToArray();
    List<Microsoft.Xna.Framework.Color[]> Pictures(bool there, bool off = false)
    {
        pieces.Clear();
        if (there) pieces.AddRange([new("zakkyo_56x2", 156, 90, 0, 0), new("zakkyo_56x5", 164, 90, 0, 0)]);
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        Tall.Off = off;
        CityGame.Take(new CityRuns(shots, "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "tall.png") });
        Tall.Off = false;
        return pictures;
    }
    var (none, one, own) = (Pictures(false), Pictures(true), Pictures(true, true));
    static int Differ(Microsoft.Xna.Framework.Color[] a, Microsoft.Xna.Framework.Color[] b) => a.Zip(b).Count(p => Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.G - p.Second.G) + Math.Abs(p.First.B - p.Second.B) > 12);
    return string.Join('\n', shots.Select((_, i) => $"{Differ(one[i], own[i])} {Differ(own[i], none[i])}"));
}

// Behind the car after hard braking, in an empty city: how many pixels of the road are in shade there, away from the shadow of the car.
static string Smoke()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    Microsoft.Xna.Framework.Color[] picture = [];
    var shot = new CityRuns.Shot("", "", 104, 48, 0, 4.6f, 1, Seconds2: 1, Throttle2: -1, Beside: new(-6, 4.5f, 2.4f));
    CityGame.Take(new CityRuns(new[] { shot }, "out", 14, pixels => picture = pixels) { City = region, Picture = Path.Combine("out", "smoke.png") });
    return Enumerable.Range(430, 130).Sum(y => Enumerable.Range(780, 220).Count(x => picture[y * 1280 + x] is var c && c.R < 45 && c.G is > 90 and < 125 && c.B is > 100 and < 140)).ToString();
}

// Two tracks of tires in the water that cross on a road, from above: how much the most changed pixel changes, in percent of the usual one. And how many change.
static string TireWaterCross()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityRuns.Shot With(float strength) => new("", "", 104, 48, 0, Eye: new(112, 45, 8), Target: new(112, 48, 0), Talk: g =>
    {
        (g.Renderer.Clouds!.Plan.Rain.Drops, g.Renderer.Clouds.Plan.Rain.Splashes, g.CarEffects.Settings.StreakStrength) = (0, 0, strength);
        g.Sky.Begin(g.Sky.Now with { Rain = 1 });
        g.BeginRain();
        var (water, from) = (g.CarEffects.Water, g.Car.InWorld - g.Car.Position);
        water.Clear();
        water.Rain = 1;
        void Roll(int wheel, System.Numerics.Vector2 at, System.Numerics.Vector2 way)
        {
            for (float s = -2; s <= 2; s += .25f) water.Tracks.Add(wheel, new(at + way * s - from, 0, CarPhysics.Surface.Road, way, 1, 0, 0), .6f, 1, g.CarEffects.Time);
        }
        Roll(0, new(112, 48), new(1, 0));
        Roll(1, new(112, 48), new(0, 1));
        return true;
    });
    CityGame.Take(new CityRuns([With(0), With(0), With(.4f)], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "water.png") });
    // the first picture after a load can differ in a pixel, so it doesn't count
    var changes = pictures[1].Zip(pictures[2], (a, b) => b.R + b.G + b.B - a.R - a.G - a.B).Where(d => d > 20).Order().ToArray();
    return changes.Length == 0 ? "0 0" : $"{changes[^20] * 100 / changes[changes.Length / 2]} {changes.Length}";
}

// A wreck stands beside the first cedar that can burn. How many pieces of trees are burnt before, 40 s after, and after R.
static string BurnsAndR()
{
    City.Open();
    string text = "";
    CityGame.Take(new CityRuns([new("", "", 115, 80, 0, Talk: g =>
    {
        IEnumerable<Batch> Trees() => ((Around)typeof(CityGame).GetField("_around", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(g)!).Batches.Where(b => b.Trees);
        void Count() => text += Trees().Sum(b => b.Places.Count(c => c.Lean >= 4)) + " ";
        Count();
        g.JumpTo(new(-1850, -3700));
        var cedars = Trees().First(b => b.Model.Name == "cedars");
        if (!cedars.Places.Any(c => g.SetsOnFire(new System.Numerics.Vector2(c.Place.X, c.Place.Y) + cedars.From, true))) return false;
        for (int n = 0; n < 60 * 40; n++) g.Drive(default, 1 / 60f);
        Count();
        g.BeginAgain();
        Count();
        return true;
    })], "out", null, _ => { }) { Picture = Path.Combine("out", "fire.png") });
    return text.Trim();
}

// The game plays with one that has no picture, over a line in memory. Pump: lets both talk for so many seconds of the real time, by which players go.
static string BurnsWith(Func<CityGame, Dictionary<System.Net.SocketAddress, Queue<(byte[], System.Net.SocketAddress)>>, Action<string>, bool> play)
{
    City.Open();
    var said = new List<string>();
    CityGame.Take(new CityRuns([new("", "", 115, 80, 0, Talk: g => { g.JumpTo(new(-1850, -3700)); return play(g, [], said.Add); })], "out", null, _ => { }) { Picture = Path.Combine("out", "fire.png") });
    return string.Join("\n", said);
}

static System.Net.SocketAddress At(int port) => new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, port).Serialize();

static List<Online.Blaze?> Pump(CityGame g, Online.Party other, double seconds)
{
    var step = typeof(CityGame).GetMethod("StepParty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    var told = new List<Online.Blaze?>();
    var clock = System.Diagnostics.Stopwatch.StartNew();
    while (clock.Elapsed.TotalSeconds < seconds)
    {
        step.Invoke(g, null);
        other.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
        while (other.Next(out var h)) if (h.Kind == Online.Kind.Blaze) told.Add(h.Data.Length == 0 ? null : Online.Blaze.Read(h.Data)!);
        Thread.Sleep(4);
    }
    return told;
}

static bool LightsACedar(CityGame g)
{
    var around = (Around)typeof(CityGame).GetField("_around", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(g)!;
    var cedars = around.Batches.First(b => b.Trees && b.Model.Name == "cedars");
    return cedars.Places.Any(c => g.SetsOnFire(new System.Numerics.Vector2(c.Place.X, c.Place.Y) + cedars.From, true));
}

static void Goes(CityGame g, float seconds) { for (int n = 0; n < 60 * seconds; n++) g.Drive(default, 1 / 60f); }

static string BurnsAsHost() => BurnsWith((g, net, say) =>
{
    static string Fires(IEnumerable<Online.Blaze?> all) => string.Join(" ", all.Select(b => b == null ? "whole" : FormattableString.Invariant($"{b.Trees.Length}@{b.Age:0}{(float.IsFinite(b.Rain) ? " rain" : "")}")));
    var same = g.Made();
    var host = new Online.Host(new LineInMemory(net, At(1)), same, "a");
    g.Begin(host);
    LightsACedar(g);
    Goes(g, 20);
    int trees = g.Wildfires[0].Trees!.Length;
    using var guest = new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, same, "b", 2);
    var told = Pump(g, guest, 1);
    say($"newcomer: {told.Count} of {trees == told[0]!.Trees.Length}, {told[0]!.Age > 18}");
    var asks = new Online.Blaze(-1850 * 4, -2900 * 4, 1, new(3, 1), 500, 400, [new(-1850 * 4, -2900 * 4, 1, new(.5f, -.25f, 812.34f), 9, 2, 0), new(-1850 * 4 + 12, -2900 * 4, 0, new(0, 0, -1.5f), 7, 2, 9)]);
    guest.Say(Online.Kind.Blaze, asks.Bytes());
    say($"asked: {Fires(Pump(g, guest, 1))}, {g.Wildfires.Count}, at {g.Wildfires[^1].Trees![0].Fuel.At.Z} and {g.Wildfires[^1].Trees![1].Fuel.At.Z}");
    guest.Say(Online.Kind.Blaze, (asks with { X = asks.X + 16, Trees = [asks.Trees[0] with { X = asks.X + 16 }] }).Bytes());
    say($"by the same wreck: {Fires(Pump(g, guest, 1))}, {g.Wildfires.Count}");
    Goes(g, 35);
    guest.Say(Online.Kind.Blaze, asks.Bytes());
    say($"again: {Fires(Pump(g, guest, 1))}, {g.Wildfires.Count}");
    g.Sky.Set(g.Sky.Now with { Much = 1, Rain = 1 });
    Goes(g, 30);
    say($"rain: {Pump(g, guest, 1).Count(b => float.IsFinite(b!.Rain))}");
    guest.Say(Online.Kind.Blaze, (asks with { X = asks.X + 800, Trees = [asks.Trees[0] with { X = asks.X + 800 }] }).Bytes());
    say($"asked in the rain: {Fires(Pump(g, guest, 1))}, {g.Wildfires.Count}");
    g.BeginAgain();
    say($"R: {Fires(Pump(g, guest, 1))}, {g.Wildfires.Count}");
    return true;
});

static string BurnsAsGuest() => BurnsWith((g, net, say) =>
{
    var same = g.Made();
    using var host = new Online.Host(new LineInMemory(net, At(1)), same, "a");
    LightsACedar(g);
    Goes(g, 1);
    say($"own: {g.Wildfires.Count}");
    g.Begin(new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, same, "b", 2));
    Pump(g, host, 1);
    say($"joined: {host.There.Count()}, {g.Wildfires.Count}");
    g.JumpTo(new(-1850, -3700));
    LightsACedar(g);
    Goes(g, 1);
    var asked = Pump(g, host, 1);
    say($"asks: {asked.Count}, burns {g.Wildfires.Count}");
    host.Say(Online.Kind.Blaze, asked[0]!.Bytes());
    Pump(g, host, .5);
    Goes(g, 40);
    var around = (Around)typeof(CityGame).GetField("_around", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(g)!;
    int Burnt() => around.Batches.Where(b => b.Trees).Sum(b => b.Places.Count(c => c.Lean >= 4));
    say($"told: {g.Wildfires.Count}, burnt {Burnt() > 0}, all {g.Wildfires[0].Trees!.Length == asked[0]!.Trees.Length}");
    g.BeginAgain();
    say($"R: {g.Wildfires.Count}");
    g.JumpTo(new(-1850, -3700));
    around = (Around)typeof(CityGame).GetField("_around", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(g)!;
    say($"still burnt {Burnt() > 0}");
    host.Say(Online.Kind.Blaze, []);
    Pump(g, host, .5);
    say($"host's R: {g.Wildfires.Count}, burnt {Burnt()}");
    return true;
});

// A road without houses, with a cherry and two bushes. How many petals the cherry loses in a hit, how many leaves the car throws up in the first bush, and in the second
// one a car that something pushes.
static string ThrownLeaves()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.AddRange([new("crown_cherry_1_8", 150, 90, 0, 0), new("shrub", 150, 80, 0, 0), new("shrub", 149, 70, 0, 0)]);
    string text = "";
    CityGame.Take(new CityRuns([new("", "", 115, 80, 0, Talk: g =>
    {
        (g.CarEffects.Settings.LeavesAmount, g.CarEffects.Settings.GroundLeaves) = (1, 0);
        void Drive(float y, float to, Effects.BitKind kind)
        {
            g.Put(new(115, y), 0);
            for (int n = 0; n < 400 && g.Car.InWorld.X < to; n++) g.Drive(new(1, 0), 1 / 60f);
            text += g.CarEffects.Leaves.All.Count(b => b.Kind == kind) + " ";
        }
        Drive(90, 200, Effects.BitKind.Petal);
        Drive(80, 156, Effects.BitKind.Leaf);
        // no land, so the game has no things that move, and this one gets its place in every step
        var car = (CarPhysics.Car)typeof(CityGame).GetField("_car", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(g)!;
        g.Put(new(115, 70), 0);
        g.Drive(default, 1 / 30f);
        g.CarEffects.Leaves.Clear();
        car.Things = new([new("car", new(142, 70), 0, 0)], Things.Kinds);
        var from = g.Car.InWorld - g.Car.Position;
        car.Things.WakeAll(from);
        for (float x = 142; x < 155; x += 12 * Effects.Leaves.Step)
        {
            car.Things.Drive(0, from, new(x - from.X, 70 - from.Y, 0), System.Numerics.Quaternion.Identity, new(12, 0, 0));
            g.BrushBushes();
        }
        car.Things = null;
        text += g.CarEffects.Leaves.All.Count(b => b.Kind == Effects.BitKind.Leaf);
        return true;
    })], "out", 14, _ => { }) { City = region, Picture = Path.Combine("out", "leaves.png") });
    return text;
}

// A shop, and the car before it with a strip of white dust between them. By how many percent the dust veils the lines of the shop, its walls right beside those lines, and the line around the roof of the car.
static string Dust()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("konbini", 160, 78, 0, 0));
    var settings = Effects.EffectSettings.Parse(File.ReadAllText("effects.txt"));
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityRuns.Shot With(float dust) => new("", "", 160, 50, 0, Eye: new(160, 42, 2.6f), Target: new(160, 60, 2.2f), Talk: g =>
    {
        settings.DustAmount = dust;
        var (leaves, from) = (g.CarEffects.Leaves, g.Car.InWorld - g.Car.Position);
        leaves.Clear();
        for (int i = 0; i < 120; i++) leaves.Move(new DustStrip(56 - from.Y, 64 - from.Y), settings, new(30, 0), new(160 - from.X, 42 - from.Y, 2.6f), g.CarEffects.Time);
        return true;
    });
    CityGame.Take(new CityRuns([With(0), With(0), With(4)], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "dust.png") });
    // the first picture after a load can differ in a pixel, so it doesn't count
    int Sum(int picture, int x, int y) => pictures[picture][y * 1280 + x] is var c ? c.R + c.G + c.B : 0;
    float Veil(int x, int y) => 100f * (Sum(2, x, y) - Sum(1, x, y)) / (765 - Sum(1, x, y));
    (List<float> lines, List<float> walls, List<float> car) = ([], [], []);
    for (int y = 302; y < 400; y++)
        for (int x = 480; x < 800; x++)
        {
            if (Sum(1, x, y) >= 200) continue;
            foreach (int beside in new[] { x - 3, x + 3 })
            {
                if (Sum(1, beside, y) is not (> 300 and < 690)) continue;
                lines.Add(Veil(x, y));
                walls.Add(Veil(beside, y));
            }
        }
    for (int y = 445; y < 456; y++)
        for (int x = 480; x < 680; x++) if (Sum(1, x, y) < 200) car.Add(Veil(x, y));
    return FormattableString.Invariant($"{lines.Average():0} {walls.Average():0} {car.Average():0}");
}

// A shop behind the circle of a spot, and the car before it. By how many percent the rim covers the lines of the shop, its walls right beside those lines, and the line around the front of the car.
static string Circle()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("konbini", 164, 78, 0, 0));
    var book = Stories.StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p), StoryPlaces.Played());
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityRuns.Shot With(Stories.StoryBook talks) => new("", "", 155, 50, 0, Eye: new(160, 42, 1.2f), Target: new(160, 60, 1.2f), Talk: g => { g.Story.Book = talks; g.Story.Drive(g.Car.InWorld, 0); return true; });
    CityGame.Take(new CityRuns([With(Stories.StoryBook.Empty), With(Stories.StoryBook.Empty), With(book)], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "circle.png") });
    // the first picture after a load can differ in a pixel, so it doesn't count
    bool Ink(int x, int y) => pictures[1][y * 1280 + x] is var c && c.R < 75 && c.G < 75 && c.B < 75;
    int Red(int picture, int x, int y) => pictures[picture][y * 1280 + x].R;
    float Veil(int x, int y) => 100f * (Red(2, x, y) - Red(1, x, y)) / (245 - Red(1, x, y));
    (List<float> lines, List<float> walls, List<float> car) = ([], [], []);
    for (int y = 364; y < 384; y++)
        for (int x = 592; x < 890; x++)
            foreach (int beside in new[] { x - 3, x + 3 })
            {
                if (!Ink(x, y) || Ink(beside, y) || Red(1, beside, y) >= 180) continue;
                lines.Add(Veil(x, y));
                walls.Add(Veil(beside, y));
            }
    // the front of the car: ink with the bright ground right beside it
    for (int y = 385; y < 450; y++)
        for (int x = 200; x < 282; x++) if (Ink(x, y) && Red(1, x + 3, y) > 100 && Red(1, x + 5, y) > 100) car.Add(Veil(x, y));
    return FormattableString.Invariant($"{lines.Average():0} {walls.Average():0} {car.Average():0}");
}

// An empty city in the low sun, then with a mountain in the west that stands high over the sun, one that hides it up to a little over its middle, and one that just hides it: how many pixels of the ground are in warm light, and how strong the rays of the sun are in percent.
static string Hill()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var rays = new List<int>();
    CityGame? game = null;
    // hides: so many times the disc's radius over its middle
    CityRuns.Shot Behind(float hides)
    {
        var sun = Daylight.SunPath.Disc(17);
        float high = 864 / -sun.X * MathF.Sqrt(1 - sun.Z * sun.Z) * MathF.Tan(MathF.Asin(sun.Z) + hides * Daylight.SunPath.Radius(sun.Z));
        var land = Enumerable.Range(0, 101 * 101).Select(i => i % 101 is > 20 and < 29 ? high : 0).ToArray();
        return new("", "", 160, 50, 180, Talk: g => { g.Renderer.Hills.Hills = new(-1600, -1600, 32, 101, land); g.At(17); return true; });
    }
    var shot = new CityRuns.Shot("", "", 160, 50, 180, Talk: g => { game = g; return true; });
    CityGame.Take(new CityRuns([shot, Behind(6), Behind(.5f), Behind(1.5f)], "out", 17, p => { pictures.Add(p); rays.Add((int)(game!.RaysShown * 100)); }) { City = region, Picture = Path.Combine("out", "hill.png") });
    return string.Join(' ', pictures.Select(p => p.Skip(1280 * 400).Count(c => c.R > 150 && c.R > c.B + 60)).Concat(rays));
}

// Grass from above with the sun on it, and with the shade of a cloud where the game says that one is, at two hours: how bright each picture is. The wind brings the clouds there.
// With the eye at the surface of a cloud, looking away from it over an empty city, with mist and without: how far the ground close by, the land far away and the sky go toward the color of the mist, and how much mist there is.
static string CloudMist()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var sky = new CloudSky(1, 40, new(11, 4.5f));
    var eye = new Microsoft.Xna.Framework.Vector3(160, 50, 60);
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    float much = 0, from = 0, full = 0;
    var color = new Microsoft.Xna.Framework.Vector3();
    foreach (bool mist in new[] { true, false })
    {
        var shot = new CityRuns.Shot("", "", 160, 50, 0, Eye: eye, Target: eye + new Microsoft.Xna.Framework.Vector3(100, 0, -30), Talk: g =>
        {
            var clouds = g.Renderer.Clouds!;
            g.Sky.Begin(sky);
            clouds.Land = null;
            // the eye at the surface of a cloud, and none before it for some way
            float From(float x) => clouds.Outside(eye + new Microsoft.Xna.Framework.Vector3(x, 0, 0), sky, g.Sky.Drifted);
            for (int i = 0; i < 100000 && !(MathF.Abs(From(0)) < 3 && Enumerable.Range(1, 40).All(k => From(k * 25) > Math.Min(k * 15, 59))); i++) g.Sky.Step(.25f);
            if (MathF.Abs(From(0)) >= 3) throw new InvalidOperationException("no such place");
            if (mist) (from, full) = (clouds.Plan.MistFrom, clouds.Plan.MistFull);
            else clouds.Plan.MistFrom = clouds.Plan.MistFull = .001f;
            return true;
        });
        var game = CityGame.Take(new CityRuns([shot], "out", 14, p => pictures.Add(p)) { City = region, Picture = Path.Combine("out", "mist.png") });
        if (mist) (much, color) = (game.Renderer.Clouds!.Mist, game.Renderer.Clouds.MistColor * 255);
        else (game.Renderer.Clouds!.Plan.MistFrom, game.Renderer.Clouds.Plan.MistFull) = (from, full);
    }
    // in the middle of the picture, where nothing is written: how far each pixel has gone toward that color
    float Share(int top, int bottom) => Enumerable.Range(top, bottom - top).SelectMany(y => Enumerable.Range(450, 380).Select(x => y * 1280 + x)).Select(i =>
    {
        Microsoft.Xna.Framework.Vector3 a = new(pictures[1][i].R, pictures[1][i].G, pictures[1][i].B), b = new(pictures[0][i].R, pictures[0][i].G, pictures[0][i].B), way = color - a;
        return Microsoft.Xna.Framework.Vector3.Dot(b - a, way) / Math.Max(way.LengthSquared(), 1);
    }).Order().ElementAt((bottom - top) * 190);
    return FormattableString.Invariant($"{Share(600, 700):F3} {Share(212, 225):F3} {Share(20, 80):F3} {much:F3}");
}

// With the eye 5 m inside of a cloud, looking to four sides: how many pixels differ from a picture without that cloud, with the mist laid over it here. And how many the mist changes.
static string CloudInside()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var sky = new CloudSky(1, 40, new(11, 4.5f));
    var eye = new Microsoft.Xna.Framework.Vector3(160, 50, 60);
    float shadow = 0, much = 0;
    var color = new Microsoft.Xna.Framework.Vector3();
    int within = -1;
    CloudField.Cloud cloud = default;
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    CityRuns.Shot To(int side) => new("", "", 160, 50, 0, Eye: eye, Target: eye + new Microsoft.Xna.Framework.Vector3(MathF.Cos(side * MathF.PI / 2), MathF.Sin(side * MathF.PI / 2), .1f) * 100, Talk: g =>
    {
        var clouds = g.Renderer.Clouds!;
        g.Sky.Begin(sky);
        clouds.Land = null;
        float From() => clouds.Outside(eye, sky, g.Sky.Drifted);
        for (int i = 0; i < 100000 && From() is not (> -6 and < -4); i++) g.Sky.Step(.25f);
        if (within < 0)
        {
            // the one that the eye is in: without it the eye is outside
            shadow = clouds.Plan.Shadow;
            for (int i = 0; i < clouds.Field.Length && within < 0; i++)
            {
                (cloud, clouds.Field[i]) = (clouds.Field[i], clouds.Field[i] with { Needs = 2 });
                if (From() >= clouds.Plan.MistFrom) within = i;
                clouds.Field[i] = cloud;
            }
            if (within < 0) throw new InvalidOperationException("no such place");
        }
        clouds.Plan.Shadow = 0;
        if (pictures.Count >= 4) clouds.Field[within] = cloud with { Needs = 2 };
        return true;
    });
    foreach (bool with in new[] { true, false })
        for (int side = 0; side < 4; side++)
        {
            var clouds = CityGame.Take(new CityRuns([To(side)], "out", 14, p => pictures.Add(p)) { City = region, Picture = Path.Combine("out", "inside.png") }).Renderer.Clouds!;
            if (with) (much, color) = (clouds.Mist, clouds.MistColor * 255);
            if (within >= 0) clouds.Field[within] = cloud;
            clouds.Plan.Shadow = shadow;
        }
    int differ = 0, changed = 0;
    for (int side = 0; side < 4; side++)
        for (int y = 40; y < 700; y++)
            for (int x = 400; x < 900; x++)
            {
                Microsoft.Xna.Framework.Color a = pictures[side][y * 1280 + x], b = pictures[side + 4][y * 1280 + x];
                var wanted = Microsoft.Xna.Framework.Vector3.Lerp(new(b.R, b.G, b.B), color, much);
                if (Math.Abs(a.R - wanted.X) + Math.Abs(a.G - wanted.Y) + Math.Abs(a.B - wanted.Z) > 9) differ++;
                if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 9) changed++;
            }
    return $"{differ} {changed}";
}

// An empty city under so many clouds, by day: how many pixels of the sky are blue, to four sides and up, from the ground and from 1900 m. Then how many change when the closed layer hangs at another height.
static string ClosedSky()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    string Under(float much)
    {
        pictures.Clear();
        CityRuns.Shot To(float up, float x, float y, float z, float high = 500) => new("", "", 160, 50, 0, Eye: new(160, 50, up), Target: new Microsoft.Xna.Framework.Vector3(160 + x, 50 + y, up + z), Talk: g =>
        {
            g.Sky.Begin(new(much, 680, new(11, 4.5f)));
            g.Renderer.Clouds!.Plan.Cover.High = high;
            return true;
        });
        CityGame.Take(new CityRuns([To(3, 9, 0, 3), To(3, 0, 9, 3), To(3, -9, 0, 3), To(3, 0, -9, 3), To(3, 1, 1, 9), To(1900, 9, 0, 3), To(3, 9, 0, 3, 900)], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "closed.png") }).Renderer.Clouds!.Plan.Cover.High = 500;
        // over the horizon in the middle of the picture, where nothing is written
        var sky = Enumerable.Range(20, 340).SelectMany(y => Enumerable.Range(400, 480).Select(x => y * 1280 + x)).ToArray();
        return $"{pictures.Take(6).Sum(p => sky.Count(i => p[i].B - p[i].R > 60))} {sky.Count(i => pictures[0][i] != pictures[6][i])}";
    }
    return $"{Under(.4f)} {Under(1)}";
}

// The same clouds at 9 and at 15 o'clock, in a folder whose light has the same colors all day: how many of their pixels differ by the way to the sun, at 75 % and all of them.
static string SunSides()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var eye = new Microsoft.Xna.Framework.Vector3(160, 50, 60);
    foreach (float much in new[] { .75f, 1 })
        foreach (double hour in new[] { 9.0, 15 })
            CityGame.Take(new CityRuns([new("", "", 160, 50, 0, Eye: eye, Target: eye + new Microsoft.Xna.Framework.Vector3(1, 0, .6f), Talk: g => { g.Sky.Begin(new(much, 300, new(11, 4.5f))); return true; })],
                "out", hour, pictures.Add) { City = region, Picture = Path.Combine("out", $"side{much}{hour}.png") });
    int Differ(int k) => Enumerable.Range(60 * 1280, 600 * 1280).Count(i => Math.Abs(pictures[k][i].G - pictures[k + 1][i].G) > 2);
    return $"{Differ(0)} {Differ(2)}";
}

// Land far away with clouds low over it, and clouds high up, without rain and in the haze of a downpour without its drops: how much of the contrast of each is left, in percent.
static string RainVeil()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var eye = new Microsoft.Xna.Framework.Vector3(160, 50, 60);
    foreach (float up in new[] { .04f, .8f })
        foreach (float rain in new[] { 0f, 1 })
        {
            CityRuns.Shot shot = new("", "", 160, 50, 0, Eye: eye, Target: eye + new Microsoft.Xna.Framework.Vector3(1, 0, up) * 100, Talk: g =>
            {
                g.Sky.Begin(new(1, 300, new(11, 4.5f), rain));
                g.Renderer.Clouds!.Plan.Rain.Drops = g.Renderer.Clouds.Plan.Rain.Splashes = 0;
                g.BeginRain();
                return true;
            });
            CityGame.Take(new CityRuns([shot], "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", $"veil{up}{rain}.png") });
        }
    // from one pixel to the one beside it, so that a smooth haze counts nothing
    float Contrast(int picture, int top, int bottom) => Enumerable.Range(top, bottom - top).Sum(y => Enumerable.Range(400, 480).Sum(x => { var (a, b) = (pictures[picture][y * 1280 + x], pictures[picture][y * 1280 + x + 1]); return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B); }));
    float Left(int from, int top, int bottom) => 100 * Contrast(from + 1, top, bottom) / Contrast(from, top, bottom);
    return FormattableString.Invariant($"{Left(0, 400, 480):F0} {Left(0, 320, 360):F0} {Left(2, 480, 600):F0}");
}

static string UnderClouds()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var sky = new CloudSky(.75f, 680, new(11, 4.5f));
    var bright = new List<int>();
    // at 17:00 with clouds that rise over high land, of which nothing is drawn
    var high = new CloudLift(new(-6000, -6000, 32, 401, Enumerable.Repeat(780f, 401 * 401).ToArray()), CloudPlan.Parse(File.ReadAllText("clouds.txt")), 1500);
    foreach (double hour in new[] { 14, 17.0 })
    {
        var light = Daylight.SunPath.Light(hour);
        CityRuns.Shot At(bool shade) => new("", "", 160, 50, 180, Eye: new(400, 401, 40), Target: new(400, 400, 0), Talk: g =>
        {
            g.Sky.Begin(sky);
            g.Renderer.Clouds!.Land = hour == 17 ? high : null;
            bool There()
            {
                (g.Renderer.Clouds!.Sky, g.Renderer.Clouds.Drifted) = (sky, g.Sky.Drifted);
                return Enumerable.Range(0, 49).All(i => g.Renderer.Clouds.Shades(new(400 + (i % 7 - 3) * 12, 400 + (i / 7 - 3) * 12), 0, light) == shade);
            }
            for (int i = 0; i < 3000 && !There(); i++) g.Sky.Step(5);
            return There() ? true : throw new InvalidOperationException("no such place");
        });
        CityGame.Take(new CityRuns(new[] { At(false), At(true) }, "out", hour, p => bright.Add((int)p.Average(c => c.R + c.G + c.B))) { City = region, Picture = Path.Combine("out", "clouds.png") }).Renderer.Clouds!.Land = null;
    }
    return string.Join(' ', bright);
}

// Woods behind that mountain, at some hours: how many pixels change when the trees that stand in its shade throw no shadows, how many are in warm light, and the triangles without and with them.
// Trees up to 400 m away with the far shadow maps in turns and all at once: how many pixels differ, how many of the picture without shadows do, and the triangles of the three.
static string FarTurns()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    for (int x = -200; x < 240; x += 24)
        for (int y = -120; y < 240; y += 24) pieces.Add(new((x / 24 + y / 24) % 2 == 0 ? "woods_1" : "cedars", x, y, 0, (x * 7 + y * 3) % 360));
    CityGame? game = null;
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var triangles = new List<int>();
    // the first picture draws every map, the second one keeps one of them
    CityRuns.Shot At(float north) => new("", "", 160, 50, 180, Eye: new(260, 50 + north, 40), Target: new(60, 50 + north, 0), Talk: g => { game = g; g.At(15); return true; });
    foreach (bool all in new[] { false, true })
    {
        FarMaps.AllAtOnce = all;
        CityGame.Take(new CityRuns([At(0), At(.5f), At(1)], "out", 15, p => { pictures.Add(p); triangles.Add(game!.Renderer.Triangles); }) { City = region, Picture = Path.Combine("out", "turns.png") });
    }
    FarMaps.AllAtOnce = false;
    return string.Join('\n', Enumerable.Range(0, 3).Select(i => $"{pictures[i].Zip(pictures[i + 3]).Count(p => p.First != p.Second)} {triangles[i]} {triangles[i + 3]}"));
}

// Writes the model "rockwall": 40 m long and 5 m high, its faces turned to either side by so much.
static void RockWall(float turn)
{
    const int faces = 20;
    using (var w = new BinaryWriter(File.Create(CityFiles.Model("rockwall"))))
    {
        foreach (int n in new[] { faces * 4, faces * 6, 0 }) w.Write(n);
        foreach (float n in new[] { 0, 0, 0, faces * 2, .01f, 5 }) w.Write(n);
        for (int i = 0; i < faces; i++)
            foreach (var (x, z) in new[] { (0, 0), (2, 0), (2, 5), (0, 5) })
            {
                foreach (float n in new[] { i * 2 + x, 0f, z }) w.Write(n);
                w.Write(new Microsoft.Xna.Framework.Graphics.PackedVector.NormalizedShort4(new(Microsoft.Xna.Framework.Vector3.Normalize(new(i % 2 == 0 ? turn : -turn, -1, 0)), 0)).PackedValue);
                w.Write(0);
            }
        for (int i = 0; i < faces; i++) foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) w.Write(i * 4 + k);
        var gray = "0 #C8BEAF"u8;
        w.Write(gray.Length);
        w.Write(gray);
    }
}

// The driven car at night before a flat wall, seen from behind and above: how many pixels wide its light is on the wall, and how far its upper edge has sunk at each
// twentieth of that width.
static string BeamTop()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("rockwall", 160, 54, 0, 0));
    RockWall(0);
    string text = "";
    CityGame.Take(new CityRuns([new("", "", 180, 45, 90, Eye: new(180, 40, 4), Target: new(180, 54, 1))], "out", 21, picture =>
    {
        // the first lit pixel of each column, from above
        var tops = Enumerable.Range(0, 1280).Select(x => (X: x, Y: Enumerable.Range(0, 720).FirstOrDefault(y => picture[y * 1280 + x] is var c && c.R > 60 && c.R > c.B + 10, -1))).Where(t => t.Y >= 0 && t.X is > 200 and < 1080).ToArray();
        int least = tops.Min(t => t.Y);
        text = $"{tops.Length} {string.Join(' ', Enumerable.Range(0, 20).Select(i => tops[(int)((i + .5f) / 20 * tops.Length)].Y - least))}";
    }) { City = region, Picture = Path.Combine("out", "beam-top.png") });
    return text;
}

// The town at night from a plane north of it that looks south, 56 m up. The picture of the lamp light ends 440 m ahead of the eye, and in five views that edge goes over the lamps of the
// main road. Each view looks at the ground 50 m south of that road, so all above the middle row is farther out, where no lamp stands, and is drawn with the light of the lamps
// on the ground and without it: on how many pixels of each view that light lies out there. A lamp itself out there is a pixel.
static string LampEdge()
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);        // the signs of the freeway, empty
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var shots = Enumerable.Range(0, 10).Select(i => new CityRuns.Shot("", "", 0, 0, 0, Eye: new(65, 432 + i / 2 * 4, 56), Target: new(65, -50, 0), Talk: g => { Night.Pools = i % 2 == 0; return true; })).ToArray();
    CityGame.Take(new CityRuns(shots, "out", 21, pictures.Add) { Picture = Path.Combine("out", "lamp-edge.png") });
    static bool Warm(Microsoft.Xna.Framework.Color c) => c.R > 60 && c.R > c.B + 10;
    var counts = Enumerable.Range(0, 5).Select(v => Enumerable.Range(0, 1280 * 350).Count(k => Warm(pictures[v * 2][k]) && !Warm(pictures[v * 2 + 1][k]))).ToArray();
    return string.Join(' ', counts);
}

// The town at night from 50, 70, 150 and 600 m above its streets, looking down at them, each with the light of the lamps on the ground and without it: how many pixels
// that light lies on from each height.
static string LampHigh()
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);        // the signs of the freeway, empty
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var shots = Enumerable.Range(0, 8).Select(i => new CityRuns.Shot("", "", 0, 0, 0, Eye: new(65, 25, new[] { 50, 70, 150, 600 }[i / 2]), Target: new(65, 55, 0), Talk: g => { Night.Pools = i % 2 == 1; return true; })).ToArray();
    CityGame.Take(new CityRuns(shots, "out", 21, pictures.Add) { Picture = Path.Combine("out", "lamp-high.png") });
    static bool Warm(Microsoft.Xna.Framework.Color c) => c.R > 60 && c.R > c.B + 10;
    return string.Join(' ', Enumerable.Range(0, 4).Select(v => Enumerable.Range(0, 1280 * 720).Count(k => Warm(pictures[v * 2 + 1][k]) && !Warm(pictures[v * 2][k]))));
}

// A car at night beside a wall of rock whose faces look turned, and beside the same one with even faces: how many pixels differ, and how many the headlights light on it.
static string RockLight()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("rockwall", 160, 54, 0, 0));
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    foreach (float turn in new[] { 0, .7f })
    {
        RockWall(turn);
        // as the rock of the land: the headlights see even faces
        bool Flat(CityGame game)
        {
            var file = new MeshFile(CityFiles.Model("rockwall"), new(CityFiles.Materials));
            foreach (ref var c in file.Corners.AsSpan()) c.Shade.A = NightPaint.Flat;
            game.Scene.Areas.First(b => b.Model.Name == "rockwall").Become(new(work => work(game.GraphicsDevice), file.Corners, file.Index, []));
            return true;
        }
        CityGame.Take(new CityRuns([new("", "", 160, 49.5f, 0, Talk: Flat)], "out", 21, pictures.Add) { City = region, Picture = Path.Combine("out", $"rock{pictures.Count}.png") });
    }
    return $"{pictures[0].Zip(pictures[1]).Count(p => p.First != p.Second)} {pictures[0].Count(c => c.R > 60 && c.R > c.B + 10)}";
}

// White chips on the road at night: how many pixels of them there are where the headlights light the road, and how many of those are as blue as where no lamp shines.
// A train passes at night, seen from above the trees beside its middle car, in four pictures that are half a meter of its way apart. How many pixels of lit windows each has.
// folder: the pictures go there too.
static string TrainWindows(string? folder)
{
    City.Open();
    var region = City.Build();
    foreach (var p in City.ToExport(region)) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);
    var times = region.Hubs[0].Railways[0].Times;
    float rise = (float)region.Hubs[0].Rise;
    int from = Enumerable.Range(0, 120 * 60).First(k => times.Car(1, k / 60.0) is { } c && c.X > 110);
    var lit = new List<int>();
    for (int n = 0; n < 4; n++)
    {
        int steps = from + n * 2;                           // 14 m/s: 0.47 m in two of them
        float x = (float)times.Car(1, steps / 60.0)!.Value.X;             // the eye goes along, so that only the windows can change
        CityGame.Take(new CityRuns([new("", "", 100, 0, 0, Eye: new(x, -47, rise + 13), Target: new(x, -60, rise + 2.3f), Talk: game =>
        {
            for (int k = 0; k < steps; k++) game.Drive(default, 1 / 60f);
            return true;
        })], "out", 21, picture => lit.Add(picture.Count(c => c.R > 190 && c.G > 140 && c.R + c.G + c.B > 480))) { City = region, Picture = Path.Combine(folder ?? "out", $"train{n}.png") });
    }
    return string.Join(' ', lit);
}

// The driven car at night on a level road, seen from behind and above, with both headlamps, with the left one smashed, the right one, both, and after a repair:
// which lamps the game counts as out, and how many pixels the headlamps light on the left and on the right half of the picture. folder: for the pictures.
static string CarLamps(string? folder)
{
    City.Open();
    var region = City.Build();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var lines = new List<string>();
    string[] all = ["both", "left-out", "right-out", "none", "repaired"];
    var conditions = new List<float>();
    foreach (string what in all)
    {
        bool Break(CityGame game)
        {
            float width = game.Values.Width;
            void Smash(int side)
            {
                for (int i = 0; i < 8 && !CityCelTest.Night.Out(game.HeadlampsOut, side); i++)
                {
                    game.Struck(new(new(game.Values.Length / 2, side * (width / 2 - .3f), .6f), new(-1, 0, 0), 12, .3f, .3f));
                    for (int k = 0; k < 4; k++) game.Drive(default, 1 / 60f);
                }
            }
            if (what is "left-out" or "none" or "repaired") Smash(1);
            if (what is "right-out" or "none" or "repaired") Smash(-1);
            if (what == "repaired") game.Repair();
            for (int i = 0; i < 90; i++) game.Drive(default, 1 / 60f);
            lines.Add($"{what}: out {game.HeadlampsOut}");
            conditions.Add(game.Condition);
            return true;
        }
        CityGame.Take(new CityRuns([new("", "", 160, 49.5f, 0, Eye: new(138, 49.5f, 13), Target: new(172, 49.5f, 0), Talk: Break)], "out", 21, pictures.Add) { City = region, Picture = Path.Combine(folder ?? "out", $"lamps-{what}.png") });
    }
    // what the headlamps light: brighter than with none
    for (int n = 0; n < all.Length; n++)
    {
        int left = 0, right = 0;
        for (int i = 0; i < pictures[n].Length; i++)
        {
            var (c, dark) = (pictures[n][i], pictures[3][i]);
            if (c.R + c.G + c.B - dark.R - dark.G - dark.B < 40) continue;
            if (i % 1280 < 640) left++; else right++;
        }
        lines[n] += $", lit left {left} right {right}, condition {conditions[n]:0}";
    }
    return string.Join('\n', lines);
}

// The driven car from behind, as the camera follows it, by day and at night: how many pixels have the bright red in the middle of a lit brake lamp while it rolls, and while it brakes.
// Counted in the lower middle of the picture only, where the car and the road are: lit windows of the houses behind it have that color too, and which of them are lit differs between graphics cards.
// folder: for the pictures.
static string BrakeLamps(string? folder)
{
    City.Open();
    var region = City.Build();
    var lines = new List<string>();
    foreach (var (name, hour) in new[] { ("day", 13.0), ("night", 21.0) })
        foreach (bool brakes in new[] { false, true })
        {
            bool Roll(CityGame game)
            {
                for (int i = 0; i < 150; i++) game.Drive(new(1, 0), 1 / 60f);
                for (int i = 0; i < 20; i++) game.Drive(new(brakes ? -1 : 0, 0), 1 / 60f);
                lines.Add($"{name} {(brakes ? "braking" : "rolling")}: lit {game.BrakesLit}, speed {game.Car.Speed:0}");
                return true;
            }
            CityGame.Take(new CityRuns([new("", "", 120, 49.5f, 0, Talk: Roll)], "out", hour, p => lines[^1] += $", bright {p.Where((_, i) => i >= p.Length / 2 && i % 1280 is >= 320 and < 960).Count(c => c.R > 240 && c.G is > 140 and < 190 && c.B is > 100 and < 150)}") { City = region, Picture = Path.Combine(folder ?? "out", $"brakes-{name}-{(brakes ? "braking" : "rolling")}.png") });
        }
    return string.Join('\n', lines);
}

static string GlassLight()
{
    City.Open();
    var region = City.Build();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    foreach (bool chips in new[] { false, true })
    {
        bool Lie(CityGame game)
        {
            var at = game.Car;
            var ahead = new System.Numerics.Vector3(MathF.Cos(at.Heading), MathF.Sin(at.Heading), 0);
            if (chips) for (int i = 0; i < 12; i++) game.CarEffects.Shards.Crash(new(new System.Numerics.Vector3(at.Position, at.Height + .3f) + ahead * 6, ahead, default, 14, .6f, 0xFFFFFFFF, 0xFFC0C0C0), game.CarEffects.Settings, new(64), 0);
            for (int i = 0; i < 90; i++) game.Drive(default, 1 / 60f);
            return true;
        }
        CityGame.Take(new CityRuns([new("", "", 160, 49.5f, 0, Talk: Lie)], "out", 21, pictures.Add) { City = region, Picture = Path.Combine("out", $"glass{pictures.Count}.png") });
    }
    var on = pictures[0].Zip(pictures[1]).Where(p => p.First.R > p.First.B && Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.B - p.Second.B) > 40).Select(p => p.Second).ToArray();
    return $"{on.Length} {on.Count(c => c.B > c.R + 10)}";
}

// Ground with a bank of half a meter on it, drawn as the land is and as a house: how many pixels differ, and how many the shade of the bank covers.
static string BankShade()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    region.All.SelectMany(l => l.Sections).First().Pieces.Add(new("bank", 160, 54, 0, 0));
    var corners = new List<SolidVertex>();
    void Side(Microsoft.Xna.Framework.Vector3 n, params (float X, float Y, float Z)[] at)
    {
        foreach (int k in new[] { 0, 1, 2, 0, 2, 3 })
            corners.Add(new() { Position = new(at[k].X, at[k].Y, at[k].Z), Normal = new(new(n, 0)), Light = Microsoft.Xna.Framework.Color.White, Mid = Microsoft.Xna.Framework.Color.White, Shade = Microsoft.Xna.Framework.Color.Black });
    }
    Side(new(0, 0, 1), (-9, -9, 1), (9, -9, 1), (9, 9, 1), (-9, 9, 1));
    Side(new(0, 0, 1), (-3, -3, 1.5f), (3, -3, 1.5f), (3, 3, 1.5f), (-3, 3, 1.5f));
    foreach (var (x, y) in new[] { (1, 0), (0, 1), (-1, 0), (0, -1) })
    {
        (float, float, float) At(int side, float z) => (3 * (x - y * side), 3 * (y + x * side), z);
        Side(new(x, y, 0), At(-1, 1), At(1, 1), At(1, 1.5f), At(-1, 1.5f));
    }
    // and a pond, whose corners have its current in place of a normal
    int land0 = corners.Count;
    Side(default, (5, -9, 1.1f), (9, -9, 1.1f), (9, 9, 1.1f), (5, 9, 1.1f));
    for (int i = land0; i < corners.Count; i++) corners[i] = corners[i] with { Mid = GroundPaint.Marked("water", Microsoft.Xna.Framework.Color.White) };
    var all = corners.ToArray();
    using (var w = new BinaryWriter(File.Create(CityFiles.Model("bank"))))
    {
        foreach (int n in new[] { all.Length, all.Length, 0 }) w.Write(n);
        foreach (float n in new[] { -9f, -9, 0, 9, 9, 2 }) w.Write(n);
        foreach (var c in all) { foreach (float n in new[] { c.Position.X, c.Position.Y, c.Position.Z }) w.Write(n); w.Write(c.Normal.PackedValue); w.Write(0); }
        for (int i = 0; i < all.Length; i++) w.Write(i);
        var gray = "0 #C8BEAF"u8;
        w.Write(gray.Length);
        w.Write(gray);
    }
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    foreach (bool land in new[] { false, true })
    {
        bool Become(CityGame game)
        {
            game.Scene.Areas.First(b => b.Model.Name == "bank").Become(CelModel.Steps(work => work(game.GraphicsDevice), all, Enumerable.Range(0, all.Length).ToArray(), [], land ? [all.Length / 3] : null).Last(m => m != null)!);
            return true;
        }
        CityGame.Take(new CityRuns([new("", "", 160, 20, 0, Eye: new(160, 53, 16), Target: new(160, 54, 0), Talk: Become)], "out", 14.4, pictures.Add) { City = region, Picture = Path.Combine("out", land ? "bank-land.png" : "bank-house.png") });
    }
    return $"{pictures[0].Zip(pictures[1]).Count(p => Math.Abs(p.First.G - p.Second.G) > 60)} {pictures[0].Count(c => c.G < 60)}";
}

static string HillTrees()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pieces = region.All.SelectMany(l => l.Sections).First().Pieces;
    for (int x = -500; x < 260; x += 14)
        for (int y = -120; y < 240; y += 14) pieces.Add(new((x / 14 + y / 14) % 2 == 0 ? "woods_1" : "cedars", x, y, 0, (x * 7 + y * 3) % 360));
    var land = new float[101 * 101];
    for (int i = 0; i < land.Length; i++) land[i] = i % 101 is > 20 and < 30 ? 350 : 0;
    CityGame? game = null;
    double now = 0;
    var lines = new List<string>();
    var shot = new CityRuns.Shot("", "", 160, 50, 180, Eye: new(260, 50, 60), Target: new(-100, 60, 0), Talk: g => { game = g; g.Renderer.Hills.Hills = new(-1600, -1600, 32, 101, land); g.At(now); return true; });
    foreach (double hour in new[] { 16, 16.5, 17, 17.4 })
    {
        now = hour;
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        var triangles = new List<int>();
        foreach (bool all in new[] { false, true })
        {
            CelRenderer.AllShadows = all;
            FarMaps.AllAtOnce = true;                                    // so that the triangles are those of every map
            CityGame.Take(new CityRuns([shot], "out", hour, p => { pictures.Add(p); triangles.Add(game!.Renderer.Triangles); }) { City = region, Picture = Path.Combine("out", "hill.png") });
        }
        CelRenderer.AllShadows = FarMaps.AllAtOnce = false;
        lines.Add($"{hour} {pictures[0].Zip(pictures[1]).Count(p => p.First != p.Second)} {pictures[0].Count(c => c.G > 120 && c.G > c.B + 40)} {string.Join(' ', triangles)}");
    }
    return string.Join('\n', lines);
}

// A flat beach from 400 m above its shore in the afternoon, with the shadows that the land throws and without them: on how many pixels the two pictures differ.
static string BeachShade()
{
    City.Open();
    var region = City.Build();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    foreach (bool none in new[] { false, true })
    {
        CelRenderer.NoLandShadows = none;
        CityGame.Take(new CityRuns([new("", "", 2000, 50, 90, Eye: new(5775, -100, 400), Target: new(5775, 50, 0))], "out", 16, pictures.Add) { City = region, Picture = Path.Combine("out", none ? "beach-none.png" : "beach.png") });
    }
    CelRenderer.NoLandShadows = false;
    return $"{pictures[0].Zip(pictures[1]).Count(p => p.First != p.Second)}";
}

// Even ground east of a tableland, from above: at two hours, how many percent of it are in the light close to its foot, and farther away. Then the dark spots on its other side.
static string LandShade()
{
    City.Open();
    var region = City.Build();
    var lines = new List<string>();
    foreach (double hour in new[] { 14, 15.5 })
        CityGame.Take(new CityRuns([new("", "", 700, 0, 90, Eye: new(700, -60, 60), Target: new(700, 0, 0))], "out", hour, p =>
        {
            int Lit(int x, int y) => Enumerable.Range(0, 10000).Count(i => p[(y + i / 100) * 1280 + x + i % 100].G > 160) / 100;
            lines.Add($"{Lit(430, 140)} {Lit(1160, 80)}");
        }) { City = region, Picture = Path.Combine("out", "land.png") });
    // its side toward the sun: dark pixels along its foot
    CityGame.Take(new CityRuns([new("", "", 515, 0, 90, Eye: new(500, -20, 8), Target: new(560, 60, 15))], "out", 15.5, p =>
        lines.Add($"{Enumerable.Range(0, 540 * 45).Count(i => p[(472 + i / 540) * 1280 + 710 + i % 540].G < 160)}")) { City = region, Picture = Path.Combine("out", "land.png") });
    return string.Join(' ', lines);
}

// Grass beside a road from above, in an empty city, at two hours: how many colors cover 3% of the picture or more.
static string Ground()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var counts = new List<int>();
    foreach (double hour in new[] { 14, 17.5 })
        CityGame.Take(new CityRuns([new("", "", 160, 50, 90, Eye: new(60, -150, 45), Target: new(60, -110, 0))], "out", hour, p => counts.Add(p.GroupBy(c => c).Count(g => g.Count() > p.Length * .03))) { City = region, Picture = Path.Combine("out", "ground.png") });
    return string.Join(' ', counts);
}

// A town with and without the light atmosphere: how many pixels it changes clearly around the car, up to 20 m away, then from 2.4 km away, and how many of those not toward the color of the horizon.
// Then at night from there: how many are bright, and how many of those it changes.
static string FarAirs()
{
    City.Open();
    var region = City.Build();
    var day = Daylight.Day.Parse(File.ReadAllText("daylight.txt"));
    day.Set(14);
    var air = FarAir.Color(day.Look, 14) * 255;
    Microsoft.Xna.Framework.Color[][] Both(double hour, Microsoft.Xna.Framework.Vector3 eye, Microsoft.Xna.Framework.Vector3 target) => new[] { true, false }.Select(off =>
    {
        Microsoft.Xna.Framework.Color[] picture = [];
        CityRuns.Shot shot = new("", "", 160, 50, 90, Eye: eye, Target: target, Talk: game => { if (off) game.Haze.Set(Haze.At(0)); return true; });
        CityGame.Take(new CityRuns([shot], "out", hour, p => picture = p) { City = region, Picture = Path.Combine("out", "air.png") });
        return picture;
    }).ToArray();
    static int Apart(Microsoft.Xna.Framework.Color a, Microsoft.Xna.Framework.Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    float To(Microsoft.Xna.Framework.Color c) => Microsoft.Xna.Framework.Vector3.Distance(new(c.R, c.G, c.B), air);
    var near = Both(14, new(160, 42, 15), new(160, 50, 0));
    var far = Both(14, new(-2240, 90, 60), new(160, 90, 10));
    var changed = far[0].Zip(far[1]).Where(p => Apart(p.First, p.Second) > 6).ToArray();
    var night = Both(21, new(-2240, 90, 60), new(160, 90, 10));
    var bright = night[0].Zip(night[1]).Where(p => p.First.R > 200).ToArray();
    return $"{near[0].Zip(near[1]).Count(p => Apart(p.First, p.Second) > 12)} {changed.Length} {changed.Count(p => To(p.Second) > To(p.First))} {bright.Length} {bright.Count(p => Apart(p.First, p.Second) > 12)}";
}

// A town at night from 100 m and from 2 km away: how many pixels its lights fill in clear air, and then in the haze of a downpour. Then how many the street lamps themselves fill, from the road in clear air.
// Mark 113. Hail lies, without haze and at 14:00: how many pixels are dots, brighter than those two to the left and to the right, on the ground by the eye and on land 3 km away that the eye looks down on, each without hail and with it.
static string HailFar()
{
    City.Open();
    var region = City.Build();
    int Dots(Microsoft.Xna.Framework.Vector3 eye, Microsoft.Xna.Framework.Vector3 target, float hail)
    {
        int n = 0;
        var weather = MarkWeather.Parse(FormattableString.Invariant($"cloudy=0.4 foot=680 wind=3,1 rain={hail} kind=hail falls=0 hail={hail} most=0.45 begins=0 deep=550 damp=0,0 ground=1,0 drifted=0,0 flash=none last=never commit=none"));
        CityRuns.Shot shot = new("", "", 160, 50, 90, Eye: eye, Target: target, Talk: game => { game.Restore(weather); return true; });
        CityGame.Take(new CityRuns([shot], "out", 14, p =>
        {
            static int Light(Microsoft.Xna.Framework.Color c) => c.R + c.G + c.B;
            for (int i = 1280 * 360 + 2; i < p.Length - 2; i++) if (i % 1280 is > 1 and < 1278 && Light(p[i]) > Math.Max(Light(p[i - 2]), Light(p[i + 2])) + 45) n++;
        }) { City = region, Picture = Path.Combine("out", "hail-far.png") });
        return n;
    }
    Microsoft.Xna.Framework.Vector3 low = new(160, 42, 12), by = new(172, 42, 0), high = new(160, 50, 2500), far = new(1660, 50, 0);
    return $"{Dots(low, by, 0)} {Dots(low, by, 1)} {Dots(high, far, 0)} {Dots(high, far, 1)}";
}

static string LightsInRain()
{
    City.Open();
    var region = City.Build();
    var rain = CloudPlan.Parse(File.ReadAllText("clouds.txt")).Rain;
    int Count(Microsoft.Xna.Framework.Vector3 eye, Microsoft.Xna.Framework.Vector3 target, float wet, Func<Microsoft.Xna.Framework.Color, bool> lit, int below)
    {
        int n = 0;
        CityRuns.Shot shot = new("", "", 160, 50, 90, Eye: eye, Target: target, Talk: game => { game.Haze.Settle(wet, rain); return true; });
        CityGame.Take(new CityRuns([shot], "out", 21, p => n = p.Skip(1280 * below).Count(lit)) { City = region, Picture = Path.Combine("out", "lights.png") });
        return n;
    }
    // mark 112: the windows of the houses down the street, 100 to 200 m away. Which pixels shine in dry air, and how bright the same ones are in the downpour
    var shines = new List<int>();
    long dry = 0, far = 0;
    int Bright(float x, float wet) => Count(new(x, 50, 30), new(160, 50, 5), wet, c => c.R > 120, 340);           // below the stars
    int Near(float wet)
    {
        int at = 0;
        return Count(new(0, 50, 30), new(160, 50, 5), wet, c =>
        {
            if (at % 1280 is < 480 or > 900 || at > 1280 * 220) { }
            else if (wet == 0 && c.R > 200) { shines.Add(at); dry += c.R; }
            else if (wet > 0 && shines.BinarySearch(at) >= 0) far += c.R;
            at++;
            return c.R > 120;
        }, 340);
    }
    int lamps = Count(new(162, 60, 4), new(161, 120, 6), 0, c => c.R > 250 && c.G is > 232 and < 246 && c.B is > 200 and < 222, 60);
    return $"{Near(0)} {Near(1)} {Bright(-1900, 0)} {Bright(-1900, 1)} {lamps} {shines.Count} {far * 100 / Math.Max(dry, 1)}";
}

// The shadow of the driven car in the low sun, in an empty city: how often its border on the road goes back and forth from one row of pixels to the next.
static string Teeth()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var turns = new List<int>();
    var shots = new[] { 70, 80, 285, 330 }.Select(heading => new CityRuns.Shot("", "", 160, 50, heading));
    CityGame.Take(new CityRuns(shots, "out", 17.5, p =>
    {
        // on the road at both sides of the car, line by line: where shade begins and ends, against the same border one line before
        int n = 0;
        bool Dark(int x, int y) => p[y * 1280 + x] is var c && c.R < 125;
        void Look(int from, int to, int first, int last, Func<int, int, bool> dark)
        {
            var before = new List<(int At, int Way)>();
            for (int line = first; line < last; line++)
            {
                var now = new List<(int At, int Way)>();
                for (int k = from + 1; k < to; k++)
                {
                    if (dark(k, line) == dark(k - 1, line)) continue;
                    var (at, way) = before.Where(b => Math.Abs(b.At - k) < 6).DefaultIfEmpty((k, 0)).MinBy(b => Math.Abs(b.Item1 - k));
                    int turn = Math.Sign(k - at);
                    if (turn != 0 && way != 0 && turn != way) n++;
                    now.Add((k, turn != 0 ? turn : way));
                }
                before = now;
            }
        }
        foreach (var (left, right) in new[] { (240, 480), (800, 965) })             // the words of the keys end at 222
        {
            Look(left, right, 460, 715, Dark);
            Look(460, 715, left, right, (y, x) => Dark(x, y));
        }
        turns.Add(n);
    }) { City = region, Picture = Path.Combine("out", "teeth.png") });
    return string.Join(' ', turns);
}

// The rear window of the driven car in the sun, in an empty city, at three headings: how many of its pixels have the color of glass in shade.
static string Wiper()
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var shots = new[] { 106, 115, 121 }.Select(heading => new CityRuns.Shot("", "", 160, 50, heading));
    CityGame.Take(new CityRuns(shots, "out", 14.2322, pictures.Add) { City = region, Picture = Path.Combine("out", "wiper.png") });
    return string.Join(' ', pictures.Select(p => Enumerable.Range(440, 65).Sum(y => Enumerable.Range(560, 170).Count(x => p[y * 1280 + x] is var c && c.R is > 70 and < 130 && c.B > 140))));
}

// The driven car from low down, so that the line around it lies before the town: how many pixels of full ink, which are those of the most
// common dark color in the same pictures without any building, have another color with the buildings and their lines behind the car.
static string Contour()
{
    City.Open();
    var shots = new[] { 2 }.Select(i => new CityRuns.Shot("", "", 160, 50, 115, Eye: new(160 + 7 * MathF.Cos(i * MathF.PI / 2 + .4f), 50 + 7 * MathF.Sin(i * MathF.PI / 2 + .4f), .4f), Target: new(160, 50, 1.2f))).ToArray();
    List<Microsoft.Xna.Framework.Color[]> Seen(bool empty)
    {
        var region = City.Build();
        if (empty) foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        CityGame.Take(new CityRuns(shots, "out", 14.2322, pictures.Add) { City = region, Picture = Path.Combine("out", empty ? "contour0.png" : "contour.png") });
        return pictures;
    }
    var (alone, town) = (Seen(true), Seen(false));
    return string.Join(' ', alone.Zip(town, (a, t) =>
    {
        var ink = a.Skip(1280 * 40).Where(c => c.R < 70 && c.G < 70 && c.B < 90).GroupBy(c => c).MaxBy(g => g.Count())!.Key;
        static int Far(Microsoft.Xna.Framework.Color x, Microsoft.Xna.Framework.Color y) => Math.Max(Math.Abs(x.R - y.R), Math.Max(Math.Abs(x.G - y.G), Math.Abs(x.B - y.B)));
        return $"{Enumerable.Range(1280 * 40, a.Length - 1280 * 40).Count(i => a[i] == ink && Far(t[i], ink) > 3)}/{a.Skip(1280 * 40).Count(c => c == ink)}";
    }));
}

// The driven car on an empty road, from so close that its lines are as wide as on a 4K screen: how many pixels of its outline are a sharp tip into the road, which is ink with the road
// on 14 to 19 of the 24 pixels around it. The lines of two edges end at every corner, and their ends have to be round to lie within each other.
static string Corners(bool ring)
{
    City.Open();
    var region = City.Build();
    foreach (var section in region.All.SelectMany(l => l.Sections)) section.Pieces.Clear();
    // with the circle of a place somewhere, whose rim is see-through, the lines write depth
    var book = Stories.StoryBook.Parse(StoryPlaces.Texts(), p => StoryPlaces.Find(region.Plan, p), StoryPlaces.Played());
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    const int wide = 1280, high = 720;
    CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 160, 50, 115, Eye: new(157.5f, 47.5f, 2), Target: new(160, 50, .6f), Talk: g => { if (ring) { g.Story.Book = book; g.Story.Drive(g.Car.InWorld, 0); } return true; })], "out", 14.2322, pictures.Add) { City = region, Picture = Path.Combine("out", "corners.png") });
    var p = pictures[0];
    bool Ink(int x, int y) => p[y * wide + x] is var c && c.R < 70 && c.G < 70 && c.B < 90;
    bool Road(int x, int y) => p[y * wide + x] is var c && c.G > c.R + 40;
    var counts = new int[25];
    for (int y = 2; y < high - 2; y++)
        for (int x = 2; x < wide - 2; x++)
            if (Ink(x, y))
            {
                int road = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (Road(x + dx, y + dy)) road++;
                counts[road]++;
            }
    return counts[14..20].Sum().ToString();                // 20 and more are lines a pixel wide, not corners
}

// Puts the car on the playground. Then drives onto a ramp and onto the bridge there, and each time loads the city as H does and drives on a little.
static string PlaygroundH()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null));
    var at = Playground.InCity;
    game.JumpTo(at + new System.Numerics.Vector2(100, 20));
    var landed = game.Car;
    var lines = new List<string> { FormattableString.Invariant($"car at {landed.InWorld.X - at.X:0.#},{landed.InWorld.Y - at.Y:0.#} heading {landed.Heading:0.#}") };
    foreach (var (x, y, seconds, gas) in new[] { (-45, 27, 3.8f, 1f), (-68, -45, 4.4f, .6f) })
    {
        game.Put(at + new System.Numerics.Vector2(x, y), 0);
        for (float t = 0; t < seconds; t += 1 / 60f) game.Drive(new(gas, 0), 1 / 60f);
        var before = game.Car;
        var old = game.Region;
        game.Reload();
        bool stayed = game.Car == before && game.Region != old;
        for (int i = 0; i < 12; i++) game.Drive(new(gas, 0), 1 / 60f);
        lines.Add(FormattableString.Invariant($"{(stayed ? "stayed" : "moved")}, {(before.Height > 1 && MathF.Abs(game.Car.Height - before.Height) < 1 ? "still up there" : $"from {before.Height:0.0} to {game.Car.Height:0.0} m")}"));
    }
    return string.Join('\n', lines);
}

// The driving camera at a spot with the real sticks and keys: ahead, up, down, let go, and then with an arrow key and Home. Each line has how far it looks up, what the steering got and the draws. With a folder it saves pictures.
static string LookUp(string spot, string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([Spot.Read(spot, City.Build())], "out", 14, size: new(1280, 720)));
    game.Runs = new CityRuns(Array.Empty<string>());
    var (before, recordings, lines) = (game.Session, Directory.CreateTempSubdirectory("look-up").FullName, new List<string>());
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    using var log = game.Session = new SessionLog(recordings);
    void See(string name, System.Numerics.Vector2 right, float x, float y, float reverse, params Microsoft.Xna.Framework.Input.Keys[] keys)
    {
        game.HandPad = new(new Microsoft.Xna.Framework.Input.GamePadThumbSticks(new(x, y), new(right.X, right.Y)), new(reverse, 0), default(Microsoft.Xna.Framework.Input.GamePadButtons), default);
        down.AddRange(keys);
        try
        {
            game.RunOneFrame();
            for (var held = System.Diagnostics.Stopwatch.StartNew(); held.Elapsed.TotalSeconds < .4;) game.RunOneFrame();        // after .3 s with fast frames CameraTilt is still .06 degrees from where it goes, which reads as 0.1
            var see = new Seen(game, () => { if (folder != null) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")); });
            game.Components.Add(see);
            game.RunOneFrame();
            game.Components.Remove(see);
            lines.Add(FormattableString.Invariant($"{name}: looks up {game.LooksUp:0.#}, steer {log.Input.Steer:0.##}, draws {game.Renderer.DrawCalls}, hints {game.Hints}"));
        }
        finally { foreach (var k in keys) down.Remove(k); }
    }
    try
    {
        var (ahead, none, keyUp) = (new System.Numerics.Vector2(0, 1), default(System.Numerics.Vector2), Microsoft.Xna.Framework.Input.Keys.Up);
        See("level", ahead, .5f, 0, 0);
        See("up", ahead, .5f, 1, 0);
        See("steering", ahead, .5f, .3f, 0);
        See("left_alone", none, .5f, 1, 0);
        See("keys_up", none, 0, 0, 0, keyUp, Microsoft.Xna.Framework.Input.Keys.Home);
        if (folder == null) return string.Join('\n', lines);                 // the rest is for looking at
        See("down", ahead, .5f, -1, 0);
        See("up_left", new(-1, 0), 0, 1, 0);
        See("up_right", new(1, 0), 0, 1, 0);
        See("up_behind", new(0, -1), 0, 1, 0);
        See("up_reversing", ahead, 0, 1, 1);
        See("keys_level", none, 0, 0, 0, keyUp);
        See("keys_down", none, 0, 0, 0, Microsoft.Xna.Framework.Input.Keys.Left, Microsoft.Xna.Framework.Input.Keys.End);
        See("home_alone", none, 0, 0, 0, Microsoft.Xna.Framework.Input.Keys.Home);
    }
    finally
    {
        (game.HandPad, game.Session) = (default, before);
        log.Dispose();
        Directory.Delete(recordings, true);
    }
    return string.Join('\n', lines);
}

// Holds the sticks and a button of a gamepad for so many seconds, one frame at least, and lets go.
static void HoldPad(CityGame game, double seconds, float x = 0, float y = 0, float right = 0, Microsoft.Xna.Framework.Input.Buttons button = 0)
{
    var down = Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    game.HandPad = new(new Microsoft.Xna.Framework.Input.GamePadThumbSticks(new(x, y), new(0, right)), default, new(button), new(Is(Microsoft.Xna.Framework.Input.Buttons.DPadUp), Is(Microsoft.Xna.Framework.Input.Buttons.DPadDown), Is(Microsoft.Xna.Framework.Input.Buttons.DPadLeft), Is(Microsoft.Xna.Framework.Input.Buttons.DPadRight)));
    Microsoft.Xna.Framework.Input.ButtonState Is(Microsoft.Xna.Framework.Input.Buttons b) => button == b ? down : default;
    var held = System.Diagnostics.Stopwatch.StartNew();
    do game.RunOneFrame(); while (held.Elapsed.TotalSeconds < seconds);
    game.HandPad = default;
    game.RunOneFrame();
}

// Uses the map and the window of the pause with a gamepad: Back opens the map, the left stick moves the ring and not the car, B and Back close it, and Restart is a row of the pause.
static string MapPad()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    void Push(Microsoft.Xna.Framework.Input.Buttons b) => HoldPad(game, 0, button: b);
    void Say(string what) => lines.Add($"{what}: map {game.ShowsMap}, pause {game.Pause.Open}");
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    Push(Microsoft.Xna.Framework.Input.Buttons.Back);
    Say("Back");
    var (car, ring) = (game.Car.InWorld, game.MapHand.Ring);
    HoldPad(game, .3, x: .8f);
    lines.Add($"stick: ring {(game.MapHand.Ring.X > ring.X + 20 ? "moves" : "stands")}, car {(game.Car.InWorld == car ? "stands" : "drives")}");
    Push(Microsoft.Xna.Framework.Input.Buttons.B);
    Say("B");
    Push(Microsoft.Xna.Framework.Input.Buttons.Back);
    Push(Microsoft.Xna.Framework.Input.Buttons.Back);
    Say("Back twice");
    // Esc goes back from the map, the cars and the list of quests, and opens its window only when none of them is up
    foreach (var (key, open) in new (Microsoft.Xna.Framework.Input.Keys, Func<bool>)[] { (Microsoft.Xna.Framework.Input.Keys.M, () => game.ShowsMap), (Microsoft.Xna.Framework.Input.Keys.G, () => game.CarMenu.Open), (Microsoft.Xna.Framework.Input.Keys.J, () => game.StoryView.Lists) })
    {
        PressKey(game, key);
        bool was = open();
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"{key}, Esc: open {was}, then {open()}, pause {game.Pause.Open}");
    }
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    Say("Esc");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    Push(Microsoft.Xna.Framework.Input.Buttons.Back);
    Push(Microsoft.Xna.Framework.Input.Buttons.Start);
    Say("Back, Start");
    Push(Microsoft.Xna.Framework.Input.Buttons.B);
    Push(Microsoft.Xna.Framework.Input.Buttons.Start);
    Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
    Push(Microsoft.Xna.Framework.Input.Buttons.A);
    Say("Restart");
    lines.Add($"car {(System.Numerics.Vector2.Distance(game.Car.InWorld, car) > 3 ? "is back" : "stays")}");
    // in a circle, whose talk Enter begins
    var place = game.Story.Book.Spots[0].Place;
    game.Put(new(place.X, place.Y), 0);
    HoldPad(game, .3);
    // the story has it in the circle only once it stands there, which takes more than .3 s of slow frames
    for (var since = System.Diagnostics.Stopwatch.StartNew(); !(game.Story.Inside != null && game.Story.SlowEnough) && since.Elapsed.TotalSeconds < 10; ) game.RunOneFrame();
    Push(Microsoft.Xna.Framework.Input.Buttons.Back);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    Push(Microsoft.Xna.Framework.Input.Buttons.A);
    lines.Add($"Enter and A on the map: talks {(game.Story.Talk != null)}");
    Push(Microsoft.Xna.Framework.Input.Buttons.A | Microsoft.Xna.Framework.Input.Buttons.B);
    lines.Add($"A while B closes it: map {game.ShowsMap}, talks {(game.Story.Talk != null)}");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    lines.Add($"Enter after it: talks {(game.Story.Talk != null)}");
    return string.Join('\n', lines);
}

// Draws the interface of each screen twice in one frame, in the order of the tree and in Gum's grouped order (Panels.Start), and says how many pixels differ, and the draws and ms of each.
// The same two views drawn by MonoGame and by OwnDraws, by day and at night, in reverse so that the mirror is there. "NO OWN DRAWS" when OwnDraws has switched itself off.
static string OwnDrawn()
{
    City.Open();
    var region = City.Build();
    Microsoft.Xna.Framework.Color[][] Taken(bool own, double hour)
    {
        var pictures = new List<Microsoft.Xna.Framework.Color[]>();
        bool before = CityCelTest.OwnDraws.On;
        CityCelTest.OwnDraws.On = own;
        try { CityGame.Take(new CityRuns([new("", "", 160, 50, 0), new("", "", 160, 50, 120, 1.5f, -1)], "out", hour, pictures.Add) { City = region, Picture = Path.Combine("out", "own-draws.png") }); }
        finally { CityCelTest.OwnDraws.On = before; }
        return pictures.ToArray();
    }
    return string.Join('\n', new[] { 14.0, 21 }.Select(hour =>
    {
        var theirs = Taken(false, hour);
        long before = CityCelTest.OwnDraws.Drawn;
        var ours = Taken(true, hour);
        long drawn = CityCelTest.OwnDraws.Drawn - before;
        static int Differ(Microsoft.Xna.Framework.Color[][] one, Microsoft.Xna.Framework.Color[][] other) => one.Zip(other, (a, b) => a.Zip(b, (x, y) => x != y).Count(d => d)).Sum();
        int differ = Differ(theirs, ours);
        // not the same: is it the draws, or do two games differ by themselves? MonoGame's pictures once more, and where the pixels are
        string why = "";
        if (differ > 0)
        {
            var (first, at) = theirs.Zip(ours, (a, b) => Enumerable.Range(0, a.Length).Where(k => a[k] != b[k]).ToArray()).Select((d, n) => (d, n)).First(p => p.d.Length > 0);
            why = $" (picture {at + 1}, x {first.Min(k => k % 1280)} to {first.Max(k => k % 1280)}, y {first.Min(k => k / 1280)} to {first.Max(k => k / 1280)}; two pictures by MonoGame alone differ in {Differ(theirs, Taken(false, hour))} pixels)";
        }
        Console.Error.WriteLine($"own draws at {hour}: {drawn} draws in {ours.Length} pictures, {differ} pixels differ");
        return FormattableString.Invariant($"{hour}:00, {ours.Length} pictures: {differ} pixels differ{why}, {(drawn > 50 * ours.Length ? "drawn by OwnDraws" : $"NO OWN DRAWS ({drawn}): {CityCelTest.OwnDraws.Off ?? "it is on"}")}");
    }));
}

static string Orderers()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>()) { Super = 1 };                  // or Gum would make new letters for the size of the window here, in the middle of it
    // and it makes those for this size a quarter of a second after the change, by the clock: between the two pictures of one screen the letters of the dials got other edges, 787 pixels
    for (var waited = System.Diagnostics.Stopwatch.StartNew(); waited.Elapsed.TotalSeconds < .5; ) game.RunOneFrame();
    var lines = new List<string>();
    void See(string name)
    {
        var see = new Seen(game, () =>
        {
            var grouped = RenderingLibrary.Graphics.Renderer.SiblingOrdering;
            (Microsoft.Xna.Framework.Color[] Pixels, int Draws, double Ms) Drawn(bool tree)
            {
                RenderingLibrary.Graphics.Renderer.SiblingOrdering = tree ? RenderingLibrary.Graphics.HierarchicalOrderer.Instance : grouped;
                var took = new List<double>();
                int draws = 0;
                for (int i = 0; i < 21; i++)
                {
                    game.GraphicsDevice.Clear(Microsoft.Xna.Framework.Color.Gray);
                    long before = game.GraphicsDevice.Metrics.DrawCount, start = System.Diagnostics.Stopwatch.GetTimestamp();
                    // the dials or the keys of the free camera first, as in the game, here at the size of the window
                    Hud.Draw(name == "flying" ? CityGame.FlyLayer : Dashboard.Layer, new(1280, 720));
                    Gum.GumService.Default.Draw();
                    took.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                    draws = (int)(game.GraphicsDevice.Metrics.DrawCount - before);
                }
                took.Sort();
                return (CityCelTest.Capture.Pixels(game.GraphicsDevice), draws, took[10]);
            }
            var (a, b) = (Drawn(true), Drawn(false));
            RenderingLibrary.Graphics.Renderer.SiblingOrdering = grouped;
            int differ = a.Pixels.Zip(b.Pixels, (x, y) => x != y).Count(d => d), shown = a.Pixels.Count(c => c != Microsoft.Xna.Framework.Color.Gray);
            lines.Add(FormattableString.Invariant($"{name}: {differ} pixels differ of {(shown > 5000 ? "many" : "few")}, {(b.Draws < a.Draws ? "fewer draws" : "no fewer draws")}"));
            Console.Error.WriteLine(FormattableString.Invariant($"{name}: {shown} pixels, draws {a.Draws} -> {b.Draws}, ms {a.Ms:F2} -> {b.Ms:F2}"));
        });
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    void Key(Microsoft.Xna.Framework.Input.Keys key) { PressKey(game, key); game.RunOneFrame(); }
    lines.Add(RenderingLibrary.Graphics.Renderer.SiblingOrdering.GetType().Name);
    See("driving");
    foreach (var (key, name) in new[] { (Microsoft.Xna.Framework.Input.Keys.K, "clouds"), (Microsoft.Xna.Framework.Input.Keys.V, "haze"), (Microsoft.Xna.Framework.Input.Keys.G, "car"), (Microsoft.Xna.Framework.Input.Keys.Escape, "pause") })
    {
        Key(key);
        See(name);
        Key(key);
    }
    Key(Microsoft.Xna.Framework.Input.Keys.C);
    See("flying");
    Key(Microsoft.Xna.Framework.Input.Keys.C);
    game.ShowMap(true);
    game.RunOneFrame();
    See("map");
    return string.Join('\n', lines);
}

// The dial faces and key hints in a picture as large as that of the scene, on this ground.
static Microsoft.Xna.Framework.Color[] KeptOn(CityGame game, bool live, Microsoft.Xna.Framework.Color ground)
{
    var size = game.Renderer.Picture;
    using var into = new RenderTarget2D(game.GraphicsDevice, size.X, size.Y);
    game.GraphicsDevice.SetRenderTarget(into);
    game.GraphicsDevice.Clear(ground);
    game.Dashboard.ShowKept(true, true, live);
    game.GraphicsDevice.SetRenderTarget(null);
    var pixels = new Microsoft.Xna.Framework.Color[size.X * size.Y];
    into.GetData(pixels);
    return pixels;
}

// The picture that the dashboard keeps of its dial faces and key hints, beside the same drawn by Gum at once: how far the pixels are apart, at two sizes of the window's picture.
static string KeptPicture()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var see = new Seen(game, () =>
    {
        Microsoft.Xna.Framework.Color[] Drawn(bool live)
        {
            return KeptOn(game, live, new Microsoft.Xna.Framework.Color(70, 130, 110));
        }
        var (kept, live) = (Drawn(false), Drawn(true));
        int shown = live.Count(c => c != new Microsoft.Xna.Framework.Color(70, 130, 110)), most = kept.Zip(live, (a, b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)))).Max();
        lines.Add($"{(shown > 30000 ? "dials and hints" : $"only {shown} pixels")}, {(most <= 1 ? "at most one step apart" : $"{most} steps apart")}");
    });
    game.RunOneFrame();
    game.Components.Add(see);
    game.RunOneFrame();
    game.Components.Remove(see);
    return string.Join('\n', lines);
}

// The same after the window changed its size while playing, to that of a full screen and back: beside what Gum draws at once, and at the first size again beside the picture of the beginning.
static string KeptSizes()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var graphics = (Microsoft.Xna.Framework.GraphicsDeviceManager)game.Services.GetService(typeof(Microsoft.Xna.Framework.IGraphicsDeviceManager));
    var ground = new Microsoft.Xna.Framework.Color(70, 130, 110);
    Microsoft.Xna.Framework.Color[] first = [];
    void At(int wide, int high)
    {
        (graphics.PreferredBackBufferWidth, graphics.PreferredBackBufferHeight) = (wide, high);
        graphics.ApplyChanges();
        // Gum hears of the new size from the window, some frames after the back buffer has it
        for (var waited = System.Diagnostics.Stopwatch.StartNew(); MathF.Abs(Gum.GumService.Default.SystemManagers.Renderer.Camera.Zoom - high / 720f) > 1e-4f && waited.Elapsed.TotalSeconds < 30; ) game.RunOneFrame();
        // and makes the letters for it a quarter of a second after that, by the clock
        for (var waited = System.Diagnostics.Stopwatch.StartNew(); waited.Elapsed.TotalSeconds < .5; ) game.RunOneFrame();
        // a frame can take longer than that on a busy computer: then Gum would make the letters only when it draws the texts at once below. So it draws them once before, and the next frame keeps them
        var prime = new Seen(game, () => game.Dashboard.ShowKept(true, true, true));
        game.Components.Add(prime);
        game.RunOneFrame();
        game.Components.Remove(prime);
        for (int i = 0; i < 2; i++) game.RunOneFrame();
        var see = new Seen(game, () =>
        {
            Microsoft.Xna.Framework.Color[] Drawn(bool live)
            {
                return KeptOn(game, live, ground);
            }
            var (kept, live) = (Drawn(false), Drawn(true));
            var size = game.GraphicsDevice.PresentationParameters;
            int shown = live.Count(c => c != ground), most = kept.Zip(live, (a, b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)))).Max();
            // as large as the window makes it: the dials and hints take the same share of any size
            string much = shown * 100L / kept.Length is >= 6 and <= 12 ? "dials and hints" : $"{shown * 100L / kept.Length} % of the picture";
            lines.Add($"{size.BackBufferWidth} x {size.BackBufferHeight}: {much}, {(most <= 1 ? "at most one step apart" : $"{most} steps apart")}{(first.Length == kept.Length ? first.SequenceEqual(kept) ? ", as at the beginning" : ", not as at the beginning" : "")}");
            if (first.Length == 0) first = kept;
        });
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    try
    {
        At(1280, 720);
        At(1920, 1080);
        At(1600, 900);
        At(1024, 576);
    }
    finally { At(1280, 720); }                 // the other tests share this window
    return string.Join('\n', lines);
}

// Which parts of that picture show before a talk, in it and after it: a talk covers the dials, and the hints go with it.
static string KeptTalk()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Push(Microsoft.Xna.Framework.Input.Buttons button)
    {
        game.HandPad = new(default, default, 0, 0, [button]);
        Frames(1);
        game.HandPad = default;
        Frames(1);
    }
    void See(string name) => lines.Add($"{name}: talks {game.StoryView.Talks}, hints {game.Dashboard.KeptShown.Hints}, faces {game.Dashboard.KeptShown.Faces}");
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Side at 40")!.Value, MathF.PI / 2);
    Frames(60);
    See("before");
    Push(Microsoft.Xna.Framework.Input.Buttons.A);
    Frames(2);
    See("in the talk");
    for (int i = 0; i < 80 && game.Story.Talk != null; i++) Push(Microsoft.Xna.Framework.Input.Buttons.A);
    Frames(30);
    See("after");
    // the recording's line of that picture: the middle of each dial is covered
    var middles = game.Dashboard.Drawn!.Split(' ').First(p => p.StartsWith("middles=")).Split('=')[1].Split(',');
    lines.Add($"recorded: {middles.Count(m => m.EndsWith("ff"))} of {middles.Length} dials covered{(game.Dashboard.Drawn.Contains("broken") ? ", broken" : "")}");
    return string.Join('\n', lines);
}

// Changes how sharp the picture is in the window of Esc: with the keys, the gamepad and the mouse. Says how large the scene is drawn after each. folder: for pictures of the window.
static string Sharp(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    void Say(string what) { game.RunOneFrame(); lines.Add($"{what}: {game.Pause.Seen}, {game.Renderer.Drawn.X} x {game.Renderer.Drawn.Y}, {game.Renderer.DrawnSamples} samples"); }
    void Press(params Microsoft.Xna.Framework.Input.Keys[] all) { foreach (var key in all) { PressKey(game, key); game.RunOneFrame(); } Say(string.Join(", ", all)); }
    void Push(Microsoft.Xna.Framework.Input.Buttons button) { HoldPad(game, 0, button: button); Say(button.ToString()); }
    Press(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Keys.W, Microsoft.Xna.Framework.Input.Keys.W, Microsoft.Xna.Framework.Input.Keys.W);
    lines.Add(game.Pause.Foot);
    See("keys");
    Press(Microsoft.Xna.Framework.Input.Keys.D);
    Press(Microsoft.Xna.Framework.Input.Keys.Enter);
    Press(Microsoft.Xna.Framework.Input.Keys.Left);
    Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
    lines.Add(game.Pause.Foot);
    See("gamepad");
    Push(Microsoft.Xna.Framework.Input.Buttons.A);
    void See(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        var (x, y) = game.Pause.Middle("Sharpness: 0.75x");
        ((Mouse)(object)mouse).At = new(x, y);
        foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick" }) { ((Mouse)(object)mouse).Button = button; game.RunOneFrame(); }
        ((Mouse)(object)mouse).Button = "";
        Say("click");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    Push(Microsoft.Xna.Framework.Input.Buttons.B);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.I);                   // without the key hints: small letters are never the same at a quarter of the pixels, and this is about the scene
    var low = Picture();
    game.Runs = new CityRuns(Array.Empty<string>()) { Super = 2 };
    game.RunOneFrame();
    double apart = low.Zip(Picture(), (a, b) => Math.Abs(a.G - b.G)).Average();
    lines.Add($"beside 2x: {(apart < 4 ? "the same picture" : $"{apart:0.0} apart")}");
    CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, _ => { }) { Traffic = false, Picture = Path.Combine("out", "next.png") });
    lines.Add($"the next pictures: {game.Renderer.Drawn.X} x {game.Renderer.Drawn.Y}");
    Microsoft.Xna.Framework.Color[] Picture()
    {
        Microsoft.Xna.Framework.Color[] seen = [];
        var see = new Seen(game, () => seen = CityCelTest.Capture.Pixels(game.GraphicsDevice));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
        return seen;
    }
    return string.Join('\n', lines);
}

// Joins a game with nothing but a gamepad: the address from the field of letters, and B back at every level. folder: for a picture of the field.
static string PausePad(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (FreePort(), true);                                                               // not the port of somebody who plays on this computer, and no question about the firewall
    var lines = new List<string>();
    var typed = ((ITogether)game).Typed;
    void Push(params Microsoft.Xna.Framework.Input.Buttons[] all) { foreach (var b in all) HoldPad(game, 0, button: b); }
    void Say(string what) => lines.Add($"{what}: {game.Pause.Seen}");
    void Type(string text)
    {
        foreach (char c in text)
        {
            for (int row = 0; row < 4 && game.Pause.Letter != c; row++)
            {
                for (int i = 0; i < 13 && game.Pause.Letter != c; i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
                if (game.Pause.Letter != c) Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
            }
            Push(Microsoft.Xna.Framework.Input.Buttons.A);
        }
    }
    const Microsoft.Xna.Framework.Input.Buttons a = Microsoft.Xna.Framework.Input.Buttons.A, b = Microsoft.Xna.Framework.Input.Buttons.B, down = Microsoft.Xna.Framework.Input.Buttons.DPadDown, up = Microsoft.Xna.Framework.Input.Buttons.DPadUp;
    var car = game.Car.InWorld;
    Push(Microsoft.Xna.Framework.Input.Buttons.Start);
    Say("Start");
    ToRow(game, "Host a game", () => Push(down));
    Push(a);
    Say("Host");
    Push(b);
    Say("B");
    (typed[PauseMenu.Name], typed[PauseMenu.Address]) = ("Ann", "");
    ToRow(game, "Join a game", () => Push(down));
    Push(a, down, down, a);
    Say("Type an address");
    Push(a);
    Say("A");
    Push(up);
    Say($"up from the first letter {game.Pause.Letter}");
    HoldPad(game, .7, button: Microsoft.Xna.Framework.Input.Buttons.DPadRight);
    lines.Add($"held: {(game.Pause.Letter is '1' or '0' ? "no" : "goes on")}");
    Type("127.0.0.19");
    Push(Microsoft.Xna.Framework.Input.Buttons.X);
    if (folder != null)
    {
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, "pause-letters.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    Push(b);
    Say($"address {typed[PauseMenu.Address]}, B");
    Push(a);
    Say("Join, asks the host");
    Push(b);
    Say("B cancels");
    Push(b, b, b);
    Say("B, B, B");
    lines.Add($"behind it: map {game.ShowsMap}, destination {(game.Destination == null ? "none" : "set")}, car {(System.Numerics.Vector2.Distance(game.Car.InWorld, car) is var far && far < .5f ? "stands" : $"is {far:0.00} m off")}, hint {game.Pause.Foot}");
    return string.Join('\n', lines);
}

static int FreePort()
{
    using var wire = new Online.UdpWire(new(System.Net.IPAddress.Loopback, 0));
    return wire.Port;
}

// Down to the row of this name in the window of Esc, however many rows stand above it.
static void ToRow(CityGame game, string row, Action down)
{
    for (int i = 0; i < 12 && !game.Pause.Seen.EndsWith(row); i++) down();
}

// Chooses Host a game while something else has the port, with the keys, the mouse and a gamepad, then when it is free, and loses it again before Start. folder: for a picture of the window.
static string HostPort(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (FreePort(), true);                                                               // not the port of somebody who plays on this computer, and no question about the firewall
    var me = (ITogether)game;
    var (lines, before, recordings) = (new List<string>(), game.Session, Directory.CreateTempSubdirectory("host-port").FullName);
    me.Typed[PauseMenu.Name] = "Ann";
    var real = Gum.Forms.FormsUtilities.Cursor;
    void Key(Microsoft.Xna.Framework.Input.Keys key) => PressKey(game, key);
    void Push(params Microsoft.Xna.Framework.Input.Buttons[] all) { foreach (var b in all) HoldPad(game, 0, button: b); }
    void Say(string what)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 8 && me.Lines.Any(l => l.Contains("Looking")); Thread.Sleep(5)) { }
        var said = string.Join(' ', me.Lines);
        lines.Add($"{what}: {game.Pause.Seen}, {(said.Contains($"is already using port {game.HostPort} (started ") ? "names the program" : said == "" ? "says nothing" : me.On ? "hosts" : said)}");
    }
    void ToHost(Action down) => ToRow(game, "Host a game", down);
    Online.UdpWire Holds() => new(new(System.Net.IPAddress.Loopback, game.HostPort));
    using var log = game.Session = new SessionLog(recordings);
    try
    {
        using (Holds())
        {
            Key(Microsoft.Xna.Framework.Input.Keys.Escape);
            ToHost(() => Key(Microsoft.Xna.Framework.Input.Keys.Down));
            Key(Microsoft.Xna.Framework.Input.Keys.Enter);
            Say("keys");
            if (folder != null)
            {
                var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, "host-port.png")));
                game.Components.Add(see);
                game.RunOneFrame();
                game.Components.Remove(see);
            }
            Key(Microsoft.Xna.Framework.Input.Keys.Escape);

            var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
            var hand = (Mouse)(object)mouse;
            Key(Microsoft.Xna.Framework.Input.Keys.Escape);
            Gum.Forms.FormsUtilities.SetCursor(mouse);
            var (x, y) = game.Pause.Middle("Host a game");
            hand.At = new(x, y);
            foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; game.RunOneFrame(); }
            Say("mouse");
            Gum.Forms.FormsUtilities.SetCursor(real);
            Key(Microsoft.Xna.Framework.Input.Keys.Escape);

            Push(Microsoft.Xna.Framework.Input.Buttons.Start);
            ToHost(() => Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown));
            Push(Microsoft.Xna.Framework.Input.Buttons.A);
            Say("gamepad");
        }
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        Say("free");
        using (Holds())
        {
            Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Buttons.A);
            Say("taken before Start");
        }
        ToHost(() => Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown));
        Push(Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Buttons.A);
        Say("Start");
    }
    finally
    {
        me.Leave();
        Gum.Forms.FormsUtilities.SetCursor(real);
        if (game.Pause.Open) Key(Microsoft.Xna.Framework.Input.Keys.Escape);
        game.Session = before;
        log.Dispose();
    }
    foreach (var l in File.ReadLines(log.Path).Where(l => l.Contains("! host blocked"))) lines.Add(string.Join(' ', l.Split(' ').Where(w => w.StartsWith("when=") || w.StartsWith("error="))));
    lines.Add($"holders recorded: {File.ReadLines(log.Path).Count(l => l.Contains($"! port holder port={game.HostPort} id={Environment.ProcessId} "))}");
    Directory.Delete(recordings, true);
    return string.Join('\n', lines);
}

// Finds and joins, over the real network, the game that another program hosts at this port, for example "CityCelTest.dll --together FOLDER 0 1 ACDEFGHJ 0.0.0.0 --hidden" at 47801. No test runs it.
static string RealJoin(int port)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(900, 560)));
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (port, false);
    var (me, recordings) = ((ITogether)game, Directory.CreateTempSubdirectory("real-join").FullName);
    var log = game.Session = new SessionLog(recordings);
    bool Until(Func<bool> done) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !done() && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame(); return done(); }
    void Key(Microsoft.Xna.Framework.Input.Keys key) => PressKey(game, key);
    me.Typed[PauseMenu.Name] = "Ann";
    Key(Microsoft.Xna.Framework.Input.Keys.Escape);
    ToRow(game, "Join a game", () => Key(Microsoft.Xna.Framework.Input.Keys.Down));
    Key(Microsoft.Xna.Framework.Input.Keys.Enter);
    var said = $"found {Until(() => me.Games.Any())}, {string.Join(", ", me.Games.Select(g => $"{NearbyGames.Title(g)} {g.Not} {g.At}"))}";
    Key(Microsoft.Xna.Framework.Input.Keys.Down);
    Key(Microsoft.Xna.Framework.Input.Keys.Enter);
    said += $"\njoined {Until(() => game.Party is Online.Joining { Joined: true })}, sees the host's car {Until(() => game.Party?[0]?.Car.Any == true)}, {string.Join(' ', me.Lines)}";
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 5;) game.RunOneFrame();
    said += $"\nstill there {me.On}";
    me.Leave();
    game.Session = null;
    log.Dispose();
    return $"{said}\n{string.Join('\n', File.ReadLines(log.Path).Where(l => l.Contains("! search") || l.Contains("! join") || l.Contains("! online")))}";
}

// The name in the box of a game that has just started, in a process of its own.
static string FirstName()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    return $"name '{((ITogether)game).Typed[PauseMenu.Name]}'";
}

// Joins games with the keys or with a gamepad: names itself, looks at a list with one that can be joined and two that can't, joins from the list, and then at an address whose host wants a code. Hosts at the end.
// With "mouse" it clicks instead, on what the pages have, and only types with keys. folder: for a picture of each page, and then it also waits until nothing was found.
static string Join(string with, string? folder, string size)
{
    bool pad = with == "pad";
    City.Open();
    var wide = Array.ConvertAll(size.Split('x'), int.Parse);
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(wide[0], wide[1])) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (FreePort(), true);                                                               // not the port of somebody who plays on this computer, and no question about the firewall
    var me = (ITogether)game;
    var (lines, before, recordings) = (new List<string>(), game.Session, Directory.CreateTempSubdirectory("join").FullName);
    Array.Fill(me.Typed, "");
    void Push(params Microsoft.Xna.Framework.Input.Buttons[] all) { foreach (var b in all) HoldPad(game, 0, button: b); }
    void Do(Microsoft.Xna.Framework.Input.Keys key, Microsoft.Xna.Framework.Input.Buttons button) { if (pad) Push(button); else PressKey(game, key); }
    void Ok() => Do(Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Buttons.A);
    void Down() => Do(Microsoft.Xna.Framework.Input.Keys.Down, Microsoft.Xna.Framework.Input.Buttons.DPadDown);
    void To(string row) { ToRow(game, row, Down); Ok(); }
    void Up() => Do(Microsoft.Xna.Framework.Input.Keys.Up, Microsoft.Xna.Framework.Input.Buttons.DPadUp);
    void Back() => Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.B);
    void Say(string what) => lines.Add($"{what}: {game.Pause.Seen}{(game.Pause.Message is { } said ? $", says {said}" : "")}");
    bool Until(Func<bool> done, double seconds = 8)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !done() && since.Elapsed.TotalSeconds < seconds;) game.RunOneFrame();
        return done();
    }
    // as the window tells Gum of it
    void Letter(char c)
    {
        typeof(Microsoft.Xna.Framework.GameWindow).GetMethod("OnTextInput", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [new Microsoft.Xna.Framework.TextInputEventArgs(c)]);
        game.RunOneFrame();
    }
    // into the box that is marked, whatever is in it
    void Type(string text)
    {
        if (!pad)
        {
            for (int i = 0; i < 16; i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Back);
            foreach (char c in text) Letter(c);
            return;
        }
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        for (int i = 0; i < 16; i++) Push(Microsoft.Xna.Framework.Input.Buttons.X);
        foreach (char c in text)
        {
            for (int row = 0; row < 4 && game.Pause.Letter != c; row++)
            {
                for (int i = 0; i < 13 && game.Pause.Letter != c; i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
                if (game.Pause.Letter != c) Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
            }
            Push(Microsoft.Xna.Framework.Input.Buttons.A);
        }
        Push(Microsoft.Xna.Framework.Input.Buttons.B);
        Up();                                                                                                        // from the row below back to the box, as after typing with keys
    }
    void Picture(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    var at = new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, game.HostPort);
    var same = game.Made();
    var real = Gum.Forms.FormsUtilities.Cursor;
    using var log = game.Session = new SessionLog(recordings);
    try
    {
        if (with == "mouse") { Clicks(); return string.Join('\n', lines); }
        Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
        To("Join a game");
        Say("Join a game");
        Picture("searching");
        Down(); Ok();
        Say("no name");
        Picture("no-name");
        if (folder != null) { Until(() => !me.Looking); Picture("nothing-found"); }
        Type(pad ? "ZOEQ" : "ZOE");
        if (pad) Picture("name");
        using (var host = new Hosted(new(new ThreeGames(new Online.UdpWire(at)), same, "Victor", "ACDEFGHJ") { Home = new([], []) }))
        {
            Until(() => me.Games.Count() == 3);
            if (!pad) Letter('Q');                                        // the list has just come under the box, and this goes on behind the letters before it
            lines.Add($"name {me.Typed[PauseMenu.Name]}, games {string.Join(", ", me.Games.Select(g => NearbyGames.Title(g) + (NearbyGames.Reason(g) is { } why ? $" ({why})" : "")).Order())}");
            for (int i = 0; i < 9 && !game.Pause.Seen.Contains("Ben"); i++) Down();
            Say("full");
            Picture("list");
            Ok();
            Say("chosen");
            for (int i = 0; i < 9 && !game.Pause.Seen.Contains("Victor"); i++) Down();
            Ok();
            lines.Add($"joined without a code: {Until(() => game.Party is Online.Joining { Joined: true } && host.Names.Length == 2)}, {game.Pause.Seen}, at the host {string.Join(", ", host.Names)}");
            me.Leave();
        }
        using (var host = new Hosted(new(new Online.UdpWire(at), same, "Victor", "ACDEFGHJ")))                    // knows nobody at home
        {
            Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
            To("Join a game");
            lines.Add($"again: name {me.Typed[PauseMenu.Name]}");
            Down(); Down(); Ok();
            Say("Type an address");
            Type("192.168.1");
            Down(); Ok();
            Say("wrong address");
            Picture("wrong-address");
            Type("127.0.0.1");
            Down(); Ok();
            Until(() => game.Pause.Seen.StartsWith("Code"));
            Say("wants a code");
            Down(); Ok();
            Say("none typed");
            Picture("code");
            Type("ACDEFGHK");
            Down(); Ok();
            Until(() => !me.On);
            Say("wrong code");
            Picture("wrong-code");
            Type("ACDEFGHJ");
            Down(); Ok();
            lines.Add($"joined with the code: {Until(() => game.Party is Online.Joining { Joined: true } && host.Names.Length == 2)}, {game.Pause.Seen}, at the host {string.Join(", ", host.Names)}");
            me.Leave();
        }
        Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
        To("Join a game"); Down(); Down(); Ok(); Down(); Ok();
        Say("asks");
        Picture("asking");
        Until(() => !me.On);
        Say("nobody there");
        Picture("nobody-there");
        lines.Add($"still typed: {me.Typed[PauseMenu.Address]}");
        Back(); Back();
        Say("back twice");
        me.Typed[PauseMenu.Name] = "";
        if (folder != null) game.Local = false;
        To("Host a game"); Down(); Ok();
        Say("hosts without a name");
        Picture("host-no-name");
        Type("ZOEQ");
        Down(); Ok();
        Until(() => me.Lines.Count > 1 && !me.Lines[1].EndsWith("..."));
        Say("Start");
        lines.Add(me.Lines[0]);
        Picture("host");
        lines.Add($"recorded: {string.Join(", ", new[] { "search port=", "search found at=127.0.0.1:", "joinable=no why=Full", "joinable=no why=Version", "join asks at=127.0.0.1:", "join failed why=wants a code", "join failed why=NoAnswer", "search ends" }.Where(w => !Recorded().Contains(w)).DefaultIfEmpty("all"))}");
        lines.Add($"names in it: {new[] { "ZOEQ", "Victor", "Ben" }.Count(Recorded().Contains)}");
    }
    finally
    {
        me.Leave();
        Gum.Forms.FormsUtilities.SetCursor(real);
        if (game.Pause.Open) game.Pause.Show(false);
        game.Session = before;
        log.Dispose();
    }
    if (folder != null) File.Copy(log.Path, Path.Combine(folder, "recording.txt"), true);
    Directory.Delete(recordings, true);
    return string.Join('\n', lines);

    void Clicks()
    {
        var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
        var hand = (Mouse)(object)mouse;
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        void Click(string row, float below = 0)
        {
            var (x, y) = game.Pause.Middle(row);
            hand.At = new(x, y + below);
            foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; game.RunOneFrame(); }
        }
        // the second half of a double click: the mouse hasn't moved, and other rows stand under it now
        void Again(string after)
        {
            foreach (var button in new[] { "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; game.RunOneFrame(); }
            lines.Add($"a second click at once after {after}: {game.Pause.Seen}, hosts {game.Party is Online.Host}, the game goes on {!game.Done}");
        }
        void Write(string text) { foreach (char c in text) Letter(c); }
        string victor = $"Victor's game, 1 of {Online.Party.Players} players", ben = $"Ben's game, {Online.Party.Players} of {Online.Party.Players} players";
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        float exit = game.Pause.Middle("Exit").Y;
        using (var host = new Hosted(new(new ThreeGames(new Online.UdpWire(at)), same, "Victor", "ACDEFGHJ") { Home = new([], []) }))
        {
            Click("Join a game");
            Until(() => me.Games.Count() == 3);
            Click(victor);
            Say("a game without a name");
            Click("");
            Write("ZOE");
            Click(ben);
            Say("full");
            Click("");
            Say("the box again");
            Write("Q");
            Click("Back", Math.Clamp(exit - game.Pause.Middle("Back").Y, -24, 24));             // on the part of it where Exit comes to lie
            Say($"Back, name {me.Typed[PauseMenu.Name].Length} letters");
            Again("Back");
            Click("Join a game");
            Until(() => me.Games.Count() == 3);
            Click(victor);
            lines.Add($"joined: {Until(() => game.Party is Online.Joining { Joined: true } && host.Names.Length == 2)}, {game.Pause.Seen}");
            me.Leave();
        }
        using (var host = new Hosted(new(new Online.UdpWire(at), same, "Victor", "ACDEFGHJ")))
        {
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
            Click("Join a game");
            Click("Type an address");
            Click("Join");
            Say("no address");
            Click("Back");
            Say("Back");
            Click("Type an address");
            Click("");
            Write("127.0.0.1");
            Click("Join");
            Until(() => game.Pause.Seen.StartsWith("Code"));
            Click("");
            Write("ACDEFGHJ");
            Click("Join");
            lines.Add($"joined with the code: {Until(() => game.Party is Online.Joining { Joined: true } && host.Names.Length == 2)}, {game.Pause.Seen}");
            me.Leave();
        }
        me.Typed[PauseMenu.Name] = "";
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        Click("Host a game");
        Click("Start");
        Say("Start without a name");
        Click("");
        Write("ZOEQ");
        Click("Start");
        lines.Add($"Start: {game.Pause.Seen}, hosts {game.Party is Online.Host}");
        Again("Start");
    }

    string Recorded()
    {
        Thread.Sleep(600);                                                                                           // it is written four times a second
        using var file = new StreamReader(new FileStream(log.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return file.ReadToEnd();
    }
}

// Tests/signaling.py, wherever the tests run.
static string Standin([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Tests", "signaling.py");

// Joins by a code alone, with the keys or a gamepad: a wrong code, which no game at home and none at the signaling has; the code of a game at home, which is joined over UDP; and the code of a game that is
// only found through the signaling (Tests/signaling.py on this computer), which is joined through a WebRTC channel. Then it hosts, and reads what the host is told while the signaling is there and when it is gone.
// page: as in a browser, which has no sockets: nothing but the code, and no game at home. folder: for a picture of each page.
static string JoinCode(string with, string? folder)
{
    bool pad = with == "pad", page = with == "page";
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    (game.HostPort, game.Local) = (FreePort(), true);                                                               // not the port of somebody who plays on this computer, and no question about the firewall
    var me = (ITogether)game;
    var (lines, before, recordings) = (new List<string>(), game.Session, Directory.CreateTempSubdirectory("join-code").FullName);
    Array.Fill(me.Typed, "");
    me.Typed[PauseMenu.Name] = "ZOE";
    void Push(params Microsoft.Xna.Framework.Input.Buttons[] all) { foreach (var b in all) HoldPad(game, 0, button: b); }
    void Do(Microsoft.Xna.Framework.Input.Keys key, Microsoft.Xna.Framework.Input.Buttons button) { if (pad) Push(button); else PressKey(game, key); }
    void Ok() => Do(Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Buttons.A);
    void Down() => Do(Microsoft.Xna.Framework.Input.Keys.Down, Microsoft.Xna.Framework.Input.Buttons.DPadDown);
    void Up() => Do(Microsoft.Xna.Framework.Input.Keys.Up, Microsoft.Xna.Framework.Input.Buttons.DPadUp);
    void Back() => Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.B);
    void Say(string what) => lines.Add($"{what}: {game.Pause.Seen}{(game.Pause.Message is { } said ? $", says {said}" : "")}");
    bool Until(Func<bool> done, double seconds = 20)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !done() && since.Elapsed.TotalSeconds < seconds;) game.RunOneFrame();
        return done();
    }
    void Type(string text)
    {
        if (!pad)
        {
            for (int i = 0; i < 16; i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Back);
            foreach (char c in text)
            {
                typeof(Microsoft.Xna.Framework.GameWindow).GetMethod("OnTextInput", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [new Microsoft.Xna.Framework.TextInputEventArgs(c)]);
                game.RunOneFrame();
            }
            return;
        }
        Push(Microsoft.Xna.Framework.Input.Buttons.A);
        for (int i = 0; i < 16; i++) Push(Microsoft.Xna.Framework.Input.Buttons.X);
        foreach (char c in text)
        {
            for (int row = 0; row < 4 && game.Pause.Letter != c; row++)
            {
                for (int i = 0; i < 13 && game.Pause.Letter != c; i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight);
                if (game.Pause.Letter != c) Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown);
            }
            Push(Microsoft.Xna.Framework.Input.Buttons.A);
        }
        Push(Microsoft.Xna.Framework.Input.Buttons.B);
        Up();
    }
    void Picture(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    // to the page for the code, from the game
    void ToCode()
    {
        Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
        To("Join a game");
        To("Join with a code");
    }
    // down to the row of this name, and into it
    void To(string row) { ToRow(game, row, Down); Ok(); }
    var python = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3", $"\"{Standin()}\" 0") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
    string url = $"http://127.0.0.1:{int.Parse(python.StandardOutput.ReadLine()!)}/citycel.php";
    var (at, same, steps) = (new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, game.HostPort), game.Made(), new List<string>());
    game.SignalUrl = url;
    var board = new Board();                                                                                       // and not the clipboard of whoever works at this computer
    Gum.Clipboard.ClipboardImplementation.InjectedClipboard = board;
    using var log = game.Session = new SessionLog(recordings);
    try
    {
        if (page)
        {
            int asked = 0;
            game.Page = new(stun => new Rtc.RtcWire(Online.Wires.Address(0), null, stun == "" ? [] : [stun]), to => new Online.HttpSignal(to), () => asked++);
            string Rows()
            {
                var all = new List<string>();
                for (int i = 0; i < 20 && !all.Contains(game.Pause.Seen); i++) { all.Add(game.Pause.Seen); Down(); }
                return string.Join(", ", all.Where(r => r.Contains("game") || r.StartsWith("Join")).Order(StringComparer.Ordinal));
            }
            Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
            lines.Add($"rows: {Rows()}");
            To("Join a game");
            lines.Add($"rows: {Rows()}");
            Picture("page-join");
            To("Join with a code");
            Type("ACDEFGHK");
            Down(); Ok();
            Until(() => !me.On);
            Say("no such game");
            lines.Add($"games at home are looked for: {me.Looking}, steps: {asked > 0}");
            Type("ACDEFGHJ");
        }
        else using (var host = new Hosted(new(new Online.UdpWire(at), same, "Victor", "ACDEFGHJ") { Home = new([], []) }))           // at home for everybody
        {
            ToCode();
            Say("Join with a code");
            Picture("code");
            Down(); Ok();
            Say("none typed");
            Type("ACDEFGHK");
            Down(); Ok();
            lines.Add($"looks: {me.Lines.FirstOrDefault()}");
            Until(() => !me.On);
            Say("wrong code");
            Picture("no-such-game");
            if (pad) Type("ACDEFGHJ");
            else
            {
                // as somebody got it in a message: Ctrl+V into the box, which Gum's TextBox does itself
                for (int i = 0; i < 16; i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Back);
                board.Text = " acde-fghj";
                var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
                down.Add(Microsoft.Xna.Framework.Input.Keys.LeftControl);
                game.RunOneFrame();
                down.Add(Microsoft.Xna.Framework.Input.Keys.V);
                game.RunOneFrame();
                down.Remove(Microsoft.Xna.Framework.Input.Keys.V);
                down.Remove(Microsoft.Xna.Framework.Input.Keys.LeftControl);
                lines.Add($"pasted: {Until(() => me.Typed[PauseMenu.Code] != "", 3)}, '{me.Typed[PauseMenu.Code]}'");
            }
            Down(); Ok();
            lines.Add($"joined at home: {Until(() => game.Party is Online.Joining { Joined: true } && host.Names.Length == 2)}, {game.Pause.Seen}, at the host {string.Join(", ", host.Names)}");
            me.Leave();
        }
        var wires = new Online.Wires(new Online.UdpWire(new(System.Net.IPAddress.Loopback, 0)));                       // at a port where nobody looks for games
        var meets = new Online.HostMeeting(new Online.HttpSignal(url), "ACDEFGHJ", Online.Same.Version, wires, (to, offer, _) => new Rtc.RtcWire(to, offer), stun: []);
        using (var host = new Hosted(new(wires, same, "Victor", "ACDEFGHJ"), meets.Step))
        {
            if (!page) ToCode();
            Down(); Ok();
            Until(() =>
            {
                if (me.Lines.FirstOrDefault() is { } line && me.On && game.Party == null && !steps.Contains(line))
                {
                    steps.Add(line);
                    if (line.StartsWith("Waiting")) Picture("waiting");
                }
                return game.Party is Online.Joining { Joined: true } && host.Names.Length == 2;
            }, 30);
            lines.AddRange(steps.Select(s => $"step: {s}"));
            lines.Add($"joined over the internet: {game.Party is Online.Joining { Joined: true }}, {game.Pause.Seen}, at the host {string.Join(", ", host.Names)}");
            me.Leave();
            meets.Dispose();
        }
        if (page) return string.Join('\n', lines);
        Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
        To("Host a game");
        To("Start");
        Until(() => me.Internet.Count > 0 && !me.Internet[0].EndsWith("..."));
        Say("hosts");
        lines.AddRange(me.Internet.Select(l => $"host: {l}"));
        string Masked() => game.Pause.Seen.Replace(me.Code ?? "no code", "XXXX-XXXX");
        board.Text = "";
        Up();
        lines.Add($"before: says {game.Pause.CodeSays}");
        Ok();
        game.RunOneFrame();
        lines.Add($"the row of the code: {Masked()}, in the clipboard {board.Text == me.Code}, says {game.Pause.CodeSays}");
        Picture("host");
        if (!pad)
        {
            Back();
            Do(Microsoft.Xna.Framework.Input.Keys.Escape, Microsoft.Xna.Framework.Input.Buttons.Start);
            board.Text = "";
            var real = Gum.Forms.FormsUtilities.Cursor;
            var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
            Gum.Forms.FormsUtilities.SetCursor(mouse);
            var (x, y) = game.Pause.Middle($"Code: {me.Code}");
            ((Mouse)(object)mouse).At = new(x, y);
            foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick", "" }) { ((Mouse)(object)mouse).Button = button; game.RunOneFrame(); }
            Gum.Forms.FormsUtilities.SetCursor(real);
            lines.Add($"a click on the code: in the clipboard {board.Text == me.Code}, says {game.Pause.CodeSays}");
        }
        python.Kill();
        Until(() => me.Internet.Count > 1 && me.Internet[0].StartsWith("Games"));
        lines.AddRange(me.Internet.Select(l => $"host, signaling gone: {l.Replace(game.HostPort.ToString(), "PORT")}"));
        Picture("host-unreachable");
        Back();
    }
    finally
    {
        me.Leave();
        try { python.Kill(); } catch (InvalidOperationException) { }
        python.Dispose();
        if (game.Pause.Open) game.Pause.Show(false);
        (game.Session, game.SignalUrl, game.Page) = (before, null, null);
        Gum.Clipboard.ClipboardImplementation.InjectedClipboard = null;
        log.Dispose();
    }
    string recorded = File.ReadAllText(log.Path);
    lines.Add($"recorded: {string.Join(", ", new[] { "find begins home=yes", "find at home games=1", "find at home not this one why=Code", "join failed by=signal step=offer_not_given why=NoGame", "joined wire=udp by=home", "find at home games=0", "signal offer made try=1", "signal answer heard try=1", "signal channel open try=1", "pair=host/", "joined wire=rtc by=signal follows=left before=", "online over why=left heard=", "online over why=left channel=open heard=", "signal room open", "signal room not heard why=Unreachable" }.Where(w => !recorded.Contains(w)).DefaultIfEmpty("all"))}");
    lines.Add($"codes in it: {new[] { "ACDEFGHJ", "ACDEFGHK", "ACDE-FGHJ" }.Count(recorded.Contains)}");
    if (folder != null) File.Copy(log.Path, Path.Combine(folder, "recording.txt"), true);
    Directory.Delete(recordings, true);
    return string.Join('\n', lines);
}

// The car in a town, and M: what the signs of the map there say when the ring or the mouse is on them. folder: for a picture of the map as it opens, and one closer.
// on: the name of a sign that the mouse goes to for one more picture, which shows the name beside the ring.
static string MapTown(string town, string? folder, string? on = null)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var hub = game.Region.Plan.Hubs.First(h => h.Name == town);
    game.Put(new((float)hub.X, (float)hub.Y), 0);
    if (game.ShowsMap) PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);             // left open by a run before this one
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
    void See(string name)
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 1.5; ) game.RunOneFrame();
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"map-{town}-{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    See("opens");
    string signs = string.Join(", ", game.MapTargets.Select(t => t.Name).Order());
    if (on != null && game.MapTargets.FirstOrDefault(t => t.Name == on) is { } target)
    {
        game.Hand = new((int)target.At.X, (int)target.At.Y, 0, default, default, default, default, default);
        See("on");
        signs += $"\nthe mouse is on {game.MapHand.On?.Name}";
    }
    if (folder != null)
    {
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.OemPlus, .35);
        See("closer");
    }
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
    return $"signs: {signs}{(game.Trouble is { Length: > 0 } trouble ? $"\n{trouble}" : "")}";
}

// In the real city: pictures of the ring of the gamepad in Yunohana and on the whole land, beside the sign of the paint shop and on it.
static string MapRing(string folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var place = game.Story.Book.Spots.First(s => s.Opens == "paint_shop").Place;
    game.Put(place + new System.Numerics.Vector2(40, 0), 0);
    HoldPad(game, 0, button: Microsoft.Xna.Framework.Input.Buttons.Back);
    void See(string name)
    {
        HoldPad(game, 1);
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    void To(System.Numerics.Vector2 at)
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 10 && at - game.MapHand.Ring is var off && off.Length() > 6; )
        {
            off *= Math.Clamp(off.Length() / 60, .35f, 1) / off.Length();
            HoldPad(game, 0, off.X, -off.Y);
        }
    }
    System.Numerics.Vector2 Sign() => game.MapTargets.First(t => t.Name == "Hana's Paint Shop").At;
    foreach (var where in new[] { "town", "land" })
    {
        To(Sign() + new System.Numerics.Vector2(70, 50));
        See($"ring-{where}-beside");
        To(Sign());
        See($"ring-{where}-on");
        HoldPad(game, 4, right: -1);
    }
    // with the mouse, from Sakura: the wheel out, a drag, and a click on the Playground
    string on = $"on {game.MapHand.On?.Name}";
    HoldPad(game, 0, button: Microsoft.Xna.Framework.Input.Buttons.B);
    game.Put(Spot.Read("Sakura.Ekimae at 600 ahead", game.Region) is var sakura ? new(sakura.X, sakura.Y) : default, 0);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
    void Hand(float x, float y, bool down = false, int wheel = -240)
    {
        game.Hand = new((int)x, (int)y, wheel, down ? Microsoft.Xna.Framework.Input.ButtonState.Pressed : default, default, default, default, default);
        game.RunOneFrame();
    }
    foreach (int wheel in new[] { 0, -240 }) for (int i = 0; i < 200; i++) Hand(640, 360, wheel: wheel);
    for (int x = 640; x <= 760; x += 10) Hand(x, 360, true);
    Hand(760, 360);
    var playground = game.OnMap(Playground.InCity);
    Hand(playground.X, playground.Y, true);
    for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 3; ) Hand(playground.X, playground.Y);
    See("mouse-destination");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.OemMinus, 3);
    See("mouse-far");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
    See("mouse-street");
    game.Hand = default;
    return on;
}

// How long the frames of the open map take in a window of 1920 x 1080 of the real city, from each place: while it zooms all the way out and back in, and moves.
static string MapTimes(string[] places)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1920, 1080)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    foreach (var place in places)
    {
        var shot = Spot.Read(place, game.Region);
        game.Put(new(shot.X, shot.Y), 0);
        for (var settle = System.Diagnostics.Stopwatch.StartNew(); settle.Elapsed.TotalSeconds < 1 || !game.AllThere; ) game.RunOneFrame();
        void Run(string name, int frames, float x = 0, float right = 0, Microsoft.Xna.Framework.Input.Buttons button = 0)
        {
            var times = new List<double>();
            for (int i = 0; i < frames; i++)
            {
                game.HandPad = new(new Microsoft.Xna.Framework.Input.GamePadThumbSticks(new(x, 0), new(0, right)), default, new(i == 0 ? button : 0), default);
                var one = System.Diagnostics.Stopwatch.StartNew();
                game.RunOneFrame();
                FrameTimer.Finish();
                times.Add(one.Elapsed.TotalMilliseconds);
                while (one.Elapsed.TotalMilliseconds < 16.6) Thread.SpinWait(50);
            }
            times.Sort();
            lines.Add(FormattableString.Invariant($"{place}, {name}: median {times[frames / 2]:0.0} ms, longest {string.Join(' ', times.TakeLast(4).Select(t => t.ToString("0.0")))}"));
        }
        Run("opens", 10, button: Microsoft.Xna.Framework.Input.Buttons.Back);
        Run("zooms out", 180, right: -1);
        Run("zooms in", 180, right: 1);
        Run("moves", 180, x: 1);
        Run("closes", 2, button: Microsoft.Xna.Framework.Input.Buttons.B);
    }
    game.HandPad = default;
    return string.Join('\n', lines);
}

// Hosts a game that another player has joined, whose car is 40 m ahead and points to the left: how far the round map turns their arrow. folder: for a picture of it and one of the map on M.
static string OthersOnMaps(string? folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var start = new System.Numerics.Vector2(110, 48);
    game.Put(start, 0);
    var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
    var host = new Online.Host(new LineInMemory(net, At(1)), game.Made(), "Host");
    game.Begin(host);
    using var guest = new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "Ann", 2);
    void Frame()
    {
        guest.Drives(new Online.Pose(start.X + 40, start.Y, game.Car.Height, MathF.PI / 2, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
        guest.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
        while (guest.Next(out _)) { }
        game.RunOneFrame();
    }
    void See(string name)
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 1; ) Frame();
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
        game.Components.Add(see);
        Frame();
        game.Components.Remove(see);
    }
    try
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 10 && game.Dashboard.OthersShown == ""; ) Frame();
        string shown = $"turned on the round map: {game.Dashboard.OthersShown}";
        See("others_round_map");
        if (folder != null)
        {
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
            See("others_map");
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        }
        return shown;
    }
    finally { ((ITogether)game).Leave(); }
}

// A host and two guests whose cars stand ahead, with bars of health over all three: where Gum has them, what the window shows there, and how many draws they take. Then a guest goes to the
// other side and behind the camera, and its bar is taken away. For pictures: a folder, the size of the window, and the sharpness.
static string HealthBars(string[] order)
{
    City.Open();
    string? folder = order.ElementAtOrDefault(0);
    var size = order.Length > 1 ? order[1].Split('x').Select(int.Parse).ToArray() : [1280, 720];
    float super = order.Length > 2 ? float.Parse(order[2], System.Globalization.CultureInfo.InvariantCulture) : Sharpness.Playing;
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", 13, size: new(size[0], size[1])) { Traffic = false, Super = super });
    game.Runs = new CityRuns(Array.Empty<string>()) { Super = super };
    var start = new System.Numerics.Vector2(110, 48);
    game.Put(start, 0);
    var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
    var host = new Online.Host(new LineInMemory(net, At(1)), game.Made(), "Host");
    game.Begin(host);
    using var ann = new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "Ann", 2);
    using var ben = new Online.Joining(new LineInMemory(net, At(3)), At(1), host.Code, game.Made(), "Ben", 3);
    var places = new[] { new System.Numerics.Vector2(14, 5), new System.Numerics.Vector2(22, -6) };        // ahead of the own car, to the left and to the right
    var lines = new List<string>();
    void Frame()
    {
        foreach (var (guest, by) in new[] { ann, ben }.Zip(places))
        {
            guest.Drives(new Online.Pose(start.X + by.X, start.Y + by.Y, game.Car.Height, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
            guest.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
            while (guest.Next(out _)) { }
        }
        game.RunOneFrame();
    }
    // what the window shows in the middle of the first quarter of each bar
    void See(string name)
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 1; ) Frame();
        Microsoft.Xna.Framework.Color[] pixels = [];
        var see = new Seen(game, () =>
        {
            pixels = CityCelTest.Capture.Pixels(game.GraphicsDevice);
            if (folder != null) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png"));
        });
        game.Components.Add(see);
        Frame();
        game.Components.Remove(see);
        string shown = game.HealthShown;
        lines.Add($"{name}:");
        foreach (var bar in shown.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var n = bar.Split(' ')[1..4].Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            int x = (int)((n[0] - n[2] * 3 / 8) / super), y = (int)((n[1] + 1) / super);
            if ((uint)x >= (uint)size[0] || (uint)y >= (uint)size[1]) { lines.Add($"{bar} outside"); continue; }
            var c = pixels[y * size[0] + x];
            lines.Add($"{bar} window {c.R},{c.G},{c.B}");
        }
    }
    // the fewest of some frames: the far shadow maps take turns
    int Draws()
    {
        int fewest = int.MaxValue;
        long before = 0;
        var see = new Seen(game, () => fewest = Math.Min(fewest, (int)(game.GraphicsDevice.Metrics.DrawCount - before) + game.Renderer.Own.Draws));
        game.Components.Add(see);
        for (int i = 0; i < 12; i++) { before = game.GraphicsDevice.Metrics.DrawCount; Frame(); }
        game.Components.Remove(see);
        return fewest;
    }
    try
    {
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 10 && game.Dashboard.OthersShown.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2; ) Frame();
        int a = ann.Number, b = ben.Number;
        lines.Add($"picture {game.Renderer.Picture.X} x {game.Renderer.Picture.Y}, guests {a} {b}");
        See("no bars");
        int without = Draws();
        game.TryHealth(0, 1);
        game.TryHealth(a, .5f);
        game.TryHealth(b, .15f);
        See("three bars");
        lines.Add($"draws: {Draws() - without} more with three bars");
        if (folder != null)
        {
            // the camera swings with the arrows, and C lets it fly
            var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
            foreach (var key in new[] { Microsoft.Xna.Framework.Input.Keys.Right, Microsoft.Xna.Framework.Input.Keys.Up, Microsoft.Xna.Framework.Input.Keys.Down })
            {
                down.Add(key);
                See($"camera {key}");
                down.Remove(key);
            }
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
            down.Add(Microsoft.Xna.Framework.Input.Keys.S);
            See("camera flies back");
            down.Remove(Microsoft.Xna.Framework.Input.Keys.S);
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
            lines.RemoveAll(l => l.Contains("camera"));
            for (int i = lines.Count - 1; i >= 0 && !lines[i].StartsWith("draws"); i--) lines.RemoveAt(i);
        }
        places[0] = new(34, 5);
        See("Ann farther ahead");
        places[0] = new(-60, 0);
        See("Ann behind the camera");
        game.TryHealth(b, -1);
        game.TryHealth(0, 0);
        See("Ben without, the own car at 0");
        return string.Join('\n', lines);
    }
    finally { ((ITogether)game).Leave(); }
}

// Sets a destination with a click on the map, removes it with a click on its flag, sets it again and arrives. Then the same with the gamepad while a quest leads somewhere else.
static string MapGoal()
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var start = new System.Numerics.Vector2(110, 48);
    game.Put(start, 0);
    // a jump begins after jumped starts, so a sign before half a second of it is one that may not be there. On a busy computer a jump can take longer than that, and then it rightly says where it goes
    var jumped = System.Diagnostics.Stopwatch.StartNew();
    int soon = 0;
    void Frame() => Count(game.RunOneFrame);
    void Count(Action runs)
    {
        int before = game.WaitSigns;
        runs();
        if (jumped.Elapsed.TotalSeconds < .5) soon += game.WaitSigns - before;
    }
    void Wait(double seconds) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < seconds; ) Frame(); }
    void Found(double seconds) { Wait(seconds); for (var all = System.Diagnostics.Stopwatch.StartNew(); !game.LineFound && all.Elapsed.TotalSeconds < 20; ) Frame(); }
    void Click(System.Numerics.Vector2 place, bool twice = false)
    {
        var at = game.OnMap(place);
        jumped.Restart();
        foreach (var button in Enumerable.Repeat(new[] { Microsoft.Xna.Framework.Input.ButtonState.Pressed, default }, twice ? 2 : 1).SelectMany(b => b))
        {
            game.Hand = new(at.X, at.Y, 0, button, default, default, default, default);
            Frame();
        }
        Found(.5);
    }
    static string At(System.Numerics.Vector2? p) => p is { } d ? FormattableString.Invariant($"{d.X:0},{d.Y:0}") : "none";
    void Say(string what) => lines.Add($"{what}: destination {At(game.Destination)}, line {At(game.LineTo)}, map {game.ShowsMap}, car {(System.Numerics.Vector2.Distance(game.Car.InWorld, start) < 1 ? "stands" : "is elsewhere")}");
    // the ring is moved until it is there and not for a time: how far it comes in a second depends on the frames
    void Steer(System.Numerics.Vector2 place)
    {
        HoldPad(game, .1, x: .3f);
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 20 && game.OnMap(place) is var to && new System.Numerics.Vector2(to.X, to.Y) - game.MapHand.Ring is var off && off.Length() > 6; )
        {
            off *= Math.Clamp(off.Length() / 60, .35f, 1) / off.Length();
            HoldPad(game, 0, off.X, -off.Y);
        }
    }
    try
    {
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Click(new(190, 70));                                                         // beside the road
        Say("click");
        Click(game.Destination ?? default);
        Say("on its flag");
        Click(new(190, 70));
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Found(.5);
        void Far(string what) => lines.Add($"{what}: {game.Dashboard.FarShown} above the round map{(game.Dashboard.FarShown == "none" ? "" : ", " + game.Dashboard.FarRoom)}");
        Far("map closed");
        game.Put(new(170, 50), 0);
        Found(.5);
        Far("closer");
        game.Put(game.Destination ?? default, 0);
        Found(.1);
        Say("there");
        Far("there");
        game.Put(start, 0);
        game.Story.Start("begin");
        for (var all = System.Diagnostics.Stopwatch.StartNew(); (game.StoryView.Talks || all.Elapsed.TotalSeconds < .2) && all.Elapsed.TotalSeconds < 5; ) PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
        Found(.5);
        Say("quest");
        Far("quest");
        HoldPad(game, 0, button: Microsoft.Xna.Framework.Input.Buttons.Back);
        Steer(new(228, 48));
        HoldPad(game, .5, button: Microsoft.Xna.Framework.Input.Buttons.A);
        lines.Add($"A: {(game.Destination != null && game.LineTo == game.Destination ? "the line leads there" : "wrong")}");
        var own = game.Destination ?? default;
        HoldPad(game, 0, button: Microsoft.Xna.Framework.Input.Buttons.B);
        Found(.5);
        Far("A, map closed");
        game.Put(own, 0);
        Found(.5);
        Say("there, with the quest");
        Far("there, with the quest");
        void Fast(string what)
        {
            for (var all = System.Diagnostics.Stopwatch.StartNew(); (game.ShowsMap || game.Cover > 0) && all.Elapsed.TotalSeconds < 10; ) Frame();
            Say(what);
            lines.Add($"at the closest road: {System.Numerics.Vector2.Distance(game.Car.InWorld, new(198, 70)) < 8}");
        }
        game.Put(start, 0);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Click(new(190, 70), twice: true);
        Fast("double click");
        game.Put(start, 0);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Click(new(190, 70));
        Steer(new(190, 70));
        jumped.Restart();
        Count(() => HoldPad(game, 0, button: Microsoft.Xna.Framework.Input.Buttons.X));
        Fast("X");
        // a jump that is over at once says nothing. One that takes a second, as to a far town in a browser, says where it goes on every covered frame after half a second. A busy computer draws only 5 frames in that time
        int frames = 0, signed = 0, early = 0;
        string said = "";
        game.JumpAtLeast = 1;
        game.Put(start, 0);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        var far = game.OnMap(new(190, 70));
        foreach (var button in new[] { Microsoft.Xna.Framework.Input.ButtonState.Pressed, default, Microsoft.Xna.Framework.Input.ButtonState.Pressed, default })
        {
            game.Hand = new(far.X, far.Y, 0, button, default, default, default, default);
            game.RunOneFrame();
        }
        for (var all = System.Diagnostics.Stopwatch.StartNew(); (game.Jumps || game.Cover > 0) && all.Elapsed.TotalSeconds < 10; )
        {
            int before = game.WaitSigns;
            game.RunOneFrame();
            if (game.WaitSign is { } sign)
            {
                (said, frames) = (sign, frames + 1);
                if (game.WaitSigns == before + 1) signed++;
            }
            else if (game.WaitSigns != before) early++;
        }
        lines.Add($"in the first half second of a jump: {soon} signs");
        lines.Add($"a jump of a second: \"{said}\" on {(frames > 1 && signed == frames ? "every frame" : $"{signed} of {frames} frames")} from half a second on, {early} without it, {(game.WaitSign == null ? "gone" : "still there")} after it");
        lines.Add($"recorded: {string.Join(' ', (game.JumpTold ?? "nothing").Split(' ').Take(2))}, {(game.JumpTold?.Contains(" ground=") == true ? "with its parts" : "without parts")}");
    }
    finally { game.Hand = default; }
    return string.Join('\n', lines);
}

// Plays with the recording on: from the start, after the car was put elsewhere, after changes to the car's file and city.txt that H loads, and with another car. Says which file it is in.
static string Play()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    game.Record();
    void Drive(float seconds, float gas, float steer) { for (float t = 0; t < seconds; t += 1 / 50f) game.Drive(new(gas, steer), 1 / 50f); }
    Drive(3, 1, .2f);
    game.JumpTo(Playground.InCity);
    Drive(9, 1, 0);
    File.WriteAllText("cars/kei.txt", Regex.Replace(File.ReadAllText("cars/kei.txt"), @"^(grip\s+)\S+", "${1}5", RegexOptions.Multiline));
    File.AppendAllText("city.txt", "\n# changed\n");
    game.LoadFiles();
    Drive(3, -1, -1);
    game.ChangeTo("van");
    Drive(3, 1, .1f);
    foreach (float speed in new[] { 1.5f, 9 }) game.Struck(new(new(1.5f, .5f, .5f), new(-1, 0, 0), speed, .2f, 9));
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == 100 && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Drive(.02f, 0, 0);
    game.Session!.Dispose();
    var path = game.Session.Path;
    game.Session = null;
    return path;
}

// Loads as a played game does. What the ring shows in every frame, and then what all steps gave.
static string LoadingRing()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null));
    game.Runs = new CityRuns(Array.Empty<string>());
    game.BeginLoading();
    var shown = new List<string>();
    for (var start = System.Diagnostics.Stopwatch.StartNew(); game.RingShows is { } ring && start.Elapsed.TotalSeconds < 60; game.RunOneFrame()) shown.Add(ring.ToString("R"));
    return $"{string.Join(' ', shown)}\n{CityGame.Counted:F2} of {CityGame.All:F2}";
}

// Makes tail lamps magenta, and walls, leaves and what is white green, in materials.txt and presses H. How many pixels are so before, and after: on the driven car
// with dents and without, on a car of the traffic, in the town, and in the town from so far away that its models are the far ones.
static string Materials()
{
    City.Open();
    foreach (var p in City.ToExport(City.Build())) File.WriteAllBytes(CityFiles.Model(p), CityCli.Tests.EmptyModel.File);        // the signs of the freeway, empty
    int seen = 0;
    CityRuns Seen(CityRuns.Shot shot) => new([shot], "out", 14, p => seen = p.Count(c => shot.Name == "car" ? c.R > 100 && c.B > 100 && c.G < 60 : c.G > 200 && c.R < 60 && c.B < 60)) { Traffic = true, Picture = Path.Combine("out", "materials.png") };
    var car = new CityRuns.Shot("car", "", 40, -2, 0, Beside: new(-4, 1, 1.4f));
    var game = CityGame.Take(Seen(car));
    int Count(CityRuns.Shot shot)
    {
        game.Runs = Seen(shot);
        Hidden.Run(game, () => game.Done);
        return seen;
    }
    void Hit() => Count(car with { Talk = g => { g.Struck(new(new(1.5f, .5f, .5f), new(-1, 0, 0), 9, .2f, 9)); return true; } });
    string All()
    {
        int bent = game.Condition < 100 ? Count(car with { Stays = true }) : -1;
        game.Repair();
        int whole = Count(car);
        Traffic.TrafficCar? other = null;                                            // one that waits at the lights
        for (int i = 0; i < 3600 && other == null; i++)
        {
            game.Drive(default, 1 / 60f);
            other = game.Cars!.All.FirstOrDefault(c => c.Kind.Model == "carbody" && c.Speed < .1f);
        }
        var (sin, cos) = MathF.SinCos(other!.Heading);
        var at = new Microsoft.Xna.Framework.Vector3((float)other.X, (float)other.Y, other.Height + .6f);
        int traffic = Count(new("car", "", 0, 0, 0, Eye: at + new Microsoft.Xna.Framework.Vector3(-4 * cos, -4 * sin, 1), Target: at));
        int town = Count(new("", "", 0, 0, 0, Eye: new(65, -30, 25), Target: new(65, 60, 0)));
        int far = Count(new("", "", 0, 0, 0, Eye: new(65, -500, 120), Target: new(65, 60, 0)));
        return $"{bent} {whole} {traffic} {town} {far}";
    }
    Hit();
    var before = All();
    Hit();
    File.WriteAllText("materials.txt", Regex.Replace(File.ReadAllText("materials.txt"), @"^(taillamp|wall_\w+|leaf\w*|white)(\s+)#.*", m => m.Groups[1].Value + (m.Groups[1].Value == "taillamp" ? " #FF00FF" : " #00FF00"), RegexOptions.Multiline));
    game.Runs = new CityRuns(Array.Empty<string>());
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.H);
    return $"{before}\n{All()}\n{game.Trouble}";
}

// Holds a key of the keyboard down for a frame, or for some time. MonoGame has no way to feed one, so it goes into the list that Keyboard.GetState reads.
static void PressKey(CityGame game, Microsoft.Xna.Framework.Input.Keys key, double seconds = 0)
{
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    down.Add(key);
    game.RunOneFrame();
    for (var held = System.Diagnostics.Stopwatch.StartNew(); held.Elapsed.TotalSeconds < seconds; ) game.RunOneFrame();
    down.Remove(key);
    game.RunOneFrame();
    while (game.BillMenu.Open && game.BillMenu.Fills) game.RunOneFrame();       // what was paid for comes, and then the panel says what is
}

// A panel with sliders: its key, its first thumb dragged to the end, its dial turned, a click on the track over each mark, one on Reset, and the key again.
static void Sliders(CityGame game, List<string> lines, string of, Microsoft.Xna.Framework.Input.Keys key, SliderPanel panel, Func<object> now, System.Numerics.Vector2 reset, Action<string> picture)
{
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    void At(float x, float y, params string[] buttons)
    {
        ((Mouse)(object)mouse).At = new(x, y);
        foreach (var button in buttons) { ((Mouse)(object)mouse).Button = button; game.RunOneFrame(); }
    }
    void See(string name) { game.RunOneFrame(); lines.Add($"{of}, {name}: open {panel.Open}, {panel.Numbers} | {now()}"); picture($"{of} {name}"); }
    PressKey(game, key);
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        See("open");
        At(1108, 225, "", "PrimaryPush");
        At(1240, 260, "PrimaryDown");
        See("dragged");
        At(1240, 260, "PrimaryClick", "");
        if (panel.Direction is { } dial)
        {
            // the N of the round map, then around it and off the dial with the button down. Then without a wind, which blows that way when it comes back
            var middle = new System.Numerics.Vector2(dial.Box.AbsoluteLeft, dial.Box.AbsoluteTop) + new System.Numerics.Vector2(SliderPanel.Dial.Size / 2);
            var north = MiniMapView.North(game.Car.Heading) * 30;
            var east = new System.Numerics.Vector2(-north.Y, north.X);
            void Turned(string name) { See(name); lines.Add($"{of}, {name} says: {dial.Says}"); }
            float track = panel.Marks()[0].Top - 18;
            void To(System.Numerics.Vector2 at, params string[] buttons) => At(middle.X + at.X, middle.Y + at.Y, buttons);
            To(north, "", "PrimaryPush");
            Turned("to N");
            To(east * 4, "PrimaryDown");
            Turned("to E");
            To(east * 4, "PrimaryClick", "");
            To(north, "");
            Turned("let go");
            At(893, track, "", "PrimaryPush");                                  // the thumb, to the left end
            At(870, track, "PrimaryDown", "PrimaryClick", "");
            To(-north, "", "PrimaryPush", "PrimaryClick", "");
            Turned("to S without wind");
            At(panel.Marks()[3].Thumb, track, "", "PrimaryPush", "PrimaryClick", "");
            Turned("to S again");
        }
        foreach (var m in panel.Marks())
        {
            lines.Add(FormattableString.Invariant($"{of}, marks: {m.Name} {m.Left:0.0} {m.Right:0.0} {m.Thumb:0.0}"));
            At((m.Left + m.Right) / 2, m.Top - 18, "", "PrimaryPush", "PrimaryClick", "");
            See(m.Name);
        }
        if (panel.Direction != null)
        {
            At(1100, panel.Choice(0).Y - 22, "", "PrimaryPush", "PrimaryClick", "");
            See("rain");
            foreach (var (i, name) in new[] { (1, "hail"), (0, "rain again"), (1, "hail again") })
            {
                At(panel.Choice(i).X, panel.Choice(i).Y, "", "PrimaryPush", "PrimaryClick", "");
                See(name);
            }
        }
        At(reset.X, reset.Y, "", "PrimaryPush", "PrimaryClick", "");
        See("reset");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    PressKey(game, key);
    See("again");
}

// K, a click on Lightning, and then many as fast as they go. When it flashed after each.
static string LightningKey(string[] folder)
{
    City.Open();
    var region = City.Build();
    var game = CityGame.Take(new CityRuns([new CityRuns.Shot("", "", 0, 0, 0, Map: true)], "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    void Put() => game.Put(StoryPlaces.Find(region.Plan, folder.Length > 1 ? folder[1] : "Alpha.Side at 10")!.Value, MathF.PI / 2);
    Put();
    var key = Microsoft.Xna.Framework.Input.Keys.K;
    var lines = new List<string>();
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var seen = new HashSet<Effects.Strike>();
    void Click()
    {
        ((Mouse)(object)mouse).At = new(1023, 494);
        foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick", "" }) { ((Mouse)(object)mouse).Button = button; game.RunOneFrame(); seen.UnionWith(game.Lightning.Now); }
    }
    PressKey(game, key);
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        game.RunOneFrame();
        lines.Add($"open: {game.CloudPanel.Open} {game.Lightning.Now.Count}");
        var sky = game.Sky.Now;
        Click();
        var one = seen.Single();
        lines.Add(FormattableString.Invariant($"click: {seen.Count} {one.Bolt.Length > 0} {one.Meters:0} {game.Sky.Now == sky}"));
        if (folder.Length > 0) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], "button.png"));
        // with the recording on: the slider of the clouds, a little hail, and a mark in the light of a strike
        game.Record();
        Put();                                                     // it began at the start of the real city, where the mark hit what happens to stand there
        seen.Clear();                                              // its lightning begins again, with another clock
        game.RunOneFrame();
        game.CloudPanel.Move(0, .6f);
        game.Sky.Set(game.Sky.Now with { Rain = .5f, Hail = true });
        Click();
        game.Hand = new(600, 100, 0, default, default, default, default, default);
        typeof(CityGame).GetField("_letGoZ", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(game, true);
        game.RunOneFrame();
        game.Hand = default;
        lines.Add($"marked: {ZMark.Read().Single().Weather}");
        lines.Add($"under: {ZMark.Read().Single().Under}");
        for (double end = game.Lightning.Time + .1; game.Lightning.Time < end; ) game.RunOneFrame();
        game.Session!.Dispose();
        lines.Add("recorded: " + string.Join("; ", Session.Read(game.Session.Path).Events.Where(e => e.Kind is "sky" or "haze" or "strike").Select(e => e.Text)));
        game.Session = null;
        // and drawn again
        game.Sky.Begin(new(0, 680, new(1, 0)));
        game.Restore(ZMark.Read().Single().Weather!);
        lines.Add($"again: {game.Weather}");
        for (double end = game.Lightning.Time + 4; game.Lightning.Time < end; ) Click();
        lines.Add("hammered: " + string.Join(' ', seen.SelectMany(s => s.Flares).Select(f => f.At).Order().Select(t => FormattableString.Invariant($"{t:0.000}"))));
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    PressKey(game, key);
    return string.Join('\n', lines);
}

// C, then the keys of the free camera, and C again. Where each moves it, and turns it to.
static void Fly(CityGame game, List<string> lines, Action<string> see)
{
    void See(string name) => lines.Add($"fly, {name}: {game.ShowsFlyKeys}");
    See("before C");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
    See("after C");
    see("flying");
    foreach (var name in new[] { "W", "S", "A", "D", "E", "Q", "Left", "Right", "Up", "Down" })
    {
        var (from, way) = (game.Fly.Eye, game.Fly.Forward);
        PressKey(game, Enum.Parse<Microsoft.Xna.Framework.Input.Keys>(name), .1);
        var (moved, now) = (game.Fly.Eye - from, game.Fly.Forward);
        var left = new Microsoft.Xna.Framework.Vector3(-way.Y, way.X, 0);
        float ahead = Microsoft.Xna.Framework.Vector3.Dot(moved, way), aside = Microsoft.Xna.Framework.Vector3.Dot(moved, left), turned = Microsoft.Xna.Framework.Vector3.Dot(now, left), up = now.Z - way.Z;
        string Sign(float x, string plus, string minus) => x > 1e-4f ? plus : x < -1e-4f ? minus : "";
        for (var last = Microsoft.Xna.Framework.Vector3.Zero; last != game.Fly.Forward; game.RunOneFrame()) last = game.Fly.Forward;       // a turn stops softly
        lines.Add($"fly, {name}: " + (now != way ? Sign(turned, "looks left", "looks right") + Sign(up, "looks up", "looks down") : name is "E" or "Q" ? Sign(moved.Z, "up", "down") : Sign(ahead, "ahead", "back") + Sign(aside, "left", "right")));
    }
    foreach (var name in new[] { "J", "Escape", "G" })
    {
        var key = Enum.Parse<Microsoft.Xna.Framework.Input.Keys>(name);
        PressKey(game, key);
        see("flying " + name);
        double hour = game.Day.Hour;
        game.RunOneFrame();
        lines.Add($"fly, {name}: cars {game.CarsOpen}, list {game.StoryView.Lists}, pause {game.Pause.Open}, clock {(game.Day.Hour == hour ? "stands" : "goes on")}");
        if (game.CarsOpen || game.StoryView.Lists || game.Pause.Open) PressKey(game, key);
    }
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);                       // the screen with the cars leads back to the car
    float low = game.Fly.Speed;
    var high = game.Fly.Eye + new Microsoft.Xna.Framework.Vector3(0, 0, 500);
    game.Fly.LookAt(high, high + game.Fly.Forward);
    game.RunOneFrame();
    lines.Add($"fly, speed: {low:F0} m/s, 500 m higher {game.Fly.Speed:F0}");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
    See("C again");
}

// Esc in the middle of a drive, and while the first letters of a talk are typed.
static void Pause(CityGame game, List<string> lines)
{
    void Press(Microsoft.Xna.Framework.Input.Keys key) => game.Pause.Keys(new(key), default, default, default, 0);
    void Frames() { for (int i = 0; i < 10; i++) { Thread.Sleep(5); game.RunOneFrame(); } }
    void See(string name, Action act)
    {
        act();
        var (car, hour, said) = (game.Car.Position, game.Day.Hour, game.StoryView.Seen);
        Frames();
        string Goes(bool same) => same ? "stands" : "goes on";
        lines.Add($"pause, {name}: open {game.Pause.Open}, car {Goes(car == game.Car.Position)}, clock {Goes(hour == game.Day.Hour)}, talk {Goes(said == game.StoryView.Seen)}, keys {game.ShowsKeys}");
    }
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Main at 20")!.Value, 0);
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    game.RunOneFrame();
    See("Esc", () => Press(Microsoft.Xna.Framework.Input.Keys.Escape));
    See("Esc again", () => Press(Microsoft.Xna.Framework.Input.Keys.Escape));
    See("Esc and Enter", () => { Press(Microsoft.Xna.Framework.Input.Keys.Escape); Press(Microsoft.Xna.Framework.Input.Keys.Enter); });
    game.Story.Start("shop");
    game.RunOneFrame();
    See("in a talk", () => Press(Microsoft.Xna.Framework.Input.Keys.Escape));

    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    float wide = Gum.Wireframe.GraphicalUiElement.CanvasWidth;
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        Gum.Wireframe.GraphicalUiElement.CanvasWidth = 1880;                    // a wider window: the mouse is in its middle
        game.RunOneFrame();                                                     // which moves the menu there
        var (x, y) = game.Pause.Middle("Resume");
        ((Mouse)(object)mouse).At = new(x, y);
        See("click on Resume", () => { foreach (var button in new[] { "", "PrimaryPush", "PrimaryClick" }) { ((Mouse)(object)mouse).Button = button; game.RunOneFrame(); } ((Mouse)(object)mouse).Button = ""; });
    }
    finally { Gum.Wireframe.GraphicalUiElement.CanvasWidth = wide; Gum.Forms.FormsUtilities.SetCursor(real!); }
}

// Plays with the files of talks/ in this folder: the car stops at a spot, talks, drives through a call and arrives. Says what is on screen, and with a folder saves pictures of it.
static string Story(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var lines = new List<string>();
    var order = new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720));
    var game = CityGame.Take(order);
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    bool Key(Microsoft.Xna.Framework.Input.Keys key) => game.Screens(new(key), default, default, default);
    void Frames(int count) { for (int i = 0; i < count; i++) { game.Story.Drive(game.Car.InWorld, game.Car.Speed); game.RunOneFrame(); } }
    void See(string name)
    {
        lines.Add($"{name}: {game.StoryView.Seen}");
        lines.Add($"keys at {name}: {game.ShowsKeys}");
        Picture(name);
    }
    void Picture(string name)
    {
        if (folder.Length == 0) return;
        game.RunOneFrame();                                                     // the picture is that of the frame before
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], name + ".png"));
    }
    var region = game.Region;
    void Put(string place, float heading) { var at = StoryPlaces.Find(region.Plan, place)!.Value; game.Put(at, heading); Frames(60); }          // a circle is made over some frames

    Put("Alpha.Side at 10", MathF.PI / 2);
    var (v, k) = (Microsoft.Xna.Framework.Input.Keys.V, Microsoft.Xna.Framework.Input.Keys.K);
    Sliders(game, lines, "haze", v, game.HazePanel, () => game.Haze.Now, new(1019, 414), Picture);
    Sliders(game, lines, "clouds", k, game.CloudPanel, () => game.Sky.Now, new(913, 384 + 80 + 50), Picture);
    foreach (var key in new[] { v, k, v, v }) { PressKey(game, key); lines.Add($"panels: haze {game.HazePanel.Open}, clouds {game.CloudPanel.Open}"); }
    Fly(game, lines, See);
    See("away");
    Put("Alpha.Side at 40", MathF.PI / 2);
    See("hint");
    lines.Add($"keys taken: {Key(Microsoft.Xna.Framework.Input.Keys.Enter)}");
    Frames(1);
    See("typing");
    Key(Microsoft.Xna.Framework.Input.Keys.G);
    lines.Add($"screens: cars {game.CarsOpen}");
    lines.Add($"keys taken: {Key(Microsoft.Xna.Framework.Input.Keys.Enter)}");
    Frames(1);
    See("hurried");
    for (int page = 2; !game.StoryView.Asks && page < 9; page++) { Key(Microsoft.Xna.Framework.Input.Keys.Enter); See("turned"); Key(Microsoft.Xna.Framework.Input.Keys.Enter); Frames(1); See("page" + page); }
    Key(Microsoft.Xna.Framework.Input.Keys.S);
    Frames(1);
    See("chosen");
    Key(Microsoft.Xna.Framework.Input.Keys.Enter);
    Frames(1);
    See("quest");
    Key(Microsoft.Xna.Framework.Input.Keys.J);
    Frames(1);
    See("list");
    Key(Microsoft.Xna.Framework.Input.Keys.G);
    lines.Add($"screens: cars {game.CarsOpen}");
    Key(Microsoft.Xna.Framework.Input.Keys.J);
    game.Put(StoryPlaces.Find(region.Plan, "Alpha.Main at 20")!.Value, 0);
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    Frames(2);
    lines.Add($"keys taken: {Key(Microsoft.Xna.Framework.Input.Keys.Enter)}");
    Frames(1);
    See("radio");
    Key(Microsoft.Xna.Framework.Input.Keys.G);
    foreach (var key in new[] { Microsoft.Xna.Framework.Input.Keys.D1, Microsoft.Xna.Framework.Input.Keys.J }) Key(key);
    lines.Add($"screens: cars {game.CarsOpen}, list {game.StoryView.Lists}, answered {!game.StoryView.Asks}");
    Key(Microsoft.Xna.Framework.Input.Keys.G);
    Key(Microsoft.Xna.Framework.Input.Keys.D1);
    Frames(1);
    See("after");
    game.ShowMap(true);
    Frames(1);
    See("map");
    game.ShowMap(false);
    game.ShowCars(true);
    Frames(1);
    See("cars");
    game.ShowCars(false);
    Put("Beta.Gate at 60", 0);
    See("done");
    Pause(game, lines);
    long before = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < 200; i++) game.StoryView.Show(.001f);
    lines.Add($"bytes of 200 frames: {GC.GetAllocatedBytesForCurrentThread() - before}");
    return string.Join('\n', lines);
}

// The screen with the cars of this folder, with the real keys: G, then the arrow keys and letters in this order, then the scroll bar with the mouse, and Enter.
// Each line has the chosen car, the ends of its card and of what is in view, the width of the first card, and whether there is a scroll bar. With a folder it saves pictures.
static string CarMenus(string keys, string[] folder)
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var (lines, menu, count) = (new List<string>(), game.CarMenu, CityFiles.Cars().Length + 1);           // with the plane
    void See(string name)
    {
        var (card, view, first) = (menu.Place(menu.Chosen), menu.View, menu.Place(0));
        lines.Add(FormattableString.Invariant($"{name}: {menu.Chosen} {card.Left:0} {card.Top:0} {card.Right:0} {card.Bottom:0} {view.Left:0} {view.Top:0} {view.Right:0} {view.Bottom:0} {first.Right - first.Left:0} {menu.Thumb != null}"));
        if (folder.Length == 0) return;
        game.RunOneFrame();
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{count}_{lines.Count:00}_{name}_{menu.Chosen}.png"));
    }
    var took = System.Diagnostics.Stopwatch.StartNew();
    game.ShowCars(true);
    lines.Add($"ms: {took.Elapsed.TotalMilliseconds:0.0}");
    game.ShowCars(false);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
    See("open");
    foreach (var name in keys.Split(' ')) { PressKey(game, Enum.Parse<Microsoft.Xna.Framework.Input.Keys>(name)); See(name); }
    if (menu.Thumb is { } thumb)
    {
        var real = Gum.Forms.FormsUtilities.Cursor;
        var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
        try
        {
            Gum.Forms.FormsUtilities.SetCursor(mouse);
            foreach (var (y, button) in new[] { (thumb.Y, ""), (thumb.Y, "PrimaryPush"), (710, "PrimaryDown"), (710, "PrimaryClick"), (710, "") })
            {
                (((Mouse)(object)mouse).At, ((Mouse)(object)mouse).Button) = (new(thumb.X, y), button);
                game.RunOneFrame();
            }
        }
        finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
        See("dragged");
    }
    MouseOnCars(game, lines, count);
    int chosen = menu.Chosen;
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    lines.Add($"Enter: {game.CarsOpen} {game.Driven == chosen}");
    // how much of each picture is a car, in %, and how much of its edge, where nothing of the car may be
    foreach (var texture in CityFiles.Cars().Select(c => game.CarPictures[CarPhysics.CarValues.Parse(File.ReadAllText(c))]!).Append(game.CarPictures.Plane!))
    {
        var pixels = new Microsoft.Xna.Framework.Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        int edge = pixels.Where((p, i) => p != pixels[0] && (i < texture.Width || i >= pixels.Length - texture.Width || i % texture.Width == 0 || i % texture.Width == texture.Width - 1)).Count();
        lines.Add($"picture: {pixels.Count(p => p != pixels[0]) * 100 / pixels.Length} {edge}");
    }
    // at night, with the screen open, H after a change to materials.txt: the pictures are drawn again, in the same light
    var shown = game.CarPictures[game.Values]!;
    Microsoft.Xna.Framework.Color[] Pixels() { var p = new Microsoft.Xna.Framework.Color[shown.Width * shown.Height]; game.CarPictures[game.Values]!.GetData(p); return p; }
    var before = Pixels();
    game.At(22);
    File.AppendAllText("materials.txt", "\n# changed\n");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.H);
    lines.Add($"H at night: {game.CarsOpen} {game.CarPictures[game.Values] != shown} {before.Zip(Pixels()).Count(p => p.First != p.Second)} {game.Trouble}");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
    return string.Join('\n', lines);
}

// The shop for mods with the real keys, the gamepad and the mouse, a car for each, and the same hits without its ram bar and with it. A line for every step.
static string ModShop(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var (lines, menu) = (new List<string>(), game.ModMenu);
    var (enter, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.Escape);
    int Drawn() => (menu.Open ? game.OnShow : game.Scene.Cars[game.Driven].Body.Model).Triangles;
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    bool Until(Func<bool> so, double most = 30) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !so() && since.Elapsed.TotalSeconds < most; Thread.Sleep(1)) Frames(1); return so(); }
    void See(string name)
    {
        lines.Add(FormattableString.Invariant($"{name}: {(menu.Open ? menu.Seen : "outside; " + game.StoryView.Seen)}; money {game.Purse.Money}, bar {game.HasBar}, triangles {Drawn()}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Press(Microsoft.Xna.Framework.Input.Keys key, string name) { PressKey(game, key); Frames(3); See(name); }
    void Push(Microsoft.Xna.Framework.Input.Buttons button, string name)
    {
        game.HandPad = new(default, default, 0, 0, button);
        Frames(5);
        game.HandPad = default;
        Frames(3);
        See(name);
    }
    void Drive(string car)
    {
        game.ChangeTo(car);
        game.Put(game.Story.Book.Spots.Single(p => p.Opens == "mod_shop").Place, 0, "place");
        Frames(90);
        See(car);
    }
    void Pass(string name)                                                      // through the circle without standing
    {
        game.Story.Drive(game.Story.Book.Spots.Single(p => p.Opens == "mod_shop").Place, 10);
        game.StoryView.Show(0);
        See(name);
    }
    // the same blow of 20 m/s into the nose: from the side of another car, from its nose, and from a wall
    string Hits()
    {
        var all = new List<string>();
        foreach (var met in new System.Numerics.Vector2?[] { new(0, 1), new(-1, 0), null })
        {
            game.Repair();
            Frames(3);
            game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9, Met: met));
            Until(() => game.Condition < 100, met is { Y: 1 } ? 3 : 30);
            all.Add($"{100 - game.Condition:0}");
        }
        game.Repair();
        Frames(3);
        return string.Join(' ', all);
    }

    Drive("kei"); Pass("passing");
    
    lines.Add($"hits without: {Hits()}");
    Press(enter, "open");
    Press(escape, "left");
    PressKey(game, enter);
    Press(enter, "bought");
    // the cost on the shop's plate: it stands under the total, which still holds it, and is counted out of it
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 10 && !menu.Seen.Contains('−'); ) game.RunOneFrame();
    See("bought_line");
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 10 && game.Dashboard.Count.Left != 0; ) game.RunOneFrame();
    See("bought_counted");
    Press(enter, "bought_again");
    PressKey(game, escape);
    Until(() => game.HasBar, 1);
    Frames(30);
    See("street");
    lines.Add($"hits with: {Hits()}");
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 14, 9, 9));
    Until(() => game.Condition < 100);
    Press(enter, "dented");
    PressKey(game, escape);
    game.Repair();

    Drive("sports");
    Push(Microsoft.Xna.Framework.Input.Buttons.A, "pad_in");
    Push(Microsoft.Xna.Framework.Input.Buttons.A, "pad_bought");
    Push(Microsoft.Xna.Framework.Input.Buttons.B, "pad_left");

    Drive("van");
    PressKey(game, enter);
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var hand = (Mouse)(object)mouse;
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        var card = menu.Middle(0);
        hand.At = new(card.X, card.Y);
        Frames(2);
        foreach (var button in new[] { "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; Frames(1); }
        Frames(1);
        See("mouse_click");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    PressKey(game, escape);
    game.ChangeTo("kei");
    Until(() => game.HasBar, 1);
    Frames(30);
    See("back_in_it");
    // a quest puts the player into a car without one, in the middle of a jump
    game.Seat("super", game.Story.Book.Spots.Single(p => p.Opens == "mod_shop").Place);
    Until(() => game.Values.Name.StartsWith("super", StringComparison.OrdinalIgnoreCase), 10);
    Frames(90);
    See("seated");
    return string.Join('\n', lines);
}

// Z in the repair shop, in the window of Esc and while a note is typed: what marks.txt has of each mark, and how much of its picture is the window as it was the frame before.
// With a folder it keeps a copy of the pictures of the marks.
static string MarkPanel(string? folder)
{
    const Microsoft.Xna.Framework.Input.Keys z = Microsoft.Xna.Framework.Input.Keys.Z, n = Microsoft.Xna.Framework.Input.Keys.N, enter = Microsoft.Xna.Framework.Input.Keys.Enter, escape = Microsoft.Xna.Framework.Input.Keys.Escape;
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    CityRuns Map() => new(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720));
    CityGame.Take(Map()).StoryMode();
    var game = CityGame.Take(Map());
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var down = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
    var letGo = typeof(CityGame).GetField("_letGoZ", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var hand = (Mouse)(object)mouse;
    Gum.Forms.FormsUtilities.SetCursor(mouse);
    Microsoft.Xna.Framework.Color[] See()
    {
        Microsoft.Xna.Framework.Color[] seen = [];
        var see = new Seen(game, () => seen = CityCelTest.Capture.Pixels(game.GraphicsDevice));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
        return seen;
    }
    // the key goes down and up, and the window tells of it as it does for the real one
    void Z(char? letter = null)
    {
        down.Add(z);
        if (letter is { } c) typeof(Microsoft.Xna.Framework.GameWindow).GetMethod("OnTextInput", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [new Microsoft.Xna.Framework.TextInputEventArgs(c)]);
        game.RunOneFrame();
        down.Remove(z);
        letGo.SetValue(game, true);
        game.RunOneFrame();
    }
    int Alike(Microsoft.Xna.Framework.Color[] a, Microsoft.Xna.Framework.Color[] b) => a.Length != b.Length ? 0 : (int)(100L * Enumerable.Range(0, a.Length).Count(i => a[i] == b[i]) / a.Length);
    void Mark(string name, float x, float y, Microsoft.Xna.Framework.Color[] street)
    {
        hand.At = new(x, y);
        game.Hand = new((int)x, (int)y, 0, default, default, default, default, default);
        var before = See();
        int had = ZMark.Read().Length;
        Z('z');
        var marks = ZMark.Read();
        if (marks.Length == had) { lines.Add($"{name}: no mark"); return; }
        var mark = marks[^1];
        string file = ZMark.Picture(mark.Number);
        Microsoft.Xna.Framework.Color[] picture = [];
        if (File.Exists(file))
        {
            using var texture = Texture2D.FromFile(game.GraphicsDevice, file);
            picture = new Microsoft.Xna.Framework.Color[texture.Width * texture.Height];
            texture.GetData(picture);
            if (folder is { Length: > 0 }) File.Copy(file, Path.Combine(folder, $"{name}.png"), true);
        }
        lines.Add($"{name}: mark {mark.Number}, panel {mark.Panel ?? "none"}, over {mark.Over ?? "nothing"}, under {mark.Under.Split(" at ")[0]}, picture {(picture.Length == 0 ? "none" : $"as the window before in {Alike(picture, before)} %, as the street in {Alike(picture, street)} %")}");
        for (int i = 0; i < MarkFilm.Frames + 2; i++) game.RunOneFrame();
    }
    try
    {
        game.Repair();
        game.Struck(new(new(2, .3f, .6f), new(-1, 0, 0), 12, 9, 9));
        for (int i = 0; i < 30; i++) game.RunOneFrame();
        game.Put(game.Story.Book.Spots.Single(p => p.Opens == "repair_shop").Place, 0, "place");
        for (int i = 0; i < 90; i++) game.RunOneFrame();
        game.Hand = new(640, 360, 0, default, default, default, default, default);
        var street = See();
        PressKey(game, enter);
        for (int i = 0; i < 5; i++) game.RunOneFrame();
        lines.Add($"shop: {(game.BillMenu.Open ? "open" : "closed")}");
        Mark("repair", 1000, 300, street);
        lines.Add($"after it: the shop is {(game.BillMenu.Open ? "open" : "closed")}");
        // the note on it, in the shop: z is a letter of it, and Esc leaves the box and not the shop
        PressKey(game, n);
        for (int i = 0; i < 5; i++) game.RunOneFrame();
        int had = ZMark.Read().Length;
        Z('z');
        lines.Add($"z in the box of the note: typed '{((ITogether)game).Typed[PauseMenu.Note]}', {ZMark.Read().Length - had} marks, {game.Pause.Foot}");
        PressKey(game, escape);
        lines.Add($"Esc in the box: it is {(game.Pause.Open ? "open" : "closed")}, the shop is {(game.BillMenu.Open ? "open" : "closed")}");
        PressKey(game, escape);
        lines.Add($"Esc in the shop: it is {(game.BillMenu.Open ? "open" : "closed")}");
        for (int i = 0; i < 300; i++) game.RunOneFrame();                       // the words of the last mark are gone
        street = See();
        PressKey(game, escape);
        var (x, y) = game.Pause.Middle("Resume");
        Mark("pause", x, y, street);
        PressKey(game, escape);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < 1; ) game.RunOneFrame();
        Mark("map", 300, 300, street);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        // the name: z is a letter of it while its box is on the screen, and the key of the mark once the question is answered, on the street and in the window of Esc
        var (before, recordings) = (game.Session, Directory.CreateTempSubdirectory("name-z").FullName);
        var log = game.Session = new SessionLog(recordings);
        try
        {
            string Name() => ((ITogether)game).Typed[PauseMenu.Name];
            string Keys() => $"the keys has {game.Pause.Focused ?? (Gum.Wireframe.InteractiveGue.CurrentInputReceiver == null ? "no box" : "something else")}";
            for (int i = 0; i < 300; i++) game.RunOneFrame();
            game.Name("Victor");
            bool answered = false;
            game.Pause.AskName(() => answered = true);
            for (int i = 0; i < 5; i++) game.RunOneFrame();
            int marks = ZMark.Read().Length;
            Z('z');
            lines.Add($"z in the box of the name: {Name()}, {ZMark.Read().Length - marks} marks, {Keys()}");
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Back);
            PressKey(game, enter);
            for (int i = 0; i < 5; i++) game.RunOneFrame();
            lines.Add($"Enter in it: {Name()}, {(answered ? "answered" : "not answered")}, it is {(game.Pause.Open ? "open" : "closed")}, {Keys()}");
            Z('z');
            lines.Add($"z on the street after it: {Name()}, {ZMark.Read().Length - marks} marks, box {ZMark.Read()[^1].Box ?? "none"}");
            for (int i = 0; i < 300; i++) game.RunOneFrame();
            PressKey(game, escape);
            Z('z');
            Z('z');
            lines.Add($"z twice in the window of Esc after it: {Name()}, {ZMark.Read().Length - marks} marks, panel {ZMark.Read()[^1].Panel}, {Keys()}");
            PressKey(game, escape);
        }
        finally
        {
            game.Session = before;
            log.Dispose();
        }
        foreach (string l in File.ReadLines(log.Path).Where(l => l.Contains(" ! box "))) lines.Add("recorded: " + string.Join(' ', l.Split(' ').Skip(2).Where(w => !w.StartsWith("clock="))));
    }
    finally { down.Remove(z); game.Hand = default; Gum.Forms.FormsUtilities.SetCursor(real); }
    return string.Join('\n', lines);
}

// The repair shop and the gas station with the real keys, and the paint shop with a car that is too damaged to be painted. A line for every step.
static string Shops(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    // the tests share the game, and one before this may have left it in Story Mode, which begins without money
    CityRuns Map() => new(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720));
    CityGame.Take(Map()).StoryMode();
    var game = CityGame.Take(Map());
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    game.Repair();
    game.TakeGas(8);
    var lines = new List<string>();
    var (enter, d, a, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.D, Microsoft.Xna.Framework.Input.Keys.A, Microsoft.Xna.Framework.Input.Keys.Escape);
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void See(string name)
    {
        string seen = game.PaintMenu.Open ? game.PaintMenu.Seen : game.BillMenu.Open ? game.BillMenu.Seen : "outside; " + game.StoryView.Seen;
        lines.Add(FormattableString.Invariant($"{name}: {seen}; at {game.Car.InWorld.X:0.0} {game.Car.InWorld.Y:0.0}, money {game.Purse.Money}, damage {game.DamagePercent}, gas {game.GasLiters:0.0}, seams {Panels.Seams()}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Press(Microsoft.Xna.Framework.Input.Keys key, string name) { PressKey(game, key); See(name); }
    void Go(string place, string name)
    {
        game.Put(game.Story.Book.Spots.Single(p => p.Opens == place).Place, 0, "place");
        Frames(90);
        See(name);
    }
    void Hit(float x, float speed)
    {
        float was = game.Condition;
        game.Struck(new(new(x, .3f, .6f), new(-1, 0, 0), speed, 9, 9));
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == was && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
        Frames(2);
    }
    double start = game.Purse.Money;

    Go("gas_station", "gas_circle");
    Press(enter, "gas");
    Press(enter, "gas_bought");
    Press(enter, "gas_again");
    Press(escape, "gas_left");
    // with little or no money. What is in the purse is put back, for the steps after this
    long had = game.Purse.Money;
    void Gas(string name, double liters, long money)
    {
        game.TakeGas(liters);
        game.Purse.Be(money);
        Press(enter, name);
        Press(enter, name + "_paid");
        PressKey(game, escape);
    }
    Gas("gas_none", 8, 0);
    Gas("gas_drop", 8, 100);
    Gas("gas_part", 8, 1700);
    Gas("gas_all", 8, 5000);
    Gas("gas_full", 27, 0);
    // a regular: 10 tanks bought here by now, whatever shops.txt takes for a tank
    string station = game.Story.Book.Spots.Single(p => p.Opens == "gas_station").Name;
    game.GasBought.Buy(station, 10 * game.Prices.Tank - game.GasBought.At(station));
    Gas("gas_regular", 8, 5000);
    // the shape of the bar with a thin part at either end and with two halves
    foreach (int missing in new[] { 2, 50, 98 })
    {
        game.TakeGas(.27 * (100 - missing));
        Press(enter, $"gas_bar_{missing}");
        PressKey(game, escape);
    }
    game.Purse.Be(had);

    Go("repair_shop", "repair_circle");
    Press(enter, "repair_whole");
    Press(enter, "repair_whole_paid");
    PressKey(game, escape);
    Hit(1.5f, 20);
    Press(enter, "repair");
    game.Purse.Be(0);
    Frames(2);
    See("repair_none");
    game.Purse.Be(had);
    PressKey(game, escape);

    Go("paint_shop", "paint_circle");
    PressKey(game, enter);
    Press(d, "paint_refused");
    Press(enter, "paint_refused_again");
    PressKey(game, a);
    PressKey(game, escape);

    Go("repair_shop", "repair_circle_again");
    PressKey(game, enter);
    Press(enter, "repaired");
    Press(escape, "repair_left");
    Go("paint_shop", "paint_circle_again");
    PressKey(game, enter);
    PressKey(game, d);
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 10 && (game.Dashboard.Count.Left != 0 || game.Dashboard.Count.Open > 0); ) game.RunOneFrame();       // what the repair cost is counted by now, and the plate is closed
    Press(enter, "painted");
    PressKey(game, escape);
    // a regular: 3 full repairs at this shop by now
    string shop = game.Story.Book.Spots.Single(p => p.Opens == "repair_shop").Name;
    game.RepairsBought.Buy(shop, 300 - game.RepairsBought.At(shop));
    Go("repair_shop", "repair_circle_regular");
    Hit(1.5f, 20);
    Press(enter, "repair_regular");
    Press(enter, "repair_regular_paid");
    PressKey(game, escape);
    game.RepairsBought.Buy(shop, -game.RepairsBought.At(shop));
    return string.Join('\n', lines);
}

// The bed that a spot opens, with the real keys and then with the gamepad: the hour is chosen, the picture goes, and the car stands where the spot parks it. A line for every step.
static string SleepAtHome(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    var (enter, d, a, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.D, Microsoft.Xna.Framework.Input.Keys.A, Microsoft.Xna.Framework.Input.Keys.Escape);
    var home = game.Story.Book.Spots.Single(p => p.Opens == "bed");
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void See(string name)
    {
        string seen = game.SleepMenu.Open ? game.SleepMenu.Seen : game.Sleeps ? "asleep" : "outside; " + game.StoryView.Seen;
        var car = game.Car.InWorld;
        lines.Add(FormattableString.Invariant($"{name}: {seen}; clock {CityCelTest.Dashboard.Clock(game.Day.Hour)}, dark {game.Dark:0.0}, from home {System.Numerics.Vector2.Distance(car, home.Place):0}, from parking {System.Numerics.Vector2.Distance(car, home.Parks!.Value):0}, clouds {game.Sky.Drifted.Length():0}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Press(Microsoft.Xna.Framework.Input.Keys key, string name) { PressKey(game, key); See(name); }
    void Push(string name, Microsoft.Xna.Framework.Input.Buttons button)
    {
        game.HandPad = new(default, default, 0, 0, button);
        Frames(1);
        game.HandPad = default;
        Frames(1);
        See(name);
    }
    void Wake(string name)
    {
        int brightest = 0, frames = 0;                                      // of the middle of the window, the speedometer and the small map while all is dark: the jump to the parking spot covers it too, and its ink must not show
        for (var since = System.Diagnostics.Stopwatch.StartNew(); (game.Sleeps || game.Dark > 0) && since.Elapsed.TotalSeconds < 60; )
        {
            Frames(1);
            if (game.Dark < 1) continue;
            var p = CityCelTest.Capture.Pixels(game.GraphicsDevice);
            (brightest, frames) = (Math.Max(brightest, new[] { p[360 * 1280 + 640], p[606 * 1280 + 1166], p[556 * 1280 + 95] }.Max(c => c.R + c.G + c.B)), frames + 1);
        }
        Frames(90);
        See(name);
        lines.Add($"{name}_dark: brightest {brightest} in {(frames > 3 ? "some" : "too few")} frames");
    }
    void Go()
    {
        game.Put(home.Place, 0, "place");
        Frames(90);
    }

    // the keys and the D-pad that move the clock, each press half an hour; midnight is passed
    void Clock(string name, Action press)
    {
        press();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < .9; ) Frames(1);                  // the glide
        lines.Add($"{name}: clock {CityCelTest.Dashboard.Clock(game.Day.Hour, 30)}");                  // the clock runs on in between
    }
    var (on, back) = (Microsoft.Xna.Framework.Input.Keys.OemPeriod, Microsoft.Xna.Framework.Input.Keys.OemComma);
    void Pad(Microsoft.Xna.Framework.Input.Buttons button) { game.HandPad = new(default, default, 0, 0, button); Frames(1); game.HandPad = default; }
    Go();
    game.At(23);
    Clock("pad_on", () => Pad(Microsoft.Xna.Framework.Input.Buttons.DPadRight));
    Clock("pad_back", () => Pad(Microsoft.Xna.Framework.Input.Buttons.DPadLeft));
    Clock("key_on", () => PressKey(game, on));
    Clock("key_on_twice", () => PressKey(game, on));
    Clock("key_back", () => PressKey(game, back));

    game.At(folder.Length > 1 ? double.Parse(folder[1], System.Globalization.CultureInfo.InvariantCulture) : 14 + 20 / 60.0);
    Go();
    See("circle");
    Press(enter, "bed");
    Press(a, "earlier");
    Press(d, "later");
    Press(escape, "left");
    Press(enter, "bed_again");
    Press(enter, "chosen");
    Frames(3);
    See("falls_asleep");
    Wake("morning");

    Go();
    Push("pad_bed", Microsoft.Xna.Framework.Input.Buttons.A);
    Push("pad_later", Microsoft.Xna.Framework.Input.Buttons.DPadRight);
    Push("pad_left", Microsoft.Xna.Framework.Input.Buttons.B);
    Push("pad_bed_again", Microsoft.Xna.Framework.Input.Buttons.A);
    Push("pad_earlier", Microsoft.Xna.Framework.Input.Buttons.DPadLeft);
    Push("pad_chosen", Microsoft.Xna.Framework.Input.Buttons.A);
    Wake("pad_morning");

    // somebody who joined a game: the host has the clock
    Go();
    var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
    using var host = new Online.Host(new LineInMemory(net, At(1)), game.Made(), "a");
    game.Begin(new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "b", 2));
    Frames(5);
    PressKey(game, enter);
    lines.Add($"guest: {(game.SleepMenu.Open || game.Sleeps ? "in bed" : "outside")}, says {game.Noticed}, clock {CityCelTest.Dashboard.Clock(game.Day.Hour)}");
    ((ITogether)game).Leave();
    return string.Join('\n', lines);
}

// Shops, quests, cars and the pause with the gamepad alone, and what the hints say. With a folder it saves pictures.
static string Pad(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    game.Repair();
    game.TakeGas(8);
    var lines = new List<string>();
    var enter = Microsoft.Xna.Framework.Input.Keys.Enter;
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void See(string name)
    {
        string seen = game.PaintMenu.Open ? game.PaintMenu.Seen : game.BillMenu.Open ? game.BillMenu.Seen : game.CarsOpen ? $"cars {game.CarMenu.Chosen}, {game.CarMenu.Foot}" : game.Pause.Open ? "pause, " + game.Pause.Foot
            : game.StoryView.Lists ? "list, " + game.StoryView.Foot : $"outside, {game.Hints}";
        lines.Add(FormattableString.Invariant($"{name}: {seen}; money {game.Purse.Money}, damage {game.DamagePercent}, gas {game.GasLiters:0.0}, drives {game.Driven}, signal {game.Signal} {game.SignalShown}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Push(string name, Microsoft.Xna.Framework.Input.Buttons button = default, float x = 0, float y = 0, int frames = 1)
    {
        game.HandPad = new(new(x, y), default, 0, 0, button);
        Frames(frames);
        game.HandPad = default;
        Frames(1);
        See(name);
    }
    void Go(string place)
    {
        game.Put(game.Story.Book.Spots.Single(p => p.Opens == place).Place, 0, "place");
        Frames(90);
    }
    var (a, b, down, right) = (Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Buttons.DPadRight);
    var (before, recordings) = (game.Session, Directory.CreateTempSubdirectory("pad").FullName);
    try
    {
        PressKey(game, enter);
        See("keys");
        Push("street", b);
        Push("filled", down);
        game.TakeGas(8);

        Go("gas_station");
        PressKey(game, enter);
        See("gas_keys");
        Push("gas_buttons", x: .2f);
        Push("gas_stick", x: 1);
        Push("gas_paid", a);
        lines[^1] += $", fills {game.BillMenu.Fills}";
        Push("gas_paid_A", a);                                             // A again while the bar fills buys nothing
        lines[^1] += $", fills {game.BillMenu.Fills}";
        while (game.BillMenu.Open && game.BillMenu.Fills) game.RunOneFrame();       // what was paid for comes, and then the panel says what is
        See("gas_bought");
        Push("gas_left", b);

        // the A that closes something doesn't also go into the shop
        var (x, lb, start) = (Microsoft.Xna.Framework.Input.Buttons.X, Microsoft.Xna.Framework.Input.Buttons.LeftShoulder, Microsoft.Xna.Framework.Input.Buttons.Start);
        Go("paint_shop");
        Push("circle_cars", x);
        Push("circle_cars_A", a, frames: 5);
        Push("circle_pause", start);
        Push("circle_pause_A", a, frames: 5);
        Push("paint_in", a, frames: 5);
        Push("paint_right", right);
        Push("paint_stick_down", y: -1, frames: 5);
        Push("paint_stick_left", x: -.8f);
        Push("paint_bought", a);
        Push("paint_left", b);

        float whole = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9));
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == whole && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
        Push("damaged", a);
        Push("refused", right);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.LeftShift);
        See("refused_keys");
        Push("refused_left", b);
        game.TakeGas(0);
        Frames(2);
        lines.Add($"dry: {game.GasShown}, {game.DryKey}");
        Push("mended", down);

        Push("cars", x);
        Push("cars_stick", x: 1);
        Push("cars_closed", b);
        var (up, rb) = (Microsoft.Xna.Framework.Input.Buttons.DPadUp, Microsoft.Xna.Framework.Input.Buttons.RightShoulder);
        Push("quests", up);
        Push("quests_up", up);                                              // in the list it moves the mark
        Push("quests_closed", b);
        Push("signal_left", lb);
        foreach (string shown in new[] { "left", "none", "left" })          // it blinks
        {
            for (int i = 0; i < 300 && game.SignalShown != shown; i++) Frames(1);
            lines.Add($"signal_arrow_{lines.Count}: {game.SignalShown}");
        }
        Push("signal_right", rb);
        Push("signal_off", rb);
        Push("signal_again", lb);
        Push("signal_corrected", x: 1, frames: 2);                          // the stick to the right for a moment
        // held until it goes off: the rule counts time, and each computer draws another number of frames in it
        game.HandPad = new(new(1, 0), default, 0, 0, default(Microsoft.Xna.Framework.Input.Buttons));
        for (var held = System.Diagnostics.Stopwatch.StartNew(); game.Signal != 0 && held.Elapsed.TotalSeconds < 10; ) Frames(1);
        Push("signal_steered");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.E);
        See("signal_key");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.E);
        See("signal_key_off");
        // the hand brake, as the physics gets it while the key or the button is down and after it
        var keysDown = (List<Microsoft.Xna.Framework.Input.Keys>)typeof(Microsoft.Xna.Framework.Input.Keyboard).GetField("_keys", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        var (sessionWas, drives) = (game.Session, Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()));
        using (var drive = new SessionLog(drives))
        {
            game.Session = drive;
            bool Hand() { Frames(2); return drive.Input.Hand; }
            keysDown.Add(Microsoft.Xna.Framework.Input.Keys.Space);
            bool key = Hand();
            keysDown.Remove(Microsoft.Xna.Framework.Input.Keys.Space);
            bool keyUp = Hand();
            game.HandPad = new(default, default, 0, 0, [b]);
            bool button = Hand();
            game.HandPad = default;
            lines.Add($"hand_brake: Space {key}, then {keyUp}, B {button}, then {Hand()}");
            game.Session = sessionWas;
        }
        Directory.Delete(drives, true);
        Push("pause", start);
        Push("pause_closed", b);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.J);
        See("quests_keys");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.J);

        // the key hints go and come back with I, with the right stick and in the window of Esc. What asks to do something now stays: the tank is empty
        var keyI = Microsoft.Xna.Framework.Input.Keys.I;
        double gas = game.GasLiters;
        game.TakeGas(0);
        string Row() { PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape); for (int i = 0; i < 12 && !game.Pause.Seen.Contains("Key hints"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.S); return game.Pause.Seen; }
        string Hinted()
        {
            Frames(2);
            string now = $"hints '{game.Hints}', on screen {game.ShowsKeys}, says {game.Noticed}, out of gas {game.Dashboard.GasShown.Split(' ')[^1]}";
            string row = Row();
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
            return $"{now}, menu {row}";
        }
        void Shot(string name) { if (folder.Length > 0) { Frames(2); CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], name + ".png")); } }
        Shot("hints_on");
        PressKey(game, keyI);
        Shot("hints_off");
        lines.Add("hints_key: " + Hinted());
        PressKey(game, keyI);
        lines.Add("hints_key_again: " + Hinted());
        foreach (string name in new[] { "hints_stick", "hints_stick_again" })
        {
            game.HandPad = new(default, default, 0, 0, Microsoft.Xna.Framework.Input.Buttons.RightStick);
            Frames(1);
            game.HandPad = default;
            Frames(2);
            string now = $"hints '{game.Hints}', on screen {game.ShowsKeys}, says {game.Noticed}, out of gas {game.Dashboard.GasShown.Split(' ')[^1]}";
            lines.Add($"{name}: {now}, menu {Row()}");
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        }
        Row();
        PressKey(game, enter);
        string off = $"{game.Pause.Seen}, {game.Pause.Foot}";
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"hints_menu: {off}; closed: {Hinted()}");
        Row();
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.D);
        off = game.Pause.Seen;
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"hints_menu_D: {off}; closed: {Hinted()}");
        game.TakeGas(gas);

        // a gamepad of Nintendo is plugged in while the game runs, and then one of Microsoft again. Y: B is the plane
        using (var log = game.Session = new SessionLog(recordings))
        {
            game.HandPadIs = ("Nintendo Switch Pro Controller", "00000003-057e-0000-0920-000000000000");
            Push("nintendo", Microsoft.Xna.Framework.Input.Buttons.Y);
            Push("nintendo_A", a);
            Push("nintendo_A_again", a);
            game.HandPadIs = ("Xbox One Controller", "00000003-045e-0000-ea02-000000000000");
            Push("xbox_again", Microsoft.Xna.Framework.Input.Buttons.Y);
            log.Dispose();
            lines.Add("recorded: " + string.Join(" / ", File.ReadLines(log.Path).Where(l => l.Contains(" ! gamepad ")).Select(l => l.Split(" ! ")[1].Split(" clock=")[0])));
        }
    }
    finally
    {
        (game.HandPad, game.HandPadIs, game.Session) = (default, default, before);
        Directory.Delete(recordings, true);
    }
    return string.Join('\n', lines);
}

// The blinker of the driven car with the real Q, by day and at night, as pictures in a folder. A car after it for another one than the first.
static string Signals(string[] order)
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    if (order.Length > 1) game.ChangeTo(order[1]);
    var lines = new List<string>();
    foreach (var (name, hour) in new[] { ("day", 13.0), ("night", 22.0) })
    {
        game.At(hour);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Q);
        for (int i = 0; i < 120; i++) game.RunOneFrame();                    // until the light of that hour is there
        // the picture is of a frame or two ago, so the arrow is lit for three in a row
        for (int i = 0, lit = 0; i < 600 && lit < 3; i++) { game.RunOneFrame(); lit = game.SignalShown == "left" ? lit + 1 : 0; }
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(order[0], $"{name}.png"));
        lines.Add($"{name}: signal {game.Signal} {game.SignalShown}");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Q);
    }
    return string.Join('\n', lines);
}

// Hosts a game that another player has joined, whose car stands beside the own one. Both are out, as an event says it, and whole again: what is drawn of each, a line for every step.
// car: what both drive. For pictures: a folder, and "bowl" for the derby bowl of the real city by day and at night.
static string PlayerWreck(string[] order)
{
    City.Open();
    var game = CityGame.Take(new CityRuns([new("", "", 0, 0, 0)], "out", null, size: new(1280, 720)) { Traffic = false });
    game.Runs = new CityRuns(Array.Empty<string>());
    string car = order.ElementAtOrDefault(0) ?? "kei";
    string? folder = order.ElementAtOrDefault(1);
    bool bowl = order.ElementAtOrDefault(2) == "bowl";
    game.ChangeTo(car);
    game.At(13);
    var start = bowl ? Playground.InCity + Playground.Derby + new System.Numerics.Vector2(6, -14) : new System.Numerics.Vector2(110, 48);
    if (bowl) game.JumpTo(start);
    game.Put(start, 0);
    var net = new Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>>();
    var host = new Online.Host(new LineInMemory(net, At(1)), game.Made(), "Host");
    game.Begin(host);
    using var guest = new Online.Joining(new LineInMemory(net, At(2)), At(1), host.Code, game.Made(), "Ann", 2);
    var lines = new List<string>();
    bool told = false;
    void Frame()
    {
        if (guest.Joined && !told) { guest.Say(Online.Kind.Car, System.Text.Encoding.UTF8.GetBytes($"cars/{car}.txt")); told = true; }
        // it stands ahead on the left, and its nose points back toward the own car
        guest.Drives(new Online.Pose(game.Car.InWorld.X + 7, game.Car.InWorld.Y + 5, game.Car.Height, 3.6f, 0, 0, default, default, 0, 0, 0, default, 0, false, 0));
        guest.Step(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency);
        while (guest.Next(out _)) { }
        game.RunOneFrame();
    }
    void Wait(Func<bool> until, double most = 20) { for (var all = System.Diagnostics.Stopwatch.StartNew(); all.Elapsed.TotalSeconds < most && !until(); ) Frame(); }
    string Seen(int player)
    {
        var w = game.WreckSeen(player);
        return !w.Wreck ? "whole" : $"a wreck, lamps {(w.Dark ? "dark" : "lit")}, {(w.Balls == 0 ? "nothing rises" : w.FireAhead is { } ahead ? $"burns {(ahead > 0 ? "ahead of" : "behind")} the windshield" : "only smokes")}";
    }
    void See(string name, float ahead = 10, float left = -7.5f, float up = 3.6f)
    {
        if (folder == null) return;
        var (sin, cos) = MathF.SinCos(game.Car.Heading);
        var at = new Microsoft.Xna.Framework.Vector3(game.Car.Position.X, game.Car.Position.Y, game.Car.Height);
        game.Fly.LookAt(at + new Microsoft.Xna.Framework.Vector3(cos * ahead - sin * left, sin * ahead + cos * left, up), at + new Microsoft.Xna.Framework.Vector3(cos * 3.5f - sin * 2.5f, sin * 3.5f + cos * 2.5f, 1.4f));
        for (int i = 0; i < 3; i++) Frame();
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, name + ".png")));
        game.Components.Add(see);
        Frame();
        game.Components.Remove(see);
    }
    try
    {
        Wait(() => guest.Joined && game.Dashboard.OthersShown != "");
        int me = game.Party!.Number, other = guest.Number;
        if (folder != null) PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
        lines.Add($"before: own {Seen(me)}, other {Seen(other)}");
        game.TryWreck(me, true);
        game.TryWreck(other, true);
        Wait(() => game.WreckSeen(me).Balls > 20 && game.WreckSeen(other).Balls > 20);
        for (var all = System.Diagnostics.Stopwatch.StartNew(); folder != null && all.Elapsed.TotalSeconds < 4; ) Frame();       // until the smoke stands over them
        lines.Add($"out: own {Seen(me)}, other {Seen(other)}, is {game.IsWreck(me)} {game.IsWreck(other)}");
        See("day");
        See("day_own", 5.5f, 2.5f, 1.8f);
        if (bowl)
        {
            game.At(22);
            for (int i = 0; i < 120; i++) Frame();
            See("night");
            game.At(13);
        }
        game.Repair();                                                                   // R and H don't end it
        Wait(() => game.WreckSeen(me).Wreck, 5);
        for (int i = 0; i < 30; i++) Frame();
        lines.Add($"repaired: own {Seen(me)}");
        game.TryWreck(me, false);
        game.TryWreck(other, false);
        for (int i = 0; i < 30; i++) Frame();
        lines.Add($"back: own {Seen(me)}, other {Seen(other)}, condition {game.Condition:0}");
        if (folder != null) PressKey(game, Microsoft.Xna.Framework.Input.Keys.C);
        return string.Join('\n', lines);
    }
    finally
    {
        game.TryWreck(game.Party?.Number ?? 0, false);
        game.TryWreck(guest.Number, false);
        ((ITogether)game).Leave();
        game.ChangeTo("kei");
    }
}

// Stops in the circle of the paint shop, goes in with Enter, buys a look, puts the first one on again, tries one and leaves, and does it once more with a dented car. A line for every step.
// The gas of a played game, with the real F. For pictures: a folder, the size of the window, and a car.
static string Fuel(string[] order)
{
    City.Open();
    var size = order.Length > 1 ? order[1].Split('x').Select(int.Parse).ToArray() : [1280, 720];
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(size[0], size[1])));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    game.Record();
    var lines = new List<string>();
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Leave(double share) { game.AddGas(-game.TankSize); game.AddGas(game.TankSize * share); }
    void See(string name, int frames = 2)
    {
        Frames(frames);
        lines.Add(FormattableString.Invariant($"{name}: {game.GasLiters:F1} of {game.TankSize} l, shows {game.GasShown}"));
        if (order.Length > 0) CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(order[0], name + ".png"));
    }
    if (order.Length > 2) game.ChangeTo(order[2]);
    game.At(13);
    game.FillTank();                                                                 // the tests share this game, and another may have driven
    See("full");
    Leave(.5);
    See("half");
    game.ChangeTo("storm");
    See("another_car");
    game.ChangeTo(order.Length > 2 ? order[2] : "kei");
    See("back_in_the_first");
    Leave(.1);
    for (int i = 0; i < 2000 && !game.GasShown.Contains("lamp"); i++) Frames(1);          // it blinks
    See("low", 0);                                                                   // after two more frames of a busy computer it can be off again
    Leave(0);
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    lines.Add(FormattableString.Invariant($"pedal: {game.Car.Speed:F1} m/s, {game.Car.Rpm:F0} rpm"));
    See("dry");
    game.At(21);
    See("dry_at_night");
    game.Struck(new(new(1.5f, .5f, .5f), new(-1, 0, 0), 9, .2f, 9));
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == 100 && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.F);
    lines.Add($"condition: {game.Condition}");
    See("F_at_night");
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    lines.Add($"pedal: drives {game.Car.Speed > 1}");
    var file = File.ReadAllText("cars/kei.txt");
    if (order.Length == 0)
    {
        File.WriteAllText("cars/kei.txt", Regex.Replace(file, @"(?m)^(tank\s+)\S+", "${1}10"));
        game.LoadFiles();
        See("H_with_a_smaller_tank");
    }
    game.Session!.Dispose();
    lines.Add($"recorded: {Session.Read(game.Session.Path).Events.Count(e => e.Kind == "gas")}");
    game.Session = null;
    return string.Join('\n', lines);
}

// The talks of this folder with a gamepad only: what is on screen after each of its buttons, and after a key.
static string PadTalk()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var lines = new List<string>();
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Push(Microsoft.Xna.Framework.Input.Buttons button)
    {
        game.HandPad = new(default, default, 0, 0, [button]);
        Frames(1);
        game.HandPad = default;
        Frames(1);
    }
    void See(string name) => lines.Add($"{name}: {game.StoryView.Seen}");
    void Read() { for (int i = 0; i < 40 && game.Story.Talk != null && !game.StoryView.Asks; i++) Push(Microsoft.Xna.Framework.Input.Buttons.A); }
    var (a, down) = (Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Buttons.DPadDown);

    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Side at 40")!.Value, MathF.PI / 2);
    Frames(60);
    See("keys");
    Push(down);
    See("pad");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.LeftShift);
    See("keys again");
    game.ShowMap(true);
    Push(a);
    game.ShowMap(false);
    Frames(1);
    See("behind the map");
    game.Pause.Show(true);
    Push(a);
    lines.Add($"behind the menu: {game.StoryView.Seen}, open {game.Pause.Open}");
    Push(a);
    Read();
    See("asked");
    Push(down);
    See("chosen");
    Push(a);
    Read();
    See("taken");
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Main at 20")!.Value, 0);
    for (int i = 0; i < 60; i++) game.Drive(new(1, 0), 1 / 60f);
    Frames(2);
    Read();
    See("call");
    Push(down);
    See("call, chosen");
    Push(a);
    See("call, answered");
    return string.Join('\n', lines);
}

static CityGame QuestGame()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)) { Traffic = true });
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    ((ITogether)game).Typed[PauseMenu.Name] = "";
    game.RunOneFrame();
    return game;
}

// P, for who writes a quest, with the real key: the car stands where the plan has a place. With a file: a picture of the screen then. The keys in the column, the words on the screen, and the list.
static string PlaceKey(string place, string? picture)
{
    var game = QuestGame();
    var home = game.Region.Plan.Hubs.SelectMany(StoryPlaces.Named).First(p => p.Name == place);
    game.Put(home.Stop, MathF.PI / 2);
    for (int i = 0; i < 30; i++) game.RunOneFrame();
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.P);
    if (picture != null)
    {
        for (int i = 0; i < 20; i++) game.RunOneFrame();
        CityCelTest.Capture.Save(game.GraphicsDevice, picture);
    }
    return $"keys: {game.Dashboard.Hints}\nscreen: {game.Noticed}\nlist: {string.Join(" | ", File.ReadAllLines(PlaceLine.List).Skip(1))}\ntalk: {string.Join(" | ", Cli.Run("talk").Text.Split('\n').Where(l => l.Contains("new place") || l.Contains("new_place")).Select(l => l.Trim()))}";
}

// A game that stays open between the runs of talk (OpenGame): the second and third run are in the game of the first, without loading the city again.
// They say what a new game says: the file as it is now, no name from the run before, and the car where a new game has it when no row puts it anywhere.
static string TalkAgain()
{
    var start = QuestGame().Car.InWorld;
    var lines = new List<string>();
    void Run(string quest, params string[] more)
    {
        var (text, code) = Cli.Run(["talk", quest, "--dir", Path.Combine("out", "again"), .. more]);
        lines.AddRange(text.Split('\n').Where(l => l.Contains(".png  ") && !l.Contains("_sheet.png")).Select(l => $"{quest}: {l[(l.IndexOf(".png  ") + 6)..]}"));
        if (code != 0) lines.Add($"{quest}: exit code {code}");
    }
    try
    {
        OpenGame.Serves = true;
        Run("waking");
        OpenGame.Same = true;
        int loaded = CityCli.Commands.QuestShow._game!.CitiesLoaded;
        Run("night", "--only", "arrive");
        File.WriteAllText(Path.Combine("quests", "waking.csv"), File.ReadAllText(Path.Combine("quests", "waking.csv")).Replace("Good morning", "Good day"));
        Run("waking");
        Run("plain", "--only", "b");
        var game = CityCli.Commands.QuestShow._game!;
        lines.Add(System.Numerics.Vector2.Distance(game.Car.InWorld, start) < 1 ? "the car is at its start" : $"the car is at {game.Car.InWorld.X:0} {game.Car.InWorld.Y:0}, and a new game has it at {start.X:0} {start.Y:0}");
        lines.Add($"the city was loaded {game.CitiesLoaded - loaded} times since the first run");
    }
    finally
    {
        (OpenGame.Serves, OpenGame.Same, CityCli.Commands.QuestShow._game) = (false, false, null);
    }
    return string.Join('\n', lines);
}

// What a quest can change.
static string QuestWorld(CityGame game) => FormattableString.Invariant(
    $"{(int)game.Day.Hour}:00, rain {game.Sky.Now.Rain:0.0}, wind {game.Sky.Now.Wind.Length():0}, car {game.Driven}{(game.ShowsCar ? "" : " hidden")}, damage {game.DamagePercent}, traffic {(game.Cars!.None ? "none" : "normal")}, dark {game.Dark:0.0}, clock {(game.Day.Stands ? "stands" : "goes")}, lights {game.Lights}, engine {(game.Off ? "off" : "on")}");

// The quest aunt in the game as a player meets it after the quests before it: Esc, Title screen and Story Mode with the real keys, the drive with the driver of "citycli talk", and then Enter at the bed without moving the car.
// With a folder: pictures of the send-off, of the road when the street lights come on, of the arrival and of the bed, each with its label in the picture.
static string AuntHome(string? folder)
{
    var game = QuestGame();
    game.Name("Alex");
    var lines = new List<string>();
    var (enter, s, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.S, Microsoft.Xna.Framework.Input.Keys.Escape);
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Until(Func<bool> there, string what, double seconds = 30)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > seconds) throw new InvalidOperationException($"never came: {what}, after\n{string.Join('\n', lines)}");
    }
    void Picture(string name, string label)
    {
        if (folder == null) return;
        Directory.CreateDirectory(folder);
        game.Caption = label;
        Frames(12);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png"));
        game.Caption = null;
        Frames(1);
    }
    string Clock() => CityCelTest.Dashboard.Clock(game.Day.Hour);

    game.Story.Remember(game.Story.Book.InOrder.Select(q => q.Quest.Name).TakeWhile(q => q != "aunt"));          // as for somebody who played up to it
    PressKey(game, escape);
    for (int i = 0; i < 12 && !game.Pause.Seen.Contains("Title screen"); i++) PressKey(game, s);
    PressKey(game, enter);
    lines.Add($"Esc, Title screen: {game.Pause.Seen}");
    Picture("00_title", "Esc, Title screen: Story Mode goes on with the quest");
    PressKey(game, enter);
    int said = 0;
    void Lines(string part)
    {
        while (true)
        {
            Until(() => game.StoryView.Talks || game.Story.Doing is { Drives: true } && !game.Darkens && game.Cover == 0 || game.Story.Playing == null, $"the next line of {part}");
            if (!game.StoryView.Talks) break;
            game.StoryView.Finish();
            lines.Add($"{part}: {game.Story.Speaker}: {game.Story.Text}");
            Picture($"{++said:00}_{part}", $"{part}, {Clock()}: {game.Story.Speaker}");
            PressKey(game, enter);
            Frames(2);
        }
    }
    Lines("send-off");
    var goal = game.Story.Active(game.Story.Current!)!.Place;
    var driver = new Traffic.Driver(new Traffic.RoadMap(game.Region), game.Cars, goal, 40 / 3.6f, game.CarNow);
    Frames(120);
    float all = 0, driven = 0;
    bool glow = false, lit = false, near = false;
    var began = game.Car.InWorld;
    Picture("20_drive_start", $"the drive begins, {Clock()}");
    while (game.Story.Doing is { Drives: true })
    {
        game.Drive(driver.Next(game.CarNow), (float)CarPhysics.Car.Step, false);
        driven += (float)CarPhysics.Car.Step;
        all = Math.Max(all, driver.Left);
        if (driver.Arrived) game.RunOneFrame();
        game.Story.Drive(game.Car.InWorld, game.Car.Speed);
        game.FollowWay();
        game.StepQuest((float)CarPhysics.Car.Step);
        float lamps = CityCelTest.Night.Lamps(game.Day.Hour), share = all > 0 ? 1 - driver.Left / all : 0;
        if (!glow && lamps > .5f) { glow = true; lines.Add(FormattableString.Invariant($"lamps half on: {share * 100:0} % of the way, {Clock()}")); Picture("21_lights_come_on", FormattableString.Invariant($"the street lights come on: {share * 100:0} % of the way, {Clock()}")); }
        if (!lit && lamps >= 1) { lit = true; lines.Add(FormattableString.Invariant($"lamps fully on: {share * 100:0} % of the way, {Clock()}")); Picture("22_lights_on", FormattableString.Invariant($"the street lights are fully on: {share * 100:0} % of the way, {Clock()}")); }
        if (!near && all > 100 && driver.Left < 30) { near = true; Picture("23_goal", $"30 m before the goal: its circle, {Clock()}"); }
        if (driver.Lost || driven > 900) throw new InvalidOperationException($"the drive never ended, at {game.Car.InWorld}: {driver.Why}");
    }
    lines.Add(FormattableString.Invariant($"arrived: {driven:0} s, {all:0} m, {Clock()}"));
    var stopped = game.Car.InWorld;
    Lines("welcome");
    Until(() => game.Story.Playing == null && !game.Darkens && game.Cover == 0, "the end of the quest");
    Frames(60);
    var home = game.Story.Book.Spots.Single(p => p.Opens == "bed");
    lines.Add(FormattableString.Invariant($"after the quest: the car moved {System.Numerics.Vector2.Distance(game.Car.InWorld, stopped):0.0} m since it stopped, {System.Numerics.Vector2.Distance(game.Car.InWorld, home.Place):0.0} m from the bed's spot of radius {home.Radius:0}, {Clock()}; {game.StoryView.Seen}"));
    Picture("30_after_the_quest", "the quest is over, the car stands as it stopped");
    PressKey(game, enter);
    Frames(30);
    lines.Add($"Enter: {(game.SleepMenu.Open ? game.SleepMenu.Seen : "NO BED OPENS")}");
    Picture("31_bed", "Enter, without moving the car: the bed");
    PressKey(game, escape);
    Frames(30);
    if (folder != null)
    {
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
        Frames(30);
        Picture("32_map", "M after the quest: where the map has Home");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.M);
    }
    return string.Join('\n', lines);
}

// The title screen with the real keys, the gamepad or the mouse alone: loading ends on it after a plain start and not after one with arguments, B and Esc leave it open,
// Free Mode is the city without quests, its window of Esc has no stories and leads back, and Story Mode begins the story and lists them. With a folder it saves pictures.
static string TitleScreen(string with, string? folder)
{
    var game = QuestGame();
    var lines = new List<string>();
    bool pad = with == "pad";
    var hand = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var real = Gum.Forms.FormsUtilities.Cursor;
    void Push(Microsoft.Xna.Framework.Input.Buttons button, Microsoft.Xna.Framework.Input.Keys key)
    {
        if (!pad) { PressKey(game, key); return; }
        game.HandPad = new(default, default, 0, 0, [button]);
        game.RunOneFrame();
        game.HandPad = default;
        game.RunOneFrame();
    }
    void Down() => Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Keys.S);
    void To(string row)
    {
        if (with != "mouse") { ToRow(game, row, Down); return; }
        var (x, y) = game.Pause.Middle(row);
        ((Mouse)(object)hand).At = new(x, y);
        game.RunOneFrame();
    }
    void On()
    {
        if (with != "mouse") { Push(Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Keys.Enter); return; }
        foreach (var button in new[] { "PrimaryPush", "PrimaryClick", "" }) { ((Mouse)(object)hand).Button = button; game.RunOneFrame(); }
    }
    string Rows()
    {
        var rows = new List<string>();
        for (int i = 0; i < 14 && !rows.Contains(game.Pause.Seen); i++) { rows.Add(game.Pause.Seen); Down(); }
        return string.Join(", ", rows.Select(r => r[(r.IndexOf(' ') + 1)..]));
    }
    void Picture(string name)
    {
        if (folder == null) return;
        Directory.CreateDirectory(folder);
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    string Mode() => $"{(game.JustDriving ? "just driving" : "the story")}, {game.Story.Book.Played.Count} quests, {game.Story.Book.Talks.Count} talks, {game.Story.Book.Spots.Count(s => s.Opens != null)} places, {(game.Story.Playing is { } q ? $"plays {q.Quest.Name}" : "nothing plays")}";
    void Load(string[] args, string name)
    {
        game.TitleFirst = CityGame.OpensOnTitle(args);
        game.BeginLoading();
        for (var start = System.Diagnostics.Stopwatch.StartNew(); game.RingShows != null && start.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
        game.RunOneFrame();
        lines.Add($"{name}: {game.Pause.Seen}");
    }
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(hand);
        if (with == "keys") Load(["--hidden"], "loaded with an argument");
        Load([], "loaded after a plain start");
        game.TitleFirst = false;
        ((Mouse)(object)hand).At = new(5, 5);
        game.RunOneFrame();
        Picture("title");
        if (with != "mouse") lines.Add($"rows: {Rows()}");
        Push(Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Keys.Escape);
        lines.Add($"back: {game.Pause.Seen}, {game.Pause.Foot}");
        To("Free Mode");
        On();
        lines.Add($"Free Mode: {game.Pause.Seen}, {Mode()}");
        int own = game.Driven;
        void Car(string mode)
        {
            for (int i = 0; i < 3; i++) game.RunOneFrame();
            string was = game.Driven == own ? "the own car" : "another car";
            Push(Microsoft.Xna.Framework.Input.Buttons.X, Microsoft.Xna.Framework.Input.Keys.G);
            bool opens = game.CarsOpen;
            if (opens)
            {
                Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight, Microsoft.Xna.Framework.Input.Keys.D);
                On();
            }
            for (int i = 0; i < 3; i++) game.RunOneFrame();
            lines.Add($"{(pad ? "X" : "G")} in {mode}: {was}, {(opens ? "the cars" : "nothing")}, {(game.Driven == own ? "the own car" : "another car")}, hint {game.Dashboard.Hints.Split(", ").Contains(pad ? "X" : "G")}");
        }
        // the map's jump, with a double click or X on the open map, and R: both only in Free Mode
        void Jump(string mode)
        {
            for (int i = 0; i < 3; i++) game.RunOneFrame();
            int jumped = game.Jumped;
            Push(Microsoft.Xna.Framework.Input.Buttons.Back, Microsoft.Xna.Framework.Input.Keys.M);
            bool open = game.ShowsMap;
            var at = new Microsoft.Xna.Framework.Point(640, 300);                   // on the land of the map, wherever the car is
            if (pad) Push(Microsoft.Xna.Framework.Input.Buttons.X, default);
            else
                for (int tries = 0; tries < 20; tries++)
                {
                    var clicks = System.Diagnostics.Stopwatch.StartNew();
                    foreach (var button in new[] { Microsoft.Xna.Framework.Input.ButtonState.Pressed, default, Microsoft.Xna.Framework.Input.ButtonState.Pressed, default })
                    {
                        game.Hand = new(at.X, at.Y, 0, button, default, default, default, default);
                        game.RunOneFrame();
                    }
                    if (clicks.Elapsed.TotalSeconds < .3 || game.Jumped > jumped) break;               // on a busy computer they can be two clicks for the game
                }
            bool offers = game.MapKeys.Contains("go there at once");
            for (var all = System.Diagnostics.Stopwatch.StartNew(); (game.Jumps || game.Cover > 0) && all.Elapsed.TotalSeconds < 20; ) game.RunOneFrame();
            if (game.ShowsMap) Push(Microsoft.Xna.Framework.Input.Buttons.Back, Microsoft.Xna.Framework.Input.Keys.M);
            game.Hand = default;
            lines.Add($"{(pad ? "X" : "double click")} on the map in {mode}: map {(open ? "open" : "closed")}, {(game.Jumped > jumped ? "jumps" : "no jump")}, offered {offers}");
            if (pad) return;
            int put = game.PutTimes;
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.R);
            lines.Add($"R in {mode}: {(game.PutTimes > put ? "back at the start" : "nothing")}, hint {game.Dashboard.Hints.Split(", ").Contains("R")}");
        }
        if (with != "mouse") Car("Free Mode");
        if (with != "mouse") Jump("Free Mode");
        if (with == "mouse") PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
        else Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
        if (with != "mouse") lines.Add($"Esc: {Rows()}");
        Picture("esc");
        To("Title screen");
        On();
        lines.Add($"Title screen: {game.Pause.Seen}");
        To("Story Mode");
        On();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Talks && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
        lines.Add($"Story Mode: {game.Pause.Seen}, {Mode()}");
        if (with != "mouse")
        {
            void Esc() => Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
            ((ITogether)game).Typed[PauseMenu.Name] = "Yuki";                   // or the second quest asks for it first
            game.Story.Remember(["b_job"]);                                     // done once, and it still can't be chosen
            Esc();
            lines.Add($"Esc in a quest: {Rows()}");
            Picture("esc-quest");
            To("Stories");
            On();
            lines.Add($"Stories: {Rows()}");
            Picture("stories");
            Down();
            On();
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Talks && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
            lines.Add($"the second one: {game.Pause.Seen}, {Mode()}");
            game.Story.Leave();
            for (int i = 0; i < 120; i++) game.RunOneFrame();                   // the picture comes back from the dark
            Esc();
            Picture("esc-story");
            game.Pause.Show(false);
            Car("Story Mode");
            Jump("Story Mode");
        }
        game.Story.Leave();
        game.RunOneFrame();
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    return string.Join('\n', lines);
}

// Continue and Restart of the title screen with the real keys or the gamepad: without a story that was begun it has Story Mode alone. With one, Continue goes on with all that is kept,
// Restart asks with No chosen, No, Esc and B change nothing, and Yes begins at the first quest with the money of a new player and nothing bought. With a folder it saves pictures.
static string TitleStory(string with, string? folder)
{
    var game = QuestGame();
    var lines = new List<string>();
    bool pad = with == "pad";
    void Push(Microsoft.Xna.Framework.Input.Buttons button, Microsoft.Xna.Framework.Input.Keys key)
    {
        if (!pad) { PressKey(game, key); return; }
        game.HandPad = new(default, default, 0, 0, [button]);
        game.RunOneFrame();
        game.HandPad = default;
        game.RunOneFrame();
    }
    void Down() => Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Keys.S);
    void To(string row) => ToRow(game, row, Down);
    void On() => Push(Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Keys.Enter);
    string Rows()
    {
        var rows = new List<string>();
        for (int i = 0; i < 14 && !rows.Contains(game.Pause.Seen); i++) { rows.Add(game.Pause.Seen); Down(); }
        return string.Join(", ", rows.Select(r => r[(r.IndexOf(' ') + 1)..]));
    }
    void Picture(string name)
    {
        if (folder == null) return;
        Directory.CreateDirectory(folder);
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    string Kept() => $"finished {string.Join(' ', game.Story.Finished)}, played {string.Join(' ', game.Story.Played.Select(p => $"{p.Quest} {p.Times}"))}, money {game.Purse.Money}, gas {game.GasBought.At("shop")}, {(game.Story.Playing is { } q ? $"plays {q.Quest.Name}" : "nothing plays")}";
    void Plays()
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Talks && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
    }
    void Title()
    {
        Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
        To("Title screen");
        On();
    }
    ((ITogether)game).Typed[PauseMenu.Name] = "Yuki";                           // or the second quest asks for it first
    game.TitleFirst = true;
    game.BeginLoading();
    for (var start = System.Diagnostics.Stopwatch.StartNew(); game.RingShows != null && start.Elapsed.TotalSeconds < 60;) game.RunOneFrame();
    game.RunOneFrame();
    game.TitleFirst = false;
    lines.Add($"no story: {Rows()}");
    Picture("none");
    To("Story Mode");
    On();
    Plays();
    long first = game.Purse.Money;
    game.Story.Leave();
    game.Story.Remember(["night"]);
    game.Story.Remember([("b_job", "3")], []);
    game.Purse.Earn(500);
    game.GasBought.Buy("shop", 3);
    game.RunOneFrame();
    string was = Kept();
    Title();
    lines.Add($"a story: {Rows()}, {game.Pause.Foot}");
    Picture("saved");
    To("Continue");
    On();
    Plays();
    lines.Add($"Continue: {game.Pause.Seen}, {Kept()}");
    Title();
    To("Restart");
    On();
    lines.Add($"Restart: {game.Pause.Seen}, {game.Pause.Words}, {game.Pause.Foot}");
    Picture("asks");
    On();
    lines.Add($"No: {game.Pause.Seen}, {(Kept() == was ? "as before" : Kept())}");
    To("Restart");
    On();
    Push(Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Keys.Escape);
    lines.Add($"{(pad ? "B" : "Esc")}: {game.Pause.Seen}, {(Kept() == was ? "as before" : Kept())}");
    To("Restart");
    On();
    Push(Microsoft.Xna.Framework.Input.Buttons.DPadUp, Microsoft.Xna.Framework.Input.Keys.W);
    lines.Add($"up: {game.Pause.Seen}");
    On();
    Plays();
    lines.Add($"Yes: {game.Pause.Seen}, {Kept()}, the money of a new player {game.Purse.Money == first}");
    Title();
    lines.Add($"afterwards: {Rows()}");
    game.Pause.Show(false);
    game.Story.Leave();
    game.RunOneFrame();
    return string.Join('\n', lines);
}

// The list of the stories with the real keys or the gamepad, and the wheel of a mouse. With a folder it saves pictures.
static string StoryList(bool pad, string? folder)
{
    var game = QuestGame();
    var lines = new List<string>();
    void Push(Microsoft.Xna.Framework.Input.Buttons button, Microsoft.Xna.Framework.Input.Keys key)
    {
        if (!pad) { PressKey(game, key); return; }
        game.HandPad = new(default, default, 0, 0, [button]);
        game.RunOneFrame();
        game.HandPad = default;
        game.RunOneFrame();
    }
    void Down(int times) { for (int i = 0; i < times; i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Keys.S); }
    void Up(int times) { for (int i = 0; i < times; i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadUp, Microsoft.Xna.Framework.Input.Keys.W); }
    void On() => Push(Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Keys.Enter);
    void Main(string row) { for (int i = 0; i < 9 && !game.Pause.Seen.Contains(row); i++) Down(1); }
    void Say(string name, string more = "")
    {
        lines.Add($"{name}: {game.Pause.Seen.Replace("Stories ", "")}, {game.Pause.Range?.Split(" of")[0]}{more}");
        Picture(name);
    }
    void Picture(string name)
    {
        if (folder == null) return;
        var see = new Seen(game, () => CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder, $"{name}.png")));
        game.Components.Add(see);
        game.RunOneFrame();
        game.Components.Remove(see);
    }
    Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
    Main("Stories");
    Picture("main");
    On();
    Say("first", $", {game.Pause.Foot}");
    Down(6); Say("6 down");
    Down(1); Say("7 down");
    Down(22); Say("29 down");
    Down(1); Say("30 down");
    Down(1); Say("31 down");
    Up(2); Say("2 up");
    Up(7); Say("9 up");
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        ((Mouse)(object)mouse).At = new(5, 5);
        ((Mouse)(object)mouse).Wheel = -1;
        for (int i = 0; i < 3; i++) game.RunOneFrame();
        ((Mouse)(object)mouse).Wheel = 0;
        Say("the wheel");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    Push(Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Keys.Escape);
    lines.Add($"back: {game.Pause.Seen}");
    Main("Stories");
    On();
    Down(7);
    On();
    for (var since = System.Diagnostics.Stopwatch.StartNew(); !game.StoryView.Talks && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
    lines.Add($"begins: {game.Story.Text}");
    Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
    Main("Leave");
    lines.Add($"leave: {game.Pause.Seen}");
    Picture("leave");
    On();
    lines.Add($"left: {game.Pause.Seen}, {(game.Story.Playing == null ? "nothing plays" : "it plays")}");
    return string.Join('\n', lines);
}

// The first quest of quests/ from Story Mode of the title screen to its end with the real keys, whatever it has: each line, and each drive, for which the car is put before its place.
static string Draft()
{
    var game = QuestGame();
    var lines = new List<string>();
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape);
    for (int i = 0; i < 12 && !game.Pause.Seen.Contains("Title screen"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.S);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    lines.Add(game.Pause.Seen);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    lines.Add($"plays: {game.Story.Playing?.Quest.Title}");
    int driven = -1;
    var since = System.Diagnostics.Stopwatch.StartNew();
    for (game.RunOneFrame(); game.Story.Playing != null; game.RunOneFrame())
    {
        if (since.Elapsed.TotalSeconds > 30) throw new InvalidOperationException($"it stopped after {string.Join('\n', lines)}");
        if (game.StoryView.Talks)
        {
            game.StoryView.Finish();
            lines.Add($"says: {game.Story.Text}");
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
        }
        else if (game.Story.Row != driven && game.Story.Doing is { Drives: true } && !game.Darkens && game.Cover == 0 && game.WayOfQuest() != null)
        {
            var step = game.Story.Active(game.Story.Current!)!;
            lines.Add($"drive: {step.Text}");
            driven = game.Story.Row;
            game.Put(step.Place!.Value, 0);
        }
    }
    lines.Add($"at the end: {game.Story.State(game.Story.Book.Played[0].Quest.Name)}");
    return string.Join('\n', lines);
}

// A quest that lies in wait at the doctor for a damaged car: what happens when the car stops there whole, damaged, and after the quest's end.
// With a file: a picture of the moment that it begins.
static string QuestWaits(string? picture)
{
    var game = QuestGame();
    var lines = new List<string>();
    var doctor = game.Region.Plan.Hubs.SelectMany(StoryPlaces.Named).First(p => p.Name == "doctor").Stop;
    void Away(string by)
    {
        game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Main at 80")!.Value, 0, by);            // "run": the car is whole. "test": it keeps its damage
        for (int i = 0; i < 5; i++) game.RunOneFrame();
    }
    void Stop(string name, bool accept = true)
    {
        game.Put(doctor, 0, "test");
        for (int i = 0; i < 30; i++) game.RunOneFrame();
        if (game.Pause.Open)
        {
            lines.Add($"{name}: asks {game.Pause.Words}");
            if (!accept) { PressKey(game, Microsoft.Xna.Framework.Input.Keys.Escape); lines.Add($"not now: {(game.Pause.Open ? "STILL OPEN" : "closed")}, {game.Story.State("repair")}"); return; }
            PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
            for (int i = 0; i < 5; i++) game.RunOneFrame();
        }
        game.StoryView.Finish();
        lines.Add($"{name}: damage {game.DamagePercent}, {game.Story.Shown.Count} circles, {(game.Story.Playing is { } q ? $"plays {q.Quest.Name}" : "nothing plays")}; {game.StoryView.Seen}".TrimEnd(' ', ';'));
    }

    Away("run");
    Stop("a whole car stops at the doctor");
    Away("run");
    for (int hits = 0; hits < 2; hits++)
    {
        float was = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 7.3f, 9, 9));
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == was && since.Elapsed.TotalSeconds < 20;) game.RunOneFrame();
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 1.3;) game.RunOneFrame();
    }
    Stop("a damaged car stops there", accept: false);
    Away("test");
    Stop("it comes back");
    if (picture != null)
    {
        game.Caption = $"WAITED QUEST BEGINS, damage {game.DamagePercent} %";
        for (int i = 0; i < 20; i++) game.RunOneFrame();
        CityCelTest.Capture.Save(game.GraphicsDevice, picture);
        game.Caption = null;
    }
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    for (int i = 0; i < 30; i++) game.RunOneFrame();
    lines.Add($"read: {(game.Story.Playing == null ? "nothing plays" : "plays")}, {game.Story.State("repair")}; over {game.StoryView.Over}");
    Away("test");
    Stop("it stops there again");
    return string.Join('\n', lines);
}

// The quest of quests/ from Story Mode of the title screen to its end, with the real keys or the gamepad alone.
static string Quest(bool pad)
{
    var game = QuestGame();
    var lines = new List<string>();
    void Push(Microsoft.Xna.Framework.Input.Buttons button, Microsoft.Xna.Framework.Input.Keys key)
    {
        if (!pad) { PressKey(game, key); return; }
        game.HandPad = new(default, default, 0, 0, [button]);
        game.RunOneFrame();
        game.HandPad = default;
        game.RunOneFrame();
    }
    void On() => Push(Microsoft.Xna.Framework.Input.Buttons.A, Microsoft.Xna.Framework.Input.Keys.Enter);
    void Until(Func<bool> there, string what)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 20) throw new InvalidOperationException($"never came: {what}, after {string.Join('\n', lines)}");
    }
    void See(string name) => lines.Add($"{name}: {QuestWorld(game)}; {game.StoryView.Seen}".TrimEnd());
    void Read(string name)
    {
        Until(() => game.StoryView.Talks, name);
        game.StoryView.Finish();
        See(name);
        On();
    }
    void Drives(string name)
    {
        Until(() => game.Story.Doing is { Drives: true } && !game.Darkens && game.Cover == 0 && game.WayOfQuest() != null, name);
        game.RunOneFrame();
        See($"{name}, at {game.Car.InWorld.X:0} {game.Car.InWorld.Y:0}");
    }
    void Hit(float speed)
    {
        float was = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), speed, 9, 9));
        Until(() => game.Condition != was, "the damage");
        for (int i = 0; i < 3; i++) game.RunOneFrame();
        lines.Add($"hit: damage {game.DamagePercent}, {(game.Story.Doing is { Drives: true } ? "goes on" : "fails")}");
    }

    See("before");
    Push(Microsoft.Xna.Framework.Input.Buttons.Start, Microsoft.Xna.Framework.Input.Keys.Escape);
    for (int i = 0; i < 12 && !game.Pause.Seen.Contains("Title screen"); i++) Push(Microsoft.Xna.Framework.Input.Buttons.DPadDown, Microsoft.Xna.Framework.Input.Keys.S);
    lines.Add(game.Pause.Seen);
    On();
    lines.Add(game.Pause.Seen);
    On();
    Read("first");
    Read("second");
    Drives("drive");
    var began = game.Car.InWorld;
    if (pad) game.HandPad = new(default, default, 0, 1, Array.Empty<Microsoft.Xna.Framework.Input.Buttons>());
    if (pad) for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 1;) game.RunOneFrame();
    else PressKey(game, Microsoft.Xna.Framework.Input.Keys.W, 1);
    game.HandPad = default;
    lines.Add($"gas: {(System.Numerics.Vector2.Distance(game.Car.InWorld, began) > .5f ? "drives" : "stands")}");
    string keys = $"{game.Dashboard.Hints} {game.Dashboard.ShowsKeys}, the distance {game.Dashboard.FarRoom}";
    for (int i = 0; i < 100 && game.Car.Speed > 1; i++) game.StepQuest(1 / 15f);
    game.RunOneFrame();
    lines.Add($"keys: {keys}, after some seconds {game.Dashboard.ShowsKeys}");
    Hit(7);
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 1.3;) game.RunOneFrame();
    Hit(7.3f);
    game.Day.Set(12);
    Read("hit");
    Drives("again");
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Main at 80")!.Value, 0);
    for (int i = 0; i < 5; i++) game.RunOneFrame();
    lines.Add($"a wrong turn: {(game.Story.Doing is { Drives: true } ? "goes on" : "fails")}");
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Main at 110")!.Value, 0);
    Read("detour");
    Drives("once more");
    game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Back at 100")!.Value, 0);
    Read("arrived");
    Until(() => game.Pause.Open, "the name");
    See("asks");
    var stood = game.Car.InWorld;
    Push(Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Keys.Enter);
    lines.Add($"no name: {game.Pause.Message}, {game.Pause.Seen}, {game.Pause.Foot}");
    if (pad)
    {
        Push(Microsoft.Xna.Framework.Input.Buttons.A, default);
        Push(Microsoft.Xna.Framework.Input.Buttons.DPadRight, default);
        Push(Microsoft.Xna.Framework.Input.Buttons.A, default);
    }
    else
    {
        foreach (char c in "WR")                                                // keys that drive and restart
        {
            typeof(Microsoft.Xna.Framework.GameWindow).GetMethod("OnTextInput", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game.Window, [new Microsoft.Xna.Framework.TextInputEventArgs(c)]);
            PressKey(game, (Microsoft.Xna.Framework.Input.Keys)c, .2);
        }
    }
    bool stands = game.Car.InWorld == stood;
    Push(Microsoft.Xna.Framework.Input.Buttons.B, Microsoft.Xna.Framework.Input.Keys.Enter);             // one screen: with a name it goes on
    lines.Add($"typed: {((ITogether)game).Typed[PauseMenu.Name]}, {(stands ? "stands" : "moved")}, {game.Pause.Seen}");
    Read("morning");
    var eye = game.View().Eye;
    float farthest = 0, way = 0;
    while (game.Story.Playing != null)
    {
        game.RunOneFrame();
        var now = game.View().Eye;
        float step = Microsoft.Xna.Framework.Vector3.Distance(now, eye);
        (farthest, way, eye) = (Math.Max(farthest, step), way + step, now);
    }
    lines.Add($"the camera goes to the car {(way > 3 && farthest < way / 4 ? "without a cut" : $"in steps of {farthest} of {way}")}");
    Until(() => game.Story.Playing == null && !game.Darkens, "the end");
    See("after");
    return string.Join('\n', lines);
}

// A quest that begins at a point, from code and with the keys for trying one: what the player would have there after playing up to it.
static string QuestFrom()
{
    var game = QuestGame();
    var (quest, before, lines) = (game.Story.Book.Played.Find(q => q.Quest.Name == "night")!, QuestWorld(game), new List<string>());
    var doctor = StoryPlaces.Find(game.Region.Plan, "Alpha.Back at 100")!.Value;
    void Until(Func<bool> there, string what)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 20) throw new InvalidOperationException($"never came: {what}, after {string.Join('\n', lines)}");
    }
    void See(string name)
    {
        Until(() => !game.Story.Passes && !game.Darkens && game.Cover == 0 && (game.StoryView.Talks || game.Story.Doing is { Drives: true } && game.WayOfQuest() != null), name);
        game.StoryView.Finish();
        game.RunOneFrame();
        var car = game.Car.InWorld;
        lines.Add($"{name}: {(System.Numerics.Vector2.Distance(car, doctor) < 12 ? "at the doctor" : $"at {car.X:0} {car.Y:0}")}: {QuestWorld(game)}; {game.StoryView.Seen}".TrimEnd());
    }
    game.PlayQuest(quest, "arrive");
    See("from arrive");
    game.Pause.Show(true);
    for (int i = 0; i < 3; i++) game.RunOneFrame();
    lines.Add($"Esc: {(game.Pause.Said.Contains(PauseMenu.TryingKeys) ? "names the keys" : "doesn't name the keys")}");
    game.Pause.Show(false);
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.PageUp);
    See("Page Up");
    game.Story.FailNow(1);
    See("fails");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    See("again");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.PageUp);
    See("Page Up");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.PageUp);
    See("Page Up at the first point");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.PageDown);
    See("Page Down");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.PageDown);
    See("Page Down");
    game.Story.Leave();
    for (int i = 0; i < 3; i++) game.RunOneFrame();                           // the car shows again in the next picture
    Until(() => !game.Darkens && game.Cover == 0, "the end");
    lines.Add(QuestWorld(game) == before ? "left: all as before" : $"left: {QuestWorld(game)}, not {before}");
    return string.Join('\n', lines);
}

// A quest whose hour gets later along its drive: at the start of the drive, after some meters, at the place, begun at the point after the drive, and after its end.
static string QuestLater()
{
    var game = QuestGame();
    var (quest, lines) = (game.Story.Book.Played.Find(q => q.Quest.Name == "dusk")!, new List<string>());
    var doctor = StoryPlaces.Find(game.Region.Plan, "Alpha.Back at 100")!.Value;
    string Clock() => FormattableString.Invariant($"{(int)game.Day.Hour}:{(int)Math.Round(game.Day.Hour % 1 * 60):00}, clock {(game.Day.Stands ? "stands" : "goes")}");
    void Until(Func<bool> there, string what)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 20) throw new InvalidOperationException($"never came: {what}, after {string.Join('\n', lines)}");
    }
    game.PlayQuest(quest);
    Until(() => game.Story.Doing is { Drives: true } && !game.Darkens && game.Cover == 0 && game.WayOfQuest() != null, "the drive");
    game.RunOneFrame();
    lines.Add($"the drive begins: {Clock()}");
    var began = game.Car.InWorld;
    double first = game.Day.Hour;
    for (var since = System.Diagnostics.Stopwatch.StartNew(); System.Numerics.Vector2.Distance(game.Car.InWorld, began) < 10 && since.Elapsed.TotalSeconds < 20;) PressKey(game, Microsoft.Xna.Framework.Input.Keys.W, .2);
    double some = game.Day.Hour;
    lines.Add($"after some meters: {(some > first && some < 18 ? "later, and long before 18:20" : FormattableString.Invariant($"{some:0.00} after {first:0.00}"))}");
    for (var (since, at) = (System.Diagnostics.Stopwatch.StartNew(), began); System.Numerics.Vector2.Distance(game.Car.InWorld, at) > .001f && since.Elapsed.TotalSeconds < 20;) { at = game.Car.InWorld; for (int i = 0; i < 10; i++) game.RunOneFrame(); }
    some = game.Day.Hour;
    for (int i = 0; i < 60; i++) game.RunOneFrame();
    lines.Add($"while the car stands: {(Math.Abs(game.Day.Hour - some) < .001 && some < 18 ? "the same hour" : FormattableString.Invariant($"{game.Day.Hour:0.00} after {some:0.00}"))}");
    game.Put(doctor, 0, "test");
    Until(() => game.StoryView.Talks, "the arrival");
    lines.Add($"arrived: {Clock()}");
    game.Story.Leave();
    for (int i = 0; i < 3; i++) game.RunOneFrame();
    game.PlayQuest(quest, "arrive");
    Until(() => !game.Story.Passes && game.StoryView.Talks, "the point after the drive");
    lines.Add($"begun after the drive: {Clock()}");
    game.StoryView.Finish();
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    Until(() => game.Story.Playing == null && !game.Darkens && game.Cover == 0, "the end");
    lines.Add($"after the end: {Clock()}");
    return string.Join('\n', lines);
}

// A run that ends as the runs of the tests may: the car was put down by the row of a quest that never ended, its engine off, it has a dent, and it is in a shop whose hint showed.
// The next run takes the game that all share, and looks before its first frame.
static string QuestAfter()
{
    var game = QuestGame();
    void Until(Func<bool> there) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !there() && since.Elapsed.TotalSeconds < 20; ) game.RunOneFrame(); }
    game.Seat("", game.Story.Book.Spots.Single(s => s.Opens == "paint_shop").Place);
    Until(() => game.Off && !game.Jumps && game.StoryView.Seen.Contains("hint"));
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 14, 9, 9));
    Until(() => game.Condition < 100);
    string left = $"left: damage {(game.DamagePercent > 0 ? "some" : "none")}, engine {(game.Off ? "off" : "on")}, {game.StoryView.Seen}";
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
    string Shop() => game.PaintMenu.Open ? "in the shop" : "outside";
    left += ", " + Shop();
    var next = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)) { Traffic = true });
    return $"{left}\nthe next run: {QuestWorld(next)}, {Shop()}; {next.StoryView.Seen}".TrimEnd(' ', ';');
}

// Leaves the quest at each kind of row, in turn from the window of Esc and with a restart. Says what is not as before.
static string QuestLeft()
{
    var game = QuestGame();
    var (quest, before, lines) = (game.Story.Book.Played[0], QuestWorld(game), new List<string>());
    bool restart = false;
    foreach (int row in new[] { 1, 9, 10, 11, 15, 16, 21, 23, 24, 25 })
    {
        restart = !restart;
        game.PlayQuest(quest);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Row < row && since.Elapsed.TotalSeconds < 20; game.RunOneFrame())
            if (game.StoryView.Talks) { game.StoryView.Finish(); game.StoryView.Press(); }
            else if (game.Story.Doing is { Drives: true }) game.Put(StoryPlaces.Find(game.Region.Plan, "Alpha.Back at 100")!.Value, 0);
        if (game.Story.Row < row) lines.Add($"row {row} never came");
        game.Pause.Show(true);
        for (int i = 0; i < 8 && !game.Pause.Seen.Contains(restart ? "Restart" : "Leave the story"); i++) PressKey(game, Microsoft.Xna.Framework.Input.Keys.S);
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.Enter);
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 4 && (game.Darkens || game.Cover > 0 || since.Elapsed.TotalSeconds < .1);) game.RunOneFrame();
        if (QuestWorld(game) is var now && now != before || game.Cover > 0 || game.Story.Playing != null || game.StoryView.Talks || game.Story.Current != null) lines.Add($"row {row}, {(restart ? "restart" : "left")}: {now}, not {before}; {game.StoryView.Seen}");
    }
    return lines.Count == 0 ? "all as before" : string.Join('\n', lines);
}

// The row "repair" of a quest with the real keys: the shop's screen says that the repair is free, one repair costs nothing and the next has its price,
// and a quest that is left closes the shop. Then the shop's own spot, which charges. name: the quest. With a folder it saves pictures.
static string QuestRepair(string name, string[] folder)
{
    var game = QuestGame();
    var lines = new List<string>();
    var quest = game.Story.Book.Played.Find(q => q.Quest.Name == name)!;
    var (enter, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.Escape);
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    void Until(Func<bool> there, string what)
    {
        for (var since = System.Diagnostics.Stopwatch.StartNew(); !there(); game.RunOneFrame()) if (since.Elapsed.TotalSeconds > 30) throw new InvalidOperationException($"never came: {what}, after {string.Join('\n', lines)}");
    }
    void See(string what)
    {
        lines.Add($"{what}: {(game.BillMenu.Open ? game.BillMenu.Seen : "outside; " + game.StoryView.Seen)}; money {game.Purse.Money}, damage {game.DamagePercent}, {(game.Story.Playing == null ? "no quest" : $"row {game.Story.Row}")}");
        if (folder.Length == 0) return;
        Frames(3);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{what}.png"));
    }
    void Hit()
    {
        float was = game.Condition;
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9));
        Until(() => game.Condition != was, "the damage");
        Frames(3);
    }
    // to its first line, which is the mechanic's: the car that stands there is hit, since the row "car" puts down a whole one
    void ToShop(string what)
    {
        game.PlayQuest(quest);
        Until(() => game.StoryView.Talks, "the first line");
        Hit();
        game.StoryView.Finish();
        game.StoryView.Press();
        Until(() => game.BillMenu.Open, "the shop");
        See(what);
    }

    ToShop("in the quest");
    PressKey(game, enter);
    See("repaired");
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 20, 9, 9));       // playing together, a car can be hit in there
    Frames(30);
    PressKey(game, enter);
    See("repaired again");
    PressKey(game, escape);
    Until(() => !game.BillMenu.Open && (game.StoryView.Talks || game.Story.Playing == null), "the row after the shop");
    game.StoryView.Finish();
    See("the shop is left");
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Story.Playing != null && since.Elapsed.TotalSeconds < 30; game.RunOneFrame())
        if (game.StoryView.Talks) { game.StoryView.Finish(); game.StoryView.Press(); }

    ToShop("in the quest again");
    game.Story.Leave();
    Frames(5);
    See("the quest is left");
    var spot = game.Story.Book.Spots.First(p => p.Opens == "repair_shop" && (game.Story.Book.Spots.Count(s => s.Opens == "repair_shop") == 1 || System.Numerics.Vector2.Distance(p.Place, game.Car.InWorld) < 30));
    game.Put(spot.Place, 0, "place");
    Frames(90);
    See("at the spot");
    PressKey(game, enter);
    See("the spot's shop");
    PressKey(game, escape);
    game.Repair();
    return string.Join('\n', lines);
}

// A delivery with the real keys: the car stops where the first talk begins, takes the package, drives, changes, crashes, and hands it over. Says how high the drawn body is and
// how many triangles it has. With a folder it saves pictures, and with "short" it only drives off.
static string Package(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var (lines, enter) = (new List<string>(), Microsoft.Xna.Framework.Input.Keys.Enter);
    CelModel Drawn() => game.Scene.Cars[game.Driven].Body.Model;
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    bool Until(Func<bool> so) { for (var since = System.Diagnostics.Stopwatch.StartNew(); !so() && since.Elapsed.TotalSeconds < 30; Thread.Sleep(1)) Frames(1); return so(); }
    void See(string name)
    {
        Frames(1);
        lines.Add(FormattableString.Invariant($"{name}: {Path.GetFileNameWithoutExtension(game.Values.Body)}, high {Drawn().Box.Max.Z:0.00}, triangles {Drawn().Triangles}, condition {game.Condition:0}, carries {game.Story.Carries}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Talk() { for (int i = 0; i < 60 && game.Story.Talk != null; i++) { PressKey(game, enter); Frames(1); } }
    var from = game.Story.Book.Spots.First(s => s.Asks && s.Talk != null);
    var to = game.Story.Book.Quests[0].Steps[0].Place!.Value;

    game.Put(from.Place, MathF.PI / 2);
    Frames(90);
    int bare = Drawn().Triangles;
    See("before");
    PressKey(game, enter);
    Talk();
    Until(() => Drawn().Triangles > bare);
    See("taken");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.W, 2);
    See("driving");
    if (folder.Contains("short")) return string.Join('\n', lines);
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 14, 9, 9));
    Until(() => game.Condition < 100);
    See("dented");
    foreach (var other in new[] { "sports", "van", "kei" })
    {
        game.ChangeTo(other);
        int own = Drawn().Triangles;
        if (other == "van") See("van_empty");
        Until(() => Drawn().Triangles > own || other == "van");
        See(other == "kei" ? "back_to_it" : other);
    }
    int with = Drawn().Triangles;
    game.Put(to, 0, "test");                                             // which doesn't repair it
    Frames(30);
    Talk();
    Until(() => Drawn().Triangles != with);
    See("handed_over");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.F);
    See("mended");
    return string.Join('\n', lines);
}

static string PaintShop(string[] folder)
{
    City.Open();
    Blender.Export(City.ToExport(City.Build()));
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null, size: new(1280, 720)));
    game.ShowMap(false);
    game.Runs = new CityRuns(Array.Empty<string>());
    var (lines, menu) = (new List<string>(), game.PaintMenu);
    void Frames(int count) { for (int i = 0; i < count; i++) game.RunOneFrame(); }
    // with how many hundred pixels of the picture have the red of the small car, and the teal and the black of two looks
    void See(string name)
    {
        Frames(1);
        var pixels = CityCelTest.Capture.Pixels(game.GraphicsDevice);
        int Are(string material) => game.Scene.Palette[material] is var (a, b, c) ? pixels.Count(p => Near(p, a) || Near(p, b) || Near(p, c)) / 100 : 0;
        bool Near(Microsoft.Xna.Framework.Color p, Microsoft.Xna.Framework.Color m) => Math.Abs(p.R - m.R) < 3 && Math.Abs(p.G - m.G) < 3 && Math.Abs(p.B - m.B) < 3;          // the light rounds them
        lines.Add(FormattableString.Invariant($"{name}: {(menu.Open ? menu.Seen : "outside; " + game.StoryView.Seen)}; red {Are("red")}, teal {Are("teal")}, black {Are("black")}, at {game.Car.InWorld.X:0.0} {game.Car.InWorld.Y:0.0}, money {game.Purse.Money}, paused {game.Pause.Open}"));
        if (folder.Length == 0) return;
        Frames(2);
        CityCelTest.Capture.Save(game.GraphicsDevice, Path.Combine(folder[0], $"{lines.Count:00}_{name}.png"));
    }
    void Press(Microsoft.Xna.Framework.Input.Keys key, string name) { PressKey(game, key); See(name); }
    var (enter, d, s, a, escape) = (Microsoft.Xna.Framework.Input.Keys.Enter, Microsoft.Xna.Framework.Input.Keys.D, Microsoft.Xna.Framework.Input.Keys.S, Microsoft.Xna.Framework.Input.Keys.A, Microsoft.Xna.Framework.Input.Keys.Escape);

    var at = game.Story.Book.Spots.Single(p => p.Opens == "paint_shop").Place;
    game.Put(at, 0);
    Frames(90);
    See("circle");
    Press(enter, "open");
    PressKey(game, d);
    Press(d, "tried");
    Press(enter, "bought");
    Press(enter, "bought_again");
    Press(escape, "street");
    PressKey(game, enter);
    PressKey(game, a);
    PressKey(game, a);
    Press(enter, "first_again");
    PressKey(game, s);
    Press(enter, "back_to_it");
    game.Struck(new(new(0, .72f, .6f), new(0, -1, 0), 20, 9, 9));
    PressKey(game, d);
    Press(escape, "left_with_another_tried");
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == 100 && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 18, 9, 9));
    for (var (since, was) = (System.Diagnostics.Stopwatch.StartNew(), game.Condition); game.Condition == was && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
    See("dented");
    PressKey(game, enter);
    Press(d, "dented_tried");
    PressKey(game, escape);
    Frames(10);
    See("dented_left");
    game.Repair();                                                             // or it would not be painted
    PressKey(game, enter);
    var real = Gum.Forms.FormsUtilities.Cursor;
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var hand = (Mouse)(object)mouse;
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        var card = menu.Middle(5);
        hand.At = new(card.X, card.Y);
        Frames(2);
        See("mouse_over");
        foreach (var button in new[] { "PrimaryPush", "PrimaryClick", "" }) { hand.Button = button; Frames(1); }
        Frames(1);
        See("mouse_click");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
    PressKey(game, escape);
    Press(Microsoft.Xna.Framework.Input.Keys.G, "cars");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);

    // a hit while the shop is open, as from another player, then another look
    PressKey(game, enter);
    double unhurt = game.Condition;
    game.Struck(new(new(1.5f, -.3f, .6f), new(-1, 0, 0), 12, 9, 9));
    PressKey(game, a);
    Press(enter, "hit_inside");
    PressKey(game, escape);
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == unhurt && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
    lines.Add($"hit inside: {game.Condition < unhurt}");
    See("hit_inside_left");
    lines.Add($"first look: {string.Join(", ", new[] { 0, 1, 2 }.Select(p => game.FirstName(game.Driven, p)))}");
    // dented before the shop was ever open
    game.ChangeTo("sports");
    game.Put(at, 0);
    game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 12, 9, 9));
    for (var since = System.Diagnostics.Stopwatch.StartNew(); game.Condition == 100 && since.Elapsed.TotalSeconds < 60; Thread.Sleep(1)) Frames(1);
    Frames(2);
    PressKey(game, enter);
    See("dented_first");
    // where the car is in the picture of a look, and in the one from when it was whole
    string Shape(string? body, string? roof) => Drawn(game.Values, body, roof) is var p ? string.Concat(p.Select(c => c.PackedValue == p[0].PackedValue ? ' ' : '#')) : "";
    lines.Add($"dented pictures: {game.Condition < 100} {Shape(null, null) == Shape("teal", "white")}");
    PressKey(game, escape);

    // another car, whose pictures are made after it has left tire marks, at night in thick haze and rain
    game.ChangeTo("van");
    game.Haze.Set(Haze.At(2));
    game.Sky.Set(game.Sky.Now with { Rain = 1 });
    game.Day.Set(1);
    var way = folder.Length > 0 ? new System.Numerics.Vector2(1, 0) : new(0, 1);                   // along the street, in the city and in the tiny town
    game.Put(at - way * 14, MathF.Atan2(way.Y, way.X));
    for (int i = 0; i < 400 && (i < 50 || game.Car.Speed > .1f); i++) { game.Drive(new(System.Numerics.Vector2.Dot(at - game.Car.InWorld, way) > 7 ? 1 : -1, 0), 1 / 50f); if (i % 10 == 0) game.RunOneFrame(); }
    Frames(90);
    PressKey(game, enter);
    PressKey(game, d);
    Press(enter, "van");
    Microsoft.Xna.Framework.Color[] Drawn(CarPhysics.CarValues car, string? body, string? roof)
    {
        var picture = game.CarPictures[car, (body, roof)]!;
        var pixels = new Microsoft.Xna.Framework.Color[picture.Width * picture.Height];
        picture.GetData(pixels);
        return pixels;
    }
    string Clear(CarPhysics.CarValues car, string body, string roof)
    {
        var pixels = Drawn(car, body, roof);
        return $"{pixels.Count(p => p.A < 255)} pixels see-through, {pixels.Count(p => p.PackedValue != pixels[0].PackedValue) > 5000}";
    }
    lines.Add("pictures: " + string.Join("; ", new[] { ("wall_cream", "wood"), ("teal", "white"), ("black", "yellow"), ("blue", "white"), ("pink", "white") }.Select(l => Clear(game.Values, l.Item1, l.Item2))));
    PressKey(game, escape);
    Press(Microsoft.Xna.Framework.Input.Keys.G, "cars_after_van");
    PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);

    // in the shop, alone and then as the host of a game with others: does the city go on, and is the car hit there?
    game.Repair();
    PressKey(game, enter);
    foreach (string name in new[] { "alone", "together" })
    {
        if (name == "together") game.Begin(new Online.Host(new NoWire(), default, "Host"));
        var (clock, whole) = (game.Day.Hour, game.Condition);
        game.Struck(new(new(1.5f, .3f, .6f), new(-1, 0, 0), 18, 9, 9));
        for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < 10 && (since.Elapsed.TotalSeconds < .5 || name == "together" && game.Condition == whole); Thread.Sleep(1)) Frames(1);
        lines.Add($"in the shop {name}: open {menu.Open}, time goes on {game.Day.Hour != clock}, dented {game.Condition < whole}");
    }
    // another look while the shape after a hit is being worked out
    while (menu.Marked != 2) PressKey(game, d);
    See("before_choosing");
    game.Struck(new(new(1.5f, -.3f, .6f), new(-1, 0, 0), 12, 9, 9));
    Frames(1);
    PressKey(game, d);
    for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < .5; Thread.Sleep(1)) Frames(1);
    See("chosen_while_bending");
    ((ITogether)game).Leave();
    PressKey(game, escape);
    return string.Join('\n', lines);
}

// The mouse on the screen with the cars, which is open: "name: marked car, driven car, open". A click opens it again if it closed it.
static void MouseOnCars(CityGame game, List<string> lines, int count)
{
    var (menu, real) = (game.CarMenu, Gum.Forms.FormsUtilities.Cursor);
    var mouse = System.Reflection.DispatchProxy.Create<Gum.Wireframe.ICursor, Mouse>();
    var hand = (Mouse)(object)mouse;
    void Do(float x, float y, params string[] buttons)
    {
        hand.At = new(x, y);
        foreach (var button in buttons) { hand.Button = button; game.RunOneFrame(); }
        hand.Button = "";
        game.RunOneFrame();                                                     // a click counts in the next one
    }
    void See(string name)
    {
        while (game.Searches) game.RunOneFrame();
        lines.Add($"mouse, {name}: {menu.Chosen} {(game.Flies ? "plane" : game.Driven)} {game.CarsOpen}");
        if (!game.CarsOpen) PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
    }
    (float X, float Y) Middle(int car) => menu.Place(car) is var p ? ((p.Left + p.Right) / 2, (p.Top + p.Bottom) / 2) : default;
    string[] click = ["", "PrimaryPush", "PrimaryClick"];
    try
    {
        Gum.Forms.FormsUtilities.SetCursor(mouse);
        menu.Choose(0);
        var (x, y) = Middle(2);
        Do(x, y, "");
        See("over 2");
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.A);
        See("lies still, A");
        Do(x, menu.View.Top - 8, click);
        See("above the cards");
        Do(menu.Place(0).Right + 6, y, click);
        See("between two cards");
        Do(5, 5, click);
        See("outside");
        Do(x, y, click);
        See("click on 2");
        // down since before it was open, and let go on a card
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
        Do(Middle(1).X, y, "", "PrimaryPush", "PrimaryDown");
        hand.Button = "PrimaryDown";
        PressKey(game, Microsoft.Xna.Framework.Input.Keys.G);
        Do(Middle(1).X, y, "PrimaryDown", "PrimaryClick");
        See("held from before");
        if (count <= 8) return;
        // the third row, cut off by the view: where it shows and below that
        menu.Choose(0);
        game.RunOneFrame();
        float shows = (menu.Place(8).Top + menu.View.Bottom) / 2;
        Do(Middle(8).X, menu.View.Bottom + 6, click);
        See("below the view");
        Do(Middle(8).X, shows, "");
        See("over what shows of 8");
        Do(Middle(8).X, shows, click);
        See("click on what shows of 8");
        // scrolled to the end
        menu.Choose(count - 1);
        Do(Middle(9).X, Middle(9).Y, click);
        See("scrolled, click on 9");
        menu.Choose(count - 1);
        Do(Middle(5).X, Middle(5).Y, click);
        See("scrolled, click on 5");
        // the grid scrolls below a mouse that lies still
        menu.Choose(0);
        Do(Middle(1).X, Middle(1).Y, "");
        menu.Choose(count - 1);
        Do(hand.At.X, hand.At.Y, "", "");
        See("scrolled below it");
        // the scroll bar, let go over a card
        menu.Choose(0);
        game.RunOneFrame();
        var thumb = menu.Thumb!.Value;
        Do(thumb.X, thumb.Y, click);
        See("click on the bar");
        Do(thumb.X, thumb.Y, "", "PrimaryPush");
        hand.Button = "PrimaryDown";
        Do(Middle(2).X, thumb.Y + 1, "PrimaryDown", "PrimaryDown", "PrimaryClick");
        lines.Add($"mouse, bar let go over a card: {game.Driven} {game.CarsOpen}");
    }
    finally { Gum.Forms.FormsUtilities.SetCursor(real!); }
}

// A mouse for Gum, at first over the first row of the window of the pause.
public class Mouse : System.Reflection.DispatchProxy
{
    readonly Dictionary<string, object?> _set = new();
    public string Button = "";
    public int Wheel;
    public System.Numerics.Vector2 At = new(940, 320);
    System.Numerics.Vector2 _was, _by;                                          // since the last frame

    protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
    {
        var name = method!.Name[(method.Name.IndexOf('_') + 1)..];
        if (name == "Activity") (_by, _was) = (At - _was, At);
        if (name is "XChange" or "YChange") return Convert.ChangeType(name[0] == 'X' ? _by.X : _by.Y, method.ReturnType);
        if (name == "ScrollWheelChange") return Convert.ChangeType(Wheel, method.ReturnType);
        if (method.Name.StartsWith("set_")) _set[name] = args![0];
        if (_set.TryGetValue(name, out var value)) return value;
        if (name is "X" or "XRespectingGumZoomAndBounds") return Convert.ChangeType(At.X, method.ReturnType);
        if (name is "Y" or "YRespectingGumZoomAndBounds") return Convert.ChangeType(At.Y, method.ReturnType);
        if (method.ReturnType == typeof(bool)) return name == Button || name == "PrimaryDown" && Button == "PrimaryPush" || name == "PrimaryClickNoSlide" && Button == "PrimaryClick";
        return method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null;
    }
}

/// <summary>Looks at each picture before it is shown.</summary>
sealed class Seen(Microsoft.Xna.Framework.Game game, Action look) : Microsoft.Xna.Framework.DrawableGameComponent(game)
{
    public override void Draw(Microsoft.Xna.Framework.GameTime time) => look();
}

/// <summary>Level ground that gives white dust in a strip.</summary>
sealed class DustStrip(float from, float to) : Effects.ILeafWorld
{
    public CarPhysics.GroundPoint GroundAt(System.Numerics.Vector2 p, float below) => new(0, CarPhysics.Surface.Grass);
    public bool IsSolid(System.Numerics.Vector3 p) => false;
    public Effects.Loose LooseAt(System.Numerics.Vector2 p) => p.Y > from && p.Y < to ? new(1, 0xFFFFFFFF, 0xFFFFFFFF, false) : default;
    public void Crowns(System.Numerics.Vector2 around, float reach, List<Effects.Crown> into) { }
}

/// <summary>A clipboard that only the test has.</summary>
sealed class Board : TextCopy.IClipboard
{
    public volatile string Text = "";
    public string? GetText() => Text;
    public Task<string?> GetTextAsync(CancellationToken cancellation = default) => Task.FromResult<string?>(Text);
    public void SetText(string text) => Text = text;
    public Task SetTextAsync(string text, CancellationToken cancellation = default) { Text = text; return Task.CompletedTask; }
}

/// <summary>A game that somebody else hosts, on a thread of its own.</summary>
sealed class Hosted : IDisposable
{
    readonly Online.Host _host;
    readonly Thread _runs;
    volatile bool _ends;
    volatile string[] _names = [];
    /// <summary>Of all who have been there.</summary>
    public string[] Names => _names;

    /// <param name="also">In every step, with the time.</param>
    public Hosted(Online.Host host, Action<double>? also = null)
    {
        _host = host;
        _runs = new Thread(() =>
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); !_ends; Thread.Sleep(5))
            {
                host.Step(since.Elapsed.TotalSeconds);
                also?.Invoke(since.Elapsed.TotalSeconds);
                _names = [.. _names.Union(host.There.Select(p => p.Name))];
            }
        });
        _runs.Start();
    }

    public void Dispose()
    {
        _ends = true;
        _runs.Join();
        _host.Dispose();
    }
}

/// <summary>Tells whoever looks for games also of one that is full and of one of another version.</summary>
sealed class ThreeGames(Online.IWire wire) : Online.IWire
{
    public void Send(ReadOnlySpan<byte> packet, System.Net.SocketAddress to)
    {
        const int found = 7, id = 9, version = 17, players = 27, name = 30;
        wire.Send(packet, to);
        if (packet[0] != found) return;
        foreach (var (called, at, value) in new[] { ("Ben", players, (byte)Online.Party.Players), ("Christopher", version, (byte)1) })
        {
            byte[] other = [.. packet[..(name - 1)], (byte)called.Length, .. System.Text.Encoding.ASCII.GetBytes(called)];
            other[id] ^= (byte)called.Length;
            other[at] = value;
            wire.Send(other, to);
        }
    }
    public int Receive(Span<byte> packet, System.Net.SocketAddress from) => wire.Receive(packet, from);
    public void Dispose() => wire.Dispose();
}

/// <summary>Nobody else is there.</summary>
sealed class NoWire : Online.IWire
{
    public void Send(ReadOnlySpan<byte> packet, System.Net.SocketAddress to) { }
    public int Receive(Span<byte> packet, System.Net.SocketAddress from) => -1;
    public void Dispose() { }
}

/// <summary>A line between two players in this program. Locked: a player's sign of life (Online/Alive.cs) is sent from a thread of its own.</summary>
sealed class LineInMemory(Dictionary<System.Net.SocketAddress, Queue<(byte[] Bytes, System.Net.SocketAddress From)>> net, System.Net.SocketAddress own) : Online.IWire
{
    public void Send(ReadOnlySpan<byte> packet, System.Net.SocketAddress to)
    {
        lock (net)
        {
            if (!net.TryGetValue(to, out var there)) net[to] = there = [];
            there.Enqueue((packet.ToArray(), own));
        }
    }
    public int Receive(Span<byte> packet, System.Net.SocketAddress from)
    {
        (byte[] Bytes, System.Net.SocketAddress From) p;
        lock (net) if (!net.TryGetValue(own, out var here) || !here.TryDequeue(out p)) return -1;
        p.Bytes.CopyTo(packet);
        p.From.Buffer.Span[..from.Size].CopyTo(from.Buffer.Span);
        return p.Bytes.Length;
    }
    public void Dispose() { }
}
