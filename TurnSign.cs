using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

// The next turn on the line (TurnAhead.cs): chevrons on the road through its corner, and a small sign at the top middle that says early to which side it goes and how far it is.
public sealed partial class CityGame
{
    readonly TurnAhead _turnAhead = new(Panels.Turn.Seconds, Panels.Turn.AtLeast, Panels.Turn.AtMost, Panels.Turn.Past);
    readonly List<(Flat At, Flat Way)> _turnMarks = new(8);
    TurnSign? _turnSign;
    int _turnPainted = -1;
    World? _turnWorld;

    /// <summary>What shows with the dials.</summary>
    bool Dials => !_free && Stage.Now?.Plain != true && !_runs.Plain;

    /// <summary>The turn on the sign now. The mirror of the reverse gear has the same place: while it is there, the sign isn't.</summary>
    TurnAhead.Turn? TurnOnSign => _mirror.Bottom > 0 ? null : _turnAhead.Shown;

    /// <summary>Where the sign for a turn ends with the room under it, in 1/720 of the window's height from its top: a notice and the plate of an event begin there. 0 without the sign.</summary>
    float TurnBottom => TurnOnSign != null ? Panels.Turn.Top + Panels.Turn.High + Panels.Turn.Under : 0;

    /// <summary>For tests: the turn that shows, how much of it the arrow has turned already (0 to 1), and the meters that the sign says.</summary>
    internal (TurnAhead.Turn Turn, float Near, string Says)? TurnShown => _turnAhead.Shown is { } t ? (t, _turnAhead.Near, _turnSign?.Says ?? "") : null;

    /// <summary>Before the scene is drawn. Returns the chevrons for it, or null while no turn shows.</summary>
    TurnSign? FollowTurn()
    {
        _turnAhead.Follow(Dials ? Line : null, MathF.Abs(_car.State.Speed));
        if (_turnAhead.Shown is not { } turn) return null;
        _turnSign ??= new TurnSign(GraphicsDevice, _fx, _scene.Palette);
        // once for each turn, and again on other ground, as the circles
        if (_turnPainted != _turnAhead.Changed || _turnWorld != _world)
        {
            (_turnPainted, _turnWorld) = (_turnAhead.Changed, _world);
            _turnAhead.Marks(_turnMarks);
            _turnSign.Paint(turn, _turnMarks, _world, _car.State.Height);
        }
        return _turnSign;
    }

    /// <summary>With the dials.</summary>
    void DrawTurn(Point picture) => _turnSign?.Draw(TurnOnSign, _turnAhead.Near, picture);
}

/// <summary>Draws the sign for the next turn, a plate with an arrow whose shaft bends further as the turn comes closer, and the chevrons on the road.</summary>
public sealed class TurnSign : IDisposable
{
    const int Round = 10;                                       // triangles of the round end of a line
    const int Most = 8 * 3 * (3 * Round + 2 * 2) * 3;           // corners of eight chevrons of three lines each

    readonly GraphicsDevice _device;
    readonly BasicEffect _flat;
    readonly EffectPass _road;
    readonly EffectParameter _at;
    readonly VertexBuffer _chevrons;
    readonly VertexPositionColor[] _corners = new VertexPositionColor[Most], _arrow = new VertexPositionColor[1024];
    VertexPositionColor[] _into;                                // what is made now
    readonly List<Flat> _line = new(24);
    int _count, _painted, _arrowCount;                          // corners in what is made now, of the chevrons, of the arrow
    Flat _around;                                               // the corners of the chevrons count from here
    (float Turned, Point Picture) _drawn = (float.NaN, default);
    static readonly RenderingLibrary.Graphics.Layer Layer = new();
    readonly ContainerRuntime _plate;
    readonly TextRuntime _meters;
    int _said = -1;
    static readonly string?[] Written = new string?[(int)Panels.Turn.AtMost / 10 + 1];      // the meters in tens, each written once

    /// <summary>The meters on the plate.</summary>
    public string Says => _plate.Visible ? _meters.Text ?? "" : "";

    public TurnSign(GraphicsDevice device, Effect fx, Palette colors)
    {
        (_device, _into) = (device, _corners);
        _flat = new BasicEffect(device) { VertexColorEnabled = true };
        (_road, _at) = (fx.Techniques["Chevrons"].Passes[0], fx.Parameters["SpotAt"]);
        _chevrons = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, VulkanSpike.Some(Most), BufferUsage.WriteOnly);
        // the plate of the guide, as the notice has it, with the arrow over the meters
        _plate = Panels.Bare();
        (_plate.Width, _plate.Height) = (Panels.Turn.Wide, Panels.Turn.High);
        _plate.Anchor(Anchor.Top);
        _plate.Y = Panels.Turn.Top;
        _plate.Visible = false;
        Panels.Panel(_plate, Panels.Corner.Plate, colors);
        _meters = Panels.Text(Panels.Size.Small, Color.White);
        _meters.Anchor(Anchor.Bottom);
        _meters.Y = -Panels.Turn.TextUp;
        _plate.AddChild(_meters);
        Hud.Add(_plate, Layer);
    }

    public void Dispose()
    {
        _flat.Dispose();
        _chevrons.Dispose();
    }

    // ------------------------------------------------------------ the sign

    /// <summary>How far the arrow is turned already: a part of the turn from the moment it shows, so that the side is known at once, and all of it where the turn begins.</summary>
    static float Share(float near) => Panels.Turn.FirstShare + (1 - Panels.Turn.FirstShare) * near * MathF.Sqrt(near);

    /// <summary>shown: null for no sign. near: see TurnAhead.Near.</summary>
    public void Draw(TurnAhead.Turn? shown, float near, Point picture)
    {
        if (_plate.Visible != (shown != null)) _plate.Visible = shown != null;
        if (shown is not { } turn) return;
        // no number from where the turn begins
        if (DistanceText.Shown(turn.Meters) is var meters && meters != _said) (_said, _meters.Text) = (meters, meters == 0 ? "" : meters / 10 < Written.Length ? Written[meters / 10] ??= DistanceText.Of(meters) : DistanceText.Of(meters));
        Hud.Draw(Layer, picture);
        // on the screen an angle grows to the right. Made anew only when it has turned by a quarter of a degree
        float turned = MathF.Round(-turn.Angle * Share(near) * 229) / 229;
        if (_drawn != (turned, picture))
        {
            _drawn = (turned, picture);
            float unit = picture.Y / 720f;
            (_into, _count) = (_arrow, 0);
            Arrow(new(picture.X / 2f, (Panels.Turn.Top + Panels.Turn.BendDown) * unit), unit, turned);
            _arrowCount = _count;
        }
        _flat.World = _flat.View = Matrix.Identity;
        _flat.Projection = Matrix.CreateOrthographicOffCenter(0, picture.X, picture.Y, 0, -1, 1);
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
        _flat.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _arrow, 0, _arrowCount / 3);
    }

    /// <summary>A white arrow whose shaft leads up and then bends. at: where the bend begins. turned: radians to the right.</summary>
    void Arrow(Flat at, float unit, float turned)
    {
        _line.Clear();
        _line.Add(at + new Flat(0, Panels.Turn.Tail * unit));
        _line.Add(at);
        float side = MathF.Sign(turned), bend = MathF.Abs(turned), round = Panels.Turn.Round;
        for (int i = 1, steps = Math.Max(1, (int)(bend / .2f)); i <= steps && bend > .01f; i++)
        {
            var (sin, cos) = MathF.SinCos(bend * i / steps);
            _line.Add(at + new Flat(side * round * (1 - cos), -round * sin) * unit);
        }
        var (s, c) = MathF.SinCos(turned);
        Flat way = new(s, -c), across = new(c, s), end = _line[^1] + way * Panels.Turn.Straight * unit;
        _line.Add(end);
        Stroke(Panels.Turn.Shaft * unit, Color.White);
        Triangle(end + across * Panels.Turn.HeadHalf * unit, end + way * Panels.Turn.Head * unit, end - across * Panels.Turn.HeadHalf * unit, Color.White);
    }

    /// <summary>The line as a band with round ends and joints, flat.</summary>
    void Stroke(float wide, Color color)
    {
        for (int i = 0; i < _line.Count; i++)
        {
            var p = _line[i];
            for (int k = 0; k < Round; k++)
            {
                var (s1, c1) = MathF.SinCos(MathF.Tau * k / Round);
                var (s2, c2) = MathF.SinCos(MathF.Tau * (k + 1) / Round);
                Triangle(p, p + new Flat(c1, s1) * wide / 2, p + new Flat(c2, s2) * wide / 2, color);
            }
            if (i + 1 == _line.Count) break;
            var q = _line[i + 1];
            if (q == p) continue;
            var n = Flat.Normalize(new Flat(q.Y - p.Y, p.X - q.X)) * wide / 2;
            Triangle(p + n, q + n, q - n, color);
            Triangle(p + n, q - n, p - n, color);
        }
    }

    void Triangle(Flat a, Flat b, Flat c, Color color)
    {
        if (_count + 3 > _into.Length) return;
        (_into[_count], _into[_count + 1], _into[_count + 2]) = (new(new(a.X, a.Y, 0), color), new(new(b.X, b.Y, 0), color), new(new(c.X, c.Y, 0), color));
        _count += 3;
    }

    // ------------------------------------------------------------ the chevrons

    /// <summary>
    /// Makes the chevrons of a turn, which lie on the road like paint and are hidden by cars and houses: in the pink of the line on the maps with its white edge, inside a line
    /// of ink. marks: where on the line, and its direction there. height: of the car, for a turn that doesn't know its own. Once for each turn.
    /// </summary>
    public void Paint(TurnAhead.Turn turn, List<(Flat At, Flat Way)> marks, World world, float height)
    {
        // the road of the turn, and not a deck above it
        float below = float.IsNaN(turn.Height) ? height + 4 : turn.Height + 1.5f;
        (_around, _into, _count) = (turn.Begins, _corners, 0);
        for (int m = 0; m < marks.Count; m++)
        {
            var (at, way) = marks[m];
            float here = world.GroundAt(at, below).Height, rises = (world.GroundAt(at + way, below).Height - world.GroundAt(at - way, below).Height) / 2;
            Flat middle = at - _around, across = new(way.Y, -way.X);
            _line.Clear();
            _line.Add(middle - way * Panels.Turn.Back + across * Panels.Turn.Across);
            _line.Add(middle + way * Panels.Turn.Ahead);
            _line.Add(middle - way * Panels.Turn.Back - across * Panels.Turn.Across);
            int first = _count;
            Stroke(Panels.Turn.InkLine, Panels.Ink);
            Stroke(Panels.Turn.WhiteLine, Color.White);
            Stroke(Panels.Turn.PinkLine, Panels.Turn.Pink);
            // each lies in the slope of the road under it
            for (int i = first; i < _count; i++)
                _corners[i].Position.Z = here + ((_corners[i].Position.X - middle.X) * way.X + (_corners[i].Position.Y - middle.Y) * way.Y) * rises;
        }
        _painted = _count;
        if (_painted > 0) _chevrons.SetData(_corners, 0, _painted);
    }

    /// <summary>Into the scene, after the circles on the ground. Returns its draw calls.</summary>
    public int DrawRoad(Flat origin)
    {
        if (_painted == 0) return 0;
        var culled = _device.RasterizerState;
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.DepthRead, RasterizerState.CullNone);
        _at.SetValue(new Vector3(_around.X - origin.X, _around.Y - origin.Y, 0));
        _road.Apply();
        _device.SetVertexBuffer(_chevrons);
        _device.DrawPrimitives(PrimitiveType.TriangleList, 0, _painted / 3);
        _device.RasterizerState = culled;
        return 1;
    }
}
