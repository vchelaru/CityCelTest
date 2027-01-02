using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

// The next turn on the line (TurnAhead.cs): an arrow with depth at the top middle, which lies flat like a mark on the road ahead, points to the side of the turn and
// straightens as the car takes it, with the meters small under it.
public sealed partial class CityGame
{
    readonly TurnAhead _turnAhead = new(Panels.Turn.Seconds, Panels.Turn.AtLeast, Panels.Turn.AtMost, Panels.Turn.Past);
    TurnSign? _turnSign;

    /// <summary>What shows with the dials.</summary>
    bool Dials => !_free && Stage.Now?.Plain != true && !_runs.Plain;

    /// <summary>The turn on the sign now. The mirror of the reverse gear has the same place: while it is there, the sign isn't.</summary>
    TurnAhead.Turn? TurnOnSign => _mirror.Bottom > 0 ? null : _turnAhead.Shown;

    /// <summary>Where the sign for a turn ends with the room under it, in 1/720 of the window's height from its top: a notice and the plate of an event begin there. 0 without the sign.</summary>
    float TurnBottom => TurnOnSign != null ? Panels.Turn.Bottom + Panels.Turn.Under : 0;

    /// <summary>For tests: the turn that shows, the degrees that the arrow points to the left now, and the meters that the sign says. No meters while the mirror has its place.</summary>
    internal (TurnAhead.Turn Turn, float Points, string Says)? TurnShown => _turnAhead.Shown is { } t ? (t, (_turnSign?.Swing ?? 0) * 180 / MathF.PI, _turnSign?.Says ?? "") : null;

    /// <summary>Before the scene is drawn.</summary>
    void FollowTurn() => _turnAhead.Follow(Dials ? Line : null, MathF.Abs(_car.State.Speed));

    /// <summary>With the dials. eye: of the camera, from the origin of what is drawn.</summary>
    void DrawTurn(Point picture, Vector3 eye)
    {
        if (TurnOnSign is not { } turn) { _turnSign?.Hide(); return; }
        _turnSign ??= new TurnSign(GraphicsDevice);
        // as the camera sees a mark on the road some meters ahead of the car
        var car = _car.State;
        float down = MathF.Atan2(eye.Z - car.Height, Flat.Distance(new(eye.X, eye.Y), car.Position) + Panels.Turn.Ahead);
        _turnSign.Draw(turn, TurnAhead.Bend(turn, _turnAhead.Near, car.Heading, Panels.Turn.FirstShare), Math.Clamp(down, Panels.Turn.Flattest, Panels.Turn.Steepest), Clock, picture);
    }
}

/// <summary>Draws the arrow for the next turn over the finished picture, with a camera of its own, and the meters under it.</summary>
public sealed class TurnSign : IDisposable
{
    readonly GraphicsDevice _device;
    readonly BasicEffect _paint;
    readonly TurnArrow.Corner[] _made = new TurnArrow.Corner[TurnArrow.Most];
    readonly VertexPositionColor[] _corners = new VertexPositionColor[TurnArrow.Most];
    static readonly Color[] Paints = [Panels.Ink, Color.White, Panels.Turn.Pink, Panels.Turn.PinkSide, Panels.Turn.PinkShade];
    static readonly RenderingLibrary.Graphics.Layer Layer = new();
    static readonly string?[] Written = new string?[(int)Panels.Turn.AtMost / 10 + 1];      // the meters in tens, each written once
    readonly TextRuntime _meters;
    int _said = -1;
    double _clock = double.NaN;

    /// <summary>The meters under the arrow.</summary>
    public string Says => _meters.Visible ? _meters.Text ?? "" : "";
    /// <summary>Radians that the arrow points to the left now.</summary>
    public float Swing { get; private set; }

    public TurnSign(GraphicsDevice device)
    {
        _device = device;
        _paint = new BasicEffect(device) { VertexColorEnabled = true };
        // text that lies on the game without a plate: white with an outline of ink
        _meters = Panels.Text(Panels.Size.Small, Color.White);
        _meters.Anchor(Anchor.Top);
        (_meters.Y, _meters.OutlineThickness, _meters.Visible) = (Panels.Turn.Top + Panels.Turn.High, (int)Panels.Turn.Outline, false);
        Hud.Add(_meters, Layer);
    }

    public void Dispose() => _paint.Dispose();

    public void Hide()
    {
        if (_meters.Visible) _meters.Visible = false;
        _clock = double.NaN;
    }

    /// <summary>bend: radians that the arrow is to point to the left. down: radians that the camera looks down at it. clock: seconds of the game, which it swings and flows by.</summary>
    public void Draw(TurnAhead.Turn turn, float bend, float down, double clock, Point picture)
    {
        if (!_meters.Visible) _meters.Visible = true;
        // no number from where the turn begins
        if (DistanceText.Shown(turn.Meters) is var meters && meters != _said) (_said, _meters.Text) = (meters, meters == 0 ? "" : meters / 10 < Written.Length ? Written[meters / 10] ??= DistanceText.Of(meters) : DistanceText.Of(meters));
        Hud.Draw(Layer, picture);
        // it comes pointing ahead and swings from there, also from one turn to the next
        Swing = double.IsNaN(_clock) ? 0 : TurnAhead.Toward(Swing, bend, (float)Math.Clamp(clock - _clock, 0, .1) * Panels.Turn.Swings);
        _clock = clock;
        int count = TurnArrow.Make(_made, Swing, down, (float)(clock / Panels.Turn.FlowStep % 1));
        for (int i = 0; i < count; i++) _corners[i] = new(new(_made[i].At.X, _made[i].At.Y, _made[i].At.Z), Paints[(int)_made[i].Paint]);
        float unit = picture.Y / 720f;
        var whole = _device.Viewport;
        int wide = (int)(Panels.Turn.Wide * unit), high = (int)(Panels.Turn.High * unit);
        _device.Viewport = new Viewport(picture.X / 2 - wide / 2, (int)(Panels.Turn.Top * unit), wide, high);
        var eye = TurnArrow.Eye(down);
        _paint.World = Matrix.CreateRotationZ(Swing);
        _paint.View = Matrix.CreateLookAt(new(eye.X, eye.Y, eye.Z), Vector3.Zero, Vector3.UnitZ);
        _paint.Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(Panels.Turn.Lens), (float)wide / high, .1f, 50);
        (_device.BlendState, _device.DepthStencilState, _device.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
        _paint.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _corners, 0, count / 3);
        _device.Viewport = whole;
    }
}
