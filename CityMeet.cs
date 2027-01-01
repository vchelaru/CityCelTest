using Online;
using Rtc;

namespace CityCelTest;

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

    HostMeeting? _hostMeets;
    JoinMeeting? _meets;                                                 // who joins, until the channel is open
    string _meetsCode = "";
    /// <summary>Looking for the game of a code at home. Left: the games there that were not asked yet. Null: the search hasn't said yet what is there.</summary>
    (string Code, Queue<System.Net.SocketAddress>? Left, bool Searches)? _finds;

    /// <summary>What the host reads under its code.</summary>
    internal IReadOnlyList<string> InternetLines(Host host)
    {
        string code = $"Code: {host.Code}";
        string other = $"Friends at home can still join. Others type this home's internet address, if your router passes on UDP port {HostPort}.";
        if (_hostMeets is not { } meets) return Local ? [] : SignalAt == null ? [code, other["Friends at home can still join. ".Length..]] : [code, MeetWhy.Library.Text(), other];
        if (!meets.Tried) return [code, "Opening the game for friends over the internet..."];
        if (meets.Reached) return [code, "Friends anywhere join with this code: Esc, Join a game, Join with a code."];
        return [code, meets.Why.Text(), other];
    }

    /// <summary>After the host's wire is made: opens the room at the signaling, when there is one and channels can be made here.</summary>
    void MeetAsHost(Host host)
    {
        if (_wires == null || SignalAt is not { } url) return;
        if (!RtcWire.Works) { Session?.Note("signal no room why=Library"); return; }
        var log = Session;
        _hostMeets = new(new HttpSignal(url), host.Code, Same.Version, _wires, (at, offer, stun) => new RtcWire(at, offer, Asks(stun)), t => log?.Note(t), stun: StunFor(url));
    }

    void ITogether.Find() => Find(Typed(PauseMenu.Code), true);

    /// <summary>Joins the game that has this code. home: first one at home.</summary>
    void Find(string code, bool home)
    {
        ((ITogether)this).Forget();
        _asks = null;
        Session?.Note($"find begins home={(home ? "yes" : "no")} signaling={(SignalAt != null ? "yes" : "no")}");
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
            Session?.Note("join failed by=signal step=begins why=no signaling");
            Over("No game at home has that code.");
            return;
        }
        var log = Session;
        _meetsCode = code;
        _meets = new(new HttpSignal(url), code, Same.Version, stun => new RtcWire(Wires.Address(0), null, Asks(stun)), t => log?.Note(t), StunFor(url));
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
            Session?.Note($"find at home games={left.Count}");
        }
        if (left.Count > 0) Ask(left.Dequeue(), "home", code, true);
        else Meet(code);
    }

    void StepMeeting()
    {
        if (_party is Host) _hostMeets?.Step(_partyTime);
        FindOn();
        if (_meets is not { } meets) return;
        meets.Step(_partyTime);
        if (meets.Open)
        {
            _meets = null;
            var wire = meets.Take();
            meets.Dispose();
            Begin(new Joining(wire, Wires.Address(0), _meetsCode, Made(), Typed(PauseMenu.Name), Joining.This));
        }
        else if (meets.Failed != MeetWhy.None)
        {
            Session?.Note($"join failed by=signal step={meets.FailedAt} why={meets.Failed}");
            Over(meets.Failed.Text());
        }
    }
}
