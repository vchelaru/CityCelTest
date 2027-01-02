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
/// The question and the answer must look the same in every version of the game, or another version could not be told. What is new goes to the end of the answer, where older games don't read on.
/// </summary>
public sealed class Search : IDisposable
{
    /// <summary>Bytes. A host answers no shorter question, and never with more than it, so nobody can be flooded through it. Sends: what this one sends, so that a later host can say more.</summary>
    internal const int QuestionSize = 64, Sends = 160;
    public const double Patience = 3;                                   // s until it says that there is nothing
    const double Often = .5, Seldom = 2, Gone = 7;                      // s between two questions, at first and after Patience, and until a game that is silent leaves the list
    const int Most = 20;

    /// <summary>Into one network: to the address that all in it hear.</summary>
    public sealed record Way(string Name, IWire Wire, SocketAddress To)
    {
        internal SocketError Error;
        internal bool Sent;
    }

    readonly Task<Way[]> _opens;
    readonly Same _here;
    readonly Action<string>? _log;
    readonly ulong _nonce = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));
    readonly byte[] _question = new byte[Sends], _in = new byte[2048];
    readonly SocketAddress _from = new(AddressFamily.InterNetwork);
    readonly List<(FoundGame Game, double Heard)> _found = [];
    double _began = double.NaN, _asked = double.NegativeInfinity, _now;
    int _questions, _answers, _bad;
    bool _told;

    /// <summary>opens: see Open.</summary>
    public Search(Task<Way[]> opens, Same here, Action<string>? log = null)
    {
        (_opens, _here, _log) = (opens, here, log);
        var w = new Writer(_question);
        w.Byte((byte)Packet.Search);
        w.Int(Party.Magic);
        w.Long(_nonce);
    }

    /// <summary>The first questions are still on their way.</summary>
    public bool Looking { get; private set; } = true;
    /// <summary>In the order in which they were found.</summary>
    public IEnumerable<FoundGame> Games => _found.Select(f => f.Game);

    /// <summary>A socket for each network. local: only this computer. Another thread does it.</summary>
    public static Task<Way[]> Open(int port, bool local, Action<string>? log) => Task.Run(() =>
    {
        List<Way> ways = [];
        try
        {
            var home = local ? new Home([new("this_computer", IPAddress.Loopback, IPAddress.Broadcast, false)], []) : Home.Read();
            log?.Invoke($"search port={port} {home}");
            foreach (var net in home.Nets)
                if ((local ? net.Own : net.All) is { } to)
                    try { ways.Add(new(net.ToString(), new UdpWire(new(net.Own, 0), true), new IPEndPoint(to, port).Serialize())); }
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
            for (int i = 0; i < 100 && way.Wire.Receive(_in, _from) is >= 0 and var n; i++) if (n > 0) Take(_in.AsSpan(0, n));
        foreach (var (game, _) in _found.Where(f => now - f.Heard > Gone).ToArray())
        {
            _found.RemoveAll(f => f.Game == game);
            _log?.Invoke($"search lost at={Home.Text(game.At)}");
        }
        Looking = now - _began < Patience;
        if (!Looking && !_told)
        {
            _told = true;
            if (_found.Count == 0) _log?.Invoke($"search nothing after={Patience} {Counts}");
        }
        if (now - _asked < (Looking ? Often : Seldom)) return;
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

    string Counts => $"asked={_questions} answers={_answers} bad={_bad}";

    void Take(ReadOnlySpan<byte> packet)
    {
        var r = new Reader(packet);
        bool answers = r.Byte() == (byte)Packet.Found && r.Long() == _nonce;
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
        var not = !Speaks.Here.With(new(version, oldest)) ? Why.Version : files != _here.Files ? Why.Files : players == most ? Why.Full : Why.None;
        int i = _found.FindIndex(f => f.Game.Id == id);
        if (i < 0 && _found.Count == Most) return;
        // it answers in each network that both are in, and stays at the first of its addresses
        var at = i < 0 ? new SocketAddress(_from.Family, _from.Size) : _found[i].Game.At;
        if (i < 0) _from.Buffer.Span[.._from.Size].CopyTo(at.Buffer.Span);
        var game = new FoundGame(id, Party.Clean(name, 0), players, most, not, at) { Version = version, Oldest = oldest, Built = built };
        if (i < 0 || _found[i].Game != game) _log?.Invoke($"search found at={Home.Text(at)} players={players}/{most} version={version} build={(built is { } b ? $"{b.Commit:x8}@{b.Time}" : "none")} joinable={(not == Why.None ? "yes" : $"no why={not}{(not == Why.Files ? $" differs={_here.Differs(new(files))} here={_here} there={new Same(files)}" : "")}")}");
        if (i < 0) _found.Add((game, _now)); else _found[i] = (game, _now);
    }

    public void Dispose()
    {
        _log?.Invoke($"search ends seconds={(double.IsNaN(_began) ? 0 : _now - _began):0} {Counts} games={_found.Count}");
        _opens.ContinueWith(o => { foreach (var way in o.Result) way.Wire.Dispose(); }, TaskContinuationOptions.OnlyOnRanToCompletion);
    }
}
