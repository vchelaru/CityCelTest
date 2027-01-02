using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Online;

namespace CityCelTest;

/// <summary>The internet for the game in a browser, by wwwroot/net.js: a channel to a host as Rtc/RtcWire.cs makes one on a desktop, and the requests to the signaling.
/// A page has one thread, so nothing here waits. Each call only looks at what has come, and Step, once in every frame, hands on the answers.</summary>
static partial class PageNet
{
    [JSImport("globalThis.cityNet.open")] internal static partial int Open(string stun);
    [JSImport("globalThis.cityNet.says")] internal static partial string Says(int id, bool whole);
    [JSImport("globalThis.cityNet.hears")] internal static partial void Hears(int id, string answer);
    [JSImport("globalThis.cityNet.isOpen")] internal static partial bool IsOpen(int id);
    [JSImport("globalThis.cityNet.ended")] internal static partial string Ended(int id);
    [JSImport("globalThis.cityNet.pair")] internal static partial string Pair(int id);
    [JSImport("globalThis.cityNet.send")] internal static partial void Send(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> packet);
    [JSImport("globalThis.cityNet.repeats")] internal static partial void Repeats(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> packet);
    [JSImport("globalThis.cityNet.receive")] internal static partial int Receive(int id, [JSMarshalAs<JSType.MemoryView>] Span<byte> into);
    [JSImport("globalThis.cityNet.close")] internal static partial void Close(int id);
    [JSImport("globalThis.cityNet.post")] internal static partial int Post(string url, string body, int patience);
    [JSImport("globalThis.cityNet.posted")] internal static partial bool Posted(int id);
    [JSImport("globalThis.cityNet.answer")] internal static partial string Answer(int id);

    static readonly List<(int Id, TaskCompletionSource<byte[]?> Done)> _asks = [];

    public static ByPage Here { get; } = new(stun => new PageWire(stun), url => new HttpSignal(body => Ask(url, body)), Step);

    /// <summary>A signaling file that the address of the page names, for the checks in CityWeb. Only one on this computer: else a link could send a player's offer to a stranger.</summary>
    public static string? Named(string[] args) => Array.IndexOf(args, "--signal") is >= 0 and var i && i + 1 < args.Length && Uri.TryCreate(Uri.UnescapeDataString(args[i + 1]), UriKind.Absolute, out var at) && at.Scheme == "http" && at.IsLoopback ? at.AbsoluteUri : null;

    static Task<byte[]?> Ask(string url, byte[] body)
    {
        var done = new TaskCompletionSource<byte[]?>();
        _asks.Add((Post(url, Encoding.UTF8.GetString(body), (int)(Signal.Patience * 1000)), done));
        return done.Task;
    }

    static void Step()
    {
        for (int i = _asks.Count - 1; i >= 0; i--)
        {
            var (id, done) = _asks[i];
            if (!Posted(id)) continue;
            _asks.RemoveAt(i);
            done.SetResult(Answer(id) is { Length: > 0 } text ? Encoding.UTF8.GetBytes(text) : null);
        }
    }
}

/// <summary>The end of a channel in a browser. It always offers: a page only joins.</summary>
sealed class PageWire : IMeets
{
    readonly int _id;
    readonly SocketAddress _peer = Wires.Address(0);
    bool _closed;

    public PageWire(string stun)
    {
        _id = PageNet.Open(stun);
        if (_id == 0) throw new InvalidOperationException("the browser makes no RTCPeerConnection");
    }

    static string? Some(string text) => text == "" ? null : text;
    public string? Says => Some(PageNet.Says(_id, true));
    public string? SaysNow => Some(PageNet.Says(_id, false));
    public string? Pair => Some(PageNet.Pair(_id));
    public bool Open => !_closed && PageNet.IsOpen(_id);
    public string? Ended => _closed ? "closed here" : Some(PageNet.Ended(_id));
    public void Hears(string answer) => PageNet.Hears(_id, answer);

    // a view into the game's memory has to be of a Span that could be written. net.js only reads it
    static Span<byte> View(ReadOnlySpan<byte> packet) => MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(packet), packet.Length);
    public void Send(ReadOnlySpan<byte> packet, SocketAddress to) { if (!_closed) PageNet.Send(_id, View(packet)); }
    public void Repeats(ReadOnlySpan<byte> packet, SocketAddress to) { if (!_closed) PageNet.Repeats(_id, View(packet)); }

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        int n = _closed ? -1 : PageNet.Receive(_id, packet);
        if (n > 0) _peer.Buffer.Span[.._peer.Size].CopyTo(from.Buffer.Span);
        return Math.Min(n, packet.Length);
    }

    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        PageNet.Close(_id);
    }
}
