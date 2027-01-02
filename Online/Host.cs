using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Online;

/// <summary>The one whose city it is. Passes on to each what the others do, and tells a newcomer what has happened to their cars.</summary>
public sealed class Host : Party
{
    public const string Letters = "ACDEFGHJKLMNPQRTUVWXY34679";                // none that looks like another
    internal const int CodeLetters = 8;                                 // 200 billion codes: whoever tries a million in a second needs a day for half of them
    const int Answers = 10;                                             // in a second, to those who are refused. The right code always gets in
    const double Quiet = 5;                                             // s after which a player who is silent makes room for a new one
    const int MostAsking = 8;
    const double Fastest = 70;                                          // m/s that a car goes in the long run, also one that a storm carries
    const double Stuck = 3;                                             // s after which one that goes on elsewhere without a word is believed
    const double PacketsPerSecond = 150, MessagesPerSecond = 200, Burst = 500;

    /// <summary>nonce: of the question. who: of the program there, which it keeps.</summary>
    sealed class Guest(Link link, ulong nonce, ulong who, int number, string name, ushort version)
    {
        public readonly ushort Version = version;
        public readonly Link Link = link;
        public readonly ulong Nonce = nonce, Who = who;
        public readonly int Number = number;
        public readonly string Name = name;
        public (uint Stamp, Pose Pose)? Pose;
        public Rate Packets = new(PacketsPerSecond, PacketsPerSecond), Messages = new(MessagesPerSecond, Burst);
        public readonly Limits May = new(1.5);
        public Rate Drives = new(Fastest, Fastest * 6), Jumps = new(1, 2);                   // m, and times that it was put elsewhere
        public double Moved = double.NegativeInfinity;
    }

    readonly Guest?[] _guests = new Guest?[Players];
    readonly List<Guest> _asking = [];                                  // who got a Welcome and hasn't answered yet. Their addresses may be made up, so nothing else is sent there, and nobody hears of them
    readonly List<byte[]>[] _story = [.. Enumerable.Range(0, Players).Select(_ => new List<byte[]>())];      // of each car: which one it is, its look, and its hits
    readonly byte[]?[] _latest = new byte[]?[(int)Kind.Goes + 1];       // of what the host alone says
    readonly byte[] _reply = new byte[64];
    readonly ulong _id = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));                       // by which a Search knows that two answers are of one game
    Rate _found = new(Answers, Answers);                                // to those who look for games
    readonly HashSet<string> _noted = [];
    double _second;
    int _refused;
    long _sent;

    /// <summary>What a player types who wants to join and isn't at home.</summary>
    public string Code { get; }

    /// <summary>Who needs no code, and finds this game.</summary>
    public Home Home { get; set; } = Home.Nobody;
    /// <summary>For the recording: who asked, and what the answer was.</summary>
    public Action<string>? Log { get; set; }

    /// <summary>What a newcomer must have the same of. Those who are there hear of a change.</summary>
    public Same Same
    {
        get => _same;
        set
        {
            if (_same == value) return;
            _same = value;
            Say(Kind.Files, value.Bytes());
        }
    }
    Same _same;
    /// <summary>Of this game, for those who can't join to see whose is older.</summary>
    public Build Built { get; init; }
    /// <summary>Another one only in tests.</summary>
    public Speaks Speaks
    {
        get => _speaks;
        init => (_speaks, All[0]) = (value, new(0, All[0]!.Name, value.Version));
    }
    readonly Speaks _speaks = Speaks.Here;
    public override long Sent => _sent + _guests.Sum(g => g?.Link.Sent ?? 0);

    /// <param name="code">Only for tests between computers. Null: a random one.</param>
    public Host(IWire wire, Same same, string name, string? code = null) : base(wire)
    {
        Code = code ?? RandomNumberGenerator.GetString(Letters, CodeLetters).Insert(CodeLetters / 2, "-");
        _same = same;
        All[0] = new(0, Clean(name, 0));
    }

    private protected override void Tell(byte[] message)
    {
        Remember(0, message);
        foreach (var g in _guests) g?.Link.Say(message);
        if ((Kind)message[1] == Kind.Dent) Did(All[0]!, Kind.Dent, message.AsSpan(Head), 0, true);          // now it has its place among those of the others here too
    }

    /// <summary>Tells one who has just come what happened before.</summary>
    public void SayTo(int number, Kind kind, ReadOnlySpan<byte> data) => _guests[number]?.Link.Say(Message(0, kind, 0, data, true));

    void Remember(int from, byte[] message)
    {
        var kind = (Kind)message[1];
        var story = _story[from];
        if (kind == Kind.Car) story.Clear();
        if (kind is Kind.Sky or Kind.Event) _latest[(int)kind] = message;
        if (kind is not (Kind.Car or Kind.Paint or Kind.Load or Kind.Hit)) return;
        if (kind is Kind.Paint or Kind.Load) story.RemoveAll(m => (Kind)(m[1] & ~IsOld) == kind);
        var old = (byte[])message.Clone();
        old[1] |= IsOld;
        if (kind is Kind.Paint or Kind.Load) story.Insert(Math.Min(1, story.Count), old); else story.Add(old);           // before the hits, so that a newcomer's computer bends the car once
    }

    private protected override void Take(ReadOnlySpan<byte> packet, SocketAddress from)
    {
        var r = new Reader(packet);
        var kind = (Packet)r.Byte();
        if (kind == Packet.Ask) { Asked(ref r, packet.Length, from); return; }
        if (kind == Packet.Search) { Searched(ref r, packet.Length, from); return; }
        ulong token = r.Long();
        int n = Array.FindIndex(_guests, g => g != null && g.Link.Token == token);
        if (n < 0 && kind == Packet.Data && _asking.Find(g => g.Link.Token == token) is { } asks && asks.Link.To.Equals(from) && Comes(asks)) n = asks.Number;
        if (n < 0 || !r.Ok || !_guests[n]!.Link.To.Equals(from)) return;
        var guest = _guests[n]!;
        if (kind == Packet.Bye) { Leaves(n); return; }
        if (kind != Packet.Data) return;
        if (!guest.Packets.May(Now)) return;
        guest.Link.Heard = Now;
        guest.Link.Confirm(ref r, Now);
        while (r.Ok && r.Left > 0)
        {
            var section = (Section)r.Byte();
            var bytes = r.Bytes(r.Short());
            if (!r.Ok) return;
            if (section == Section.Pose) Moves(n, guest, bytes);
            else if (section == Section.Traffic) OfTraffic?.Invoke(n, bytes);
            else if (section == Section.Message && guest.Messages.May(Now) && guest.Link.Next(bytes, out var message) && !Says(n, message)) { guest.Link.Bye(); Leaves(n); return; }
        }
    }

    void Moves(int n, Guest guest, ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        r.Byte();                                                       // who: only itself
        uint stamp = r.Int();
        r.Byte();                                                       // its way to the host: only the host says that
        var pose = Pose.Read(ref r);
        if (!r.Ok || !OnLand(pose)) return;
        if (guest.Pose is { } last && (int)(stamp - last.Stamp) is <= 0 and > -10000) return;             // came twice, or too late, see Smooth.Take: it is no way that the car went
        if (!Gets(guest, pose)) return;
        guest.Pose = (stamp, pose);
        All[n]!.Rest = RestOf(ref r, All[n]!.Rest);
        All[n]!.Car.Delay = guest.Link.Delay;
        All[n]!.Car.Take(stamp, pose, Now);
    }

    /// <summary>Can its car be there now? A jump is one only when it was put somewhere, and not all the time: the traffic has to be made anew there.</summary>
    bool Gets(Guest guest, in Pose pose)
    {
        if (guest.Pose is { Pose: var last })
        {
            double far = Math.Sqrt((pose.X - last.X) * (pose.X - last.X) + (pose.Y - last.Y) * (pose.Y - last.Y));
            if (!guest.Drives.May(Now, far) && !((pose.Put != last.Put || Now - guest.Moved > Stuck) && guest.Jumps.May(Now))) return false;
        }
        guest.Moved = Now;
        return true;
    }

    /// <summary>False when it says more than anybody takes. What only the host can say, or a newer game, is skipped.</summary>
    bool Says(int n, ReadOnlySpan<byte> message)
    {
        var r = new Reader(message);
        r.Byte();
        var kind = (Kind)r.Byte();
        uint stamp = r.Int();
        if (!r.Ok) return true;
        if (kind >= Kind.Passed)
        {
            if (message.Length > Head + LongestTold || !_guests[n]!.May.May(kind, Now)) return true;
            var passes = Message(n, kind, stamp, message[Head..]);       // nobody knows here what it is, so it isn't kept for those who come later
            for (int i = 1; i < Players; i++) if (i != n) _guests[i]?.Link.Say(passes);
            return true;
        }
        if (kind is not (Kind.Car or Kind.Hit or Kind.Paint or Kind.Load or Kind.Shove or Kind.Dent or Kind.Blaze or Kind.Event or Kind.Knock) || message.Length > Link.LongestMessage) return true;
        if (!_guests[n]!.May.May(kind, Now)) return true;                // before anybody gets it, so that the car is the same for all
        var data = message[Head..];
        if (kind == Kind.Paint && NameEnd(data) > LongestPaint || kind == Kind.Load && data.Length > LongestTold) data = default;
        if (kind != Kind.Blaze && data.Length > LongestTold) data = data[..LongestTold];
        if (Allows?.Invoke(n, kind, data.ToArray()) == false) return true;
        if (!Did(All[n]!, kind, data, stamp, false)) return false;
        if (kind is Kind.Blaze or Kind.Event or Kind.Knock) return true;     // said to the host alone, who tells all what comes of it
        var bytes = Message(n, kind, stamp, data);
        Remember(n, bytes);
        for (int i = 0; i < Players; i++) if (i != n || kind == Kind.Dent) _guests[i]?.Link.Say(bytes);                // a dent to whoever saw it too, who learns its place among the others from that
        return true;
    }

    /// <summary>Somebody at home looks for games. See Search for what the answer must look like.</summary>
    void Searched(ref Reader r, int length, SocketAddress from)
    {
        if (length < Search.QuestionSize || r.Int() != Magic) return;
        ulong nonce = r.Long();
        if (!Home.Has(from)) { Note("search ignored", from, "why=outside"); return; }
        if (!_found.May(Now)) return;
        var w = new Writer(_reply);
        w.Byte((byte)Packet.Found);
        w.Long(nonce);
        w.Long(_id);
        w.Short(Speaks.Version);
        w.Long(_same.Files);
        w.Byte(There.Count());
        w.Byte(Players);
        w.Text(All[0]!.Name);
        Built.Write(ref w);                                             // older games don't read on
        w.Short(Speaks.Oldest);
        Wire.Send(w.Written, from);
        Note("search answered", from, $"error={Wire.Error}");
    }

    /// <summary>Once each, and not without end: anybody can ask as often as they want. Those from outside leave room for those at home.</summary>
    void Note(string what, SocketAddress from, string more)
    {
        bool home = Home.Has(from);
        var text = $"{what} from={Home.Text(from).Split(':')[0]} home={(home ? "yes" : "no")} {more}";
        if (Log != null && _noted.Count < (home ? 200 : 100) && _noted.Add(text)) Log(text);
    }

    void Asked(ref Reader r, int length, SocketAddress from)
    {
        if (length < Joining.AskSize || r.Int() != Magic) return;       // an answer is never longer than the question, so nobody can be flooded through this
        ushort version = r.Short();
        ulong nonce = r.Long();
        if (!r.Ok) return;
        // one from before 19 names no oldest version, and is refused by its own
        if (version < Speaks.Oldest || !Speaks.With(new(version, r.Short()))) { Refuse(Why.Version, nonce, from, more: $" version={version}"); return; }
        ulong who = r.Long();
        string code = r.Text(CodeLetters);
        ulong files = r.Long();
        string name = r.Text(Joining.NameBytes);
        if (!r.Ok) return;
        var built = Build.Read(ref r) ?? default;
        bool home = Home.Has(from);
        // at home nobody needs the code. Whoever sends one anyway looks for the game that has it, and this may be another
        if ((!home || code != "") && code != Plain(Code)) { Refuse(Why.Code, nonce, from); return; }
        if ((Array.Find(_guests, Asked) ?? _asking.Find(Asked)) is not { } guest)
        {
            if (files != _same.Files) { Refuse(Why.Files, nonce, from, new(files)); return; }
            _asking.RemoveAll(g => g.Who == who || Now - g.Link.Heard > Quiet);
            // who comes back gets the old place. Then one that is free, and one of somebody who is silent
            int n = Array.FindIndex(_guests, g => g?.Who == who);
            if (n < 0) n = Free(g => g == null);
            if (n < 0) n = Free(g => g != null && Now - g.Link.Heard > Quiet);         // null: someone else is just coming in there
            if (n < 0 || _asking.Count >= MostAsking) { Refuse(Why.Full, nonce, from); return; }
            var to = new SocketAddress(from.Family, from.Size);
            from.Buffer.Span[..from.Size].CopyTo(to.Buffer.Span);
            _asking.Add(guest = new(new Link(Wire, to, BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8))) { Heard = Now }, nonce, who, n, name, version));
            Note("join let in", from, $"code={(home ? "not needed" : "right")} version={version} build={built.Commit:x8}@{built.Time}");
        }
        var w = new Writer(_reply);
        w.Byte((byte)Packet.Welcome);
        w.Long(nonce);
        w.Long(guest.Link.Token);
        w.Byte(guest.Number);
        w.Short(Speaks.Version);
        w.Short(Speaks.Oldest);
        Built.Write(ref w);
        w.Long(_same.Files);
        guest.Link.Raw(w.Written);

        bool Asked(Guest? g) => g != null && g.Nonce == nonce && g.Link.To.Equals(from);
        int Free(Func<Guest?, bool> free) => Array.FindIndex(Enumerable.Range(0, Players).ToArray(), i => i > 0 && free(_guests[i]) && !_asking.Exists(a => a.Number == i));
    }

    /// <summary>A code as it is compared: typed in small letters, with or without the dash.</summary>
    internal static string Plain(string code) => new([.. code.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);

    void Refuse(Why why, ulong nonce, SocketAddress to, Same has = default, string more = "")
    {
        if (Math.Floor(Now) != _second) (_second, _refused) = (Math.Floor(Now), 0);
        if (_refused++ >= Answers) return;
        var w = new Writer(_reply);
        w.Byte((byte)Packet.Refuse);
        w.Long(nonce);
        w.Byte((byte)why);
        if (why == Why.Files) w.Long(_same.Files);                      // older games don't read on
        if (why is Why.Version or Why.Files) { w.Short(Speaks.Version); Built.Write(ref w); w.Short(Speaks.Oldest); }
        Wire.Send(w.Written, to);
        Note("join refused", to, why == Why.Files ? $"why={why} differs={_same.Differs(has)} here={_same} there={has}" : $"why={why}{more}");
    }

    /// <summary>It has answered the Welcome, so it is where it says.</summary>
    bool Comes(Guest guest)
    {
        var (link, n) = (guest.Link, guest.Number);
        _asking.Remove(guest);
        if (_guests[n] is { } before)
        {
            if (before.Who != guest.Who && Now - before.Link.Heard <= Quiet) { link.Bye(); return false; }       // that one was only silent for a while
            Leaves(n);
        }
        _guests[n] = guest;
        All[n] = new(n, Clean(guest.Name, n), guest.Version);
        for (int i = 0; i < Players; i++)
            if (All[i] is { } other)
            {
                link.Say(Comes(other, i != n));
                if (i == n) continue;
                foreach (var m in _story[i]) link.Say(m);
                _guests[i]?.Link.Say(Comes(All[n]!, false));
            }
        foreach (var m in _latest) if (m != null) link.Say(m);
        Did(All[n]!, Kind.Comes, default, 0, false);
        return true;

        byte[] Comes(Player p, bool old) => Message(p.Number, Kind.Comes, 0, Coming(p), old);
    }

    void Leaves(int n)
    {
        _sent += _guests[n]!.Link.Sent;
        _guests[n] = null;
        _story[n].Clear();
        var gone = All[n]!;
        All[n] = null;
        // the last word about it comes from the host, whom nothing keeps waiting
        Did(All[0]!, Kind.Goes, [(byte)n, .. Encoding.UTF8.GetBytes(gone.Name)], 0, true);
        foreach (var g in _guests) g?.Link.Say(Message(0, Kind.Goes, 0, [(byte)n]));
    }

    private protected override void Send()
    {
        for (int n = 1; n < Players; n++)
        {
            if (_guests[n] is not { } g) continue;
            if (Now - g.Link.Heard > Silence || g.Link.Full) { g.Link.Bye(); Leaves(n); continue; }
            g.Link.Send(Now, Poses(i => i == 0 ? Own : _guests[i]?.Pose, n, i => _guests[i]?.Link.Delay ?? 0));
        }
    }

    private protected override void SayAlive(bool repeats)
    {
        foreach (var g in _guests) g?.Link.Lives(repeats);
    }

    public override void Dispose()
    {
        foreach (var g in _guests) g?.Link.Bye();
        base.Dispose();
    }
}
