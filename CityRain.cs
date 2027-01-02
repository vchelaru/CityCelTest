using CarPhysics;
using CityGen;
using Daylight;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

public sealed partial class CityGame
{
    readonly Rain _rain = new();
    readonly Hail _hail = new();
    readonly RainRoofs _roofs = new();
    RainRoofs? _hailRoofs;                             // it slants another way, and for a moment both fall
    readonly Look _wet = new();
    RainBuffers? _rainBuffers;
    RainHouses? _houses;
    Flat _along;
    int _wetSteps;

    /// <summary>How hard rain or hail falls now, 0 to 1. While one turns into the other it stays the same.</summary>
    float Falls => Math.Min(_rain.Falls + _hail.Falls, 1);

    /// <summary>As at the start of the game, and with the air as after a long time of that rain.</summary>
    internal void BeginRain()
    {
        var (now, wind) = (Sky.Now, _cloudPlan!.AtGround(Sky.Now.Wind));
        _rain.Begin(now.Hail ? 0 : now.Rain, wind, _cloudPlan.Rain);
        _hail.Begin(now.Hail ? now.Rain : 0, wind);
        Haze.Settle(now.Rain, _cloudPlan.Rain, now.Hail ? _cloudPlan.Hail.Haze : 1);
        _wetSteps = 0;
        Haze.Covered = Covered();
    }

    /// <summary>What is in the picture now.</summary>
    internal MarkWeather Weather => MarkWeather.Of(Sky, _rain.Falls, Haze, _car.Wind, _lightning, _hail.Falls);

    /// <summary>The weather of a mark again, but without its lightning.</summary>
    internal void Restore(MarkWeather then)
    {
        Sky.Begin(then.Sky, then.Drifted);
        Haze.Set(then.Haze);
        Blow();
        BeginRain();
        var wind = _cloudPlan!.AtGround(then.Sky.Wind);
        _rain.Begin(then.Falls, wind, _cloudPlan.Rain);
        _hail.Begin(then.Hail, wind);
        Haze.Settle((then.Damp, then.Washed), _cloudPlan.Rain, then.Sky.Hail ? _cloudPlan.Hail.Haze : 1);
    }

    (SessionLog? To, CloudSky Sky, Haze Haze) _logged;

    /// <summary>What the panels are set to, into the recording when it is another than in the last step.</summary>
    void LogWeather()
    {
        var now = (Session, Sky.Now, Haze.Now);
        if (now == _logged || Session == null || _skyMoves) return;                // of a sky that the weather moves, only where it gets to
        if (_logged.To != Session || _logged.Sky != Sky.Now) Session.Note("sky " + MarkWeather.Text(Sky.Now));
        if (_logged.To != Session || _logged.Haze != Haze.Now) Session.Note("haze " + MarkWeather.Text(Haze.Now));
        _logged = now;
    }

    void StepRain()
    {
        if (Falls > 0 && _wetSteps++ % 12 == 0)
        {
            _along = _car.LeeAt(_car.Latest.Position).Along;
        }
        var now = Sky.Now;
        var rides = new Flat3(_car.Motion.Velocity, _car.Motion.Rising);
        _rain.Step((float)CarPhysics.Car.Step, now.Hail ? 0 : now.Rain, _car.Wind, _cloudPlan!.Rain, _along, rides);
        _hail.Step((float)CarPhysics.Car.Step, now.Hail ? now.Rain : 0, _car.Wind, _cloudPlan.Hail, _cloudPlan.Rain, _along, rides);
        Haze.Weather((float)CarPhysics.Car.Step, Falls, _cloudPlan.Rain, now.Hail ? _cloudPlan.Hail.Haze : 1);
        Haze.Covered += (Covered() - Haze.Covered) * (1 - MathF.Exp(-(float)CarPhysics.Car.Step / .4f));
    }

    /// <summary>How many meters of roof there are ahead of the car.</summary>
    float Covered()
    {
        if (Falls == 0) return 0;
        var s = _car.State;
        return RainRoofs.Covered(_near, new(s.Position.X, s.Position.Y, s.Height + 2), new(MathF.Cos(s.Heading), MathF.Sin(s.Heading)), 200);
    }

    void Roofs()
    {
        if (_houses?.Of != _around) (_houses, _landCame) = (new(_around), _stepped);
        _houses.Near = _near;
        _roofs.Use(_near, _origin, _world, _houses);
        if (_hail.Shows(_cloudPlan!.Hail)) (_hailRoofs ??= new()).Use(_near, _origin, _world, _houses);
    }

    void ShowRain(Vector3 eye, Vector3 ahead)
    {
        _rainBuffers ??= _renderer.Rain = new RainBuffers(GraphicsDevice, _fx);
        Roofs();
        _roofs.Around(eye.ToNumerics(), _runs.Active);
        var s = _car.State;
        var v = _car.Values;
        var car = new DryBox(new(s.Position.X - eye.X, s.Position.Y - eye.Y, s.Height - eye.Z), new(MathF.Cos(s.Heading), MathF.Sin(s.Heading)), new(v.Length / 2, v.Width / 2, v.RoofHeight));
        var drawn = _scene.Cars[_driven].Body.Places[0];
        var body = drawn.Turn * Matrix.CreateTranslation(drawn.Place.X - eye.X, drawn.Place.Y - eye.Y, drawn.Place.Z - eye.Z);
        var skin = Skin();
        _rainBuffers.Take(_rain, _cloudPlan!.Rain, eye, ahead, _origin, _roofs, car, (float)CarPhysics.Car.Step * (1 - _car.Share), Gray(Daylight.Look.Apply(_day.Look.Light, _cloudPlan.Rain.Color), _cloudPlan.Rain.Gray),      // no evening gold on them
            _free ? default : _rain.Rides, skin, body.ToNumerics());
        if (_hail.Shows(_cloudPlan.Hail)) _hailRoofs!.Around(eye.ToNumerics(), _runs.Active);
        _rainBuffers.Take(_hail, _cloudPlan.Hail, _cloudPlan.Rain, eye, ahead, _origin, _hailRoofs, car, (float)CarPhysics.Car.Step * (1 - _car.Share), Gray(Daylight.Look.Apply(_day.Look.Light, new(1)), _cloudPlan.Rain.Gray), _free ? default : _rain.Rides, skin, body.ToNumerics());
        _rainBuffers.Cover(_near, _world, eye, _origin, _runs.Active);
        LogRain(_rainBuffers.Count);
    }

    float _usualRain;                                  // drops in a picture of the last second or so
    bool _rainGone;
    long _landCame;                                    // the step in which the land around the car was another

    /// <summary>Into the recording when nearly all rain is gone from the picture while it rains on, and when it is back.</summary>
    void LogRain(int drops)
    {
        if (Falls < .1f) { (_usualRain, _rainGone) = (0, false); return; }
        bool gone = drops < _usualRain * (_rainGone ? .5f : .25f);
        if (gone != _rainGone) Session?.Note(FormattableString.Invariant($"rain {(gone ? "gone" : "back")} drops={drops} usual={_usualRain:F0} land={(_stepped - _landCame) * CarPhysics.Car.Step:F2}"));
        _rainGone = gone;
        if (!gone) _usualRain += (drops - _usualRain) * .03f;
    }

    /// <summary>For PERFORMANCE-TRIED.md: the milliseconds that finding all drops of a downpour in a wind of 38 m/s takes, for these sizes of blocks. 0: without shelter.</summary>
    internal IEnumerable<string> RainCosts(float[] sizes)
    {
        var plan = _cloudPlan!.Rain;
        var to = new RainLine[Rain.Most(plan)];
        var s = _car.State;
        foreach (float size in sizes)
            foreach (string how in new[] { "first", "steady", "gusts", "at 100 km/h" })
            {
                var roofs = new RainRoofs();
                IRainHouses houses = new RainHouses(_around) { Near = _near };
                var rain = new Rain();
                Flat wind = new(35, 15);
                rain.Begin(1, wind, plan);
                (plan.Block, plan.Shelter) = (Math.Max(size, .5f), size == 0 ? 0 : 6);
                var times = new List<double>();
                Flat along = default;
                var shelter = new Shelter();
                for (int i = 0; i < 300; i++)
                {
                    float t = i / 60f;
                    var turned = how == "gusts" ? Flat.Transform(wind * (1 + .3f * MathF.Sin(t * 5)), System.Numerics.Matrix3x2.CreateRotation(.4f * MathF.Sin(t * 3))) : wind;
                    for (int k = 0; k < 2; k++) rain.Step(1 / 120f, 1, turned, plan, along);
                    var eye = new Flat3(s.Position.X, s.Position.Y + (how == "at 100 km/h" ? t * 28 : 0), s.Height + 2);
                    long began = System.Diagnostics.Stopwatch.GetTimestamp();
                    roofs.Use(_near, _origin, _world, houses);
                    roofs.Around(eye);
                    if (i % 6 == 0) along = shelter.At(_near, _origin, new(eye.X, eye.Y), turned).Along;
                    rain.Write(to, plan, eye, Flat3.UnitY, _origin, roofs, default);
                    times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
                }
                if (how == "first") { yield return $"{size} m, first picture: {times[0]:0.00} ms, worst of the next 30 {times[1..31].Max():0.00} ms"; continue; }
                var later = times.Skip(60).Order().ToArray();
                yield return $"{size} m, {how}: middle {later[120]:0.00} ms, worst {later[^1]:0.00} ms, {roofs.Found} blocks in 300 pictures";
            }
    }

    /// <summary>For PERFORMANCE-TRIED.md, too: the splashes on the car, standing and at 100 km/h.</summary>
    internal IEnumerable<string> HitCosts()
    {
        var plan = _cloudPlan!.Rain;
        var to = new RainLine[Rain.Most(plan)];
        var skin = Beside.Wait(_skins[(_cars[_driven].File, _on)]);
        Roofs();
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        RainSkin.Of(_scene.Cars[_driven].Body.Model).Last();
        yield return $"its skin, beside the game: {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms";
        foreach (float speed in new[] { 0, 28 })
        {
            var rain = new Rain();
            rain.Begin(1, new(10, 4), plan);
            var times = new List<double>();
            int count = 0;
            var s = _car.State;
            var eye = new Flat3(s.Position, s.Height + 2);
            for (int i = 0; i < 600; i++)
            {
                rain.Step(1 / 60f, 1, new(10, 4), plan, default, new(speed, 0, 0));
                _roofs.Falls(rain.Speed, rain.Speed, plan);
                _roofs.Around(eye);
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                count = rain.OnCar(to, plan, eye, skin, System.Numerics.Matrix4x4.CreateTranslation(0, 0, -2), _roofs);
                times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }
            var later = times.Skip(100).Order().ToArray();
            yield return $"on the car at {speed} m/s: middle {later[250]:0.000} ms, worst {later[^1]:0.00} ms, about {count * 2 / 7} splashes, {skin.Count} triangles";
        }
    }

    /// <summary>For PERFORMANCE-TRIED.md, too: all of the hardest hail around the car and on it, in light wind and at 38 m/s.</summary>
    internal IEnumerable<string> HailCosts()
    {
        var (plan, rain) = (_cloudPlan!.Hail, _cloudPlan.Rain);
        var to = new RainLine[Hail.Most(plan, rain)];
        var skin = Beside.Wait(_skins[(_cars[_driven].File, _on)]);
        var eye = new Flat3(_car.State.Position, _car.State.Height + 2);
        foreach (var wind in new Flat[] { new(3, 1), new(35, 15) })
        {
            var roofs = new RainRoofs();
            IRainHouses houses = new RainHouses(_around) { Near = _near };
            var hail = new Hail();
            hail.Begin(1, wind);
            var times = new List<double>();
            int count = 0;
            for (int i = 0; i < 300; i++)
            {
                for (int k = 0; k < 2; k++) hail.Step(1 / 120f, 1, wind, plan, rain);
                long began = System.Diagnostics.Stopwatch.GetTimestamp();
                roofs.Use(_near, _origin, _world, houses);
                roofs.Around(eye);
                count = hail.Write(to, plan, rain, eye, Flat3.UnitY, _origin, roofs, default);
                count += hail.OnCar(to.AsSpan(count), plan, rain, eye, skin, System.Numerics.Matrix4x4.CreateTranslation(0, 0, -2), roofs);
                times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            }
            var later = times.Skip(60).Order().ToArray();
            yield return $"hail, wind {wind.Length():0} m/s: middle {later[120]:0.00} ms, worst {later[^1]:0.00} ms, {count} grains";
        }
    }

    internal static Flat3 Gray(Flat3 c, float share)
    {
        float bright = c.X * .299f + c.Y * .587f + c.Z * .114f;
        // a plain gray looks brown beside the blue of the night
        var tone = Flat3.Lerp(new(.93f, .98f, 1.06f), new(.82f, .9f, 1.7f), Math.Clamp(1 - bright / .4f, 0, 1));
        return Flat3.Lerp(c, tone * bright, share);
    }

    /// <summary>The colors of the day under the gray sky of the rain, and at night without the pale horizon when it is cloudy.</summary>
    Look InRain(Look day)
    {
        float gray = Haze.Wet * _cloudPlan!.Rain.Gray, much = _cloudPlan.Dark(Sky.Now.Under(Falls)), dim = Clouds.Dims(_cloudPlan, much, Haze.Wet, _day.Hour);
        if (gray == 0 && dim == 0) return day;
        for (int i = 0; i < _wet.Sky.Length; i++) _wet.Sky[i] = Gray(day.Sky[i], gray);
        (_wet.Light, _wet.Mid, _wet.Shadow, _wet.Clouds, _wet.Mountain, _wet.Ink) = (day.Light, day.Mid, day.Shadow, day.Clouds, day.Mountain, day.Ink);
        _wet.Sun = Flat3.Lerp(day.Sun, _wet.Sky[2], gray);
        (_wet.Outer, _wet.Inner) = (day.Outer with { W = day.Outer.W * (1 - gray) }, day.Inner with { W = day.Inner.W * (1 - gray) });
        if (dim > 0) Clouds.Dim(_wet, _cloudPlan, much, dim);
        return _wet;
    }
}
