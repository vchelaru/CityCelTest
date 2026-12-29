using System.Globalization;
using System.Numerics;
using System.Text;
using CarPhysics;

namespace CityCelTest;

/// <summary>A played session, read back from the file that SessionLog wrote. No graphics.</summary>
public sealed class Session
{
    /// <summary>Something other than driving, before the step with this number. Files: what the car or the city is made of from there on.</summary>
    public sealed record Event(int Step, string Text, List<(string Name, string Text)> Files)
    {
        public string Kind => Text.Split(' ')[0];
        public string? Value(string name) => Text.Split(' ').FirstOrDefault(w => w.StartsWith(name + "="))?[(name.Length + 1)..];
        public (Vector2 Position, float Heading, float Height) Place => Value("at")!.Split(',') is var at ? (new(Number(at[0]), Number(at[1])), Number(Value("heading")!), Number(Value("height") ?? "0")) : default;
    }

    public string Header { get; private set; } = "";
    public readonly List<SessionStep> Steps = new();
    public readonly List<Event> Events = new();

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
        return new(int.Parse(w[0], CultureInfo.InvariantCulture), new(input[0], input[1], input[2] is 1 or 3, input[2] >= 2), new(at[0], at[1]), at[2], Numbers(4)[0], Numbers(5)[0], Numbers(6)[0],
            new(new(v[0], v[1]), v[2], Numbers(8)[0], Numbers(9)[0], Numbers(10)[0]), (int)Numbers(11)[0],
            new(loads[0], loads[1], loads[2], loads[3]), new(wheels[0], wheels[1], wheels[2], wheels[3]), (On(on[0]), On(on[1]), On(on[2]), On(on[3])), origin,
            w.Length > 17 && Numbers(16) is var stands ? new(stands[0], stands[1]) : default, w.Length > 17 ? Numbers(17)[0] : float.NaN);      // see SessionStep.Same
    }

    /// <summary>Drives it again from the start with the physics of today, and gives every step that comes out. A car that was given other files or put somewhere is so again, at the same step.</summary>
    /// <param name="world">Makes the world of a city, from its text files.</param>
    public IEnumerable<SessionStep> Replay(Func<List<(string Name, string Text)>, IWorld> world)
    {
        Car? car = null;
        CarValues? values = null;
        Handling? handling = null;
        Traffic.Cars? traffic = null;
        int next = 0;
        foreach (var step in Steps)
        {
            for (; next < Events.Count && Events[next].Step <= step.Number; next++)
            {
                var e = Events[next];
                if (e.Kind == "car")
                {
                    (handling, values) = (Handling.Parse(e.Files[0].Text), CarValues.Parse(e.Files[1].Text));
                    if (car != null) (car.Handling, car.Values) = (handling, values);
                }
                else if (e.Kind == "city")
                {
                    var made = world(e.Files);
                    if (car == null) car = new Car(values!, made, handling!);
                    else car.World = made;
                }
                else if (e.Kind == "things") car!.Things = Things.Parse(e.Files[0].Text);
                else if (e.Kind == "traffic")
                {
                    // the traffic comes out as it was: all of it follows from the seed and from what the car does
                    if (car!.World is not World { Region: { } region } w) throw new InvalidDataException("the traffic needs a city");
                    traffic = new Traffic.Cars(new Traffic.RoadMap(region), Traffic.TrafficSettings.Parse(e.Files[0].Text), car.Things!) { World = w };
                    car.Stepped = c => traffic.Move(Traffic.Player.Of(c));
                }
                else if (e.Kind == "back")
                {
                    car!.Things!.Reset();
                    traffic?.Reset();
                }
                else if (e.Kind == "part") car!.Things!.Throw(Things.Thrown(e.Value));
                else if (e.Kind == "placed") car!.Place(e.Place.Position, e.Place.Heading, e.Place.Height);
            }
            car!.Advance(step.Input, Car.Step);
            yield return SessionStep.Of(step.Number, step.Input, car);
        }
    }
}
