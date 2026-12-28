using CityCelTest;
using CityCli.Commands;
using Microsoft.Xna.Framework;
using Xunit;

namespace CityCli.Tests;

public class DepthTests
{
    static readonly Matrix View70 = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(.70f * 720 / 1280), 1280f / 720, CelRenderer.Near, 8000);

    static CelModel Model(string name) => new(null, Path.Combine(Folder.Real, "Content", "Models", "City", name + ".mesh"));

    /// <summary>As the graphics card stores it: ToClip in Cel.fx, the clip space of OpenGL, then 24 bits.</summary>
    static double Stored(float ahead, Vector2 depths)
    {
        float z = ahead * depths.X + depths.Y;
        z = 2 * z - ahead;
        return Math.Round((z / ahead * .5 + .5) * ((1 << 24) - 1));
    }

    [Fact]
    public void A_window_6_cm_in_front_of_its_wall_stays_in_front_up_to_900_m()
    {
        // the driving camera is 2.5 m above the road
        var depths = CelRenderer.Depths(CelRenderer.DepthFrom(2.5f, View70), 8000);
        for (float far = 300; far < 900; far += .37f)
            Assert.True(Stored(far + .06f, depths) - Stored(far, depths) >= 2, $"at {far} m");
    }

    [Fact]
    public void Depth_begins_before_the_closest_surface_that_the_camera_can_see()
    {
        // .7 m wide and high
        var crate = Model("crate");
        var there = new Copy(new Vector4(100, 50, 0, 0));
        var eye = new Vector3(100 - .35f - .8f, 50, .3f);
        float closest = crate.Closest(there, eye, Vector3.UnitX, 3);
        Assert.InRange(closest, .75f, .85f);
        Assert.InRange(crate.Closest(new Copy(there.Place with { W = MathF.PI / 2 }), eye, Vector3.UnitX, 3), .75f, .85f);
        Assert.InRange(crate.Closest(there, eye + new Vector3(0, 0, 1.2f), Vector3.UnitX, 3), 1, 1.3f);            // to its upper edge
        Assert.Equal(3, crate.Closest(there, eye, -Vector3.UnitX, 3));                                          // behind the camera
        Assert.Equal(.5f, crate.Closest(there, eye, Vector3.UnitX, .5f));                                       // something else is closer
        // in the corner of the picture a surface is less far ahead than it is away
        float start = CelRenderer.DepthFrom(closest, View70);
        Assert.InRange(start, .5f, closest / 1.25f);
        Assert.Equal(CelRenderer.Near, CelRenderer.DepthFrom(.1f, View70));
    }

    [Fact]
    public void Flicker_counts_pixels_that_change_and_change_back()
    {
        var size = new Point(4, 1);
        Color[] Frame(params int[] gray) => Array.ConvertAll(gray, g => new Color(g, g, g));
        // still, flickering, changing once, and flickering too faintly
        var frames = new[] { Frame(9, 0, 0, 0), Frame(9, 90, 90, 20), Frame(9, 0, 90, 0) };
        Assert.Equal((1, 4), MarkCommand.Flickering(frames, size, new(2, 0), int.MaxValue));
        Assert.Equal((0, 1), MarkCommand.Flickering(frames, size, new(3, 0), 0));
    }

    [Fact]
    public void Flicker_needs_a_place_in_the_city()
    {
        using var f = new Folder();
        Assert.Contains("the map doesn't flicker", f.Refuses("flicker", "map"));
        Assert.Contains("no hub", f.Refuses("flicker", "Nowhere from above"));
    }
}
