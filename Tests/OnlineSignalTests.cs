using System.Diagnostics;
using Online;
using Xunit;

/// <summary>The game's end of signaling (Online/Signal.cs) against Tests/signaling.py, the stand-in for citycel.php, on 127.0.0.1. No internet and no PHP.
/// Tests/signaling_check.py holds the stand-in and the PHP file to the same rules.</summary>
public class OnlineSignalTests : IClassFixture<OnlineSignalTests.Standin>
{
    const int Net = 14;
    const string Offer = "v=0\r\no=rtc 1 0 IN IP4 127.0.0.1\r\ns=-\r\na=candidate:1 1 UDP 2114977791 192.0.2.1 63442 typ host\r\n", Reply = "v=0\r\no=rtc 2 0 IN IP4 127.0.0.1\r\ns=-\r\n";

    /// <summary>Tests/signaling.py on a free port, until the tests are over. Its clock only goes on with Later, so a busy computer makes no host silent.</summary>
    public sealed class Standin : IDisposable
    {
        readonly Process _python;
        public string Url { get; }

        public Standin()
        {
            string script = Path.Combine(Folder(), "signaling.py");
            _python = Process.Start(new ProcessStartInfo(OperatingSystem.IsWindows() ? "python" : "python3", $"\"{script}\" 0 steps") { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
            Url = $"http://127.0.0.1:{int.Parse(_python.StandardOutput.ReadLine()!)}/citycel.php";
        }

        public void Later(double seconds)
        {
            _python.StandardInput.WriteLine(seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _python.StandardInput.Flush();
            Assert.StartsWith("now ", _python.StandardOutput.ReadLine());
        }

        static string Folder([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetDirectoryName(here)!;

        public void Dispose()
        {
            try { _python.Kill(); } catch (InvalidOperationException) { }
            _python.Dispose();
        }
    }

    readonly Standin _standin;
    public OnlineSignalTests(Standin standin) => _standin = standin;

    /// <summary>Waits a minute for an answer. In a full run on a busy computer the thread pool has so much to do that the first one can take longer than the 5 s of the game.</summary>
    static HttpSignal Ask(string url) => new(url, 60);

    static int _codes;
    /// <summary>One that no other test has, in the game's letters.</summary>
    static string Code() => string.Concat(Interlocked.Increment(ref _codes).ToString("D8").Select(d => Host.Letters[d - '0'])).Insert(4, "-");

    [Fact]
    public async Task An_offer_reaches_the_host_and_its_answer_the_joiner()
    {
        using var host = Ask(_standin.Url);
        using var joiner = Ask(_standin.Url);
        string code = Code();
        var (why, secret) = await host.Host(code, Net);
        Assert.Equal((SignalWhy.None, 32), (why, secret.Length));
        Assert.Equal((SignalWhy.None, 0), (await host.Poll(code, secret)) is var first ? (first.Why, first.Offers.Length) : default);

        var joined = await joiner.Join(code.ToLowerInvariant().Replace("-", " "), Net, Offer);      // as somebody types it
        Assert.Equal(SignalWhy.None, joined.Why);
        Assert.Equal((SignalWhy.None, null), await joiner.Wait(code, joined.Ticket));
        var polled = await host.Poll(code, secret);
        Assert.Equal([new Offered(joined.Ticket, Offer)], polled.Offers);
        Assert.Equal(SignalWhy.None, await host.Answer(code, secret, joined.Ticket, Reply));
        Assert.Equal((SignalWhy.None, Reply), await joiner.Wait(code, joined.Ticket));
        Assert.Empty((await host.Poll(code, secret)).Offers);

        Assert.Equal(SignalWhy.None, await host.Leave(code, secret));
        Assert.Equal(SignalWhy.NoGame, (await host.Poll(code, secret)).Why);
    }

    [Fact]
    public async Task Each_refusal_has_its_own_reason_and_words_for_the_player()
    {
        using var signal = Ask(_standin.Url);
        string code = Code();
        var (_, secret) = await signal.Host(code, Net);

        Assert.Equal(SignalWhy.NoGame, (await signal.Join(Code(), Net, Offer)).Why);
        Assert.Equal(SignalWhy.Version, (await signal.Join(code, Net + 1, Offer)).Why);
        Assert.Equal(SignalWhy.Bad, (await signal.Join(code, Net, "an offer of another kind")).Why);
        Assert.Equal(SignalWhy.NoGame, (await signal.Poll(code, new string('0', 32))).Why);
        for (int i = 0; i < 3; i++) Assert.Equal(SignalWhy.None, (await signal.Join(code, Net, Offer)).Why);
        Assert.Equal(SignalWhy.Full, (await signal.Join(code, Net, Offer)).Why);

        var texts = Enum.GetValues<SignalWhy>().Where(w => w != SignalWhy.None).Select(w => w.Text()).ToArray();
        Assert.All(texts, t => Assert.InRange(t.Length, 10, 90));
        Assert.Equal(texts.Length, texts.Distinct().Count());
        Assert.Equal("", SignalWhy.None.Text());
        await signal.Leave(code, secret);
    }

    /// <summary>In a browser the page brings the answers, and they are trusted no more than those of HttpClient.</summary>
    [Theory]
    [InlineData("{\"ok\":true,\"ticket\":\"0123456789abcdef0123456789abcdef\"}", SignalWhy.None)]
    [InlineData("{\"ok\":false,\"error\":\"none\"}", SignalWhy.NoGame)]
    [InlineData("{\"ok\":true,\"ticket\":\"<script>\"}", SignalWhy.Unreachable)]
    [InlineData("<html>", SignalWhy.Unreachable)]
    [InlineData(null, SignalWhy.Unreachable)]
    public async Task What_a_page_brings_is_checked_like_any_answer(string? says, SignalWhy why)
    {
        string asked = "";
        using var signal = new HttpSignal(body => { asked = System.Text.Encoding.UTF8.GetString(body); return Task.FromResult(says == null ? null : System.Text.Encoding.UTF8.GetBytes(says)); });
        Assert.Equal(why, (await signal.Join(Code(), Net, Offer)).Why);
        Assert.StartsWith("{\"do\":\"join\",\"room\":\"", asked);
        using var flood = new HttpSignal(_ => Task.FromResult<byte[]?>([.. "{\"ok\":false,\"error\":\"none\"}"u8, .. Enumerable.Repeat((byte)' ', HttpSignal.Longest)]));
        Assert.Equal(SignalWhy.Unreachable, (await flood.Join(Code(), Net, Offer)).Why);
    }

    [Fact]
    public async Task A_host_that_stops_asking_is_silent_for_its_joiner()
    {
        using var signal = Ask(_standin.Url);
        string code = Code();
        await signal.Host(code, Net);
        var (_, ticket) = await signal.Join(code, Net, Offer);
        _standin.Later(14);
        Assert.Equal((SignalWhy.None, null), await signal.Wait(code, ticket));
        _standin.Later(2);                                              // 15 s is what a host has
        Assert.Equal(SignalWhy.Silent, (await signal.Wait(code, ticket)).Why);
        Assert.Equal(SignalWhy.NoGame, (await signal.Join(code, Net, Offer)).Why);
    }

    [Fact]
    public async Task Too_many_wrong_codes_are_too_many_tries()
    {
        using var own = new Standin();                                  // its own, because afterwards every join from this computer is refused
        using var signal = Ask(own.Url);
        for (int i = 0; i < 5; i++) Assert.Equal(SignalWhy.NoGame, (await signal.Join(Code(), Net, Offer)).Why);
        Assert.Equal(SignalWhy.TooMany, (await signal.Join(Code(), Net, Offer)).Why);
    }

    [Fact]
    public async Task Without_an_address_or_an_answer_signaling_is_unreachable()
    {
        using var nowhere = new HttpSignal("");
        Assert.Equal(SignalWhy.Unreachable, (await nowhere.Host(Code(), Net)).Why);
        Assert.Equal(SignalWhy.Unreachable, (await nowhere.Wait(Code(), new string('0', 32))).Why);

        using var own = new Standin();
        using (var there = Ask(own.Url)) Assert.Equal(SignalWhy.None, (await there.Host(Code(), Net)).Why);
        own.Dispose();
        using var gone = new HttpSignal(own.Url, .5);
        Assert.Equal(SignalWhy.Unreachable, (await gone.Host(Code(), Net)).Why);

        using var other = Ask(_standin.Url.Replace("citycel.php", "another.php"));       // a web server that has no such file
        Assert.Equal(SignalWhy.Unreachable, (await other.Join(Code(), Net, Offer)).Why);
    }

    [Fact]
    public void The_room_is_the_same_however_the_code_is_typed_and_never_the_code()
    {
        Assert.Equal(Signal.Room("ACDE-FGHJ"), Signal.Room(" acdefghj"));
        Assert.NotEqual(Signal.Room("ACDE-FGHJ"), Signal.Room("ACDE-FGHK"));
        Assert.Matches("^[0-9a-f]{64}$", Signal.Room("ACDE-FGHJ"));
    }
}
