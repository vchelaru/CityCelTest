using System.Numerics;

namespace Online;

/// <summary>
/// What hit a car during an event, as its own computer saw it: every computer tells about its own car only, and the host makes of it what the event says. Way: of the push, into the own car,
/// in its own directions: ahead, left. By: the player whose car it was, or Solid. Theirs: the push into that car, in its directions. Speed: m/s at which the two met, or that a solid thing took.
/// </summary>
public readonly record struct Knock(Vector2 Way, int By, Vector2 Theirs, float Speed)
{
    public const int Solid = 255;
    /// <summary>m/s. Nothing in a game meets faster.</summary>
    public const float Fastest = 150;

    public byte[] Bytes()
    {
        var bytes = new byte[11];
        var w = new Writer(bytes);
        w.Byte(By);
        foreach (float v in (ReadOnlySpan<float>)[Way.X, Way.Y, Theirs.X, Theirs.Y]) w.Small(v, 10000);
        w.Small(Speed, 100);
        return bytes;
    }

    /// <summary>
    /// Of a hit that a car took. way: of the push into it, in its own directions. lost: m/s that the hit took from it. met: the other player's car that it met in the last moments, the way of the push
    /// into that one, and the most m/s that the two went against each other; null when it met none, and the hit was by something solid.
    /// </summary>
    public static Knock From(Vector2 way, float lost, (int Player, Vector2 Theirs, float Speed)? met)
    {
        way = way.Length() > .1f ? Vector2.Normalize(way) : new(0, 1);                       // a fall on the roof
        // two that lean on each other hit again and again, each time with little: no more than the blow itself can have been
        var k = met is var (by, theirs, speed) ? new Knock(way, by, theirs, Math.Min(speed, 2.5f * lost)) : new(way, Solid, default, lost);
        return k with { Speed = Math.Clamp(k.Speed, 0, Fastest) };
    }

    /// <summary>Null when nothing hits like that.</summary>
    public static Knock? Read(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        var k = new Knock(default, r.Byte(), default, 0) with { Way = new(r.Small(10000), r.Small(10000)), Theirs = new(r.Small(10000), r.Small(10000)), Speed = r.Small(100) };
        bool car = k.By < Party.Players;
        if (!r.Ok || !car && k.By != Solid || k.Speed is < 0 or > Fastest || MathF.Abs(k.Way.Length() - 1) > .02f || MathF.Abs(k.Theirs.Length() - (car ? 1 : 0)) > .02f) return null;
        return k;
    }
}

/// <summary>What a player can't do while an event runs, because it would make the car whole again or take it away.</summary>
[Flags]
public enum Held { None, Repair = 1, Restart = 2, Reload = 4, Jump = 8, Car = 16, Shops = 32, All = 63 }

/// <summary>Where a car is hit.</summary>
public enum Face { Front, Side, Rear }

/// <summary>Where a car stands: in the world, and the way it looks.</summary>
public readonly record struct Place(Vector2 At, float Heading);

/// <summary>
/// One kind of event: all players are put to fixed places and held there until it ends. A kind says where that is, what counts, and when it is over; Round keeps the state of one that runs,
/// at the host, and the game shows it. Another kind is another class like Derby, and nothing else.
/// </summary>
public abstract class Event
{
    /// <summary>On the wire. 0 is no event.</summary>
    public abstract byte Number { get; }
    public abstract string Name { get; }
    /// <summary>The first network version that has this event: a new one names the version that it comes with. Players with an older game are not put into its round, and it isn't offered where the host's is older.</summary>
    public virtual ushort Since => 19;
    /// <summary>Players without whom it can't begin.</summary>
    public virtual int Least => 2;
    /// <summary>s from the moment that all are placed until they may drive, during which they are held.</summary>
    public virtual float Counts => 4;
    /// <summary>s after which it ends by itself.</summary>
    public virtual float Lasts => 180;
    /// <summary>s that the result stays on the screen.</summary>
    public virtual float Shows => 8;
    /// <summary>What is off for those who take part, from the start until they stand at their places afterwards.</summary>
    public virtual Held Holds => Held.All;
    /// <summary>The middle of the circle where one player starts it, in the world, and its radius. Without a radius it has no circle: the host starts it from the window of Esc.</summary>
    public virtual Vector2 Circle => default;
    public virtual float Radius => 0;
    /// <summary>Where the player with this place among so many begins. Not asked when the host begins the round with places, as for a race.</summary>
    public virtual Place Begins(int slot, int of) => default;
    /// <summary>Whether everybody is put to a place when it is over, and where. If not, they go on from where they stand.</summary>
    public virtual bool Returns => true;
    public virtual Place After(int slot, int of) => default;
    /// <summary>How far out a car at this place of the world is: up to 1 it is in the arena, and beyond it has left and is out at once. An event without an arena leaves it at 0.</summary>
    public virtual float Far(Vector2 at) => 0;
    /// <summary>Everybody in it has a health bar over the car, and a ram bar at its nose.</summary>
    public virtual bool Bars => true;
    /// <summary>s after the countdown for which the streets stay empty of traffic, as they are from the moment that all are placed. Null: the traffic drives as ever.</summary>
    public virtual float? Quiet => null;
    /// <summary>s that the others have left once the first has finished, see Round.Finish.</summary>
    public virtual float Grace => 30;
    /// <summary>Where the line on the maps leads those who take part while it runs, and a circle on the ground stands. Null: nowhere.</summary>
    public virtual Vector2? Leads(Round r) => null;
    /// <summary>At the host, while it runs: where the car of somebody who plays is. A kind makes of it what its rules say, such as Round.Finish.</summary>
    public virtual void Sees(Round r, int player, Vector2 at) { }
    /// <summary>What the numbers of a round of this kind can be, see Round.Setup: others are not read. There may be more of them than this version knows.</summary>
    public virtual bool Fits(ReadOnlySpan<byte> setup) => true;
    public bool Left(Vector2 at) => Far(at) > 1;
    /// <summary>The ends of a wall that closes the arena from the countdown until the round is over, in the world, and how high it is. Null: the arena has no way out.</summary>
    public virtual (Vector2 A, Vector2 B, float High)? Gate => null;
    /// <summary>How much of its health, which is 1 at first, a car loses by a hit.</summary>
    public virtual float Harm(in Knock k) => 0;

    /// <summary>Which face of a car a push goes into, by the way of the push in the car's own directions.</summary>
    public static Face FaceOf(Vector2 way) => MathF.Abs(way.X) < .7f * way.Length() ? Face.Side : way.X < 0 ? Face.Front : Face.Rear;

    /// <summary>When a round is over, who has won: a player, Round.Tie, or null while it goes on. As it is, the last one who isn't out, or after Lasts the one with the most health.</summary>
    public virtual int? Ends(Round r)
    {
        int left = 0;
        for (int i = 0; i < Party.Players; i++) if (r.Plays(i)) left++;
        if (left > 1 && r.Clock > 0) return null;
        int best = Round.Tie;
        for (int i = 0; i < Party.Players; i++)
            if (r.In[i] && (best == Round.Tie || r.Health[i] > r.Health[best])) best = i;
        for (int i = 0; i < Party.Players; i++) if (i != best && r.In[i] && r.Health[i] == r.Health[best]) return Round.Tie;
        return best;
    }
}

public enum Stage : byte { Ready = 1, On, Over }

/// <summary>Why a player is out: hit by another car, by something solid, left the arena, or left the game.</summary>
public enum Cause : byte { None, Hit, Solid, Left, Gone }

/// <summary>
/// One event that runs. The host alone changes it, by what the players' computers tell about their own cars, and says all of it to everybody whenever it changed: Bytes. The others only read it.
/// Clock: s until the stage ends. In: who takes part. Out: who of them is out. Winner: once it is Over, a player or Tie.
/// </summary>
public sealed class Round
{
    /// <summary>Of Winner. Nobody: it isn't over. Tie: they are equal. Unwon: it is over and nobody has won, because the host stopped it or nobody finished.</summary>
    public const int Nobody = 255, Tie = 254, Unwon = 253;
    const int OfPlayer = 18, Size = 8 + Party.Players * OfPlayer + 8 + 1;           // and the numbers of its kind
    /// <summary>Bytes. No kind has more numbers of its own.</summary>
    public const int MostSetup = 32;

    public Event Of { get; }
    public Stage Stage { get; private set; } = Stage.Ready;
    public float Clock { get; private set; }
    public readonly float[] Health = new float[Party.Players];
    public readonly bool[] In = new bool[Party.Players], Out = new bool[Party.Players];
    /// <summary>Of each who is out: why, and for a hit by whom.</summary>
    public readonly Cause[] Why = new Cause[Party.Players];
    public readonly int[] By = [.. Enumerable.Repeat(Knock.Solid, Party.Players)];
    /// <summary>Where each who takes part begins: the shared code puts the car there and holds it while it counts down. From the kind, or as the host began the round.</summary>
    public readonly Place[] Places = new Place[Party.Players];
    /// <summary>s from "Go!" after which each has finished, for a kind in which one can. 0: not yet.</summary>
    public readonly float[] Time = new float[Party.Players];
    /// <summary>The numbers of this round that only its kind understands, such as where a race ends. The same for its whole time.</summary>
    public byte[] Setup { get; private set; } = [];
    /// <summary>s since "Go!".</summary>
    public float Ran { get; private set; }
    /// <summary>s that the host waits for the other half of a crash between two cars.</summary>
    public const float Pairs = .4f;
    readonly List<(int Player, Knock Knock, float Left)> _waits = [];
    readonly bool[] _inside = new bool[Party.Players];
    /// <summary>
    /// s from the first knock of a crash in which all knocks that the same car gets from the same other car, or from something solid, are one crash: it costs what the hardest of them
    /// costs, once. A crash gives a car several knocks by how hits work: the cars meet again while one pushes the other, and a car bounces off a wall and back into it.
    /// </summary>
    public const float Once = 1;
    readonly (float Took, float Left)[,] _crashes = new (float, float)[Party.Players, Party.Players + 1];      // of each car, by each other car and by something solid
    public int Winner { get; private set; } = Nobody;
    /// <summary>Another one for every round, so that nobody takes one for the one before.</summary>
    public byte Serial { get; private set; }
    /// <summary>Something but the clock is another than when it was last said.</summary>
    public bool Changed { get; set; } = true;

    Round(Event of) => Of = of;

    /// <summary>The host begins one with those who are there. Null: they are too few.</summary>
    /// <summary>places: where they begin, one for each who is there, in their order. Without them the kind says where. setup: see Setup.</summary>
    public static Round? Begin(Event of, ReadOnlySpan<bool> there, byte serial = 1, ReadOnlySpan<Place> places = default, byte[]? setup = null)
    {
        var r = new Round(of) { Clock = of.Counts, Serial = serial, Setup = setup ?? [] };
        int n = 0;
        for (int i = 0; i < Party.Players && i < there.Length; i++) if (r.In[i] = there[i]) { r.Health[i] = 1; n++; }
        if (n < of.Least || places.Length > 0 && places.Length < n || !of.Fits(r.Setup)) return null;
        for (int i = 0, slot = 0; i < Party.Players; i++) if (r.In[i]) r.Places[i] = places.Length > 0 ? places[slot++] : of.Begins(slot++, n);
        return r;
    }

    /// <summary>The arena is closed: from the countdown until it is over.</summary>
    public bool Closed => Stage != Stage.Over;
    /// <summary>The health that the bar over a player's car shows, or negative for none: only of those who take part, and not once it is over.</summary>
    public float Shown(int player) => Of.Bars && Stage != Stage.Over && (uint)player < Party.Players && In[player] ? Health[player] : -1;
    /// <summary>A player's car is a wreck: out, until the round is gone.</summary>
    public bool Wreck(int player) => (uint)player < Party.Players && In[player] && Out[player];

    /// <summary>Takes part and isn't out.</summary>
    public bool Plays(int player) => (uint)player < Party.Players && In[player] && !Out[player];
    public int Count => In.Count(i => i);
    /// <summary>The place of a player among those who take part.</summary>
    public int Slot(int player) => In.Take(player).Count(i => i);
    public Place Begins(int player) => (uint)player < Party.Players ? Places[player] : default;
    public Place After(int player) => Of.After(Slot(player), Count);

    /// <summary>Time passes, at the host. False when the result has been shown long enough: the round is no more.</summary>
    public bool Step(float seconds)
    {
        Clock = Math.Max(Clock - seconds, 0);
        if (Stage == Stage.Over) return Clock > 0;
        if (Stage == Stage.Ready) { if (Clock <= 0) (Stage, Clock, Changed) = (Stage.On, Of.Lasts, true); return true; }
        Ran += seconds;
        for (int i = 0; i < Party.Players; i++)
            for (int by = 0; by <= Party.Players; by++) _crashes[i, by].Left -= seconds;
        // a half of a crash whose other half didn't come counts alone
        for (int i = _waits.Count - 1; i >= 0; i--)
        {
            var (player, knock, left) = _waits[i];
            if (left > seconds) { _waits[i] = (player, knock, left - seconds); continue; }
            _waits.RemoveAt(i);
            Harm(player, knock, knock.Speed);
        }
        End();
        return true;
    }

    /// <summary>Time passes for somebody who only shows it, until the host says it again.</summary>
    public void Passes(float seconds)
    {
        Clock = Math.Max(Clock - seconds, 0);
        if (Stage == Stage.On) Ran += seconds;
        // by the shared clock everybody is let go at the same moment, and not when the host's word of it has come
        else if (Stage == Stage.Ready && Clock <= 0 && _shared) (Stage, Clock) = (Stage.On, Of.Lasts);
    }
    bool _shared;                                                       // read with the clock that all share

    /// <summary>
    /// A player has done what the kind asks for, such as reaching the end of a race: the time counts, once. From the first one on the others have only the kind's Grace left,
    /// and then it is over for everybody.
    /// </summary>
    public void Finish(int player)
    {
        if (Stage != Stage.On || !Plays(player) || Time[player] > 0) return;
        if (!Time.Any(t => t > 0)) Clock = Math.Min(Clock, Of.Grace);
        (Time[player], Changed) = (Math.Max(Ran, .001f), true);
        End();
    }

    /// <summary>The first who finished, or Nobody.</summary>
    public int First
    {
        get
        {
            int first = Nobody;
            for (int i = 0; i < Party.Players; i++) if (In[i] && Time[i] > 0 && (first == Nobody || Time[i] < Time[first])) first = i;
            return first;
        }
    }

    /// <summary>The host ends it before its time, and nobody has won.</summary>
    public void Stop()
    {
        if (Stage != Stage.Over) (Stage, Winner, Clock, Changed) = (Stage.Over, Unwon, Math.Min(Of.Shows, 3), true);
    }

    void End()
    {
        if (Stage == Stage.Over || _waits.Count > 0 || Of.Ends(this) is not { } winner) return;
        (Stage, Winner, Clock, Changed) = (Stage.Over, winner, Of.Shows, true);
    }

    /// <summary>
    /// A player's computer tells what hit its car. Of a crash between two cars each computer tells its own half, a moment apart and with the speed as it saw it: the host waits for the other
    /// half for Pairs seconds, takes one speed for both, and both lose before anybody has won.
    /// </summary>
    public void Knocked(int player, in Knock k)
    {
        if (Stage != Stage.On || !Plays(player) || k.By == player || k.By != Knock.Solid && !(k.By < Party.Players && In[k.By])) return;
        if (k.By == Knock.Solid) { Harm(player, k, k.Speed); End(); return; }
        int by = k.By;
        int other = _waits.FindIndex(w => w.Player == by && w.Knock.By == player);
        if (other < 0) { _waits.Add((player, k, Pairs)); return; }
        var theirs = _waits[other].Knock;
        _waits.RemoveAt(other);
        float speed = (k.Speed + theirs.Speed) / 2;
        Harm(player, k, speed);
        Harm(by, theirs, speed);
        End();
    }

    void Harm(int player, in Knock k, float speed)
    {
        float harm = Plays(player) ? Of.Harm(k with { Speed = speed }) : 0;
        if (harm <= 0) return;
        // of one crash only what the hardest knock costs: a later one that is harder costs the difference
        ref var crash = ref _crashes[player, k.By == Knock.Solid ? Party.Players : k.By];
        if (crash.Left <= 0) crash = (0, Once);
        (harm, crash.Took) = (harm - crash.Took, Math.Max(harm, crash.Took));
        if (harm <= 0) return;
        Health[player] = Math.Max(Health[player] - harm, 0);
        Changed = true;
        if (Health[player] <= 0) (Out[player], Why[player], By[player]) = (true, k.By == Knock.Solid ? Cause.Solid : Cause.Hit, k.By);
    }

    /// <summary>Where a player's car is, in the world. Only who was seen inside the arena in this round can leave it: a car that hasn't come yet is not out.</summary>
    public void Drives(int player, Vector2 at)
    {
        if (Stage != Stage.On || !Plays(player)) return;
        if (!Of.Left(at)) _inside[player] = true;
        else if (_inside[player]) { Drop(player, Cause.Left); return; }
        Of.Sees(this, player, at);
    }

    /// <summary>A player has left the game.</summary>
    public void Gone(int player)
    {
        if (Stage != Stage.Over && Plays(player)) Drop(player, Cause.Gone);
    }

    void Drop(int player, Cause why)
    {
        (Health[player], Out[player], Why[player], By[player], Changed) = (0, true, why, Knock.Solid, true);
        End();
    }

    /// <summary>now: s of the clock that all computers share, by which the others know how long the stage still lasts however late this comes. Null: there is none, and they take the clock as it is said.</summary>
    public byte[] Bytes(double? now = null)
    {
        var bytes = new byte[Size + Setup.Length];
        var w = new Writer(bytes);
        w.Byte(Of.Number);
        w.Byte(Serial);
        w.Byte((byte)Stage);
        w.Small(Clock, 10);
        w.Byte(Winner);
        w.Byte(Party.Players);                                          // a later version may have more of them, and say more of each at its end
        w.Byte(OfPlayer);
        for (int i = 0; i < Party.Players; i++)
        {
            w.Byte((In[i] ? 1 : 0) | (Out[i] ? 2 : 0) | (int)Why[i] << 2);
            w.Small(Health[i], 10000);
            w.Byte(By[i] < Party.Players ? By[i] : Knock.Solid);
            w.Int((uint)MathF.Round(Time[i] * 1000));
            w.Float(Places[i].At.X);
            w.Float(Places[i].At.Y);
            w.Angle(Places[i].Heading);
        }
        // when the stage ends, and since when it runs, in ms of the shared clock. Without one: 0, and for how many ms it runs
        w.Int(now is { } at ? Math.Max(Ms(at + Clock), 1) : 0);
        w.Int(now is { } since ? Ms(since - Ran) : Ms(Ran));
        w.Byte(Setup.Length);
        w.Bytes(Setup);
        return bytes;
    }

    /// <summary>What the host said. Null when no round is like that, or none runs: nothing is sent then. kinds: the events that this game knows.</summary>
    static uint Ms(double seconds) => (uint)(long)Math.Round(seconds * 1000);
    /// <summary>m from 0,0. No place of a round is farther out.</summary>
    const float Farthest = 1e7f;
    /// <summary>s. No stage lasts longer.</summary>
    const float Longest = 86400;

    /// <summary>now: as for Bytes, here. With one on both sides the clock is right however long the message took.</summary>
    public static Round? Read(ReadOnlySpan<byte> bytes, IEnumerable<Event> kinds, double? now = null)
    {
        var r = new Reader(bytes);
        int number = r.Byte();
        if (kinds.FirstOrDefault(k => k.Number == number) is not { } of) return null;
        var round = new Round(of) { Serial = r.Byte(), Stage = (Stage)r.Byte(), Clock = r.Small(10), Winner = r.Byte(), Changed = false };
        int players = r.Byte(), each = r.Byte();
        if (players < Party.Players || each < OfPlayer) return null;
        for (int i = 0; i < players; i++)
        {
            var p = new Reader(r.Bytes(each));
            if (!r.Ok) return null;
            if (i >= Party.Players) continue;                           // nobody here can show that one
            int flags = p.Byte();
            (round.In[i], round.Out[i], round.Why[i], round.Health[i], round.By[i]) = ((flags & 1) != 0, (flags & 2) != 0, (Cause)(flags >> 2 & 7), p.Small(10000), p.Byte());
            if (round.By[i] >= Party.Players && round.By[i] != Knock.Solid || round.Why[i] > Cause.Gone) (round.Why[i], round.By[i]) = (round.Out[i] ? Cause.Solid : Cause.None, Knock.Solid);      // by something that only a later version has
            (round.Time[i], round.Places[i]) = (p.Int() / 1000f, new(new(p.Float(Farthest), p.Float(Farthest)), p.Angle()));
            if (!p.Ok || round.Time[i] > Longest || round.Time[i] > 0 && !round.In[i]) return null;
            if (round.Out[i] != (round.Why[i] != Cause.None) || round.Why[i] == Cause.Hit != (round.By[i] != Knock.Solid) || round.Out[i] && !round.In[i] || round.Health[i] is < 0 or > 1 || !round.In[i] && round.Health[i] != 0) return null;
        }
        bool over = round.Stage == Stage.Over;
        uint until = r.Int(), since = r.Int();
        int setup = r.Byte();
        if (!r.Ok) return null;
        round.Setup = r.Bytes(setup).ToArray();
        if (!r.Ok || !of.Fits(round.Setup) || round.Stage is < Stage.Ready or > Stage.Over || round.Clock < 0 || round.Count < of.Least) return null;
        // a winner who takes part, a tie, or none when it was stopped or nobody finished
        if (over && round.Winner >= Party.Players && round.Winner < players) round.Winner = Unwon;            // one that nobody here can show
        if (over ? round.Winner is not (Tie or Unwon) && !(round.Winner < Party.Players && round.In[round.Winner]) : round.Winner != Nobody) return null;
        bool shared = now != null && until != 0;
        round._shared = shared;
        if (shared) round.Clock = Math.Clamp((int)(until - Ms(now!.Value)) / 1000f, 0, Longest);
        // an old word of the countdown that comes after its end: it runs already
        if (shared && round.Stage == Stage.Ready && (int)(Ms(now!.Value) - until) is >= 0 and var late)
        {
            (round.Stage, round.Clock, round.Ran) = (Stage.On, Math.Max(of.Lasts - late / 1000f, 0), late / 1000f);
            return round;
        }
        round.Ran = round.Stage == Stage.Ready ? 0 : shared ? Math.Clamp((int)(Ms(now!.Value) - since) / 1000f, 0, Longest) : until == 0 ? Math.Min(since / 1000f, Longest) : 0;
        return round;
    }
}
