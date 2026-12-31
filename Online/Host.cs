using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Online;

/// <summary>The one whose city it is. Passes on to each what the others do, and tells a newcomer what has happened to their cars.</summary>
public sealed class Host : Party
{
    const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";          // none that looks like another
    const int WrongCodes = 10;                                          // in a second. After these nobody is let in until the next one, so that trying all of them takes weeks
    const double Quiet = 2;                                             // s after which a player who is silent makes room for a new one
    const int MostHits = 2000;                                          // of one car for a newcomer
    const double PacketsPerSecond = 150, MessagesPerSecond = 400, Burst = 3000;

    sealed class Guest(Link link, ulong nonce)
    {
        public readonly Link Link = link;
        public readonly ulong Nonce = nonce;
        public (uint Stamp, Pose Pose)? Pose;
        public double Packets = PacketsPerSecond, Messages = Burst, Filled;
    }

    readonly Guest?[] _guests = new Guest?[Players];
    readonly List<byte[]>[] _story = [.. Enumerable.Range(0, Players).Select(_ => new List<byte[]>())];      // of each car: which one it is, and its hits
    readonly byte[]?[] _latest = new byte[]?[(int)Kind.Goes + 1];       // of what the host alone says
    readonly byte[] _reply = new byte[64];
    double _second;
    int _wrong;
    long _sent;

    /// <summary>What a player types who wants to join.</summary>
    public string Code { get; } = RandomNumberGenerator.GetString(Letters, 5);
    /// <summary>What a newcomer must have the same of.</summary>
    public Same Same { get; set; }
    public override long Sent => _sent + _guests.Sum(g => g?.Link.Sent ?? 0);

    public Host(IWire wire, Same same, string name) : base(wire)
    {
        Same = same;
        All[0] = new(0, Clean(name, 0));
    }

    private protected override void Tell(byte[] message)
    {
        Remember(0, message);
        foreach (var g in _guests) g?.Link.Say(message);
    }

    void Remember(int from, byte[] message)
    {
        var kind = (Kind)message[1];
        var story = _story[from];
        if (kind == Kind.Car) story.Clear();
        if (kind == Kind.Mended) story.RemoveAll(m => (Kind)(m[1] & ~IsOld) == Kind.Hit);
        if (kind is Kind.Sky) _latest[(int)kind] = message;
        if (kind != Kind.Car && (kind != Kind.Hit || story.Count > MostHits)) return;
        var old = (byte[])message.Clone();
        old[1] |= IsOld;
        story.Add(old);
    }

    private protected override void Take(ReadOnlySpan<byte> packet, SocketAddress from)
    {
        var r = new Reader(packet);
        var kind = (Packet)r.Byte();
        if (kind == Packet.Ask) { Asked(ref r, packet.Length, from); return; }
        ulong token = r.Long();
        int n = Array.FindIndex(_guests, g => g != null && g.Link.Token == token);
        if (n < 0 || !r.Ok || !_guests[n]!.Link.To.Equals(from)) return;
        var guest = _guests[n]!;
        if (kind == Packet.Bye) { Leaves(n); return; }
        if (kind != Packet.Data) return;
        double passed = Now - guest.Filled;
        guest.Filled = Now;
        guest.Packets = Math.Min(guest.Packets + passed * PacketsPerSecond, PacketsPerSecond);
        guest.Messages = Math.Min(guest.Messages + passed * MessagesPerSecond, Burst);
        if (guest.Packets < 1) return;
        guest.Packets--;
        guest.Link.Heard = Now;
        guest.Link.Confirm(ref r, Now);
        while (r.Ok && r.Left > 0)
        {
            var section = (Section)r.Byte();
            var bytes = r.Bytes(r.Short());
            if (!r.Ok) return;
            if (section == Section.Pose) Moves(n, guest, bytes);
            else if (section == Section.Message && guest.Messages >= 1 && guest.Link.Next(bytes, out var message))
            {
                guest.Messages--;
                if (!Says(n, message)) { guest.Link.Bye(); Leaves(n); return; }
            }
        }
    }

    void Moves(int n, Guest guest, ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        r.Byte();                                                       // who: only itself
        uint stamp = r.Int();
        var pose = Pose.Read(ref r);
        if (!r.Ok) return;
        if (guest.Pose is not { } last || (int)(stamp - last.Stamp) > 0 || (int)(last.Stamp - stamp) > 10000) guest.Pose = (stamp, pose);
        All[n]!.Car.Delay = guest.Link.Delay;
        All[n]!.Car.Take(stamp, pose, Now);
    }

    /// <summary>False when it says what only the host can.</summary>
    bool Says(int n, ReadOnlySpan<byte> message)
    {
        var r = new Reader(message);
        r.Byte();
        var kind = (Kind)r.Byte();
        uint stamp = r.Int();
        if (!r.Ok || kind is not (Kind.Car or Kind.Hit or Kind.Mended or Kind.Shove) || message.Length > Link.LongestMessage) return false;
        var data = message[Head..];
        if (!Did(All[n]!, kind, data, stamp, false)) return false;
        var bytes = Message(n, kind, stamp, data);
        Remember(n, bytes);
        for (int i = 0; i < Players; i++) if (i != n) _guests[i]?.Link.Say(bytes);
        return true;
    }

    void Asked(ref Reader r, int length, SocketAddress from)
    {
        if (length < Joining.AskSize || r.Int() != Magic) return;       // an answer is never longer than the question, so nobody can be flooded through this
        if (Math.Floor(Now) != _second) (_second, _wrong) = (Math.Floor(Now), 0);
        if (_wrong >= WrongCodes) return;
        ushort version = r.Short();
        ulong nonce = r.Long();
        if (version != Same.Version) { Refuse(Why.Version, nonce, from); return; }
        string code = r.Text(8);
        ulong files = r.Long();
        string name = r.Text(Joining.NameBytes);
        if (!r.Ok) return;
        if (code != Code) { _wrong++; Refuse(Why.Code, nonce, from); return; }
        int n = Array.FindIndex(_guests, g => g != null && g.Nonce == nonce && g.Link.To.Equals(from));
        if (n < 0)
        {
            if (files != Same.Files) { Refuse(Why.Files, nonce, from); return; }
            n = Array.FindIndex(_guests, 1, g => g == null);
            if (n < 0 && Array.FindIndex(_guests, 1, g => Now - g!.Link.Heard > Quiet) is > 0 and var quiet) Leaves(n = quiet);
            if (n < 0) { Refuse(Why.Full, nonce, from); return; }
            Comes(n, nonce, name, from);
        }
        var w = new Writer(_reply);
        w.Byte((byte)Packet.Welcome);
        w.Long(nonce);
        w.Long(_guests[n]!.Link.Token);
        w.Byte(n);
        _guests[n]!.Link.Raw(w.Written);
    }

    void Refuse(Why why, ulong nonce, SocketAddress to)
    {
        var w = new Writer(_reply);
        w.Byte((byte)Packet.Refuse);
        w.Long(nonce);
        w.Byte((byte)why);
        Wire.Send(w.Written, to);
    }

    void Comes(int n, ulong nonce, string name, SocketAddress from)
    {
        var to = new SocketAddress(from.Family, from.Size);
        from.Buffer.Span[..from.Size].CopyTo(to.Buffer.Span);
        var link = new Link(Wire, to, BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8))) { Heard = Now };
        _guests[n] = new(link, nonce) { Filled = Now };
        All[n] = new(n, Clean(name, n));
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

        byte[] Comes(Player p, bool old) => Message(p.Number, Kind.Comes, 0, Encoding.UTF8.GetBytes(p.Name), old);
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
            g.Link.Send(Now, Poses(i => i == 0 ? Own : _guests[i]?.Pose, n));
        }
    }

    public override void Dispose()
    {
        foreach (var g in _guests) g?.Link.Bye();
        base.Dispose();
    }
}
