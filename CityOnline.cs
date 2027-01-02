using System.Net;
using System.Net.Sockets;
using System.Text;
using CarPhysics;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Online;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Playing with others: the city belongs to whoever hosts, and up to five more join from the list of the games at home, or with that computer's address and, from outside, the code it shows. No socket is there before somebody chooses Host or Join.</summary>
public sealed partial class CityGame
{
    const string Basic = "cars/kei.txt";                                 // what somebody drives who joins
    static string[] Paints => PlayerPaints.All;                          // of that car, for each player

    Party? _party;
    OtherCars? _otherCars;
    SharedTraffic? _shared;                                              // null until it has joined
    TimeSpan _sleeps;                                                    // of a window without focus, while nobody else is there
    /// <summary>Only for this computer, as when two games on it play together: Windows doesn't ask about its firewall then.</summary>
    internal bool Local { get; set; } = Environment.GetCommandLineArgs().Contains("--local");
    double _partyTime;                                                   // that the cars go by: the real one, because MonoGame's gives a frame half a second at most, and the others would see this car elsewhere after a longer one
    static readonly long Began = System.Diagnostics.Stopwatch.GetTimestamp();
    Same? _hostHas;                                                      // by its last word. Null: not in a game of somebody else
    (string Name, string Text)[] _cityTexts = [];                        // the files that the world which is there was made from, and a hash of its land
    byte[] _landUsed = [];
    byte _put;                                                           // how often the car was put somewhere
    bool _arrives;                                                       // it has joined, and is not beside the host yet
    Task<IPAddress[]>? _looksUp;
    int _portTo;
    Search? _search;                                                     // while the list of games is open
    Task<Home>? _reads;                                                  // the networks, at the host
    double _readsAt;
    string _networks = "";                                               // as they were recorded last
    (SocketAddress To, string By, bool Code)? _asks;                     // the last try to join: where, how it was chosen, and whether it sent a code
    bool _wantsCode;
    readonly List<string> _why = [];                                     // why a game is over or didn't begin
    PortBlocked? _blocked;                                               // the last try to host
    (string Text, double Until)? _notice;
    double _drawnFor;

    internal Party? Party => _party;
    /// <summary>Where this game hosts, and joins when the address names no port. Games that play by themselves have another one, so that they are never in the way of somebody who plays.</summary>
    internal int HostPort { get; set; } = Party.Port;
    /// <summary>The number of the player at this computer. 0 when nobody else is there.</summary>
    int Me => _party is Joining { Joined: false } ? 0 : _party?.Number ?? 0;

    // ------------------------------------------------------------ what the window of Esc does
    /// <summary>Others play here too, or will soon: nothing stands still for a window.</summary>
    bool Together => _party != null || _looksUp != null || _offers != null || _meets != null || _finds != null;
    bool ITogether.On => Together;
    string[] ITogether.Typed { get; } = ["", "", "", ""];
    string Typed(int what) => ((ITogether)this).Typed[what];

    IReadOnlyList<string> ITogether.Lines
    {
        get
        {
            if (_meets is { } meets) return [meets.Doing];
            if (_finds != null) return ["Looking for a game with that code on your home network..."];
            if (_party is not { } party) return _looksUp != null || _offers != null ? ["Looking for the host..."] : _blocked != null ? [_blocked.Says] : _why;
            if (party is Joining { Joined: false }) return ["Asking the host..."];
            List<string> lines = [$"Players: {string.Join(", ", party.There.Select(p => p.Number == Me ? $"{p.Name} (you)" : p.Name))}"];
            if (party is Host host) lines.Add($"Address at home: {(Local ? "127.0.0.1" : AddressIn(host.Home))}");
            return lines;
        }
    }

    IReadOnlyList<string> ITogether.Internet => _party is Host ? InternetLines() : [];
    string? ITogether.Code => _party is Host host && (!Local || _hostMeets != null) ? host.Code : null;
    IEnumerable<FoundGame> ITogether.Games => _search?.Games ?? [];
    bool ITogether.Looking => _search?.Looking == true;
    bool ITogether.WantsCode => _wantsCode;

    void ITogether.Search(bool on)
    {
        if (Page != null || on == (_search != null)) return;
        _search?.Dispose();
        var log = Session;
        _search = on ? new(Online.Search.Open(HostPort, Local, t => log?.Note(t), _asks?.To), Made(), t => log?.Note(t)) : null;
    }

    void ITogether.Forget()
    {
        _why.Clear();
        (_blocked, _wantsCode) = (null, false);
    }

    bool ITogether.CanHost()
    {
        using var wire = Opens("chosen");
        return wire != null;
    }

    void ITogether.Host()
    {
        if (Opens("start") is not { } wire) return;
        var host = new Host(WithChannels(_robot != null ? new HomeWire(wire, () => (_party as Host)?.Home ?? Home.Nobody) : wire), Made(), Typed(PauseMenu.Name), _robot?.Code) { Built = Built.Here, Log = t => Session?.Note(t) };
        Begin(host);
        MeetAsHost(host);
        (_reads, _readsAt, _networks) = (null, 0, "");
    }

    /// <summary>The port for others to join at. Null when it doesn't open, and then the window of Esc and the recording say why.</summary>
    UdpWire? Opens(string when)
    {
        var at = new IPEndPoint(Local ? IPAddress.Loopback : IPAddress.Any, HostPort);
        (_blocked, UdpWire? wire) = (null, null);
        _why.Clear();
        try { wire = new(at); }
        catch (SocketException e)
        {
            Over();
            _blocked = new(at, e, when, Session);
        }
        return wire;
    }

    void ITogether.Join()
    {
        if (RtcFolder != null) { JoinRtc(Typed(PauseMenu.Code)); return; }
        if (_robot != null && SignalUrl != null) { Find(Typed(PauseMenu.Code), false); return; }
        ((ITogether)this).Forget();
        if (HostAddress.Read(Typed(PauseMenu.Address), HostPort) is not var (name, at, port))
        {
            _why.Add($"That is no address. It looks like 192.168.1.20 or 192.168.1.20:{Party.Port}.");
            Session?.Note("join not tried why=no address");
            return;
        }
        _portTo = port;
        _looksUp = at != null ? Task.FromResult(new[] { at }) : Dns.GetHostAddressesAsync(name, AddressFamily.InterNetwork);
    }

    void ITogether.Join(FoundGame game)
    {
        ((ITogether)this).Forget();
        if (game.Not == Why.None) Ask(game.At, "list");
        else _why.AddRange(Says(game.Not, game.Built, game.Version));
    }

    void ITogether.JoinWithCode()
    {
        if (_asks is var (to, _, _)) Ask(to, "code", Typed(PauseMenu.Code));
    }

    /// <summary>The first time without a code, because only the host knows whether it wants one.</summary>
    void Ask(SocketAddress to, string by, string code = "", bool finds = false)
    {
        if (!finds) _finds = null;
        ((ITogether)this).Forget();
        _asks = (to, by, code != "");
        Tell($"join asks at={Home.Text(to)} by={by} code={(code != "" ? "yes" : "no")}");
        // from 127.0.0.1 to 127.0.0.1, so that no firewall has to be asked
        Begin(new Joining(new UdpWire(new(to.Buffer.Span[4] == 127 ? IPAddress.Loopback : IPAddress.Any, 0)), to, code, Made(), Typed(PauseMenu.Name), Joining.This, Built.Here));
    }

    void ITogether.Leave()
    {
        // by the player's own choice, which no party says: the recording would show a game that is gone for no reason
        if (_party is Host host) Tell($"online over why=left as=host players={host.There.Count()}");
        else if (_party is Joining { Joined: true }) Ended("left");
        Over();
    }

    /// <summary>For the recording: a game that this computer had joined is over. And what the wire said, so that a channel that ended by itself can be told from a host that is silent.</summary>
    void Ended(string why)
    {
        string wire = _channel == null ? "" : $" channel={(_channel.Ended is { } ended ? ended.Replace(' ', '_') : _channel.Open ? "open" : "not_open")}";
        Tell(FormattableString.Invariant($"online over why={why}{wire} heard={(_party as Joining)?.Quiet ?? 0:F1}"));
        (_wasOver, _wasWhy) = (_partyTime, why);
    }
    IChannel? _channel;                                                  // of a game that was joined through one, to ask it how it is
    bool _channelEnded;
    double _wasOver = double.NaN;                                        // when the last game that was joined ended, and why
    string _wasWhy = "";

    internal void Begin(Party party)
    {
        _story.Leave();
        _party?.Dispose();
        _party = party;
        party.KeepAlive();
        _otherCars = new(party, _car) { Pushes = (player, thing) => Session?.Note(SessionLog.PushesText(player, _car.Things!, thing)) };
        LandOf(party);
        _hostHas = null;
        InactiveSleepTime = TimeSpan.Zero;                               // MonoGame lets a window without focus wait in every frame, and the others would see that
        _why.Clear();
        MakeOthers();
        if (party is not Host) return;
        ShareTraffic();
        TellCar();
    }

    void Over(params string[] why)
    {
        bool painted = Me > 0;
        InactiveSleepTime = _sleeps;
        _lightning.Told = false;
        _party?.Dispose();
        _offers?.Wire.Dispose();
        _hostMeets?.Dispose();
        _meets?.Dispose();
        if (_finds is { Searches: true }) ((ITogether)this).Search(false);
        (_offers, _wires, _hostMeets, _meets, _finds) = (null, null, null, null, null);
        if (_party is Joining && _shared != null) WholeAgain();
        _shared?.End();
        (_shared, _party, _otherCars, _looksUp, _arrives) = (null, null, null, null, false);
        (_channel, _channelEnded) = (null, false);
        _car.Things?.SetGuests();
        _why.Clear();
        _why.AddRange(why);
        ForgetOthers();
        if (painted) Repaint(_scene.Palette);
    }

    /// <summary>host, net: the build and the network version of the host, for a game of another version or another world. See NearbyGames.Differ.</summary>
    static string[] Says(Why why, Build? host, int net) => why is Why.Version or Why.Files ? NearbyGames.Differ(Built.Here, Same.Version, host, net, why == Why.Files) : [Say(why)];

    static string Say(Why why) => why switch
    {
        Why.Code => "The code is wrong. The host sees it in the window of Esc.",
        Why.Full => $"{Party.Players} play there already.",
        Why.NoAnswer => "Nobody answers there. Is the address right, does somebody host, and does that computer's firewall let the game through?",
        Why.Closed => "The host has ended the game.",
        _ => "The connection to the host is lost.",
    };

    /// <summary>The world that is there now is made from these. Files that change on disk count only when H has read them.</summary>
    void MadeFrom((string Name, string Text)[] texts, CityGen.Region region)
    {
        (_cityTexts, _landUsed) = (texts, SameWorld.Land(region));
        Session?.Uses("city", texts);
    }

    /// <summary>What the city, the cars and the weather are made of, as this game uses it.</summary>
    internal Same Made() => Same.Of(SameWorld.Text(_texts.Select(t => (t.Key, t.Value)).Concat(_cityTexts)), _landUsed, SameWorld.Code.Value);

    /// <summary>What H loaded may be another city than that of the others.</summary>
    void TellFiles()
    {
        Session?.Note($"world {Made()}");
        if (_party == null) return;
        LandOf(_party);
        if (_party is Host host) host.Same = Made(); else CompareFiles();
    }

    void CompareFiles()
    {
        if (_hostHas is not { } host || Made() is var here && host == here) return;
        Tell($"online other world differs={here.Differs(host)} here={here} there={host}");
        Notify("The host's city has changed. Some things may look different");
    }

    /// <summary>Whoever is said to be farther away than this isn't there.</summary>
    void LandOf(Party party)
    {
        const double around = 2000;                                      // m
        var all = _source.Regions.Select(r => r.Land).ToArray();
        party.Land = (all.Min(l => l.X0) - around, all.Min(l => l.Y0) - around, all.Max(l => l.X1) + around, all.Max(l => l.Y1) + around);
    }

    /// <summary>Of this computer in its networks.</summary>
    static string AddressIn(Home home)
    {
        var all = home.Nets.Where(n => n.Routed).Select(n => n.Own).ToArray();
        return home == Home.Nobody ? "..." : all.Length > 0 ? string.Join(" or ", all.Take(3)) : "no network";
    }

    /// <summary>Reads the networks of this computer again now and then, because it may come into another Wi-Fi.</summary>
    void StepHome(Host host)
    {
        const double each = 10;                                          // s
        if (_reads is { IsCompleted: true } read)
        {
            _reads = null;
            if (read.IsCompletedSuccessfully) host.Home = read.Result;
            var now = read.IsCompletedSuccessfully ? $"host {read.Result}" : $"host networks=unknown error={read.Exception?.InnerException?.Message}";
            if (now != _networks) Session?.Note(_networks = now);
        }
        if (_reads != null || _partyTime < _readsAt) return;
        _readsAt = _partyTime + each;
        _reads = Task.Run(Home.Read);
    }

    // ------------------------------------------------------------ in every frame
    void StepParty()
    {
        if (_late.Count > 0) DropLate();
        _otherCars?.Begin(_partyTime);
        _shared?.Begin(_partyTime);
        _partyTime = System.Diagnostics.Stopwatch.GetElapsedTime(Began).TotalSeconds;
        if (_looksUp is { IsCompleted: true } found)
        {
            _looksUp = null;
            if (!found.IsCompletedSuccessfully || found.Result.Length == 0)
            {
                Tell($"join failed by=address why=no computer with that name error={found.Exception?.InnerException?.Message.ReplaceLineEndings(" ")}");
                Over("There is no computer with that name.");
                return;
            }
            var to = found.Result[0];
            if (Local && !IPAddress.IsLoopback(to)) { Over("This game was started with --local, so it only joins 127.0.0.1."); return; }
            Ask(new IPEndPoint(to, _portTo).Serialize(), "address");
        }
        if (RtcFolder != null) StepRtc();
        StepMeeting();
        if (_party is not { } party) return;
        if (party is Host hosts) StepHome(hosts);
        bool joined = party is Joining { Joined: true };
        if (joined && _channel is { Ended: { } gone } && !_channelEnded)
        {
            _channelEnded = true;                                        // the party only notices after Party.Silence
            Tell(FormattableString.Invariant($"rtc channel ended why={gone.Replace(' ', '_')} heard={((Joining)party).Quiet:F1}"));
        }
        party.Step(_partyTime);
        if (party.Over is Why.Code or Why.NoAnswer && !joined && _finds != null)                 // that game at home is another one: on to the next
        {
            Session?.Note($"find at home not this one why={party.Over}");
            var finds = _finds;
            _finds = null;                                               // or the search would end with it
            Over();
            _finds = finds;
            return;
        }
        if (party.Over != Why.None)
        {
            _finds = null;
            bool wants = party.Over == Why.Code && _asks is { Code: false };
            if (joined && party is Joining) Ended(party.Over.ToString());
            else Tell($"{(joined ? "online over" : "join failed")} why={(wants ? "wants a code" : party.Over)}{(party is Joining { HostHas: { } has } && Made() is var here ? $" differs={here.Differs(has)} here={here} there={has}" : "")}{(party is Joining { HostRuns: not null } asked ? " " + HostSays(asked) : "")}");
            var says = Says(party.Over, (party as Joining)?.HostRuns?.Built, (party as Joining)?.HostRuns?.Version ?? 0);
            if (!_pause.Open) Notify(says[^1]);                          // that window says it too
            Over(wants ? [] : !joined && party.Over == Why.NoAnswer && _asks is { By: "list" } ? ["That game doesn't answer any more."] : says);
            _wantsCode = wants;
            return;
        }
        if (!joined && party is Joining { Joined: true })
        {
            LeavePlane();
            _arrives = _lightning.Told = _skyIsNew = true;
            _hostHas = ((Joining)party).HostHas ?? Made();
            _toldOther = false;
            _hazePanel.Open = _cloudPanel.Open = false;
            ShareTraffic();
            AllWhole();
            _pause.Show(false);
            Tell(FormattableString.Invariant($"joined wire={(_asks is { By: "rtc" or "signal" } ? "rtc" : "udp")} by={_asks?.By}{(double.IsNaN(_wasOver) ? "" : $" follows={_wasWhy} before={_partyTime - _wasOver:F1}")} version={Same.Version} {HostSays((Joining)party)}"));
            if (_finds is { Searches: true }) ((ITogether)this).Search(false);
            _finds = null;
            int basic = _cars.FindIndex(c => c.File == Basic);
            if (basic >= 0 && basic != _driven) Take(basic); else TellCar();
            Repair();
            Repaint(_scene.Palette);                                     // the car has another color here
        }
        while (party.Next(out var h)) Happens(h);
        if (!_toldOther && party is Joining { Joined: true } && party[0] is { } hosting)
        {
            _toldOther = true;
            if (Differs(hosting, _hostHas)) Notify($"{hosting.Name} has another version of the game. Some things may look different", $"the host has another version differs={Made().Differs(_hostHas!.Value)}", LongNote);
        }
        if (party is Host && _partyTime >= _skyAt)
        {
            _skyAt = _partyTime + SkyEach;
            party.Say(Kind.Sky, TheWeather().Bytes());
        }
        if (_arrives && _jump == null && party[0]?.Car is { Any: true } host)
        {
            _arrives = false;
            BeginJump(ToHost(host.Newest));
        }
    }

    /// <summary>For the recording: which game the host has.</summary>
    static string HostSays(Joining to) => to.HostRuns is var (build, net) ? $"hostbuild={build.Commit:x8}@{build.Time} hostversion={net}" : "hostbuild=none";

    const float LongNote = 9;                                            // s
    bool _toldOther;                                                     // whether the host has another version: once in each game

    /// <summary>That player's game speaks another network version, or its world is made of something else.</summary>
    bool Differs(Online.Player player, Same? has) => player.Version != Same.Version || has is { } world && world != Made();

    const float CarApart = 7;                                            // m from the middle of one car to the next

    /// <summary>To where the car can stand near the host's, each player farther away than the one before, or else on the closest road.</summary>
    IEnumerable<(Flat Position, float Heading, float? Height)?> ToHost(Pose host)
    {
        var at = new Flat((float)host.X, (float)host.Y);
        while (!Comes(at)) yield return null;
        var there = new Car(_car.Values, _world, _car.Handling) { Things = _car.Things };
        there.Place(at, host.Heading, host.Height);
        // under a plane in the air there may be anything: to the closest road
        if (!host.Flies && CarSwap.Spot(there, _car.Values, Me * CarApart) is { } spot) { yield return spot; yield break; }
        foreach (var place in Jump(at)) yield return place;
    }

    void Happens(in Happening h)
    {
        string name = _party![h.From]?.Name ?? "";
        switch (h.Kind)
        {
            case Kind.Comes:
                if (h.From != Me && _party[h.From]?.Version is { } version && version != Same.Version) Tell($"online player={h.From} version={version} here={Same.Version}");
                if (h.Old || h.From == Me) break;
                if (_party is Host && _party[h.From] is { } guest && Differs(guest, guest.Has))
                    Notify($"{name} is here, with another version of the game. Some things may look different", $"player {h.From + 1} is here with another version", LongNote);
                else Notify($"{name} is here", $"player {h.From + 1} is here");
                _shared?.Tell(h.From);
                TellFires(h.From);
                break;
            case Kind.Dent: _shared?.Take(h); break;
            case Kind.Mends: _shared?.Mend(h); break;
            case Kind.Goes: Notify($"{Encoding.UTF8.GetString(h.Data.AsSpan(1))} has left", $"player {h.Data[0] + 1} has left"); break;
            case Kind.Shove: _otherCars!.Take(h.From, h.Data); break;
            case Kind.Sky: if (Online.Weather.Read(h.Data) is { } weather) Follow(weather); break;
            case Kind.Strike: if (Bolt.Read(h.Data) is { } bolt) Strikes(bolt); break;
            case Kind.Blaze: Burns(h); break;
            case Kind.Event or Kind.Knock: EventSaid(h); break;
            case Kind.Files: if (Same.Read(h.Data) is { } same) { _hostHas = same; CompareFiles(); } break;
            case Kind.Car or Kind.Hit or Kind.Paint or Kind.Load when h.From != Me: OtherDid(h); break;
        }
    }

    /// <summary>Tells the others which car this is, how it is painted, what lies on it, and how it was hit since it was whole.</summary>
    void TellCar()
    {
        if (_party == null) return;
        Finish();                                                        // no other thread bends it now
        string file = _cars[_driven].File;
        _party.Say(Kind.Car, Encoding.UTF8.GetBytes(file));
        TellPaint();
        TellLoad();
        if (_damage.TryGetValue(file, out var car)) foreach (var e in car.Events) if (e.Repair == 0) TellHit(e.Hit);
        foreach (var hit in _hits) TellHit(hit);
    }

    /// <summary>What it is painted in, and not what is only tried in the shop.</summary>
    void TellPaint() => _party?.Say(Kind.Paint, Encoding.UTF8.GetBytes(_paintJobs.On(DrivenFile)?.Name ?? ""));

    /// <summary>What can be seen on it: nothing for what is inside, and of a ram bar only one that is bought. That of an event the others know from the round.</summary>
    void TellLoad() => _party?.Say(Kind.Load, new Extras(Carries(_driven), Barred(_driven)).Bytes());

    void TellHit(in Hit h) => _party?.Say(Kind.Hit, new Bump(h.At, h.Way, h.Speed, h.Wide, h.High, h.Slides).Bytes());

    void TellPose(DriverInput input)
    {
        if (_party == null) return;
        if (Flies) { _party.Drives(PlaneTold()); return; }
        var (s, m) = (_car.State, _car.Motion);
        _party.Drives(new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, m.Rising), m.Turning,
            s.WheelAngle, s.WheelSpin, s.Wheels - new System.Numerics.Vector4(s.Height), s.Held, Braking(input, s.Speed), _put) { Signal = _signal.Side });
    }

    // ------------------------------------------------------------ the time and the weather, which are the host's
    const double SkyEach = .5;                                           // s
    double _skyAt;
    bool _skyIsNew;                                                      // it was another one here so far: no gliding

    /// <summary>The time and the weather are for this computer to change.</summary>
    bool OwnSky => _party is not Joining;

    Online.Weather TheWeather()
    {
        var (sky, haze, air) = (Sky.Now, Haze.Now, Haze.Air);
        return new((float)_day.Hour % 24, sky.Much, sky.Foot, sky.Wind, sky.Rain, sky.Hail, Sky.Drifted, haze.Begins, haze.Deep, haze.Most, air.Damp, air.Washed);
    }

    /// <summary>Everything goes on by itself here too, so there is little to correct, and that is done softly.</summary>
    void Follow(in Online.Weather w)
    {
        const float glides = .6f;                                        // s, longer than from one word of the host to the next
        const double close = .02;                                        // hours
        const float strongest = 105;                                     // m/s at the ground: a little more than the slider goes to
        if (_cloudPlan!.AtGround(w.Wind).Length() > strongest) return;
        var sky = new CloudSky(w.Much, w.Foot, w.Wind, w.Rain, w.Hail);
        var haze = new Haze(w.Begins, w.Deep, w.Most);
        if (_skyIsNew)
        {
            _skyIsNew = false;
            _day.Set(w.Hour);
            Sky.Set(sky);
            Haze.Set(haze);
            Haze.Settle((w.Damp, w.Washed), _cloudPlan.Rain, sky.Hail ? _cloudPlan.Hail.Haze : 1);
        }
        double off = Math.IEEERemainder(w.Hour - _day.Hour, 24);
        if (Math.Abs(off) > close) _day.Toward(w.Hour);
        if (sky != Sky.To) Sky.Glide(sky, glides);
        if (haze != Haze.To) Haze.Glide(haze, glides);
        Sky.Near(w.Drifted);
    }

    void TellStrike(Effects.Strike s)
    {
        if (_party is Host host) host.Say(Kind.Strike, new Bolt(s.Seed, s.Asked, s.Where, s.Heart, s.Ground).Bytes());
    }

    /// <summary>In the same place of the world as at the host.</summary>
    void Strikes(in Bolt b)
    {
        if (_lightning.Tell(b.Of, b.Asked, _rays.Flashed) is not { } strike) return;
        strike.Put(b.Where, b.Heart, b.Ground, Flat.Distance(b.Where, _car.Latest.InWorld), _lightning.Settings.BoltWidth);
        Session?.Note("strike " + MarkWeather.Text(strike));
    }

    // ------------------------------------------------------------ the traffic
    readonly Dents _dents = new();

    void ShareTraffic()
    {
        if (_party is Joining) WholeAgain();
        _shared = new(_party!, _car, _otherCars!, _dents) { Renewed = Whole, Bent = (c, hit) => _hitCars?.Bend(c.Body, hit, true), Log = t => Session?.Note(t) };
    }

    /// <summary>Other cars come in place of those that were here.</summary>
    void WholeAgain()
    {
        _dents.Clear();
        if (_traffic != null) foreach (var c in _traffic.All) _hitCars?.Forget(c.Body);
    }

    /// <summary>But for the hits from before. same: it isn't another car.</summary>
    void Whole(Traffic.TrafficCar c, IReadOnlyList<byte[]> hits, bool same)
    {
        if (!same || hits.Count == 0) _hitCars?.Forget(c.Body); else _hitCars?.Anew(c.Body);
        foreach (var hit in hits) if (Bump.Read(hit) is { } b) _hitCars?.Bend(c.Body, Dents.Blow(b), false);
    }

    /// <summary>A hit here that leaves something. False: this car takes no more.</summary>
    bool KeepDent(int body, Blow b)
    {
        if (_traffic == null || _car.Things is not { } things || body >= things.Count || body - (things.Count - _traffic.All.Count) is not (>= 0 and var number)) return true;
        var (c, hit) = (_traffic.All[number], new Bump(b.At, b.Way, b.Speed, b.Wide, b.High, b.Slides));
        if (_shared != null) return _shared.Hit(c, hit);
        _dents.Keep(number, c.Came, hit.Bytes());                        // somebody may come
        return true;
    }

    // ------------------------------------------------------------ words on the screen
    /// <summary>records: for the recording, which gets no names.</summary>
    internal void Notify(string text, string? records = null, float seconds = Panels.NoticeFor)
    {
        _notice = (text, _drawnFor + seconds);
        Tell($"online: {records ?? text}");
    }

    /// <summary>For tests: the words that are at the top now.</summary>
    internal string? Noticed => _notice is var (text, until) && _drawnFor <= until ? text : null;

    /// <summary>Who came, who left, and why it is over: a plate at the top, for some seconds.</summary>
    void DrawNotice(Point picture)
    {
        _drawnFor = _partyTime;
        bool shows = _notice is var (text, until) && _drawnFor <= until;
        if (_noticePlate is not var (all, lines)) return;
        if (all.Visible != shows) all.Visible = shows;
        if (!shows) return;
        if (lines[0].Text != _notice!.Value.Text) lines[0].Text = _notice.Value.Text;
        if (all.Y != NoticeAt) all.Y = NoticeAt;
        Hud.Draw(NoticeLayer, picture);
    }
    /// <summary>For tests: the plate of the notice as it is drawn, its words, how wide and high it is and how far from the top, in units of the interface.</summary>
    internal string NoticePlate => _noticePlate is var (all, lines) && all.Visible ? FormattableString.Invariant($"{lines[0].Text} | {all.GetAbsoluteWidth():0}x{all.GetAbsoluteHeight():0} at {all.AbsoluteTop:0}") : "none";
    /// <summary>For tests: the same of a round.</summary>
    internal string EventPlate => _eventPlate is var (all, lines) && all.Visible ? FormattableString.Invariant($"{string.Join(" / ", lines.Where(l => l.Visible).Select(l => l.Text))} | {lines[0].FontSize} | {all.GetAbsoluteWidth():0}x{all.GetAbsoluteHeight():0} at {all.AbsoluteTop:0}") : "none";
    static readonly RenderingLibrary.Graphics.Layer NoticeLayer = new();
    (Gum.GueDeriving.ContainerRuntime All, Gum.GueDeriving.TextRuntime[] Lines)? _noticePlate;
    /// <summary>From the top of the screen, and how wide a line of a notice gets before it is broken: between the goal and the clock.</summary>
    const float NoticeTop = 14, NoticeWide = 560;
    /// <summary>Where a notice begins now: under the sign for a turn while that shows.</summary>
    float NoticeAt => Math.Max(NoticeTop, TurnBottom);

    void MakeNotice(Palette palette)
    {
        if (_noticePlate != null) return;
        _noticePlate = Panels.Plate(1, Panels.Size.Line, NoticeTop, palette, NoticeWide);
        Hud.Add(_noticePlate.Value.All, NoticeLayer);
    }

    /// <summary>The name of each player over the car, also through houses, as far away as one can find each other by it.</summary>
    void DrawNames(in Matrix viewProjection, Matrix fromWindow)
    {
        const float close = 40;
        if (_party == null || _others.Count == 0) return;
        _sprites.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: fromWindow);
        foreach (var (number, o) in _others)
        {
            if (_party[number] is not { } player || o.Pose is not { } s || Over(s, RoofOf(o), viewProjection) is not { } p) continue;
            float unit = WindowSize.Y / 720f * MathHelper.Lerp(1.7f, 1.2f, Math.Clamp(p.W / close - 1, 0, 1));
            var half = _font.MeasureString(player.Name) * unit / 2;
            var at = new Vector2((p.X / p.W + 1) * WindowSize.X / 2 - half.X, (1 - p.Y / p.W) * WindowSize.Y / 2 - 2 * half.Y);
            for (int i = 0; i < 8; i++) _sprites.DrawString(_font, player.Name, at + new Vector2(MathF.Cos(i * MathHelper.PiOver4), MathF.Sin(i * MathHelper.PiOver4)) * 2 * unit, WorldMap.Ink, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
            _sprites.DrawString(_font, player.Name, at, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        }
        _sprites.End();
    }

    Color ColorOf(int player) => _scene.Palette[Paints[player]].Light;
}
