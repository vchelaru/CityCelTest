using Online;
using Rtc;

namespace CityCelTest;

/// <summary>
/// Playing through WebRTC channels (Rtc/RtcWire.cs) with the offer and the answer carried by hand, until a server does that: --rtc FOLDER, at the host and at whoever joins.
/// Who joins writes offer-NAME.txt there, the host answers with answer-NAME.txt, and then the game goes through the channel as it goes through UDP. The host still takes guests by UDP too.
/// Tests/together.py and Tests/dropout.py have a switch for it.
/// </summary>
public sealed partial class CityGame
{
    const double RtcLooks = .2, RtcGives = 30, RtcOld = 60;              // s between two looks into the folder, until who joins gives up, and after which an offer is nobody's any more

    /// <summary>Where the offers and the answers lie. Null: no channels.</summary>
    internal string? RtcFolder { get; set; } = Environment.GetCommandLineArgs() is var args && Array.IndexOf(args, "--rtc") is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;

    Wires? _wires;                                                       // of the host
    int _channels, _offered;
    readonly HashSet<string> _offersRead = [];                                // offers that the host has read
    readonly List<(string Name, RtcWire Wire)> _answers = [];            // that the library hasn't written yet
    double _rtcLooked;
    (RtcWire Wire, string Name, string Code, double Since, int Step)? _offers;           // who joins, until the channel is open. Step: 0 no offer yet, 1 no answer yet, 2 no channel yet
    static readonly string[] RtcSteps = ["no offer", "no answer", "no channel"];

    /// <summary>The host's wire with room for channels, when there is a folder for offers.</summary>
    IWire WithChannels(IWire wire)
    {
        if (RtcFolder == null && SignalAt == null) return wire;
        if (RtcFolder != null) Directory.CreateDirectory(RtcFolder);
        (_channels, _rtcLooked) = (0, 0);
        _offersRead.Clear();
        _answers.Clear();
        var log = Session;
        return _wires = new(wire) { Log = t => log?.Note("rtc " + t) };
    }

    void JoinRtc(string code)
    {
        ((ITogether)this).Forget();
        _asks = (Wires.Address(0), "rtc", code != "");
        _offers?.Wire.Dispose();
        _offers = (new(Wires.Address(0)), $"{Joining.This:x16}-{++_offered}", code, _partyTime, 0);
        Session?.Note($"rtc join begins name={_offers.Value.Name}");
    }

    static void WriteWhole(string file, string text)
    {
        File.WriteAllText(file + ".tmp", text);
        File.Move(file + ".tmp", file, true);                            // so that nobody reads half of it
    }

    void StepRtc()
    {
        if (_offers is var (wire, name, code, since, step))
        {
            string? why = wire.Ended;
            if (step == 0 && wire.Says is { } offer)
            {
                WriteWhole(Path.Combine(RtcFolder!, $"offer-{name}.txt"), offer);
                Session?.Note($"rtc offer written bytes={offer.Length} after={_partyTime - since:F2}");
                _offers = (wire, name, code, since, step = 1);
            }
            if (step == 1 && _partyTime >= _rtcLooked + RtcLooks && Path.Combine(RtcFolder!, $"answer-{name}.txt") is var file)
            {
                _rtcLooked = _partyTime;
                if (File.Exists(file))
                {
                    string answer = File.ReadAllText(file);
                    wire.Hears(answer);
                    Session?.Note($"rtc answer read bytes={answer.Length} after={_partyTime - since:F2}");
                    _offers = (wire, name, code, since, step = 2);
                }
            }
            if (why == null && wire.Open)
            {
                Session?.Note($"rtc channel open after={_partyTime - since:F2}");
                _offers = null;
                Begin(new Joining(wire, Wires.Address(0), code, Made(), Typed(PauseMenu.Name), Joining.This, Built.Here));
                _channel = wire;
            }
            else if ((why ??= wire.Ended ?? (_partyTime - since > RtcGives ? $"{RtcSteps[step]} after {RtcGives:0} s" : null)) != null)
            {
                Session?.Note($"join failed by=rtc step={RtcSteps[step].Replace(' ', '_')} why={why}");
                Over("No way to the host was found.");
            }
        }
        if (_wires == null || _party is not Host || _partyTime < _rtcLooked + RtcLooks) return;
        _rtcLooked = _partyTime;
        foreach (string file in Directory.EnumerateFiles(RtcFolder!, "offer-*.txt"))
        {
            string offered = Path.GetFileNameWithoutExtension(file)["offer-".Length..];
            if (!_offersRead.Add(offered) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalSeconds > RtcOld) continue;
            var at = Wires.Address(++_channels);
            string text = File.ReadAllText(file);
            var to = new RtcWire(at, text);
            Session?.Note($"rtc offer read name={offered} bytes={text.Length} at={Home.Text(at)}");
            _wires.Add(at, to);
            _answers.Add((offered, to));
        }
        for (int k = _answers.Count - 1; k >= 0; k--)
        {
            var (offered, to) = _answers[k];
            if (to.Says is not { } answer && to.Ended == null) continue;
            _answers.RemoveAt(k);
            if (to.Says == null) continue;                               // the wires say why it ended
            WriteWhole(Path.Combine(RtcFolder!, $"answer-{offered}.txt"), to.Says);
            Session?.Note($"rtc answer written name={offered} bytes={to.Says.Length}");
        }
    }
}
