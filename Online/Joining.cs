using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Online;

/// <summary>Somebody who plays in the city of another. Until Joined it asks to be let in.</summary>
public sealed class Joining : Party
{
    internal const int AskSize = 160, NameBytes = 64;
    const double Asks = .25, Gives = 6;                                 // s between two questions, and until it gives up

    readonly SocketAddress _host;
    readonly ulong _nonce = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));
    readonly byte[] _ask;
    readonly Limits[] _may = [.. Enumerable.Range(0, Players).Select(_ => new Limits(3))];
    Why _refused = Why.NoAnswer;                                         // so far
    Link? _link;
    double _began = double.NaN, _asked = double.NegativeInfinity;
    long _sent;

    /// <summary>What the host said that it has, when it let this one in or refused because of that.</summary>
    public Same? HostHas { get; private set; }
    /// <summary>The build and the network version of the host, once it has let this one in, or refused because it has another game. Null: it is from before they were sent.</summary>
    public (Build Built, ushort Version)? HostRuns { get; private set; }
    public bool Joined => _link != null;
    /// <summary>s since the host was heard last. NaN before it let this one in.</summary>
    public double Quiet => _link == null ? double.NaN : Now - _link.Heard;
    public override long Sent => _sent + (_link?.Sent ?? 0);

    /// <summary>A number for this program, by which the host knows it again after it was gone. Made up anew each time that it starts.</summary>
    public static readonly ulong This = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));

    /// <param name="code">Empty: to hear whether the host wants one.</param>
    /// <param name="name">Empty: the host gives it one.</param>
    /// <param name="who">See This.</param>
    /// <param name="speaks">Another one only in tests.</param>
    public Joining(IWire wire, SocketAddress host, string code, Same same, string name, ulong who, Build built = default, Speaks? speaks = null) : base(wire)
    {
        _host = host;
        var (version, oldest) = speaks ?? Speaks.Here;
        var w = new Writer(_ask = new byte[AskSize]);
        w.Byte((byte)Packet.Ask);
        w.Int(Magic);
        w.Short(version);                                               // up to the nonce all versions have the same, so that every host can refuse
        w.Long(_nonce);
        w.Short(oldest);
        w.Long(who);
        code = Host.Plain(code);
        w.Text(code.Length <= Host.CodeLetters ? code : "");
        w.Long(same.Files);
        w.Text(name.Trim() == "" ? "" : Clean(name, 0));
        built.Write(ref w);                                             // behind it there is room: 0 there says that nothing was sent
    }

    private protected override void Tell(byte[] message) => _link?.Say(message);

    private protected override void Take(ReadOnlySpan<byte> packet, SocketAddress from)
    {
        if (!from.Equals(_host)) return;
        var r = new Reader(packet);
        var kind = (Packet)r.Byte();
        ulong key = r.Long();                                           // the number that it asked with, or the token
        if (!r.Ok) return;
        if (_link == null)
        {
            if (key != _nonce) return;
            if (kind == Packet.Refuse)
            {
                var why = (Why)r.Byte();
                if (why == Why.Files && r.Left >= sizeof(ulong)) HostHas = new(r.Long());
                if (why is Why.Version or Why.Files or > Why.Closed && r.Left >= sizeof(ushort) + Build.Size && r.Short() is var version && Build.Read(ref r) is { } built) HostRuns = (built, version);
                if (why == Why.Full) _refused = why;                    // maybe somebody there is gone, and the host only doesn't know it yet: it asks again
                else Over = why is Why.Code or Why.Version or Why.Files ? why : why > Why.Closed ? Why.Version : Why.NoAnswer;                 // one that this game doesn't know: it is too old
            }
            if (kind != Packet.Welcome) return;
            ulong token = r.Long();
            int number = r.Byte();
            if (!r.Ok || number is 0 or >= Players) return;
            if (r.Left >= 2 * sizeof(ushort) + Build.Size + sizeof(ulong))
            {
                ushort version = r.Short();
                r.Short();                                              // the oldest that it plays with
                HostRuns = (Build.Read(ref r)!.Value, version);
                HostHas = new(r.Long());
            }
            (_link, Number) = (new(Wire, _host, token) { Heard = Now }, number);
            return;
        }
        if (key != _link.Token) return;
        if (kind == Packet.Bye) Over = Why.Closed;
        if (kind != Packet.Data) return;
        _link.Heard = Now;
        _link.Confirm(ref r, Now);
        while (r.Ok && r.Left > 0)
        {
            var section = (Section)r.Byte();
            var bytes = r.Bytes(r.Short());
            if (!r.Ok) return;
            if (section == Section.Pose) Moves(bytes);
            else if (section == Section.Traffic) OfTraffic?.Invoke(0, bytes);
            else if (section == Section.Message && _link.Next(bytes, out var message)) Says(message);
        }
    }

    void Moves(ReadOnlySpan<byte> bytes)
    {
        var r = new Reader(bytes);
        int who = r.Byte();
        uint stamp = r.Int();
        double way = r.Byte() * WayStep;                                // of the other one to the host, as the host measured it: one at home and one far away are in one game
        var pose = Pose.Read(ref r);
        if (!r.Ok || !OnLand(pose) || who == Number || this[who] is not { } p) return;
        p.Rest = RestOf(ref r, p.Rest);
        p.Car.Delay = who == 0 ? _link!.Delay : way + _link!.Delay + Every / 2;                     // and half of the time that it waits at the host for the next packet
        p.Car.Take(stamp, pose, Now);
    }

    void Says(ReadOnlySpan<byte> message)
    {
        var r = new Reader(message);
        int who = r.Byte(), what = r.Byte();
        uint stamp = r.Int();
        if (!r.Ok || who >= Players) return;
        var (kind, old) = ((Kind)(what & ~IsOld), (what & IsOld) != 0);
        var data = message[Head..];
        if (!_may[who].May(kind, Now, old)) return;
        if (kind == Kind.Comes) All[who] = new(who, Clean(Named(data), who), VersionOf(data));
        else if (kind == Kind.Goes)
        {
            if (who != 0 || data.Length < 1 || data[0] is 0 or >= Players || data[0] == Number || All[data[0]] is not { } gone) return;
            All[data[0]] = null;
            if (All[0] is { } host) Did(host, kind, [data[0], .. Encoding.UTF8.GetBytes(gone.Name)], 0, true);
            return;
        }
        if (All[who] is { } p && !Did(p, kind, data, stamp, old)) Over = Why.Lost;
    }

    private protected override void Send()
    {
        if (double.IsNaN(_began)) _began = Now;
        if (_link != null)
        {
            if (Now - _link.Heard > Silence || _link.Full) Over = Why.Lost;
            else _link.Send(Now, Poses(i => i == Number ? Own : null, -1));
        }
        else if (Now - _began > Gives) Over = _refused;
        else if (Now - _asked >= Asks)
        {
            _asked = Now;
            Wire.Send(_ask, _host);
            _sent += _ask.Length + 28;
        }
    }

    private protected override void SayAlive(bool repeats) => _link?.Lives(repeats);

    public override void Dispose()
    {
        _link?.Bye();
        base.Dispose();
    }
}
