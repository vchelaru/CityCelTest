namespace CityCelTest;

/// <summary>What the player has bought in the shop for mods, each for one car. As the looks of PaintJobs it lasts until the game is closed.</summary>
public sealed class Mods(Purse purse)
{
    /// <summary>By the names that shops.txt has, in the order of the shop, with what it says about them.</summary>
    public static readonly (string Id, string Name, string About)[] All = [(RamBar, "Ram bar", "Ram other cars with your front: no damage. Walls still hurt")];
    public const string RamBar = "ram_bar";

    readonly HashSet<(string Car, string Mod)> _bought = [];

    public bool Owns(string car, string mod) => _bought.Contains((car, mod));

    /// <summary>False: there is too little money, or the car has it, and nothing has changed.</summary>
    public bool Buy(string car, string mod, int price)
    {
        if (Owns(car, mod) || !purse.Pay(price)) return false;
        return _bought.Add((car, mod));
    }
}
