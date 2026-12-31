using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using CarPhysics;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Online;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Playing with others: the city belongs to whoever hosts, and up to two more join with that computer's address and the code it shows. No socket is there before somebody chooses Host or Join.</summary>
public sealed partial class CityGame
{
    const string Basic = "cars/kei.txt";                                 // what somebody drives who joins
    static readonly string[] Paints = ["red", "teal", "yellow"];         // of that car, for each player

    Party? _party;
    OtherCars? _otherCars;
    SharedTraffic? _shared;                                              // null until it has joined
    TimeSpan _sleeps;                                                    // of a window without focus, while nobody else is there
    /// <summary>Only for this computer, as when two games on it play together: Windows doesn't ask about its firewall then.</summary>
    internal bool Local { get; set; } = Environment.GetCommandLineArgs().Contains("--local");
    double _partyTime;                                                   // that the cars go by: the real one, because MonoGame's gives a frame half a second at most, and the others would see this car elsewhere after a longer one
    static readonly long Began = System.Diagnostics.Stopwatch.GetTimestamp();
    ulong _hostHas;                                                      // files, by its last word. 0: the same as here
    byte _put;                                                           // how often the car was put somewhere
    bool _arrives;                                                       // it has joined, and is not beside the host yet
    Task<IPAddress[]>? _looksUp;
    int _portTo;
    string? _address;                                                    // of this computer, once somebody wants to see it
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
    bool Together => _party != null || _looksUp != null;
    bool ITogether.On => Together;
    string[] ITogether.Typed { get; } = ["", "", ""];
    string Typed(int what) => ((ITogether)this).Typed[what];
    Action? ITogether.ShowAddress => _party is Host && _address == null ? () => _address = Addresses() : null;

    IReadOnlyList<string> ITogether.Lines
    {
        get
        {
            if (_party is not { } party) return _looksUp != null ? ["Looking for the host..."] : _blocked != null ? [_blocked.Says] : _why;
            if (party is Joining { Joined: false }) return ["Asking the host..."];
            List<string> lines = [];
            if (party is Host host) lines.Add($"Code: {host.Code}" + (_address != null ? $"     Address: {_address}" : ""));
            lines.Add(string.Join(", ", party.There.Select(p => p.Number == Me ? $"{p.Name} (you)" : p.Name)));
            return lines;
        }
    }

    bool ITogether.CanHost()
    {
        using var wire = Opens("chosen");
        return wire != null;
    }

    void ITogether.Host()
    {
        if (Opens("start") is not { } wire) return;
        Begin(new Host(_robot != null ? new HomeWire(wire) : wire, new(FilesHash()), Typed(PauseMenu.Name), _robot?.Code));
        _address = Local ? "127.0.0.1" : null;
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
        _why.Clear();
        _blocked = null;
        var (text, port) = Typed(PauseMenu.Address).Trim().Split(':') is [var name, var number] && ushort.TryParse(number, out ushort p) ? (name, p) : (Typed(PauseMenu.Address).Trim(), HostPort);
        if (text == "" || Uri.CheckHostName(text) is not (UriHostNameType.IPv4 or UriHostNameType.Dns)) { Over("That is no address. It looks like 192.168.1.20."); return; }
        _portTo = port;
        _looksUp = IPAddress.TryParse(text, out var at) ? Task.FromResult(new[] { at }) : Dns.GetHostAddressesAsync(text, AddressFamily.InterNetwork);
    }

    void ITogether.Leave() => Over();

    internal void Begin(Party party)
    {
        _party?.Dispose();
        _party = party;
        party.KeepAlive();
        _otherCars = new(party, _car);
        LandOf(party);
        _hostHas = 0;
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
        if (_party is Joining && _shared != null) WholeAgain();
        _shared?.End();
        (_shared, _party, _otherCars, _looksUp, _arrives, _address) = (null, null, null, null, false, null);
        _car.Things?.SetGuests();
        _why.Clear();
        _why.AddRange(why);
        ForgetOthers();
        if (painted) Repaint(_scene.Palette);
    }

    static string Say(Why why) => why switch
    {
        Why.Code => "The code is wrong. The host sees it in the window of Esc.",
        Why.Version => "The host has another version of the game. Get the newest one on both computers, then try again.",
        Why.Files => "The host's city is another one. Get the newest version on both computers, without changes in the text files, then try again.",
        Why.Full => $"{Party.Players} play there already.",
        Why.NoAnswer => "Nobody answers there. Is the address right, and does the host's firewall let the game through?",
        Why.Closed => "The host has ended the game.",
        _ => "The connection to the host is lost.",
    };

    /// <summary>Of everything that the city, the cars and the weather are made of. Ends of lines don't count: git gives them to every system in its own way.</summary>
    ulong FilesHash()
    {
        var all = _texts.Select(t => (t.Key, t.Value)).Concat(CityFiles.CityTexts().Select(t => (t.Name, t.Text))).Select(t => $"{t.Item1}\n{t.Item2.Replace("\r", "")}\n").Order(StringComparer.Ordinal);
        return BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(all))));
    }

    /// <summary>What H loaded may be another city than that of the others.</summary>
    void TellFiles()
    {
        if (_party == null) return;
        LandOf(_party);
        if (_party is Host host) host.Same = new(FilesHash()); else CompareFiles();
    }

    void CompareFiles()
    {
        if (_hostHas != 0 && _hostHas != FilesHash()) Notify("The host's city has changed. Get the same files, then join again");
    }

    /// <summary>Whoever is said to be farther away than this isn't there.</summary>
    void LandOf(Party party)
    {
        const double around = 2000;                                      // m
        var all = _source.Regions.Select(r => r.Land).ToArray();
        party.Land = (all.Min(l => l.X0) - around, all.Min(l => l.Y0) - around, all.Max(l => l.X1) + around, all.Max(l => l.Y1) + around);
    }

    /// <summary>Of this computer in its networks.</summary>
    static string Addresses()
    {
        var all = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback).Select(n => n.GetIPProperties())
            .Where(p => p.GatewayAddresses.Count > 0).SelectMany(p => p.UnicastAddresses).Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToArray();
        return all.Length > 0 ? string.Join(" or ", all.Take(3)) : "no network";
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
            if (!found.IsCompletedSuccessfully || found.Result.Length == 0) { Over("There is no computer with that name."); return; }
            var to = found.Result[0];
            if (Local && !IPAddress.IsLoopback(to)) { Over("This game was started with --local, so it only joins 127.0.0.1."); return; }
            // from 127.0.0.1 to 127.0.0.1, so that no firewall has to be asked
            Begin(new Joining(new UdpWire(new(IPAddress.IsLoopback(to) ? IPAddress.Loopback : IPAddress.Any, 0)), new IPEndPoint(to, _portTo).Serialize(), Typed(PauseMenu.Code), new(FilesHash()), Typed(PauseMenu.Name), Joining.This));
        }
        if (_party is not { } party) return;
        bool joined = party is Joining { Joined: true };
        party.Step(_partyTime);
        if (party.Over != Why.None)
        {
            if (!_pause.Open) Notify(Say(party.Over));                   // that window says it too
            Over(Say(party.Over));
            return;
        }
        if (!joined && party is Joining { Joined: true })
        {
            _arrives = _lightning.Told = _skyIsNew = true;
            _hostHas = FilesHash();                                      // or it would have refused
            _hazePanel.Open = _cloudPanel.Open = false;
            ShareTraffic();
            _pause.Show(false);
            Session?.Note("joined");
            int basic = _cars.FindIndex(c => c.File == Basic);
            if (basic >= 0 && basic != _driven) Take(basic); else TellCar();
            Repair();
            Repaint(_scene.Palette);                                     // the car has another color here
        }
        while (party.Next(out var h)) Happens(h);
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

    const float CarApart = 7;                                            // m from the middle of one car to the next

    /// <summary>To where the car can stand near the host's, the third player farther away than the second, or else on the closest road.</summary>
    IEnumerable<(Flat Position, float Heading, float? Height)?> ToHost(Pose host)
    {
        var at = new Flat((float)host.X, (float)host.Y);
        while (!_surroundings!.Comes(new(at, 0))) yield return null;
        var there = new Car(_car.Values, _world, _car.Handling) { Things = _car.Things };
        there.Place(at, host.Heading, host.Height);
        if (CarSwap.Spot(there, _car.Values, Me * CarApart) is { } spot) { yield return spot; yield break; }
        foreach (var place in Jump(at)) yield return place;
    }

    void Happens(in Happening h)
    {
        string name = _party![h.From]?.Name ?? "";
        switch (h.Kind)
        {
            case Kind.Comes:
                if (h.Old || h.From == Me) break;
                Notify($"{name} is here");
                _shared?.Tell(h.From);
                break;
            case Kind.Dent: _shared?.Take(h); break;
            case Kind.Mends: _shared?.Mend(h); break;
            case Kind.Goes: Notify($"{Encoding.UTF8.GetString(h.Data.AsSpan(1))} has left"); break;
            case Kind.Shove: _otherCars!.Take(h.From, h.Data); break;
            case Kind.Sky: if (Online.Weather.Read(h.Data) is { } weather) Follow(weather); break;
            case Kind.Strike: if (Bolt.Read(h.Data) is { } bolt) Strikes(bolt); break;
            case Kind.Files: if (Same.Read(h.Data) is { } same) { _hostHas = same.Files; CompareFiles(); } break;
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

    /// <summary>What can be seen on it: nothing for what is inside.</summary>
    void TellLoad() => _party?.Say(Kind.Load, Carries(_driven) is { } size ? [(byte)(size + 1)] : []);

    void TellHit(in Hit h) => _party?.Say(Kind.Hit, new Bump(h.At, h.Way, h.Speed, h.Wide, h.High, h.Slides).Bytes());

    void TellPose(DriverInput input)
    {
        if (_party == null) return;
        var (s, m) = (_car.State, _car.Motion);
        bool brakes = input.Stop && MathF.Abs(s.Speed) > .3f || input.Throttle < 0 && s.Speed > .5f || input.Throttle > 0 && s.Speed < -.5f;
        _party.Drives(new((double)s.Origin.X + s.Position.X, (double)s.Origin.Y + s.Position.Y, s.Height, s.Heading, s.Pitch, s.Roll, s.Stands, new(m.Velocity, m.Rising), m.Turning,
            s.WheelAngle, s.WheelSpin, s.Wheels - new System.Numerics.Vector4(s.Height), s.Held, brakes, _put));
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
        _shared = new(_party!, _car, _otherCars!, _dents) { Renewed = Whole, Bent = (c, hit) => _hitCars?.Bend(c.Body, hit, true) };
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
    void Notify(string text)
    {
        _notice = (text, _drawnFor + 5);
        Session?.Note($"online: {text}");
    }

    /// <summary>Who came, who left, and why it is over: at the top, for some seconds.</summary>
    void DrawNotice()
    {
        _drawnFor = _partyTime;
        if (_notice is not var (text, until) || _drawnFor > until) return;
        float unit = WindowSize.Y / 720f * 1.3f;
        var size = _font.MeasureString(text) * unit;
        var at = new Vector2((WindowSize.X - size.X) / 2, 60 * WindowSize.Y / 720f);
        _sprites.Begin(samplerState: SamplerState.LinearClamp);
        _sprites.Draw(_dot, new Rectangle((int)(at.X - 12 * unit), (int)(at.Y - 5 * unit), (int)(size.X + 24 * unit), (int)(size.Y + 10 * unit)), WorldMap.Ink);
        _sprites.DrawString(_font, text, at, Color.White, 0, Vector2.Zero, unit, SpriteEffects.None, 0);
        _sprites.End();
    }

    /// <summary>The name of each player over the car, also through houses, as far away as one can find each other by it.</summary>
    void DrawNames(in Matrix viewProjection)
    {
        const float farthest = 1000, close = 40;
        if (_party == null || _others.Count == 0) return;
        _sprites.Begin(samplerState: SamplerState.LinearClamp);
        foreach (var (number, o) in _others)
        {
            if (_party[number] is not { } player || o.Pose is not { } s || Flat.Distance(s.Position, _car.State.Position) > farthest) continue;
            var p = Vector4.Transform(new Vector4(s.Position.X, s.Position.Y, s.Height + _cars[o.Type].Values.RoofHeight + .5f, 1), viewProjection);
            if (p.W <= 0) continue;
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
