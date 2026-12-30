using System.Numerics;
using CarPhysics;
using CityGen;
using Damage;
using Effects;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>The car that is driven bends where it is hit. Every car keeps its damage until it is repaired.</summary>
public sealed partial class CityGame
{
    readonly Dictionary<string, Task<BentCar>> _bends = new();           // by file: made ahead, because that takes a while
    readonly Dictionary<string, CarDamage> _damage = new();
    readonly Dictionary<string, BentLook> _looks = new();
    readonly List<Hit> _hits = new();                                    // since the last time that the shape was worked out
    Task<BentLook>? _bending;                                                // off the thread that draws, because it takes longer than a frame
    (int Car, CelModel Whole, BentLook Look)? _dressed;                      // which car of the scene looks bent now

    float _fumes;

    /// <summary>What is drawn of a damaged car. Upload: what is left to do for the graphics card.</summary>
    sealed record BentLook(string File, CelModel Model, List<Action<GraphicsDevice>> Upload, Vector2 Sag, bool[] Bare, float[] Leans, float Condition, LostParts.Part[] Lost);

    BentLook? Damaged => _looks.GetValueOrDefault(_cars[_driven].File);
    internal float Condition => Damaged?.Condition ?? 100;

    /// <summary>Makes what the car needs to bend, and tries it once so that the first hit is as fast as the others.</summary>
    void PrepareDamage()
    {
        var (file, values) = _cars[_driven];
        if (_bends.ContainsKey(file)) return;
        var palette = _scene.Palette;
        _bends[file] = Beside.Do(Steps());
        if (Beside.Alone) Beside.Wait(_bends[file]);                     // while the city loads

        IEnumerable<BentCar?> Steps()
        {
            var bend = new BentCar(CityFiles.Model(values.Body), values, palette);
            yield return null;
            foreach (var _ in Bend(file, bend, new CarDamage(bend.Body), [new(new(values.Length / 2, 0, .5f), -Vector3.UnitX, 12)])) yield return null;
            yield return bend;
        }
    }

    /// <summary>All cars that are damaged, and those that can be, get the colors that materials.txt has now.</summary>
    void Repaint(Palette palette)
    {
        Finish();
        Undress();
        HitCars.Paint(palette);
        foreach (var bend in _bends.Values) Beside.Wait(bend).Paint(palette);
        foreach (var (file, car) in _damage)
        {
            var look = Bend(file, _bends[file].Result, car, []).Last()!;
            foreach (var work in look.Upload) work(GraphicsDevice);
            look.Upload.Clear();
            _looks[file].Model.Dispose();
            _looks[file] = look;
        }
    }

    LostParts? _lost;

    /// <summary>Called when the car shows a hit, with its condition.</summary>
    public Action<float>? Dented;

    void Dropped(Movables.Thrown part) => Session?.Note(Things.ToText(part));

    internal void Struck(Blow b)
    {
        Hit hit = new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        if (hit.Speed > hit.Harmless) _hits.Add(hit);
    }

    /// <summary>In short steps, see Beside.</summary>
    static IEnumerable<BentLook?> Bend(string file, BentCar bend, CarDamage car, Hit[] hits)
    {
        HashSet<int> before = [.. car.Off];
        foreach (var h in hits)
        {
            car.Take(h);
            yield return null;
        }
        List<Action<GraphicsDevice>> upload = [];
        CelModel? model = null;
        foreach (var m in bend.ModelSteps(upload.Add, car))
        {
            model = m;
            yield return null;
        }
        yield return new(file, model!, upload, car.Sag, Array.ConvertAll(car.Wheels, w => w >= 1), [car.Leans(0), car.Leans(1), car.Leans(2), car.Leans(3)], car.Condition, LostParts.Of(bend, car, before, null));
    }

    internal void Repair()
    {
        Finish();
        Undress();
        _hits.Clear();
        _damage.Remove(_cars[_driven].File);
        if (_looks.Remove(_cars[_driven].File, out var look)) look.Model.Dispose();
    }

    /// <summary>Draws the car as it is bent, a frame or two after the hit.</summary>
    void Dress()
    {
        string file = _cars[_driven].File;
        if (_bending is { IsCompleted: true }) Finish();
        if (_bending == null && _hits.Count > 0)
        {
            Hit[] hits = [.. _hits];
            _hits.Clear();
            var bend = _bends[file];
            _bending = Beside.Do(Steps());

            IEnumerable<BentLook?> Steps()
            {
                var bent = Beside.Wait(bend);
                if (!_damage.TryGetValue(file, out var car)) _damage[file] = car = new(bent.Body);
                foreach (var look in Bend(file, bent, car, hits)) yield return look;
            }
            if (_runs.Active) Finish();                                  // the same pictures every time
        }
        if (_dressed?.Look == Damaged) return;
        Undress();
        if (Damaged is not { } look) return;
        var body = _scene.Cars[_driven].Body;
        _dressed = (_driven, body.Model, look);
        body.Become(look.Model);
    }

    /// <summary>Waits for the shape that is being worked out, and takes it.</summary>
    void Finish()
    {
        if (_bending == null) return;
        var look = Beside.Wait(_bending);
        _bending = null;
        foreach (var work in look.Upload) work(GraphicsDevice);
        look.Upload.Clear();
        var s = _car.State.Drawn(_car.Values);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, s.Roll);
        foreach (var part in look.Lost)
            if (_lost != null) Dropped(_lost.Drop(part, s.Origin, new(s.Position, s.Height), turn, new Vector3(MathF.Cos(s.Heading), MathF.Sin(s.Heading), 0) * s.Speed));
        _looks.Remove(look.File, out var old);
        _looks[look.File] = look;
        Dented?.Invoke(look.Condition);
        if (old == null) return;
        if (_dressed?.Look == old) Undress();
        old.Model.Dispose();
    }

    void Undress()
    {
        if (_dressed is not { } d) return;
        _scene.Cars[d.Car].Body.Become(d.Whole);
        _dressed = null;
    }

    /// <summary>Steam from the hood of a car in a bad state: clouds of a few puffs each, that swell while they rise and then get thin.</summary>
    void Fume(Car car)
    {
        const float from = 50;                                           // condition
        if (Damaged is not { } d || d.Condition >= from) return;
        float bad = 1 - d.Condition / from;
        _fumes += (5 + 3 * bad + MathF.Abs(car.Latest.Speed)) * (float)CarPhysics.Car.Step;             // closer together the faster it goes, so that they stay one cloud
        if (_fumes < 1) return;
        _fumes = 0;
        var s = car.Latest.Drawn(car.Values);
        var (sin, cos) = MathF.SinCos(s.Heading);
        float ahead = car.Values.Length * .40f, left = car.Values.Width * .3f;       // to one side, so that the road ahead stays in view
        // it leaves with the car, and the air stops it
        Vector3 at = new(s.Position.X + ahead * cos - left * sin, s.Position.Y + ahead * sin + left * cos, s.Height + car.Values.SideHeight), way = new(cos * s.Speed * .9f, sin * s.Speed * .9f, 1.5f + .6f * bad);
        for (int k = 0; k < 3; k++)
        {
            var (y, x) = MathF.SinCos(_cloud++ * 2.4f);
            _effects.Puffs.Add(at + new Vector3(x, y, .6f * k / 3) * .11f, way + new Vector3(x, y, 0) * .25f, PuffKind.Wisp, .9f + .5f * bad, (.10f + .10f * bad) * (1 - .15f * k), _effects.Time);
        }
    }

    int _cloud;                                                          // puffs of the hood so far
}
