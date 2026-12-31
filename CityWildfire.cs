using CarPhysics;
using CityGen;
using Effects;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>Wildfires: a wreck that burns sets a tree close to it on fire, see Wildfire, and what has burnt stays so until R, H or a new start.</summary>
sealed partial class CityGame
{
    /// <summary>s between two looks at them, and at whether a wreck stands close to a tree.</summary>
    const float LookAtFires = .1f, LookForTrees = 1;
    readonly BurntTrees _burnt = new();

    internal IReadOnlyList<Wildfire> Wildfires => _effects.Wildfires;

    void StepWildfires()
    {
        var s = _effects.Settings;
        if (Every(LookForTrees) && s.WildfireFrom > 0 && Falls == 0) _hitCars?.Light(LookForTrees, s.WildfireAfter, _setsOnFire ??= SetsOnFire);
        if (_effects.Wildfires.Count == 0 || !Every(LookAtFires)) return;
        foreach (var fire in _effects.Wildfires)
        {
            fire.Pass(LookAtFires, Falls > 0);
            if (fire.Trees == null) Spread(fire);
            if (fire.Trees != null) foreach (ref readonly var b in fire.Trees.AsSpan()) _burnt.Burn(b.Fuel, fire.Level(b, s));
        }

        bool Every(float seconds) => _stepped % (int)MathF.Round(seconds / (float)CarPhysics.Car.Step) == 0;
    }

    Func<Flat, bool, bool>? _setsOnFire;

    /// <summary>Whether a tree that can burn stands close to a fire at this place in the world. light: and then it burns.</summary>
    internal bool SetsOnFire(Flat at, bool light)
    {
        var s = _effects.Settings;
        var near = CanBurn(BurntTrees.Around(_around.Batches, at, s.WildfireFrom, at), at);
        if (near.Count == 0) return false;
        if (!light) return true;
        var first = near.MinBy(f => (new Flat(f.At.X, f.At.Y).LengthSquared(), f.X, f.Y, f.Trunk));
        Burn(new(first.X, first.Y, first.Trunk, _car.Wind));
        return true;
    }

    /// <summary>A fire begins.</summary>
    internal void Burn(FireStart start)
    {
        Session?.Note(FormattableString.Invariant($"wildfire at={start.X / 4f:F1},{start.Y / 4f:F1} tree={start.Trunk} wind={start.Wind.X:F1},{start.Wind.Y:F1}"));
        _effects.Wildfires.Add(new(start, CarPhysics.Car.Near(new(start.X / 4f, start.Y / 4f))));
    }

    /// <summary>Where it stands in the world, for pictures.</summary>
    internal Microsoft.Xna.Framework.Vector3 FirstTree => _effects.Wildfires[0] is var f && f.Trees![0].Fuel.At + new System.Numerics.Vector3(f.Origin, 0) is var at ? at : default;

    /// <summary>Works out what burns, once all trees around it are there.</summary>
    void Spread(Wildfire fire)
    {
        var at = new Flat(fire.Start.X / 4f, fire.Start.Y / 4f);
        if (!_around.Has(at, Wildfire.Reach + 10)) return;
        var trees = CanBurn(BurntTrees.Around(_around.Batches, at, Wildfire.Reach, fire.Origin), fire.Origin);
        // those that an earlier fire takes are its own
        foreach (var other in _effects.Wildfires)
            if (other.Trees is { } taken) trees.RemoveAll(t => Array.Exists(taken, b => (b.Fuel.X, b.Fuel.Y, b.Fuel.Trunk) == (t.X, t.Y, t.Trunk)));
        fire.Spread(trees, _effects.Settings);
        _burnt.Add(fire);
        Session?.Note($"wildfire takes {fire.Trees!.Length} trees");
    }

    List<Fuel> CanBurn(List<Fuel> trees, Flat origin) => Burnable.Only(trees, (World)_world.From(origin), _effects.Settings.WildfireClear);

    readonly Dictionary<CarPhysics.MovableKind, (Flat3 Middle, Flat3 Half)> _boxes = [];

    /// <summary>No fire touches a car: finds all that are close to one, those of the traffic, the wrecks and the players.</summary>
    void KeepOffCars()
    {
        var cars = _effects.Fireproof;
        cars.Clear();
        if (_effects.Wildfires.TrueForAll(f => f.Over(_effects.Settings))) return;
        if (_traffic != null)
            foreach (var c in _traffic.All)
            {
                if (c.Doing == Traffic.Doing.Away || !Near(new((float)c.X, (float)c.Y))) continue;
                if (!_boxes.TryGetValue(c.Kind.Body, out var box))
                {
                    var (least, most) = (c.Kind.Body.Solid.Corners.Aggregate(Flat3.Min), c.Kind.Body.Solid.Corners.Aggregate(Flat3.Max));
                    _boxes[c.Kind.Body] = box = (c.Kind.Body.Solid.Center + (least + most) / 2, (most - least) / 2);
                }
                var (at, turn) = _car.Things!.Place(c.Body, _origin, _car.Share);
                cars.Add(new(at + Flat3.Transform(box.Middle, turn), box.Half, turn));
            }
        Player(_car.State, _car.Values);
        foreach (var o in _others.Values) if (o.Pose is { } pose) Player(pose, _cars[o.Type].Values);

        bool Near(Flat at)
        {
            foreach (var f in _effects.Wildfires) if (Flat.Distance(at, new(f.Start.X / 4f, f.Start.Y / 4f)) < Wildfire.Reach + 30 && !f.Over(_effects.Settings)) return true;
            return false;
        }

        void Player(in CarState s, CarValues v)
        {
            if (!Near(s.Position + _origin)) return;
            var turn = System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitZ, s.Heading) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitY, s.Pitch)
                * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitX, s.Roll);
            var half = new Flat3(v.Length, v.Width, v.RoofHeight) / 2;
            cars.Add(new(new Flat3(s.Position, s.Height) + Flat3.Transform(new(0, 0, half.Z), turn), half, turn));
        }
    }

    readonly List<System.Numerics.Vector4> _shines = [];

    /// <summary>The light of all that burns.</summary>
    void Shine(NightLights lights)
    {
        _hitCars?.Shine(lights.Fires, _origin, _effects);
        _shines.Clear();
        foreach (var fire in _effects.Wildfires) fire.Shine(_shines, _origin, _effects.Settings);
        foreach (var f in _shines) lights.Fires.Add(f);
    }

    /// <summary>All trees are whole again.</summary>
    void PutOut()
    {
        _effects.Wildfires.Clear();
        _burnt.Clear();
    }
}
