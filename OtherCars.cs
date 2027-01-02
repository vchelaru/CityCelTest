using CarPhysics;
using Online;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;
using Turn = System.Numerics.Quaternion;

namespace CityCelTest;

/// <summary>
/// The cars of the other players among the things that the own car hits. Every computer decides about its own car only, and for a moment guesses what a hit does to the other one:
/// until the news come, which takes as long as the network does. Both see the hit when they see the cars touch. When one saw it and the other didn't, that one is told. No graphics.
/// </summary>
sealed class OtherCars(Party party, Car car)
{
    const float Step = (float)Car.Step;
    const float Alone = .12f, Back = .5f;                // s after a hit in which the other car moves by itself, and until which it comes back to what its own computer says
    const float Astray = 4, Tangled = 1.3f, Same = .3f;  // m between what is shown and what is told: too far, too far after Back while they touch, and as good as none.
                                                         // Beyond the first two the computers don't agree who is where, and it goes back through everything, or its way there would push others
    const float Returns = .12f, Passes = .25f;           // s in which most of that is made up for, and while it goes through others
    const float Quiet = .1f;                             // s without touching, and a hit is over
    const float Remembers = .6f;                         // s
    const float Touches = 7;                             // m between the middles of two cars, and how far they drive in the time that the news take comes on top
    const float Least = 1;                               // m/s that a hit has to give for the other one to be told
    const double Lately = 1;                             // s: the hit that the news are about was in these
    const double Touching = .4;                          // s after the two met in which a hit of the own car is one by the other, and over which their speed against each other counts
    const double Steady = .3;                            // s over which the other car's speed is measured, and not believed
    const float Bounces = 1.3f, Margin = 3;              // times the speed at which the two met, and m/s on top: more than that no hit gives
    const float Hardest = 40;                            // m/s that this car takes from hits that it didn't see: at once, or in 4 s
    const double PushesAgain = 10;                       // s without pushing any thing here, and the next one is told to Pushes again

    sealed class One(CarValues values)
    {
        public CarValues Values = values;
        public float Mass => Flies ? PlanePhysics.PlaneValues.Cessna172.Mass : Values.Mass;
        public bool There, Awake, Passes, Flies, Hides;      // Hides: it plays, and nobody sees it at the moment
        public Pose Net, Before, Now;                    // as told; and what is shown, in the last two steps
        public (Flat By, float Turn) Off;                // from what is told to what is shown
        public float Free, Calm;                         // s since it was hit, and since it last touched the own car
        public Flat Gave, At;                            // the hit that goes on
        public float Hard;
        public readonly List<(double When, Flat Took)> Took = [];                        // by the own car
        public readonly Queue<(double When, double X, double Y)> Was = [];              // told, in the last Steady
        public readonly Queue<(double When, float Speed)> Meets = [];                   // how fast the two came closer to each other, in the last moments
        public double Shoved = double.NegativeInfinity, Hit = double.NegativeInfinity;      // Hit: its plane was about to touch something here
        public Rate Shoves = new(Hardest / 4, Hardest);
        public double Pushed = double.NegativeInfinity;  // a thing here, the last time
        public (double When, Flat Theirs) Touch = (double.NegativeInfinity, default);   // the last time that the own car met it, and the way of the push into it, in its own directions
        public readonly Queue<(double When, float Speed)> Nears = [];                   // how fast the two went against each other, in the last moments
    }

    readonly One[] _all = [.. Enumerable.Range(0, Party.Players).Select(_ => new One(car.Values))];
    Movables? _things;
    int _resets;                                         // of those, when the others were put there
    double _time;

    /// <summary>Called when the car of another player begins to push the loose things of this computer: the player's number, and the number of the first thing.</summary>
    public Action<int, int>? Pushes;

    /// <summary>What somebody drives from now on.</summary>
    public void Be(int number, CarValues values)
    {
        if (_all[number].Values == values) return;
        _all[number].Values = values;
        _things = null;
    }

    /// <summary>Before the own car goes on. time: until then it has.</summary>
    public void Begin(double time) => _time = time - Step * car.Share;

    /// <summary>After each step of the own car.</summary>
    public void Move()
    {
        _time += Step;
        if (car.Things is not { } things) return;
        if (_things != things || things.Guests == 0 || _resets != things.Resets)
        {
            things.SetGuests([.. _all.Select(o => o.Flies ? Movables.GuestPlane(o.Mass) : Movables.Guest(o.Values))]);
            (_things, _resets) = (things, things.Resets);
            foreach (var o in _all) o.There = o.Awake = false;
        }
        for (int n = 0; n < _all.Length; n++) if (n != party.Number) Move(n, _all[n], things, things.GuestAt(n));
    }

    const double HitHides = .3;                          // s
    const float HitAhead = .06f;                         // s
    readonly PlanePhysics.PlaneAhead _ahead = new(PlanePhysics.PlaneValues.Cessna172);
    static readonly float PlaneStands = PlanePhysics.Airplane.StandsOn(PlanePhysics.PlaneValues.Cessna172);

    /// <summary>Whether a plane, where it is shown, is about to hit something hard. Nobody is to see that. Its own computer tells that it is away before, but close by it is shown where it should be by now, guessed,
    /// and what its pilot didn't see coming is told only with the hit.</summary>
    bool HitsSoon(in Pose p, Flat origin)
    {
        if (p.Velocity.Length() < PlanePhysics.PlaneAhead.Hard) return false;
        var near = car.World.From(origin);
        for (float t = 0; t <= HitAhead; t += HitAhead / 3)
        {
            var q = p.Later(t);
            var turn = Turn.CreateFromAxisAngle(Flat3.UnitZ, q.Heading) * Turn.CreateFromAxisAngle(Flat3.UnitY, q.Pitch) * Turn.CreateFromAxisAngle(Flat3.UnitX, q.Roll);
            if (_ahead.Hit(new(On(q, origin), q.Height + PlaneStands, turn, q.Velocity, default, Origin: origin), near, out _) > PlanePhysics.PlaneAhead.Hard) return true;
        }
        return false;
    }

    void Move(int number, One o, Movables things, int body)
    {
        if (party[number]?.Car is not { Any: true } told)
        {
            o.Hides = false;
            if (!o.There) return;
            things.Settle(body);
            things.Drive(body, default, new(0, 0, Movables.Nowhere), Turn.Identity, default);
            (o.There, o.Awake) = (false, false);
            return;
        }
        var mine = car.Latest;
        told.Meets(Flat.Distance(On(told.Newest, mine.Origin), mine.Position), car.Motion.Velocity.Length());
        var was = o.Net;
        var net = o.Net = told.Show(_time);
        if (net.Flies && HitsSoon(net, mine.Origin)) o.Hit = _time;
        if (o.Hides = net.Away || told.Newest.Away || net.Flies && _time - o.Hit < HitHides)
        {
            if (!o.There) return;
            things.Settle(body);
            things.Drive(body, default, new(0, 0, Movables.Nowhere), Turn.Identity, default);
            (o.There, o.Awake) = (false, false);
            return;
        }
        if (o.Flies != net.Flies) (o.Flies, _things) = (net.Flies, null);           // from the next step on it has the body of that
        var at = On(net, mine.Origin);
        var goes = new Flat(net.Velocity.X, net.Velocity.Y);
        bool put = !o.There || net.Put != was.Put || Math.Abs(net.X - was.X) + Math.Abs(net.Y - was.Y) > 5;
        if (put)
        {
            things.Settle(body);
            (o.Off, o.Awake, o.There, o.Passes) = (default, false, true, false);
        }
        if (put) { o.Was.Clear(); o.Meets.Clear(); }
        while (o.Was.TryPeek(out var first) && _time - first.When > Steady + Step / 2)
        {
            o.Was.Dequeue();
            var way = mine.Position - at;
            if (way.Length() > .1f) o.Meets.Enqueue((_time, Flat.Dot(new Flat((float)(net.X - first.X), (float)(net.Y - first.Y)) / (float)(_time - first.When) - car.Motion.Velocity, Flat.Normalize(way))));
        }
        o.Was.Enqueue((_time, net.X, net.Y));
        while (o.Meets.TryPeek(out var old) && _time - old.When > Lately) o.Meets.Dequeue();
        bool awake = things.IsAwake(body);
        if (awake && !o.Awake) (o.Free, o.Calm) = (0, 0);
        bool met = things.Met(body, out var gave, out var where);
        while (o.Nears.TryPeek(out var near) && _time - near.When > Touching) o.Nears.Dequeue();
        o.Nears.Enqueue((_time, (goes - car.Motion.Velocity).Length()));
        if (met && (gave.Length() > .01f ? gave : -where) is var into && into.Length() > 1e-4f)
        {
            var (sin, cos) = MathF.SinCos(net.Heading + o.Off.Turn);
            o.Touch = (_time, Flat.Normalize(new(into.X * cos + into.Y * sin, into.Y * cos - into.X * sin)));
        }
        if (awake || o.Awake)
        {
            var (place, turn) = things.Place(body, mine.Origin);
            var ahead = Flat3.Transform(Flat3.UnitX, turn);
            o.Off = (new Flat(place.X, place.Y) - at, MathF.IEEERemainder(MathF.Atan2(ahead.Y, ahead.X) - net.Heading, MathF.Tau));
        }
        if (awake)
        {
            o.Free += Step;
            o.Calm = met ? 0 : o.Calm + Step;
            // little while they lean against each other, or two that push would shake
            float share = Math.Clamp((o.Free - Alone) / (Back - Alone), 0, 1), rate = o.Calm < Quiet ? 4 * share : 14 * share;
            things.Steer(body, goes - o.Off.By * 5, net.Turning - o.Off.Turn * 5, 1 - MathF.Exp(-rate * Step));
            bool astray = o.Off.By.Length() > (o.Free > Back && o.Calm < Quiet ? Tangled : Astray);
            if (astray || o.Calm > Back && (o.Off.By.Length() < Same && MathF.Abs(o.Off.Turn) < .15f || o.Calm > 2 * Back))
            {
                things.Settle(body);
                (awake, o.Passes) = (false, astray);
            }
        }
        if (!awake)
        {
            float left = MathF.Exp(-Step / (o.Passes ? Passes : Returns));
            o.Off = (o.Off.By * left, o.Off.Turn * left);
            o.Passes &= o.Off.By.Length() > Same;
            var turn = Turn.CreateFromAxisAngle(Flat3.UnitZ, net.Heading + o.Off.Turn) * Turn.CreateFromAxisAngle(Flat3.UnitY, net.Pitch) * Turn.CreateFromAxisAngle(Flat3.UnitX, net.Roll);
            things.Drive(body, mine.Origin, new(at + o.Off.By, net.Height), turn, net.Velocity);
        }
        things.Pass(body, o.Passes);
        if (things.Woke(body) is >= 0 and var thing)
        {
            if (_time - o.Pushed > PushesAgain) Pushes?.Invoke(number, thing);
            o.Pushed = _time;
        }
        o.Awake = awake;
        o.Before = put ? Seen(o) : o.Now;
        o.Now = Seen(o);

        // ---- what the other computer has to know
        if (met)
        {
            o.Took.Add((_time, gave * (-o.Mass / car.Values.Mass)));
            o.Gave += gave;
            o.At += where * gave.Length();
            o.Hard += gave.Length();
        }
        while (o.Took.Count > 0 && _time - o.Took[0].When > Remembers) o.Took.RemoveAt(0);
        if (o.Hard > 0 && (o.Calm > Quiet || o.Free > 2 * Quiet))
        {
            if (o.Gave.Length() > Least) party.Say(Kind.Shove, new Shove(number, o.Gave, o.At / o.Hard).Bytes());
            (o.Gave, o.At, o.Hard) = (default, default, 0);
        }

        static Pose Seen(One o) => o.Net with { X = o.Net.X + o.Off.By.X, Y = o.Net.Y + o.Off.By.Y, Heading = o.Net.Heading + o.Off.Turn };
    }

    static Flat On(in Pose p, Flat origin) => new((float)(p.X - origin.X), (float)(p.Y - origin.Y));

    /// <summary>What another player's computer saw. If that was for this car, and it felt less of it so far, it gets the rest.</summary>
    public void Take(int from, ReadOnlySpan<byte> data)
    {
        if (Shove.Read(data) is not { } hit || hit.To != party.Number || _all[from] is not { There: true } o) return;
        if (_time - o.Shoved < Quiet || Flat.Distance(On(o.Net, car.Latest.Origin), car.Latest.Position) > Touches + o.Net.Velocity.Length() * .3f + car.Motion.Velocity.Length() * .3f) return;
        float met = 0;
        foreach (var (_, speed) in o.Meets) met = Math.Max(met, speed);
        float all = Math.Min(hit.Change.Length(), Math.Min(met * Bounces + Margin, Hardest));
        var way = Flat.Normalize(hit.Change);
        float felt = 0;
        foreach (var (_, took) in o.Took) felt += Flat.Dot(took, way);
        felt = Math.Max(felt, 0);                        // what pushed it the other way was another hit
        if (all - felt < Math.Max(all * .4f, Least) || !o.Shoves.May(_time, all - felt)) return;
        o.Shoved = _time;
        var (sin, cos) = MathF.SinCos(o.Net.Heading + o.Off.Turn);
        o.Touch = (_time, new(-way.X * cos - way.Y * sin, -way.Y * cos + way.X * sin));       // the hit that follows is by that car, though only its computer saw the two meet
        o.Took.Add((_time, way * (all - felt)));
        car.Shove(way * (all - felt), hit.At, o.Touch.Theirs);
    }

    /// <summary>The other player whose car the own one met in the last moments: the way of the push into that car, in its own directions, and the most m/s that the two went against each other. For an event.</summary>
    public (int Player, Flat Theirs, float Speed)? Touched()
    {
        for (int n = 0; n < _all.Length; n++)
        {
            var o = _all[n];
            if (n == party.Number || !o.There || _time - o.Touch.When > Touching) continue;
            float fastest = 0;
            foreach (var (_, speed) in o.Nears) fastest = Math.Max(fastest, speed);
            return (n, o.Touch.Theirs, fastest);
        }
        return null;
    }

    /// <summary>Who is there, for the traffic.</summary>
    public void Players(List<Traffic.Player> all)
    {
        all.Clear();
        foreach (var o in _all) if (o.There) all.Add(new(o.Now.X, o.Now.Y, o.Now.Height, o.Now.Heading, o.Flies ? 8 : o.Values.Length, o.Flies ? 2.4f : o.Values.Width, new(o.Now.Velocity.X, o.Now.Velocity.Y)));
    }

    /// <summary>Somebody plays, whom nobody sees at the moment.</summary>
    public bool Hides(int number) => _all[number].Hides;

    /// <summary>To draw. Null: nobody is there.</summary>
    public Pose? Seen(int number) => !_all[number].There ? null : Pose.Between(_all[number].Before, _all[number].Now, Step, car.Share);
}
