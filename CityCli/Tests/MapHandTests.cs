using CityCelTest;
using Microsoft.Xna.Framework.Input;
using Xunit;
using Flat = System.Numerics.Vector2;

namespace CityCli.Tests;

/// <summary>Moving and zooming the open map, with made-up states of the mouse and the gamepad. No graphics.</summary>
public class MapHandTests
{
    const int Width = 1280, Height = 720;
    static readonly MapView Whole = new(-9000, 7000, .055);
    static readonly Flat Car = new(3000, -1000);
    MouseState _mouse;
    GamePadState _pad;

    static MapHand Open(bool pad = false)
    {
        var hand = new MapHand();
        hand.Open(new(Car.X - 640, Car.Y + 360, 1), Whole, Width, Height, pad);
        return hand;
    }

    static MouseState At(float x, float y, bool down = false, int wheel = 0) => new((int)x, (int)y, wheel, down ? ButtonState.Pressed : ButtonState.Released, default, default, default, default);
    Flat? Mouse(MapHand hand, MouseState now) { var last = _mouse; return hand.Step(default, _mouse = now, last, default, default, .15f, [], Car, 1 / 60f); }
    Flat? Pad(MapHand hand, Flat left = default, float right = 0, Buttons button = 0, params MapTarget[] targets)
    {
        var last = _pad;
        _pad = new(new GamePadThumbSticks(new(left.X, left.Y), new(0, right)), default, new GamePadButtons(button), default);
        return hand.Step(default, _mouse, _mouse, _pad, last, .15f, targets, Car, 1 / 60f);
    }

    static void Inside(MapHand hand)
    {
        var (seen, all) = (hand.View.Seen(Width, Height), Whole.Seen(Width, Height));
        Assert.True(seen.X0 >= all.X0 - .01 && seen.X1 <= all.X1 + .01 && seen.Y0 >= all.Y0 - .01 && seen.Y1 <= all.Y1 + .01, $"{seen} is outside of {all}");
    }

    [Fact]
    public void The_place_under_the_mouse_stays_there_while_the_wheel_zooms()
    {
        var hand = Open();
        Mouse(hand, At(900, 200));
        var place = hand.View.ToLand(new(900, 200));
        foreach (int wheel in new[] { 360, 720, 240 })
        {
            double before = hand.View.Scale;
            for (int i = 0; i < 60; i++)
            {
                Mouse(hand, At(900, 200, wheel: wheel));
                Assert.True(Flat.Distance(place, hand.View.ToLand(new(900, 200))) < .01f);
            }
            Assert.Equal(wheel > 240, hand.View.Scale > before * 1.5);
        }
    }

    [Fact]
    public void The_map_shows_nothing_outside_of_the_land()
    {
        var hand = Open();
        Mouse(hand, At(640, 360));
        foreach (var (x, y) in new[] { (1, 1), (-1, 1), (-1, -1), (1, -1) })
            for (int i = 0; i < 40; i++)                                                           // drags of the whole window
            {
                Mouse(hand, At(640 - x * 600, 360 - y * 300, true));
                Mouse(hand, At(640 + x * 600, 360 + y * 300, true));
                Mouse(hand, At(640 + x * 600, 360 + y * 300));
                Inside(hand);
            }
        for (int i = 1; i < 60; i++) { Mouse(hand, At(100, 100, wheel: -240 * i)); Inside(hand); }
        Assert.Equal(Whole, hand.View);
    }

    [Fact]
    public void A_drag_moves_the_land_along_and_is_no_click()
    {
        var hand = Open();
        Mouse(hand, At(500, 300));
        var place = hand.View.ToLand(new(500, 300));
        Assert.Null(Mouse(hand, At(500, 300, true)));
        for (int x = 500; x <= 700; x += 20) Assert.Null(Mouse(hand, At(x, 300, true)));
        Assert.Null(Mouse(hand, At(700, 300)));
        Assert.True(Flat.Distance(place, hand.View.ToLand(new(700, 300))) < .01f);
        var view = hand.View;
        // a hand is never quite still
        Assert.Null(Mouse(hand, At(700, 300, true)));
        Assert.Null(Mouse(hand, At(702, 301, true)));
        Assert.Equal(new Flat(700, 300), Mouse(hand, At(702, 301)));
        Assert.Equal(view, hand.View);
    }

    [Fact]
    public void The_second_of_two_quick_clicks_or_X_goes_there_at_once()
    {
        var hand = Open();
        Mouse(hand, At(500, 300));
        bool Click(int x, int frames = 0)
        {
            for (int i = 0; i < frames; i++) Mouse(hand, At(x, 300));
            Mouse(hand, At(x, 300, true));
            Assert.NotNull(Mouse(hand, At(x, 300)));
            return hand.Fast;
        }
        Assert.Equal((false, true, false), (Click(500), Click(502), Click(502)));                  // the third begins a new pair
        Assert.False(Click(502, 40));                                                               // too late
        Assert.False(Click(560));                                                                   // elsewhere
        Mouse(hand, At(560, 300));
        Assert.False(hand.Fast);

        hand = Open(pad: true);
        Pad(hand);
        Assert.NotNull(Pad(hand, button: Buttons.A));
        Assert.False(hand.Fast);
        Assert.NotNull(Pad(hand, button: Buttons.X));
        Assert.True(hand.Fast);
    }

    [Fact]
    public void The_ring_of_a_gamepad_moves_the_map_at_its_edge_and_chooses_what_a_click_there_does()
    {
        var hand = Open(pad: true);
        Pad(hand);
        Assert.True(hand.Pad && Flat.Distance(hand.Ring, new(640, 360)) < 1);                      // at the car
        for (int i = 0; i < 30; i++) Pad(hand, new(1, 0));
        double start = hand.View.X0;
        Assert.Equal(Car.X - 640, start, .01);                                                     // not at the edge yet
        for (int i = 0; i < 90; i++) Pad(hand, new(1, 0));
        Assert.True(hand.View.X0 > start + 200 && hand.Ring.X < Width - 100, $"{hand.View} {hand.Ring}");
        for (int i = 0; i < 3000; i++) { Pad(hand, new(1, 0)); Inside(hand); }
        Assert.Equal(Width, hand.Ring.X);                                                          // at the end of the land, and the ring too

        for (int i = 0; i < 40; i++) Pad(hand, new(-1, .5f));
        var (ring, place) = (hand.Ring, hand.View.ToLand(hand.Ring));
        for (int i = 0; i < 10; i++) Pad(hand, right: 1);
        Assert.True(hand.View.Scale > 1.3 && Flat.Distance(place, hand.View.ToLand(ring)) < .02f);
        var chosen = Pad(hand, button: Buttons.A)!.Value;
        Mouse(hand, At(chosen.X, chosen.Y));
        Assert.False(hand.Pad);
        Mouse(hand, At(chosen.X, chosen.Y, true));
        Assert.True(Flat.Distance(chosen, Mouse(hand, At(chosen.X, chosen.Y))!.Value) < 1.5f);     // a mouse knows only whole pixels

        // beside a sign it settles on it, and both go to where that really is
        var sign = new MapTarget(chosen + new Flat(-15, 0), new(77, 88), "Paint shop");
        for (int i = 0; i < 60; i++) Pad(hand, i == 0 ? new(-.3f, 0) : default, targets: sign);
        Assert.Equal("Paint shop", hand.On?.Name);
        Assert.True(Flat.Distance(sign.At, hand.Ring) < .5f, $"{hand.Ring}");
        Assert.Equal(sign.At, Pad(hand, button: Buttons.A, targets: sign));
        Assert.Equal(sign.Place, hand.Under(sign.At + new Flat(5, 5), [sign])?.Place);
    }

    /// <summary>Without a gamepad there is no ring, so the sign that the mouse lies on is the one whose name the map shows.</summary>
    [Fact]
    public void The_mouse_on_a_sign_is_on_it_and_beside_it_on_nothing()
    {
        var hand = Open();
        var sign = new MapTarget(new(400, 300), new(77, 88), "Oki's Repair Shop");
        MapTarget? On(float x, float y) { var last = _mouse; hand.Step(default, _mouse = At(x, y), last, default, default, .15f, [sign], Car, 1 / 60f); return hand.On; }
        Assert.Equal(sign, On(405, 296));
        Assert.Null(On(440, 300));
        Assert.False(hand.Pad);
    }
}
