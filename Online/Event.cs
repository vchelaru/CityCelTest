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
        if (!r.Ok || r.Left > 0 || !car && k.By != Solid || k.Speed is < 0 or > Fastest || MathF.Abs(k.Way.Length() - 1) > .02f || MathF.Abs(k.Theirs.Length() - (car ? 1 : 0)) > .02f) return null;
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
    /// <summary>The middle of the circle where one player starts it, in the world, and its radius.</summary>
    public abstract Vector2 Circle { get; }
    public virtual float Radius => 4;
    /// <summary>Where the player with this place among so many begins.</summary>
    public abstract Place Begins(int slot, int of);
    /// <summary>Where that player stands when it is over.</summary>
    public abstract Place After(int slot, int of);
    /// <summary>How far out a car at this place of the world is: up to 1 it is in the arena, and beyond it has left and is out at once.</summary>
    public abstract float Far(Vector2 at);
    public bool Left(Vector2 at) => Far(at) > 1;
    /// <summary>The ends of a wall that closes the arena from the countdown until the round is over, in the world, and how high it is. Null: the arena has no way out.</summary>
    public virtual (Vector2 A, Vector2 B, float High)? Gate => null;
    /// <summary>How much of its health, which is 1 at first, a car loses by a hit.</summary>
    public abstract float Harm(in Knock k);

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
    public const int Nobody = 255, Tie = 254;
    const int Size = 6 + Party.Players * 3;

    public Event Of { get; }
    public Stage Stage { get; private set; } = Stage.Ready;
    public float Clock { get; private set; }
    public readonly float[] Health = new float[Party.Players];
    public readonly bool[] In = new bool[Party.Players], Out = new bool[Party.Players];
    /// <summary>Of each who is out: why, and for a hit by whom.</summary>
    public readonly Cause[] Why = new Cause[Party.Players];
    public readonly int[] By = [.. Enumerable.Repeat(Knock.Solid, Party.Players)];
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
    public static Round? Begin(Event of, ReadOnlySpan<bool> there, byte serial = 1)
    {
        var r = new Round(of) { Clock = of.Counts, Serial = serial };
        int n = 0;
        for (int i = 0; i < Party.Players && i < there.Length; i++) if (r.In[i] = there[i]) { r.Health[i] = 1; n++; }
        return n < of.Least ? null : r;
    }

    /// <summary>The arena is closed: from the countdown until it is over.</summary>
    public bool Closed => Stage != Stage.Over;
    /// <summary>The health that the bar over a player's car shows, or negative for none: only of those who take part, and not once it is over.</summary>
    public float Shown(int player) => Stage != Stage.Over && (uint)player < Party.Players && In[player] ? Health[player] : -1;
    /// <summary>A player's car is a wreck: out, until the round is gone.</summary>
    public bool Wreck(int player) => (uint)player < Party.Players && In[player] && Out[player];

    /// <summary>Takes part and isn't out.</summary>
    public bool Plays(int player) => (uint)player < Party.Players && In[player] && !Out[player];
    public int Count => In.Count(i => i);
    /// <summary>The place of a player among those who take part.</summary>
    public int Slot(int player) => In.Take(player).Count(i => i);
    public Place Begins(int player) => Of.Begins(Slot(player), Count);
    public Place After(int player) => Of.After(Slot(player), Count);

    /// <summary>Time passes, at the host. False when the result has been shown long enough: the round is no more.</summary>
    public bool Step(float seconds)
    {
        Clock = Math.Max(Clock - seconds, 0);
        if (Stage == Stage.Over) return Clock > 0;
        if (Stage == Stage.Ready) { if (Clock <= 0) (Stage, Clock, Changed) = (Stage.On, Of.Lasts, true); return true; }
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
    public void Passes(float seconds) => Clock = Math.Max(Clock - seconds, 0);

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
        else if (_inside[player]) Drop(player, Cause.Left);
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

    public byte[] Bytes()
    {
        var bytes = new byte[Size];
        var w = new Writer(bytes);
        w.Byte(Of.Number);
        w.Byte(Serial);
        w.Byte((byte)Stage);
        w.Small(Clock, 10);
        w.Byte(Winner);
        for (int i = 0; i < Party.Players; i++)
        {
            w.Byte((In[i] ? 1 : 0) | (Out[i] ? 2 : 0) | (int)Why[i] << 2 | (By[i] < Party.Players ? By[i] + 1 : 0) << 5);
            w.Small(Health[i], 10000);
        }
        return bytes;
    }

    /// <summary>What the host said. Null when no round is like that, or none runs: nothing is sent then. kinds: the events that this game knows.</summary>
    public static Round? Read(ReadOnlySpan<byte> bytes, IEnumerable<Event> kinds)
    {
        var r = new Reader(bytes);
        int number = r.Byte();
        if (bytes.Length != Size || kinds.FirstOrDefault(k => k.Number == number) is not { } of) return null;
        var round = new Round(of) { Serial = r.Byte(), Stage = (Stage)r.Byte(), Clock = r.Small(10), Winner = r.Byte(), Changed = false };
        for (int i = 0; i < Party.Players; i++)
        {
            int flags = r.Byte();
            (round.In[i], round.Out[i], round.Why[i], round.By[i], round.Health[i]) = ((flags & 1) != 0, (flags & 2) != 0, (Cause)(flags >> 2 & 7), (flags >> 5 & 3) is > 0 and var by ? by - 1 : Knock.Solid, r.Small(10000));
            if (flags > 127 || round.Why[i] > Cause.Gone || round.Out[i] != (round.Why[i] != Cause.None) || round.Why[i] == Cause.Hit != (round.By[i] != Knock.Solid) || round.Out[i] && !round.In[i] || round.Health[i] is < 0 or > 1 || !round.In[i] && round.Health[i] != 0) return null;
        }
        bool over = round.Stage == Stage.Over;
        if (!r.Ok || round.Stage is < Stage.Ready or > Stage.Over || round.Clock < 0 || round.Count < of.Least) return null;
        if (over ? round.Winner != Tie && !(round.Winner < Party.Players && round.In[round.Winner]) : round.Winner != Nobody) return null;
        return round;
    }
}
