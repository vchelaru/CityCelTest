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
    readonly Dictionary<(string File, Extras On), Task<BentCar>> _bends = new();         // with what is on the car: made ahead, because that takes a while
    readonly Dictionary<(string File, Extras On), Task<RainSkin>> _skins = new();        // of the whole cars
    readonly Dictionary<(string File, Extras On), (Task<CelModel> Model, List<Action<GraphicsDevice>> Upload)> _fitted = new();      // the whole cars with what is on them
    Extras _on;                                                          // what is on the driven car, as far as it can be seen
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
        public Extras On;
        /// <summary>The lamps that shine while it brakes, for a car of another player.</summary>
        public CelModel? Brakes;
        /// <summary>The headlamps that are out, see BentCar.HeadlampsOut.</summary>
        public int HeadOut;
        /// <summary>The lamps that blink on the left and on the right, see BentCar.Signal.</summary>
        public CelModel?[] Signals = [null, null];
        /// <summary>It is a wreck, see CityWrecks: the wheels that are off, how far its middle is down because of them, and where it burns.</summary>
        public bool Wreck => Fire != null;
        public bool[] Off = new bool[4];
        public float Down;
        /// <summary>How far each wheel arch has moved, see CarDamage.Arch.</summary>
        public Vector3[] Arches = new Vector3[4];
        public WreckFire.Shape? Fire;

        public void Dispose()
        {
            Model.Dispose();
            Brakes?.Dispose();
            foreach (var lamp in Signals) lamp?.Dispose();
        }
    }

    readonly WheelWatch _wheelWatch = new();

    /// <summary>Writes into the recording where the wheels of a player's car are drawn, when that is worth a line.</summary>
    void WatchWheels(WheelWatch watch, string car, int number, CarValues v, in Copy body, BentLook? look, (Batch Body, Batch Wheels, Batch Bare) drawn)
    {
        if (Session is not { } session) return;
        Span<Copy> wheels = stackalloc Copy[4];
        for (int i = 0; i < 4; i++) wheels[i] = (look?.Bare[i] == true ? drawn.Bare : drawn.Wheels).Places[i];
        if (watch.Seen(car, number, Hubs.Of(v), body, wheels, look?.Arches, look?.Off) is { } text) session.Note(text);
    }

    BentLook? Damaged => _looks.GetValueOrDefault(_cars[_driven].File);
    internal float Condition => Damaged?.Condition ?? 100;
    /// <summary>The headlamps of the driven car that are out: 1 the left one, 2 the right one.</summary>
    internal int HeadlampsOut => Damaged?.HeadOut ?? 0;
    /// <summary>How far the lamps of the driven car are on, see Night.CarLights. The light on the road and what a mark says of it read this.</summary>
    float OwnLights => Night.CarLights(_day.Hour, _off || Flies || IsWreck(Me) || HeadlampsOut == 3 ? 0 : _day.Headlights);
    /// <summary>For tests: how far each wheel of the driven car leans, or that its cap or all of it is off.</summary>
    internal string WheelsBent => Damaged is { } d ? string.Join(' ', Enumerable.Range(0, 4).Select(i => d.Off[i] ? "off" : FormattableString.Invariant($"{d.Leans[i]:0.00}{(d.Bare[i] ? "bare" : "")}"))) : "whole";

    /// <summary>Makes what the car needs to bend, and tries it once so that the first hit is as fast as the others.</summary>
    void PrepareDamage() => PrepareDamage(_driven);

    void PrepareDamage(int which, Extras on = default)
    {
        var (file, values) = _cars[which];
        if (_bends.ContainsKey((file, on))) return;
        var palette = _scene.Palette;
        if (on == default) _paints[file] = Beside.Do(Paint());
        _bends[(file, on)] = Beside.Do(Steps());
        var whole = on == default ? Task.FromResult(_scene.Cars[which].Body.Model) : FittedModel(which, on).Model;
        _skins[(file, on)] = Beside.Do(Skin());
        if (Beside.Alone && on == default) (_, _) = (Beside.Wait(_bends[(file, on)]), Beside.Wait(_skins[(file, on)]));                     // while the city loads

        IEnumerable<RainSkin?> Skin() { foreach (var skin in RainSkin.Of(Beside.Wait(whole))) yield return skin; }

        // the color of its chips, long before all of it can bend
        IEnumerable<Tuple<uint, uint>> Paint() { yield return BentCar.PaintOf(CityFiles.Model(values.Body), palette).ToTuple(); }

        IEnumerable<BentCar?> Steps()
        {
            var bend = new BentCar(CityFiles.Model(CityFiles.Body(values, on.Load)), values, palette, CityFiles.On(values, on));
            yield return null;
            foreach (var _ in Bend(file, bend, new CarDamage(bend.Body), [new(new(values.Length / 2, 0, .5f), -Vector3.UnitX, 12)])) yield return null;
            yield return bend;
        }
    }

    /// <summary>A whole car with something on it, read beside the game when it is first needed.</summary>
    (Task<CelModel> Model, List<Action<GraphicsDevice>> Upload) FittedModel(int which, Extras on)
    {
        var (file, values) = _cars[which];
        if (_fitted.TryGetValue((file, on), out var known)) return known;
        List<Action<GraphicsDevice>> upload = [];
        return _fitted[(file, on)] = (Beside.Do(CelModel.Steps(upload.Add, CityFiles.Model(CityFiles.Body(values, on.Load)), _scene.Palette, CityFiles.On(values, on))), upload);
    }

    /// <summary>The same, once it can be drawn. Until then null.</summary>
    CelModel? Fitted(int which, Extras on)
    {
        var (model, upload) = FittedModel(which, on);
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
        foreach (var (model, _) in _fitted.Values) Beside.Wait(model).Dispose();
        ForgetSignals();
        _fitted.Clear();                                                 // read again, in the new colors
        foreach (var ((file, on), bend) in _bends)
        {
            Beside.Wait(bend).Paint(palette);
            if (on == default) _paints[file] = Task.FromResult(bend.Result.PaintColor().ToTuple());
        }
        foreach (string file in _damage.Keys) Repaint(file);
    }

    /// <summary>This damaged car gets a new model, in the colors that it has now.</summary>
    void Repaint(string file)
    {
        var on = _looks[file].On;
        var look = Bend(file, _bends[(file, on)].Result, _damage[file], [], OwnCoat(_cars.FindIndex(c => c.File == file)), true).Last()!;
        look.On = on;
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
        KnockOf(b);
        float all = b.Speed;
        b = Felt(b);
        Hit hit = new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        Session?.Hit(_cars[_driven].File, hit);
        if (b.Speed < all) Session?.Note(FormattableString.Invariant($"bar took={all - b.Speed:0.0} of={all:0.0}"));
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
            HeadOut = bend.HeadlampsOut(car),
            Signals = car.Wreck ? [null, null] : [bend.Signal(upload.Add, car, 1), bend.Signal(upload.Add, car, -1)],
            Off = [car.WheelOff(0), car.WheelOff(1), car.WheelOff(2), car.WheelOff(3)],
            Down = car.Lies.Down,
            Arches = [car.Arch(0), car.Arch(1), car.Arch(2), car.Arch(3)],
            Fire = car.Wreck ? WreckFire.Shape.Of(car) : null,
            Took = (0, hits.Length, 0, 0, Stopwatch.GetElapsedTime(began, bent).TotalMilliseconds, Stopwatch.GetElapsedTime(bent).TotalMilliseconds)
        };
    }

    /// <summary>What the rain hits of the driven car. That of a bent one takes a while, so it is only made in rain or hail, one at a time,
    /// and until then there is the one of an earlier hit or of the whole car.</summary>
    RainSkin? Skin()
    {
        string file = _cars[_driven].File;
        var whole = _skins[(file, _on)];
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

    /// <summary>Every car is whole, also those that nobody drives now.</summary>
    void RepairAll()
    {
        Finish();
        Undress();
        _hits.Clear();
        _damage.Clear();
        foreach (var look in _looks.Values) { look.Over = true; look.Dispose(); }
        _looks.Clear();
    }

    /// <summary>Draws the car as it is bent, a frame or two after the hit, and with what it carries.</summary>
    void Dress()
    {
        string file = _cars[_driven].File;
        if (_bending is { IsCompleted: true }) Finish();
        if (Shows(_driven) is var on && on != _on)
        {
            _on = on;
            TellLoad();
        }
        PrepareDamage(_driven, _on);
        var wreck = OwnWreck;
        if (_bending == null && (_hits.Count > 0 || Damaged is { } now && now.On != _on || wreck != null && Damaged is not { Wreck: true }))
        {
            Hit[] hits = [.. _hits];
            _hits.Clear();
            var bend = _bends[(file, on)];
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
                foreach (var look in Bend(file, bent, car, hits, paint, true, wreck))
                {
                    if (look?.Took is { } took) look.Took = took with { Struck = struck, Waited = Stopwatch.GetElapsedTime(struck, began).TotalMilliseconds, Prepared = prepared };
                    if (look != null) look.On = on;
                    yield return look;
                }
            }
            if (_runs.Active) Finish();                                  // the same pictures every time
        }
        var shown = Damaged?.Model ?? (_on != default ? Fitted(_driven, _on) : null);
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
        bool off = _effects.Off;
        _effects.Off |= Flies;
        _effects.Step(car);
        _effects.Off = off;
        if (Condition < from && !IsWreck(Me) && !Flies) _effects.Fume(car, 1 - Condition / from);          // a wreck burns or smokes instead, as those of the traffic
        _hitCars?.Burn(_effects);
        BurnPlayers();
    }
}
