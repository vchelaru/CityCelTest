using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Turn = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// Draws what moves on the railways around the car: the trains of the towns and those that run over the land, and the barriers and lit lamps of the level crossings. Without a railway there it
/// has nothing to draw.
/// </summary>
sealed class Trains(ToGraphics graphics, Palette palette) : IDisposable
{
    readonly record struct Post(IWarns Times, int Crossing, double X, double Y, float Height, Turn Turn, bool Signal)
    {
        public static Post Of(IWarns times, int crossing, Piece p, double x, double y, float height) => new(times, crossing, x, y, height, Turn.CreateFromAxisAngle(Flat3.UnitZ, MathHelper.ToRadians(p.Turn)), Catalog.Kind(p.Name) == "railsignal");
    }
    /// <summary>A car of a train and its place in the batch of its model. Line: over the land. Else Way: of a town that stands at X, Y.</summary>
    readonly record struct Seat(int Batch, int Copy, RailTimes? Line, int Train, Railway? Way, double X, double Y, float Rise, int Number);

    readonly Dictionary<string, CelModel> _models = new();
    Batch[] _batches = [];                   // of the cars, one for each model, then the barriers and the lamps
    readonly List<Seat> _seats = new();
    readonly List<Post> _posts = new();
    (double Seconds, Flat Origin) _shown;

    /// <summary>What is drawn from now on.</summary>
    public Batch[] Show(Around around)
    {
        _seats.Clear();
        _posts.Clear();
        var last = _shown;
        _shown = (double.NaN, default);
        var (models, count) = (new List<string>(), new List<int>());
        void Sit(string model, Seat seat)
        {
            int at = models.IndexOf(model);
            if (at < 0) { at = models.Count; models.Add(model); count.Add(0); }
            _seats.Add(seat with { Batch = at, Copy = count[at]++ });
        }
        foreach (var (_, built, _) in around.Regions)
        {
            for (int i = 0; i < built.Region.Hubs.Count; i++)
            {
                var (hub, town) = (built.Region.Plan.Hubs[i], built.Region.Hubs[i]);
                if (town.Railways.Count == 0 || !around.Towns.Contains(town)) continue;
                foreach (var way in town.Railways)
                {
                    // a railway of a town runs on level ground
                    if (way.Through == null) for (int n = 0; n < Timetable.Cars; n++) Sit(Railway.Moving[n == 0 ? 0 : 1], new(0, 0, null, 0, way, hub.X, hub.Y, (float)town.Rise, n));
                    foreach (var (crossing, p) in way.Posts)
                    {
                        double x = p.X + hub.X, y = p.Y + hub.Y;
                        float height = (float)town.Rise + (built.Region.Ground.IsLow(x, y) ? 0 : GroundMap.Curb);
                        _posts.Add(Post.Of(way.Warns, crossing, p, x, y, height));
                    }
                }
            }
            foreach (var rail in built.Region.Rails)
                for (int c = 0; c < rail.Crossings.Count; c++)
                    foreach (var p in rail.Crossings[c].Posts) _posts.Add(Post.Of(rail.Warns, c, p, p.X, p.Y, (float)p.Base!));
            foreach (var rail in built.Region.Rails)
                for (int t = 0; t < rail.Times?.Trains.Count; t++)
                    for (int n = 0; n < rail.Times.Trains[t].Kind.Cars.Length; n++) Sit(rail.Times.Trains[t].Kind.Cars[n].Model, new(0, 0, rail.Times, t, null, 0, 0, 0, n));
        }
        if (_seats.Count == 0 && _posts.Count == 0) return _batches = [];
        Batch Of(string model, int copies, bool shadow, Tinted tinted) => new(Model(model), Enumerable.Repeat(Blink.Dark, Math.Max(copies, 1)).ToArray(), shadow, moves: true) { Tinted = tinted };
        _batches = [.. models.Select((m, i) => Of(m, count[i], true, Tinted.City)), Of(Railway.Moving[2], _posts.Count, true, Tinted.City), Of(Railway.Moving[3], _posts.Count, false, Tinted.Lamp)];
        // or they would be gone until the next step
        if (last.Seconds > 0) Follow(last.Seconds, last.Origin);
        return _batches;
    }

    CelModel Model(string name)
    {
        if (_models.TryGetValue(name, out var known)) return known;
        string file = CityFiles.Model(name);
        return _models[name] = File.Exists(file) ? new(graphics, file, palette) : CityMesh.StandIn(graphics, palette, (float)TrainKind.All.SelectMany(k => k.Cars).First(c => c.Model == name).Half);
    }

    /// <summary>Everything where it is at that time of the drive.</summary>
    public void Follow(double seconds, Flat origin)
    {
        if (_batches.Length == 0 || _shown == (seconds, origin)) return;
        _shown = (seconds, origin);
        foreach (var s in _seats)
        {
            var copy = Blink.Dark;
            if (s.Line != null)
            {
                var c = s.Line.Car(s.Train, s.Number, seconds);
                copy = Copy.Turned(new((float)(c.X - origin.X), (float)(c.Y - origin.Y), (float)(c.Z + Railway.Stands)), Traffic.TrainBodies.Turn(c.WayX, c.WayY, c.WayZ), 0);
            }
            else if (s.Way!.Times.Car(s.Number, seconds) is { } c)
                copy = new(new Vector4((float)(c.X + s.X - origin.X), (float)(c.Y + s.Y - origin.Y), s.Rise + (float)Railway.Stands, MathF.Atan2((float)-c.WayY, (float)-c.WayX)));       // the nose of the model is at -X
            _batches[s.Batch].Move(s.Copy, copy, origin);
        }
        var (booms, lamps) = (_batches[^2], _batches[^1]);
        for (int i = 0; i < _posts.Count; i++)
        {
            var p = _posts[i];
            var now = p.Times.At(p.Crossing, seconds);
            var foot = new Flat3((float)(p.X - origin.X), (float)(p.Y - origin.Y), p.Height);
            // as art/japan.py has them: the hinge at the box, on the side that the driver sees. That of the signal swings to the right, and the other one to the left
            const float open = 1.5208f;
            var swing = (p.Signal ? Turn.Identity : Turn.CreateFromAxisAngle(Flat3.UnitZ, MathF.PI)) * Turn.CreateFromAxisAngle(Flat3.UnitY, open * (float)(p.Signal ? now.Left : now.Down));
            booms.Move(i, Copy.Turned(foot + Flat3.Transform(new(p.Signal ? .4f : -.02f, -.28f, 1.05f), p.Turn), p.Turn * swing, 0), origin);
            lamps.Move(i, p.Signal && now.Lit > 0 ? Copy.Turned(foot + Flat3.Transform(new(now.Lit == 1 ? -.34f : .34f, 0, 0), p.Turn), p.Turn, 0) : Blink.Dark, origin);
        }
    }

    /// <summary>For tests that compare two computers: the time that is drawn, and where each car over the land is drawn then.</summary>
    internal (double Seconds, (RailTimes Line, int Train, int Number, double X, double Y, double Z)[] Cars, CityGen.Warning[] Crossings) Drawn => (_shown.Seconds,
        [.. _seats.Where(s => s.Line != null).Select(s => (s.Line!, s.Train, s.Number, _batches[s.Batch].Places[s.Copy].Place)).Select(s => (s.Item1, s.Train, s.Number, s.Place.X + (double)_shown.Origin.X, s.Place.Y + (double)_shown.Origin.Y, (double)s.Place.Z))],
        [.. _posts.Select(p => p.Times.At(p.Crossing, _shown.Seconds))]);

    public void Dispose()
    {
        foreach (var m in _models.Values) m.Dispose();
    }
}
