using System.Diagnostics;
using System.Numerics;
using CarPhysics;
using Damage;
using Effects;

namespace CityCelTest;

/// <summary>The car that is driven bends where it is hit. Every car keeps its damage until it is repaired.</summary>
public sealed partial class CityGame
{
    readonly Dictionary<string, Task<BentCar>> _bends = new();           // by file: made ahead, because that takes a while
    readonly Dictionary<string, CarDamage> _damage = new();
    (int Car, CelModel Whole, CelModel Bent)? _dressed;                  // which car of the scene looks bent now
    bool _reshaped;                                                      // it was hit since it was drawn
    float _fumes;

    internal CarDamage? Damaged => _damage.GetValueOrDefault(_cars[_driven].File);
    /// <summary>How long the last hit took to work out, and to make its model, in ms.</summary>
    internal (double Hit, double Model) DamageTook { get; private set; }

    /// <summary>Makes what the car needs to bend, and tries it once so that the first hit is as fast as the others.</summary>
    void PrepareDamage()
    {
        _reshaped = true;
        var (file, values) = _cars[_driven];
        if (_bends.ContainsKey(file)) return;
        var palette = _scene.Palette;
        _bends[file] = Task.Run(() =>
        {
            var bend = new BentCar(CityFiles.Model(values.Body), values, palette);
            bend.Draw(new CarDamage(bend.Body, [new(new Hit(new(values.Length / 2, 0, .5f), -Vector3.UnitX, 12), 0)]));
            return bend;
        });
    }

    void Struck(Blow b)
    {
        if (b.Speed <= CarDamage.Harmless) return;
        var file = _cars[_driven].File;
        long began = Stopwatch.GetTimestamp();
        if (!_damage.TryGetValue(file, out var car)) _damage[file] = car = new(_bends[file].Result.Body);
        _reshaped |= car.Take(new(b.At, b.Way, b.Speed, b.Wide, b.High));
        DamageTook = (Stopwatch.GetElapsedTime(began).TotalMilliseconds, DamageTook.Model);
    }

    internal void Repair()
    {
        _damage.Remove(_cars[_driven].File);
        _reshaped = true;
    }

    /// <summary>Draws the car as it is bent now.</summary>
    void Dress()
    {
        if (!_reshaped) return;
        _reshaped = false;
        Undress();
        if (Damaged is not { } car) return;
        long began = Stopwatch.GetTimestamp();
        var body = _scene.Cars[_driven].Body;
        var bent = _bends[_cars[_driven].File].Result.Model(work => work(GraphicsDevice), car);
        _dressed = (_driven, body.Model, bent);
        body.Become(bent);
        DamageTook = (DamageTook.Hit, Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    void Undress()
    {
        if (_dressed is not { } d) return;
        _scene.Cars[d.Car].Body.Become(d.Whole);
        d.Bent.Dispose();
        _dressed = null;
    }

    /// <summary>Steam from the hood of a car in a bad state.</summary>
    void Fume(Car car)
    {
        const float from = 50, most = 14;                                // condition, and puffs per second at 0
        if (Damaged is not { } d || d.Condition >= from) return;
        float bad = 1 - d.Condition / from;
        _fumes += (4 + (most - 4) * bad) * (float)CarPhysics.Car.Step;
        if (_fumes < 1) return;
        _fumes = 0;
        var s = car.Latest;
        var (sin, cos) = MathF.SinCos(s.Heading);
        float ahead = car.Values.Length * .40f;
        _effects.Puffs.Add(new(s.Position.X + ahead * cos, s.Position.Y + ahead * sin, s.Height + car.Values.SideHeight + .1f), new(cos * s.Speed * .5f, sin * s.Speed * .5f, 1.6f + bad), PuffKind.Exhaust,
            1.1f + .5f * bad, .22f + .18f * bad, _effects.Time);
    }
}
