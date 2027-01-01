using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Online;

namespace Rtc;

/// <summary>A WebRTC data channel to one other computer, through libdatachannel (datachannel.dll). Packets may get lost and come in another order, as on every wire: the channel sends nothing again.
/// One end offers, the other answers, and somebody carries both texts across. The library calls back on its own threads, which only set fields here. Send may be called from any thread.</summary>
public sealed unsafe class RtcWire : IMeets
{
    const string Lib = "datachannel";
    /// <summary>Bytes of a UDP packet that the library fills. Its own 1280 cuts a packet of Link.Packet bytes in two, and then either half that is lost loses both. With this, 1200 bytes travel as one of 1281.</summary>
    const int Mtu = 1400;
    const int NotAvailable = -3, TooSmall = -4;
    enum State { Disconnected = 3, Failed, Closed }
    const int Gathered = 2;

    // rtcConfiguration and rtcDataChannelInit of rtc.h, 0.25
    [StructLayout(LayoutKind.Sequential)]
    struct Config
    {
        public byte** IceServers; public int IceServersCount; public byte* Proxy, Bind; public int Certificate; public byte* Pem, Key, Pass; public int Policy;
        public byte IceTcp, UdpMux, NoAuto, ForceMedia; public ushort PortBegin, PortEnd; public int Mtu, MaxMessage; public byte NoFingerprint;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ChannelInit { public byte Unordered, Unreliable; public uint LifeTime, Retransmits; public byte* Protocol; public byte Negotiated, ManualStream; public ushort Stream; }

    [DllImport(Lib)] static extern int rtcCreatePeerConnection(Config* config);
    [DllImport(Lib)] static extern int rtcDeletePeerConnection(int pc);
    [DllImport(Lib)] static extern void rtcSetUserPointer(int id, void* ptr);
    [DllImport(Lib)] static extern int rtcSetStateChangeCallback(int pc, delegate* unmanaged[Cdecl]<int, int, void*, void> cb);
    [DllImport(Lib)] static extern int rtcSetGatheringStateChangeCallback(int pc, delegate* unmanaged[Cdecl]<int, int, void*, void> cb);
    [DllImport(Lib)] static extern int rtcSetDataChannelCallback(int pc, delegate* unmanaged[Cdecl]<int, int, void*, void> cb);
    [DllImport(Lib)] static extern int rtcSetRemoteDescription(int pc, byte* sdp, byte* type);
    [DllImport(Lib)] static extern int rtcGetLocalDescription(int pc, byte* buffer, int size);
    [DllImport(Lib)] static extern int rtcCreateDataChannelEx(int pc, byte* label, ChannelInit* init);
    [DllImport(Lib)] static extern int rtcSendMessage(int id, byte* data, int size);
    [DllImport(Lib)] static extern int rtcReceiveMessage(int id, byte* buffer, int* size);
    [DllImport(Lib)] static extern byte rtcIsOpen(int id);
    [DllImport(Lib)] static extern byte rtcIsClosed(int id);
    [DllImport(Lib)] static extern int rtcGetSelectedCandidatePair(int pc, byte* local, int localSize, byte* remote, int remoteSize);

    /// <summary>Whether the library is there and loads. It isn't on a Mac yet, and not on a Windows without Microsoft's Visual C++ runtime.</summary>
    public static bool Works { get; } = NativeLibrary.TryLoad(Lib, typeof(RtcWire).Assembly, null, out _);

    readonly int _connection;
    volatile int _channel = -1;
    GCHandle _self;
    readonly SocketAddress _peer;
    volatile string? _says, _ended;
    byte[]? _tooLong;

    /// <summary>What the other end has to hear: the offer, or the answer to the one given. Null until the library knows all addresses of this computer, which takes 0.05 to 0.2 s.</summary>
    public string? Says => _says;
    public string? SaysNow => _says ?? (_self.IsAllocated ? Described(_connection) : null);
    public string? Pair
    {
        get
        {
            if (!_self.IsAllocated) return null;
            byte* here = stackalloc byte[512], there = stackalloc byte[512];
            if (rtcGetSelectedCandidatePair(_connection, here, 512, there, 512) < 0) return null;
            return $"{Meeting.Kind(Marshal.PtrToStringUTF8((nint)here) ?? "")}/{Meeting.Kind(Marshal.PtrToStringUTF8((nint)there) ?? "")}";
        }
    }
    public bool Open => _ended == null && _channel >= 0 && rtcIsOpen(_channel) != 0;
    /// <summary>Why it is over, or null. A peer that closes shows within 0.1 s, one that is gone without a word only after 10 to 30 s.</summary>
    public string? Ended => _ended ?? (_channel >= 0 && rtcIsClosed(_channel) != 0 ? _ended = "the channel is closed" : null);

    /// <summary>peer: the address that Receive names for everything that comes, which need not exist. offer: what the other end says, or null to offer.
    /// stun: servers that tell this computer its address in the internet, as "stun:stun.cloudflare.com:3478". Without any, only computers in the same network find each other.</summary>
    public RtcWire(SocketAddress peer, string? offer = null, params string[] stun)
    {
        _peer = peer;
        var servers = stun.Select(Marshal.StringToCoTaskMemUTF8).ToArray();
        try
        {
            fixed (nint* list = servers)
            {
                var config = new Config { IceServers = (byte**)list, IceServersCount = servers.Length, Mtu = Mtu };
                _connection = rtcCreatePeerConnection(&config);
            }
        }
        finally { foreach (var s in servers) Marshal.FreeCoTaskMem(s); }
        if (_connection < 0) throw new InvalidOperationException($"libdatachannel makes no connection: {_connection}");
        _self = GCHandle.Alloc(this);
        rtcSetUserPointer(_connection, (void*)GCHandle.ToIntPtr(_self));
        rtcSetStateChangeCallback(_connection, &Changed);
        rtcSetGatheringStateChangeCallback(_connection, &Gathers);
        rtcSetDataChannelCallback(_connection, &Channel);
        if (offer != null) Describe(offer, "offer\0"u8);
        else
        {
            var init = new ChannelInit { Unordered = 1, Unreliable = 1, Retransmits = 0 };
            fixed (byte* label = "city\0"u8) _channel = rtcCreateDataChannelEx(_connection, label, &init);
            if (_channel < 0) _ended = $"libdatachannel makes no channel: {_channel}";
        }
    }

    /// <summary>The answer to what this end offered.</summary>
    public void Hears(string answer) => Describe(answer, "answer\0"u8);

    void Describe(string text, ReadOnlySpan<byte> type)
    {
        fixed (byte* s = Encoding.UTF8.GetBytes(text + "\0"), t = type)
        {
            int said = rtcSetRemoteDescription(_connection, s, t);
            if (said < 0) _ended ??= $"libdatachannel takes no such {Encoding.UTF8.GetString(type[..^1])}: {said}";
        }
    }

    static RtcWire Of(void* ptr) => (RtcWire)GCHandle.FromIntPtr((nint)ptr).Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Changed(int connection, int state, void* ptr)
    {
        // Disconnected is left out: the library may find the other end again. Party.Silence decides long before it gives up
        if ((State)state is State.Failed or State.Closed) Of(ptr)._ended ??= (State)state == State.Failed ? "the connection failed" : "the connection is closed";
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Gathers(int connection, int state, void* ptr)
    {
        if (state != Gathered) return;
        if (Described(connection) is { } text) Of(ptr)._says = text;
        else Of(ptr)._ended ??= "libdatachannel has nothing to say";
    }

    /// <summary>The offer or answer of this end as far as it is. Null: none yet.</summary>
    static string? Described(int connection)
    {
        var text = new byte[16384];
        fixed (byte* t = text)
        {
            int n = rtcGetLocalDescription(connection, t, text.Length);
            return n > 0 ? Encoding.UTF8.GetString(text, 0, n - 1) : null;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Channel(int connection, int channel, void* ptr) => Of(ptr)._channel = channel;

    public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
    {
        if (!Open) return;
        fixed (byte* p = packet) rtcSendMessage(_channel, p, packet.Length);
    }

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        if (_channel < 0) return -1;
        int size = packet.Length, said;
        fixed (byte* p = packet) said = rtcReceiveMessage(_channel, p, &size);
        if (said == TooSmall)                                           // it stays the next one until somebody takes it
        {
            _tooLong ??= new byte[size = 262144];                       // the longest that the library takes
            fixed (byte* p = _tooLong) rtcReceiveMessage(_channel, p, &size);
            return 0;
        }
        if (said < 0) return said == NotAvailable ? -1 : 0;
        _peer.Buffer.Span[.._peer.Size].CopyTo(from.Buffer.Span);
        return Math.Abs(size);                                          // below 0: sent as text
    }

    public void Dispose()
    {
        if (!_self.IsAllocated) return;
        _ended ??= "closed here";
        rtcDeletePeerConnection(_connection);                           // waits for the callbacks that are running
        _self.Free();
    }
}
