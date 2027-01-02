using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Online;

/// <summary>A game that somebody hosts at home. Id: made up by its host. Not: why this computer can't join it, or None.</summary>
public sealed record FoundGame(ulong Id, string Name, int Players, int Most, Why Not, SocketAddress At)
{
    /// <summary>The network version of its host.</summary>
    public ushort Version { get; init; } = Same.Version;
    /// <summary>The oldest version that its host plays with.</summary>
    public ushort Oldest { get; init; } = Same.Oldest;
    /// <summary>Of its host. Null: a game from before builds were sent.</summary>
    public Build? Built { get; init; }
}

/// <summary>
/// Looks for games at home: asks everybody in each network of this computer, several times in the first seconds and then now and then, because packets get lost and somebody may only begin to host.
/// Some networks and firewalls swallow such a question or its answers. Where no other computer has answered after Wait, it asks each address of that network by itself, a few in each frame.
/// The question and the answer must look the same in every version of the game, or another version could not be told. What is new goes to the end of the answer, where older games don't read on.
/// </summary>
public sealed class Search : IDisposable
{
    /// <summary>Bytes. A host answers no shorter question, and never with more than it, so nobody can be flooded through it. Sends: what this one sends, so that a later host can say more.</summary>
    internal const int QuestionSize = 64, Sends = 160;
    public const double Patience = 3;                                   // s until it says that there is nothing
    const double Often = .5, Seldom = 2, Gone = 7;                      // s between two questions, at first and after Patience, and until a game that is silent leaves the list
    const int Most = 20;
    internal const double Wait = 1, Pace = .006;                        // s before it asks each address, and between two of them
    const double Soon = 5, Rarely = 15;                                 // s from one such round to the second, and then to each later one
    const int AtOnce = 8, Rounds = 3;                                   // addresses in one frame, and networks in which it does so

    /// <summary>Into one network: to the address that all in it hear. Own: of this computer.</summary>
    public sealed record Way(string Name, IWire Wire, SocketAddress To, SocketAddress? Own = null)
    {
        /// <summary>The single addresses in it, in the order in which they are asked.</summary>
        public IReadOnlyList<SocketAddress> Each { get; init; } = [];
        /// <summary>Another thread asks the single addresses, because the system takes up to a millisecond for one that it doesn't know yet. Not for a stand-in of the tests.</summary>
        public bool Aside { get; init; }
        internal Task Sends = Task.CompletedTask;                       // while it runs, nobody else sends on this wire
        internal SocketError Error;
        internal bool Sent;
        internal double Heard = double.NegativeInfinity, Round = double.NaN;    // when another computer last answered what all were asked, and when the round began or begins
        internal int Asked, Done;                                       // addresses in this round, and rounds
    }

    /// <summary>By: the way on which its answer came first. ToAll: when it last answered what all were asked.</summary>
    sealed record Found(FoundGame Game, double Heard, double ToAll, Way By);

    readonly Task<Way[]> _opens;
    readonly Same _here;
    readonly Action<string>? _log;
    readonly ulong _nonce = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)), _directNonce = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));      // the answer says with it which question came through
    readonly byte[] _question = new byte[Sends], _direct = new byte[Sends], _in = new byte[2048];
    readonly SocketAddress _from = new(AddressFamily.InterNetwork);
    readonly List<Found> _found = [];
    double _began = double.NaN, _asked = double.NegativeInfinity, _now;
    int _questions, _directs, _failed, _answers, _bad;
    SocketError _failure;
    bool _told;

    /// <summary>opens: see Open.</summary>
    public Search(Task<Way[]> opens, Same here, Action<string>? log = null)
    {
        (_opens, _here, _log) = (opens, here, log);
        Write(_question, _nonce);
        Write(_direct, _directNonce);
    }

    static void Write(byte[] question, ulong nonce)
    {
        var w = new Writer(question);
        w.Byte((byte)Packet.Search);
        w.Int(Party.Magic);
        w.Long(nonce);
    }

    /// <summary>The first questions are still on their way.</summary>
    public bool Looking { get; private set; } = true;
    /// <summary>In the order in which they were found.</summary>
    public IEnumerable<FoundGame> Games => _found.Select(f => f.Game);

    /// <summary>A socket for each network. local: only this computer. last: a host to ask first when each address is asked. Another thread does it.</summary>
    public static Task<Way[]> Open(int port, bool local, Action<string>? log, SocketAddress? last = null) => Task.Run(() =>
    {
        List<Way> ways = [];
        try
        {
            var home = local ? new Home([new("this_computer", IPAddress.Loopback, IPAddress.Broadcast, false)], []) : Home.Read();
            log?.Invoke($"search port={port} {home}");
            int rounds = 0;
            foreach (var net in home.Nets.OrderByDescending(n => n.Routed))
                if ((local ? net.Own : net.All) is { } to)
                    try
                    {
                        SocketAddress[] each = [.. net.Others().Select(a => new IPEndPoint(a, port).Serialize()).OrderByDescending(a => a.Equals(last))];
                        ways.Add(new(net.ToString(), new UdpWire(new(net.Own, 0), true), new IPEndPoint(to, port).Serialize(), new IPEndPoint(net.Own, port).Serialize()) { Each = each.Length > 0 && rounds++ < Rounds ? each : [], Aside = true });
                    }
                    catch (SocketException e) { log?.Invoke($"search failed network={net} error={e.SocketErrorCode} code={e.ErrorCode} doing=open"); }
        }
        catch (NetworkInformationException e) { log?.Invoke($"search failed error={e.ErrorCode} doing=networks message={e.Message}"); }
        return ways.ToArray();
    });

    /// <summary>In every frame. now: in seconds.</summary>
    public void Step(double now)
    {
        if (!_opens.IsCompleted) return;
        var ways = _opens.Result;
        if (double.IsNaN(_began)) _began = now;
        _now = now;
        foreach (var way in ways)
            for (int i = 0; i < 100 && way.Wire.Receive(_in, _from) is >= 0 and var n; i++) if (n > 0) Take(_in.AsSpan(0, n), way, ways);
        foreach (var gone in _found.Where(f => now - f.Heard > Gone).ToArray())
        {
            _found.Remove(gone);
            _log?.Invoke($"search lost at={Home.Text(gone.Game.At)}");
        }
        foreach (var way in ways) if (way.Each.Count > 0) AskEach(way);
        Looking = now - _began < Patience || ways.Any(w => w is { Done: 0, Asked: > 0 });      // the first round takes longer where frames are slow
        if (!Looking && !_told)
        {
            _told = true;
            if (_found.Count == 0) _log?.Invoke($"search nothing after={Patience} {Counts}");
        }
        if (now - _asked < (Looking ? Often : Seldom) || ways.Any(w => !w.Sends.IsCompleted)) return;
        // one that the last question to all didn't reach is asked by itself, or it would leave the list
        foreach (var f in _found) if (f.ToAll < _asked) Direct(f.By, f.Game.At);
        _asked = now;
        foreach (var way in ways)
        {
            way.Wire.Send(_question, way.To);
            _questions++;
            if (way.Sent && way.Wire.Error == way.Error) continue;
            (way.Sent, way.Error) = (true, way.Wire.Error);
            _log?.Invoke($"search asks network={way.Name} to={Home.Text(way.To)} error={(way.Error == SocketError.Success ? "none" : $"{way.Error} code={(int)way.Error}")}");
        }
    }

    /// <summary>The next few addresses of its round, or nothing while none is due.</summary>
    void AskEach(Way way)
    {
        if (double.IsNaN(way.Round)) way.Round = _began + Wait;
        if (_now < way.Round || !way.Sends.IsCompleted) return;
        if (way.Asked == 0)
        {
            if (_now - way.Heard < Gone) { way.Round = _now + 1; return; }               // the question to all works here
            way.Round = _now;
            if (way.Done == 0) _log?.Invoke($"search direct begins network={way.Name} addresses={way.Each.Count} seconds={_now - _began:0}");
        }
        int due = Math.Min(way.Each.Count, (int)((_now - way.Round) / Pace) + 1);
        int from = way.Asked, to = Math.Min(due, from + AtOnce);
        way.Asked = to;
        void Send() { for (int i = from; i < to; i++) Direct(way, way.Each[i]); }
        if (!way.Aside) Send(); else if (from < to) way.Sends = Task.Run(Send);
        if (way.Asked < way.Each.Count) return;
        (way.Asked, way.Round) = (0, _now + (way.Done++ == 0 ? Soon : Rarely));
    }

    void Direct(Way way, SocketAddress to)
    {
        way.Wire.Send(_direct, to);
        Interlocked.Increment(ref _directs);
        if (way.Wire.Error == SocketError.Success) return;
        Interlocked.Increment(ref _failed);                             // nobody has that address, or the system doesn't let the game ask. The others are asked all the same
        _failure = way.Wire.Error;
    }

    string Counts => $"asked={_questions} direct={_directs}{(_failed > 0 ? $" failed={_failed} error={_failure}" : "")} answers={_answers} bad={_bad}";

    void Take(ReadOnlySpan<byte> packet, Way way, Way[] ways)
    {
        var r = new Reader(packet);
        bool found = r.Byte() == (byte)Packet.Found;
        ulong nonce = r.Long();
        bool direct = nonce == _directNonce, answers = found && (direct || nonce == _nonce);
        ulong id = r.Long();
        ushort version = r.Short();
        ulong files = r.Long();
        int players = r.Byte(), most = r.Byte();
        string name = r.Text(Party.LongestName);
        var built = r.Ok ? Build.Read(ref r) : null;
        ushort oldest = r.Ok && r.Left >= sizeof(ushort) ? r.Short() : version;              // before 19 a game played with its own version only
        if (!answers || !r.Ok || players < 1 || players > most)
        {
            if (_bad++ == 0) _log?.Invoke($"search refused from={Home.Text(_from)} why={(!answers ? "no answer to this question" : "bad data")} bytes={packet.Length}");
            return;
        }
        _answers++;
        if (!direct && !ways.Any(w => w.Own is { } own && Home.SameComputer(own, _from))) way.Heard = _now;            // a second copy on this computer says nothing about the network
        var not = !Speaks.Here.With(new(version, oldest)) ? Why.Version : players == most ? Why.Full : Why.None;
        int i = _found.FindIndex(f => f.Game.Id == id);
        if (i < 0 && _found.Count == Most) return;
        // it answers in each network that both are in, and stays at the first of its addresses
        var at = i < 0 ? new SocketAddress(_from.Family, _from.Size) : _found[i].Game.At;
        if (i < 0) _from.Buffer.Span[.._from.Size].CopyTo(at.Buffer.Span);
        var game = new FoundGame(id, Party.Clean(name, 0), players, most, not, at) { Version = version, Oldest = oldest, Built = built };
        if (i < 0 || _found[i].Game != game) _log?.Invoke($"search found at={Home.Text(at)} players={players}/{most} version={version} by={(direct ? "direct" : "broadcast")} build={(built is { } b ? $"{b.Commit:x8}@{b.Time}" : "none")} joinable={(not == Why.None ? "yes" : $"no why={not}")}{(files != _here.Files ? $" differs={_here.Differs(new(files))} here={_here} there={new Same(files)}" : "")}");
        if (i < 0) _found.Add(new(game, _now, direct ? double.NegativeInfinity : _now, way));
        else _found[i] = _found[i] with { Game = game, Heard = _now, ToAll = direct ? _found[i].ToAll : _now };
    }

    public void Dispose()
    {
        _log?.Invoke($"search ends seconds={(double.IsNaN(_began) ? 0 : _now - _began):0} {Counts} games={_found.Count}");
        _opens.ContinueWith(o => { foreach (var way in o.Result) way.Sends.ContinueWith(_ => way.Wire.Dispose()); }, TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}
