using System.Numerics;
using CarPhysics;
using CityCelTest;
using Xunit;
using Xunit.Abstractions;

/// <summary>The height that the driving camera looks at, and what the recording says about a ride.</summary>
public class CameraRiseTests(ITestOutputHelper output)
{
    const float Frame = 1 / 60f, Speed = 59, Degrees = 3.1f;
    static readonly float Uphill = -MathF.Tan(Degrees * MathF.PI / 180), Falls = Speed * MathF.Sin(Degrees * MathF.PI / 180);

    /// <summary>Down a hill of 3.1 degrees at 59 m/s. hop: whether no wheel touches in a frame. Returns the most that the camera moved against the car in one frame, in m.</summary>
    static float Descent(Func<int, bool> hop, out CameraRise look)
    {
        look = new CameraRise();
        look.Place(0, Uphill);
        float height = 0, worst = 0;
        for (int i = 0; i < 60 * 6; i++)
        {
            float before = look.Z - height;
            height -= Falls * Frame;
            look.Follow(height, Speed, hop(i) ? null : Uphill, Frame);
            if (i > 60) worst = Math.Max(worst, MathF.Abs(look.Z - height - before));
        }
        return worst;
    }

    /// <summary>A player saw the picture jitter on a fast descent: in every seventh frame no wheel touched, and the camera stayed 5 cm behind the car in it.</summary>
    [Fact]
    public void A_frame_without_a_wheel_on_the_ground_does_not_jerk_the_camera()
    {
        float calm = Descent(_ => false, out _), hops = Descent(i => i % 7 == 0, out var look), pairs = Descent(i => i % 20 < 3, out _);
        output.WriteLine($"the camera against the car in one frame: {calm * 100:0.00} cm with the wheels down, {hops * 100:0.00} cm with every seventh frame in the air, {pairs * 100:0.00} cm with three of twenty");
        Assert.True(calm < .001f && hops < .001f && pairs < .001f);
        Assert.Equal(Uphill, look.Slope, .002f);                                  // and it goes on looking along the hill
    }

    /// <summary>A real flight is no hop: the camera stops going down the hill, keeps within its room of the car, and looks level.</summary>
    [Fact]
    public void In_a_flight_the_camera_stops_following_the_hill()
    {
        var look = new CameraRise();
        look.Place(0, Uphill);
        float height = 0, rising = -Falls;
        for (int i = 0; i < 60; i++) look.Follow(height -= Falls * Frame, Speed, Uphill, Frame);
        float above = 0;
        for (int i = 0; i < 90; i++)
        {
            rising -= 9.81f * Frame;
            look.Follow(height += rising * Frame, Speed, null, Frame);
            above = look.Z - height;
            Assert.InRange(above, -.001f, CameraRise.Behind + .001f);
        }
        output.WriteLine($"{above:0.00} m above the car after 1.5 s of falling, slope {look.Slope:0.000}");
        Assert.True(above > 1);                                                    // the car falls out of the picture's middle, as before
        Assert.Equal(0, look.Slope, .002f);
    }

    static WheelContact[] Wheels(Surface under, params float[] loads) => loads.Select(l => new WheelContact(default, 0, under, Vector2.UnitX, l, 0, 0)).ToArray();

    [Fact]
    public void The_recording_says_how_calm_the_ride_was()
    {
        var ride = new RideWatch();
        for (int i = 0; i < 100; i++) ride.Step(Wheels(Surface.Road, 1, 1, i % 4 == 0 ? 0 : 1, 1));
        for (int i = 0; i < 50; i++) ride.Step(Wheels(Surface.Grass, 0, 0, 0, 0));        // off the road a wheel may hop
        for (int i = 0; i < 10; i++)
        {
            ride.Looks(i == 5 ? .052f : 0, Wheels(Surface.Road, i < 3 ? 0 : 1, 0, 0, 0));
            ride.Eye(new(6, 0, i == 7 ? 2.53f : 2.5f));
            ride.Held(i == 2 ? 1.5f : 0, i == 4 ? -.5f : 0, new(6, 0, 2.5f), new(i == 6 ? 5 : -3, 0, 1.15f));
        }
        Assert.Equal(" eye=3.0 look=5.2 hops=3/10 lost=25 moved=1.5 around=29 down=53", ride.Line());

        // the next ten seconds begin anew, and being placed somewhere is no jerk
        ride.Eye(new(6, 0, 2.5f));
        ride.Placed();
        ride.Eye(new(60, 0, 2.5f));
        ride.Looks(1, Wheels(Surface.Road, 1, 1, 1, 1));
        Assert.Equal(" eye=0.0 look=0.0 hops=0/1 lost=0 moved=0.0 around=0 down=0", ride.Line());
    }
}
