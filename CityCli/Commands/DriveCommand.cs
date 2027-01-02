using System.Globalization;
using System.Numerics;
using System.Text;
using CarPhysics;
using CityCelTest;
using CityGen;
using Daylight;
using Traffic;

namespace CityCli.Commands;

/// <summary>Drives the car of the game without a person, and shows and tells what the drive was like. Each drive is a recording as the game makes them, and the game draws it.</summary>
static class DriveCommand
{
    const int Pictures = 9, Columns = 3;
    const float Stuck = 60;                                 // s that it stands before it gives up, longer than at any red light
    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    static int Steps(float seconds) => (int)MathF.Round(seconds / (float)Car.Step);

    public static (string, int) Run(string[] argv)
    {
        if (argv.Contains("--quick")) return Quick(new Arguments("drive", argv, 1, 50, "quick?", "car", "plan", "land", "draws?", "kinds"));
        var args = new Arguments("drive", argv, 0, 1, "from", "after", "hand", "speed", "for", "every", "hour", "car", "plan", "land", "draws?", "kinds");
        DrawList.Rows(args);
        float? Number(string option) => args.Get(option) is not { } text ? null
            : float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && v > 0 ? v : throw args.Wrong($"--{option} needs a number above 0, not '{text}'");
        float? speed = Number("speed") / 3.6f;
        float? most = Number("for"), every = Number("every");
        double? hour = args.Get("hour") is not { } h ? null : Day.Clock(h) ?? throw args.Wrong($"--hour needs a time such as 17:45, not '{h}'");
        var place = args.Positional.FirstOrDefault();
        if (place == null == (args.Get("hand") == null)) throw args.Wrong("say either where to drive or, with --hand, what to do");
        if (args.Get("hand") != null && (most ?? Number("speed")) != null) throw args.Wrong("--hand says how long and how fast itself");
        var hand = args.Get("hand") is { } moves ? moves.Split(',').Select(m => Move(m, args)).ToArray() : [];
        if (args.Get("after") != null && (args.Get("from") ?? args.Get("car")) != null) throw args.Wrong("--after goes on with the car and from the place of the earlier drive");

        City.Open(args.Get("plan"), args.Get("land"));
        var region = City.Build();
        Blender.Export(City.ToExport(region));
        var built = CityGame.Play(region);
        var texts = CityFiles.CityTexts();
        Vector2? goal = place == null ? null : Goal(region.Plan, place);
        var drives = Path.Combine(CityFiles.Root, "out", "drives");
        var before = args.Get("after") is { } after ? Session.Read(Earlier(drives, after)) : null;
        if (before != null && !before.Events.Find(e => e.Kind == "city")!.Files.SequenceEqual(texts.Select(t => (t.Name, t.Text.Replace("\r", ""))))) throw new CliError("the city has changed since that drive, so it can't go on. Begin a new one with --from");
        var start = before != null ? null : args.Get("from") is { } spot ? Spot.Read(spot, region)
            : new CityRuns.Shot("", "", CityGame.Start.Position.X, CityGame.Start.Position.Y, CityGame.Start.Heading * 180 / MathF.PI);
        if (start is { } s0 && (s0.Eye != null || s0.Map || s0.Click != null)) throw args.Wrong("--from needs a spot along a road, where the car can stand");

        var folder = Path.Combine(drives, Text($"{Numbers(drives).DefaultIfEmpty().Max() + 1}"));
        using var run = new DriveRun(folder, _ => new World(built));
        if (before != null)
        {
            if (!run.Begin(before)) throw new CliError("with the car or the traffic as they are in the code now, that drive goes another way, so it can't go on. Begin a new one with --from");
        }
        else
        {
            var car = "cars/" + (args.Get("car") ?? Handling.Parse(Read("handling.txt")).Car) + ".txt";
            if (!CityFiles.Cars().Contains(car)) throw args.Wrong($"there is no {car}. There are: {string.Join(", ", CityFiles.Cars().Select(Path.GetFileNameWithoutExtension))}");
            Begin(run, region, texts, start!, car);
        }
        Blow(run);

        // ---- the drive
        int from = run.Steps.Count;
        var (end, hits, waits, way) = Drive(run, new RoadMap(region), goal, speed, hand, most);
        run.Dispose();

        // ---- where nothing new came
        var world = new World(built);
        string dull = Sights(region, world).Report(run.Steps, from, region, Clock);

        // ---- the pictures
        int all = run.Steps.Count - from;
        var shown = (every is { } e ? Enumerable.Range(1, all).Where(i => i % Steps(e) == 0).Append(all) : Enumerable.Range(1, Pictures).Select(i => (int)((long)all * i / Pictures))).Where(i => i > 0).Distinct().Select(i => run.Steps[from + i - 1]).ToArray();
        var again = new CityRuns.Again(Session.Read(run.Path));
        bool same = true;
        var shots = shown.Select(s => new CityRuns.Shot(Text($"{s.Number * Car.Step:0000.0}s"), $"{Clock(s.Number)}  {Spot.Name(region, s.InWorld, s.Heading)}  {Kmh(s):0} km/h", 0, 0, 0, Stays: true, Talk: game =>
        {
            again.Go(game, s.Number - again.Step);
            // it may be up to a step behind
            same &= Vector2.Distance(game.Car.InWorld, s.InWorld) < .05f + s.Motion.Velocity.Length() * (float)Car.Step;
            return true;
        })).ToArray();
        // between them, what it takes to draw the way
        var counts = new List<(SessionStep At, int Draws, int Triangles)>();
        using var worst = args.Get("draws") == null ? null : new DrawList.Worst();
        var measured = run.Steps.Skip(from).Where((s, i) => s.Number % CityRuns.Every == 0 || i == all - 1).ToArray();
        var counted = measured.Select(s => new CityRuns.Shot("", "", 0, 0, 0, Stays: true, Talk: game =>
        {
            again.Go(game, s.Number - again.Step);
            game.Settle();
            return true;
        }, Drawn: r =>
        {
            counts.Add((s, r.DrawCalls, r.Triangles));
            worst?.Drawn(r, s.InWorld, s.Heading, () => $"at {Clock(s.Number)}, {Spot.Name(region, s.InWorld, s.Heading)}");
        }));
        var places = shots.Zip(shown).Concat(counted.Zip(measured)).OrderBy(p => p.Second.Number).Select(p => p.First).ToArray();
        var sheet = Path.Combine(folder, "sheet.png");
        CityGame.Take(new CityRuns(places, folder, hour) { Built = built, Traffic = true, Cell = i => Array.IndexOf(shots, places[i]), Sheet = new(sheet, Math.Min(Columns, shots.Length), shots.Length), Singles = true });

        var text = new StringBuilder($"{sheet}\n{run.Path}\n");
        text.Append(Report(run.Steps, from, end, region));
        text.Append(way);
        text.Append(Events(run.Steps, waits, hits, region));
        text.Append(Drawing(counts, region));
        text.Append(worst?.Text(region, "in the drive, with its traffic"));
        text.Append(dull);
        if (!same) text.Append("the pictures are NOT of this drive: in the game the car went another way\n");
        text.Append("pictures, each also as a file of its own:\n");
        foreach (var s in shots) text.Append($"  {s.Name}.png  {s.Label}\n");
        text.Append(Text($"go on from here: --after {Path.GetFileName(folder)}"));
        return (text.ToString(), 0);
    }

    static string Read(string file) => File.ReadAllText(Path.Combine(CityFiles.Root, file));

    /// <summary>A new drive of a car, a file in cars/, from where it stands in a picture. The world of the run is that of the region.</summary>
    static void Begin(DriveRun run, Region region, (string Name, string Text)[] texts, CityRuns.Shot start, string car)
    {
        var traffic = Read("traffic.txt");
        var things = Things.InGame(Playground.InCity, (float)(CityFiles.Land(texts)?.Town("Playground")?.Z ?? 0), TrafficSettings.Parse(traffic), global::Traffic.TrainBodies.For([region.Plan]));
        var at = new Vector2(start.X, start.Y);
        run.Begin([("handling.txt", Read("handling.txt")), (car, Read(car))], texts, things, traffic, at, start.Degrees * MathF.PI / 180, w => ((World)w).StreetAt(at));
    }

    /// <summary>With the wind of the game.</summary>
    static void Blow(DriveRun run)
    {
        var clouds = CloudPlan.Parse(Read("clouds.txt"));
        run.Blow(clouds.AtGround(clouds.Sky.Wind));
    }

    /// <summary>What a driver can see of a city.</summary>
    public static Dull Sights(Region region, World world)
    {
        var materials = new Palette(CityFiles.Materials);
        var highs = new Dictionary<string, float>();
        float High(string name) => highs.TryGetValue(name, out float high) ? high : highs[name] = new MeshFile(CityFiles.Model(name), materials).Box.Max.Z;
        return Dull.Of(region, p => world.GroundAt(p).Height, High);
    }

    /// <summary>Drives on to the goal, or without one with these inputs. End: how that went.</summary>
    static (string End, List<(int Step, Blow Blow)> Hits, List<(int From, int To, string Why)> Waits, string Way) Drive(DriveRun run, RoadMap map, Vector2? goal, float? speed, (float Seconds, float Steer, float Throttle, float? Speed)[] hand, float? most)
    {
        int from = run.Steps.Count;
        var hits = new List<(int Step, Blow Blow)>();
        run.Car.Struck = b => hits.Add((run.Steps.Count + 1, b));
        var driver = new Driver(map, run.Traffic, goal, speed, run.Car);
        var waits = new List<(int From, int To, string Why)>();
        string end = "", way = "";
        if (goal == null)
        {
            foreach (var m in hand)
                for (int i = Steps(m.Seconds); i > 0; i--) run.Go(new(m.Speed is { } hold ? driver.Pedals(run.Car, hold) : m.Throttle, m.Steer));
            end = "the inputs ended";
        }
        for (int stands = 0, ways = 0; end == "";)
        {
            run.Go(driver.Next(run.Car));
            // the roads that the way leads over, and again when it lays another one
            if (driver.Ways != ways && driver.Roads.Count > 0)
            {
                ways = driver.Ways;
                way += $"{(way == "" ? "the way" : "then")}: {string.Join(", ", driver.Roads.Select(r => $"{r.Road} {r.Meters} m"))}\n";
            }
            int now = run.Steps.Count;
            stands = run.Car.Latest.Speed < .3f ? stands + 1 : 0;
            if (stands > 120 && driver.Why != "")
                if (waits.Count > 0 && waits[^1].To == now - 1) waits[^1] = waits[^1] with { To = now };
                else waits.Add((now - 120, now, driver.Why));
            if (driver.Arrived) end = "arrived";
            else if (driver.Lost) end = "NOT arrived: no road leads there from here, the way that the car faces";
            else if (stands > Steps(Stuck)) end = Text($"NOT arrived: it stood for {Stuck} s and gave up, {driver.Left:0} m before the goal");
            else if (most is { } limit && now - from >= Steps(limit)) end = Text($"on its way, {driver.Left:0} m to go");
        }
        return (end, hits, waits, way);
    }

    const float Apart = 50;                                 // m between two places where the draws are counted
    const int Driving = 50;                                 // draws more in a real drive than where the car was only put, with its traffic and people: 45 to 62 on the five roads into Shinto
    const double Before = 500;                              // m of a road over the land that count for the town at its end

    /// <summary>
    /// Several drives without pictures: whether they arrive, what they hit, and about the most draws and triangles of a frame. A route is "<spot> -> <place>", or a town for all roads into it,
    /// each from Before in front of it.
    /// </summary>
    static (string, int) Quick(Arguments args)
    {
        DrawList.Rows(args);
        City.Open(args.Get("plan"), args.Get("land"));
        var region = City.Build();
        Blender.Export(City.ToExport(region));
        var built = CityGame.Play(region);
        var routes = new List<(string Name, CityRuns.Shot From, Vector2 To)>();
        foreach (var asked in args.Positional)
        {
            var ends = asked.Split("->", StringSplitOptions.TrimEntries);
            if (ends.Length == 2) routes.Add((asked, Spot.Read(ends[0], region), Goal(region.Plan, ends[1])));
            else if (ends.Length == 1 && region.Plan.Hubs.Find(h => h.Name == asked) is { } hub) routes.AddRange(RoadsInto(region, hub));
            else throw args.Wrong($"'{asked}': write a town, for all roads into it, or \"<spot> -> <place>\"");
        }
        if (routes.Find(r => r.From.Eye != null || r.From.Map || r.From.Click != null) is { Name: { } odd }) throw args.Wrong($"'{odd}': a drive begins at a spot along a road, where the car can stand");

        var text = new StringBuilder();
        bool right = true;
        using var worst = args.Get("draws") == null ? null : new DrawList.Worst();
        foreach (var d in Together(built, routes, args.Get("car"), worst: worst))
        {
            text.Append($"{d.Name}, drive {d.Number}: {d.End}, after {Clock(d.Steps.Count)}\n").Append(d.Way).Append(Events(d.Steps, d.End == "arrived" ? [] : d.Waits, d.Hits, region)).Append(Drawing(d.Counts, region, "about "));
            right &= d.Right;
        }
        text.Append(worst?.Text(region, "of all these drives, with the car put there and the traffic of that place"));
        return (text.ToString().TrimEnd('\n'), right ? 0 : 1);
    }

    /// <summary>All roads into a town, for Together: each from Before in front of it.</summary>
    static IEnumerable<(string Name, CityRuns.Shot From, Vector2 To)> RoadsInto(Region region, Plan hub) => region.Freeways.Where(f => f.Plan.From.Hub == hub || f.Plan.To.Hub == hub)
        .Select(f => ($"in by {f.Plan.Name}", Spot.Read(Text($"{f.Plan.Name} at {(f.Plan.To.Hub == hub ? Math.Max(f.Line.Length - Before, 10) : Math.Min(Before, f.Line.Length - 10)):0} toward {hub.Name}"), region), Goal(region.Plan, hub.Name)));

    /// <summary>For review: the drives into a town in a line each, and what went wrong on them.</summary>
    public static (string Text, List<Flaw> Wrong) Into(BuiltRegion built, Plan hub)
    {
        var region = built.Region;
        var (lines, wrong) = (new List<string>(), new List<Flaw>());
        foreach (var d in Together(built, [.. RoadsInto(region, hub)], null, 2 * Apart))
        {
            lines.Add(Text($"{d.Name}, drive {d.Number}: {d.End}, after {Clock(d.Steps.Count)}, {(d.Hits.Count == 0 ? "no hits" : $"{d.Hits.Count} HITS")}, at most about {d.Counts.Max(c => c.Draws)} draws and {d.Counts.Max(c => c.Triangles) / 1e6:0.0} M triangles"));
            var line = region.Freeways.First(f => d.Name == $"in by {f.Plan.Name}").Plan.Line;
            if (d.End != "arrived") wrong.Add(new(Bad.NotArrived, City.Text(new(line, $"the drive {d.Name}: {d.End}"))));
            foreach (var h in d.Hits) wrong.Add(new(Bad.Hit, City.Text(new(line, $"on the drive {d.Name}: {Hit(d.Steps, h, region)}")), h.Blow.Speed));
            if (d.Counts.Max(c => c.Triangles) > FrameTimer.MostTriangles || d.Counts.Max(c => c.Draws) > FrameTimer.MostDraws) wrong.Add(new(Bad.Draws, City.Text(new(line, $"on the drive {d.Name}: {Drawing(d.Counts, region, "about ").TrimEnd('\n').Replace("\n", ". ")}"))));
        }
        return (string.Join("\n", lines), wrong);
    }

    /// <summary>One of several drives. Counts: what it takes to draw its way.</summary>
    sealed record Driven(string Name, int Number, List<SessionStep> Steps, string End, List<(int Step, Blow Blow)> Hits, List<(int From, int To, string Why)> Waits, string Way, List<(SessionStep At, int Draws, int Triangles)> Counts)
    {
        public bool Right => End == "arrived" && Hits.Count == 0;
    }

    static IEnumerable<Driven> Together(BuiltRegion built, List<(string Name, CityRuns.Shot From, Vector2 To)> routes, string? with, float apart = Apart, DrawList.Worst? worst = null)
    {
        var region = built.Region;
        var texts = CityFiles.CityTexts();
        var drives = Path.Combine(CityFiles.Root, "out", "drives");
        int number = Numbers(drives).DefaultIfEmpty().Max();
        string car = "cars/" + (with ?? Handling.Parse(Read("handling.txt")).Car) + ".txt";
        var driven = new (DriveRun Run, string End, List<(int Step, Blow Blow)> Hits, List<(int From, int To, string Why)> Waits, string Way)[routes.Count];
        Parallel.For(0, routes.Count, i =>
        {
            var world = new World(built);
            using var run = new DriveRun(Path.Combine(drives, Text($"{number + 1 + i}")), _ => world);
            Begin(run, region, texts, routes[i].From, car);
            Blow(run);
            var (end, hits, waits, way) = Drive(run, new RoadMap(region), routes[i].To, null, [], null);
            driven[i] = (run, end, hits, waits, way);
        });

        var counts = Counted(driven.Select(d => d.Run.Steps), built, apart, worst);
        return driven.Select((d, i) => new Driven(routes[i].Name, number + 1 + i, d.Run.Steps, d.End, d.Hits, d.Waits, d.Way, counts[i]));
    }

    /// <summary>What it takes to draw the ways of these drives, with the car put to a place every apart meters and the traffic that the game has there then.</summary>
    static List<(SessionStep At, int Draws, int Triangles)>[] Counted(IEnumerable<List<SessionStep>> drives, BuiltRegion built, float apart, DrawList.Worst? worst)
    {
        var all = drives.Select(_ => new List<(SessionStep At, int Draws, int Triangles)>()).ToArray();
        var places = drives.Zip(all).SelectMany(d =>
        {
            var last = new Vector2(float.MaxValue);
            return d.First.Where(s =>
            {
                if (Vector2.Distance(s.InWorld, last) < apart) return false;
                last = s.InWorld;
                return true;
            }).Select(s => new CityRuns.Shot("", "", s.InWorld.X, s.InWorld.Y, s.Heading * 180 / MathF.PI, Height: s.Height, Drawn: r =>
            {
                d.Second.Add((s, r.DrawCalls + Driving, r.Triangles));
                worst?.Drawn(r, s.InWorld, s.Heading, () => Spot.Name(built.Region, s.InWorld, s.Heading));
            }));
        }).ToArray();
        CityGame.Take(new CityRuns(places, Path.Combine(CityFiles.Root, "out", "drives"), null) { Built = built, Traffic = true });
        return all;
    }

    static string Hit(List<SessionStep> steps, (int Step, Blow Blow) x, Region region) =>
        Text($"HIT at {Clock(x.Step)}, {x.Blow.Speed * 3.6f:0} km/h lost, {Spot.Name(region, steps[x.Step - 1].InWorld, steps[x.Step - 1].Heading)}, {Into(steps[x.Step - 1], x.Blow, region)}");

    /// <summary>What a car ran into: the piece of the city whose solid part is there, or else how large it is. Traffic is no piece.</summary>
    static string Into(SessionStep at, Blow blow, Region region)
    {
        var (sin, cos) = MathF.SinCos(at.Heading);
        double x = at.InWorld.X + blow.At.X * cos - blow.At.Y * sin, y = at.InWorld.Y + blow.At.X * sin + blow.At.Y * cos;
        string where = Text($"at {x:0.0},{y:0.0} of the land, on the car's {(blow.At.Y > 0 ? "left" : "right")} {(blow.At.X > 0 ? "front" : "back")}");
        return region.All.SelectMany(l => l.Pieces).FirstOrDefault(p => Math.Abs(p.X - x) < 30 && Math.Abs(p.Y - y) < 30 && p.Solids().Any(r => r.Grow(.3).Contains(x, y))) is { } piece
            ? $"into a {Catalog.Kind(piece.Name)} {where}" : Text($"into something {blow.Wide:0.0} m wide and {blow.High:0.0} m high, such as another car, {where}");
    }

    static string Events(List<SessionStep> steps, List<(int From, int To, string Why)> waits, List<(int Step, Blow Blow)> hits, Region region)
    {
        var text = new StringBuilder();
        foreach (var (a, b, why) in waits) text.Append(Text($"waited {(b - a) * Car.Step:0} s at {Clock(a)} for {why}, {Spot.Name(region, steps[a - 1].InWorld, steps[a - 1].Heading)}\n"));
        text.Append(hits.Count == 0 ? "no hits\n" : string.Concat(hits.Select(x => Hit(steps, x, region) + "\n")));
        return text.ToString();
    }

    /// <summary>Where the most is drawn, and whether that is more than a frame may have.</summary>
    static string Drawing(List<(SessionStep At, int Draws, int Triangles)> counts, Region region, string about = "")
    {
        string Place(SessionStep s) => $"at {Clock(s.Number)}, {Spot.Name(region, s.InWorld, s.Heading)}";
        var (draws, triangles) = (counts.MaxBy(c => c.Draws), counts.MaxBy(c => c.Triangles));
        return Text($"most draws: {about}{draws.Draws} {Place(draws.At)}\n") + Text($"most triangles: {about}{triangles.Triangles / 1e6:0.0} M {Place(triangles.At)}\n")
            + (draws.Draws <= FrameTimer.MostDraws && triangles.Triangles <= FrameTimer.MostTriangles ? "" : Text($"OVER THE BUDGET of {FrameTimer.MostDraws} draws and {FrameTimer.MostTriangles / 1e6:0} M triangles in a frame\n"));
    }

    static float Kmh(SessionStep s) => s.Motion.Velocity.Length() * 3.6f;
    static string Clock(int step) => (int)(step * Car.Step + 1e-6) is var t ? Text($"{t / 60}:{t % 60:00}") : "";

    static string Report(List<SessionStep> steps, int from, string end, Region region)
    {
        var now = steps.Skip(from).ToArray();
        var last = now[^1];
        const float degrees = 180 / MathF.PI;
        float meters = 0;
        for (int i = Math.Max(from, 1); i < steps.Count; i++) meters += steps[i - 1].To(steps[i]).Length();
        // the body over the ground that it stands on
        var leans = now.Select(s => (s.Roll - s.Stands.Y) * degrees).ToArray();
        var dips = now.Select(s => (s.Pitch - s.Stands.X) * degrees).ToArray();
        var rides = now.Select(s => (s.Height - (s.Wheels.X + s.Wheels.Y + s.Wheels.Z + s.Wheels.W) / 4) * 100).ToArray();
        var moving = now.Where(s => Kmh(s) > 1).Select(Kmh).DefaultIfEmpty().ToArray();
        return Text($"{end}, now at {Spot.Name(region, last.InWorld, last.Heading)} ({last.InWorld.X:0},{last.InWorld.Y:0}), {Kmh(last):0} km/h\n")
            + Text($"this stretch: {Clock(from)} to {Clock(steps.Count)}, {meters:0} m in {now.Length * Car.Step:0.0} s, of them {now.Count(s => Kmh(s) <= 1) * Car.Step:0} s standing\n")
            + Text($"speed while moving: {moving.Average():0} km/h on average, {moving.Max():0} at most\n")
            + Text($"the body on its springs: leaned up to {Math.Max(leans.Max(), 0):0.0} degrees to the right and {Math.Max(-leans.Min(), 0):0.0} to the left, nose down {Math.Max(dips.Max(), 0):0.0} and up {Math.Max(-dips.Min(), 0):0.0} degrees, bounced from {rides.Min():0.0} to {rides.Max():+0.0;-0.0} cm\n");
    }

    /// <summary>A place as talks/ names it, or a hub, or a landmark of it.</summary>
    static Vector2 Goal(RegionPlan plan, string text)
    {
        if (StoryPlaces.Find(plan, text) is { } known) return known;
        var w = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (w.Length is 1 or 2 && plan.Hubs.Find(h => h.Name == w[0]) is { } hub && hub.Roads.Count > 0)
        {
            Vector2 On(Road r, double u) => r.At(u, 0) is var (x, y) ? new((float)(x + hub.X), (float)(y + hub.Y)) : default;
            if (w.Length == 1)
            {
                // beside a crossing, not on it: only one of its turns leads over a place in there, and cars from elsewhere went around the block for it
                var (r, meets) = (hub.Roads[0], new Crossings(hub)[hub.Roads[0]]);
                double middle = (r.A + r.B) / 2;
                return On(r, Enumerable.Range(0, (int)(middle - r.A)).SelectMany(i => new[] { middle + i, middle - i }).Where(u => !meets.Exists(c => Math.Abs(c.U - u) < c.Edge + 5)).DefaultIfEmpty(middle).First());
            }
            if (hub.Landmarks.Find(l => l.Type == w[1]) is { } mark) return On(mark.Road, mark.At);
            throw new CliError($"{hub.Name} has no landmark '{w[1]}'. It has: {string.Join(", ", hub.Landmarks.Select(l => l.Type))}");
        }
        throw new CliError($"there is no place '{text}': write <hub>, <hub> <landmark>, <hub>.<road> at <position>, <hub> <x,y>, or <x,y> of the whole land. Hubs: {string.Join(", ", plan.Hubs.Where(h => h.Roads.Count > 0).Select(h => h.Name))}");
    }

    static (float Seconds, float Steer, float Throttle, float? Speed) Move(string text, Arguments args)
    {
        var w = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        float Number(int i) => i < w.Length && float.TryParse(w[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : throw Wrong();
        CliError Wrong() => args.Wrong($"'{text.Trim()}': write <seconds> [steer <-1 to 1>] [throttle <-1 to 1> | speed <km/h>]");
        var move = (Seconds: Number(0), Steer: 0f, Throttle: 0f, Speed: (float?)null);
        for (int i = 1; i < w.Length; i += 2)
            if (w[i] == "steer") move.Steer = Number(i + 1);
            else if (w[i] == "throttle") move.Throttle = Number(i + 1);
            else if (w[i] == "speed") move.Speed = Number(i + 1) / 3.6f;
            else throw Wrong();
        return move.Seconds > 0 ? move : throw Wrong();
    }

    static IEnumerable<int> Numbers(string drives) => !Directory.Exists(drives) ? [] : Directory.GetDirectories(drives).Select(d => int.TryParse(Path.GetFileName(d), out int n) ? n : 0);

    /// <summary>The recording of a drive, by its number, or "last".</summary>
    static string Earlier(string drives, string name) =>
        SessionLog.All(Path.Combine(drives, name == "last" ? Text($"{Numbers(drives).DefaultIfEmpty().Max()}") : name)).FirstOrDefault()?.FullName
            ?? throw new CliError($"there is no drive '{name}' in {drives}. Write its number, or last");
}
