using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>The drops and splashes of Rain on the graphics card, and the grains of Hail: one draw call for each that falls.</summary>
public sealed class RainBuffers : IDisposable
{
    internal static readonly VertexDeclaration LineLook = new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1), new VertexElement(16, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 2));
    static readonly RasterizerState Faces = new() { CullMode = CullMode.None, MultiSampleAntiAlias = true, DepthClipEnable = OperatingSystem.IsBrowser() };      // drops may be closer than the first surface
    /// <summary>After so many cells the grains that the shader paints on the ground repeat, as Cel.fx has it.</summary>
    const int Cells = 1024;
    readonly GraphicsDevice _device;
    readonly VertexBuffer _quad;
    readonly IndexBuffer _index;
    readonly VertexBufferBinding[] _bind = new VertexBufferBinding[2];
    readonly EffectParameter _color, _lies, _white, _decksAt, _deckMap;
    readonly Kind _rain, _hail;
    readonly HailDecks _above = new();
    Texture2D? _decks;
    HalfVector2[] _part = [];

    /// <summary>How much hail lies on the ground, 0 to 1. More than 0: the ground gets white, also far away, see Hailed in Cel.fx.</summary>
    public float Lies { get; private set; }

    /// <summary>How many drops, grains and splashes there are in the picture.</summary>
    public int Count => _rain.Count + _hail.Count;

    /// <summary>What falls, and how it is drawn.</summary>
    sealed class Kind(GraphicsDevice device, EffectPass pass)
    {
        public readonly EffectPass Pass = pass;
        public DynamicVertexBuffer? Places;
        public RainLine[] Lines = [];
        public int Count;
        public Vector4 Color;

        public void Room(int most)
        {
            if (Lines.Length == most) return;
            Places?.Dispose();
            Lines = new RainLine[most];
            Places = most == 0 ? null : new DynamicVertexBuffer(device, LineLook, VulkanSpike.Some(most), BufferUsage.WriteOnly);
        }

        public void Take(int count, System.Numerics.Vector3 color)
        {
            (Count, Color) = (count, new Vector4(color, 1));
            if (count > 0) Places!.SetData(Lines, 0, count, SetDataOptions.Discard);
        }
    }

    public RainBuffers(GraphicsDevice device, Effect fx)
    {
        _device = device;
        (_rain, _hail, _color) = (new(device, fx.Techniques["Rain"].Passes[0]), new(device, fx.Techniques["Hail"].Passes[0]), fx.Parameters["RainColor"]);
        (_lies, _white) = (fx.Parameters["HailLies"], fx.Parameters["HailWhite"]);
        (_decksAt, _deckMap) = (fx.Parameters["DecksAt"], fx.Parameters["DeckMap"]);
        _quad = new VertexBuffer(device, new VertexDeclaration(new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0)), VulkanSpike.Some(4), BufferUsage.WriteOnly);
        _quad.SetData(new[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0) });
        _index = new IndexBuffer(device, IndexElementSize.SixteenBits, VulkanSpike.Some(6), BufferUsage.WriteOnly);
        _index.SetData(new ushort[] { 0, 1, 2, 2, 1, 3 });
    }

    public void Dispose()
    {
        _quad.Dispose();
        _index.Dispose();
        _rain.Places?.Dispose();
        _hail.Places?.Dispose();
        _decks?.Dispose();
    }

    /// <summary>Where a coordinate of the world is among the cells of so many meters.</summary>
    internal static float Among(double at, double room) => (float)(at / room - Math.Floor(at / room / Cells) * Cells);

    /// <summary>For the next picture. As Rain.Write, and Rain.OnCar with skin and body. color: of the drops in the light of now.</summary>
    public void Take(Rain rain, RainPlan plan, Vector3 eye, Vector3 ahead, System.Numerics.Vector2 origin, RainRoofs roofs, DryBox car, float late, System.Numerics.Vector3 color, System.Numerics.Vector3 rides, RainSkin? skin, System.Numerics.Matrix4x4 body)
    {
        _rain.Room(Rain.Most(plan));
        int count = rain.Write(_rain.Lines, plan, eye.ToNumerics(), ahead.ToNumerics(), origin, roofs, car, late, rides);
        if (skin != null) count += rain.OnCar(_rain.Lines.AsSpan(count), plan, eye.ToNumerics(), skin, body, roofs, late);
        _rain.Take(count, color);
    }

    /// <summary>The same for the hail. roofs: null if there is none.</summary>
    public void Take(Hail hail, HailPlan plan, RainPlan rain, Vector3 eye, Vector3 ahead, System.Numerics.Vector2 origin, RainRoofs? roofs, DryBox car, float late, System.Numerics.Vector3 color, System.Numerics.Vector3 rides, RainSkin? skin, System.Numerics.Matrix4x4 body)
    {
        int count = 0;
        if (roofs != null && hail.Shows(plan))
        {
            _hail.Room(Hail.Most(plan, rain));
            count = hail.Write(_hail.Lines, plan, rain, eye.ToNumerics(), ahead.ToNumerics(), origin, roofs, car, late, rides);
            if (skin != null) count += hail.OnCar(_hail.Lines.AsSpan(count), plan, rain, eye.ToNumerics(), skin, body, roofs, late);
        }
        _hail.Take(count, color);
        Lies = hail.Lying(plan, rain);
        if (Lies == 0) return;
        float room = Hail.Room(plan, rain) * .39f;
        _lies.SetValue(new Vector4(Among(origin.X, room), Among(origin.Y, room), room, Lies));
        _white.SetValue(new Vector3(plan.Large / 100, .026f, .7f));
    }

    /// <summary>After Take, while hail lies: what keeps the ground clean. world: counted from origin. of: when it is another one, the world has changed. all: at once, for a single picture.</summary>
    public void Cover(World world, object of, Vector3 eye, System.Numerics.Vector2 origin, bool all)
    {
        if (Lies == 0) return;
        _decks ??= new Texture2D(_device, HailDecks.Size, HailDecks.Size, false, SurfaceFormat.HalfVector2);
        _above.Follow((double)eye.X + origin.X, (double)eye.Y + origin.Y, of, (x, y) => world.DeckAt(new((float)(x - origin.X), (float)(y - origin.Y))), (x, y, wide, high) =>
        {
            if (_part.Length < wide * high) _part = new HalfVector2[wide * high];
            for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) _part[j * wide + i] = new(_above.Map[(y + j) * HailDecks.Size + x + i].X, _above.Map[(y + j) * HailDecks.Size + x + i].Y);
            _decks.SetData(0, new Rectangle(x, y, wide, high), _part, 0, wide * high);
        }, all);
        static float Among(double at) => (float)(at / HailDecks.Size - Math.Floor(at / HailDecks.Size));
        _decksAt.SetValue(new Vector4(Among(origin.X), Among(origin.Y), (float)(_above.Middle.X - origin.X), (float)(_above.Middle.Y - origin.Y)));
        _deckMap.SetValue(_decks);
    }

    /// <summary>After everything that is solid, and its lines. Returns the number of draw calls.</summary>
    public int Draw() => Draw(_rain) + Draw(_hail);

    int Draw(Kind kind)
    {
        if (kind.Count == 0) return 0;
        _device.BlendState = BlendState.NonPremultiplied;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = Faces;
        _color.SetValue(kind.Color);
        kind.Pass.Apply();
        _bind[0] = new VertexBufferBinding(_quad);
        _bind[1] = new VertexBufferBinding(kind.Places, 0, 1);
        _device.SetVertexBuffers(_bind);
        _device.Indices = _index;
        _device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, 2, kind.Count);
        return 1;
    }
}
