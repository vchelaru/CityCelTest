namespace CarPhysics;

/// <summary>The gas in one car. How much fits in and how fast it goes is in the car's file.</summary>
public sealed class Tank(double liters)
{
    // a step at idle takes millionths of a liter, which a float would lose in a full tank
    public double Liters = liters;

    public bool Dry => Liters <= 0;

    const float Kmh = 1 / 3.6f, Town = 60 * Kmh;
    const float Hurry = .5f;                            // how much more the same pull costs at the top speed than in town
    const float Least = 3;                              // m/s: an engine that pulls at a standstill, as against a wall, uses as much as at this speed

    /// <summary>
    /// Liters per second. pull: of the engine, m/s2. It costs as much as it does, and more when the car is fast. TankLasts counts for a drive through
    /// town, where the engine pulls against its own braking and the air: how much on average, FuelTests measures for every car.
    /// </summary>
    public static double Use(CarValues v, float pull, float speed)
    {
        float air = Math.Min(55 / v.AirSpeed, 1), usual = 1.4f * v.Coasting + .48f * v.AirDrag * air * air;
        speed = MathF.Abs(speed);
        float hurry = 1 + Hurry * Math.Clamp((speed - Town) / Math.Max(v.TopSpeed * Kmh - Town, 1), 0, 1);
        return v.IdleUse / 60 + v.Tank / (v.TankLasts * 1000) * MathF.Abs(pull) / usual * Math.Max(speed, Least) * hurry;
    }

    public void Burn(CarValues v, float pull, float speed, double seconds) => Liters = Math.Max(Liters - Use(v, pull, speed) * seconds, 0);
}
