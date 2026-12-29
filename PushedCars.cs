using CarPhysics;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// The parked cars that were hit. Until then each is a copy among all others of its area, and from then on it is drawn here, with the same
/// model, where Movables has it. Its old copy goes below the ground, again whenever the areas around the car change.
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
    readonly List<(Batch Batch, int At, Copy Copy)> _hidden = new();
    int _shown;                                                      // how many of the pushed ones have their copy here

    public PushedCars(ToGraphics graphics) => _kinds = Array.ConvertAll(new[] { "car", "taxi", "truck" }, n => new Kind(n, new CelModel(graphics, CityFiles.Model(n))));

    public IEnumerable<Batch> Batches => _kinds.Select(k => k.Batch);

    static readonly Copy Below = SceneRegion.Below(new(Vector4.Zero));
    static Batch Of(CelModel model, int room) => new(model, Enumerable.Repeat(Below, room).ToArray(), true, moves: true) { GlintStrength = 1 };

    /// <summary>Takes those that were hit since the last time. True: one of the batches is another one now, with more room.</summary>
    public bool Take(Movables things, Batch[] areas)
    {
        bool grown = false;
        for (; _shown < things.PushedCount; _shown++)
        {
            var stood = things.Stood(_shown);
            var kind = Array.Find(_kinds, k => k.Name == stood.Kind)!;
            kind.Cars.Add(things.Pushed(_shown));
            if (kind.Cars.Count > kind.Batch.Places.Length)
            {
                var larger = Of(kind.Batch.Model, kind.Batch.Places.Length * 2);
                Array.Copy(kind.Batch.Places, larger.Places, kind.Batch.Places.Length);
                Array.Copy(kind.Batch.Centers, larger.Centers, kind.Batch.Places.Length);
                (larger.From, kind.Batch, grown) = (kind.Batch.From, larger, true);
            }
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
        foreach (var k in _kinds)
        {
            for (int i = 0; i < k.Cars.Count; i++) k.Batch.Move(i, Below, k.Batch.From);
            k.Cars.Clear();
        }
    }

    void Uncover()
    {
        foreach (var (batch, at, copy) in _hidden) batch.Move(at, copy, batch.From);
        _hidden.Clear();
    }

    /// <summary>Those that move, or all of them.</summary>
    public void Follow(Movables things, bool all, System.Numerics.Vector2 origin, Func<int, Copy> copy)
    {
        foreach (var k in _kinds)
            for (int i = 0; i < k.Cars.Count; i++)
                if (things.Moved(k.Cars[i]) || all) k.Batch.Move(i, copy(k.Cars[i]), origin);
    }
}
