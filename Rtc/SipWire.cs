using System.Collections.Concurrent;
using System.Net;
using Online;
using SIPSorcery.Net;

namespace Rtc;

public sealed class SipWire : IRtc
{
    readonly RTCPeerConnection _pc;
    RTCDataChannel? _channel;
    readonly ConcurrentQueue<byte[]> _came = new();
    readonly SocketAddress _peer;
    volatile string? _says, _ended;
    volatile bool _open;

    public static int Most; public static int Dropped;
    public string? Says => _says;
    public bool Open => _open && _ended == null;
    public string? Ended => _ended;

    public SipWire(string? offer, SocketAddress peer, params string[] stun)
    {
        _peer = peer;
        _pc = new RTCPeerConnection(new RTCConfiguration { iceServers = [.. stun.Select(s => new RTCIceServer { urls = s })] });
        _pc.onconnectionstatechange += s => { if (s is RTCPeerConnectionState.failed or RTCPeerConnectionState.closed or RTCPeerConnectionState.disconnected) _ended ??= s.ToString(); };
        _pc.ondatachannel += Takes;
        _ = Task.Run(() => Begins(offer)).ContinueWith(t => { if (t.Exception != null) _ended ??= t.Exception.InnerException!.ToString(); });
    }

    void Takes(RTCDataChannel channel)
    {
        channel.onmessage += (_, _, bytes) => _came.Enqueue(bytes);
        channel.onclose += () => _ended ??= "channel closed";
        channel.onerror += e => _ended ??= e;
        channel.onopen += () => _open = true;
        _channel = channel;
        if (channel.readyState == RTCDataChannelState.open) _open = true;
    }

    async Task Begins(string? offer)
    {
        if (offer == null)
        {
            Takes(await _pc.createDataChannel("city", new RTCDataChannelInit { ordered = false, maxRetransmits = 0 }));
            await Gathered();
            var made = _pc.createOffer();
            await _pc.setLocalDescription(made);
            _says = _pc.localDescription.sdp.ToString();
        }
        else
        {
            var set = _pc.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.offer, sdp = offer });
            if (set != SetDescriptionResultEnum.OK) throw new InvalidOperationException("offer: " + set);
            await Gathered();
            var made = _pc.createAnswer();
            await _pc.setLocalDescription(made);
            _says = _pc.localDescription.sdp.ToString();
        }
    }

    async Task Gathered()
    {
        for (int i = 0; i < 1000 && _pc.iceGatheringState != RTCIceGatheringState.complete; i++) await Task.Delay(10);
    }

    public void Hears(string answer)
    {
        var set = _pc.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.answer, sdp = answer });
        if (set != SetDescriptionResultEnum.OK) _ended ??= "answer: " + set;
    }

    public void Send(ReadOnlySpan<byte> packet, SocketAddress to)
    {
        if (!Open) return;
        if (Most > 0 && (long)_channel!.bufferedAmount > Most) { Dropped++; return; }
        try { _channel!.send(packet.ToArray()); }
        catch (Exception e) { _ended ??= e.Message; }
    }

    public int Receive(Span<byte> packet, SocketAddress from)
    {
        if (!_came.TryDequeue(out var bytes)) return -1;
        if (bytes.Length > packet.Length) return 0;
        bytes.CopyTo(packet);
        _peer.Buffer.Span[.._peer.Size].CopyTo(from.Buffer.Span);
        return bytes.Length;
    }

    public void Dispose() { _ended ??= "disposed"; _pc.Close("bye"); _pc.Dispose(); }
}
