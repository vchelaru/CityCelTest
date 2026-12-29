using CarPhysics;

namespace CityCelTest;

/// <summary>The cars to choose from: every file in cars/.</summary>
public sealed partial class CityGame
{
    readonly List<(string File, CarValues Values)> _cars = new();
    int _driven;                             // which of them

    CarValues[] AllCars => _cars.Select(c => c.Values).ToArray();

    /// <summary>All of them. Returns the one with this name, which is driven from now on.</summary>
    CarValues LoadCars(string name)
    {
        _cars.Clear();
        foreach (var f in CityFiles.Cars()) _cars.Add((f, Load(f, CarValues.Parse) ?? throw new FormatException(_problem)));
        _driven = _cars.FindIndex(c => c.File == $"cars/{name}.txt");
        if (_driven < 0) throw new FormatException($"there is no cars/{name}.txt");
        return _cars[_driven].Values;
    }

    /// <summary>With a mistake in its file a car stays as it is.</summary>
    void LoadCarsAgain()
    {
        for (int i = 0; i < _cars.Count; i++) _cars[i] = (_cars[i].File, Load(_cars[i].File, CarValues.Parse) ?? _cars[i].Values);
        _dashboard.Build(_car.Values = _cars[_driven].Values);
    }
}
