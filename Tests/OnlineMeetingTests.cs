using System.Net;
using Online;
using Xunit;

/// <summary>A host and somebody who joins meet through a signaling (Online/Meeting.cs). The signaling and the channels are made up here, and so is the time: no internet, no library.</summary>
public class OnlineMeetingTests
{
    const string Code = "ACDE-FGHJ";
    const int Version = Same.Version;
    static string Sdp(string kinds) => "v=0\r\ns=-\r\n" + string.Concat(kinds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select((k, i) => $"a=candidate:{i} 1 UDP 1 192.0.2.{i} 5000 typ {k}\r\n"));

    /// <summary>A channel that says what the test lets it say, and opens when the test says so.</summary>
    sealed class Chan(string stun, string? offer = null) : IMeets
    {
        public readonly string Stun = stun;
        public readonly string? Offer = offer;
        public string? Says { get; set; } = Sdp("host,srflx");
        public string? SaysNow { get; set; }
        public string? Heard;
        public bool Open { get; set; }
        public string? Ended { get; set; }
        public string? Pair => Open ? "host/srflx" : null;
        public bool Disposed;
        public void Hears(string answer) => Heard = answer;
        public void Send(ReadOnlySpan<byte> packet, SocketAddress to) { }
        public int Receive(Span<byte> packet, SocketAddress from) => -1;
        public void Dispose() => (Disposed, Ended) = (true, Ended ?? "closed here");
    }

    /// <summary>What citycel.php does, in memory, with switches for what can go wrong.</summary>
    sealed class Signaling : ISignal
    {
        public readonly List<string> Calls = [];
        public readonly List<int> Threads = [];
        public SignalWhy Fails;                                         // every call, while it isn't None
        public SignalWhy Joins;                                         // a join
        public int AnswersLost;                                         // so many answers don't get here
        public int MostOpen = int.MaxValue;                             // joiners without an answer that it takes, as WAITING in citycel.php. The next one hears Full
        public string? Secret;                                          // null: no room
        public readonly Dictionary<string, (string Offer, string? Answer)> Waiting = [];
        int _made;

        SignalWhy Called(string what)
        {
            lock (Calls) { Calls.Add(what); Threads.Add(Environment.CurrentManagedThreadId); }
            return Fails;
        }
        public int Count(string what) { lock (Calls) return Calls.Count(c => c == what); }

        public Task<(SignalWhy Why, string Secret)> Host(string code, int net) =>
            Task.FromResult(Called("host") is not SignalWhy.None and var why ? (why, "") : (SignalWhy.None, Secret = $"secret-{++_made}"));
        public Task<(SignalWhy Why, Offered[] Offers)> Poll(string code, string secret)
        {
            if (Called("poll") is not SignalWhy.None and var why) return Task.FromResult((why, Array.Empty<Offered>()));
            if (secret != Secret) return Task.FromResult((SignalWhy.NoGame, Array.Empty<Offered>()));
            lock (Waiting) return Task.FromResult((SignalWhy.None, Waiting.Where(w => w.Value.Answer == null).Select(w => new Offered(w.Key, w.Value.Offer)).ToArray()));
        }
        public Task<SignalWhy> Answer(string code, string secret, string ticket, string answer)
        {
            if (Called("answer") is not SignalWhy.None and var why) return Task.FromResult(why);
            if (AnswersLost-- > 0) return Task.FromResult(SignalWhy.Unreachable);
            lock (Waiting)
            {
                if (secret != Secret || !Waiting.TryGetValue(ticket, out var w)) return Task.FromResult(SignalWhy.Silent);
                Waiting[ticket] = (w.Offer, answer);
            }
            return Task.FromResult(SignalWhy.None);
        }
        public Task<SignalWhy> Leave(string code, string secret)
        {
            Called("leave");
            Secret = null;
            return Task.FromResult(SignalWhy.None);
        }
        public Task<(SignalWhy Why, string Ticket)> Join(string code, int net, string offer)
        {
            if (Called("join") is not SignalWhy.None and var why) return Task.FromResult((why, ""));
            if (Joins != SignalWhy.None) return Task.FromResult((Joins, ""));
            if (Secret == null) return Task.FromResult((SignalWhy.NoGame, ""));
            string ticket = $"ticket-{++_made}";
            lock (Waiting)
            {
                if (Waiting.Count(w => w.Value.Answer == null) >= MostOpen) return Task.FromResult((SignalWhy.Full, ""));
                Waiting[ticket] = (offer, null);
            }
            return Task.FromResult((SignalWhy.None, ticket));
        }
        public Task<(SignalWhy Why, string? Answer)> Wait(string code, string ticket)
        {
            if (Called("wait") is not SignalWhy.None and var why) return Task.FromResult((why, (string?)null));
            lock (Waiting) return Task.FromResult(Waiting.TryGetValue(ticket, out var w) ? (SignalWhy.None, w.Answer) : (SignalWhy.Silent, null));
        }
    }

    /// <summary>A signaling, a host at it, and whoever joins. Channels open when both ends have heard each other, unless the test keeps them from it.</summary>
    sealed class World
    {
        public readonly Signaling Signal = new();
        public readonly List<string> Log = [];
        public readonly List<Chan> Offers = [], Answers = [];
        public readonly OnlineTests.Net Net = new(.01);
        public readonly Wires Wires;
        public HostMeeting? Host;
        public readonly List<JoinMeeting> Joiners = [];
        public bool Connects = true;
        public Func<Chan, Chan>? Made;                                  // what the test does to each channel as it is made
        public Exception? NoLibrary;
        readonly SocketAddress _from = new(System.Net.Sockets.AddressFamily.InterNetwork);

        public World()
        {
            Meeting.Inline = true;
            Wires = new(Net.Wire(1), () => Net.Now) { Log = Log.Add };
        }

        public HostMeeting Hosts(int most = Party.Players) => Host = new(Signal, Code, Version, Wires, (at, offer, stun) =>
        {
            var chan = new Chan(stun, offer);
            Answers.Add(chan);
            return Made?.Invoke(chan) ?? chan;
        }, Log.Add, most);

        public JoinMeeting Joins()
        {
            var joins = new JoinMeeting(Signal, Code, Version, stun =>
            {
                if (NoLibrary != null) throw NoLibrary;
                var chan = new Chan(stun);
                Offers.Add(chan);
                return Made?.Invoke(chan) ?? chan;
            }, Log.Add);
            Joiners.Add(joins);
            return joins;
        }

        public void Run(double seconds)
        {
            for (double end = Net.Now + seconds; Net.Now < end; Net.Now += .1)
            {
                Host?.Step(Net.Now);
                foreach (var j in Joiners) j.Step(Net.Now);
                while (Wires.Receive(new byte[16], _from) >= 0) { }       // as the host's game does in every frame: it closes what has ended
                if (!Connects) continue;
                foreach (var offer in Offers.Where(o => o.Heard != null && o.Ended == null))
                    if (Answers.FirstOrDefault(a => a.Says == offer.Heard && a.Ended == null) is { } answer) offer.Open = answer.Open = true;
            }
        }
    }

    static int _answers;
    /// <summary>Each answer is another text, so that an offer finds its own.</summary>
    static Chan Numbered(Chan chan)
    {
        if (chan.Offer != null) chan.Says = Sdp("host,srflx") + $"a=answer:{Interlocked.Increment(ref _answers)}\r\n";
        return chan;
    }

    [Fact]
    public void Host_and_joiner_meet_by_the_code_and_the_recording_names_each_step_but_no_secret()
    {
        var w = new World { Made = Numbered };
        var host = w.Hosts();
        Assert.False(host.Tried);
        w.Run(1);
        Assert.True(host.Reached);
        var joins = w.Joins();
        w.Run(5);
        Assert.True(joins.Open);
        Assert.Equal(MeetWhy.None, joins.Failed);
        Assert.Same(w.Offers[0], joins.Take());
        Assert.Equal(1, w.Wires.Count);
        Assert.Equal(Meeting.Stun[0], w.Offers[0].Stun);
        Assert.Equal(w.Offers[0].Says, w.Answers[0].Offer);
        string log = string.Join('\n', w.Log);
        foreach (string step in new[] { "signal room open", "signal join begins try=1 stun=stun.cloudflare.com", "signal offer made try=1", "addresses=host=1,srflx=1 whole=yes", "signal offer given try=1", "signal offer taken offer=1",
            "signal answer made offer=1", "signal answer sent offer=1 why=None", "signal answer heard try=1", "signal channel open try=1", "signal channel open offer=1", "pair=host/srflx" }) Assert.Contains(step, log);
        Assert.DoesNotContain("secret-", log);
        Assert.DoesNotContain("ticket-", log);
        Assert.DoesNotContain(Code, log);
        Assert.DoesNotContain("192.0.2.", log);
        host.Dispose();
        Assert.Equal(1, w.Signal.Count("leave"));
    }

    [Theory]
    [InlineData(SignalWhy.NoGame, MeetWhy.NoGame, "No game has that code. Is it typed right, and is the host still in the game?")]
    [InlineData(SignalWhy.Version, MeetWhy.Version, "That game runs another version. Both need the same one.")]
    [InlineData(SignalWhy.TooMany, MeetWhy.TooMany, "Too many tries. Wait a minute.")]
    [InlineData(SignalWhy.Bad, MeetWhy.Bad, "Games over the internet don't understand this version of the game.")]
    public void What_the_signaling_refuses_fails_at_once_with_its_own_words(SignalWhy says, MeetWhy why, string text)
    {
        var w = new World();
        w.Signal.Joins = says;
        var joins = w.Joins();
        w.Run(1);
        Assert.Equal((why, "offer_not_given", text), (joins.Failed, joins.FailedAt, joins.Failed.Text()));
        Assert.Equal(1, w.Signal.Count("join"));
        Assert.True(w.Offers[0].Disposed);
        Assert.Contains(w.Log, l => l.Contains($"try failed try=1 step=offer_not_given why={why}"));
    }

    /// <summary>The signaling takes three joiners of a game that have no answer yet (WAITING in citycel.php), and a game has six players now: five friends may type the code at the same moment.</summary>
    [Fact]
    public void Five_who_join_at_once_all_get_in_though_the_signaling_takes_three_at_a_time()
    {
        var w = new World { Made = Numbered };
        w.Signal.MostOpen = 3;
        w.Hosts();
        w.Run(1);
        var all = Enumerable.Range(0, Party.Players - 1).Select(_ => w.Joins()).ToArray();
        w.Run(.5);
        Assert.Equal(2, all.Count(j => j.Doing == "Others are joining that game right now. Waiting for a turn..."));
        w.Run(2 * Meeting.FullAgain);
        Assert.All(all, j => Assert.True(j.Open, j.Failed.ToString()));
        Assert.InRange(w.Signal.Count("join"), Party.Players - 1, 10);   // PER_ROOM there: more in a minute are refused
    }

    [Fact]
    public void A_signaling_that_stays_full_is_asked_a_few_times_and_then_said_so()
    {
        var w = new World();
        w.Signal.Joins = SignalWhy.Full;
        var joins = w.Joins();
        w.Run(Meeting.FullTries * Meeting.FullAgain - 1);
        Assert.Equal(MeetWhy.None, joins.Failed);
        w.Run(2);
        Assert.Equal((MeetWhy.Full, "offer_not_given", "Too many are joining that game right now. Try again in a minute."), (joins.Failed, joins.FailedAt, joins.Failed.Text()));
        Assert.Equal(1 + Meeting.FullTries, w.Signal.Count("join"));
    }

    [Fact]
    public void A_signaling_that_cant_be_reached_is_tried_twice_and_then_said()
    {
        var w = new World();
        w.Signal.Fails = SignalWhy.Unreachable;
        var (host, joins) = (w.Hosts(), w.Joins());
        w.Run(12);
        Assert.Equal((MeetWhy.Unreachable, "Games over the internet can't be reached. Is this computer online?"), (joins.Failed, joins.Failed.Text()));
        Assert.Equal(2, w.Signal.Count("join"));
        Assert.Equal((true, false, MeetWhy.Unreachable), (host.Tried, host.Reached, host.Why));
        Assert.InRange(w.Signal.Count("host"), 2, 4);                    // again every 5 s
        Assert.Single(w.Log, l => l.Contains("room not open why=Unreachable"));
        w.Signal.Fails = SignalWhy.None;
        w.Run(6);
        Assert.True(host.Reached);
    }

    [Fact]
    public void A_host_that_doesnt_answer_is_waited_for_30_s_twice_with_a_new_offer()
    {
        var w = new World();
        w.Signal.Secret = "of a host that is gone";
        var joins = w.Joins();
        w.Run(Meeting.Gives - 1);
        Assert.Equal((MeetWhy.None, 1, "Waiting for the host's answer..."), (joins.Failed, w.Offers.Count, joins.Doing));
        w.Run(2);
        Assert.Equal((MeetWhy.None, 2, "Waiting for the host's answer... (second try)"), (joins.Failed, w.Offers.Count, joins.Doing));
        Assert.Equal(Meeting.Stun[1], w.Offers[1].Stun);
        w.Run(Meeting.Gives + 1);
        Assert.Equal((MeetWhy.Silent, "no_answer", "The host doesn't answer."), (joins.Failed, joins.FailedAt, joins.Failed.Text()));
        Assert.All(w.Offers, o => Assert.True(o.Disposed));
    }

    [Fact]
    public void No_way_through_the_routers_is_said_after_two_tries_and_the_second_try_can_be_the_one_that_opens()
    {
        var w = new World { Made = Numbered, Connects = false };
        w.Hosts();
        var joins = w.Joins();
        w.Run(3);
        Assert.Equal("Connecting to the host through the routers...", joins.Doing);
        w.Offers[0].Ended = "the connection failed";
        w.Run(3);
        Assert.Equal((2, MeetWhy.None), (w.Offers.Count, joins.Failed));
        w.Run(Meeting.Gives + 1);
        Assert.Equal((MeetWhy.NoWay, "no_channel"), (joins.Failed, joins.FailedAt));
        Assert.Equal("No way to the host through the routers was found. Some networks (phones, companies, VPNs) let no game through.", joins.Failed.Text());
        Assert.Contains(w.Log, l => l.Contains("try failed try=1 step=no_channel why=NoWay") && l.Contains("more=the_connection_failed"));
        Assert.Contains(w.Log, l => l.Contains("try failed try=2 step=no_channel why=NoWay") && l.Contains("more=no_channel_for_30_s"));

        var again = new World { Made = Numbered, Connects = false };
        again.Hosts();
        var second = again.Joins();
        again.Run(3);
        again.Offers[0].Ended = "the connection failed";
        again.Connects = true;
        again.Run(5);
        Assert.True(second.Open);
        Assert.Same(again.Offers[1], second.Take());
    }

    [Fact]
    public void Without_an_address_in_the_internet_the_reason_is_stun_and_an_offer_that_takes_too_long_goes_as_far_as_it_is()
    {
        var w = new World { Connects = false, Made = c => { if (c.Offer == null) (c.Says, c.SaysNow) = (null, Sdp("host")); return Numbered(c); } };
        w.Hosts();
        var joins = w.Joins();
        w.Run(Meeting.Gathers - .5);
        Assert.Equal((0, "Finding this computer's address in the internet..."), (w.Signal.Count("join"), joins.Doing));
        w.Run(1);
        Assert.Equal(1, w.Signal.Count("join"));
        Assert.Contains(w.Log, l => l.Contains("offer made try=1") && l.Contains("addresses=host=1 whole=no"));
        w.Run(2 * (Meeting.Gives + Meeting.Gathers) + 2);
        Assert.Equal(MeetWhy.Stun, joins.Failed);
        Assert.Equal("This computer can't find out its address in the internet. Its network or a firewall may block that.", joins.Failed.Text());
    }

    [Fact]
    public void A_computer_without_the_library_says_so()
    {
        var w = new World { NoLibrary = new DllNotFoundException("datachannel") };
        var joins = w.Joins();
        w.Run(1);
        Assert.Equal(MeetWhy.Library, joins.Failed);
        Assert.Equal("This computer lacks what games over the internet need: datachannel.dll beside the game, and Microsoft's Visual C++ runtime.", joins.Failed.Text());
        Assert.Equal(0, w.Signal.Count("join"));
    }

    [Fact]
    public void The_host_takes_no_more_channels_than_players_and_the_next_offer_when_one_has_ended()
    {
        var w = new World { Made = Numbered };
        w.Hosts(2);
        w.Run(1);
        var all = new[] { w.Joins(), w.Joins(), w.Joins() };
        w.Run(5);
        Assert.Equal(2, w.Wires.Count);
        Assert.Equal([true, true, false], all.Select(j => j.Open));
        Assert.Single(w.Log, l => l.Contains("offer waits why=full channels=2 most=2"));
        all[0].Take().Dispose();                                         // that guest leaves
        w.Answers[0].Ended = "the channel is closed";
        w.Run(5);
        Assert.True(all[2].Open);
        Assert.Equal(2, w.Wires.Count);
        Assert.Equal(3, w.Answers.Count);
    }

    [Fact]
    public void A_host_whose_room_the_signaling_forgot_opens_it_again()
    {
        var w = new World { Made = Numbered };
        var host = w.Hosts();
        w.Run(3);
        Assert.Equal(1, w.Signal.Count("host"));
        w.Signal.Secret = null;                                          // as after 15 s without a word, or a new start of the server
        w.Run(Signal.HostEvery + .5);
        Assert.Equal(2, w.Signal.Count("host"));
        Assert.Contains(w.Log, l => l.Contains("room gone, opens again"));
        var joins = w.Joins();
        w.Run(5);
        Assert.True(host.Reached && joins.Open);
    }

    [Fact]
    public void An_answer_that_didnt_get_to_the_signaling_is_sent_again()
    {
        var w = new World { Made = Numbered };
        w.Signal.AnswersLost = 1;
        w.Hosts();
        var joins = w.Joins();
        w.Run(8);
        Assert.True(joins.Open);
        Assert.Equal(2, w.Signal.Count("answer"));
    }

    [Fact]
    public void A_game_at_home_lets_in_who_sends_no_code_and_refuses_a_wrong_one_so_that_a_code_finds_its_own_game()
    {
        var net = new OnlineTests.Net(.01);
        var host = new Host(net.Wire(1), OnlineTests.Files, "", Code) { Home = new([], []) };         // a home that all of 127 is in
        Joining none = OnlineTests.Join(net, host, 2, code: ""), wrong = OnlineTests.Join(net, host, 3, code: "ACDEFGHK"), right = OnlineTests.Join(net, host, 4, code: "acde fghj");
        for (; net.Now < 1; net.Now += 1 / 60.0) foreach (var p in new Party[] { host, none, wrong, right }) p.Step(net.Now);
        Assert.Equal((true, Why.Code, false, true), (none.Joined, wrong.Over, wrong.Joined, right.Joined));
    }

    [Fact]
    public void No_request_runs_on_the_thread_that_steps()
    {
        var w = new World { Made = Numbered };
        Meeting.Inline = false;
        try
        {
            // on a busy computer the other threads come late: the join must not overtake the room, and the made-up time waits for what was asked
            var asked = new List<Task>();
            Meeting.Asked = asked.Add;
            void Until(Func<bool> done)
            {
                for (int n = 0; n < 200 && !done(); n++)
                {
                    w.Run(.1);
                    while (!asked.All(a => a.IsCompleted)) Thread.Sleep(1);        // no Task.Wait: that may run the request on this thread
                    asked.Clear();
                }
            }
            var host = w.Hosts();
            Until(() => host.Reached);
            var joins = w.Joins();
            Until(() => joins.Open);
            Assert.True(joins.Open, string.Join('\n', w.Log));
            lock (w.Signal.Calls) Assert.DoesNotContain(Environment.CurrentManagedThreadId, w.Signal.Threads);
        }
        finally { (Meeting.Inline, Meeting.Asked) = (true, null); }
    }
}
