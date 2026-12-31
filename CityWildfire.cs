using CarPhysics;
using CityGen;
using Effects;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Wildfires: a wreck that burns sets a tree close to it on fire, see Wildfire, and what has burnt stays so until R, H or a new start.</summary>
sealed partial class CityGame
{
    /// <summary>s between two looks at them, and at whether a wreck stands close to a tree.</summary>
    const float LookAtFires = .1f, LookForTrees = 1;
    const float FromRoad = 4.5f;                                         // m from the trunk of a tree that can burn to the closest road, for the cars on it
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
    bool SetsOnFire(Flat at, bool light)
    {
        var s = _effects.Settings;
        var near = CanBurn(BurntTrees.Around(_around, at, s.WildfireFrom, at), at);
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
        var trees = CanBurn(BurntTrees.Around(_around, at, Wildfire.Reach, fire.Origin), fire.Origin);
        // those that an earlier fire takes are its own
        foreach (var other in _effects.Wildfires)
            if (other.Trees is { } taken) trees.RemoveAll(t => Array.Exists(taken, b => (b.Fuel.X, b.Fuel.Y, b.Fuel.Trunk) == (t.X, t.Y, t.Trunk)));
        fire.Spread(trees, _effects.Settings);
        _burnt.Add(fire);
        Session?.Note($"wildfire takes {fire.Trees!.Length} trees");
    }

    readonly List<Standing> _parkedThere = [];

    /// <summary>Those that stand far enough from every building, parked car and road.</summary>
    List<Fuel> CanBurn(List<Fuel> trees, Flat origin)
    {
        var near = (World)_world.From(origin);
        float clear = _effects.Settings.WildfireClear;
        trees.RemoveAll(t =>
        {
            var p = new Flat(t.At.X, t.At.Y);
            if (near.Clear(p, clear) < clear) return true;
            _parkedThere.Clear();
            near.Standing(p, clear, _parkedThere);
            if (_parkedThere.Exists(c => c.Kind is "car" or "taxi" or "truck")) return true;
            for (int i = 0; i < 8; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / 8);
                if (near.GroundAt(p + new Flat(cos, sin) * FromRoad, t.At.Z + 2).Surface == Surface.Road) return true;
            }
            return false;
        });
        return trees;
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
