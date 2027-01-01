namespace PlanePhysics;

/// <summary>A steady straight flight. Climbs: angle of its way, radians. Attack: of the nose above that way. Elevator: what holds it there, which can be the Trim. Settles: false where no such flight exists, as below the stall.</summary>
public readonly record struct PlaneBalance(float Speed, float Climbs, float Attack, float Elevator, float Throttle, bool Settles);

public sealed partial class Airplane
{
    /// <summary>The steady flight at this speed through the air, throttle and flaps, in still air away from the ground.</summary>
    public PlaneBalance Steady(float speed, float height, float throttle, float flaps = 0)
    {
        var v = Values;
        float density = Density(height), pressure = .5f * density * speed * speed * v.WingArea, weight = v.Mass * Gravity, thrust = Thrust(throttle, speed, density);
        float climbs = 0, attack = 0;
        bool settles = false;
        for (int pass = 0; pass < 20; pass++)
        {
            // the smallest angle that carries the plane
            settles = false;
            float low = -.2f, high = low;
            while (!settles && high < .5f) settles = Carries(high += .005f) >= 0;
            low = high - .005f;
            for (int i = 0; i < 24; i++)
            {
                attack = (low + high) / 2;
                if (Carries(attack) < 0) low = attack;
                else high = attack;
            }
            float drag = pressure * (Wing(attack, flaps, 1).Drag + v.DragWindmill * (1 - throttle));
            climbs = MathF.Asin(Math.Clamp((thrust * MathF.Cos(attack) - drag) / weight, -1, 1));
        }
        float elevator = Angle(attack);
        return new(speed, climbs, attack, elevator < 0 ? -elevator / v.ElevatorUp : -elevator / v.ElevatorDown, throttle, settles && -elevator <= v.ElevatorUp && elevator <= v.ElevatorDown);

        float Angle(float attack) => -(v.Pitch + v.PitchSlope * MathF.Sin(attack) + AtFlaps(v.FlapPitch, flaps)) / v.PitchElevator;
        float Carries(float attack) => pressure * (Wing(attack, flaps, 1).Lift + v.LiftElevator * Angle(attack)) + thrust * MathF.Sin(attack) - weight * MathF.Cos(climbs);
    }

    /// <summary>The steady flight that keeps its height.</summary>
    public PlaneBalance Level(float speed, float height, float flaps = 0)
    {
        float low = 0, high = 1;
        for (int i = 0; i < 24; i++)
        {
            float middle = (low + high) / 2;
            if (Steady(speed, height, middle, flaps).Climbs < 0) low = middle;
            else high = middle;
        }
        var found = Steady(speed, height, high, flaps);
        return found with { Settles = found.Settles && found.Climbs > -.001f };
    }

    /// <summary>In the air, in a steady flight.</summary>
    public void Place(PlaneBalance flight, System.Numerics.Vector2 position, float height, float heading, float flaps = 0, System.Numerics.Vector2 origin = default)
    {
        var (sin, cos) = MathF.SinCos(flight.Climbs);
        var (y, x) = MathF.SinCos(heading);
        Place(new(position, height, PlaneState.Facing(heading, flight.Climbs + flight.Attack), new System.Numerics.Vector3(x * cos, y * cos, sin) * flight.Speed + new System.Numerics.Vector3(Wind, 0), default,
            flight.Throttle, flight.Elevator, Flaps: flaps, Origin: origin));
    }
}
