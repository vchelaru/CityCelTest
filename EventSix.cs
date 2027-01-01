namespace CityCelTest;

/// <summary>
/// So many players a round can tell of, until its message holds six: it names who knocked somebody out in two bits, and a player with a higher number doesn't fit there.
/// TODO: gone with the race branch's event messages, and EventTests.A_round_waits_for_its_message_while_a_fourth_player_is_there with it.
/// </summary>
public static class EventSix
{
    public const int RoundHolds = 3;

    /// <summary>Why no event begins now, as a sentence for the player. Null: one can. numbers: of the players who are there.</summary>
    public static string? Waits(IEnumerable<int> numbers, string name) =>
        numbers.Any(n => n >= RoundHolds) ? $"The {name.ToLowerInvariant()} takes {RoundHolds} players until the next update. With more in the game it can't begin." : null;
}
