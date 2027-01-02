using System.Net;
using System.Numerics;
using Online;
using Xunit;

/// <summary>Games of different versions play together. Twenty: a made-up later version, whose poses have a new field at their end, and which has new kinds of messages, a new event and a new vehicle.</summary>
public class LenientTests
{
    static readonly Speaks Twenty = new(20, 19);
    const Kind Passes = (Kind)70, Skipped = (Kind)20;
    static readonly byte[] Field = [1, 2, 3, 4];

    sealed class Regatta : Event
    {
        public override byte Number => 99;
        public override string Name => "Regatta";
        public override ushort Since => 20;
    }

    static Host Hosts(OnlineTests.Net net, Speaks speaks) => new(net.Wire(1), OnlineTests.Files, "Host", "ACDEFGHJ") { Speaks = speaks, Built = new(7, 0, 9), Rest = speaks == Twenty ? Field : [] };
    static Joining Joins(OnlineTests.Net net, int port, Speaks speaks) =>
        new(net.Wire(port), OnlineTests.Net.Address(1), "ACDEFGHJ", OnlineTests.Files, $"G{port}", (ulong)port, default, speaks) { Rest = speaks == Twenty ? Field : [] };

    static Pose At(double x) => new(x, 20, 1, 0, 0, 0, default, default, 0, 0, 0, default, 0, false, 0);

    static Dictionary<Party, List<Happening>> Run(OnlineTests.Net net, double seconds, params Party[] all)
    {
        var heard = all.ToDictionary(p => p, _ => new List<Happening>());
        for (double end = net.Now + seconds; net.Now < end; net.Now += 1 / 60.0)
            foreach (var p in all)
            {
                p.Drives(At(100 * (p.Number + 1)));
                p.Step(net.Now);
                while (p.Next(out var h)) heard[p].Add(h);
            }
        return heard;
    }

    /// <summary>A newer host with an older guest, an older host with a newer guest, and two newer guests whose host is older.</summary>
    [Theory, InlineData(true, false, false), InlineData(false, true, false), InlineData(false, true, true)]
    public void Games_of_different_versions_play_together(bool newHost, bool newA, bool newB)
    {
        var net = new OnlineTests.Net(.01);
        Speaks Of(bool isNew) => isNew ? Twenty : Speaks.Here;
        var host = Hosts(net, Of(newHost));
        Joining a = Joins(net, 2, Of(newA)), b = Joins(net, 3, Of(newB));
        Party[] all = [host, a, b];
        bool[] isNew = [newHost, newA, newB];
        var came = Run(net, 1, all);
        Assert.All(all, p => Assert.Equal(isNew.Select(n => Of(n).Version), p.There.Select(o => o.Version)));
        Assert.Equal((new Build(7, 0, 9), Of(newHost).Version), a.HostRuns);
        Assert.Equal(OnlineTests.Files, a.HostHas);
        for (int i = 0; i < 3; i++)
        {
            if (!isNew[i]) continue;
            all[i].Say(Kind.Car, [.. "cars/boat.txt"u8, 0, 1, 2]);        // a vehicle that the others lack, with a field behind its name
            all[i].Say(Kind.Load, [4, 77]);
            Later(all[i], Passes, [5, 6]);
            Later(all[i], Skipped, [5, 6]);
        }
        var heard = Run(net, 2, all);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(Why.None, all[i].Over);
            Assert.Equal(3, all[i].There.Count());
            foreach (var o in all[i].There.Where(o => o.Number != all[i].Number))
            {
                Assert.Equal(100 * (o.Number + 1), o.Car.Newest.X);
                Assert.Equal(isNew[o.Number] ? Field : [], o.Rest);          // also through a host that doesn't know it
                if (isNew[o.Number]) Assert.Equal("cars/boat.txt", Party.Named(Assert.Single(heard[all[i]], h => h.From == o.Number && h.Kind == Kind.Car).Data));
            }
            Assert.DoesNotContain(heard[all[i]], h => h.Kind == Skipped);
        }
    }

    /// <summary>A kind of message from 64 on reaches the others through a host that doesn't know it, and counts against who says it: no flood of it, and no long one.</summary>
    [Fact]
    public void An_unknown_message_is_passed_on_within_limits()
    {
        var net = new OnlineTests.Net();
        var host = Hosts(net, Speaks.Here);
        var a = Joins(net, 2, Twenty);
        var wire = new Ear(net.Wire(3));
        var b = new Joining(wire, OnlineTests.Net.Address(1), "ACDEFGHJ", OnlineTests.Files, "B", 3, default, Twenty);
        Run(net, 1, host, a, b);
        Later(a, Passes, [5, 6, 7]);
        Later(a, Passes, new byte[Party.LongestTold + 1]);
        Run(net, 1, host, a, b);
        var got = Assert.Single(wire.Messages, m => m.Kind == (byte)Passes);
        Assert.Equal((1, 3), (got.From, got.Bytes));
        wire.Messages.Clear();
        for (int i = 0; i < 1000; i++) { Later(a, Passes, new byte[100]); Later(a, Skipped, new byte[900]); }
        var heard = Run(net, 20, host, a, b);
        Assert.InRange(wire.Messages.Count(m => m.Kind == (byte)Passes), 20, 20 * 30 + 60);
        Assert.Equal((Why.None, Why.None, 3), (a.Over, b.Over, host.There.Count()));
        Assert.DoesNotContain(heard[host], h => h.Kind is Passes or Skipped);
        a.Say(Kind.Car, "x"u8);                                          // and what it knows still comes through
        Assert.Contains(Run(net, 2, host, a, b)[b], h => h.Kind == Kind.Car);
    }

    [Theory]
    [InlineData(20, 20, 19, 19, true)]                                   // the guest plays only with 20 and later
    [InlineData(20, 19, 19, 19, false)]
    [InlineData(19, 19, 20, 20, true)]                                   // the host does
    [InlineData(18, 0, 19, 19, true)]                                    // from before there was an oldest version
    public void Below_the_oldest_version_it_is_refused_and_both_say_who_has_to_update(ushort version, ushort oldest, ushort hosts, ushort hostsOldest, bool refused)
    {
        var net = new OnlineTests.Net();
        List<string> log = [];
        var host = new Host(net.Wire(1), OnlineTests.Files, "", "ACDEFGHJ") { Speaks = new(hosts, hostsOldest), Log = log.Add };
        var a = Joins(net, 2, new(version, oldest));
        Run(net, 1, host, a);
        Assert.Equal(refused ? Why.Version : Why.None, a.Over);
        Assert.Equal(!refused, a.Joined);
        Assert.Equal(hosts, a.HostRuns!.Value.Version);
        if (!refused) return;
        Assert.Contains($"why=Version version={version}", Assert.Single(log));
        Assert.Equal(version < hosts ? "Yours is older. Update this computer." : "The host's is older. Update the host.", CityCelTest.NearbyGames.Differ(default, version, default(Build), hosts, false)[^1]);
    }

    [Fact]
    public void A_reason_to_refuse_that_only_a_newer_host_knows_says_to_update()
    {
        var net = new OnlineTests.Net();
        var ask = new Ear(net.Wire(1));
        var a = Joins(net, 2, Speaks.Here);
        a.Step(0);
        var question = new byte[2048];
        Assert.Equal(Joining.AskSize, ask.Receive(question, OnlineTests.Net.Address(0)));
        net.Bring(2, [(byte)Packet.Refuse, .. question[7..15], 77, 20, 0, .. new byte[Build.Size]], 1);
        a.Step(.1);
        Assert.Equal(Why.Version, a.Over);
        Assert.Equal((ushort)20, a.HostRuns!.Value.Version);
    }

    /// <summary>A later version says more at the end of everything, and has more players in a round.</summary>
    [Fact]
    public void What_a_later_version_adds_at_an_end_is_left_out()
    {
        byte[] More(byte[] b) => [.. b, 1, 2, 3];
        var bump = new Bump(new(1, 0, .5f), new(-1, 0, 0), 9, 1, 1, null);
        Assert.Equal(bump, Bump.Read(More(bump.Bytes())));
        var shove = new Shove(1, new(2, 3), new(1, 1));
        Assert.Equal(shove, Shove.Read(More(shove.Bytes())));
        var bolt = new Bolt(4, false, new(5, 6), new(0, 0, 900), 3);
        Assert.Equal(bolt, Bolt.Read(More(bolt.Bytes())));
        var sky = new Weather(12, .5f, 900, new(3, 4), 0, false, new(1, 2), 100, 900, .5f, 0, 0);
        Assert.Equal(sky, Weather.Read(More(sky.Bytes())));
        Assert.Equal(new Same(5), Same.Read(More(new Same(5).Bytes())));
        var knock = Knock.From(new(1, 0), 5, null);
        Assert.NotNull(Knock.Read(More(knock.Bytes())));
        var fire = new Blaze(40, 80, 1, new(3, 1), 2, float.PositiveInfinity, [new(40, 80, 1, new(1, 2, 5), 8, 3, 0), new(44, 80, 0, new(1, 2, 5), 8, 3, 4)]);
        var wide = Wider(fire.Bytes(), 26, 27, fire.Trees.Length, 21);
        Assert.Equal(fire.Trees, Blaze.Read(More(wide))!.Trees);

        var race = new Race();
        var round = Round.Begin(race, [true, true], 3, [new(new(1, 2), 1), new(new(3, 4), 2)], Race.Setup(new(700, 800)))!;
        var bytes = round.Bytes();
        bytes = Wider(bytes, 7, 8, Party.Players, 18);
        bytes = [.. bytes[..6], 8, .. bytes[7..(8 + 6 * 21)], .. new byte[2 * 21], .. bytes[(8 + 6 * 21)..]];      // two more players
        var read = Round.Read(More(bytes), [race])!;
        Assert.Equal((new Vector2(3, 4), new Vector2(700, 800), 2), (read.Places[1].At, Race.End(read), read.Count));

        // each record of a list gets three bytes more, and the byte that says how long one is says so
        static byte[] Wider(byte[] b, int size, int from, int count, int each)
        {
            Assert.Equal(each, b[size]);
            List<byte> all = [.. b[..from]];
            all[size] += 3;
            for (int i = 0; i < count; i++) all.AddRange([.. b[(from + i * each)..(from + (i + 1) * each)], 7, 7, 7]);
            return [.. all, .. b[(from + count * each)..]];
        }
    }

    [Fact]
    public void A_car_of_the_traffic_that_is_longer_or_unknown_spoils_no_other()
    {
        var head = new Moving.Head(1, 2, 0, 0, 0) { OfShort = Moving.Short + 2, OfLong = Moving.Long + 1 };
        Moving Of(int n, Does does) => new(n, does, 0, 1, 1, n, n, 0, 0, 0, 0, default, 0, 0);
        var w = new Writer(new byte[300]);
        head.Write(ref w);
        foreach (var (n, does) in new[] { (1, Does.Drives), (200, Does.Parked), (3, Does.Hit), (4, Does.Drives) })
        {
            Of(n, does).Write(ref w, head);
            w.Bytes(new byte[does == Does.Hit ? 1 : 2]);
        }
        var r = new Reader(w.Written);
        Assert.Equal(head, Moving.Head.Read(ref r));
        List<int?> read = [];
        while (r.Left > 0) read.Add(Moving.Read(ref r, head, n => n < 100 ? 2 : 0)?.Number);
        Assert.True(r.Ok);
        Assert.Equal([1, null, 3, 4], read);
        r = new Reader(w.Written[..^1]);                                 // cut off
        Moving.Head.Read(ref r);
        while (r.Left > 0) Moving.Read(ref r, head, _ => 2);
        Assert.False(r.Ok);
    }

    [Fact]
    public void Values_that_only_a_later_version_has_degrade()
    {
        var race = new Race();
        var bytes = Round.Begin(race, [true, true], 3, [default, default], Race.Setup(new(700, 800)))!.Bytes();
        bytes[2] = (byte)Stage.Over;
        bytes[5] = 7;                                                    // the eighth player has won
        bytes[6] = 8;
        bytes = [.. bytes[..(8 + 6 * 18)], .. new byte[2 * 18], .. bytes[(8 + 6 * 18)..]];
        bytes[8] = 1 | 2 | 7 << 2 | 128;                                 // out, for a cause that isn't known, and another flag
        bytes[9] = bytes[10] = 0;
        bytes[11] = 7;
        var read = Round.Read(bytes, [race])!;
        Assert.Equal((Round.Unwon, true, Cause.Solid), (read.Winner, read.Out[0], read.Why[0]));
        Assert.Null(Round.Read([99, .. bytes[1..]], [race]));             // an event that this game lacks: none runs here
        Assert.Equal(99, new Regatta().Number);
    }

    /// <summary>Anything may come, from anybody: nothing is thrown, and what makes no sense is not believed.</summary>
    [Fact]
    public void Broken_bytes_throw_nothing()
    {
        var luck = new Random(3);
        var race = new Race();
        byte[][] good = [new Bump(new(1, 0, .5f), new(-1, 0, 0), 9, 1, 1, null).Bytes(), new Shove(1, new(2, 3), new(1, 1)).Bytes(), Round.Begin(race, [true, true], 3, [default, default], Race.Setup(default))!.Bytes(),
            new Blaze(40, 80, 1, new(3, 1), 2, 9, [new(40, 80, 1, new(1, 2, 5), 8, 3, 0)]).Bytes(), new Weather(12, .5f, 900, new(3, 4), 0, false, default, 100, 900, .5f, 0, 0).Bytes()];
        for (int i = 0; i < 20000; i++)
        {
            var b = good[i % good.Length].ToArray();
            for (int k = luck.Next(4); k >= 0; k--) b[luck.Next(b.Length)] = (byte)(luck.Next(3) == 0 ? 255 : luck.Next(256));
            b = b[..luck.Next(b.Length + 1)];
            if (Bump.Read(b) is { } bump) Assert.True(float.IsFinite(bump.Speed));
            if (Blaze.Read(b) is { } fire) Assert.InRange(fire.Trees.Length, 1, Blaze.Most);
            if (Round.Read(b, [race], 5) is { } round) Assert.True(float.IsFinite(round.Clock) && round.Setup.Length <= 255);
            (Shove.Read(b), Weather.Read(b), Bolt.Read(b), Knock.Read(b), Same.Read(b), Party.Named(b)).ToString();
        }
    }

    /// <summary>The same through a whole game: packets with broken sections, NaN and positions beyond the world, from somebody who is in it.</summary>
    [Fact]
    public void A_guest_who_sends_nonsense_is_skipped_and_the_others_play_on()
    {
        var net = new OnlineTests.Net();
        var host = Hosts(net, Speaks.Here);
        host.Land = (-5000, -5000, 5000, 5000);
        var own = new Ear(net.Wire(2));
        var a = new Joining(own, OnlineTests.Net.Address(1), "ACDEFGHJ", OnlineTests.Files, "A", 2);
        var b = Joins(net, 3, Speaks.Here);
        Run(net, 1, host, a, b);
        var luck = new Random(4);
        var token = own.Token;
        for (int i = 0; i < 3000; i++)
        {
            List<byte> p = [(byte)Packet.Data, .. token, .. new byte[12]];
            for (int k = luck.Next(1, 4); k > 0; k--)
            {
                var body = new byte[luck.Next(0, 120)];
                luck.NextBytes(body);
                int says = luck.Next(5) == 0 ? luck.Next(65536) : body.Length;             // a length that lies
                p.AddRange([(byte)luck.Next(2, 8), (byte)says, (byte)(says >> 8), .. body]);
            }
            net.Bring(1, [.. p], 2);
            if (i % 20 == 0) Run(net, 1 / 30.0, host, a, b);
        }
        var far = host[1]!.Car.Newest;
        Assert.True(Math.Abs(far.X) <= 5000 && float.IsFinite(far.Spin) && host[1]!.Rest.Length <= Party.MostRest);
        Assert.Equal((Why.None, Why.None, 3), (b.Over, host.Over, b.There.Count()));
        Assert.Equal(100, b[0]!.Car.Newest.X);
    }

    /// <summary>The made-up host of the browser's check (CityWeb/joins.mjs) reads the code out of a question to join. When the question changes, it has to change too, or no website goes live.</summary>
    [Fact]
    public void The_check_of_the_browser_reads_the_code_where_it_is()
    {
        var net = new OnlineTests.Net();
        byte[]? asked = null;
        var guest = new Joining(new First(net.Wire(2), p => asked ??= p), OnlineTests.Net.Address(1), "ACDEFGHJ", OnlineTests.Files, "A", 2);
        guest.Step(0);
        string script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "joins.mjs"));
        int at = System.Text.RegularExpressions.Regex.Match(script, @"codeAt = ([\d +]+);").Groups[1].Value.Split('+').Sum(int.Parse);
        Assert.Equal("ACDEFGHJ", new Reader(asked.AsSpan(at)).Text(8));
    }

    /// <summary>Shows each packet that is sent.</summary>
    sealed class First(IWire wire, Action<byte[]> sent) : IWire
    {
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) { sent(packet.ToArray()); wire.Send(packet, to); }
        public int Receive(Span<byte> packet, SocketAddress from) => wire.Receive(packet, from);
        public void Dispose() => wire.Dispose();
    }

    /// <summary>As a later version says it, past what this one lets itself say.</summary>
    static void Later(Party p, Kind kind, byte[] data) =>
        typeof(Party).GetMethod("Tell", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(p, [(byte[])[(byte)p.Number, (byte)kind, 0, 0, 0, 0, .. data]]);

    /// <summary>Hears the messages that come, and reads the token of its own packets.</summary>
    sealed class Ear(IWire wire) : IWire
    {
        public readonly List<(int From, byte Kind, int Bytes)> Messages = [];
        public byte[] Token = [];
        readonly HashSet<ushort> _had = [];

        public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
        {
            if (packet[0] == (byte)Packet.Data) Token = packet[1..9].ToArray();
            wire.Send(packet, to);
        }

        public int Receive(Span<byte> packet, SocketAddress from)
        {
            int n = wire.Receive(packet, from);
            if (n < 22 || packet[0] != (byte)Packet.Data) return n;
            var r = new Reader(packet[21..n]);
            while (r.Left > 0)
            {
                var kind = (Section)r.Byte();
                var body = r.Bytes(r.Short());
                if (kind != Section.Message) continue;
                var m = new Reader(body);
                if (_had.Add(m.Short())) Messages.Add((m.Byte(), m.Byte(), m.Left - 4));
            }
            return n;
        }

        public void Dispose() => wire.Dispose();
    }
}
