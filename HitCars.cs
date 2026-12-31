using CarPhysics;
using CityGen;
using Damage;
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
/// </summary>
sealed class HitCars
{
    public const int Most = 24;

    sealed class One(int body, int place, CarDamage damage)
    {
        public readonly int Body = body, Place = place;                  // its numbers in Movables and in the batches
        public readonly CarDamage Damage = damage;
        public readonly List<Hit> Hits = [];                            // since the last time that its shape was worked out
        public Task<Look>? Work;
        public Look? Look;
    }

    sealed record Look(CelModel Model, List<Action<GraphicsDevice>> Upload, Flat Sag, bool DarkLeft, bool DarkRight, bool[] Bare, float[] Leans, LostParts.Part[] Lost, Flat3 Push);

    /// <summary>Told about every part that falls off.</summary>
    public Action<Movables.Thrown>? Dropped;
    readonly LostParts _parts;
    readonly ToGraphics _graphics;
    readonly Movables _things;
    readonly Palette _palette;
    readonly Batch[] _batches;
    readonly Batch _bare;
    readonly Dictionary<string, (Task<BentCar> Bent, CelModel Whole)> _kinds;
    readonly Dictionary<int, One> _cars = [];
    readonly Stack<int> _free;

    public HitCars(ToGraphics graphics, Movables things, Scene scene, LostParts parts)
    {
        (_graphics, _things, _palette, _batches) = (graphics, things, scene.Palette, scene.Bent);
        (_parts, _bare) = (parts, scene.BareWheels!);
        _free = new(Enumerable.Range(0, _batches.Length));
        _kinds = CarKind.All.ToDictionary(k => k.Model, k => (Kind(k, scene.Palette), scene.Pushed!.Whole(k.Model)));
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

    /// <summary>In percent, 100 for one that nobody hit.</summary>
    public float Condition(int body) => _cars.TryGetValue(body, out var car) ? car.Damage.Condition : 100;

    void Hurt(int body, Blow b)
    {
        Hit hit = new(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
        if (hit.Speed <= hit.Harmless) return;
        if (!_cars.TryGetValue(body, out var car))
        {
            if (_free.Count == 0) Forget(_cars.Values.MaxBy(c => Flat.Distance(Where(c.Body), Where(body)))!.Body);
            _cars[body] = car = new(body, _free.Pop(), new(Beside.Wait(_kinds[Things.Model(_things.Kind(body).Name)].Bent).Body));
        }
        car.Hits.Add(hit);
    }

    Flat Where(int body) => _things.Place(body, default).At is var at ? new(at.X, at.Y) : default;

    /// <summary>In short steps, see Beside.</summary>
    static IEnumerable<Look?> Work(BentCar bent, CarDamage car, Hit[] hits, (Color, Color, Color)? paint)
    {
        HashSet<int> before = [.. car.Off];
        foreach (var h in hits)
        {
            car.Take(h);
            yield return null;
        }
        List<Action<GraphicsDevice>> upload = [];
        CelModel? model = null;
        foreach (var m in bent.ModelSteps(upload.Add, car, paint))
        {
            model = m;
            yield return null;
        }
        bool Dark(int side) => car.Body.Lamps.Any(l => car.Lamps.GetValueOrDefault(l.Piece) >= 1 && car.Body.Rest[car.Body.Corners[l.Triangles[0] * 3]].Y * side > 0);
        yield return new(model!, upload, car.Sag, Dark(1), Dark(-1), Array.ConvertAll(car.Wheels, w => w >= 1), [car.Leans(0), car.Leans(1), car.Leans(2), car.Leans(3)], LostParts.Of(bent, car, before, paint), hits.Aggregate(Flat3.Zero, (sum, h) => sum + (h.Way * h.Speed) with { Z = 0 }));
    }

    /// <summary>Takes the shapes that are ready and begins those that aren't. wait: for pictures, which are the same every time.</summary>
    public void Follow(bool wait)
    {
        foreach (var car in _cars.Values)
        {
            if (car.Work == null && car.Hits.Count > 0)
            {
                Hit[] hits = [.. car.Hits];
                car.Hits.Clear();
                string color = _things.Begins(car.Body).Color;
                (Color, Color, Color)? paint = color == "-" ? null : _palette[color];
                var bent = _kinds[Things.Model(_things.Kind(car.Body).Name)].Bent.Result;
                car.Work = Beside.Do(Work(bent, car.Damage, hits, paint));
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
        foreach (var part in look.Lost) Dropped?.Invoke(_parts.Drop(part, _things.Origin, at, turn, _things.Motion(car.Body).Velocity, Flat3.Transform(look.Push, turn)));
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
        if (!_cars.TryGetValue(body, out var car) || car.Look is not { } look) return copy;
        _batches[car.Place].Move(0, Copy.Turned(at, turn, copy.Paint.X), origin);
        return SceneRegion.Below(copy);
    }

    /// <summary>Where to draw one of its wheels among the others: front left, front right, rear left, rear right. One without a cap stands here instead. turned: of the wheel on the car, by steering and rolling.</summary>
    public Copy Wheel(int body, int wheel, Flat3 at, Quaternion turn, Quaternion turned, Flat origin)
    {
        if (!_cars.TryGetValue(body, out var car) || car.Look is not { } look) return Copy.Turned(at, turn * turned, 0);
        var copy = Copy.Turned(at, turn * Quaternion.CreateFromAxisAngle(Flat3.UnitX, look.Leans[wheel] * (wheel % 2 == 0 ? 1 : -1)) * turned, 0);
        if (!look.Bare[wheel]) return copy;
        _bare.Move(car.Place * 4 + wheel, copy, origin);
        return SceneRegion.Below(copy);
    }

    /// <summary>How far it hangs down for good: pitch and roll.</summary>
    public Flat Sag(int body) => _cars.TryGetValue(body, out var car) && car.Look is { } look ? new(look.Sag.Y, look.Sag.X) : default;

    /// <summary>The lamps on this side, 1 for the left one, no longer light up.</summary>
    public bool Dark(int body, int side) => _cars.TryGetValue(body, out var car) && car.Look is { } look && (side > 0 ? look.DarkLeft : look.DarkRight);

    /// <summary>It is whole again, as when a car of the traffic leaves the world and comes back as another one.</summary>
    public void Forget(int body)
    {
        if (!_cars.Remove(body, out var car)) return;
        var batch = _batches[car.Place];
        (batch.Far, var whole) = (null, _kinds[Things.Model(_things.Kind(body).Name)].Whole);
        batch.Become(whole);
        batch.Move(0, SceneRegion.Below(new(Vector4.Zero)), batch.From);
        for (int i = 0; i < 4; i++) _bare.Move(car.Place * 4 + i, SceneRegion.Below(new(Vector4.Zero)), _bare.From);
        car.Look?.Model.Dispose();
        _free.Push(car.Place);
        _things.Again(body);
    }

    public void Clear()
    {
        foreach (int body in _cars.Keys.ToArray()) Forget(body);
    }
}
