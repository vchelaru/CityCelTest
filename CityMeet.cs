using Online;
using Rtc;

namespace CityCelTest;

/// <summary>The internet as a page of a browser gives it, see CityWeb/PageNet.cs.</summary>
/// <param name="Offers">A channel that offers, with the STUN server to ask. It throws an InvalidOperationException when the browser has none.</param>
/// <param name="Signal">What asks the signaling file at this address.</param>
/// <param name="Step">In every frame: hands on what has come.</param>
public sealed record ByPage(Func<string, IMeets> Offers, Func<string, ISignal> Signal, Action Step);

/// <summary>
/// Playing over the internet with nothing but the host's code: both ends meet through the signaling file (Online/Signal.cs, Online/Meeting.cs) and then play through a WebRTC channel (Rtc/RtcWire.cs) as they would through UDP.
/// Whoever hosts is there for it all the time. Whoever types a code is first taken to a game with that code at home, over UDP, and only then over the internet.
/// --signal URL names another signaling file than Signal.Url, as Tests/together.py --signal does with Tests/signaling.py.
/// </summary>
public sealed partial class CityGame
{
    /// <summary>The signaling file that --signal names, or that a test gives. Null: Signal.Url, but none at all for a game that only plays on this computer or by itself.</summary>
    internal string? SignalUrl { get; set; } = Environment.GetCommandLineArgs() is var args && Array.IndexOf(args, "--signal") is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
    string? SignalAt => SignalUrl ?? (Local || _robot != null || _taken ? null : Online.Signal.Url);

    /// <summary>Nobody outside is met through a signaling on this computer, so no test asks a server in the internet for this one's address.</summary>
    static string[]? StunFor(string url) => Uri.TryCreate(url, UriKind.Absolute, out var at) && at.IsLoopback ? [] : null;
    static string[] Asks(string stun) => stun == "" ? [] : [stun];

    /// <summary>What a browser has in place of sockets and threads: it joins by a code and hosts nothing. Null on a desktop.</summary>
    internal ByPage? Page { get; set; }
    bool ITogether.OnlyByCode => Page != null;
    /// <summary>For the checks of the page: what is marked in the window of Esc, whenever that is something else.</summary>
    internal Action<string>? RowMarked { get; set; }
    string _rowMarked = "";
    void TellRow()
    {
        if (RowMarked != null && _pause.Seen is var seen && seen != _rowMarked) RowMarked(_rowMarked = seen);
    }

    /// <summary>For the recording. A browser has none, and says it in the console of the page, where a player can copy it.</summary>
    void Tell(string text) => Told()(text);
    Action<string> Told() => Session is { } log ? log.Note : Web ? t => Console.WriteLine("online: " + t) : _ => { };

    HostMeeting? _hostMeets;
    JoinMeeting? _meets;                                                 // who joins, until the channel is open
    string _meetsCode = "";
    /// <summary>Looking for the game of a code at home. Left: the games there that were not asked yet. Null: the search hasn't said yet what is there.</summary>
    (string Code, Queue<System.Net.SocketAddress>? Left, bool Searches)? _finds;

    /// <summary>What the host reads under its code.</summary>
    internal IReadOnlyList<string> InternetLines()
    {
        string other = $"Friends at home can still join. Others need UDP port {HostPort} passed on.";
        if (_hostMeets is not { } meets) return Local ? [] : SignalAt == null ? [other["Friends at home can still join. ".Length..]] : [MeetWhy.Library.Text(), other];
        if (!meets.Tried) return ["Opening the game for friends over the internet..."];
        if (meets.Reached) return ["Friends anywhere join with this code: Esc, Join a game, Join with a code."];
        return [meets.Why.Text(), other];
    }

    /// <summary>After the host's wire is made: opens the room at the signaling, when there is one and channels can be made here.</summary>
    void MeetAsHost(Host host)
    {
        if (_wires == null || SignalAt is not { } url) return;
        if (!RtcWire.Works) { Session?.Note("signal no room why=Library"); return; }
        var log = Session;
        _hostMeets = new(new HttpSignal(url), host.Code, Online.Signal.Net, _wires, (at, offer, stun) => new RtcWire(at, offer, Asks(stun)), t => log?.Note(t), stun: StunFor(url));
    }

    void ITogether.Find() => Find(Typed(PauseMenu.Code), Page == null);

    /// <summary>Joins the game that has this code. home: first one at home.</summary>
    void Find(string code, bool home)
    {
        ((ITogether)this).Forget();
        _asks = null;
        Tell($"find begins home={(home ? "yes" : "no")} signaling={(SignalAt != null ? "yes" : "no")}");
        if (!home) { Meet(code); return; }
        bool searches = _search == null;
        if (searches) ((ITogether)this).Search(true);
        _finds = (code, null, searches);
    }

    void Meet(string code)
    {
        if (_finds is { Searches: true }) ((ITogether)this).Search(false);
        _finds = null;
        _asks = (Wires.Address(0), "signal", true);
        if (SignalAt is not { } url)
        {
            Tell("join failed by=signal step=begins why=no signaling");
            Over("No game at home has that code.");
            return;
        }
        _meetsCode = code;
        _meets = new(Page?.Signal(url) ?? new HttpSignal(url), code, Online.Signal.Net, Page?.Offers ?? (stun => new RtcWire(Wires.Address(0), null, Asks(stun))), Told(), StunFor(url));
    }

    /// <summary>The next game at home that wasn't asked yet, and after the last one the internet.</summary>
    void FindOn()
    {
        if (_finds is not var (code, left, _) || _party != null) return;
        if (left == null)
        {
            if (_search is not { Looking: false } search) return;
            left = new(search.Games.Where(g => g.Not == Why.None).Select(g => g.At));
            _finds = _finds.Value with { Left = left };
            Tell($"find at home games={left.Count}");
        }
        if (left.Count > 0) Ask(left.Dequeue(), "home", code, true);
        else Meet(code);
    }

    void StepMeeting()
    {
        Page?.Step();
        if (_party is Host) _hostMeets?.Step(_partyTime);
        FindOn();
        if (_meets is not { } meets) return;
        meets.Step(_partyTime);
        if (meets.Open)
        {
            _meets = null;
            var wire = meets.Take();
            meets.Dispose();
            Begin(new Joining(wire, Wires.Address(0), _meetsCode, Made(), Typed(PauseMenu.Name), Joining.This, Built.Here));
            _channel = wire;
        }
        else if (meets.Failed != MeetWhy.None)
        {
            Tell($"join failed by=signal step={meets.FailedAt} why={meets.Failed}");
            Over(meets.Failed.Text());
        }
    }
}
