using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Online;

/// <summary>
/// The networks of this computer, and who is at home in them. That goes by where a packet comes from, never by what it says.
/// The address of the default gateway is outside: some routers put their own there when they pass on a packet from the internet.
/// </summary>
public sealed class Home(IReadOnlyList<Home.Net> nets, IReadOnlyCollection<IPAddress> gateways)
{
    /// <summary>A network with the address of this computer in it. Routed: a gateway leads out of it.</summary>
    public readonly record struct Net(string Name, IPAddress Own, IPAddress Mask, bool Routed)
    {
        const uint Wide = 0xFF000000;                                   // some tunnels say that the whole internet is their network
        uint Bits => Number(Mask);
        /// <summary>The address that all in it hear. Null when there is nobody else.</summary>
        public IPAddress? All => Bits is < Wide or >= 0xFFFFFFFE ? null : Address(Number(Own) | ~Bits);
        /// <summary>
        /// The other addresses in it, the nearest numbers first, because a router gives them out in a row. Of a large network only the 256 around this computer.
        /// None in a network that isn't private, in one that a computer made up for itself (169.254), and where there is nobody else.
        /// </summary>
        public IEnumerable<IPAddress> Others()
        {
            uint own = Number(Own), rest = ~Math.Max(Bits, 0xFFFFFF00), first = own & ~rest, last = own | rest;
            if (All == null || !(own >> 24 == 10 || own >> 20 == 0xAC1 || own >> 16 == 0xC0A8)) yield break;
            for (uint d = 1; d < rest; d++)
            {
                if (own + d < last) yield return Address(own + d);
                if (own > first + d) yield return Address(own - d);
            }
        }
        internal bool Has(uint address) => Bits >= Wide && ((address ^ Number(Own)) & Bits) == 0;
        public override string ToString() => $"{Name.Replace(' ', '_')}={Own}/{uint.LeadingZeroCount(~Bits)}";
    }

    /// <summary>For as long as nothing is known of the networks: not even this computer is at home.</summary>
    public static readonly Home Nobody = new([], []);

    public IReadOnlyList<Net> Nets => nets;

    public bool Has(SocketAddress from)
    {
        if (this == Nobody || from.Family != AddressFamily.InterNetwork) return false;
        uint a = Number(from);
        if (gateways.Any(g => Number(g) == a)) return false;
        return a >> 24 is 127 or 10 || a >> 20 == 0xAC1 || a >> 16 is 0xC0A8 or 0xA9FE || nets.Any(n => n.Has(a));
    }

    /// <summary>Takes a moment, so not for the thread that draws.</summary>
    public static Home Read()
    {
        List<Net> nets = [];
        HashSet<IPAddress> gateways = [];
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var about = n.GetIPProperties();
            var ways = about.GatewayAddresses.Select(g => g.Address).Where(g => g.AddressFamily == AddressFamily.InterNetwork && !g.Equals(IPAddress.Any)).ToArray();
            gateways.UnionWith(ways);
            nets.AddRange(about.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => new Net(n.Name, a.Address, a.IPv4Mask, ways.Length > 0)));
        }
        return new(nets, gateways);
    }

    /// <summary>For the recording.</summary>
    public override string ToString() => $"networks={(nets.Count > 0 ? string.Join(',', nets) : "none")} gateways={(gateways.Count > 0 ? string.Join(',', gateways) : "none")}";

    static IPAddress Address(uint number) => new([(byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number]);
    static uint Number(IPAddress a) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(a.GetAddressBytes());
    static uint Number(SocketAddress a) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(a.Buffer.Span[4..]);             // after the family and the port
    /// <summary>Whatever their ports are.</summary>
    internal static bool SameComputer(SocketAddress a, SocketAddress b) => Number(a) == Number(b);
    public static string Text(SocketAddress a) => $"{Address(Number(a))}:{a.Buffer.Span[2] << 8 | a.Buffer.Span[3]}";
}

/// <summary>What somebody types to join a game: the address of a computer, or its name, and perhaps ":" and a port.</summary>
public static class HostAddress
{
    /// <summary>Null when it can't be one. At: null for a name that has to be looked up.</summary>
    public static (string Name, IPAddress? At, int Port)? Read(string typed, int usual)
    {
        var parts = typed.Trim().Split(':');
        int port = usual;
        if (parts.Length > 2 || parts.Length == 2 && (!parts[1].All(char.IsAsciiDigit) || !int.TryParse(parts[1], out port) || port is < 1 or > 65535)) return null;
        string name = parts[0];
        if (!name.All(c => char.IsAsciiDigit(c) || c == '.')) return Uri.CheckHostName(name) == UriHostNameType.Dns ? (name, null, port) : null;
        // not IPAddress.Parse, which takes 192.168.1 for 192.168.0.1
        var numbers = name.Split('.');
        var bytes = new byte[4];
        if (numbers.Length != 4) return null;
        for (int i = 0; i < 4; i++) if (numbers[i].Length > 3 || !byte.TryParse(numbers[i], out bytes[i])) return null;
        return bytes[0] is 0 or >= 224 ? null : (name, new(bytes), port);
    }
}
