using System.Diagnostics;
using System.Numerics;
using CarPhysics;
using CityGen;
using Damage;
using Effects;
using Microsoft.Xna.Framework.Graphics;
using Stories;
using Color = Microsoft.Xna.Framework.Color;

namespace CityCelTest;

/// <summary>The car that is driven bends where it is hit. Every car keeps its damage until it is repaired.</summary>
public sealed partial class CityGame
{
    readonly Dictionary<string, Task<Tuple<uint, uint>>> _paints = new();
    readonly Dictionary<(string File, LoadSize? Load), Task<BentCar>> _bends = new();         // with what the car carries: made ahead, because that takes a while
    readonly Dictionary<(string File, LoadSize? Load), Task<RainSkin>> _skins = new();        // of the whole cars
    readonly Dictionary<(string File, LoadSize Load), (Task<CelModel> Model, List<Action<GraphicsDevice>> Upload)> _loaded = new();      // the whole cars with what they carry
    LoadSize? _load;                                                     // what the driven car carries, as far as it can be seen
    readonly Dictionary<string, CarDamage> _damage = new();
    readonly Dictionary<string, BentLook> _looks = new();
    readonly List<Hit> _hits = new();                                    // since the last time that the shape was worked out
    long _struck;                                                        // when the first of them was
    (BentLook Of, Task<RainSkin> Skin, long Began)? _skinning;                       // of a bent car, see Skin
    Task<BentLook>? _bending;                                                // off the thread that draws, because it takes longer than a frame
    (int Car, CelModel Whole, CelModel Shown)? _dressed;                     // which car of the scene looks bent or carries something now

    /// <summary>What is drawn of a damaged car. Upload: what is left to do for the graphics card.</summary>
    internal sealed record BentLook(string File, CelModel Model, List<Action<GraphicsDevice>> Upload, Vector2 Sag, bool[] Bare, float[] Leans, float Condition, Outlet[] Pipes, LostParts.Part[] Lost, Shatter[] Shatters)
    {
        /// <summary>For the rain, maybe still of an earlier hit. Fits: it is made of this model.</summary>
        public RainSkin? Skin;
        public bool Fits;
        /// <summary>Another hit or a repair came, and nobody needs its skin any more.</summary>
        public volatile bool Over;
        /// <summary>For the recording, until it is shown: when the first hit was, how many there were, and the milliseconds that each part took.</summary>
        public (long Struck, int Hits, double Waited, double Prepared, double Bending, double Model)? Took;
        public LoadSize? Load;
        /// <summary>The lamps that shine while it brakes, for a car of another player.</summary>
        public CelModel? Brakes;
        /// <summary>The lamps that blink on the left and on the right, see BentCar.Signal.</summary>
        public CelModel?[] Signals = [null, null];
        /// <summary>It is a wreck, see CityWrecks: the wheels that are off, how far its middle is down because of them, and where it burns.</summary>
        public bool Wreck => Fire != null;
        public bool[] Off = new bool[4];
        public float Down;
        public WreckFire.Shape? Fire;

        public void Dispose()
        {
            Model.Dispose();
            Brakes?.Dispose();
            foreach (var lamp in Signals) lamp?.Dispose();
        }
    }

    BentLook? Damaged => _looks.GetValueOrDefault(_cars[_driven].File);
    internal float Condition => Damaged?.Condition ?? 100;

    /// <summary>Makes what the car needs to bend, and tries it once so that the first hit is as fast as the others.</summary>
    void PrepareDamage() => PrepareDamage(_driven);

    void PrepareDamage(int which, LoadSize? load = null)
    {
        var (file, values) = _cars[which];
        if (_bends.ContainsKey((file, load))) return;
        var palette = _scene.Palette;
        string? on = load is { } size ? CityFiles.Model(CityFiles.Load(values, size)!) : null;
        if (load == null) _paints[file] = Beside.Do(Paint());
        _bends[(file, load)] = Beside.Do(Steps());
        var whole = load == null ? Task.FromResult(_scene.Cars[which].Body.Model) : LoadedModel(which, load.Value).Model;
        _skins[(file, load)] = Beside.Do(Skin());
        if (Beside.Alone && load == null) (_, _) = (Beside.Wait(_bends[(file, load)]), Beside.Wait(_skins[(file, load)]));                     // while the city loads

        IEnumerable<RainSkin?> Skin() { foreach (var skin in RainSkin.Of(Beside.Wait(whole))) yield return skin; }

        // the color of its chips, long before all of it can bend
        IEnumerable<Tuple<uint, uint>> Paint() { yield return BentCar.PaintOf(CityFiles.Model(values.Body), palette).ToTuple(); }

        IEnumerable<BentCar?> Steps()
        {
            var bend = new BentCar(CityFiles.Model(CityFiles.Body(values, load)), values, palette, on);
            yield return null;
            foreach (var _ in Bend(file, bend, new CarDamage(bend.Body), [new(new(values.Length / 2, 0, .5f), -Vector3.UnitX, 12)])) yield return null;
            yield return bend;
        }
    }

    /// <summary>A whole car with a package on it, read beside the game when it is first needed.</summary>
    (Task<CelModel> Model, List<Action<GraphicsDevice>> Upload) LoadedModel(int which, LoadSize load)
    {
        var (file, values) = _cars[which];
        if (_loaded.TryGetValue((file, load), out var known)) return known;
        List<Action<GraphicsDevice>> upload = [];
        return _loaded[(file, load)] = (Beside.Do(CelModel.Steps(upload.Add, CityFiles.Model(CityFiles.Body(values, load)), _scene.Palette, CityFiles.Model(CityFiles.Load(values, load)!))), upload);
    }

    /// <summary>The same, once it can be drawn. Until then null.</summary>
    CelModel? WithLoad(int which, LoadSize load)
    {
        var (model, upload) = LoadedModel(which, load);
        if (_runs.Active) Beside.Wait(model);                            // the same pictures every time
        if (!model.IsCompleted) return null;
        foreach (var work in upload) work(GraphicsDevice);
        upload.Clear();
        return Beside.Wait(model);
    }

    /// <summary>What the car carries for the quests, unless it is out of sight in there.</summary>
    LoadSize? Carries(int which) => _story.Carries is { } size && CityFiles.Load(_cars[which].Values, size) != null ? size : null;

    /// <summary>All cars that are damaged, and those that can be, get the colors that materials.txt has now.</summary>
    void Repaint(Palette palette)
    {
        Finish();
        Undress();
        HitCars.Paint(palette);
        foreach (var (model, _) in _loaded.Values) Beside.Wait(model).Dispose();
        ForgetSignals();
        _loaded.Clear();                                                 // read again, in the new colors
        foreach (var ((file, load), bend) in _bends)
        {
            Beside.Wait(bend).Paint(palette);
            if (load == null) _paints[file] = Task.FromResult(bend.Result.PaintColor().ToTuple());
        }
        foreach (string file in _damage.Keys) Repaint(file);
    }

    /// <summary>This damaged car gets a new model, in the colors that it has now.</summary>
    void Repaint(string file)
    {
        var load = _looks[file].Load;
        var look = Bend(file, _bends[(file, load)].Result, _damage[file], [], OwnCoat(_cars.FindIndex(c => c.File == file))).Last()!;
        look.Load = load;
        foreach (var work in look.Upload) work(GraphicsDevice);
        look.Upload.Clear();
        (look.Skin, _looks[file].Over) = (_looks[file].Skin, true);
        _looks[file].Dispose();
        _looks[file] = look;
    }

    LostParts? _lost;

    /// <summary>Called when the car shows a hit, with its condition.</summary>
    public Action<float>? Dented;

    void Dropped(Movables.Thrown part) => Session?.Note(Things.ToText(part));

    internal void Struck(Blow b)
    {
        Hit hit = new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        Session?.Hit(_cars[_driven].File, hit);
        KnockOf(b);
        if (hit.Speed <= hit.Harmless) return;
        SlowFrames.Did(FramePart.Physics);
        TellHit(hit);
        if (_hits.Count == 0) _struck = Stopwatch.GetTimestamp();
        _hits.Add(hit);
        Smash(b);
        SlowFrames.Did(FramePart.Hit);
    }

    /// <summary>In short steps, see Beside.</summary>
    /// <param name="wreck">It is out, see CarDamage.MakeWreck.</param>
    internal static IEnumerable<BentLook?> Bend(string file, BentCar bend, CarDamage car, Hit[] hits, Coat? paint = null, bool brakes = false, (float GivesUp, float Holds)? wreck = null)
    {
        long began = Stopwatch.GetTimestamp();
        HashSet<int> before = [.. car.Off], broken = car.Broken;
        foreach (var h in hits)
        {
            car.Take(h);
            yield return null;
        }
        if (wreck is { } w)
        {
            car.MakeWreck(w.GivesUp, w.Holds);
            yield return null;
        }
        long bent = Stopwatch.GetTimestamp();
        List<Action<GraphicsDevice>> upload = [];
        CelModel? model = null;
        foreach (var m in bend.ModelSteps(upload.Add, car, paint))
        {
            model = m;
            yield return null;
        }
        yield return new(file, model!, upload, car.Sag + car.Lies.Sag, Array.ConvertAll(car.Wheels, w => w >= 1), [car.Leans(0), car.Leans(1), car.Leans(2), car.Leans(3)], car.Condition, bend.Outlets(car), LostParts.Of(bend, car, before, paint), car.Shatters(broken))
        {
            // the lamps of a wreck are dark
            Brakes = brakes && !car.Wreck ? bend.Brakes(upload.Add, car) : null,
            Signals = car.Wreck ? [null, null] : [bend.Signal(upload.Add, car, 1), bend.Signal(upload.Add, car, -1)],
            Off = [car.WheelOff(0), car.WheelOff(1), car.WheelOff(2), car.WheelOff(3)],
            Down = car.Lies.Down,
            Fire = car.Wreck ? WreckFire.Shape.Of(car) : null,
            Took = (0, hits.Length, 0, 0, Stopwatch.GetElapsedTime(began, bent).TotalMilliseconds, Stopwatch.GetElapsedTime(bent).TotalMilliseconds)
        };
    }

    /// <summary>What the rain hits of the driven car. That of a bent one takes a while, so it is only made in rain or hail, one at a time,
    /// and until then there is the one of an earlier hit or of the whole car.</summary>
    RainSkin? Skin()
    {
        string file = _cars[_driven].File;
        var whole = _skins[(file, _load)];
        if (_runs.Active) Beside.Wait(whole);                            // the same pictures every time
        if (Falls > 0 && Damaged is { Fits: false } bent)
        {
            if (_skinning == null) (_skinning, bent.Fits) = ((bent, Beside.Do(Steps(bent)), Stopwatch.GetTimestamp()), true);
            if (_runs.Active) Beside.Wait(_skinning.Value.Skin);
        }
        if (_skinning is { Skin.IsCompleted: true } made)
        {
            if (!made.Of.Over)
            {
                made.Of.Skin = made.Skin.Result;
                Session?.Skinned(made.Of.File, Stopwatch.GetElapsedTime(made.Began).TotalMilliseconds);
            }
            _skinning = null;
        }
        return Damaged?.Skin ?? (whole.IsCompleted ? whole.Result : null);

        static IEnumerable<RainSkin?> Steps(BentLook bent)
        {
            foreach (var skin in RainSkin.Of(bent.Model, .02f))
            {
                yield return bent.Over ? new([]) : skin;
                if (bent.Over) yield break;
            }
        }
    }

    internal void Repair()
    {
        Finish();
        Undress();
        _hits.Clear();
        _damage.Remove(_cars[_driven].File);
        TellCar();
        if (!_looks.Remove(_cars[_driven].File, out var look)) return;
        look.Over = true;
        look.Dispose();
    }

    /// <summary>Draws the car as it is bent, a frame or two after the hit, and with what it carries.</summary>
    void Dress()
    {
        string file = _cars[_driven].File;
        if (_bending is { IsCompleted: true }) Finish();
        if (Carries(_driven) is var load && load != _load)
        {
            _load = load;
            TellLoad();
        }
        PrepareDamage(_driven, _load);
        var wreck = OwnWreck;
        if (_bending == null && (_hits.Count > 0 || Damaged is { } now && now.Load != _load || wreck != null && Damaged is not { Wreck: true }))
        {
            Hit[] hits = [.. _hits];
            _hits.Clear();
            var bend = _bends[(file, load)];
            var paint = OwnCoat(_driven);
            long struck = hits.Length > 0 ? _struck : 0, began = Stopwatch.GetTimestamp();
            _bending = Beside.Do(Steps());

            IEnumerable<BentLook?> Steps()
            {
                var bent = Beside.Wait(bend);
                double prepared = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
                // with something else on it, it is another body that had the same hits
                if (!_damage.TryGetValue(file, out var car) || car.Body != bent.Body) _damage[file] = car = new(bent.Body, car?.Events, _effects.Settings.PartsAmount);
                car.Sheds = _effects.Settings.PartsAmount;
                foreach (var look in Bend(file, bent, car, hits, paint, wreck: wreck))
                {
                    if (look?.Took is { } took) look.Took = took with { Struck = struck, Waited = Stopwatch.GetElapsedTime(struck, began).TotalMilliseconds, Prepared = prepared };
                    if (look != null) look.Load = load;
                    yield return look;
                }
            }
            if (_runs.Active) Finish();                                  // the same pictures every time
        }
        var shown = Damaged?.Model ?? (_load is { } size ? WithLoad(_driven, size) : null);
        if (_dressed?.Shown == shown) return;
        Undress();
        if (shown == null) return;
        var body = _scene.Cars[_driven].Body;
        _dressed = (_driven, body.Model, shown);
        body.Become(shown);
        if (Damaged is not { } look) return;
        if (look.Took is { Struck: > 0 } t) Session?.Bent(file, t.Hits, Stopwatch.GetElapsedTime(t.Struck).TotalMilliseconds, t.Waited, t.Prepared, t.Bending, t.Model);
        look.Took = null;
    }

    /// <summary>Waits for the shape that is being worked out, and takes it.</summary>
    void Finish()
    {
        if (_bending == null) return;
        var look = Beside.Wait(_bending);
        _bending = null;
        SlowFrames.Did(FramePart.Dress);
        foreach (var work in look.Upload) work(GraphicsDevice);
        look.Upload.Clear();
        SlowFrames.Did(FramePart.Upload);
        var s = _car.State.Drawn(_car.Values);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, s.Heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, s.Roll);
        foreach (var part in look.Lost)
            if (_lost?.Drop(part, s.Origin, new(s.Position, s.Height), turn, new Vector3(MathF.Cos(s.Heading), MathF.Sin(s.Heading), 0) * s.Speed) is { } thrown) Dropped(thrown);
        if (look.Shatters.Length > 0 && look.File == _cars[_driven].File && Pose() is var pose) Shatter(look.Shatters, pose.At, pose.Turn, pose.Velocity);
        SlowFrames.Did(FramePart.Fall);
        _looks.Remove(look.File, out var old);
        look.Skin = old?.Skin;
        _looks[look.File] = look;
        Dented?.Invoke(look.Condition);
        if (old == null) return;
        if (_dressed?.Shown == old.Model) Undress();
        old.Over = true;
        old.Dispose();
    }

    /// <summary>The model of a car of the scene without its dents and what it carries.</summary>
    CelModel Whole(int car) => _dressed is { } d && d.Car == car ? d.Whole : _scene.Cars[car].Body.Model;

    void Undress()
    {
        if (_dressed is not { } d) return;
        _scene.Cars[d.Car].Body.Become(d.Whole);
        _dressed = null;
    }

    /// <summary>Exhaust from the pipes as they are drawn, and steam from the hood of a car in a bad state.</summary>
    void Smoke(Car car)
    {
        const float from = 50;                                           // condition
        (_effects.Sag, _effects.Pipes) = (Damaged?.Sag ?? default, Damaged?.Pipes);
        _effects.Water.Rain = _rain.Falls;
        _effects.Step(car);
        if (Condition < from && !IsWreck(Me)) _effects.Fume(car, 1 - Condition / from);          // a wreck burns or smokes instead, as those of the traffic
        _hitCars?.Burn(_effects);
        BurnPlayers();
    }
}
