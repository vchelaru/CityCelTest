using Online;

namespace CityCelTest;

/// <summary>The words about the games that a Search finds.</summary>
public static class NearbyGames
{
    public static string Title(FoundGame g) => $"{g.Name}'s game, {g.Players} of {g.Most} players";

    /// <summary>Null when one can join.</summary>
    public static string? Reason(FoundGame g) => g.Not switch
    {
        Why.None => null,
        Why.Full => "full",
        Why.Version => "another version of the game",
        _ => "another version of the city",
    };

    /// <summary>Over the list.</summary>
    public static string Says(bool looking, bool any, bool mac) => any ? "Games on your home network:" : looking ? "Looking for games on your home network..."
        : "No game found yet. Is the other computer hosting? Is it on the same Wi-Fi?" + (mac ? " macOS asks once whether this app may find devices on the local network. That has to be allowed." : "");
}
