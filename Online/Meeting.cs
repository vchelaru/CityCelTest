using System.Net;

namespace Online;

/// <summary>Why a host and somebody who joins didn't meet over the internet. The first eight are SignalWhy, what the signaling file said or that it said nothing.</summary>
public enum MeetWhy : byte { None, Unreachable, NoGame, Version, Full, Silent, TooMany, Bad, Stun, NoWay, Library }

/// <summary>A channel that is not open yet: what it says has to reach the other end, and the one that offered has to hear the answer. Rtc/RtcWire.cs is the real one.</summary>
public interface IMeets : IChannel
{
    /// <summary>The offer, or the answer to the one it was made with. Null until all addresses of this computer are in it.</summary>
    string? Says { get; }
    /// <summary>The same as far as it is, for when the rest takes too long. Null: nothing yet.</summary>
    string? SaysNow { get; }
    void Hears(string answer);
    /// <summary>Once open: the kinds of address that it goes through, here and there, as "host/srflx". No address itself.</summary>
    string? Pair { get; }
}

public static class Meeting
{
    /// <summary>Who tells a computer its address in the internet. One at a time: the first, and the next one when that gave no address.</summary>
    public static readonly string[] Stun = ["stun:stun.cloudflare.com:3478", "stun:stun.l.google.com:19302"];
    /// <summary>Seconds that a channel may take to know all addresses of its computer, and until a try to join is given up.</summary>
    public const double Gathers = 5, Gives = 30;
    public const int Tries = 2;
    /// <summary>
    /// The signaling lets three joiners of a game wait for the host's answer at once, and says Full to the next: that one asks again after so many seconds, so often. Five who join
    /// at the same moment all get in like that, with no more than the ten joins a minute that a game may have there.
    /// </summary>
    public const double FullAgain = 4;
    public const int FullTries = 3;

    public static MeetWhy Of(SignalWhy why) => (MeetWhy)why;

    /// <summary>For the player.</summary>
    public static string Text(this MeetWhy why) => why switch
    {
        MeetWhy.Stun => "This computer can't find out its address in the internet. Its network or a firewall may block that.",
        MeetWhy.NoWay => "No way to the host through the routers was found. Some networks (phones, companies, VPNs) let no game through.",
        MeetWhy.Library when OperatingSystem.IsBrowser() => "This browser has no WebRTC, which games over the internet need, or it is switched off.",
        MeetWhy.Library => "This computer lacks what games over the internet need: datachannel.dll beside the game, and Microsoft's Visual C++ runtime.",
        _ => ((SignalWhy)why).Text(),
    };

    /// <summary>How many addresses of each kind an offer or answer names, as "host=2,srflx=1". srflx: the one in the internet, which a STUN server told.</summary>
    public static string Kinds(string sdp)
    {
        var kinds = sdp.Split('\n').Where(l => l.StartsWith("a=candidate:")).Select(Kind).GroupBy(k => k).Select(g => $"{g.Key}={g.Count()}").ToArray();
        return kinds.Length > 0 ? string.Join(',', kinds) : "none";
    }

    /// <summary>Of one candidate line.</summary>
    public static string Kind(string candidate) => candidate.Split(' ') is var words && Array.IndexOf(words, "typ") is >= 0 and var i && i + 1 < words.Length ? words[i + 1].Trim() : "unknown";

    /// <summary>The n-th to ask, around the end. "": there is none.</summary>
    internal static string Server(string[] all, int n) => all.Length > 0 ? all[n % all.Length] : "";
    internal static string Name(string server) => server.Split(':') is { Length: > 1 } parts ? parts[1] : "none";

    internal static bool Outside(string sdp) => sdp.Contains(" typ srflx");

    /// <summary>On another thread, so that the one of the game never waits for the internet. In a browser there is none, and what the page is asked for (CityWeb/PageNet.cs) never waits. Whatever a signaling throws is Unreachable.</summary>
    internal static Task<T> Off<T>(Func<Task<T>> asks)
    {
        if (Inline || OperatingSystem.IsBrowser()) return asks();
        var task = Task.Run(asks);
        Asked?.Invoke(task);
        return task;
    }
    /// <summary>For tests with a made-up signaling that answers at once: on the thread that asks, so that nothing depends on when another thread runs.</summary>
    [ThreadStatic] internal static bool Inline;
    /// <summary>For a test without Inline: what this thread has asked for, so that made-up time can wait until it is there.</summary>
    [ThreadStatic] internal static Action<Task>? Asked;

    internal static bool Done<T>(ref Task<T>? task, T failed, out T result)
    {
        result = failed;
        if (task is not { IsCompleted: true } done) return false;
        task = null;
        if (done.IsCompletedSuccessfully) result = done.Result;
        return true;
    }
}

/// <summary>
/// The host's end of meeting over the internet: keeps a room open at the signaling under the game's code, and answers each offer that comes there with a channel, which goes into the host's Wires.
/// The host checks the code once more itself, inside the channel (Host.Asked), so the signaling alone lets nobody in. Step in every frame; no request is made on that thread.
/// </summary>
/// <param name="answers">A channel for the offer, under the address that its packets will come from, with the STUN server to ask. It may throw when the library is missing.</param>
/// <param name="most">Channels at once, open or not yet. An offer beyond that waits at the signaling until there is room.</param>
/// <param name="stun">Null: Meeting.Stun. Empty: none, and then only computers in one network meet.</param>
public sealed class HostMeeting(ISignal signal, string code, int net, Wires wires, Func<SocketAddress, string, string, IMeets> answers, Action<string>? log = null, int most = Party.Players, string[]? stun = null) : IDisposable
{
    readonly string[] _servers = stun ?? Meeting.Stun;
    const double Again = 5, Later = 60;                                 // s until the room is asked for again after it wasn't given, and after the signaling said that it is too much

    sealed class Offer(int n, IMeets? wire, double since)
    {
        public readonly int N = n;
        public readonly IMeets? Wire = wire;                            // null: no channel could be made
        public readonly double Since = since;
        public string? Answer;
        public Task<SignalWhy>? Sends;
        public bool Sent, Over;                                         // Over: open, or ended before
    }

    readonly Dictionary<string, Offer> _offers = [];                    // by ticket, which is a secret of the joiner: never in a recording
    readonly HashSet<string> _waiting = [];
    string? _secret;
    Task<(SignalWhy, string)>? _hosts;
    Task<(SignalWhy, Offered[])>? _polls;
    double _next = double.NegativeInfinity, _polled = double.NegativeInfinity;
    int _count, _stun;
    string _said = "";

    /// <summary>Whether the signaling has answered at all yet, with yes or no.</summary>
    public bool Tried { get; private set; }
    /// <summary>None: the room is open, and whoever has the code finds the game. Else why not, as of the last answer.</summary>
    public MeetWhy Why { get; private set; } = MeetWhy.Unreachable;
    public bool Reached => Tried && Why == MeetWhy.None;

    void Say(string text) => log?.Invoke("signal " + text);

    /// <summary>Only when it is another one than the last: the same request comes every 2 s.</summary>
    void State(string text)
    {
        if (text != _said) Say(_said = text);
    }

    public void Step(double now)
    {
        if (Meeting.Done(ref _hosts, (SignalWhy.Unreachable, ""), out var hosted))
        {
            var (why, secret) = hosted;
            (Tried, Why, _secret) = (true, Meeting.Of(why), why == SignalWhy.None ? secret : null);
            _next = now + (why == SignalWhy.None ? 0 : why == SignalWhy.TooMany ? Later : Again);
            State(why == SignalWhy.None ? "room open" : $"room not open why={why}");
        }
        if (Meeting.Done(ref _polls, (SignalWhy.Unreachable, []), out var polled))
        {
            var (why, offers) = polled;
            if (why == SignalWhy.NoGame)                               // it has forgotten the room, as after 15 s without a word from here
            {
                (_secret, _next) = (null, now);
                State("room gone, opens again");
            }
            else
            {
                Why = Meeting.Of(why);
                State(why == SignalWhy.None ? "room open" : $"room not heard why={why}");
                if (why == SignalWhy.None) Take(offers, now);
            }
        }
        if (_secret == null)
        {
            if (_hosts == null && now >= _next)
                _hosts = Meeting.Off(() => signal.Host(code, net));
        }
        else if (_polls == null && now - _polled >= Signal.HostEvery && _secret is { } secret)
        {
            _polled = now;
            _polls = Meeting.Off(() => signal.Poll(code, secret));
        }
        foreach (var (ticket, o) in _offers)
        {
            if (o.Over || o.Wire is not { } wire) continue;
            if (o.Answer == null && (wire.Says ?? (now - o.Since > Meeting.Gathers ? wire.SaysNow : null)) is { } answer)
            {
                o.Answer = answer;
                if (!Meeting.Outside(answer)) _stun++;
                Say($"answer made offer={o.N} bytes={answer.Length} after={now - o.Since:F2} addresses={Meeting.Kinds(answer)} whole={(wire.Says != null ? "yes" : "no")}");
                Send(ticket, o);
            }
            var sends = o.Sends;
            if (Meeting.Done(ref sends, SignalWhy.Unreachable, out var sent))
            {
                (o.Sends, o.Sent) = (null, sent is SignalWhy.None or SignalWhy.Silent);                 // Silent: the joiner has given up, or waited for 60 s
                Say($"answer sent offer={o.N} why={sent} after={now - o.Since:F2}");
            }
            if (wire.Open)
            {
                o.Over = true;
                Say($"channel open offer={o.N} after={now - o.Since:F2} pair={wire.Pair ?? "unknown"}");
            }
            else if (wire.Ended is { } ended)
            {
                o.Over = true;
                Say($"channel failed offer={o.N} after={now - o.Since:F2} why={ended.Replace(' ', '_')} answered={(o.Sent ? "yes" : "no")}");
            }
        }
    }

    void Send(string ticket, Offer o)
    {
        if (_secret is { } secret && o.Answer is { } answer) o.Sends = Meeting.Off(() => signal.Answer(code, secret, ticket, answer));
    }

    /// <summary>The offers that have no answer at the signaling. Each comes again with every poll until it has one.</summary>
    void Take(Offered[] offers, double now)
    {
        foreach (var offered in offers)
        {
            if (_offers.TryGetValue(offered.Ticket, out var known))
            {
                if (known is { Answer: not null, Sends: null, Over: false }) Send(offered.Ticket, known);              // the answer didn't get there
                continue;
            }
            if (wires.Count >= most)
            {
                if (_waiting.Add(offered.Ticket)) Say($"offer waits why=full channels={wires.Count} most={most}");
                continue;
            }
            int n = ++_count;
            var at = Wires.Address(n);
            IMeets? wire = null;
            string server = Meeting.Server(_servers, _stun);
            try { wire = answers(at, offered.Offer, server); }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
            {
                Say($"offer refused offer={n} why=no channel error={e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}");
            }
            _offers[offered.Ticket] = new(n, wire, now) { Over = wire == null };
            if (wire == null) continue;
            Say($"offer taken offer={n} bytes={offered.Offer.Length} addresses={Meeting.Kinds(offered.Offer)} at={Home.Text(at)} stun={Meeting.Name(server)}");
            wires.Add(at, wire);
        }
        _waiting.RemoveWhere(t => !offers.Any(o => o.Ticket == t));
        foreach (string ticket in _offers.Where(o => o.Value.Over && !offers.Any(f => f.Ticket == o.Key)).Select(o => o.Key).ToArray()) _offers.Remove(ticket);
    }

    /// <summary>Closes the room. The channels are the Wires' own.</summary>
    public void Dispose()
    {
        var secret = _secret;
        _secret = null;
        Say($"room closes offers={_count}");
        Meeting.Off(async () =>
        {
            try { if (secret != null) await signal.Leave(code, secret); }
            finally { (signal as IDisposable)?.Dispose(); }
            return 0;
        });
    }
}

/// <summary>
/// The other end: makes an offer with all addresses of this computer in it, gives it to the signaling under the host's code, waits for the answer, and then for the channel to open.
/// A try that finds no way is made once more with a new offer and the next STUN server. Step in every frame; no request is made on that thread.
/// </summary>
/// <param name="offers">A channel that offers, with the STUN server to ask. It may throw when the library is missing.</param>
/// <param name="stun">Null: Meeting.Stun. Empty: none, and then only computers in one network meet.</param>
public sealed class JoinMeeting(ISignal signal, string code, int net, Func<string, IMeets> offers, Action<string>? log = null, string[]? stun = null) : IDisposable
{
    readonly string[] _servers = stun ?? Meeting.Stun;
    enum Stage { Begins, Gathers, Joins, Waits, Connects, Open, Failed }
    static readonly string[] Steps = ["begins", "no_offer", "offer_not_given", "no_answer", "no_channel", "open", "failed"];

    Stage _stage;
    int _try, _full;                                                    // _full: how often the signaling said that too many are joining
    string _offer = "";
    double _again;
    IMeets? _wire;
    double _since, _posted, _asked;
    bool _outside, _unheard;
    string _ticket = "";
    Task<(SignalWhy, string)>? _joins;
    Task<(SignalWhy, string?)>? _waits;

    /// <summary>Why it is over without a channel. None: not so far.</summary>
    public MeetWhy Failed { get; private set; }
    /// <summary>The step at which it failed, for the recording.</summary>
    public string FailedAt { get; private set; } = "";
    public bool Open => _stage == Stage.Open;

    /// <summary>For the player: what it waits for now.</summary>
    public string Doing => (_stage switch
    {
        Stage.Begins or Stage.Gathers => "Finding this computer's address in the internet...",
        Stage.Joins => _full > 0 ? "Others are joining that game right now. Waiting for a turn..." : "Looking for the game with that code...",
        Stage.Waits => "Waiting for the host's answer...",
        Stage.Connects => "Connecting to the host through the routers...",
        _ => "",
    }) + (_try > 1 && _stage < Stage.Open ? " (second try)" : "");

    void Say(string text) => log?.Invoke("signal " + text);

    /// <summary>The open channel, which is the caller's from then on.</summary>
    public IMeets Take()
    {
        var wire = _wire!;
        _wire = null;
        return wire;
    }

    public void Step(double now)
    {
        if (_stage == Stage.Begins) Begin(now);
        if (_stage is Stage.Open or Stage.Failed || _wire is not { } wire) return;
        if (_stage == Stage.Gathers)
        {
            if (wire.Ended is { } ended) Fail(now, MeetWhy.NoWay, ended);
            else if ((wire.Says ?? (now - _since > Meeting.Gathers ? wire.SaysNow : null)) is { } offer)
            {
                (_outside, _posted, _stage, _offer) = (Meeting.Outside(offer), now, Stage.Joins, offer);
                Say($"offer made try={_try} bytes={offer.Length} after={now - _since:F2} addresses={Meeting.Kinds(offer)} whole={(wire.Says != null ? "yes" : "no")}");
                _joins = Meeting.Off(() => signal.Join(code, net, offer));
            }
            else if (now - _since > 2 * Meeting.Gathers) Fail(now, MeetWhy.Stun, "no offer");
        }
        else if (_stage == Stage.Joins)
        {
            if (_joins == null)
            {
                if (now < _again) return;
                string offer = _offer;
                (_posted, _joins) = (now, Meeting.Off(() => signal.Join(code, net, offer)));
            }
            if (!Meeting.Done(ref _joins, (SignalWhy.Unreachable, ""), out var joined)) return;
            var (why, ticket) = joined;
            if (why == SignalWhy.Full && _full < Meeting.FullTries)
            {
                (_full, _again) = (_full + 1, now + Meeting.FullAgain);
                Say($"join waits try={_try} why=Full again={_full}");
                return;
            }
            if (why != SignalWhy.None) { Fail(now, Meeting.Of(why), "the signaling said so"); return; }
            (_ticket, _stage, _asked, _unheard) = (ticket, Stage.Waits, now, false);
            Say($"offer given try={_try} after={now - _since:F2}");
        }
        else if (_stage == Stage.Waits)
        {
            if (Meeting.Done(ref _waits, (SignalWhy.Unreachable, null), out var waited))
            {
                var (why, answer) = waited;
                if (why == SignalWhy.None && answer != null)
                {
                    Say($"answer heard try={_try} bytes={answer.Length} after={now - _since:F2} addresses={Meeting.Kinds(answer)}");
                    wire.Hears(answer);
                    _stage = Stage.Connects;
                    return;
                }
                if (why is not (SignalWhy.None or SignalWhy.Unreachable)) { Fail(now, Meeting.Of(why == SignalWhy.NoGame ? SignalWhy.Silent : why), "the signaling said so"); return; }
                if (why == SignalWhy.Unreachable && !_unheard) Say($"answer not asked try={_try} why={why}");
                _unheard = why == SignalWhy.Unreachable;
            }
            if (now - _posted > Meeting.Gives) Fail(now, _unheard ? MeetWhy.Unreachable : MeetWhy.Silent, $"no answer for {Meeting.Gives:0} s");
            else if (_waits == null && now - _asked >= Signal.JoinEvery && _ticket is var ticket)
            {
                _asked = now;
                _waits = Meeting.Off(() => signal.Wait(code, ticket));
            }
        }
        else if (wire.Open)
        {
            _stage = Stage.Open;
            Say($"channel open try={_try} after={now - _since:F2} pair={wire.Pair ?? "unknown"}");
        }
        else if (wire.Ended is { } ended) Fail(now, _outside ? MeetWhy.NoWay : MeetWhy.Stun, ended);
        else if (now - _posted > Meeting.Gives) Fail(now, _outside ? MeetWhy.NoWay : MeetWhy.Stun, $"no channel for {Meeting.Gives:0} s");
    }

    void Begin(double now)
    {
        (_try, _since, _stage) = (_try + 1, now, Stage.Gathers);
        string server = Meeting.Server(_servers, _try - 1);
        Say($"join begins try={_try} stun={Meeting.Name(server)}");
        try { _wire = offers(server); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException)
        {
            Fail(now, MeetWhy.Library, $"{e.GetType().Name}: {e.Message.ReplaceLineEndings(" ")}");
        }
    }

    void Fail(double now, MeetWhy why, string more)
    {
        Say($"try failed try={_try} step={Steps[(int)_stage]} why={why} after={now - _since:F2} more={more.Replace(' ', '_')}");
        FailedAt = Steps[(int)_stage];
        _wire?.Dispose();
        (_wire, _joins, _waits) = (null, null, null);
        if (_try < Meeting.Tries && why is MeetWhy.Unreachable or MeetWhy.Silent or MeetWhy.Stun or MeetWhy.NoWay) Begin(now);
        else (Failed, _stage) = (why, Stage.Failed);
    }

    public void Dispose()
    {
        _wire?.Dispose();
        _wire = null;
        if (_stage < Stage.Open) _stage = Stage.Failed;
        (signal as IDisposable)?.Dispose();
    }
}
