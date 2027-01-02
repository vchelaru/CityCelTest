using System.Globalization;
using System.Numerics;
using System.Text;
using CarPhysics;
using Traffic;

namespace CityCelTest;

/// <summary>A played session, read back from the file that SessionLog wrote. No graphics.</summary>
public sealed class Session
{
    /// <summary>Something other than driving, before the step with this number. Files: what the car or the city is made of from there on.</summary>
    public sealed record Event(int Step, string Text, List<(string Name, string Text)> Files)
    {
        public string Kind => Text.Split(' ')[0];
        public string? Value(string name) => Text.Split(' ').FirstOrDefault(w => w.StartsWith(name + "="))?[(name.Length + 1)..];
        public Vector2 Wind => Value("blows")!.Split(',') is var to ? new(Number(to[0]), Number(to[1])) : default;
        public double Liters => double.Parse(Value("liters")!, CultureInfo.InvariantCulture);
        public (Vector2 Position, float Heading, float Height) Place => Value("at")!.Split(',') is var at ? (new(Number(at[0]), Number(at[1])), Number(Value("heading")!), Number(Value("height") ?? "0")) : default;
    }

    public string Header { get; private set; } = "";
    public readonly List<SessionStep> Steps = new();
    public readonly List<Event> Events = new();
    /// <summary>The lines of the plane, one for each step that it flew.</summary>
    public readonly List<string> Flown = new();

    static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>Also while the game still writes it: a last line that isn't whole yet is left out.</summary>
    public static Session Read(string path)
    {
        using var file = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
        var text = file.ReadToEnd();
        var session = new Session();
        List<string>? content = null;
        string name = "";
        void EndFile()
        {
            if (content != null) session.Events[^1].Files.Add((name, string.Join('\n', content)));
            content = null;
        }
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length - 1; i++)
        {
            var line = lines[i];
            if (line.StartsWith("| ")) { content!.Add(line[2..]); continue; }
            EndFile();
            if (line.StartsWith('#') || line == "") continue;
            if (line.StartsWith("> ")) (name, content) = (line[2..], new());
            else if (line.StartsWith("start=")) session.Header = line;
            else if (line.Split(' ', 3) is [_, "~", _]) session.Flown.Add(line);
            else if (line.Split(' ', 3) is [var n, "!", var what]) session.Events.Add(new(int.Parse(n, CultureInfo.InvariantCulture), what, new()));
            else
                try { session.Steps.Add(ReadStep(line)); }
                catch (Exception e) when (e is FormatException or IndexOutOfRangeException) { throw new FormatException($"{path}:{i + 1}: this is no step of a recording: {line}"); }
        }
        EndFile();
        return session;
    }

    static SessionStep ReadStep(string line)
    {
        var w = line.Split(' ');
        float[] Numbers(int i) => Array.ConvertAll(w[i][(w[i].IndexOf('=') + 1)..].Split(','), Number);
        static Surface On(char c) => c == 'r' ? Surface.Road : c == 's' ? Surface.Sidewalk : Surface.Grass;
        float[] input = Numbers(2), at = Numbers(3), v = Numbers(7), loads = Numbers(12), wheels = Numbers(13);
        var on = w[14][3..];
        var origin = w.Length > 15 && Numbers(15) is var o ? new Vector2(o[0], o[1]) : default;            // the first recordings had none
        return new(int.Parse(w[0], CultureInfo.InvariantCulture), new(input[0], input[1], ((int)input[2] & 1) != 0, ((int)input[2] & 2) != 0, ((int)input[2] & 4) != 0), new(at[0], at[1]), at[2], Numbers(4)[0], Numbers(5)[0], Numbers(6)[0],
            new(new(v[0], v[1]), v[2], Numbers(8)[0], Numbers(9)[0], Numbers(10)[0]), (int)Numbers(11)[0],
            new(loads[0], loads[1], loads[2], loads[3]), new(wheels[0], wheels[1], wheels[2], wheels[3]), (On(on[0]), On(on[1]), On(on[2]), On(on[3])), origin,
            w.Length > 17 && Numbers(16) is var stands ? new(stands[0], stands[1]) : default, w.Length > 17 ? Numbers(17)[0] : float.NaN);      // see SessionStep.Same
    }

    /// <summary>Drives it again from the start with the physics of today, and gives every step that comes out. A car that was given other files or put somewhere is so again, at the same step.</summary>
    /// <param name="world">Makes the world of a city, from its text files.</param>
    public IEnumerable<SessionStep> Replay(Func<List<(string Name, string Text)>, IWorld> world)
    {
        var driven = new Driven(world);
        int next = 0;
        foreach (var step in Steps)
        {
            for (; next < Events.Count && Events[next].Step <= step.Number; next++) driven.Take(Events[next]);
            driven.Car.Advance(step.Input, Car.Step);
            yield return SessionStep.Of(step.Number, step.Input, driven.Car);
        }
    }
}

/// <summary>The car of a recording and what is around it, made from the events. No graphics.</summary>
/// <param name="world">Makes the world of a city, from its text files.</param>
public sealed class Driven(Func<List<(string Name, string Text)>, IWorld> world)
{
    Car? _car;
    CarValues? _values;
    Handling? _handling;
    public Car Car => _car!;
    public global::Traffic.Cars? Traffic { get; private set; }
    TrainBodies? _trains;
    long _stepped;                                          // since the things began

    void Rails() => _trains?.Use(Car.World is World { Region: { } region } ? TrainBodies.Of(region) : []);

    void Stepped(Car car)
    {
        Traffic?.Move(global::Traffic.Player.Of(car));
        _stepped++;
        _trains!.Move(Traffic?.Seconds ?? _stepped * Car.Step, car.Latest.InWorld.X, car.Latest.InWorld.Y);
    }

    public void Take(Session.Event e)
    {
        if (e.Kind == "car")
        {
            (_handling, _values) = (Handling.Parse(e.Files[0].Text), CarValues.Parse(e.Files[1].Text));
            if (_car != null) (_car.Handling, _car.Values) = (_handling, _values);
        }
        else if (e.Kind == "city")
        {
            var made = world(e.Files);
            if (_car == null) _car = new Car(_values!, made, _handling!);
            else _car.World = made;
            Rails();
        }
        else if (e.Kind == "things")
        {
            Car.Things = Things.Parse(e.Files[0].Text);
            (_trains, _stepped, Traffic) = (new(Car.Things), 0, null);
            Rails();
            Car.Stepped = Stepped;
        }
        else if (e.Kind == "traffic")
        {
            // the traffic comes out as it was: all of it follows from the seed and from what the car does
            if (Car.World is not World { Region: { } region } w) throw new InvalidDataException("the traffic needs a city");
            Traffic = new global::Traffic.Cars(new global::Traffic.RoadMap(region), global::Traffic.TrafficSettings.Parse(e.Files[0].Text), Car.Things!) { World = w };
        }
        else if (e.Kind == "back")
        {
            Car.Things!.Reset();
            Traffic?.Reset();
            _stepped = 0;
        }
        else if (e.Kind == "streets") { if (Traffic != null) Traffic.None = e.Value("empty") == "1"; }
        else if (e.Kind == "part") Car.Things!.Throw(Things.Thrown(e.Value));
        else if (e.Kind == "wreck" && Traffic != null) Traffic.All[int.Parse(e.Value("car")!, CultureInfo.InvariantCulture)].Wrecked = e.Value("is") == "1";
        else if (e.Kind == "wind") Car.Wind = e.Wind;
        else if (e.Kind == "gas") Car.Tank = new(e.Liters);
        else if (e.Kind == "placed") Car.Place(e.Place.Position, e.Place.Heading, e.Place.Height);
    }
}
