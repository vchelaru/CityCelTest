using CarPhysics;
using CityGen;
using Effects;
using Online;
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
        if (_effects.Wildfires.Count + _asked.Count == 0 || !Every(LookAtFires)) return;
        for (int i = _asked.Count - 1; i >= 0; i--)
        {
            Spread(_asked[i]);
            if (_asked[i].Trees == null) continue;
            _party?.Say(Kind.Blaze, Told(_asked[i]));
            _asked.RemoveAt(i);
        }
        foreach (var fire in _effects.Wildfires)
        {
            bool dry = fire.Start.Rain > fire.Start.Age;
            fire.Pass(LookAtFires, OwnSky && Falls > 0);
            if (fire.Trees == null)
            {
                Spread(fire);
                if (fire.Trees != null) { _burnt.Add(fire); Tell(fire); }
            }
            else if (dry && fire.Start.Rain <= fire.Start.Age) Tell(fire);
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
        Burn(new(first.X, first.Y, first.Trunk, _car.WindAt(at + new Flat(first.At.X, first.At.Y) - _car.Latest.Origin)));
        return true;
    }

    /// <summary>A fire begins.</summary>
    internal void Burn(FireStart start)
    {
        Session?.Note(FormattableString.Invariant($"wildfire at={start.X / 4f:F1},{start.Y / 4f:F1} tree={start.Trunk} wind={start.Wind.X:F1},{start.Wind.Y:F1}"));
        (OwnSky ? _effects.Wildfires : _asked).Add(At(start));
    }

    /// <summary>Where it stands in the world, for pictures.</summary>
    internal Microsoft.Xna.Framework.Vector3 FirstTree => _effects.Wildfires[0] is var f && f.Trees![0].Fuel.At + new System.Numerics.Vector3(f.Origin, 0) is var at ? at : default;

    /// <summary>For pictures: all that can burn no farther than this from a place in the world, the closest first. Their places count from there.</summary>
    internal Fuel[] CanBurn(Flat at, float reach) => [.. CanBurn(BurntTrees.Around(_around.Batches, at, reach, at), at).OrderBy(t => (new Flat(t.At.X, t.At.Y).LengthSquared(), t.X, t.Y, t.Trunk))];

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
        ShinePlayers(lights.Fires);
        _shines.Clear();
        foreach (var fire in _effects.Wildfires) fire.Shine(_shines, _origin, _effects.Settings);
        foreach (var f in _shines) lights.Fires.Add(f);
    }

    /// <summary>R and H make all trees whole. With others that is for the host to do.</summary>
    void PutOut()
    {
        if (!OwnSky) return;
        AllWhole();
        if (_party is Host host) host.Say(Kind.Blaze, []);
    }

    void AllWhole()
    {
        _asked.Clear();
        _effects.Wildfires.Clear();
        _burnt.Clear();
    }

    // ------------------------------------------------------------ with others: the host's fires burn for all
    readonly List<Wildfire> _asked = [];                                // that a wreck here began, until the host is told

    static Wildfire At(FireStart start) => new(start, CarPhysics.Car.Near(new(start.X / 4f, start.Y / 4f)));

    static byte[] Told(Wildfire fire)
    {
        var s = fire.Start;
        return new Blaze(s.X, s.Y, s.Trunk, s.Wind, s.Age, s.Rain, [.. fire.Trees!.Select(b => new Blaze.Tree(b.Fuel.X, b.Fuel.Y, b.Fuel.Trunk,
            b.Fuel.At + new Flat3(fire.Origin.X - b.Fuel.X / 4f, fire.Origin.Y - b.Fuel.Y / 4f, 0), b.Fuel.High, b.Fuel.Wide, b.At))]).Bytes();
    }

    void Tell(Wildfire fire)
    {
        if (_party is Host host && fire.Trees!.Length > 0) host.Say(Kind.Blaze, Told(fire));
    }

    /// <summary>All that burns and has burnt, for one who has just come.</summary>
    void TellFires(int player)
    {
        if (_party is not Host host) return;
        foreach (var fire in _effects.Wildfires) if (fire.Trees is { Length: > 0 }) host.SayTo(player, Kind.Blaze, Told(fire));
    }

    /// <summary>The host tells of a fire, or somebody asks the host for one.</summary>
    void Burns(in Happening h)
    {
        if (!OwnSky && h.Data.Length == 0) { AllWhole(); return; }
        if (Blaze.Read(h.Data) is not { } b || b.X / 4.0 is var x && b.Y / 4.0 is var y && _party!.Land is var land && (x < land.X0 || x > land.X1 || y < land.Y0 || y > land.Y1)) return;
        var start = new FireStart(b.X, b.Y, b.Trunk, b.Wind, b.Age, b.Rain);
        var fires = _effects.Wildfires;
        if (!OwnSky && fires.Find(f => (f.Start.X, f.Start.Y, f.Start.Trunk) == (b.X, b.Y, b.Trunk)) is { } same) { same.Follow(start); return; }
        if (OwnSky)
        {
            // the same wreck may have lit one here too
            var s = _effects.Settings;
            if (Falls > 0 || b.Trees.Length > s.WildfireLargest || fires.Exists(f => f.Start.Age < 30 && Flat.Distance(new((f.Start.X - b.X) / 4f, (f.Start.Y - b.Y) / 4f), default) < 2 * s.WildfireFrom)) return;
            start = start with { Age = 0, Rain = float.PositiveInfinity };
        }
        var fire = At(start);
        var trees = b.Trees.Where(t => !OwnSky || !fires.Exists(f => f.Trees is { } taken && Array.Exists(taken, o => (o.Fuel.X, o.Fuel.Y, o.Fuel.Trunk) == (t.X, t.Y, t.Trunk))))
            .Select(t => new Wildfire.Burning(new(t.X, t.Y, t.Trunk, t.Foot + new Flat3(t.X / 4f - fire.Origin.X, t.Y / 4f - fire.Origin.Y, 0), t.High, t.Wide), t.At, 0)).ToArray();
        if (trees.Length == 0 || (trees[0].Fuel.X, trees[0].Fuel.Y, trees[0].Fuel.Trunk) != (b.X, b.Y, b.Trunk)) return;
        fire.Take(trees);
        fires.Add(fire);
        _burnt.Add(fire);
        Session?.Note($"wildfire of player {h.From + 1} takes {trees.Length} trees");
        Tell(fire);
    }
}
