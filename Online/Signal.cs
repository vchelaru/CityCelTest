using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Online;

/// <summary>Why the signaling file (Online/signaling/citycel.php) didn't do what was asked. Unreachable is the only one that it doesn't say itself.</summary>
public enum SignalWhy : byte { None, Unreachable, NoGame, Version, Full, Silent, TooMany, Bad }

/// <summary>A joiner's offer as the host gets it. The ticket goes back with the answer.</summary>
public readonly record struct Offered(string Ticket, string Offer);

/// <summary>What brings the offer of a joiner to a host and the answer back, so that the two can open a channel (Rtc/RtcWire.cs). It never carries anything of a game.
/// code: the host's, as Host.Code or as typed. net: Signal.Net. HttpSignal is the real one, and a test can make one up.</summary>
public interface ISignal
{
    /// <summary>Opens the room of this code. The secret is for every later call of this host. Gone after 15 s without Poll.</summary>
    Task<(SignalWhy Why, string Secret)> Host(string code, int net);
    /// <summary>Every Signal.HostEvery. The offers that have no answer yet, each again until it has one or is 60 s old.</summary>
    Task<(SignalWhy Why, Offered[] Offers)> Poll(string code, string secret);
    Task<SignalWhy> Answer(string code, string secret, string ticket, string answer);
    Task<SignalWhy> Leave(string code, string secret);
    /// <summary>offer: with all addresses in it, since nothing can follow. The ticket is for Wait.</summary>
    Task<(SignalWhy Why, string Ticket)> Join(string code, int net, string offer);
    /// <summary>Every Signal.JoinEvery. Answer null: the host hasn't answered yet.</summary>
    Task<(SignalWhy Why, string? Answer)> Wait(string code, string ticket);
}

public static class Signal
{
    /// <summary>Where citycel.php is. The one place that names it. Empty: nowhere, and every call answers Unreachable.</summary>
    public const string Url = "https://flatredballstudios.com/citycel/citycel.php";
    /// <summary>
    /// What citycel.php takes for the network version. It only lets equal ones meet, and is put on its server by hand, so all games from 19 on name this one: whether two play together they find out
    /// themselves, through the channel, where a refusal also says which one is older. Another number only when the offers, the answers or the channel itself change.
    /// </summary>
    public const int Net = 19;
    public const double HostEvery = 2, JoinEvery = .5, Patience = 5;    // s. Patience: for one request
    internal const int Sdp = 4096;                                      // bytes of an offer or answer at most, as in citycel.php

    /// <summary>What the file knows a game by. It never gets the code itself.</summary>
    public static string Room(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("CityCelTest room 1:" + Host.Plain(code))));

    /// <summary>For the player.</summary>
    public static string Text(this SignalWhy why) => why switch
    {
        SignalWhy.None => "",
        SignalWhy.Unreachable => "Games over the internet can't be reached. Is this computer online?",
        SignalWhy.NoGame => "No game has that code. Is it typed right, and is the host still in the game?",
        SignalWhy.Version => "That game runs another version. Both need the same one.",
        SignalWhy.Full => "Too many are joining that game right now. Try again in a minute.",
        SignalWhy.Silent => "The host doesn't answer.",
        SignalWhy.TooMany => "Too many tries. Wait a minute.",
        _ => "Games over the internet don't understand this version of the game.",
    };
}

/// <summary>The signaling file at a URL. Every call is one POST, and whatever goes wrong on the way is Unreachable, never an exception.</summary>
public sealed class HttpSignal : ISignal, IDisposable
{
    public const int Longest = 64 * 1024;                               // bytes of an answer
    readonly HttpClient? _http;
    readonly Uri? _at;
    readonly Func<byte[], Task<byte[]?>> _post;                         // the body of a request to the body of its answer, if that was OK. Null: none came

    /// <summary>For a program that can't use HttpClient, as in a browser, where the page asks (CityWeb/PageNet.cs). What comes back is checked here all the same.</summary>
    public HttpSignal(Func<byte[], Task<byte[]?>> post) => _post = post;

    /// <param name="url">Empty: there is none.</param>
    public HttpSignal(string url = Signal.Url, double patience = Signal.Patience)
    {
        _post = Ask;
        if (!Uri.TryCreate(url, UriKind.Absolute, out _at) || _at.Scheme is not ("https" or "http")) { _at = null; return; }
        _http = new() { Timeout = TimeSpan.FromSeconds(patience), MaxResponseContentBufferSize = Longest };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("CityCelTest");
    }

    public void Dispose() => _http?.Dispose();

    public async Task<(SignalWhy Why, string Secret)> Host(string code, int net)
    {
        var (why, says) = await Post("host", w => { w.WriteString("room", Signal.Room(code)); w.WriteNumber("net", net); });
        return why == SignalWhy.None && Key(says, "secret") is { } secret ? (why, secret) : (Or(why), "");
    }

    public async Task<(SignalWhy Why, Offered[] Offers)> Poll(string code, string secret)
    {
        var (why, says) = await Post("poll", w => { w.WriteString("room", Signal.Room(code)); w.WriteString("secret", secret); });
        if (why != SignalWhy.None) return (why, []);
        if (!says.TryGetProperty("offers", out var list) || list.ValueKind != JsonValueKind.Array) return (SignalWhy.Unreachable, []);
        var offers = new List<Offered>();
        foreach (var o in list.EnumerateArray())
            if (o.ValueKind == JsonValueKind.Object && Key(o, "ticket") is { } ticket && Sdp(o, "offer") is { } offer) offers.Add(new(ticket, offer));
            else return (SignalWhy.Unreachable, []);
        return (why, [.. offers]);
    }

    public async Task<SignalWhy> Answer(string code, string secret, string ticket, string answer) =>
        (await Post("answer", w => { w.WriteString("room", Signal.Room(code)); w.WriteString("secret", secret); w.WriteString("ticket", ticket); w.WriteString("answer", answer); })).Why;

    public async Task<SignalWhy> Leave(string code, string secret) => (await Post("leave", w => { w.WriteString("room", Signal.Room(code)); w.WriteString("secret", secret); })).Why;

    public async Task<(SignalWhy Why, string Ticket)> Join(string code, int net, string offer)
    {
        var (why, says) = await Post("join", w => { w.WriteString("room", Signal.Room(code)); w.WriteNumber("net", net); w.WriteString("offer", offer); });
        return why == SignalWhy.None && Key(says, "ticket") is { } ticket ? (why, ticket) : (Or(why), "");
    }

    public async Task<(SignalWhy Why, string? Answer)> Wait(string code, string ticket)
    {
        var (why, says) = await Post("wait", w => { w.WriteString("room", Signal.Room(code)); w.WriteString("ticket", ticket); });
        if (why != SignalWhy.None) return (why, null);
        if (!says.TryGetProperty("answer", out var answer)) return (SignalWhy.Unreachable, null);
        return answer.ValueKind == JsonValueKind.Null ? (why, null) : Sdp(says, "answer") is { } text ? (why, text) : (SignalWhy.Unreachable, null);
    }

    /// <summary>An answer that says ok without what it is for is no answer of the file.</summary>
    static SignalWhy Or(SignalWhy why) => why == SignalWhy.None ? SignalWhy.Unreachable : why;

    /// <summary>A secret or ticket: 32 hex digits, or null.</summary>
    static string? Key(JsonElement says, string name) =>
        says.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: 32 } key && key.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f') ? key : null;

    /// <summary>An offer or answer as the file lets them through, or null: what comes from the internet goes to the library only like that.</summary>
    static string? Sdp(JsonElement says, string name) =>
        says.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: >= 4 and <= Signal.Sdp } text && text.StartsWith("v=0") && text.All(c => c is >= ' ' and <= '~' or '\r' or '\n') ? text : null;

    async Task<byte[]?> Ask(byte[] body)
    {
        if (_http == null) return null;
        using var content = new ByteArrayContent(body);
        content.Headers.ContentType = new("application/json");
        using var answer = await _http.PostAsync(_at, content).ConfigureAwait(false);
        return answer.StatusCode == System.Net.HttpStatusCode.OK ? await answer.Content.ReadAsByteArrayAsync().ConfigureAwait(false) : null;
    }

    async Task<(SignalWhy Why, JsonElement Says)> Post(string what, Action<Utf8JsonWriter> fields)
    {
        try
        {
            using var body = new MemoryStream();
            using (var w = new Utf8JsonWriter(body))
            {
                w.WriteStartObject();
                w.WriteString("do", what);
                fields(w);
                w.WriteEndObject();
            }
            if (await _post(body.ToArray()).ConfigureAwait(false) is not { Length: <= Longest } answer) return (SignalWhy.Unreachable, default);
            using var json = JsonDocument.Parse(answer);
            var says = json.RootElement.Clone();
            if (says.ValueKind != JsonValueKind.Object || !says.TryGetProperty("ok", out var ok)) return (SignalWhy.Unreachable, default);
            if (ok.ValueKind == JsonValueKind.True) return (SignalWhy.None, says);
            return (ok.ValueKind == JsonValueKind.False && says.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String ? error.GetString() : null) switch
            {
                "none" => SignalWhy.NoGame,
                "version" => SignalWhy.Version,
                "full" => SignalWhy.Full,
                "silent" => SignalWhy.Silent,
                "slow" => SignalWhy.TooMany,
                "bad" => SignalWhy.Bad,
                _ => SignalWhy.Unreachable,
            } is var why ? (why, default) : default;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or IOException or InvalidOperationException) { return (SignalWhy.Unreachable, default); }
    }
}
