using CarPhysics;
using Daylight;
using Microsoft.Xna.Framework;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

public sealed partial class CityGame
{
    readonly Rain _rain = new();
    readonly RainRoofs _roofs = new();
    readonly Look _wet = new();
    RainBuffers? _rainBuffers;

    /// <summary>As at the start of the game, and with the air as after a long time of that rain.</summary>
    internal void BeginRain()
    {
        _rain.Begin(Sky.Now.Rain, _cloudPlan!.AtGround(Sky.Now.Wind), _cloudPlan.Rain);
        Haze.Settle(Sky.Now.Rain, _cloudPlan.Rain);
    }

    void StepRain()
    {
        _rain.Step((float)CarPhysics.Car.Step, Sky.Now.Rain, _car.Wind, _cloudPlan!.Rain);
        Haze.Weather((float)CarPhysics.Car.Step, _rain.Falls, _cloudPlan.Rain);
    }

    void ShowRain(Vector3 eye, Vector3 ahead)
    {
        _rainBuffers ??= _renderer.Rain = new RainBuffers(GraphicsDevice, _fx);
        _roofs.Use(_near, _origin, _world);
        var s = _car.State;
        var v = _car.Values;
        var car = new DryBox(new(s.Position.X - eye.X, s.Position.Y - eye.Y, s.Height - eye.Z), new(MathF.Cos(s.Heading), MathF.Sin(s.Heading)), new(v.Length / 2, v.Width / 2, v.RoofHeight));
        _rainBuffers.Take(_rain, _cloudPlan!.Rain, eye, ahead, _origin, _roofs, car, (float)CarPhysics.Car.Step * (1 - _car.Share), Gray(Daylight.Look.Apply(_day.Look.Light, _cloudPlan.Rain.Color), _cloudPlan.Rain.Gray));      // no evening gold on them
    }

    static Flat3 Gray(Flat3 c, float share)
    {
        float bright = c.X * .299f + c.Y * .587f + c.Z * .114f;
        // a plain gray looks brown beside the blue of the night
        var tone = Flat3.Lerp(new(.93f, .98f, 1.06f), new(.82f, .9f, 1.7f), Math.Clamp(1 - bright / .4f, 0, 1));
        return Flat3.Lerp(c, tone * bright, share);
    }

    /// <summary>The colors of the day under the gray sky of the rain.</summary>
    Look InRain(Look day)
    {
        float gray = Haze.Wet * _cloudPlan!.Rain.Gray;
        if (gray == 0) return day;
        for (int i = 0; i < _wet.Sky.Length; i++) _wet.Sky[i] = Gray(day.Sky[i], gray);
        (_wet.Light, _wet.Mid, _wet.Shadow, _wet.Clouds, _wet.Mountain, _wet.Ink) = (day.Light, day.Mid, day.Shadow, day.Clouds, day.Mountain, day.Ink);
        _wet.Sun = Flat3.Lerp(day.Sun, _wet.Sky[2], gray);
        (_wet.Outer, _wet.Inner) = (day.Outer with { W = day.Outer.W * (1 - gray) }, day.Inner with { W = day.Inner.W * (1 - gray) });
        return _wet;
    }
}
