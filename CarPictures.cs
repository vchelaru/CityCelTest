using CarPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// A picture of every car and of the plane for the screen that G opens, from the front at a slant, drawn as the one on the loading screen: from the models of the game, always in the light of 14:00.
/// Each is drawn once, while the city loads or in the paint shop, and again only when the car, its paint or materials.txt has changed. whole: a car without its dents, whose colors are not in its model, with or without a ram bar.
/// </summary>
sealed class CarPictures(GraphicsDevice device, Func<int, bool, CelModel> whole) : IDisposable
{
    /// <summary>In units of 1/720 of the window's height. The texture has twice as many pixels, which makes the lines finer and does for large windows.</summary>
    public const int Wide = 230, High = 100;
    const float Heading = -.62f, Away = 4.3f, Up = .27f, Margin = 1.06f;     // Away: the camera, in lengths of the car. Margin: around the car

    readonly Dictionary<string, (string Of, RenderTarget2D Picture)> _all = new();
    /// <summary>What is behind the cars.</summary>
    public static Color Back(Palette colors) => colors["glass"].Light;

    /// <summary>paint: the materials of its body and its roof, or null for the colors of its model. Null: there is no picture.</summary>
    public Texture2D? this[CarValues car, (string? Body, string? Roof) paint = default, bool bar = false] => _all.TryGetValue(Key(car, paint, bar), out var p) ? p.Picture : null;

    static string Key(CarValues c, (string? Body, string? Roof) paint, bool bar) => FormattableString.Invariant($"{c.Body} {c.Wheel} {c.Wheelbase} {c.Track} {c.AxlesAhead} {c.WheelRadius} {paint.Body} {paint.Roof}{(bar ? " bar" : "")}");
    string _materials = "";

    /// <summary>Draws those that are missing, one in each step. materials: the text that the colors come from. paint: of each car. The hills around the car have to be set again after it.</summary>
    public IEnumerable<float?> Draw(CelRenderer renderer, Scene scene, CarValues[] cars, string materials, Func<int, (string?, string?)> paint, Func<int, bool> bar)
    {
        _materials = materials;
        for (int i = 0; i < cars.Length; i++) if (Draw(renderer, scene, i, cars[i], paint(i), bar(i))) yield return 0;
    }

    const string PlaneKey = "plane";
    public Texture2D? Plane => _all.TryGetValue(PlaneKey, out var p) ? p.Picture : null;

    /// <summary>The plane as it stands, in the materials that were given last. models: from CityFiles.Plane. False: it is there already.</summary>
    public bool DrawPlane(CelRenderer renderer, Scene scene, CelModel[] models)
    {
        if (_all.TryGetValue(PlaneKey, out var had) && had.Of == _materials) return false;
        had.Picture?.Dispose();
        var picture = new RenderTarget2D(device, Wide * 2, High * 2, false, SurfaceFormat.Color, DepthFormat.None);
        var turn = Matrix.CreateRotationZ(Heading);
        var look = new PlaneLook(models);
        look.Put(new(default, System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitZ, Heading), 0, 0, 0, 0, 0), 0, default);
        var points = PlaneLook.Hinges.SelectMany(h => Points(models[h.Model], turn, Vector3.Transform(new Vector3(h.At.X, h.At.Y, h.At.Z), turn))).ToArray();
        Photograph(renderer, look.Batches, points, models[0].Box, Back(scene.Palette), picture);
        _all[PlaneKey] = (_materials, picture);
        return true;
    }

    static IEnumerable<Vector3> Points(CelModel model, Matrix turn, Vector3 at) =>
        Enumerable.Range(0, model.Triangles).Select(model.Triangle).SelectMany(t => new[] { t.A, t.B, t.C }).Select(p => Vector3.Transform(p, turn) + at);

    /// <summary>One picture, in the materials that were given last. False: it is there already.</summary>
    public bool Draw(CelRenderer renderer, Scene scene, int number, CarValues car, (string? Body, string? Roof) paint, bool bar = false)
    {
        string key = Key(car, paint, bar);
        if (_all.TryGetValue(key, out var had) && had.Of == _materials) return false;
        had.Picture?.Dispose();
        var picture = new RenderTarget2D(device, Wide * 2, High * 2, false, SurfaceFormat.Color, DepthFormat.None);
        float Number(string? material) => material == null ? 0 : scene.Palette.Number(material) + 1;
        Photograph(renderer, whole(number, bar), scene.Cars[number].Wheels.Model, car, new(Number(paint.Body), Number(paint.Roof), 0, 0), Back(scene.Palette), picture);
        _all[key] = (_materials, picture);
        return true;
    }

    void Photograph(CelRenderer renderer, CelModel body, CelModel wheel, CarValues car, Vector4 paint, Color back, RenderTarget2D into)
    {
        var turn = Matrix.CreateRotationZ(Heading);
        var wheels = Enumerable.Range(0, 4).Select(i => new Copy(new Vector4(Vector3.Transform(
            new Vector3(car.AxlesAhead + (i < 2 ? .5f : -.5f) * car.Wheelbase, (i % 2 == 0 ? .5f : -.5f) * car.Track, car.WheelRadius), turn), Heading))).ToArray();
        Batch[] batches = [new(body, [new Copy(new Vector4(0, 0, 0, Heading), paint)], true) { GlintStrength = 1 }, new(wheel, wheels, true)];

        var points = Points(body, turn, default)
            .Concat(wheels.SelectMany(w => wheel.Box.GetCorners().Select(c => Vector3.Transform(c, turn) + new Vector3(w.Place.X, w.Place.Y, w.Place.Z)))).ToArray();
        Photograph(renderer, batches, points, body.Box, back, into);
    }

    /// <summary>In the middle, and as close as shows all of these points. box: of the body, before it is turned.</summary>
    void Photograph(CelRenderer renderer, Batch[] batches, Vector3[] points, BoundingBox box, Color back, RenderTarget2D into)
    {
        float far = Away * (box.Max.X - box.Min.X);
        var target = Vector3.Transform((box.Min + box.Max) / 2, Matrix.CreateRotationZ(Heading));
        var eye = target + new Vector3(0, -far, far * Up);
        const float aspect = (float)Wide / High;
        (Matrix View, Vector2 Low, Vector2 Top) See()
        {
            var view = Matrix.CreateLookAt(eye, target, Vector3.UnitZ);
            var seen = Array.ConvertAll(points, p => Vector3.Transform(p, view) is var v ? new Vector2(v.X, v.Y) / -v.Z : default);
            return (view, new(seen.Min(p => p.X), seen.Min(p => p.Y)), new(seen.Max(p => p.X), seen.Max(p => p.Y)));
        }
        var (view, low, top) = See();
        var aside = Vector3.TransformNormal(new((low + top) / 2, 0), Matrix.Transpose(view)) * Vector3.Distance(eye, target);
        (eye, target) = (eye + aside, target + aside);
        (view, low, top) = See();
        float lens = new[] { -low.X / aspect, top.X / aspect, -low.Y, top.Y }.Max() * Margin;

        var look = Daylight.Look.Painted();
        Array.Fill(look.Sky, back.ToVector3().ToNumerics());
        var (clouds, bolts, haze) = (renderer.Clouds, renderer.Bolts, renderer.Haze);
        (renderer.Clouds, renderer.Bolts, renderer.Haze, renderer.Hills.Hills) = (null, null, Haze.Default, null);
        renderer.SetTime(14, look);
        renderer.MakeRoom(batches.Sum(b => b.Places.Length));
        using var sprites = new SpriteBatch(device);
        renderer.Draw(batches, view, Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(lens), aspect, CelRenderer.Near, 8000), eye, small: new(into, large =>
        {
            // without its alpha: once tire marks are on the ground it isn't 1 on a car
            device.Clear(back);
            sprites.Begin(SpriteSortMode.Deferred, Colors, SamplerState.LinearClamp);
            sprites.Draw(large, into.Bounds, Color.White);
            sprites.End();
        }, 200, [CelRenderer.Near, 1.5f * far, 4 * far]));
        (renderer.Clouds, renderer.Bolts, renderer.Haze) = (clouds, bolts, haze);
    }

    /// <summary>Without its alpha, which isn't 1 everywhere: tire marks and clouds leave their own numbers there, see MarkRoom in Cel.fx.</summary>
    static readonly BlendState Colors = new() { ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero, AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One };

    public void Dispose()
    {
        foreach (var (_, picture) in _all.Values) picture.Dispose();
    }
}
