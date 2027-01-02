using Online;

namespace CityCelTest;

/// <summary>The words about the games that a Search finds.</summary>
public static class NearbyGames
{
    public static string Title(FoundGame g) => $"{g.Name}'s game, {g.Players} of {g.Most} players";

    /// <summary>Null when one can join.</summary>
    public static string? Reason(FoundGame g) => Reason(g, Built.Here);

    /// <summary>here: the build of this game.</summary>
    public static string? Reason(FoundGame g, Build here) => g.Not switch
    {
        Why.None => null,
        Why.Full => "full",
        _ when Alike(here, Same.Version, g.Built, g.Version, g.Not == Why.Files) => "another world",
        _ => Older(here, Same.Version, g.Built, g.Version, g.Not == Why.Files) switch { < 0 => "yours is older", > 0 => "host's is older", _ => "another version" },
    };

    /// <summary>
    /// Why this game and a host's don't play together, when it is the version or the world: both versions as the line of Built, then which one is old and what to do.
    /// The network version decides that when the games refuse each other because of it, or else the time of the commit, and a host that sends no build is from before builds were sent. host: null for such a one. world: the files of the world differ, and not the network version.
    /// </summary>
    public static string[] Differ(Build here, int net, Build? host, int hostNet, bool world) =>
        Alike(here, net, host, hostNet, world) ? ["Same version, but the city or land files differ. Make them the same on both computers."] :
        [$"Your version: {Built.Says(here, net)}", $"Host version: {Built.Says(host, hostNet)}", Older(here, net, host, hostNet, world) switch
        {
            < 0 => "Yours is older. Update this computer.",
            > 0 => "The host's is older. Update the host.",
            _ => "They differ, but which is older can't be told. Update both.",
        }];

    static bool Alike(Build here, int net, Build? host, int hostNet, bool world) => world && host == here && hostNet == net && here.Commit != 0;

    /// <summary>Below 0: this game is the older one. Above: the host's. 0: it can't be told.</summary>
    static int Older(Build here, int net, Build? host, int hostNet, bool world) => !world && net != hostNet ? net.CompareTo(hostNet) : host is not { } h ? 1 : here.Time == 0 || h.Time == 0 ? 0 : here.Time.CompareTo(h.Time);

    /// <summary>Over the list.</summary>
    public static string Says(bool looking, bool any, bool mac) => any ? "Games on your home network:" : looking ? "Looking for games on your home network..."
        : "No game found yet. Is the other computer hosting? Is it on the same Wi-Fi?" + (mac ? " macOS asks once whether this app may find devices on the local network. That has to be allowed." : "");
}
