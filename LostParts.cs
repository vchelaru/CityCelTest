using CarPhysics;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>What fell off a car: a mirror, a bumper, a corner, the hood, a strip, the cap of a wheel or a wheel, as bent as it was there, or a box off a truck. It lies on the road, and can be pushed as every other thing. When there are too many, the one that is farthest from the car goes, and each one goes that lies more than 100 m from it.</summary>
sealed class LostParts
{
    /// <summary>One that has just fallen off. At and Size: as in BentCar.Piece. Shared: others have the same model, and it stays when this one goes.</summary>
    public sealed record Part(CelModel Model, List<Action<GraphicsDevice>> Upload, Flat3 At, Flat3 Size, bool Box, bool Shared = false);

    readonly ToGraphics _graphics;
    readonly Movables _things;
    readonly Batch[] _batches;
    readonly CelModel?[] _models;                                       // null until it is used
    readonly bool[] _shared;
    readonly int _first;                                                // of its bodies in Movables
    readonly CelModel _none;
    int _count;
    const float Farthest = 100;                                         // m
    const float BoxMass = 40;                                           // kg for a cubic meter, as the crate and the carton of Things

    public LostParts(ToGraphics graphics, Movables things, Scene scene)
    {
        (_graphics, _things, _batches, _none) = (graphics, things, scene.Parts[..Math.Min(scene.Parts.Length, Enumerable.Range(0, things.Count).Count(i => things.Begins(i).Kind == Things.Part))], scene.Pushed!.Whole("carbody"));
        (_models, _shared) = (new CelModel?[_batches.Length], new bool[_batches.Length]);
        _first = Enumerable.Range(0, things.Count).First(i => things.Begins(i).Kind == Things.Part);
    }

    /// <summary>Those that this car has lost since it had lost only the ones in before.</summary>
    public static Part[] Of(BentCar bent, CarDamage car, HashSet<int> before, Coat? paint) => car.Off.Where(p => !before.Contains(p)).Select(p =>
    {
        List<Action<GraphicsDevice>> upload = [];
        var (model, at, size) = p >= CarDamage.Wheel ? bent.Wheel(upload.Add, p - CarDamage.Wheel) : p >= CarDamage.Cap ? bent.Cap(upload.Add, p - CarDamage.Cap) : bent.Piece(upload.Add, car, paint, p);
        if (p >= CarDamage.Cap) at.Y += car.Arch((p - CarDamage.Cap) % (CarDamage.Wheel - CarDamage.Cap)).Y;      // the wheel stood there
        return new Part(model, upload, at, size, CarDamage.IsBox(p));
    }).ToArray();

    /// <summary>It leaves a car that is here and moves like this. push: what the hit did to its speed, for a box, which nothing holds back. Returns what the physics got, for the recording, or null when all that lie around are closer to the car.</summary>
    public Movables.Thrown? Drop(Part part, Flat origin, Flat3 at, Quaternion turn, Flat3 velocity, Flat3 push = default)
    {
        foreach (var work in part.Upload) _graphics(work);
        part.Upload.Clear();
        int n = Array.IndexOf(_models, null);
        if (n < 0)
        {
            float Far(int i) => _things.FromCar(_first + i);
            n = Enumerable.Range(0, _batches.Length).MaxBy(Far);
            if (_things.FromCar(origin, at) > Far(n))
            {
                if (!part.Shared) part.Model.Dispose();
                return null;
            }
        }
        Put(n, part.Model, part.Shared);
        // a hit that stops the truck doesn't stop its boxes
        var before = velocity - push;
        if (part.Box && before.Length() > .5f && Flat3.Dot(push, before) < 0) velocity -= before * (Flat3.Dot(push, before) / before.LengthSquared());
        // away from the middle of the car and up, and each one tumbles in another way
        var away = Flat3.Transform(Flat3.Normalize(part.At with { Z = 0 }), turn);
        float luck = MathF.Sin(++_count * 12.9898f) * 43758.547f % 1;
        var thrown = new Movables.Thrown(_first + n, Flat3.Max(part.Size, new(.06f)), part.Box ? BoxMass * part.Size.X * part.Size.Y * part.Size.Z : 1 + part.Size.Y * 3, origin, at + Flat3.Transform(part.At, turn), turn, velocity * .8f + away * 1.6f + new Flat3(0, 0, 1.8f + luck * .6f),
            new Flat3(-away.Y, away.X, 0) * 5 + new Flat3(0, 0, luck * 5));
        _things.Throw(thrown);
        return thrown;
    }

    /// <summary>model: null for none.</summary>
    void Put(int n, CelModel? model, bool shared)
    {
        _batches[n].Become(model ?? _none);
        if (!_shared[n]) _models[n]?.Dispose();
        (_models[n], _shared[n]) = (model, shared);
    }

    /// <summary>Told what the physics got when one goes because it is far away, for the recording.</summary>
    public Action<Movables.Thrown>? Left;

    public void Follow(bool all, Flat origin, float share)
    {
        for (int n = 0; n < _batches.Length; n++)
            if (_models[n] != null && !_things.IsAwake(_first + n) && _things.FromCar(_first + n) > Farthest)
            {
                var gone = new Movables.Thrown(_first + n, new(.06f), 1, default, new(0, 0, Movables.Nowhere), Quaternion.Identity, default, default);
                _things.Throw(gone);
                Left?.Invoke(gone);
                Take(n);
            }
        for (int n = 0; n < _batches.Length; n++)
        {
            if (_models[n] == null || !_things.Moved(_first + n) && !all) continue;
            var (at, turn) = _things.Place(_first + n, origin, share);
            _batches[n].Move(0, Copy.Turned(at, turn, 0), origin);
        }
    }

    /// <summary>How far from the car the closest of them lies, in m. None: infinitely far.</summary>
    public float Nearest => Enumerable.Range(0, _batches.Length).Where(n => _models[n] != null).Select(n => _things.FromCar(_first + n)).DefaultIfEmpty(float.PositiveInfinity).Min();

    /// <summary>None of them is there any more.</summary>
    public void Clear()
    {
        for (int n = 0; n < _batches.Length; n++) Take(n);
    }

    void Take(int n)
    {
        Put(n, null, false);
        _batches[n].Move(0, SceneRegion.Below(new(Vector4.Zero)), _batches[n].From);
    }
}
