using System.Net;
using System.Text;

namespace Online;

/// <summary>What the players tell each other for certain. From Sky on only the host does, but everybody says Dent, and asks the host for a Blaze.</summary>
public enum Kind : byte
{
    /// <summary>The car that somebody drives from now on, or the same one repaired: the name of its file. It is whole.</summary>
    Car = 1,
    /// <summary>The car was hit, see Bump.</summary>
    Hit,
    /// <summary>The look from the paint shop that this car has from now on, by its name. One that nobody knows, or none: the color that tells the players apart. Its hits stay.</summary>
    Paint,
    /// <summary>What is on this car from now on, a package or a ram bar: one byte that the game knows. Another one, or none: nothing. Its hits stay.</summary>
    Load,
    /// <summary>Its car hit that of another one, see Shove.</summary>
    Shove,
    /// <summary>Hour, clouds and haze.</summary>
    Sky,
    Strike,
    /// <summary>A car of the traffic was hit: its number, how often it came into the world as in Moving, and the hit, see Bump.</summary>
    Dent,
    /// <summary>What of the traffic isn't dented: as Dent, a hit that the host doesn't believe. Without a hit: that car is not in the world any more.</summary>
    Mends,
    /// <summary>What the host's city is made of now, as in Same.</summary>
    Files,
    /// <summary>A wildfire as it is now, see Blaze. Without one: all trees are whole again.</summary>
    Blaze,
    /// <summary>The event that runs, as it is now, see Round. Without one: none runs. From somebody else: a wish that the host begins the event with this number.</summary>
    Event,
    /// <summary>To the host alone, during an event: what hit the own car, see Knock.</summary>
    Knock,
    /// <summary>Somebody is there: the name, see Party.Named, and then the network version.</summary>
    Comes,
    Goes,
    /// <summary>From here on up to 127: a host that doesn't know the kind passes it on to all others, when it is short. Those between Goes and this it only skips. See Speaks.</summary>
    Passed = 64,
}

/// <summary>Why somebody is not, or no longer, in a game.</summary>
public enum Why : byte { None, Code, Version, Files, Full, NoAnswer, Lost, Closed }

/// <summary>Something that a player did. Old: before this computer was there. Order: grows with each that comes, and the host's messages come in the same order everywhere.</summary>
public readonly record struct Happening(int From, Kind Kind, byte[] Data, bool Old, long Order = 0);

/// <summary>What both computers should have the same of. If not, they play together all the same, but a road, a hill or a house may be elsewhere for one of them.</summary>
/// <param name="Files">Hashes of the parts of the world, a few bits of each, so that both sides can say which one differs. See Of.</param>
public readonly record struct Same(ulong Files)
{
    /// <summary>Another number whenever what is sent changes. See Speaks for how it may.</summary>
    public const ushort Version = 19;
    /// <summary>The oldest version that this one still plays with. Raised only for a change that can't be made as Speaks says, and the commit says why.</summary>
    public const ushort Oldest = 19;

    const int Bits = 21;
    static readonly string[] Parts = ["text", "land", "code"];

    /// <summary>From hashes of the text files, of the land that was read or made, and of the code that makes the world.</summary>
    public static Same Of(ReadOnlySpan<byte> text, ReadOnlySpan<byte> land, ReadOnlySpan<byte> code) => new(Some(text) | Some(land) << Bits | Some(code) << 2 * Bits);
    static ulong Some(ReadOnlySpan<byte> hash) => BitConverter.ToUInt64(hash) & (1ul << Bits) - 1;
    ulong[] Each() { ulong all = Files; return [.. Parts.Select((_, i) => all >> i * Bits & (1ul << Bits) - 1)]; }

    /// <summary>For the recording: the parts that differ, as land,code.</summary>
    public string Differs(Same other) => string.Join(',', Parts.Zip(Each(), other.Each()).Where(p => p.Second != p.Third).Select(p => p.First));
    /// <summary>For the recording, as text=0a1b2c,land=0d3e4f,code=15a6b7.</summary>
    public override string ToString() => string.Join(',', Parts.Zip(Each(), (name, value) => $"{name}={value:x6}"));

    public byte[] Bytes() => BitConverter.GetBytes(Files);
    public static Same? Read(ReadOnlySpan<byte> bytes) => bytes.Length >= 8 ? new(BitConverter.ToUInt64(bytes)) : null;
}

/// <summary>
/// The network version of a game, and the oldest one that it plays with. From 19 on games of different versions play together, because of these rules for whatever is sent:
/// - New fields go to the end: of a message, a pose, a car of the traffic, a player of a round. Who reads takes what it knows, and asks Left before what an older game doesn't send.
/// - Something new that isn't a field is a new Kind, Section or number of an Event, which an older game skips. Nothing that is sent changes its meaning, its unit or its place.
/// - A value that isn't known is no reason to throw the rest away: it is read as the closest one that is.
/// </summary>
public readonly record struct Speaks(ushort Version, ushort Oldest)
{
    public static readonly Speaks Here = new(Same.Version, Same.Oldest);
    public bool With(Speaks other) => Version >= other.Oldest && other.Version >= Oldest;
}

/// <summary>Which build of the game a computer runs, so that two that differ can say whose is older. It is only added at the end of an answer, where a game from before it doesn't read on.</summary>
/// <param name="Time">When its commit was made, in seconds since 1970. 0: unknown.</param>
/// <param name="Zone">Of the clock of whoever made the commit, in quarters of an hour.</param>
/// <param name="Commit">The first 8 hex digits. 0: unknown.</param>
public readonly record struct Build(uint Time, sbyte Zone, uint Commit)
{
    public const int Size = 9;
    public void Write(ref Writer w) { w.Int(Time); w.Byte((byte)Zone); w.Int(Commit); }
    /// <summary>Null when the answer ends here: it is of a game from before builds were sent.</summary>
    public static Build? Read(ref Reader r) => r.Left < Size ? null : new(r.Int(), (sbyte)r.Byte(), r.Int());
}

/// <summary>One of those in the game.</summary>
public sealed class Player(int number, string name, ushort version = Same.Version)
{
    /// <summary>The network version of the game there.</summary>
    public ushort Version => version;
    /// <summary>At the host: what the world of that player is made of.</summary>
    public Same? Has { get; init; }
    /// <summary>What came behind the last pose that this game doesn't know, from a newer one: no more than Party.MostRest bytes. A host passes it on with the pose.</summary>
    internal byte[] Rest = [];
    public int Number => number;
    public string Name => name;
    /// <summary>Where the car is, for everybody but the one at this computer.</summary>
    public Smooth Car { get; } = new();
    internal readonly Queue<(Happening What, uint Stamp, double Came)> Did = new();
}

/// <summary>A game that several play, each at a computer of their own. One is the host, and the others only talk to that one. Whoever has it calls Step in every frame.</summary>
public abstract partial class Party : IDisposable
{
    /// <summary>How many can play, with the host.</summary>
    public const int Players = 6;
    public const int Port = 47800, LongestName = 16, LongestData = Link.LongestMessage - Head;
    /// <summary>Seconds without a word until somebody is gone.</summary>
    public const double Silence = 8;
    /// <summary>s between two packets.</summary>
    public const double Every = 1 / 30.0;
    protected const int Head = 6;                                       // of a message: who, what, when
    /// <summary>Of one car. Those after them bend it nowhere any more.</summary>
    public const int MostHits = 2000;
    protected const byte IsOld = 128;
    /// <summary>Bytes. A longer name of a look is none.</summary>
    internal const int LongestPaint = 64;
    const int MostToDo = 8192;
    /// <summary>Bytes behind a pose that are kept, and bytes of a guest's message: what is longer is cut, but for a Blaze, which has its own size.</summary>
    internal const int MostRest = 24, LongestTold = 128;
    /// <summary>What the own poses have at their end. Nothing in this version.</summary>
    internal byte[] Rest = [];
    internal const uint Magic = 0x59544943;

    private protected readonly IWire Wire;
    protected readonly Player?[] All = new Player?[Players];
    public double Now { get; private set; }
    double _sent = double.NegativeInfinity;
    readonly byte[] _in = new byte[2048], _loose = new byte[Link.Packet];
    readonly SocketAddress _from = new(System.Net.Sockets.AddressFamily.InterNetwork);
    private protected (uint Stamp, Pose Pose)? Own;
    readonly Limits _limits = new(1);
    readonly List<byte[]> _waits = [];                                  // what is said too fast. Nothing of it gets lost, or the cars would look different everywhere

    /// <summary>What there is to tell somebody about the traffic in this packet, in no more than so many bytes. It may get lost.</summary>
    public delegate ReadOnlySpan<byte> Adds(int to, int most);
    public delegate void Heard(int from, ReadOnlySpan<byte> bytes);
    public Adds? AboutTraffic;
    /// <summary>What another one told about it.</summary>
    public Heard? OfTraffic;
    /// <summary>At the host: whether what this player says goes to the others. Null: all of it.</summary>
    public Func<int, Kind, byte[], bool>? Allows;
    const int MostTraffic = 700;                                        // bytes in a packet

    private protected Party(IWire wire) => Wire = wire;

    /// <summary>Of the one at this computer, 0 for the host.</summary>
    public int Number { get; protected set; }
    /// <summary>Everybody who is there, also the one at this computer.</summary>
    public IEnumerable<Player> There => All.Where(p => p != null)!;
    public Player? this[int number] => (uint)number < Players ? All[number] : null;
    /// <summary>Where cars can be, in the world. Any that is told to be elsewhere stays where it was.</summary>
    public (double X0, double Y0, double X1, double Y1) Land { get; set; } = (double.MinValue, double.MinValue, double.MaxValue, double.MaxValue);
    private protected bool OnLand(in Pose p) => p.X >= Land.X0 && p.X <= Land.X1 && p.Y >= Land.Y0 && p.Y <= Land.Y1;
    /// <summary>Why it is over, if it is.</summary>
    public Why Over { get; protected set; }
    /// <summary>Bytes that this computer has sent, with what UDP and IP add.</summary>
    public abstract long Sent { get; }

    uint Stamp => (uint)(long)(Now * 1000);

    /// <summary>Where the own car is now.</summary>
    public void Drives(in Pose pose) => Own = (Stamp, pose);

    /// <summary>Tells all others. Hits that come faster than anybody takes them wait for a moment, and another car makes those before it needless, as another look or load the one before.</summary>
    public void Say(Kind kind, ReadOnlySpan<byte> data)
    {
        var message = Message(Number, kind, Stamp, data);
        if (kind is not (Kind.Car or Kind.Hit or Kind.Paint or Kind.Load or Kind.Dent or Kind.Mends or Kind.Blaze)) { if (_limits.May(kind, Now)) Tell(message); return; }
        if (kind == Kind.Car) _waits.RemoveAll(m => (Kind)m[1] is not (Kind.Dent or Kind.Mends or Kind.Blaze));
        if (kind is Kind.Paint or Kind.Load) _waits.RemoveAll(m => (Kind)m[1] == kind);
        if (_waits.Count < MostHits + 1 || kind is Kind.Paint or Kind.Load) _waits.Add(message);
        SayWaiting();
    }

    void SayWaiting()
    {
        bool own = true, traffic = true;                                 // of each of the two, the first that has to wait keeps back those behind it
        for (int i = 0; i < _waits.Count && (own || traffic); i++)
        {
            var kind = (Kind)_waits[i][1];
            ref bool goes = ref kind is Kind.Dent or Kind.Mends ? ref traffic : ref own;
            if (!goes || !(goes = _limits.May(kind, Now))) continue;
            Tell(_waits[i]);
            _waits.RemoveAt(i--);
        }
    }

    private protected abstract void Tell(byte[] message);
    private protected abstract void Take(ReadOnlySpan<byte> packet, SocketAddress from);
    private protected abstract void Send();

    protected static byte[] Message(int from, Kind kind, uint stamp, ReadOnlySpan<byte> data, bool old = false)
    {
        var bytes = new byte[Head + data.Length];
        var w = new Writer(bytes);
        w.Byte(from);
        w.Byte((byte)kind | (old ? IsOld : 0));
        w.Int(stamp);
        w.Bytes(data);
        return bytes;
    }

    /// <summary>now: in seconds, the time that the cars go by.</summary>
    public void Step(double now)
    {
        Now = now;
        Steps();
        if (Over != Why.None) return;
        for (int i = 0; i < 1000 && Wire.Receive(_in, _from) is >= 0 and var n; i++) if (n > 0) Take(_in.AsSpan(0, n), _from);
        if (Over != Why.None || now - _sent < Every) return;
        _sent = now - _sent > 2 * Every ? now : _sent + Every;
        SayWaiting();
        Send();
        if (Over == Why.None) Repeat();
    }

    /// <summary>What the others did, each thing when their car is seen to do it.</summary>
    public bool Next(out Happening what)
    {
        foreach (var p in There)
            if (p.Did.TryPeek(out var next) && (next.What.Old || p.Car.Sees(next.Stamp) || Now - next.Came > 1))
            {
                what = p.Did.Dequeue().What;
                return true;
            }
        what = default;
        return false;
    }

    long _order;

    private protected bool Did(Player p, Kind kind, ReadOnlySpan<byte> data, uint stamp, bool old)
    {
        if (p.Did.Count >= MostToDo) return false;
        p.Did.Enqueue((new(p.Number, kind, data.ToArray(), old, ++_order), stamp, Now));
        return true;
    }

    /// <summary>s in one step of the byte that tells how long a guest's packets take to the host. It holds a second.</summary>
    internal const double WayStep = .004;

    /// <summary>The poses of all but one, and the traffic for that one, as sections. way: s that the packets of a player take to the host, which only the host knows.</summary>
    private protected ReadOnlySpan<byte> Poses(Func<int, (uint Stamp, Pose Pose)?> of, int but, Func<int, double>? way = null)
    {
        var w = new Writer(_loose);
        Span<byte> one = stackalloc byte[Pose.Size + 6 + MostRest];
        for (int i = 0; i < Players; i++)
        {
            if (i == but || of(i) is not var (stamp, pose)) continue;
            var o = new Writer(one);
            o.Byte(i);
            o.Int(stamp);
            o.Byte((int)Math.Clamp(Math.Round((way?.Invoke(i) ?? 0) / WayStep), 0, 255));
            pose.Write(ref o);
            o.Bytes(i == Number ? Rest : All[i]?.Rest);
            Link.Put(ref w, Section.Pose, o.Written);
        }
        if (AboutTraffic != null && AboutTraffic(Math.Max(but, 0), MostTraffic) is { Length: > 0 } traffic) Link.Put(ref w, Section.Traffic, traffic);
        return w.Written;
    }

    /// <summary>The end of a pose that this game doesn't know. was: of the one before, so that nothing is made while it stays the same.</summary>
    private protected static byte[] RestOf(ref Reader r, byte[] was)
    {
        var rest = r.Bytes(Math.Min(r.Left, MostRest));
        return rest.SequenceEqual(was) ? was : rest.ToArray();
    }

    /// <summary>The name at the beginning of a message: of a car, a look or a player. It ends with the message or at a 0, behind which there may be more.</summary>
    public static string Named(ReadOnlySpan<byte> data) => Encoding.UTF8.GetString(data[..NameEnd(data)]);
    private protected static int NameEnd(ReadOnlySpan<byte> data) => data.IndexOf((byte)0) is >= 0 and var end ? end : data.Length;
    private protected static byte[] Coming(Player p) => [.. Encoding.UTF8.GetBytes(p.Name), 0, .. BitConverter.GetBytes(p.Version)];
    private protected static ushort VersionOf(ReadOnlySpan<byte> coming)
    {
        var r = new Reader(coming[Math.Min(NameEnd(coming) + 1, coming.Length)..]);
        return r.Left >= sizeof(ushort) ? r.Short() : Same.Version;
    }

    /// <summary>In letters that everybody can read, none that Gum takes for a command, and not too long.</summary>
    public static string Clean(string name, int number)
    {
        var clean = new StringBuilder();
        foreach (char c in name.Trim()) if (clean.Length < LongestName && IsLetter(c)) clean.Append(c);
        return clean.ToString().Trim() is { Length: > 0 } some ? some : $"Player {number + 1}";
    }

    /// <summary>Something of it is left when it is made clean.</summary>
    public static bool IsName(string typed) => typed.Any(c => IsLetter(c) && c != ' ');
    static bool IsLetter(char c) => c is >= ' ' and <= '~' and not ('[' or ']');

    public virtual void Dispose()
    {
        EndAlive();
        Wire.Dispose();
    }
}
