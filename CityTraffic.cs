using CarPhysics;
using CityGen;
using Microsoft.Xna.Framework;
using Online;
using Traffic;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>The traffic in the game: its bodies are among the things that the car can push, and here are its wheels and the lights that it stops at.</summary>
public sealed partial class CityGame
{
    TrafficSettings _trafficSettings = null!;
    Route? _route;                           // to where the quest leads
    const float EventReach = Race.Arrives - 2;   // m around the end of an event in which the line is there
    Route? _shortRoute;                      // to where an event leads: the shortest way, and not the quickest
    /// <summary>The line that is on the maps now.</summary>
    Route? Line => EventLeads != null ? _shortRoute : _route;
    Cars? _traffic;                          // null: without traffic, as in the pictures of citycli
    TrafficLights? _lights;
    Batch[]? _lightsIn;                                 // Around.Models that they were found in
    Trains? _trains;
    TrainBodies? _trainBodies;
    long _stepped;                           // without traffic: since the things began

    /// <summary>For a picture: the trains are drawn where they are at that time, whatever time it is.</summary>
    public double? TrainsAt { get; set; }

    /// <summary>What the trains and the traffic lights go by, in seconds.</summary>
    double Clock => _traffic?.Seconds ?? _stepped * CarPhysics.Car.Step;

    internal Cars? Cars => _traffic;

    /// <summary>Everything that moves by itself or when it is pushed, and what it began with, for the recording.</summary>
    Movables? NewThings(IWorldSource source)
    {
        _trafficSettings = Load("traffic.txt", TrafficSettings.Parse) ?? _trafficSettings ?? throw new FormatException(_problem);
        if (OnLand is not { } land) return null;
        return new Movables(Things.InGame(land.At, (float)(CityFiles.Land(CityFiles.CityTexts())?.Town("Playground")?.Z ?? 0), _runs.Traffic ? _trafficSettings : null, TrainBodies.For(source.Regions.Select(r => r.Plan))), Things.Kinds);
    }

    /// <summary>In the region that is played now, with the things that the car has.</summary>
    void NewTraffic()
    {
        (_traffic, _lights, _stepped) = (null, null, 0);
        if (_party is not Joining) _dents.Clear();                       // other cars. The host's are the same as before
        var source = _source;
        var roads = _roadMap = new RoadMap(source.Regions, source.AskRegion);
        _route = new Route(roads);
        _measures = null;
        _meters.Clear();
        _shortRoute = new Route(roads, shortest: true, reach: EventReach);
        if (_car.Things is not { } things) return;
        Session?.Uses("things", new[] { ("things.txt", Things.ToText(Enumerable.Range(0, things.Count).Select(things.Begins))) });
        if (!_runs.Traffic || _trafficSettings.Cars < 1) return;
        _traffic = new Cars(roads, _trafficSettings, things) { World = _world };
        _lights = new TrafficLights(_scene.Batches, _traffic);
        Session?.Uses("traffic", new[] { ("traffic.txt", _texts["traffic.txt"]) });
        EmptyStreets();
    }

    /// <summary>See HitCars.</summary>
    (float, float) Wrecks() => (_trafficSettings.WreckedAt / 3.6f, WheelHolds / Math.Max(_effects.Settings.WheelsAmount, 1e-6f));
    const float WheelHolds = 1.3f;

    /// <summary>A car of the traffic never drives again, or does.</summary>
    void Wrecked(int body, bool wreck)
    {
        if (_traffic is not { } traffic || body - (_car.Things!.Count - traffic.All.Count) is not (>= 0 and var number)) return;
        traffic.All[number].Wrecked = wreck;
        Session?.Note($"wreck car={number} is={(wreck ? 1 : 0)}");
    }

    /// <summary>The wheels, where the bodies are drawn, and the lights near the car.</summary>
    void DrawTraffic()
    {
        if (_traffic is not { } traffic || _scene.TrafficWheels is not { } small) return;
        for (int n = 0; n < traffic.All.Count; n++)
        {
            var c = traffic.All[n];
            if (c.Doing == Doing.Away) _hitCars!.Forget(c.Body);
            var (at, turn) = _car.Things!.Place(c.Body, _origin, _car.Share);
            var body = _car.Things.Leaning(c.Body, _origin, _car.Share, _hitCars!.Sag(c.Body) + Leans(c));
            float rolled = (c.Rolled - c.Speed * (float)CarPhysics.Car.Step * (1 - _car.Share)) / c.Kind.Radius;
            var (wheels, first) = _scene.TrucksFrom is var from && c.Number >= from ? (_scene.TruckWheels!, from) : (small, 0);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var hub = at + Flat3.Transform(new(front ? c.Kind.Front : c.Kind.Rear, (i & 1) == 0 ? c.Kind.Track : -c.Kind.Track, c.Kind.Radius), turn);
                var own = System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitZ, front ? c.Steer : 0) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitY, rolled % MathF.Tau);
                wheels.Move((c.Number - first) * 4 + i, _hitCars.Wheel(c.Body, i, hub, turn, own, _origin), _origin);
            }
            int kind = Array.IndexOf(CarKind.All, c.Kind), lit = traffic.Lit(c) ? c.Signal : 0;
            for (int side = -1; side < 2; side += 2) _scene.Blinkers[Blink.Of(kind, side)].Move(c.Number, side == lit && !_hitCars!.Dark(c.Body, side) ? Copy.Turned(body.At, body.Turn, 0) : Blink.Dark, _origin);
        }
        _lights!.Follow();
        NoteBelow();
    }

    readonly HashSet<int> _below = new();              // the things that are below the ground, cars of the traffic too
    int _belowNext;

    /// <summary>
    /// Writes into the recording when a car of the traffic or something that was pushed is below the ground here, once each time. A few of them in
    /// each frame, so that every one has its turn about twice a second.
    /// </summary>
    void NoteBelow()
    {
        if (Session is not { } session || _car.Things is not { } things || _traffic is not { } traffic) return;
        int cars = traffic.All.Count, all = cars + things.PushedCount;
        for (int k = 0; k < Math.Min(all, Math.Max(all / 30, 1)); k++)
        {
            int n = _belowNext++ % all;
            var c = n < cars ? traffic.All[n] : null;
            int body = c?.Body ?? things.Pushed(n - cars);
            if (c is { Doing: Doing.Away }) { _below.Remove(body); continue; }
            var (at, _) = things.Place(body, _origin);
            double x = (double)_origin.X + at.X, y = (double)_origin.Y + at.Y;
            float began = c != null ? float.MinValue : things.Begins(body).Height;
            string? text = at.Z <= Movables.Nowhere + 1 ? null : SessionLog.BelowText(c != null ? "car" : "thing", c?.Number ?? body, x, y, at.Z, traffic.Ground(x, y), began,
                c != null ? $" does={c.Doing} by={c.By} told={(traffic.Told ? 1 : 0)}" : $" kind={things.Kind(body).Name}");
            if (text == null) _below.Remove(body);
            else if (_below.Add(body)) session.Note(text);
        }
    }

    /// <summary>How far the wind bends a delivery truck over to the side: more in every gust.</summary>
    Flat Leans(TrafficCar c)
    {
        const float most = .07f;
        if (!c.Kind.Wide || _car.Things!.Wind is var wind && wind == default) return default;
        float left = (wind.Y * MathF.Cos(c.Heading) - wind.X * MathF.Sin(c.Heading)) / wind.Length();
        return new(0, -left * most * Math.Min(_car.Things.Strain(c.Body), 1));
    }

    /// <summary>For a mark on a car of the traffic: what it does, how high it is over the ground, and where the host is who told that, when somebody else calculates it.</summary>
    string AboutTraffic(ZMark.Hit? hit)
    {
        if (hit == null || _traffic?.All.Where(c => c.Doing != Doing.Away).MinBy(c => Math.Abs(c.X - hit.At.X) + Math.Abs(c.Y - hit.At.Y) + Math.Abs(c.Height - hit.At.Z)) is not { } c) return "";
        if (Math.Abs(c.X - hit.At.X) + Math.Abs(c.Y - hit.At.Y) + Math.Abs(c.Height - hit.At.Z) > c.Kind.Length) return "";
        float over = c.Height - _near.GroundAt(new((float)(c.X - _origin.X), (float)(c.Y - _origin.Y)), c.Height + .5f).Height;
        var host = _party is Joining && _party[0]?.Car is { Any: true } there ? FormattableString.Invariant($", told by the host at {there.Newest.X:F0},{there.Newest.Y:F0},{there.Newest.Height:F0}") : "";
        return FormattableString.Invariant($", traffic: car {c.Number} {c.Doing} {over:F2} m over the ground{host}");
    }

    /// <summary>For pictures: it stands there now.</summary>
    internal void Push(TrafficCar c, Flat to)
    {
        var (at, turn) = _car.Things!.Place(c.Body, _origin);
        float high = at.Z - _near.GroundAt(new(at.X, at.Y), at.Z + 1).Height;
        _car.Things.Drive(c.Body, _origin, new(to - _origin, _near.GroundAt(to - _origin, at.Z + 5).Height + high), turn, default);
    }

    /// <summary>For pictures: a car of the traffic lies where it is, turned around its length. It would roll back onto its wheels, so call what this gives after every step.</summary>
    internal Action TurnOver(TrafficCar c, float angle)
    {
        var (at, turn) = _car.Things!.Place(c.Body, _origin);
        float ground = _near.GroundAt(new(at.X, at.Y), at.Z + 1).Height;
        var (from, lies) = (_origin, turn * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitX, angle));
        void Hold() => _car.Things.Drive(c.Body, from, new(at.X, at.Y, ground + c.Kind.Half * MathF.Abs(MathF.Sin(angle))), lies, default);
        Hold();
        return Hold;
    }

    /// <summary>For pictures: a hit on a car of the traffic, without anything that hits it. Bashed: the last one.</summary>
    internal void Bash(TrafficCar c, Blow blow) => _car.Things!.Hurt!((Bashed = c).Body, blow);
    internal TrafficCar? Bashed { get; private set; }

    /// <summary>For pictures: the traffic drives on for some seconds around a car of its own, and the camera is behind that one.</summary>
    internal void FollowTraffic(TrafficCar c, float seconds)
    {
        for (int n = (int)(seconds / CarPhysics.Car.Step); n > 0; n--)
        {
            var origin = CarPhysics.Car.Near(new((float)c.X, (float)c.Y));
            Need(new((float)c.X, (float)c.Y));
            _car.Things!.Step((float)CarPhysics.Car.Step, _world.From(origin), origin);
            _traffic!.Move(new(c.X, c.Y, 500, 0, 3, 1.5f, default));
            _trainBodies!.Move(Clock, c.X, c.Y);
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

/// <summary>Shows on the traffic lights near the car what the traffic goes by. Each light has a red, a yellow and a blue model at its place, all but one of them below the ground.</summary>
sealed class TrafficLights
{
    readonly record struct Light(Crossing Crossing, bool Vertical, (Batch Batch, int At)[] Lamps, Copy Copy);       // Lamps: by Lamp
    readonly Cars _cars;
    readonly Dictionary<string, Batch> _batches;
    readonly Dictionary<Network, (Light[] Lights, Lamp[] On)> _known = new();

    public TrafficLights(IEnumerable<Batch> batches, Cars cars) => (_cars, _batches) = (cars, batches.Where(b => SceneRegion.IsLight(b.Model.Name)).ToDictionary(b => b.Model.Name));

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
                var on = l.Crossing.Lamp(_cars.Seconds, l.Vertical);
                if (on == here.On[i]) continue;
                here.On[i] = on;
                for (int k = 0; k < l.Lamps.Length; k++) l.Lamps[k].Batch.Move(l.Lamps[k].At, k == (int)on ? l.Copy : SceneRegion.Below(l.Copy), l.Lamps[k].Batch.From);
            }
        }
    }

    (Light[], Lamp[]) Of(Network net)
    {
        var lights = new List<Light>();
        var on = new List<Lamp>();
        foreach (var p in _cars.Map.Layout(net.Hub).Pieces.Where(p => SceneRegion.IsLight(p.Name)))
        {
            var crossing = net.Crossings.Where(c => c.Lights && !c.Rails).MinBy(c => (c.X - p.X) * (c.X - p.X) + (c.Y - p.Y) * (c.Y - p.Y));
            if (crossing == null) continue;
            // the builder draws those of roads from the south to the north red
            bool vertical = p.Name.StartsWith("light_red");
            string size = p.Name[p.Name.LastIndexOf('_')..];
            if (!_batches.TryGetValue("light_red" + size, out var red) || !_batches.TryGetValue("light_yellow" + size, out var yellow) || !_batches.TryGetValue("light_blue" + size, out var blues)) continue;
            int At(Batch b) => Array.FindIndex(b.Places, c => Math.Abs(c.Place.X + b.From.X - p.X) < .01 && Math.Abs(c.Place.Y + b.From.Y - p.Y) < .01 && MathF.Abs(MathF.IEEERemainder(c.Place.W - MathHelper.ToRadians(p.Turn), MathF.Tau)) < .01f);
            if (At(red) < 0) continue;                                // too far away to be drawn
            // The batches may be older than this: then another lamp is lit than at first, and the one that was lit then is below the ground
            (Batch Batch, int At)[] lamps = [(red, At(red)), (yellow, At(yellow)), (blues, At(blues))];
            int lit = Array.FindIndex(lamps, l => l.Batch.Places[l.At].Place.Z > -1000);
            if (lit < 0) continue;
            lights.Add(new(crossing, vertical, lamps, lamps[lit].Batch.Places[lamps[lit].At]));
            on.Add((Lamp)lit);
        }
        return (lights.ToArray(), on.ToArray());
    }
}
