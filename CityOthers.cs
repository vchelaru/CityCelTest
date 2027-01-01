using System.Text;
using CarPhysics;
using CityGen;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Online;
using Stories;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>The cars of the other players. Each has batches of its own, with the models of the car it is, and bends by the hits that its own computer tells.</summary>
public sealed partial class CityGame
{
    sealed class Other(Batch body, Batch wheels, Batch bare, Batch brakes, Batch signal)
    {
        public readonly (Batch Body, Batch Wheels, Batch Bare) Batches = (body, wheels, bare);
        public readonly Batch Brakes = brakes;
        public readonly Batch Signal = signal;
        public (int Side, double Since) Blinks;                          // as it came last, and the time here when it began
        public int Type;                                                 // in _cars
        public string? Paint;                                            // the name of its look, as told
        public Extras On;                                                // what is on it, as told
        public Coat? Coat;                                               // that Look has, or will have after Work
        public CarDamage?[] Damage = new CarDamage?[1];                  // of the car that it is now. Work makes it, and may still have that of the one before
        public readonly List<Hit> All = [];                              // since it was whole
        public readonly Queue<(Hit Hit, bool Old)> New = new();          // that it isn't bent by yet
        public Task<BentLook>? Work;
        public Task<BentLook>? Late;                                     // on a car that isn't there any more. Nothing new begins before it is done
        public Rate Parts = new(3, 30);                                  // that may fall off and lie around
        public bool WorksOnOld;                                           // on hits from before this computer was there
        public BentLook? Look;
        public CarState? Pose;
        public readonly WheelWatch Watch = new();
        public Pose Now;                                                 // the same as it came
        public float Prop;                                               // radians that the propeller of its plane has turned
        public double PropAt;
    }

    readonly SortedDictionary<int, Other> _others = [];                  // by the number of the player
    readonly Dictionary<string, CelModel?> _brakes = [];                 // of whole cars, by file
    readonly List<Task<BentLook>> _late = [];                            // their looks, which nobody will see

    /// <summary>The paint that tells a player from the others, on the car that all begin with. Null: the color of the model.</summary>
    string? PaintOf(int type, int player) => player == 0 || _cars[type].File != Basic ? null : Paints[player];
    /// <summary>The number of a paint for a copy, 0 for the color of the model.</summary>
    float NumberOf(string? paint) => paint == null ? 0 : _scene.Palette.Number(paint) + 1;
    /// <summary>The materials of another player's body and roof. Null: the colors of the model.</summary>
    (string? Body, string? Roof) PaintOf(int number, Other o) => _paintPlan.Named(o.Paint) is { } look ? (look.Body, look.Roof) : PaintOf(o.Type, number) is { } paint ? (paint, paint) : default;
    Coat? CoatOf(int number, Other o) => PaintOf(number, o) is (string body, string roof) ? new(_scene.Palette[body], _scene.Palette[roof]) : null;

    /// <summary>The color of the chips that fly off a car.</summary>
    (uint, uint) ChipsOf(int type, (Color Light, Color Mid, Color Shade)? paint) =>
        paint is { } p ? (p.Light.PackedValue, p.Shade.PackedValue) : Beside.Wait(_paints[_cars[type].File]).ToValueTuple();

    /// <summary>Places for all players that can come, in the scene that is there now. Those who are there already stay, with their damage.</summary>
    void MakeOthers(bool show = true)
    {
        var before = _others.ToDictionary(o => o.Key, o => (o.Value.Type, o.Value.Paint, o.Value.On, All: o.Value.All.ToArray()));
        ForgetOthers(false);
        var below = SceneRegion.Below(new(Vector4.Zero));
        Batch Of(CelModel model, int count) => new(model, [.. Enumerable.Repeat(below, count)], true, moves: true);
        for (int i = 0; i < Party.Players; i++)
        {
            var (body, wheels, bare) = _scene.Cars[_driven];
            var other = new Other(Of(body.Model, 1), Of(wheels.Model, 4), Of(bare.Model, 4), new(body.Model, [below], false, moves: true) { Tinted = Tinted.Lamp }, new(body.Model, [below], false, moves: true) { Tinted = Tinted.Lamp });
            other.Batches.Body.GlintStrength = 1;
            _others[i] = other;
            if (!before.TryGetValue(i, out var old)) { Become(other, _driven); continue; }
            Become(other, old.Type);
            (other.Paint, other.On) = (old.Paint, old.On);
            foreach (var hit in old.All) { other.All.Add(hit); other.New.Enqueue((hit, true)); }
        }
        _scene.Others = [.. _others.Values.SelectMany(o => new[] { o.Batches.Body, o.Batches.Wheels, o.Batches.Bare, o.Brakes, o.Signal })];
        if (show) Show(_around);
    }

    void ForgetOthers(bool show = true)
    {
        if (_others.Count == 0) return;
        foreach (var o in _others.Values) Whole(o);
        foreach (int number in _others.Keys) PlaneGone(number);
        _others.Clear();
        foreach (var model in _brakes.Values) model?.Dispose();
        _brakes.Clear();
        _scene.Others = [];
        if (show) Show(_around);
    }

    /// <summary>It is a whole car of this type now, in no look that was told and with nothing on it.</summary>
    void Become(Other o, int type)
    {
        Whole(o);
        (o.Type, o.Paint, o.On) = (type, null, default);
        foreach (var (number, other) in _others) if (other == o) _otherCars?.Be(number, _cars[type].Values);
        PrepareDamage(type);
        var (body, wheels, bare) = _scene.Cars[type];
        o.Batches.Body.Become(WholeOf(type));
        o.Batches.Wheels.Become(wheels.Model);
        o.Batches.Bare.Become(bare.Model);
    }

    void Whole(Other o)
    {
        if (o.Work is { } work)                                          // this may be often, and the game waits for nothing that others say
        {
            o.Late = work;
            _late.Add(work);
        }
        o.All.Clear();
        o.New.Clear();
        (o.Work, o.Damage) = (null, new CarDamage?[1]);
        if (o.Look is { } look) Drop(look);
        o.Look = null;
        if (_scene.Cars.Length > o.Type) o.Batches.Body.Become(WholeOf(o.Type));
    }

    /// <summary>The model of a car without dents and with nothing on it, also of the one that is driven here.</summary>
    CelModel WholeOf(int type) => type == _dressed?.Car ? _dressed.Value.Whole : _scene.Cars[type].Body.Model;

    static void Drop(BentLook look) => look.Dispose();

    /// <summary>Looks that were worked out for nothing.</summary>
    void DropLate()
    {
        for (int i = _late.Count - 1; i >= 0; i--)
        {
            if (!_late[i].IsCompleted) continue;
            if (_late[i].IsCompletedSuccessfully)
            {
                foreach (var part in _late[i].Result.Lost) if (!part.Shared) part.Model.Dispose();
                Drop(_late[i].Result);
            }
            _late.RemoveAt(i);
        }
    }

    /// <summary>What another player says about the car there. Anything may be in it.</summary>
    void OtherDid(in Happening h)
    {
        if (!_others.TryGetValue(h.From, out var o)) return;
        if (h.Kind == Kind.Car)
        {
            string file = Encoding.UTF8.GetString(h.Data);               // only looked for among those that are there
            Become(o, Math.Max(_cars.FindIndex(c => c.File == file), 0));
        }
        else if (h.Kind == Kind.Paint) o.Paint = Encoding.UTF8.GetString(h.Data);      // as the file: only looked for
        else if (h.Kind == Kind.Load) o.On = Extras.Read(h.Data, _cars[o.Type].Values);
        else if (Bump.Read(h.Data) is { } b && o.All.Count < Party.MostHits)
        {
            var hit = new Hit(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides);
            o.All.Add(hit);
            o.New.Enqueue((hit, h.Old));
            if (h.Old || o.Pose is not { } s || Flat.Distance(s.Position, _car.State.Position) > ShardsWithin) return;
            var (at, turn) = Stands(o, s);
            Smash(new Blow(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides), _cars[o.Type].Values.Length, _cars[o.Type].Values.Width, at, turn, o.Now.Velocity, ChipsOf(o.Type, CoatOf(h.From, o)?.Body), false);
        }
    }

    /// <summary>The middle of the car on the ground, and how it is turned.</summary>
    (Flat3 At, System.Numerics.Quaternion Turn) Stands(Other o, CarState s)
    {
        s = s.Drawn(_cars[o.Type].Values);
        return (new(s.Position, s.Height), System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitZ, s.Heading) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitY, s.Pitch) * System.Numerics.Quaternion.CreateFromAxisAngle(Flat3.UnitX, s.Roll));
    }

    static void PutAway(Other o)
    {
        var below = SceneRegion.Below(new(Vector4.Zero));
        foreach (var b in new[] { o.Batches.Body, o.Batches.Wheels, o.Batches.Bare, o.Brakes, o.Signal }) for (int i = 0; i < b.Places.Length; i++) b.Move(i, below, b.From);
    }

    /// <summary>m from its wheels to its top.</summary>
    float RoofOf(Other o) => o.Now.Flies ? 2.7f : _cars[o.Type].Values.RoofHeight;

    /// <summary>Moves all of them to where they are seen now.</summary>
    void FollowOthers()
    {
        if (_party == null) return;
        foreach (var (number, o) in _others)
        {
            if (_otherCars!.Hides(number) && number != Me)               // it stays what it is, with its dents
            {
                o.Pose = null;
                PutAway(o);
                PlaneGone(number);
                continue;
            }
            if (number == Me || _party[number] == null || _otherCars!.Seen(number) is not { } p)
            {
                if (o.Pose == null) continue;
                o.Pose = null;                                           // who left
                Whole(o);
                PutAway(o);
                PlaneGone(number);
                continue;
            }
            o.Now = p;
            var s = new CarState(new((float)(p.X - _origin.X), (float)(p.Y - _origin.Y)), p.Heading, p.Velocity.X * MathF.Cos(p.Heading) + p.Velocity.Y * MathF.Sin(p.Heading), p.WheelAngle, p.Spin, 0, 1,
                p.Height, p.Pitch, p.Roll, p.Wheels + new System.Numerics.Vector4(p.Height), 0, p.Stands, p.WheelAngle, _origin, p.Held);
            o.Pose = s;
            if (p.Flies)
            {
                PutAway(o);
                ShowPlaneOf(number, o);
                continue;
            }
            PlaneGone(number);
            Bend(number, o, s);
            if (o.Look == null && ((Shows(number, o) is var on && on != default ? Fitted(o.Type, on) : null) ?? WholeOf(o.Type)) is var whole && whole != o.Batches.Body.Model) o.Batches.Body.Become(whole);
            var paint = PaintOf(number, o);
            var body = Put(s, _cars[o.Type].Values, o.Look, o.Batches, NumberOf(paint.Body), NumberOf(paint.Roof));
            WatchWheels(o.Watch, "player", number, _cars[o.Type].Values, body, o.Look, o.Batches);
            var lamps = p.Brakes && !IsWreck(number) ? o.Look != null ? o.Look.Brakes : Brakes(o.Type) : null;
            if (lamps != null) o.Brakes.Become(lamps);
            o.Brakes.Move(0, lamps != null ? body : SceneRegion.Below(body), _origin);
            if (p.Signal != o.Blinks.Side) o.Blinks = (p.Signal, _blinkClock);
            ShowSignal(o.Signal, o.Type, o.Look, (_blinkClock - o.Blinks.Since) % TurnSignal.Beat < TurnSignal.Beat * TurnSignal.LitShare ? p.Signal : 0, body);
        }
    }

    /// <summary>Where another player stands, as at the start, the own car goes behind, with room between.</summary>
    void FromOthers()
    {
        if (_otherCars == null) return;
        _otherCars.Move();                                               // the things may have begun anew
        var players = new List<Traffic.Player>();
        _otherCars.Players(players);
        var (here, origin) = (_car.Latest.InWorld, _car.Latest.Origin);
        foreach (var p in players)
        {
            if (Math.Abs(p.X - here.X) + Math.Abs(p.Y - here.Y) > CarApart) continue;
            var there = new Car(_car.Values, _world, _car.Handling) { Things = _car.Things };
            there.Place(new((float)(p.X - origin.X), (float)(p.Y - origin.Y)), p.Heading, p.Height, origin);
            if (CarSwap.Spot(there, _car.Values, CarApart) is { } spot) _car.Place(spot.Position, spot.Heading, spot.Height);
            return;
        }
        if (_car.InThings() && CarSwap.Spot(_car, _car.Values) is { } free) _car.Place(free.Position, free.Heading, free.Height);
    }

    /// <summary>The lamps of a whole car, once it can bend, because that knows where they are.</summary>
    CelModel? Brakes(int type)
    {
        string file = _cars[type].File;
        if (_brakes.TryGetValue(file, out var known)) return known;
        if (_runs.Active) Beside.Wait(_bends[(file, default)]);          // the same pictures every time
        if (_bends[(file, default)] is not { IsCompletedSuccessfully: true } bend) return null;
        return _brakes[file] = bend.Result.Brakes(work => work(GraphicsDevice), new(bend.Result.Body));
    }

    /// <summary>As Dress does with the driven car: off this thread, and shown when it is ready.</summary>
    void Bend(int number, Other o, in CarState s)
    {
        if (o.Work is { } work && (work.IsCompleted || _runs.Active))
        {
            var look = Beside.Wait(work);
            o.Work = null;
            foreach (var upload in look.Upload) upload(GraphicsDevice);
            look.Upload.Clear();
            var (at, turn) = Stands(o, s);
            foreach (var part in look.Lost)
                if (o.WorksOnOld || !o.Parts.May(_partyTime)) { if (!part.Shared) part.Model.Dispose(); }          // it lay somewhere before this computer was there, or there are too many
                else if (_lost?.Drop(part, _origin, at, turn, o.Now.Velocity) is { } thrown) Dropped(thrown);
            if (!o.WorksOnOld && look.Shatters.Length > 0 && Flat.Distance(s.Position, _car.State.Position) < ShardsWithin) Shatter(look.Shatters, at, turn, o.Now.Velocity);
            if (o.Look is { } before) Drop(before);
            o.Look = look;
            o.Batches.Body.Become(look.Model);
        }
        const int most = 50;                                             // hits at once: then it is seen, and the next ones begin
        if (o.Work != null || o.Late is { IsCompleted: false }) return;
        (float, float)? wreck = IsWreck(number) ? Wrecks() : null;
        if (o.New.Count == 0 && (o.Look == null || o.Coat == CoatOf(number, o) && o.Look.On == Shows(number, o)) && (wreck == null || o.Look is { Wreck: true })) return;        // a bent car has its colors and its load in its model, so another one means another model
        List<Hit> hits = [];
        o.WorksOnOld = o.New.TryPeek(out var first) && first.Old;
        o.Coat = CoatOf(number, o);
        while (hits.Count < most && o.New.TryPeek(out var next) && next.Old == o.WorksOnOld) hits.Add(o.New.Dequeue().Hit);
        var own = o.Damage;
        var on = Shows(number, o);
        PrepareDamage(o.Type, on);
        var (file, bends, paint, sheds) = (_cars[o.Type].File, _bends[(_cars[o.Type].File, on)], o.Coat, _effects.Settings.PartsAmount);
        o.Work = Beside.Do(Steps());

        IEnumerable<BentLook?> Steps()
        {
            var bent = Beside.Wait(bends);
            var damage = own[0];
            if (damage?.Body != bent.Body) own[0] = damage = new(bent.Body, damage?.Events, sheds);          // as in Dress
            foreach (var look in Bend(file, bent, damage!, [.. hits], paint, true, wreck))
            {
                if (look != null) look.On = on;
                yield return look;
            }
        }
    }

    /// <summary>Those with their lights on, for the night.</summary>
    (Vector3, float, CarValues, int)[] OthersDriving() => _party == null ? [] : [.. _others.Where(o => o.Value.Pose != null && !o.Value.Now.Flies && !IsWreck(o.Key)).Select(o => o.Value).Select(o => (new Vector3(o.Pose!.Value.Position.X, o.Pose.Value.Position.Y, o.Pose.Value.Height), o.Pose.Value.Heading, _cars[o.Type].Values, o.Look?.HeadOut ?? 0))];

    OnMap[] OnMaps() => _party == null ? [] : [.. _others.Where(o => o.Value.Pose != null && _party[o.Key] != null).Select(o => new OnMap(new((float)o.Value.Now.X, (float)o.Value.Now.Y), o.Value.Now.Heading, ColorOf(o.Key), _party[o.Key]!.Name))];
}
