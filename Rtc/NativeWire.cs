using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Online;

namespace Rtc;

public sealed unsafe class NativeWire : IRtc
{
    const string Lib = "datachannel";
    [StructLayout(LayoutKind.Sequential)]
    struct Config
    {
        public byte** IceServers; public int IceServersCount; public byte* Proxy, Bind; public int Certificate; public byte* Pem, Key, Pass; public int Policy;
        public byte IceTcp, UdpMux, NoAuto, ForceMedia; public ushort PortBegin, PortEnd; public int Mtu, MaxMessage; public byte NoFingerprint;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ChannelInit { public byte Unordered, Unreliable; public uint LifeTime, Retransmits; public byte* Protocol; public byte Negotiated, ManualStream; public ushort Stream; }

    [DllImport(Lib)] static extern int rtcCreatePeerConnection(Config* config);
    [DllImport(Lib)] static extern int rtcClosePeerConnection(int pc);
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
    [DllImport(Lib)] static extern void rtcInitLogger(int level, void* cb);

    readonly int _pc;
    volatile int _channel = -1;
    GCHandle _self;
    readonly SocketAddress _peer;
    volatile string? _says, _ended;
    public static int Mtu, Most, Dropped;
    [DllImport(Lib)] static extern int rtcGetBufferedAmount(int id);

    public string? Says => _says;
    public bool Open => _ended == null && _channel >= 0 && rtcIsOpen(_channel) != 0;
    public string? Ended => _ended ?? (_channel >= 0 && rtcIsClosed(_channel) != 0 && _opened ? _ended = "channel closed" : null);
    volatile bool _opened;

    public NativeWire(string? offer, SocketAddress peer, params string[] stun)
    {
        _peer = peer;
        var servers = stun.Select(s => Marshal.StringToCoTaskMemUTF8(s)).ToArray();
        fixed (nint* list = servers)
        {
            var config = new Config { IceServers = (byte**)list, IceServersCount = servers.Length, Mtu = Mtu };
            _pc = rtcCreatePeerConnection(&config);
        }
        foreach (var s in servers) Marshal.FreeCoTaskMem(s);
        if (_pc < 0) throw new InvalidOperationException("rtcCreatePeerConnection " + _pc);
        _self = GCHandle.Alloc(this);
        rtcSetUserPointer(_pc, (void*)GCHandle.ToIntPtr(_self));
        rtcSetStateChangeCallback(_pc, &State);
        rtcSetGatheringStateChangeCallback(_pc, &Gathering);
        rtcSetDataChannelCallback(_pc, &Channel);
        if (offer == null)
        {
            var init = new ChannelInit { Unordered = 1, Unreliable = 1, Retransmits = 0 };
            fixed (byte* label = "city\0"u8) _channel = rtcCreateDataChannelEx(_pc, label, &init);
            if (_channel < 0) throw new InvalidOperationException("rtcCreateDataChannelEx " + _channel);
        }
        else Describe(offer, "offer\0"u8);
    }

    void Describe(string sdp, ReadOnlySpan<byte> type)
    {
        var bytes = Encoding.UTF8.GetBytes(sdp + "\0");
        fixed (byte* s = bytes, t = type)
        {
            int r = rtcSetRemoteDescription(_pc, s, t);
            if (r < 0) _ended ??= "rtcSetRemoteDescription " + r;
        }
    }

    public void Hears(string answer) => Describe(answer, "answer\0"u8);

    static NativeWire Of(void* ptr) => (NativeWire)GCHandle.FromIntPtr((nint)ptr).Target!;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void State(int pc, int state, void* ptr)
    {
        if (state >= 3) Of(ptr)._ended ??= state switch { 3 => "disconnected", 4 => "failed", _ => "closed" };
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Gathering(int pc, int state, void* ptr)
    {
        if (state != 2) return;
        var buffer = new byte[16384];
        fixed (byte* b = buffer)
        {
            int n = rtcGetLocalDescription(pc, b, buffer.Length);
            var wire = Of(ptr);
            if (n > 0) wire._says = Encoding.UTF8.GetString(buffer, 0, n - 1); else wire._ended ??= "rtcGetLocalDescription " + n;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Channel(int pc, int channel, void* ptr) => Of(ptr)._channel = channel;

    public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
    {
        if (!Open) return;
        _opened = true;
        if (Most > 0 && rtcGetBufferedAmount(_channel) > Most) { Dropped++; return; }
        fixed (byte* p = packet) LastSend = rtcSendMessage(_channel, p, packet.Length);
    }
    public int LastSend;

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        if (_channel < 0) return -1;
        int size = packet.Length;
        int r;
        fixed (byte* p = packet) r = rtcReceiveMessage(_channel, p, &size);
        if (r == -3) return -1;
        if (r < 0) return 0;
        _opened = true;
        _peer.Buffer.Span[.._peer.Size].CopyTo(from.Buffer.Span);
        return Math.Abs(size);
    }

    public void Dispose()
    {
        _ended ??= "disposed";
        rtcClosePeerConnection(_pc);
        rtcDeletePeerConnection(_pc);
        if (_self.IsAllocated) _self.Free();
    }
}
