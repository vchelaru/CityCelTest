using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Buffers.Binary;
using Rtc;

// spike a|b offer|answer DIR [--stun] [--seconds N] [--size N] [--die] [--mtu N]
if (args[0] == "relay") return Relay.Run(args[1], args);
string lib = args[0], role = args[1], dir = args[2];
TimeBeginPeriod(1);
new Thread(() => { Thread.Sleep((Arg("--seconds", 60) + 75) * 1000); Console.WriteLine("watchdog: took too long"); Environment.Exit(3); }) { IsBackground = true }.Start();
bool stun = args.Contains("--stun"), die = args.Contains("--die"), relayed = args.Contains("--relayed");
int Arg(string name, int or) { int i = Array.IndexOf(args, name); return i < 0 ? or : int.Parse(args[i + 1]); }
int seconds = Arg("--seconds", 60), size = Arg("--size", 1200);
NativeWire.Mtu = Arg("--mtu", 0); NativeWire.Most = SipWire.Most = Arg("--most", 0);
string[] servers = stun ? ["stun:stun.cloudflare.com:3478", "stun:stun.l.google.com:19302"] : [];
var peer = new IPEndPoint(IPAddress.Parse("10.255.0.1"), 1).Serialize();
void Say(string s) => Console.WriteLine($"[{lib} {role}] {s}");

int threadsBefore = Process.GetCurrentProcess().Threads.Count;
var clock = Stopwatch.StartNew();
string offerFile = Path.Combine(dir, "offer.txt"), answerFile = Path.Combine(dir, "answer.txt");
string offerRead = relayed ? Path.Combine(dir, "offer.relayed.txt") : offerFile, answerRead = relayed ? Path.Combine(dir, "answer.relayed.txt") : answerFile;
string Wait(string file) { while (!File.Exists(file)) Thread.Sleep(5); Thread.Sleep(20); return File.ReadAllText(file); }
void Put(string file, string text) { File.WriteAllText(file + ".tmp", text); File.Move(file + ".tmp", file); }
IRtc Make(string? offer) => lib == "a" ? new NativeWire(offer, peer, servers) : new SipWire(offer, peer, servers);
string Said(IRtc w) { while (w.Says == null && w.Ended == null) Thread.Sleep(2); return w.Says ?? throw new Exception("ended: " + w.Ended); }

IRtc wire;
long exchanged;
if (role == "offer")
{
    wire = Make(null);
    var offer = Said(wire);
    Say($"gathered in {clock.ElapsedMilliseconds} ms, offer {offer.Length} chars, candidates: {string.Join(" | ", offer.Split('\n').Where(l => l.StartsWith("a=candidate")).Select(l => l.Trim()))}");
    Say("sctp lines: " + string.Join(" | ", offer.Split('\n').Where(l => l.Contains("sctp") || l.Contains("max-message")).Select(l => l.Trim())));
    Put(offerFile, offer);
    var answer = Wait(answerRead);
    exchanged = clock.ElapsedMilliseconds;
    wire.Hears(answer);
}
else
{
    var offer = Wait(offerRead);
    clock.Restart();
    wire = Make(offer);
    var answer = Said(wire);
    Say($"gathered in {clock.ElapsedMilliseconds} ms, answer {answer.Length} chars");
    Put(answerFile, answer);
    exchanged = clock.ElapsedMilliseconds;
}
while (!wire.Open && wire.Ended == null && clock.ElapsedMilliseconds < 40000) Thread.Sleep(1);
if (!wire.Open) { Say($"NOT OPEN after {clock.ElapsedMilliseconds} ms: {wire.Ended}"); return 1; }
Say($"open {clock.ElapsedMilliseconds - exchanged} ms after the exchange, {clock.ElapsedMilliseconds} ms after start. threads {threadsBefore} -> {Process.GetCurrentProcess().Threads.Count}");

var from = new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork);
var inBytes = new byte[300000];
var outBytes = new byte[300000];

// sizes: which arrive whole. kind 2, then the size
int[] sizes = [1200, 1201, 1500, 4000, 16000, 65535, 65536, 262144];
var whole = new HashSet<int>();
if (!args.Contains("--noprobe")) foreach (int s in sizes)
{
    outBytes[0] = 2; BinaryPrimitives.WriteInt32LittleEndian(outBytes.AsSpan(1), s);
    for (int i = 5; i < s; i++) outBytes[i] = (byte)(i * 7 + s);
    wire.Send(outBytes.AsSpan(0, s), peer);
    if (wire is NativeWire n && n.LastSend < 0) Say($"size {s}: send says {n.LastSend}");
    if (wire.Ended != null) { Say($"size {s}: ended the wire: {wire.Ended}"); return 1; }
}

long sent = 0, got = 0, wrong = 0, late = 0, twice = 0;
long highest = -1; int over50 = 0, over200 = 0, over500 = 0;
var seen = new HashSet<uint>();
double[] sum = new double[seconds / 10 + 2], worst = new double[seconds / 10 + 2];
long[] count = new long[seconds / 10 + 2];
long udpBefore = IPGlobalProperties.GetIPGlobalProperties().GetUdpIPv4Statistics().DatagramsSent;
var run = Stopwatch.StartNew();
double next = 0;
long endedSeenAt = -1;
bool peerDone = false;
while (run.Elapsed.TotalSeconds < seconds + (role == "answer" ? 30 : 0))
{
    double now = run.Elapsed.TotalSeconds;
    int n;
    while ((n = wire.Receive(inBytes, from)) >= 0)
    {
        if (n == 0) { wrong++; continue; }
        if (inBytes[0] == 2)
        {
            int s = BinaryPrimitives.ReadInt32LittleEndian(inBytes.AsSpan(1));
            bool ok = n == s;
            for (int i = 5; ok && i < s; i++) ok = inBytes[i] == (byte)(i * 7 + s);
            if (ok) whole.Add(s); else Say($"size {s} arrived as {n} bytes, broken");
            continue;
        }
        if (inBytes[0] == 3) { peerDone = true; continue; }
        uint seq = BinaryPrimitives.ReadUInt32LittleEndian(inBytes.AsSpan(1));
        long stamp = BinaryPrimitives.ReadInt64LittleEndian(inBytes.AsSpan(5));
        bool ok2 = n == size && from.Equals(peer);
        for (int i = 13; ok2 && i < n; i += 97) ok2 = inBytes[i] == (byte)(i + seq);
        if (!ok2) { wrong++; continue; }
        if (!seen.Add(seq)) { twice++; continue; }
        got++;
        if (seq < highest) late++; else highest = seq;
        double delay = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        int w = (int)(now / 10);
        if (delay > 50) over50++; if (delay > 200) over200++; if (delay > 500) over500++; sum[w] += delay; count[w]++; worst[w] = Math.Max(worst[w], delay);
    }
    if (now >= next && now < seconds)
    {
        next += 1 / 30.0;
        outBytes[0] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(outBytes.AsSpan(1), (uint)sent);
        BinaryPrimitives.WriteInt64LittleEndian(outBytes.AsSpan(5), Stopwatch.GetTimestamp());
        for (int i = 13; i < size; i += 97) outBytes[i] = (byte)(i + sent);
        wire.Send(outBytes.AsSpan(0, size), peer);
        sent++;
    }
    if (role == "offer" && now >= seconds) break;
    if (wire.Ended != null && endedSeenAt < 0) { endedSeenAt = run.ElapsedMilliseconds; Say($"ended at {endedSeenAt} ms of the run: {wire.Ended}"); }
    if (role == "answer" && wire.Ended != null && now >= seconds) break;
    Thread.Sleep(1);
}
long udp = IPGlobalProperties.GetIPGlobalProperties().GetUdpIPv4Statistics().DatagramsSent - udpBefore;
Say($"sizes that arrived whole: {string.Join(",", whole.Order())}");
Say($"sent {sent} of {size} bytes, got {got}, highest seq {highest}, lost {highest + 1 - got}, late {late}, twice {twice}, wrong {wrong}, not sent {NativeWire.Dropped + SipWire.Dropped}. delays over 50/200/500 ms: {over50}/{over200}/{over500}. UDP datagrams sent by the whole PC meanwhile: {udp}");
for (int w = 0; w < count.Length; w++) if (count[w] > 0) Say($"  s {w * 10,3}-{w * 10 + 10,3}: {count[w]} packets, delay mean {sum[w] / count[w]:0.00} ms, worst {worst[w]:0.00} ms");
Say($"threads now {Process.GetCurrentProcess().Threads.Count}, memory {GC.GetTotalMemory(false) / 1024} KB managed, {Process.GetCurrentProcess().WorkingSet64 / 1048576} MB working set");
if (role == "offer")
{
    if (die) { Say("dying without a word"); Console.Out.Flush(); Process.GetCurrentProcess().Kill(); }
    var t = Stopwatch.StartNew();
    wire.Dispose();
    Say($"disposed in {t.ElapsedMilliseconds} ms");
}
else
{
    Say(endedSeenAt < 0 ? $"the peer stopped sending and 30 s later the wire still says open: {wire.Open}" : $"saw the end {endedSeenAt - seconds * 1000} ms after the last second: {wire.Ended}");
    var t = Stopwatch.StartNew();
    wire.Dispose();
    Say($"disposed in {t.ElapsedMilliseconds} ms");
}
return 0;

[System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] static extern uint TimeBeginPeriod(uint ms);

/// <summary>Stands between the two: each gets the other's candidate replaced by a port of this, which counts, loses and cuts.</summary>
static class Relay
{
    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] static extern uint TimeBeginPeriod(uint ms);
    public static int Run(string dir, string[] args)
    {
        int Arg(string name, int or) { int i = Array.IndexOf(args, name); return i < 0 ? or : int.Parse(args[i + 1]); }
        int lose = Arg("--lose", 0), cut = Arg("--cut", int.MaxValue), after = Arg("--after", 3), lag = Arg("--lag", 0), burst = Arg("--burst", 0), each = Arg("--each", 5);
        string Wait(string file) { while (!File.Exists(file)) Thread.Sleep(5); Thread.Sleep(20); return File.ReadAllText(file); }
        void Put(string file, string text) { File.WriteAllText(file + ".tmp", text); File.Move(file + ".tmp", file); }
        // forOffer: what the answerer takes for the offerer. forAnswer: what the offerer takes for the answerer
        System.Net.Sockets.Socket Bound(IPAddress at) { var s = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp); s.Bind(new IPEndPoint(at, 0)); return s; }
        (string Sdp, IPEndPoint Real) Swap(string sdp, System.Net.Sockets.Socket socket)
        {
            IPEndPoint? real = null;
            var lines = new List<string>();
            foreach (var line in sdp.Split('\n'))
            {
                if (!line.StartsWith("a=candidate")) { lines.Add(line); continue; }
                var p = line.Split(' ');
                if (p[4].StartsWith("192.168.1.") && p[7].Trim() == "host" && real == null)
                {
                    real = new IPEndPoint(IPAddress.Parse(p[4]), int.Parse(p[5]));
                    p[5] = ((IPEndPoint)socket.LocalEndPoint!).Port.ToString();
                    lines.Add(string.Join(' ', p));
                }
            }
            return (string.Join('\n', lines), real ?? throw new Exception("no candidate"));
        }
        new Thread(() => { Thread.Sleep(200000); Environment.Exit(3); }) { IsBackground = true }.Start();
        var lan = IPAddress.Parse("192.168.1.130");
        var forOffer = Bound(lan); var forAnswer = Bound(lan);
        var (offer, offerer) = Swap(Wait(Path.Combine(dir, "offer.txt")), forOffer);
        Put(Path.Combine(dir, "offer.relayed.txt"), offer);
        var (answer, answerer) = Swap(Wait(Path.Combine(dir, "answer.txt")), forAnswer);
        Put(Path.Combine(dir, "answer.relayed.txt"), answer);
        TimeBeginPeriod(1);
        var clock = Stopwatch.StartNew();
        var luck = new Random(5);
        string[] names = ["answerer->offerer", "offerer->answerer"];
        long[] count = new long[2], bytes = new long[2], largest = new long[2], big = new long[2], dropped = new long[2];
        var sizes = new[] { new SortedDictionary<int, int>(), new SortedDictionary<int, int>() };
        void Pump(int which, System.Net.Sockets.Socket from, System.Net.Sockets.Socket outOf, IPEndPoint to)
        {
            var buffer = new byte[70000];
            var waits = new System.Collections.Concurrent.ConcurrentQueue<(long At, byte[] Bytes)>();
            if (lag > 0) new Thread(() => { while (true) { while (waits.TryPeek(out var w) && w.At <= clock.ElapsedMilliseconds) { waits.TryDequeue(out w); outOf.SendTo(w.Bytes, to); } Thread.Sleep(1); } }) { IsBackground = true }.Start();
            EndPoint any = new IPEndPoint(IPAddress.Any, 0);
            while (true)
            {
                int n;
                try { n = from.ReceiveFrom(buffer, ref any); } catch { return; }
                double t = clock.Elapsed.TotalSeconds;
                count[which]++; bytes[which] += n; largest[which] = Math.Max(largest[which], n); if (n > 1000) big[which]++;
                lock (sizes) { int bucket = n / 100 * 100; sizes[which][bucket] = sizes[which].GetValueOrDefault(bucket) + 1; }
                bool gap = burst > 0 && t >= after && t % each < burst / 1000.0;
                bool lost; lock (luck) lost = t >= after && luck.Next(100) < lose;
                if (t >= cut || lost || gap) { dropped[which]++; continue; }
                if (lag > 0) waits.Enqueue((clock.ElapsedMilliseconds + lag, buffer[..n])); else outOf.SendTo(buffer, 0, n, System.Net.Sockets.SocketFlags.None, to);
            }
        }
        new Thread(() => Pump(0, forOffer, forAnswer, offerer)) { IsBackground = true }.Start();
        new Thread(() => Pump(1, forAnswer, forOffer, answerer)) { IsBackground = true }.Start();
        while (!File.Exists(Path.Combine(dir, "stop"))) Thread.Sleep(50);
        for (int i = 0; i < 2; i++) Console.WriteLine($"[relay] {names[i]}: {count[i]} datagrams, {bytes[i]} bytes, largest {largest[i]}, over 1000 bytes {big[i]}, dropped {dropped[i]}; by size {string.Join(" ", sizes[i].Select(s => $"{s.Key}+:{s.Value}"))}");
        return 0;
    }
}
