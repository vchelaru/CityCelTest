using System.Net;
using System.Net.Sockets;
using CityCelTest;
using Online;
using Xunit;

/// <summary>Finding games at home, who is at home, and what somebody types to join.</summary>
public class SearchTests
{
    static IPAddress Ip(string a) => IPAddress.Parse(a);
    static SocketAddress At(string a, int port = 5) => new IPEndPoint(Ip(a), port).Serialize();
    static readonly Home House = new([new("Wi-Fi", Ip("192.168.1.20"), Ip("255.255.255.0"), true), new("Office", Ip("80.1.2.3"), Ip("255.255.255.240"), false), new("Tunnel", Ip("9.9.9.9"), Ip("0.0.0.0"), false)], [Ip("192.168.1.1")]);

    /// <summary>Gives packets one after the other, and keeps what is sent.</summary>
    sealed class Line : IWire
    {
        public readonly Queue<(byte[] Bytes, SocketAddress From)> In = new();
        public readonly List<byte[]> Out = [];
        public SocketError Error { get; set; }
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) => Out.Add(packet.ToArray());
        public int Receive(Span<byte> packet, SocketAddress from)
        {
            if (!In.TryDequeue(out var next)) return -1;
            next.Bytes.CopyTo(packet);
            next.From.Buffer.Span[..from.Size].CopyTo(from.Buffer.Span);
            return next.Bytes.Length;
        }
        public void Dispose() { }
    }

    static (Search Search, Line Wire, byte[] Question) Asks(List<string>? log = null, params Line[] more)
    {
        var wire = new Line();
        var search = new Search(Task.FromResult(more.Prepend(wire).Select((w, i) => new Search.Way($"net{i}", w, At("192.168.1.255"))).ToArray()), OnlineTests.Files, log == null ? null : log.Add);
        search.Step(0);
        return (search, wire, wire.Out[0]);
    }

    static byte[] Answer(Host host, Line at, byte[] question, double now, string from = "192.168.1.30")
    {
        at.Out.Clear();
        at.In.Enqueue((question, At(from)));
        host.Step(now);
        return at.Out.SingleOrDefault(p => p[0] == (byte)Packet.Found) ?? [];
    }

    [Theory, InlineData("127.0.0.1", true), InlineData("10.200.0.1", true), InlineData("172.16.0.1", true), InlineData("172.31.9.9", true), InlineData("192.168.7.20", true), InlineData("169.254.3.4", true),
     InlineData("172.15.0.1", false), InlineData("172.32.0.1", false), InlineData("192.169.1.1", false), InlineData("8.8.8.8", false), InlineData("80.1.2.14", true), InlineData("80.1.2.17", false),
     InlineData("192.168.1.1", false)]                                  // the router, which puts its own address on what comes from the internet
    public void Only_who_is_outside_the_house_needs_the_code_and_finds_nothing(string address, bool home)
    {
        var wire = new Line();
        var host = new Host(wire, OnlineTests.Files, "Vic") { Home = House };
        Assert.Equal(home, Answer(host, wire, Asks().Question, 1, address).Length > 0);
        var asks = new Line();
        new Joining(asks, At("192.168.1.20"), "", OnlineTests.Files, "Ann", 7).Step(1);
        wire.In.Enqueue((asks.Out[0], At(address)));
        host.Step(2);
        Assert.Equal(home ? Packet.Welcome : Packet.Refuse, (Packet)wire.Out[^1][0]);
        Assert.False(Home.Nobody.Has(At(address)));
    }

    /// <summary>A home network with one host in it. What is sent to all is swallowed unless All. Strict: a firewall that lets in only answers of who was asked by address. Missing: the error for an address that nobody has.</summary>
    sealed class Net : IWire
    {
        public bool All, Strict;
        public SocketError Missing;
        public readonly List<(double At, string To)> Out = [];
        public double Now;
        public SocketError Error { get; private set; }
        readonly Line _hosts = new();
        readonly Host _host;
        readonly Queue<byte[]> _in = new();
        readonly HashSet<string> _asked = [];
        const string There = "192.168.1.77";

        public Net() => _host = new(_hosts, OnlineTests.Files, "Vic") { Home = House };

        public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
        {
            string at = Home.Text(to).Split(':')[0];
            Out.Add((Now, at));
            bool all = at == "192.168.1.255", there = at == There;
            if (!all) _asked.Add(at);
            Error = all || there ? SocketError.Success : Missing;
            if (!(all ? All : there)) return;
            var answer = Answer(_host, _hosts, packet.ToArray(), Now + 1, "192.168.1.20");
            Assert.InRange(answer.Length, 1, packet.Length);
            if (!Strict || _asked.Contains(There)) _in.Enqueue(answer);
        }

        public int Receive(Span<byte> packet, SocketAddress from)
        {
            if (!_in.TryDequeue(out var next)) return -1;
            next.CopyTo(packet);
            At(There, 47800).Buffer.Span[..from.Size].CopyTo(from.Buffer.Span);
            return next.Length;
        }
        public void Dispose() { }

        public Search Asks(List<string> log) => new(Task.FromResult(new Search.Way[] { new("net0", this, At("192.168.1.255"), At("192.168.1.20")) { Each = [.. House.Nets[0].Others().Select(a => new IPEndPoint(a, 5).Serialize())] } }), OnlineTests.Files, log.Add);

        /// <summary>30 frames a second. Gives the time at which the game was first in the list.</summary>
        public double Runs(Search search, double to)
        {
            double found = double.NaN;
            for (; Now < to; Now += 1 / 30.0)
            {
                search.Step(Now);
                if (search.Games.Any()) { if (double.IsNaN(found)) found = Now; } else Assert.True(double.IsNaN(found), "it left the list");
            }
            return found;
        }
    }

    [Theory, InlineData(false, false, SocketError.Success), InlineData(true, true, SocketError.Success), InlineData(false, false, SocketError.HostUnreachable), InlineData(false, false, SocketError.ConnectionReset)]
    public void Where_a_question_to_all_brings_nothing_each_address_is_asked_and_the_game_stays_in_the_list(bool all, bool strict, SocketError missing)
    {
        List<string> log = [];
        var net = new Net { All = all, Strict = strict, Missing = missing };
        using var search = net.Asks(log);
        Assert.InRange(net.Runs(search, 40), 1, 3);
        Assert.Single(search.Games);
        Assert.Single(log, l => l.StartsWith("search direct begins network=net0 addresses=253 "));
        Assert.Single(log, l => l.StartsWith("search found ") && l.Contains(" by=direct "));
        Assert.DoesNotContain(log, l => l.StartsWith("search nothing") || l.StartsWith("search lost"));
    }

    [Fact]
    public void Where_a_question_to_all_works_no_single_address_is_asked()
    {
        List<string> log = [];
        var net = new Net { All = true };
        using var search = net.Asks(log);
        Assert.Equal(0, net.Runs(search, 40), .1);
        Assert.Single(search.Games);
        Assert.All(net.Out, o => Assert.Equal("192.168.1.255", o.To));
        Assert.Single(log, l => l.StartsWith("search found ") && l.Contains(" by=broadcast "));
    }

    /// <summary>Two answers to the two questions, in either order.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void A_game_that_answers_both_ways_is_there_once(bool allFirst)
    {
        List<string> log = [];
        var net = new Net { All = allFirst, Strict = allFirst };
        using var search = net.Asks(log);
        net.Runs(search, 3);
        (net.All, net.Strict) = (true, false);
        net.Runs(search, 30);
        Assert.Single(search.Games);
        Assert.Single(log, l => l.StartsWith("search found "));
    }

    [Fact]
    public void Single_addresses_are_asked_a_few_at_a_time_and_rarely()
    {
        var net = new Net();
        using var search = net.Asks([]);
        net.Runs(search, 60);
        var single = net.Out.Where(o => o.To is not "192.168.1.255" and not "192.168.1.77").ToArray();
        Assert.Equal(1, single[0].At, .1);
        Assert.InRange(single.GroupBy(o => o.At).Max(g => g.Count()), 1, 8);
        Assert.Equal(252, single.Take(252).Select(o => o.To).Distinct().Count());
        Assert.InRange(single[251].At - single[0].At, 1.2, 1.8);
        Assert.Equal(5 * 252, single.Length);                            // rounds at 1, 8, 24, 41 and 57 s
    }

    [Theory, InlineData("192.168.1.20", "255.255.255.0", 253, "192.168.1.21 192.168.1.19", "192.168.1.254"), InlineData("10.3.4.1", "255.0.0.0", 253, "10.3.4.2 10.3.4.3", "10.3.4.254"), InlineData("172.20.1.6", "255.255.255.248", 5, "172.20.1.5 172.20.1.4", "172.20.1.1"),
     InlineData("169.254.1.2", "255.255.0.0", 0, "", ""), InlineData("80.1.2.3", "255.255.255.240", 0, "", ""), InlineData("10.8.0.2", "255.255.255.255", 0, "", ""), InlineData("127.0.0.1", "255.0.0.0", 0, "", "")]
    public void Only_the_addresses_around_this_computer_in_a_private_network_are_asked(string own, string mask, int count, string first, string last)
    {
        var others = new Home.Net("net", Ip(own), Ip(mask), true).Others().Select(a => a.ToString()).ToArray();
        Assert.Equal((count, count), (others.Length, others.Distinct().Count()));
        Assert.Equal((first, last), (string.Join(' ', others.Take(2)), others.LastOrDefault() ?? ""));
        Assert.DoesNotContain(own, others);
    }

    /// <summary>Real sockets on this computer: nobody listens at the first addresses, and Windows says so at the next call.</summary>
    [Fact]
    public async Task An_address_where_nobody_listens_does_not_end_the_search()
    {
        using var hosts = new UdpWire(new(IPAddress.Loopback, 0));
        var host = new Host(hosts, OnlineTests.Files, "Vic") { Home = House };
        int free;
        using (var closed = new UdpWire(new(IPAddress.Loopback, 0))) free = closed.Port;
        SocketAddress nobody = At("127.0.0.1", free), there = At("127.0.0.1", hosts.Port);
        using var search = new Search(Task.FromResult(new Search.Way[] { new("net0", new UdpWire(new(IPAddress.Loopback, 0), true), nobody) { Each = [nobody, nobody, nobody, there], Aside = true } }), OnlineTests.Files);
        for (double now = 0; now < 4 && !search.Games.Any(); now += .05)
        {
            search.Step(now);
            await Task.Delay(2);
            host.Step(now + 1);
        }
        Assert.Single(search.Games);
    }

    [Fact]
    public void A_question_goes_to_all_in_a_network_and_never_into_a_tunnel() =>
        Assert.Equal(["192.168.1.255", "80.1.2.15", "none"], House.Nets.Select(n => n.All?.ToString() ?? "none"));

    [Fact]
    public void The_list_shows_each_game_once_and_why_one_cannot_be_joined()
    {
        var second = new Line();
        var (search, wire, question) = Asks(null, second);
        var hosts = new Line();
        var good = new Host(hosts, OnlineTests.Files, "Victor") { Home = House };
        var answer = Answer(good, hosts, question, 1);
        wire.In.Enqueue((answer, At("192.168.1.30", 47800)));
        second.In.Enqueue((answer, At("169.254.1.30", 47800)));          // both computers are in two networks
        wire.In.Enqueue((Answer(new Host(hosts, new(1), "Ben") { Home = House }, hosts, question, 1), At("192.168.1.31")));
        var full = Answer(new Host(hosts, OnlineTests.Files, "Cleo") { Home = House }, hosts, question, 1);
        full[27] = Party.Players;
        wire.In.Enqueue((full, At("192.168.1.32")));
        var old = Answer(new Host(hosts, new(1), "Dora") { Home = House }, hosts, question, 1);
        old[17]--;
        wire.In.Enqueue((old, At("192.168.1.33")));
        search.Step(.1);
        Assert.Equal(["Victor's game, 1 of 6 players: ", "Ben's game, 1 of 6 players: ", "Cleo's game, 6 of 6 players: full", "Dora's game, 1 of 6 players: host's is older"],
            search.Games.Select(g => $"{NearbyGames.Title(g)}: {NearbyGames.Reason(g)}"));
        Assert.Equal(At("192.168.1.30", 47800), search.Games.First().At);
        search.Step(20);                                                 // they are silent
        Assert.Empty(search.Games);
    }

    static readonly Build Mine = Built.Of("2026-12-31T15:58:07-07:00", "c2f2e27d4a2e73b16a4e8132c2f2e27d4a2e73b1"), Later = Built.Of("2027-01-03T09:05:00+09:00", "43f7fbc4aaaa");
    const string MyLine = "31 Dec 2026 15:58 · c2f2e27d · net 11", LaterLine = "3 Jan 2027 09:05 · 43f7fbc4 · net 11";

    /// <summary>The network version decides where the games refuse each other for it, or else the time of the commit, and never the hash.</summary>
    [Fact]
    public void Two_versions_that_differ_say_both_and_which_one_is_old()
    {
        string[] Says(Build here, Build? host, bool world = true, int net = 11) => NearbyGames.Differ(here, 11, host, net, world);
        string Row(Build here, Build? host, Why why = Why.Files) => NearbyGames.Reason(new(1, "V", 1, 3, why, At("192.168.1.30")) { Built = host }, here)!;
        Assert.Equal([$"Your version: {MyLine}", $"Host version: {LaterLine}", "Yours is older. Update this computer."], Says(Mine, Later));
        Assert.Equal([$"Your version: {LaterLine}", $"Host version: {MyLine}", "The host's is older. Update the host."], Says(Later, Mine));
        Assert.Equal([$"Your version: {MyLine}", "Host version: 31 Dec 2026 15:58 · c2f2e27d · net 10", "The host's is older. Update the host."], Says(Mine, Mine with { Time = Mine.Time + 1 }, false, 10));
        const string unsure = "They differ, but which is older can't be told. Update both.";
        Assert.Equal([$"Your version: {MyLine}", "Host version: 31 Dec 2026 15:58 · 43f7fbc4 · net 11", unsure], Says(Mine, Later with { Time = Mine.Time, Zone = Mine.Zone }));
        Assert.Equal([$"Your version: {MyLine}", "Host version: unknown · net 11", unsure], Says(Mine, default(Build)));
        Assert.Equal(["Your version: unknown · net 11", $"Host version: {MyLine}", unsure], Says(default, Mine));
        // a host that sends no build is from before builds were sent
        Assert.Equal([$"Your version: {MyLine}", "Host version: not sent", "The host's is older. Update the host."], Says(Mine, null));
        Assert.Equal(["Same version, but the city or land files differ. Make them the same on both computers."], Says(Mine, Mine));
        Assert.Equal(3, Says(Mine, Mine, false, 12).Length);             // the same commit can't have two network versions, and if it had, both are said
        Assert.Equal(3, Says(default, default(Build)).Length);             // two builds without git are not known to be the same
        Assert.Equal(["yours is older", "host's is older", "another version", "another version", "host's is older", "another world", "yours is older"],
            [Row(Mine, Later), Row(Later, Mine), Row(Mine, default(Build)), Row(default, Mine), Row(Mine, null), Row(Mine, Mine), Row(Mine, Later, Why.Version)]);
        Assert.Equal(Mine, Built.Of("2026-12-31T22:58:07+00:00", "c2f2e27d") with { Zone = Mine.Zone });
    }

    /// <summary>These answers are for two games that differ, so each must be read by the other one. Read as the game before builds were sent did, in Search.Take and Joining.Take.</summary>
    [Fact]
    public void A_game_from_before_builds_were_sent_and_one_from_after_read_each_other()
    {
        var (search, wire, question) = Asks();
        var hosts = new Line();
        var host = new Host(hosts, new(1), "Victor") { Home = House, Built = Later };
        var answer = Answer(host, hosts, question, 1);
        var r = new Reader(answer);                                      // the old one reads the new answer
        (r.Byte(), r.Long(), r.Long(), r.Short(), r.Long(), r.Byte(), r.Byte()).ToString();
        Assert.Equal(("Victor", true, Build.Size + 2), (r.Text(Party.LongestName), r.Ok, r.Left));
        wire.In.Enqueue((answer, At("192.168.1.30")));
        wire.In.Enqueue((Answer(new Host(hosts, new(1), "Old") { Home = House, Speaks = new(18, 18) }, hosts, question, 1)[..^(Build.Size + 2)], At("192.168.1.31")));       // the new one reads the old answer
        search.Step(.1);
        Assert.Equal([$"Victor {Later} None", "Old  Version"], search.Games.Select(g => $"{g.Name} {g.Built} {g.Not}"));

        foreach (bool old in new[] { false, true })
        {
            var asks = new Line();
            var joining = new Joining(asks, At("192.168.1.20"), "", OnlineTests.Files, "Ann", 7, default, new(18, 18));
            joining.Step(1);
            hosts.Out.Clear();
            hosts.In.Enqueue((asks.Out[0], At("192.168.1.40")));
            host.Step(2);
            var refuse = hosts.Out.Single(p => p[0] == (byte)Packet.Refuse);
            r = new Reader(refuse);                                      // the old one reads the new answer
            (r.Byte(), r.Long()).ToString();
            Assert.Equal((Why.Version, Same.Version, Later), ((Why)r.Byte(), r.Short(), Build.Read(ref r)!.Value));
            asks.In.Enqueue((old ? refuse[..^(2 * sizeof(ushort) + Build.Size)] : refuse, At("192.168.1.20")));
            joining.Step(3);
            Assert.Equal(Why.Version, joining.Over);
            Assert.Equal(old ? null : (Later, Same.Version), joining.HostRuns);
        }
    }

    [Fact]
    public void An_answer_is_never_longer_than_the_question_and_a_short_question_gets_none()
    {
        var question = Asks().Question[..Search.QuestionSize];           // as games before 19 ask
        var wire = new Line();
        var host = new Host(wire, OnlineTests.Files, new string('W', 99)) { Home = House };
        Assert.InRange(Answer(host, wire, question, 1).Length, 30, question.Length);
        Assert.Empty(Answer(host, wire, question[..^1], 2));
    }

    [Fact]
    public void A_host_gives_few_answers_in_a_second()
    {
        var question = Asks().Question;
        var wire = new Line();
        var host = new Host(wire, OnlineTests.Files, "Vic") { Home = House };
        int answers = 0;
        for (double now = 1; now < 6; now += .01) if (Answer(host, wire, question, now).Length > 0) answers++;
        Assert.InRange(answers, 50, 62);
    }

    [Fact]
    public void Bad_data_is_no_game_and_a_name_is_made_clean()
    {
        List<string> log = [];
        var (search, wire, question) = Asks(log);
        var hosts = new Line();
        var good = Answer(new Host(hosts, OnlineTests.Files, "abcdefghijklmnop") { Home = House }, hosts, question, 1);
        void Comes(Action<byte[]> change, int bytes = 0)
        {
            var bad = good.ToArray();
            change(bad);
            wire.In.Enqueue((bad[..^bytes], At("192.168.1.30")));
        }
        for (int n = Build.Size + 3; n < good.Length; n++) Comes(_ => { }, n);              // cut off. Without the build at its end it is the answer of an older game
        Comes(b => b[1]++);                                              // not to this question
        Comes(b => b[27] = 0);                                           // nobody there
        Comes(b => b[27] = Party.Players + 1);                                           // more than fit in
        Comes(b => b[29] = 200);                                         // a name that is longer than the packet
        var luck = new Random(5);
        for (int i = 0; i < 50; i++) { var any = new byte[luck.Next(1, 80)]; luck.NextBytes(any); wire.In.Enqueue((any, At("192.168.1.30"))); }
        search.Step(.1);
        Assert.Empty(search.Games);
        Assert.Single(log, l => l.StartsWith("search refused from=192.168.1.30:5 why="));
        Comes(b => { b[30] = (byte)'['; b[31] = 0xFF; b[32] = (byte)'\n'; });
        search.Step(.2);
        Assert.Equal("defghijklmnop", Assert.Single(search.Games).Name);
    }

    [Fact]
    public void It_asks_several_times_at_first_and_records_what_the_system_says()
    {
        List<string> log = [];
        var broken = new Line { Error = SocketError.HostUnreachable };
        var (search, wire, _) = Asks(log, broken);
        Assert.True(search.Looking);
        for (double now = 0; now < 3.1; now += .1) search.Step(now);
        Assert.False(search.Looking);
        Assert.InRange(wire.Out.Count, 5, 8);
        search.Dispose();
        Assert.Contains("search asks network=net0 to=192.168.1.255:5 error=none", log);
        Assert.Single(log, l => l.StartsWith("search asks network=net1 to=192.168.1.255:5 error=HostUnreachable code="));
        Assert.Contains(log, l => l.StartsWith("search nothing after=3 asked="));
        Assert.Matches(@"^search ends seconds=3 asked=\d+ direct=0 answers=0 bad=0 games=0$", log[^1]);
    }

    [Theory, InlineData(true, false, false, "Looking for games"), InlineData(false, false, false, "No game found yet. Is the other computer hosting? Is it on the same Wi-Fi?"), InlineData(false, false, true, "has to be allowed"), InlineData(true, true, false, "Games on your home network:")]
    public void Says_what_it_is_doing(bool looking, bool any, bool mac, string says) => Assert.Contains(says, NearbyGames.Says(looking, any, mac));

    [Theory, InlineData("192.168.1.20", "192.168.1.20:47800"), InlineData(" 192.168.1.20:5000 ", "192.168.1.20:5000"), InlineData("my-pc", "my-pc:47800"), InlineData("play.example.com:80", "play.example.com:80"),
     InlineData("", null), InlineData("192.168.1", null), InlineData("12", null), InlineData("192.168.1.256", null), InlineData("192.168.1.20:", null), InlineData("192.168.1.20:0", null), InlineData("192.168.1.20:70000", null),
     InlineData("1.2.3.4:5:6", null), InlineData("a b", null), InlineData("255.255.255.255", null), InlineData("0.0.0.0", null), InlineData(":47800", null)]
    public void Reads_an_address_with_or_without_a_port(string typed, string? reads) =>
        Assert.Equal(reads, HostAddress.Read(typed, 47800) is var (name, at, port) ? $"{at?.ToString() ?? name}:{port}" : null);

    [Theory, InlineData("", false), InlineData("  ", false), InlineData("[]", false), InlineData("ヴ", false), InlineData(" a", true)]
    public void A_name_has_something_that_all_can_read(string typed, bool name) => Assert.Equal(name, Party.IsName(typed));
}
