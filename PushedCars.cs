using CarPhysics;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// The parked cars, vending machines and loose things before houses that were hit. Until then each is a copy among all others of its area, and from then on it is drawn here, where
/// Movables has it: its body, and below that the wheels it leans over. Its old copy goes below the ground, again whenever the areas around the car change.
/// </summary>
sealed class PushedCars
{
    sealed class Kind(string name, CelModel model)
    {
        public readonly string Name = name;
        public Batch Batch = Of(model, 32);
        public readonly List<int> Cars = new();                      // their numbers in Movables
    }

    readonly Kind[] _kinds;
    /// <summary>The trucks without boxes that have no other damage, also those of the traffic. HitCars puts them here.</summary>
    public Batch Empty { get; private set; }
    readonly int _others;                                            // trucks that never stood in the world
    Batch _wheels;                                                   // four for each, in the order in which they were hit
    readonly List<(Batch Batch, int At, Copy Copy)> _hidden = new();
    int _shown;                                                      // how many of the pushed ones have their copy here

    /// <summary>others: the trucks among the things.</summary>
    public PushedCars(ToGraphics graphics, Palette palette, int others = 0)
    {
        (_kinds, _wheels) = (Array.ConvertAll(new[] { "car", "taxi", "truck", "vending_red", "vending_blue" }.Concat(CityGen.Catalog.Loose).ToArray(), n => new Kind(n, new CelModel(graphics, CityFiles.Model(Things.Model(n)), palette))),
        Of(new CelModel(graphics, CityFiles.Model("wheel"), palette), 128, .6f));
        (_others, Empty) = (others, Of(Whole("truckbody"), 32 + others));
    }

    /// <summary>The body of one of the kinds, as it is before anybody hits it.</summary>
    public CelModel Whole(string model) => Array.Find(_kinds, k => Things.Model(k.Name) == model)!.Batch.Model;

    public IEnumerable<Batch> Batches => _kinds.Select(k => k.Batch).Append(Empty).Append(_wheels);

    static readonly Copy Below = SceneRegion.Below(new(Vector4.Zero));
    static Batch Of(CelModel model, int room, float glint = 1) => new(model, Enumerable.Repeat(Below, room).ToArray(), true, moves: true) { GlintStrength = glint };

    /// <summary>The same with twice the room.</summary>
    static Batch Larger(Batch old)
    {
        var larger = Of(old.Model, old.Places.Length * 2, old.GlintStrength);
        Array.Copy(old.Places, larger.Places, old.Places.Length);
        Array.Copy(old.Centers, larger.Centers, old.Places.Length);
        larger.From = old.From;
        return larger;
    }

    /// <summary>Takes those that were hit since the last time. True: one of the batches is another one now, with more room.</summary>
    public bool Take(Movables things, Batch[] areas)
    {
        bool grown = false;
        for (; _shown < things.PushedCount; _shown++)
        {
            var stood = things.Stood(_shown);
            if (things.Kind(things.Pushed(_shown)).Guided) continue;
            var kind = Array.Find(_kinds, k => k.Name == stood.Kind)!;
            kind.Cars.Add(things.Pushed(_shown));
            if (kind.Cars.Count > kind.Batch.Places.Length) (kind.Batch, grown) = (Larger(kind.Batch), true);
            if (kind.Name == "truck" && _others + kind.Cars.Count > Empty.Places.Length) (Empty, grown) = (Larger(Empty), true);
            if ((_shown + 1) * 4 > _wheels.Places.Length) (_wheels, grown) = (Larger(_wheels), true);
            Hide(stood, areas);
        }
        return grown;
    }

    void Hide(in Standing car, Batch[] areas)
    {
        foreach (var b in areas)
        {
            if (b.Model.Name != car.Kind) continue;
            for (int i = 0; i < b.Places.Length; i++)
            {
                var p = b.Places[i].Place;
                if (Math.Abs((double)p.X + b.From.X - car.X) > .01 || Math.Abs((double)p.Y + b.From.Y - car.Y) > .01 || p.Z < -1000) continue;
                _hidden.Add((b, i, b.Places[i]));
                b.Move(i, SceneRegion.Below(b.Places[i]), b.From);
                return;
            }
        }
    }

    /// <summary>Other areas are drawn from now on, in which all cars stand where they were parked.</summary>
    public void Hide(Movables things, Batch[] areas)
    {
        Uncover();
        for (int k = 0; k < _shown; k++) Hide(things.Stood(k), areas);
    }

    /// <summary>All of them stand where they were parked.</summary>
    public void Back()
    {
        Uncover();
        _shown = 0;
        for (int i = 0; i < _wheels.Places.Length; i++) _wheels.Move(i, Below, _wheels.From);
        foreach (var k in _kinds)
        {
            for (int i = 0; i < k.Cars.Count; i++) k.Batch.Move(i, Below, k.Batch.From);
            k.Cars.Clear();
        }
    }

    /// <summary>The wheels of a car that was pushed, below its body. n: its place among the cars of this batch.</summary>
    public static void PutWheels(Batch wheels, int n, Movables things, HitCars hit, int car, System.Numerics.Vector2 origin, float share)
    {
        var (at, turn) = things.Place(car, origin, share);
        var of = things.Kind(car).Wheels;
        for (int i = 0; i < of.Length; i++)
            wheels.Move(n * 4 + i, hit.Wheel(car, i, at + System.Numerics.Vector3.Transform(of[i] with { Z = things.Kind(car).WheelRadius }, turn), turn, System.Numerics.Quaternion.Identity, origin), origin);
    }

    void Uncover()
    {
        foreach (var (batch, at, copy) in _hidden) batch.Move(at, copy, batch.From);
        _hidden.Clear();
    }

    /// <summary>Those that move, or all of them.</summary>
    public void Follow(Movables things, HitCars hit, bool all, System.Numerics.Vector2 origin, float share, Func<int, Copy> copy)
    {
        for (int n = 0; n < _shown; n++)
            if (!things.Kind(things.Pushed(n)).Guided && (things.Moved(things.Pushed(n), false) || all)) PutWheels(_wheels, n, things, hit, things.Pushed(n), origin, share);
        foreach (var k in _kinds)
            for (int i = 0; i < k.Cars.Count; i++)
                if (things.Moved(k.Cars[i]) || all) k.Batch.Move(i, copy(k.Cars[i]), origin);
    }
}
