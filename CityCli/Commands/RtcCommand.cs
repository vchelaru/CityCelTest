using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Text;
using Online;
using Rtc;

namespace CityCli.Commands;

/// <summary>Tries the channel that games over the internet go through (Rtc/RtcWire.cs) between two copies of this command, with a person carrying the offer and the answer.</summary>
static class RtcCommand
{
    const int Bytes = 1200;                                             // the longest packet of a game, Link.Packet
    static readonly string[] Stun = ["stun:stun.cloudflare.com:3478", "stun:stun.l.google.com:19302"];

    public static (string, int) Run(string[] argv) => Run(argv, Console.ReadLine, Cli.Early ?? Console.WriteLine);

    /// <summary>read: the next line that somebody pastes. tell: what has to be seen before the end.</summary>
    internal static (string, int) Run(string[] argv, Func<string?> read, Action<string> tell)
    {
        var args = new Arguments("rtc", argv, 1, 1, "seconds", "stun?");
        bool offers = args.Positional[0] == "offer";
        if (!offers && args.Positional[0] != "answer") throw args.Wrong($"'{args.Positional[0]}' is neither offer nor answer");
        if (!double.TryParse(args.Get("seconds") ?? "60", System.Globalization.CultureInfo.InvariantCulture, out double seconds) || seconds is not (> 0 and <= 3600)) throw args.Wrong("--seconds is a number from 0 to 3600");
        var stun = args.Get("stun") != null ? Stun : [];
        var peer = new IPEndPoint(IPAddress.Parse("10.255.0.1"), 1).Serialize();

        string Pasted(string what)
        {
            tell($"Paste the {what} of the other copy, as one line:");
            try { return Encoding.UTF8.GetString(Convert.FromBase64String((read() ?? "").Trim())); }
            catch (FormatException) { throw new CliError($"that is no {what}: it is the one long line that the other copy printed"); }
        }
        string? offer = offers ? null : Pasted("offer");
        var clock = Stopwatch.StartNew();
        using var wire = new RtcWire(peer, offer, stun);
        while (wire.Says == null && wire.Ended == null && clock.Elapsed.TotalSeconds < 30) Thread.Sleep(5);
        if (wire.Says is not { } says) return ($"no {(offers ? "offer" : "answer")} after {clock.Elapsed.TotalSeconds:0.0} s: {wire.Ended ?? "the library doesn't find this computer's addresses"}", 1);
        var text = new List<string> { $"knew its addresses after {clock.ElapsedMilliseconds} ms: {string.Join(", ", says.Split('\n').Where(l => l.StartsWith("a=candidate")).GroupBy(l => l.Trim().Split(' ')[7]).Select(g => $"{g.Count()} {g.Key}"))}" };
        tell($"The {(offers ? "offer" : "answer")}, for \"citycli rtc {(offers ? "answer\" at the other copy" : "offer\", which waits for it")}:\n{Convert.ToBase64String(Encoding.UTF8.GetBytes(says))}");
        if (offers) wire.Hears(Pasted("answer"));

        clock.Restart();
        while (!wire.Open && wire.Ended == null && clock.Elapsed.TotalSeconds < 30) Thread.Sleep(1);
        if (!wire.Open) return (string.Join("\n", [.. text, $"no channel after {clock.Elapsed.TotalSeconds:0.0} s: {wire.Ended ?? "the two find no way to each other"}"]), 1);
        text.Add($"the channel was open {clock.ElapsedMilliseconds} ms after the {(offers ? "answer came" : "answer was printed")}");
        tell($"The channel is open. {Bytes} bytes go each way {1 / Party.Every:0} times a second, for {seconds:0.#} s.");

        byte[] sends = new byte[Bytes], came = new byte[2048];
        var from = new SocketAddress(System.Net.Sockets.AddressFamily.InterNetwork);
        int sent = 0, got = 0, wrong = 0, late = 0;
        long highest = -1;
        double last = double.NaN, gap = 0;
        clock.Restart();
        for (double now = 0; now < seconds + .3 && wire.Ended == null; now = clock.Elapsed.TotalSeconds)     // a little more, for what the other still sends
        {
            for (int n; (n = wire.Receive(came, from)) >= 0;)
            {
                uint number = BinaryPrimitives.ReadUInt32LittleEndian(came);
                if (n != Bytes || came[n - 1] != (byte)number) { wrong++; continue; }
                got++;
                if (number < highest) late++;
                highest = Math.Max(highest, number);
                if (now - last > gap) gap = now - last;
                last = now;
            }
            if (now < seconds && now >= sent * Party.Every)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(sends, (uint)sent);
                sends[^1] = (byte)sent++;
                wire.Send(sends, peer);
            }
            Thread.Sleep(1);
        }
        long lost = highest + 1 - got;
        text.Add($"sent {sent} packets of {Bytes} bytes. Of the other's {highest + 1}, {got} came whole, {lost} got lost, {late} came after a later one, {wrong} were wrong.");
        text.Add($"the longest time without one was {gap * 1000:0} ms.{(wire.Ended is { } why ? $" It ended by itself: {why}." : "")}");
        return (string.Join("\n", text), got == 0 || wrong > 0 ? 1 : 0);
    }
}
