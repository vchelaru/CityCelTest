using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

// MOCK: three looks of an arrow for the next turn, to choose from. Only the hidden run "turn-arrow" of CityCli/Tests switches one on; nothing of it shows in the game.
public sealed partial class CityGame
{
    /// <summary>MOCK: 0 none; 1 a sign on a plate; 2 an arrow with depth that swings and rises; 3 paint on the road with a small arrow.</summary>
    internal int TurnLook;
    /// <summary>MOCK, for the run: a frame of the game takes no time, so that only the run moves the car.</summary>
    internal bool TurnStill;
    /// <summary>MOCK, for the run: the arrows are drawn as if every turn had this many degrees, for a picture of a gentle one where the city has none on the way. 0: as it is.</summary>
    internal float TurnPretend;
    readonly TurnAhead _turnAhead = new();
    TurnMock? _turnMock;

    /// <summary>MOCK, for the run: where the line leads, as a click on the map sets it.</summary>
    internal void LeadTo(Flat? to) => (Destination, _toRoad) = (to, null);
    /// <summary>MOCK, for the run: the next turn, and whether it shows.</summary>
    internal (TurnAhead.Turn Turn, bool Shown, float Near)? TurnNow => _turnAhead.Next is { } t ? (t, _turnAhead.Shown != null, _turnAhead.Near) : null;
    /// <summary>MOCK, for the run: the draw calls of the look in the last frame.</summary>
    internal int TurnDraws => (_turnMock?.Draws ?? 0);

    /// <summary>Before the scene is drawn.</summary>
    void FollowTurn()
    {
        _renderer.Mock = null;
        if (TurnLook == 0) return;
        _turnMock ??= new TurnMock(GraphicsDevice, _fx, _scene.Palette);
        _turnMock.Draws = 0;
        _turnAhead.Follow(Line, _car.State.InWorld, MathF.Abs(_car.State.Speed));
        if (TurnLook == 3 && _turnAhead.Shown is { } turn)
            _renderer.Mock = origin => _turnMock.Road(turn, _turnAhead.Marks, origin, p => _world.GroundAt(p, _car.State.Height + 4).Height);
    }

    /// <summary>With the dials. The mirror of the reverse gear has the same place: while it is there, the arrow isn't.</summary>
    void DrawTurn(Point picture) { if (TurnLook != 0) _turnMock?.Draw(TurnLook, _mirror.Bottom > 0 ? null : _turnAhead.Shown is { } t && TurnPretend > 0 ? t with { Angle = MathF.Sign(t.Angle) * MathHelper.ToRadians(TurnPretend) } : _turnAhead.Shown, _turnAhead.Near, picture); }
}

/// <summary>MOCK: draws the three looks.</summary>
sealed class TurnMock
{
    static readonly Color Pink = new(236, 0, 140), PinkMid = new(178, 0, 110), PinkShade = new(118, 0, 82);
    const float Top = 14;

    readonly GraphicsDevice _device;
    readonly BasicEffect _paint;
    readonly EffectPass _road;
    readonly EffectParameter _at;
    VertexPositionColor[] _corners = new VertexPositionColor[3 * 4096];
    int _count;
    readonly List<Flat> _line = new();
    static readonly RenderingLibrary.Graphics.Layer Layer = new();
    readonly ContainerRuntime _plate;
    readonly TextRuntime _onPlate, _free;
    string _meters = "";
    public int Draws;

    public TurnMock(GraphicsDevice device, Effect fx, Palette colors)
    {
        _device = device;
        _paint = new BasicEffect(device) { VertexColorEnabled = true };
        (_road, _at) = (fx.Techniques["Mock"].Passes[0], fx.Parameters["SpotAt"]);
        // the plate of the guide, as the notice has it, with room for the sign over the meters
        _plate = Panels.Bare();
        (_plate.Width, _plate.Height) = (PlateWide, PlateHigh);
        _plate.Anchor(Anchor.Top);
        _plate.Y = Top;
        Panels.Panel(_plate, 12, colors);
        _onPlate = Panels.Text(21, Color.White);
        _onPlate.Anchor(Anchor.Bottom);
        _onPlate.Y = -17;
        _plate.AddChild(_onPlate);
        Hud.Add(_plate, Layer);
        // text that lies on the game without a plate: white with an Ink outline of 3, as the meters over the map
        _free = Panels.Text(21, Color.White);
        _free.Anchor(Anchor.Top);
        _free.OutlineThickness = 3;
        Hud.Add(_free, Layer);
    }

    const float PlateWide = 116, PlateHigh = 116;

    /// <summary>How far the arrow is turned already: a quarter of the turn from the moment it shows, so that the side is known at once, and all of it at the corner.</summary>
    static float Share(float near) => .25f + .75f * near * MathF.Sqrt(near);

    public void Draw(int look, TurnAhead.Turn? shown, float near, Point picture)
    {
        bool shows = shown != null;
        (_plate.Visible, _free.Visible) = (shows && look == 1, shows && look != 1);
        if (shown is not { } turn) return;
        float unit = picture.Y / 720f;
        if ((turn.Meters < 5 ? "" : DistanceText.Of(turn.Meters)) is var meters && meters != _meters)      // at the corner no number
            _onPlate.Text = _free.Text = _meters = meters;
        _free.Y = look == 2 ? 112 : 80;
        Hud.Draw(Layer, picture);
        Draws += look == 1 ? 6 : 2;                       // what Gum draws: four rectangles and a text, or the text and its outline
        _count = 0;
        Vector3 Flatly(Flat p) => new(p.X, p.Y, 0);
        float right = -turn.Angle;                        // on the screen an angle grows to the right
        if (look == 1) Sign(new(picture.X / 2f, (Top + 11 + 8 + 28) * unit), unit, right * Share(near), Color.White, null, Flatly);
        if (look == 3) Sign(new(picture.X / 2f, (Top + 30) * unit), unit, right, Color.White, Panels.Ink, Flatly);
        if (_count > 0)
        {
            _paint.World = _paint.View = Matrix.Identity;
            _paint.Projection = Matrix.CreateOrthographicOffCenter(0, picture.X, picture.Y, 0, -1, 1);
            Paint();
        }
        if (look == 2) Solid(picture, unit, turn.Angle * Share(near), MathHelper.ToRadians(62) * near);
    }

    void Paint()
    {
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
        _paint.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _corners, 0, _count / 3);
        Draws++;
        _count = 0;
    }

    // ------------------------------------------------------------ 1 and 3: a flat sign

    /// <summary>An arrow whose shaft leads up and then bends. at: where the bend begins. turned: radians to the right. edge: an outline around it.</summary>
    void Sign(Flat at, float unit, float turned, Color color, Color? edge, Func<Flat, Vector3> place)
    {
        const float tail = 22, round = 9, straight = 6, wide = 9, long_ = 16, half = 12, around = 3;
        at.Y += 3 * unit;
        _line.Clear();
        _line.Add(at + new Flat(0, tail * unit));
        _line.Add(at);
        float side = MathF.Sign(turned), bend = MathF.Abs(turned);
        for (int i = 1, steps = Math.Max(1, (int)(bend / .2f)); i <= steps && bend > .01f; i++)
        {
            var (sin, cos) = MathF.SinCos(bend * i / steps);
            _line.Add(at + new Flat(side * round * (1 - cos), -round * sin) * unit);
        }
        var (s, c) = MathF.SinCos(turned);
        Flat way = new(s, -c), across = new(c, s), end = _line[^1] + way * straight * unit;
        _line.Add(end);
        Flat tip = end + way * long_ * unit, a = end + across * half * unit, b = end - across * half * unit;
        if (edge is { } ink)
        {
            Stroke(_line, (wide + 2 * around) * unit, ink, place, false);
            var head = new List<Flat> { a, tip, b };
            Stroke(head, 2 * around * unit, ink, place, true);
        }
        Stroke(_line, wide * unit, color, place, false);
        Triangle(place(a), place(tip), place(b), color);
    }

    void Stroke(List<Flat> line, float wide, Color color, Func<Flat, Vector3> place, bool closed)
    {
        for (int i = 0; i < line.Count; i++)
        {
            var p = line[i];
            const int parts = 10;
            for (int k = 0; k < parts; k++)
            {
                var (s1, c1) = MathF.SinCos(MathF.Tau * k / parts);
                var (s2, c2) = MathF.SinCos(MathF.Tau * (k + 1) / parts);
                Triangle(place(p), place(p + new Flat(c1, s1) * wide / 2), place(p + new Flat(c2, s2) * wide / 2), color);
            }
            if (i + 1 == line.Count && !closed) break;
            var q = line[(i + 1) % line.Count];
            if (q == p) continue;
            var n = Flat.Normalize(new Flat(q.Y - p.Y, p.X - q.X)) * wide / 2;
            Triangle(place(p + n), place(q + n), place(q - n), color);
            Triangle(place(p + n), place(q - n), place(p - n), color);
        }
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        if (_count + 3 > _corners.Length) Array.Resize(ref _corners, _corners.Length * 2);
        (_corners[_count], _corners[_count + 1], _corners[_count + 2]) = (new(a, color), new(b, color), new(c, color));
        _count += 3;
    }

    // ------------------------------------------------------------ 2: an arrow with depth

    static readonly Flat[] Shape = [new(-.2f, -1), new(.2f, -1), new(.2f, .12f), new(.62f, .12f), new(0, 1), new(-.62f, .12f), new(-.2f, .12f)];
    const float Thick = .13f;

    static Flat[] Grown(Flat[] shape, float by)
    {
        var grown = new Flat[shape.Length];
        for (int i = 0; i < shape.Length; i++)
        {
            Flat before = shape[(i + shape.Length - 1) % shape.Length], here = shape[i], after = shape[(i + 1) % shape.Length];
            Flat n1 = Flat.Normalize(new(here.Y - before.Y, before.X - here.X)), n2 = Flat.Normalize(new(after.Y - here.Y, here.X - after.X));
            grown[i] = here + (n1 + n2) * by / (1 + Flat.Dot(n1, n2));
        }
        return grown;
    }

    static readonly Flat[] Hull = Grown(Shape, .075f), White = Grown(Shape, -.03f), Inside = Grown(Shape, -.095f);

    /// <summary>Lies flat and points ahead while the turn is far, swings to its side and rises to face the driver as it comes. swing: radians, left is positive.</summary>
    void Solid(Point picture, float unit, float swing, float rise)
    {
        var whole = _device.Viewport;
        int wide = (int)(250 * unit), high = (int)(112 * unit);
        _device.Viewport = new Viewport(picture.X / 2 - wide / 2, (int)(4 * unit), wide, high);
        var eye = new Vector3(0, -5.4f, 3.1f);
        var world = Matrix.CreateRotationZ(swing) * Matrix.CreateRotationX(rise);
        _paint.World = world;
        _paint.View = Matrix.CreateLookAt(eye, new Vector3(0, 0, .12f), Vector3.UnitZ);
        _paint.Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(19), (float)wide / high, .1f, 50);
        _count = 0;
        // the ink line around it: the same shape, larger, behind everything
        Face(Hull, Thick + .075f, Panels.Ink);
        for (int i = 0; i < Hull.Length; i++) Side(Hull, i, Thick + .075f, Panels.Ink);
        // its sides in two shades, the far ones first
        var light = Vector3.Normalize(new Vector3(-.55f, -.35f, .75f));
        var sides = new List<(float Far, int Edge, Color Color)>();
        for (int i = 0; i < Shape.Length; i++)
        {
            Flat a = Shape[i], b = Shape[(i + 1) % Shape.Length];
            var out_ = Vector3.TransformNormal(Vector3.Normalize(new Vector3(b.Y - a.Y, a.X - b.X, 0)), world);
            var middle = Vector3.Transform(new Vector3((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0), world);
            if (Vector3.Dot(out_, eye - middle) <= 0) continue;
            sides.Add((Vector3.Distance(eye, middle), i, Vector3.Dot(out_, light) > .1f ? PinkMid : PinkShade));
        }
        sides.Sort((x, y) => y.Far.CompareTo(x.Far));
        foreach (var (_, edge, color) in sides) Side(Shape, edge, Thick, color);
        // its top: the pink of the line on the maps with its white edge, inside a line of ink
        Face(Shape, Thick, Panels.Ink);
        Face(White, Thick, Color.White);
        Face(Inside, Thick, Pink);
        Paint();
        _device.Viewport = whole;
    }

    void Face(Flat[] shape, float z, Color color)
    {
        Vector3 P(int i) => new(shape[i].X, shape[i].Y, z);
        Triangle(P(0), P(1), P(2), color);
        Triangle(P(0), P(2), P(6), color);
        Triangle(P(3), P(4), P(5), color);
    }

    void Side(Flat[] shape, int i, float z, Color color)
    {
        Flat a = shape[i], b = shape[(i + 1) % shape.Length];
        Triangle(new(a.X, a.Y, z), new(b.X, b.Y, z), new(b.X, b.Y, -z), color);
        Triangle(new(a.X, a.Y, z), new(b.X, b.Y, -z), new(a.X, a.Y, -z), color);
    }

    // ------------------------------------------------------------ 3: paint on the road

    /// <summary>Chevrons on the road through the corner, in the pink of the line on the maps. Called while the scene is drawn. Returns its draw calls.</summary>
    public int Road(TurnAhead.Turn turn, List<(Flat At, Flat Way)> marks, Flat origin, Func<Flat, float> ground)
    {
        _count = 0;
        foreach (var (at, way) in marks)
        {
            float here = ground(at), rises = (ground(at + way) - ground(at - way)) / 2;
            Vector3 Place(Flat p) => new(p.X - turn.At.X, p.Y - turn.At.Y, here + Flat.Dot(p - at, way) * rises);
            Flat across = new(way.Y, -way.X);
            _line.Clear();
            _line.Add(at - way * .9f + across * 1.1f);
            _line.Add(at + way * .7f);
            _line.Add(at - way * .9f - across * 1.1f);
            Stroke(_line, .8f, Panels.Ink, Place, false);
            Stroke(_line, .66f, Color.White, Place, false);
            Stroke(_line, .4f, Pink, Place, false);
        }
        if (_count == 0) return 0;
        (_device.BlendState, _device.DepthStencilState) = (BlendState.AlphaBlend, DepthStencilState.DepthRead);
        _at.SetValue(new Vector3(turn.At.X - origin.X, turn.At.Y - origin.Y, 0));
        _road.Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _corners, 0, _count / 3);
        _count = 0;
        Draws++;
        return 1;
    }
}
