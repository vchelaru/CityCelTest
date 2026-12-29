using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;
using Traffic;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>The traffic in the game: its bodies are among the things that the car can push, and here are its wheels and the lights that it stops at.</summary>
public sealed partial class CityGame
{
    TrafficSettings _trafficSettings = null!;
    Cars? _traffic;                          // null: without traffic, as in the pictures of citycli
    TrafficLights? _lights;

    internal Cars? Cars => _traffic;

    /// <summary>Everything that moves by itself or when it is pushed, and what it began with, for the recording.</summary>
    Movables? NewThings()
    {
        _trafficSettings = Load("traffic.txt", TrafficSettings.Parse) ?? _trafficSettings ?? throw new FormatException(_problem);
        if (OnLand is not { } land) return null;
        var things = Things.InCity(land.At).Concat(_runs.Traffic ? Traffic.Cars.Bodies(_trafficSettings) : []).ToArray();
        return new Movables(things, Things.Kinds);
    }

    /// <summary>In the region that is played now, with the things that the car has.</summary>
    void NewTraffic()
    {
        (_traffic, _lights) = (null, null);
        if (_car.Things is not { } things) return;
        Session?.Uses("things", new[] { ("things.txt", Things.ToText(Enumerable.Range(0, things.Count).Select(things.Begins))) });
        if (!_runs.Traffic || _trafficSettings.Cars < 1) return;
        var source = _source;
        var roads = new RoadMap(source.Regions, async i => (await source.Ask(i)).Region);
        _traffic = new Cars(roads, _trafficSettings, things) { World = _world };
        _lights = new TrafficLights(_scene, _traffic);
        Session?.Uses("traffic", new[] { ("traffic.txt", _texts["traffic.txt"]) });
    }

    /// <summary>The wheels, where the bodies are drawn, and the lights near the car.</summary>
    void DrawTraffic()
    {
        if (_traffic is not { } traffic || _scene.TrafficWheels is not { } wheels) return;
        for (int n = 0; n < traffic.All.Count; n++)
        {
            var c = traffic.All[n];
            var (at, turn) = _car.Things!.Place(c.Body, _origin, _car.Share);
            float rolled = (c.Rolled - c.Speed * (float)CarPhysics.Car.Step * (1 - _car.Share)) / CarKind.WheelRadius;
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var hub = at + Flat3.Transform(new(front ? c.Kind.Front : c.Kind.Rear, (i & 1) == 0 ? c.Kind.Track : -c.Kind.Track, CarKind.WheelRadius), turn);
                var own = turn * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitZ, front ? c.Steer : 0) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitY, rolled % MathF.Tau);
                wheels.Move(c.Number * 4 + i, Turned(hub, own, 0), _origin);
            }
            int kind = Array.IndexOf(CarKind.All, c.Kind), lit = traffic.Lit(c) ? c.Signal : 0;
            for (int side = -1; side < 2; side += 2) _scene.Blinkers[Blink.Of(kind, side)].Move(c.Number, side == lit ? Turned(at, turn, 0) : Blink.Dark, _origin);
        }
        _lights!.Follow();
    }

    /// <summary>A copy that is turned in any way.</summary>
    static Copy Turned(Flat3 at, System.Numerics.Quaternion turn, float paint)
    {
        Flat3 x = Flat3.Transform(Flat3.UnitX, turn), y = Flat3.Transform(Flat3.UnitY, turn), z = Flat3.Transform(Flat3.UnitZ, turn);
        // straight up or down, its heading and its lean are the same thing
        var (heading, lean) = MathF.Abs(x.Z) < .9999f ? (MathF.Atan2(x.Y, x.X), MathF.Atan2(y.Z, z.Z)) : (MathF.Atan2(-y.X, y.Y), 0);
        return new(new Vector4(at.X, at.Y, at.Z, heading), new Vector4(paint, 0, 0, MathF.Asin(Math.Clamp(-x.Z, -1, 1))), lean);
    }

    /// <summary>For pictures: the traffic drives on for some seconds around a car of its own, and the camera is behind that one.</summary>
    internal void FollowTraffic(TrafficCar c, float seconds)
    {
        for (int n = (int)(seconds / CarPhysics.Car.Step); n > 0; n--)
        {
            var origin = CarPhysics.Car.Near(new((float)c.X, (float)c.Y));
            Need(new((float)c.X, (float)c.Y));
            _car.Things!.Step((float)CarPhysics.Car.Step, _world.From(origin), origin);
            _traffic!.Move(new(c.X, c.Y, 500, 0, 3, 1.5f, default));
        }
        _car.Place(new((float)c.X, (float)c.Y), c.Heading, 500);                 // the driven car, out of the picture; what is drawn counts from it
        Recenter();
        Follow(0);
        _scene.PutAway(_driven);
        float turn = MathF.IEEERemainder(c.Heading - _lookYaw, MathF.Tau);
        _lookYaw += turn * (1 - MathF.Exp(-3 * seconds));
        Vector3 back = new(-MathF.Cos(_lookYaw), -MathF.Sin(_lookYaw), 0), at = new((float)c.X, (float)c.Y, c.Height);
        Look(at + back * 9 + new Vector3(0, 0, 3.6f), at - back * 6 + new Vector3(0, 0, .8f));
    }
}

/// <summary>Shows on the traffic lights near the car what the traffic goes by. Each light has a red and a blue model at its place, one of them below the ground.</summary>
sealed class TrafficLights
{
    readonly record struct Light(Crossing Crossing, bool Vertical, Batch Red, int AtRed, Batch Blue, int AtBlue, Copy Copy);
    readonly Cars _cars;
    readonly Dictionary<string, Batch> _batches;
    readonly Dictionary<Network, (Light[] Lights, bool[] Blue)> _known = new();

    public TrafficLights(Scene scene, Cars cars) => (_cars, _batches) = (cars, scene.Batches.Where(b => SceneRegion.IsLight(b.Model.Name)).ToDictionary(b => b.Model.Name));

    public void Follow()
    {
        for (int n = 0; n < _cars.Near.Count; n++)
        {
            var net = _cars.Near[n];
            if (net.Hub < 0) continue;
            if (!_known.TryGetValue(net, out var here)) _known[net] = here = Of(net);
            for (int i = 0; i < here.Lights.Length; i++)
            {
                var l = here.Lights[i];
                bool blue = l.Crossing.Blue(_cars.Seconds, l.Vertical);
                if (blue == here.Blue[i]) continue;
                here.Blue[i] = blue;
                l.Red.Move(l.AtRed, blue ? SceneRegion.Below(l.Copy) : l.Copy, l.Red.From);
                l.Blue.Move(l.AtBlue, blue ? l.Copy : SceneRegion.Below(l.Copy), l.Blue.From);
            }
        }
    }

    (Light[], bool[]) Of(Network net)
    {
        var lights = new List<Light>();
        var blue = new List<bool>();
        foreach (var p in _cars.Map.Layout(net.Hub).Pieces.Where(p => SceneRegion.IsLight(p.Name)))
        {
            var crossing = net.Crossings.Where(c => c.Lights).MinBy(c => (c.X - p.X) * (c.X - p.X) + (c.Y - p.Y) * (c.Y - p.Y));
            if (crossing == null) continue;
            // the builder draws those of roads from the south to the north red
            bool vertical = p.Name.StartsWith("light_red");
            string size = p.Name[p.Name.LastIndexOf('_')..];
            if (!_batches.TryGetValue("light_red" + size, out var red) || !_batches.TryGetValue("light_blue" + size, out var blues)) continue;
            int At(Batch b) => Array.FindIndex(b.Places, c => Math.Abs(c.Place.X + b.From.X - p.X) < .01 && Math.Abs(c.Place.Y + b.From.Y - p.Y) < .01 && MathF.Abs(MathF.IEEERemainder(c.Place.W - MathHelper.ToRadians(p.Turn), MathF.Tau)) < .01f);
            if (At(red) < 0) continue;                                // too far away to be drawn
            var copy = (vertical ? red : blues).Places[At(vertical ? red : blues)];
            lights.Add(new(crossing, vertical, red, At(red), blues, At(blues), copy));
            blue.Add(!vertical);
        }
        return (lights.ToArray(), blue.ToArray());
    }
}
