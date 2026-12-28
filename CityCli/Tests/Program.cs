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
    try { (text, code) = order[1] == "press-H" ? (PressH(order[2], order[3]), 0) : order[1] == "between" ? (Between(order[2], order[3..]), 0) : Cli.Run(order[1..]); }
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
