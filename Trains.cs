using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Turn = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>Draws what moves on the railways of the towns around the car: the trains, and the barriers and lit lamps of the level crossings. Without a railway there it has nothing to draw.</summary>
sealed class Trains(ToGraphics graphics, Palette palette) : IDisposable
{
    readonly record struct Post(Timetable Times, int Crossing, double X, double Y, float Height, Turn Turn, bool Signal);

    CelModel[]? _models;
    Batch[] _batches = [];                   // of Railway.Moving
    readonly List<(Railway Way, double X, double Y, float Rise)> _ways = new();
    readonly List<Post> _posts = new();
    (double Seconds, Flat Origin) _shown;

    /// <summary>What is drawn from now on.</summary>
    public Batch[] Show(Around around)
    {
        _ways.Clear();
        _posts.Clear();
        _shown = (double.NaN, default);
        foreach (var (_, built, _) in around.Regions)
            for (int i = 0; i < built.Region.Hubs.Count; i++)
            {
                var (hub, town) = (built.Region.Plan.Hubs[i], built.Region.Hubs[i]);
                if (town.Railways.Count == 0 || !around.Towns.Contains(town)) continue;
                foreach (var way in town.Railways)
                {
                    _ways.Add((way, hub.X, hub.Y, (float)town.Rise));       // a railway runs on level ground
                    foreach (var (crossing, p) in way.Posts)
                    {
                        double x = p.X + hub.X, y = p.Y + hub.Y;
                        float height = (float)town.Rise + (built.Region.Ground.IsLow(x, y) ? 0 : GroundMap.Curb);
                        _posts.Add(new(way.Times, crossing, x, y, height, Turn.CreateFromAxisAngle(Flat3.UnitZ, MathHelper.ToRadians(p.Turn)), Catalog.Kind(p.Name) == "railsignal"));
                    }
                }
            }
        if (_ways.Count == 0) return _batches = [];
        _models ??= Array.ConvertAll(Railway.Moving, n => new CelModel(graphics, CityFiles.Model(n), palette));
        int[] count = [_ways.Count, _ways.Count * (Timetable.Cars - 1), _posts.Count, _posts.Count];
        return _batches = _models.Zip(count).Where(m => m.Second > 0).Select((m, i) => new Batch(m.First, Enumerable.Repeat(Blink.Dark, m.Second).ToArray(), i < 3, moves: true) { Tinted = i < 3 ? Tinted.City : Tinted.Lamp }).ToArray();
    }

    /// <summary>Everything where it is at that time of the drive.</summary>
    public void Follow(double seconds, Flat origin)
    {
        if (_batches.Length == 0 || _shown == (seconds, origin)) return;
        _shown = (seconds, origin);
        for (int w = 0; w < _ways.Count; w++)
        {
            var (way, hubX, hubY, rise) = _ways[w];
            for (int i = 0; i < Timetable.Cars; i++)
            {
                var copy = Blink.Dark;
                if (way.Times.Car(i, seconds) is { } c)
                {
                    // the nose of the model is at -X
                    copy = new(new Vector4((float)(c.X + hubX - origin.X), (float)(c.Y + hubY - origin.Y), rise + (float)Railway.Stands, MathF.Atan2((float)-c.WayY, (float)-c.WayX)));
                }
                if (i == 0) _batches[0].Move(w, copy, origin);
                else _batches[1].Move(w * (Timetable.Cars - 1) + i - 1, copy, origin);
            }
        }
        for (int i = 0; i < _posts.Count; i++)
        {
            var p = _posts[i];
            var now = p.Times.At(p.Crossing, seconds);
            var foot = new Flat3((float)(p.X - origin.X), (float)(p.Y - origin.Y), p.Height);
            // as art/japan.py has them: the hinge at the box, on the side that the driver sees. That of the signal swings to the right, and the other one to the left
            const float open = 1.5208f;
            var swing = (p.Signal ? Turn.Identity : Turn.CreateFromAxisAngle(Flat3.UnitZ, MathF.PI)) * Turn.CreateFromAxisAngle(Flat3.UnitY, open * (float)now.Down);
            _batches[2].Move(i, Copy.Turned(foot + Flat3.Transform(new(p.Signal ? .4f : -.02f, -.28f, 1.05f), p.Turn), p.Turn * swing, 0), origin);
            _batches[3].Move(i, p.Signal && now.Lit > 0 ? Copy.Turned(foot + Flat3.Transform(new(now.Lit == 1 ? -.34f : .34f, 0, 0), p.Turn), p.Turn, 0) : Blink.Dark, origin);
        }
    }

    public void Dispose()
    {
        foreach (var m in _models ?? []) m.Dispose();
    }
}
