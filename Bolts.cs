using Daylight;
using Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>Puts each strike of Lightning somewhere in the world, draws its bolt flat white with a pale rim, and gives its light to the sky, the clouds and everything below. Nothing is drawn while there is none.</summary>
public sealed class Bolts : IDisposable
{
    const float Thinnest = 1.7f, Rim = 1.5f;                          // pixels of a picture 720 high
    const float Aside = 40 * MathF.PI / 180;                          // how far the button's one is from the middle of the picture at most
    static readonly Color White = new(255, 255, 255), Pale = new(168, 180, 255);
    static readonly Vector3 Cool = new(.84f, .90f, 1);

    readonly GraphicsDevice _device;
    readonly EffectPass _pass;
    readonly EffectParameter _heart, _glow;
    readonly DynamicVertexBuffer _buffer;
    VertexPositionColor[] _corners = new VertexPositionColor[6144];
    readonly Look _lit = new();
    bool _glows;

    public Lightning Lightning { get; }

    public Bolts(GraphicsDevice device, Effect fx, Lightning lightning)
    {
        (_device, Lightning, _pass) = (device, lightning, fx.Techniques["Bolt"].Passes[0]);
        (_heart, _glow) = (fx.Parameters["FlashAt"], fx.Parameters["FlashLight"]);
        _buffer = new(device, VertexPositionColor.VertexDeclaration, _corners.Length, BufferUsage.WriteOnly);
        _glow.SetValue(Vector4.Zero);
    }

    public void Dispose() => _buffer.Dispose();

    /// <summary>Somewhere around the eye, that of the button in front of it. It comes from the closest cloud there, or without one from as high as clouds are. car: what it never hits. heading: where the picture looks to.</summary>
    internal static void Put(Strike s, LightningSettings settings, CloudField.Cloud[] field, CloudSky sky, Flat drifted, CloudLift? lift, HillShade? hills, Flat eye, float heading, Flat car)
    {
        var luck = s.Luck(0);
        float turn = s.Asked ? heading + Aside * (.55f * luck.NextSingle() - .1f) : luck.NextSingle() * MathF.Tau, share = luck.NextSingle();
        float far = s.Asked ? MathHelper.Lerp(900, 1800, share) : MathHelper.Lerp(settings.Near, settings.Far, share), foot = sky.Foot;
        var wanted = far * new Flat(MathF.Cos(turn), MathF.Sin(turn));
        var top = wanted;
        float best = s.Asked ? 500 : 1500, deep = 60;
        foreach (var c in field)
        {
            // its closest place under a cloud, well inside of the outline
            if (Clouds.Stands(c, 0, 1.1f, sky, lift, eye, drifted, 0, 1e6f, out var off) < .5f) continue;
            var to = wanted - new Flat(off.X, off.Y);
            float reach = Math.Min(c.Size.X, c.Size.Y) * (s.Inside ? .2f : .5f), away = to.Length() - reach;
            if (away >= best) continue;
            best = Math.Max(away, 0);
            (top, foot, deep) = (away > 0 ? wanted - to * (away / to.Length()) : wanted, off.Z, c.Size.Z * (s.Inside ? .4f : .12f));
            if (best == 0) break;
        }
        if (top.Length() < settings.Near) top = settings.Near * (top.Length() > 1 ? Flat.Normalize(top) : Flat.Normalize(wanted));
        var ground = top;
        if (!s.Inside)
        {
            float a = luck.NextSingle() * MathF.Tau;
            ground += (foot * .3f * luck.NextSingle()) * new Flat(MathF.Cos(a), MathF.Sin(a));
            foreach (var from in new[] { default, car - eye })
                if (Flat.Distance(ground, from) < settings.Near) ground = from + settings.Near * (ground == from ? Flat.UnitX : Flat.Normalize(ground - from));
        }
        var up = top - ground;
        // a little into the ground, because the land is only known roughly
        s.Put(eye + ground, new(up.X, up.Y, foot + deep), Ground(hills, eye + ground) - 8, ground.Length(), settings.BoltWidth);
    }

    static float Ground(HillShade? hills, Flat at)
    {
        if (hills == null) return 0;
        double u = Math.Clamp((at.X - hills.X0) / hills.Step, 0, hills.Nx - 1.001), v = Math.Clamp((at.Y - hills.Y0) / hills.Step, 0, hills.Ny - 1.001);
        int i = (int)u, j = (int)v;
        float H(int x, int y) => hills.Rough[y * hills.Nx + x];
        return MathHelper.Lerp(MathHelper.Lerp(H(i, j), H(i + 1, j), (float)(u - i)), MathHelper.Lerp(H(i, j + 1), H(i + 1, j + 1), (float)(u - i)), (float)(v - j));
    }

    /// <summary>Before the picture: the colors of the hour in the light of a flash, and the clouds around it. origin: what the shaders count from.</summary>
    public Look Shine(Look look, double hour, Flat origin)
    {
        float light = Lightning.Light(1 - SunPath.Strength(hour));
        if (light <= 0)
        {
            if (_glows) _glow.SetValue(Vector4.Zero);
            _glows = false;
            return look;
        }
        var s = Lightning.Now.MaxBy(Lightning.Light)!;
        var at = s.Where - origin;
        _heart.SetValue(new Vector4(at.X + s.Heart.X, at.Y + s.Heart.Y, s.Heart.Z, 1f / 650));
        _glow.SetValue(new Vector4(Cool, s.Light(Lightning.Time)));
        _glows = true;
        _lit.Blend(look, look, 0);
        var cool = Cool.ToNumerics();
        for (int i = 0; i < Look.Bands; i++) _lit.Sky[i] = System.Numerics.Vector3.Lerp(look.Sky[i], cool, light * .55f);
        // the most in the shade, so that everything gets flat and pale
        System.Numerics.Vector4 More(float by) => new(cool * by * light, 0);
        _lit.Light += More(.35f);
        _lit.Mid += More(.5f);
        _lit.Shadow += More(.65f);
        _lit.Clouds += More(.3f);
        _lit.Mountain += More(.5f);
        return _lit;
    }

    /// <summary>Into the scene, after the sky: what stands in front hides it. pixelsPerMeter: at 1 m, in a picture 720 high. Returns the number of draw calls.</summary>
    public int Draw(Flat origin, Vector3 eye, float pixelsPerMeter)
    {
        if (Lightning.Now.Count == 0) return 0;
        int n = 0;
        foreach (bool rim in new[] { true, false })                    // all rims first, so that no branch cuts through the white
            foreach (var s in Lightning.Now)
            {
                float left = s.Width(Lightning.Time);
                if (left <= 0) continue;
                var from = new Vector3(s.Where.X - origin.X, s.Where.Y - origin.Y, 0) - eye;
                foreach (var line in s.Bolt) n = Line(n, line, from, left, rim, pixelsPerMeter);
            }
        if (n == 0) return 0;
        _buffer.SetData(_corners, 0, n, SetDataOptions.Discard);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SetVertexBuffer(_buffer);
        _pass.Apply();
        _device.DrawPrimitives(PrimitiveType.TriangleList, 0, n / 3);
        return 1;
    }

    /// <summary>A band along the line that faces the eye.</summary>
    int Line(int n, BoltLine line, Vector3 from, float left, bool rim, float pixelsPerMeter)
    {
        var p = line.Points;
        var color = rim ? Pale : White;
        Vector3 a0 = default, b0 = default;
        for (int i = 0; i < p.Length; i++)
        {
            Vector3 at = from + p[i];
            var along = Vector3.Normalize((Vector3)(p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(i - 1, 0)]));
            var side = Vector3.Normalize(Vector3.Cross(along, at));
            float pixel = at.Length() / pixelsPerMeter;
            float half = Math.Max(line.Wide * MathHelper.Lerp(1, line.EndsAt, i / (p.Length - 1f)), Thinnest * pixel) / 2 * left;
            if (rim) half += Math.Max(Rim * pixel, line.Wide * .3f) * left;
            Vector3 a = at - side * half, b = at + side * half;
            if (i > 0 && n + 6 <= _corners.Length)
                foreach (var corner in (ReadOnlySpan<Vector3>)[a0, b0, a, a, b0, b]) _corners[n++] = new(corner, color);
            (a0, b0) = (a, b);
        }
        return n;
    }
}
