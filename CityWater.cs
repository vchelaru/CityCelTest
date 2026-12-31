using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

public sealed partial class CityGame
{
    /// <summary>The roads as after a long time of the rain of now.</summary>
    internal void SoakRoads()
    {
        _effects.Water.Rain = _rain.Falls;
        _effects.Water.Settle();
    }

    /// <summary>The water that the tires leave and throw up has the color of the drops, and is brighter at night, where the road is dark.</summary>
    void ShowWater()
    {
        if (_effects.Water.Wet <= 0) return;
        var c = Gray(Daylight.Look.Apply(_day.Look.Light, _cloudPlan!.Rain.Color), _cloudPlan.Rain.Gray);
        float bright = c.X * .299f + c.Y * .587f + c.Z * .114f;
        _effectBuffers.WaterColor = Flat3.Min(c * (1 + .5f * Math.Clamp(1 - bright / .5f, 0, 1)), Flat3.One);
    }
}
