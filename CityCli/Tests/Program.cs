using System.Text.Json;
using CityCelTest;
using CityCli;

// The game that all tests share, in a process of its own since graphics need the main thread. Folder.Draw starts it once.
// Every line that comes in is a folder and a command, and the answer is what the command prints and its exit code.
while (Console.ReadLine() is { } line)
{
    var order = JsonSerializer.Deserialize<string[]>(line)!;
    Directory.SetCurrentDirectory(order[0]);
    string text;
    int code;
    try { (text, code) = order[1] == "press-H" ? (PressH(order[2], order[3]), 0) : order[1] == "between" ? (Between(order[2], order[3..]), 0) : order[1] == "sheen" ? (Sheen(), 0) : order[1] == "open-map" ? (OpenMap(order[2]), 0) : order[1] == "playground-H" ? (PlaygroundH(), 0) : Cli.Run(order[1..]); }
    catch (Exception e) { (text, code) = (e is CliError ? e.Message : e.ToString(), 2); }
    Console.WriteLine(JsonSerializer.Serialize(new[] { text, code.ToString() }));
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

// Opens the map, changes city.txt to another file and loads it as H does while the map is open, and clicks at 960,310. Then opens the map while driving.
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
    game.ClickMap(game.OnMap(new(960, 310)));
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
    return FormattableString.Invariant($"sea on the map: {Sea(pictures[0])}, then {Sea(pictures[1])}\ncar at {landed.Position.X:0},{landed.Position.Y:0} speed {landed.Speed:0}\nmap open: {(Moved(true) == 0 ? "stands" : "drives")}, closed: {(Moved(false) == 0 ? "stands" : "drives")}");
}

// The rear window of the driven car, driving east and then west, and other cars while the driven car stands both ways behind the camera.
static string Sheen()
{
    City.Open();
    var region = City.Build();
    string[] others = { "car", "taxi", "truck" };
    for (int i = 0; i < 3; i++) region.Hubs[0].Sections[0].Pieces.Add(new(others[i], 160 + i * 5, 50, 0, 60));
    var pictures = new List<Microsoft.Xna.Framework.Color[]>();
    var shots = new[] { 0f, 180 }.SelectMany(way => new CityRuns.Shot[] { new("", "", 130, 47, way), new("", "", 110, 47, way, Eye: new(165, 41, 2), Target: new(165, 50, .8f)) });
    CityGame.Take(new CityRuns(shots, "out", 14, pictures.Add) { City = region, Picture = Path.Combine("out", "sheen.png") });
    const int wide = 1280;
    int[] White(Microsoft.Xna.Framework.Color[] picture, int left, int top, int right, int bottom) =>
        Enumerable.Range(0, picture.Length).Where(i => i % wide >= left && i % wide < right && i / wide >= top && i / wide < bottom && picture[i] == Microsoft.Xna.Framework.Color.White).ToArray();
    int[] east = White(pictures[0], 520, 425, 760, 520), west = White(pictures[2], 520, 425, 760, 520);
    return string.Join('\n', east.Length, west.Length, (int)(west.Average(i => i % wide) - east.Average(i => i % wide)), White(pictures[1], 0, 200, wide, 720).Length,
        pictures[1].Zip(pictures[3]).Count(p => p.First != p.Second));
}

// Clicks on the playground on the map. Then drives onto a ramp and onto the bridge there, and each time loads the city as H does and drives on a little.
static string PlaygroundH()
{
    City.Open();
    var game = CityGame.Take(new CityRuns(new[] { new CityRuns.Shot("", "", 0, 0, 0, Map: true) }, "out", null));
    var at = Playground.InCity;
    game.ClickMap(game.OnMap(at + new System.Numerics.Vector2(100, 20)));
    var landed = game.Car;
    var lines = new List<string> { FormattableString.Invariant($"car at {landed.Position.X - at.X:0.#},{landed.Position.Y - at.Y:0.#} heading {landed.Heading:0.#}") };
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
