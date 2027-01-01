namespace CityCelTest;

public static class PlayerPaints
{
    /// <summary>
    /// Of the car that somebody drives who joins, for each player, and of the player's arrow on the map. Chosen so that somebody who can't tell red from green still tells all six
    /// apart: they differ in how bright they are and in how blue, not only between red and green. Pink, orange, green and lime are left out for that: to such eyes pink is teal, and
    /// the others are red or yellow. Tests/OnlineTests.cs measures it.
    /// </summary>
    public static readonly string[] All = ["red", "teal", "yellow", "blue", "white", "black"];
}
