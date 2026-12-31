using CarPhysics;
using CityGen;
using Damage;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Traffic;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Quaternion = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// The other cars that were hit, parked ones and those of the traffic. Until then each is a copy among all others of its kind. From then on it is drawn with a
/// model of its own, bent where it was hit, and its copy is below the ground. When there are too many, the one that is farthest away becomes whole again.
/// A truck that the wind carries off loses its boxes when it hits something, or at once in more wind. Those without any other damage share one model.
/// </summary>
sealed class HitCars
{
    public const int Most = CarEffects.Wrecks;

    sealed class One(int body, int place, CarDamage damage)
    {
        public readonly int Body = body, Place = place;                  // its numbers in Movables and in the batches
        public CarDamage Damage = damage;
        public bool Anew;                                               // only the hits in Hits count, and until their shape is ready it looks as it did
        public readonly List<Hit> Hits = [];                            // since the last time that its shape was worked out
        public bool Unloads, Boxless;                                   // the wind takes its boxes, with that shape, or has taken them
        public float Strain;                                            // of all hits so far, before their shape is ready
        public bool Wreck;
        public float Close;                                          // s that it has burnt close to a tree. Below 0: that one is on fire
        public float Due;                                            // share of the next ball of its fire
        public int Side;                                             // where it smokes if it has no hood: 1 for its left
        public Task<Look>? Work;
        public Look? Look;
    }

    sealed record Look(CelModel Model, List<Action<GraphicsDevice>> Upload, Flat Sag, bool DarkLeft, bool DarkRight, bool[] Bare, bool[] Off, bool Burns, float Down, float[] Leans, LostParts.Part[] Lost, Shatter[] Shatters, Flat3 Push, (float Back, float Front) Hood, (Flat3 At, Flat3 Out, Flat3 Cab, Flat3 Foot, Flat3 Under)[] Corners);

    /// <summary>Told about every part that falls off.</summary>
    public Action<Movables.Thrown>? Dropped;
    /// <summary>Told about every hit that leaves something, with the color of the car's paint in the sun and in the shade.</summary>
    public Action<int, Blow, (uint, uint)>? Smashed;
    /// <summary>Asked about every hit that leaves something, before it does: other players have to know. False: it leaves nothing.</summary>
    public Func<int, Blow, bool>? Bends;
    /// <summary>Told about the lamps and panes that break.</summary>
    public Action<int, Shatter[]>? Shattered;
    /// <summary>How easily small parts fall off, see CarDamage.</summary>
    public Func<float> Sheds = () => 1;
    /// <summary>What makes a wreck of a car of the traffic, and what its wheels hold, see CarDamage.</summary>
    public Func<(float GivesUp, float Holds)> Wrecks = () => default;
    /// <summary>Told about a car of the traffic that is a wreck now, or no longer.</summary>
    public Action<int, bool>? Wrecked;
    readonly LostParts _parts;
    readonly ToGraphics _graphics;
    readonly Movables _things;
    readonly Palette _palette;
    readonly Batch[] _batches;
    readonly Batch _bare, _bareTruck;
    readonly Dictionary<string, (Task<BentCar> Bent, CelModel Whole)> _kinds;
    readonly Dictionary<int, One> _cars = [];
    readonly Stack<int> _free;
    readonly PushedCars _pushed;
    readonly Dictionary<int, int> _empty = [];                           // trucks without boxes that aren't bent, and their places in the batch of those
    sealed record Unloaded(CelModel Truck, LostParts.Part[] Boxes, List<Action<GraphicsDevice>> Upload);
    readonly Task<Unloaded> _unloaded;

    public HitCars(ToGraphics graphics, Movables things, Scene scene, LostParts parts)
    {
        (_graphics, _things, _palette, _batches) = (graphics, things, scene.Palette, scene.Bent);
        (_parts, _bare) = (parts, scene.BareWheels!);
        _bareTruck = scene.BareTruckWheels ?? _bare;
        _free = new(Enumerable.Range(0, _batches.Length));
        // a delivery truck is only there with the traffic
        _kinds = CarKind.All.Where(k => !k.Wide || scene.TruckWheels != null)
            .ToDictionary(k => k.Model, k => (Kind(k, scene.Palette), k.Wide ? Array.Find(scene.Things, t => t.Batch.Model.Name == k.Model).Batch.Model : scene.Pushed!.Whole(k.Model)));
        _pushed = scene.Pushed!;
        _unloaded = Beside.Do(Load(_kinds[Truck].Bent));
        things.Hurt = Hurt;
    }

    static readonly Dictionary<string, Task<BentCar>> Made = [];         // they stay the same when the world is another one

    /// <summary>Those that are made already get the colors that materials.txt has now.</summary>
    internal static void Paint(Palette palette) { foreach (var made in Made.Values) Beside.Wait(made).Paint(palette); }

    /// <summary>Made ahead, because that takes a while, and tried once, so that the first hit is as fast as the others.</summary>
    static Task<BentCar> Kind(CarKind kind, Palette palette)
    {
        if (!Made.TryGetValue(kind.Model, out var made))
        {
            Made[kind.Model] = made = Beside.Do(Steps());
            if (Beside.Alone) Beside.Wait(made);                         // while the city loads
        }
        return made;

        IEnumerable<BentCar?> Steps()
        {
            var bent = new BentCar(CityFiles.Model(kind.Model), kind, palette);
            yield return null;
            foreach (var _ in Work(bent, new(bent.Body), [new(new(kind.Nose, 0, .5f), -Flat3.UnitX, 12)], null)) yield return null;
            yield return bent;
        }
    }

    public int Count => _cars.Count;

    const string Truck = "truckbody";
    bool IsTruck(int body) => Things.Model(_things.Kind(body).Name) == Truck;

    /// <summary>A truck without boxes, and the boxes, made ahead.</summary>
    static IEnumerable<Unloaded?> Load(Task<BentCar> truck)
    {
        var bent = Beside.Wait(truck);
        List<Action<GraphicsDevice>> upload = [];
        var car = new CarDamage(bent.Body);
        car.Unload();
        CelModel? model = null;
        foreach (var m in bent.ModelSteps(upload.Add, car))
        {
            model = m;
            yield return null;
        }
        var boxes = LostParts.Of(bent, car, [], null);
        foreach (var b in boxes) upload.AddRange(b.Upload);
        yield return new(model!, Array.ConvertAll(boxes, b => b with { Upload = [], Shared = true }), upload);
    }

    /// <summary>All boxes fly off a truck that has some.</summary>
    void Unload(int body)
    {
        if (_empty.ContainsKey(body)) return;
        if (_cars.TryGetValue(body, out var car))
        {
            car.Unloads |= !car.Boxless;                                 // those that it has left go with its next shape
            car.Boxless = true;
            return;
        }
        var unloaded = Beside.Wait(_unloaded);
        foreach (var work in unloaded.Upload) _graphics(work);
        unloaded.Upload.Clear();
        _pushed.Empty.Become(unloaded.Truck);
        var (at, turn) = _things.Place(body, _things.Origin);
        foreach (var box in unloaded.Boxes) Drop(box, at, turn, _things.Motion(body).Velocity);
        Empty(body);
    }

    void Drop(LostParts.Part part, Flat3 at, Quaternion turn, Flat3 velocity, Flat3 push = default)
    {
        if (Dropped != null && _parts.Drop(part, _things.Origin, at, turn, velocity, push) is { } thrown) Dropped(thrown);
    }

    /// <summary>It is drawn as a truck without boxes from now on.</summary>
    void Empty(int body)
    {
        int place = 0;
        while (_empty.ContainsValue(place)) place++;
        _empty[body] = place;
        _things.Again(body);
    }

    void NotEmpty(int body)
    {
        if (_empty.Remove(body, out int place)) _pushed.Empty.Move(place, SceneRegion.Below(new(Vector4.Zero)), _pushed.Empty.From);
    }

    /// <summary>In percent, 100 for one that nobody hit.</summary>
    public float Condition(int body) => _cars.TryGetValue(body, out var car) ? car.Damage.Condition : 100;

    void Hurt(int body, Blow b)
    {
        if (_things.Kind(body).Guided) return;                           // its own computer says what happens to it
        Hit hit = new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        if (_things.Carried(body) && IsTruck(body)) Unload(body);
        if (hit.Speed <= hit.Harmless) return;
        SlowFrames.Did(FramePart.Physics);
        if (Bends?.Invoke(body, b) != false) Bend(body, b, true);
        SlowFrames.Did(FramePart.Hit);
    }

    /// <summary>What a hit does to a car, also one that another player saw. now: false for one from before.</summary>
    public void Bend(int body, Blow b, bool now)
    {
        if (!_cars.TryGetValue(body, out var car))
        {
            if (_free.Count == 0 && !MakeRoom(body)) return;
            _cars[body] = car = new(body, _free.Pop(), new(Beside.Wait(_kinds[Things.Model(_things.Kind(body).Name)].Bent).Body));
            Limits(body, car.Damage);
            if (car.Boxless = _empty.ContainsKey(body)) car.Damage.Unload();
        }
        car.Hits.Add(new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides));
        car.Strain += CarDamage.Strains(car.Hits[^1]);
        if (CarDamage.Breaks(car.Strain, car.Damage.GivesUp)) Wreck(car, true);
        if (now && Smashed != null) Smashed(body, b, PaintOf(body));
    }

    /// <summary>What the settings say now. Only a car of the traffic becomes a wreck: the parked ones have other names.</summary>
    void Limits(int body, CarDamage damage)
    {
        damage.Sheds = Sheds();
        if (Array.Exists(CarKind.All, k => k.Model == _things.Kind(body).Name)) (damage.GivesUp, damage.Holds) = Wrecks();
    }

    void Wreck(One car, bool wreck)
    {
        if (car.Wreck == wreck) return;
        car.Wreck = wreck;
        Wrecked?.Invoke(car.Body, wreck);
    }

    /// <summary>The hits that it is told of next are all that it has. What has fallen off doesn't fall again.</summary>
    public void Anew(int body)
    {
        if (!_cars.TryGetValue(body, out var car)) return;
        car.Hits.Clear();
        (car.Anew, car.Strain) = (true, 0);
        Wreck(car, false);
    }

    (uint, uint) PaintOf(int body)
    {
        string color = _things.Begins(body).Color;
        if (color == "-") return Beside.Wait(_kinds[Things.Model(_things.Kind(body).Name)].Bent).PaintColor();
        var (light, _, shade) = _palette[color];
        return (light.PackedValue, shade.PackedValue);
    }

    /// <summary>The one that is farthest from the car becomes whole, but a truck stays without boxes. False when this one is farther than all.</summary>
    bool MakeRoom(int body)
    {
        var far = _cars.Values.MaxBy(c => _things.FromCar(c.Body))!;
        if (_things.FromCar(far.Body) < _things.FromCar(body)) return false;
        bool empty = far.Boxless || far.Damage.Off.Any(CarDamage.IsBox);
        Forget(far.Body);
        if (empty) Empty(far.Body);
        return true;
    }

    /// <summary>In short steps, see Beside.</summary>
    static IEnumerable<Look?> Work(BentCar bent, CarDamage car, Hit[] hits, (Color, Color, Color)? paint, bool unloads = false, CarDamage? was = null)
    {
        HashSet<int> before = [.. (was ?? car).Off], broken = (was ?? car).Broken;
        foreach (var h in hits)
        {
            car.Take(h);
            yield return null;
        }
        if (unloads) car.Unload();
        List<Action<GraphicsDevice>> upload = [];
        CelModel? model = null;
        foreach (var m in bent.ModelSteps(upload.Add, car, paint))
        {
            model = m;
            yield return null;
        }
        bool Dark(int side) => car.Body.Lamps.Any(l => car.Lamps.GetValueOrDefault(l.Piece) >= 1 && car.Body.Rest[car.Body.Corners[l.Triangles[0] * 3]].Y * side > 0);
        yield return new(model!, upload, car.Sag + car.Lies.Sag, Dark(1), Dark(-1), Array.ConvertAll(car.Wheels, w => w >= 1), [car.WheelOff(0), car.WheelOff(1), car.WheelOff(2), car.WheelOff(3)], car.Wreck, car.Lies.Down, [car.Leans(0), car.Leans(1), car.Leans(2), car.Leans(3)], LostParts.Of(bent, car, before, paint), car.Shatters(broken), hits.Aggregate(Flat3.Zero, (sum, h) => sum + (h.Way * h.Speed) with { Z = 0 }), car.Hood, HasHood(car.Body.Form) ? [] : [car.FrontCorner(-1), car.FrontCorner(1)]);
    }

    /// <summary>Takes the shapes that are ready and begins those that aren't. wait: for pictures, which are the same every time.</summary>
    public void Follow(bool wait)
    {
        for (int k = 0; k < _things.Awake; k++)
            if (_things.AwakeOne(k) is var i && _things.Unloaded(i) && IsTruck(i)) Unload(i);
        foreach (var car in _cars.Values)
        {
            if (car.Work == null && (car.Hits.Count > 0 || car.Unloads))
            {
                Hit[] hits = [.. car.Hits];
                car.Hits.Clear();
                string color = _things.Begins(car.Body).Color;
                (Color, Color, Color)? paint = color == "-" ? null : _palette[color];
                var bent = _kinds[Things.Model(_things.Kind(car.Body).Name)].Bent.Result;
                var was = car.Damage;
                if (car.Anew)
                {
                    car.Damage = new(was.Body);
                    Limits(car.Body, car.Damage);
                    if (car.Boxless) car.Damage.Unload();
                }
                car.Work = Beside.Do(Work(bent, car.Damage, hits, paint, car.Unloads, was));
                (car.Unloads, car.Anew) = (false, false);
            }
            if (car.Work is { } work && (wait || work.IsCompleted)) Take(car, Beside.Wait(work));
        }
    }

    void Take(One car, Look look)
    {
        car.Work = null;
        foreach (var work in look.Upload) _graphics(work);
        look.Upload.Clear();
        var (at, turn) = _things.Place(car.Body, _things.Origin);
        foreach (var part in look.Lost) Drop(part, at, turn, _things.Motion(car.Body).Velocity, Flat3.Transform(look.Push, turn));
        if (look.Shatters.Length > 0) Shattered?.Invoke(car.Body, look.Shatters);
        NotEmpty(car.Body);                                              // it stands with the bent ones now
        car.Look?.Model.Dispose();
        car.Look = look;
        var batch = _batches[car.Place];
        batch.Become(look.Model);
        // the whole one has all boxes
        batch.Far = car.Damage.Off.Any(CarDamage.IsBox) ? null : _kinds[Things.Model(_things.Kind(car.Body).Name)].Whole;
        _things.Again(car.Body);
    }

    /// <summary>Where to draw its copy among the others. One that is bent stands here instead.</summary>
    public Copy Put(int body, Flat3 at, Quaternion turn, Copy copy, Flat origin)
    {
        if (!_cars.TryGetValue(body, out var car) || car.Look is not { } look)
        {
            if (!_empty.TryGetValue(body, out int place)) return copy;
            _pushed.Empty.Move(place, copy, origin);
            return SceneRegion.Below(copy);
        }
        _batches[car.Place].Move(0, Copy.Turned(at - Flat3.Transform(Flat3.UnitZ * look.Down, turn), turn, copy.Paint.X), origin);
        return SceneRegion.Below(copy);
    }

    /// <summary>Where to draw one of its wheels among the others: front left, front right, rear left, rear right. One without a cap stands here instead. turned: of the wheel on the car, by steering and rolling.</summary>
    public Copy Wheel(int body, int wheel, Flat3 at, Quaternion turn, Quaternion turned, Flat origin)
    {
        if (!_cars.TryGetValue(body, out var car) || car.Look is not { } look) return Copy.Turned(at, turn * turned, 0);
        var copy = Copy.Turned(at, turn * Quaternion.CreateFromAxisAngle(Flat3.UnitX, look.Leans[wheel] * (wheel % 2 == 0 ? 1 : -1)) * turned, 0);
        if (!look.Bare[wheel]) return copy;
        (_things.Kind(body).WheelRadius > CarKind.WheelRadius ? _bareTruck : _bare).Move(car.Place * 4 + wheel, look.Off[wheel] ? SceneRegion.Below(copy) : copy, origin);
        return SceneRegion.Below(copy);
    }

    /// <summary>How far it hangs down for good: pitch and roll.</summary>
    public Flat Sag(int body) => _cars.TryGetValue(body, out var car) && car.Look is { } look ? new(look.Sag.Y, look.Sag.X) : default;

    bool Burns(One car)
    {
        const float within = 300;                                        // m from the driven car
        return car.Look is { Burns: true } && _things.FromCar(car.Body) <= within;
    }

    /// <summary>A car without one that has room for a fire never burns: that would be in its cabin.</summary>
    static bool HasHood(CarForm f) => f.HoodFront - f.HoodBack > .4f;

    /// <summary>
    /// The middle of the fire, ahead on what is left of the hood, and half as wide as it is: smaller where little is left. A cabin never burns: a car without a hood has none,
    /// and no other one while it moves or stands on its nose. What burns already stays in front of the windshield, see Puffs.Guard.
    /// </summary>
    (float Ahead, float Half)? Flames(One car, Quaternion turn)
    {
        const float still = .5f, steep = .25f;                           // m/s, and how far down the nose points, 1 being straight
        var f = car.Damage.Body.Form;
        if (!HasHood(f) || _things.Motion(car.Body).Velocity.Length() > still || Flat3.Transform(Flat3.UnitX, turn).Z < -steep) return null;
        var (back, front) = car.Look!.Hood;
        float half = f.Width * Math.Clamp((front - back) * .6f, .16f, .3f);
        return (back + half * .8f, half);
    }

    /// <summary>The light of those fires, see NightLights.Fires. It flickers, each in its own way.</summary>
    public void Shine(List<Vector4> fires, Flat origin, CarEffects effects)
    {
        fires.Clear();
        foreach (var car in _cars.Values)
        {
            if (!Burns(car)) continue;
            var (at, turn) = _things.Place(car.Body, origin);
            if (Flames(car, turn) is not { } flames) continue;
            at += Flat3.Transform(new(flames.Ahead, 0, 0), turn);
            float t = effects.Time + car.Body * 1.7f;
            fires.Add(new(at.X, at.Y, at.Z, Math.Min(effects.Settings.FireAmount, 1) * (1 + .07f * MathF.Sin(t * 9) + .05f * MathF.Sin(t * 23))));
        }
    }

    /// <summary>Asks for every wreck that burns whether it is close to a tree. After so many seconds of that it sets one on fire, and no other one after it. light: false only asks.</summary>
    public void Light(float seconds, float after, Func<Flat, bool, bool> light)
    {
        foreach (var car in _cars.Values)
        {
            if (car.Close < 0 || !Burns(car)) continue;
            var (at, turn) = _things.Place(car.Body, Flat.Zero);
            if (Flames(car, turn) is not { } flames) continue;
            at += Flat3.Transform(new(flames.Ahead, 0, 0), turn);
            car.Close = light(new(at.X, at.Y), false) ? car.Close + seconds : 0;
            if (car.Close >= after && light(new(at.X, at.Y), true)) car.Close = -1;
        }
    }

    /// <summary>One step of the fire at the front of every wreck near the car, and of its smoke.</summary>
    public void Burn(CarEffects effects)
    {
        foreach (var car in _cars.Values)
        {
            if (!Burns(car)) continue;
            var f = car.Damage.Body.Form;
            var (at, turn) = _things.Leaning(car.Body, effects.Origin, sag: Sag(car.Body));
            Flat3 ahead = Flat3.Transform(Flat3.UnitX, turn), left = Flat3.Transform(Flat3.UnitY, turn), up = Flat3.Transform(Flat3.UnitZ, turn);
            at -= up * car.Look!.Down;
            float top = at.Z + (up.Z * f.Roof + MathF.Abs(ahead.Z) * f.Length + MathF.Abs(left.Z) * f.Width + MathF.Abs(up.Z) * f.Roof) / 2;
            var velocity = _things.Motion(car.Body).Velocity;
            if (HasHood(f))
            {
                var flames = Flames(car, _things.Place(car.Body, effects.Origin).Turn);
                var (x, half) = flames ?? (car.Look.Hood.Back + f.Width * .24f, f.Width * .3f);
                effects.Puffs.Fires!.Guard(car.Place, at + ahead * car.Look.Hood.Back, ahead, top);
                effects.Burn(car.Place, at + ahead * x + up * (f.Belt - .04f - half * .3f), ahead * (half * .4f), left * half, f.Width * .3f, velocity, flames != null, ref car.Due);
                continue;
            }
            // at the front corner that the wind blows away from, or the upper one if it lies on its side: from ahead of the windshield the smoke would go through the cabin.
            // A little wind the other way doesn't change that, because what is in the air goes along
            float to = MathF.Abs(left.Z) > .5f ? left.Z * 9 : Flat.Dot(effects.Puffs.Wind, new(left.X, left.Y));
            if (car.Side == 0 || to * car.Side < -2) car.Side = to < 0 ? -1 : 1;
            // from the bent bodywork itself, low at that corner, and from there up outside of both the windshield and the window
            var corner = car.Look.Corners[car.Side > 0 ? 1 : 0];
            Flat3 way = Flat3.Transform(corner.Out, turn), along = Flat3.Transform(new(corner.Out.Y, -corner.Out.X, 0), turn);
            effects.Puffs.Fires!.Guard(car.Place, On(corner.Cab), way, top, On(corner.Foot), Flat3.Transform(corner.Under, turn));
            effects.Burn(car.Place, On(corner.At), way * .1f, along * .3f, .4f, velocity, false, ref car.Due);
            Flat3 On(Flat3 p) => at + Flat3.Transform(p, turn);
        }
    }

    /// <summary>The lamps on this side, 1 for the left one, no longer light up.</summary>
    public bool Dark(int body, int side) => _cars.TryGetValue(body, out var car) && car.Look is { } look && (side > 0 ? look.DarkLeft : look.DarkRight);

    /// <summary>It is whole again, as when a car of the traffic leaves the world and comes back as another one.</summary>
    public void Forget(int body)
    {
        NotEmpty(body);
        if (!_cars.Remove(body, out var car)) return;
        Wreck(car, false);
        var batch = _batches[car.Place];
        (batch.Far, var whole) = (null, _kinds[Things.Model(_things.Kind(body).Name)].Whole);
        batch.Become(whole);
        batch.Move(0, SceneRegion.Below(new(Vector4.Zero)), batch.From);
        for (int i = 0; i < 4; i++) foreach (var bare in new[] { _bare, _bareTruck }) bare.Move(car.Place * 4 + i, SceneRegion.Below(new(Vector4.Zero)), bare.From);
        car.Look?.Model.Dispose();
        _free.Push(car.Place);
        _things.Again(body);
    }

    public void Clear()
    {
        foreach (int body in _cars.Keys.Concat(_empty.Keys).ToArray()) Forget(body);
    }
}
