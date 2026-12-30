using System.Runtime.InteropServices;
using CityGen;
using Daylight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The shade of mountains at this hour, for the shaders and for who asks at a place. It is worked out for the sun every few minutes of the day, ahead of time and beside the game,
/// and in between it goes smoothly from one to the next.
/// </summary>
sealed class HillMap(GraphicsDevice device, Effect fx) : IDisposable
{
    const double Every = .02;                                        // hours: the sun moves by a quarter of a degree. Further apart, the border visibly changes its speed at each
    readonly EffectParameter _map = fx.Parameters["HillMap"], _at = fx.Parameters["HillAt"], _size = fx.Parameters["HillSize"], _step = fx.Parameters["HillStep"], _blend = fx.Parameters["HillBlend"];
    readonly Dictionary<int, Task<HillShade.Reach>> _known = new();
    readonly Texture2D[] _maps = new Texture2D[2];                   // in turns: the graphics card may still read the last one
    Texture2D? _none;
    uint[] _both = [];
    HillShade? _hills;
    int _shown = int.MinValue;
    float _share;
    (HillShade.Reach From, HillShade.Reach To)? _now;

    /// <summary>The land around the car. Null: a level one.</summary>
    public HillShade? Hills
    {
        set
        {
            if (_hills == value) return;
            _hills = value;
            _known.Clear();
            _shown = int.MinValue;
        }
    }

    Task<HillShade.Reach> Ask(int n)
    {
        if (!_known.TryGetValue(n, out var task)) _known[n] = task = Beside.Do(_hills!.Steps(SunPath.Top(Math.Clamp(n * Every, SunPath.Rise, SunPath.Set))));
        return task;
    }

    /// <summary>sun: false when no light comes from it.</summary>
    public void SetTime(double hour, bool sun)
    {
        _now = null;
        if (_hills == null || !sun) return;
        int n = (int)Math.Floor(hour / Every);
        _share = (float)(hour / Every - n);
        _now = (Beside.Wait(Ask(n)), Beside.Wait(Ask(n + 1)));
        Ask(n + 2);
        if (_shown == n) return;
        _shown = n;
        foreach (int old in _known.Keys.Where(k => k < n - 1 || k > n + 2).ToArray()) _known.Remove(old);
        var (from, to) = (_now.Value.From.Top, _now.Value.To.Top);
        if (_both.Length != from.Length) _both = new uint[from.Length];
        var halves = MemoryMarshal.Cast<uint, Half>(_both.AsSpan());
        for (int i = 0; i < from.Length; i++) (halves[2 * i], halves[2 * i + 1]) = (from[i], to[i]);
        (_maps[0], _maps[1]) = (_maps[1], _maps[0]);
        if (_maps[0]?.Width != _hills.Nx || _maps[0].Height != _hills.Ny)
        {
            _maps[0]?.Dispose();
            _maps[0] = new(device, _hills.Nx, _hills.Ny, false, SurfaceFormat.HalfVector2);
        }
        _maps[0].SetData(_both);
    }

    /// <summary>For the shaders. origin: the point of the world that they count from.</summary>
    public void Apply(Flat origin)
    {
        if (_now == null)
        {
            if (_none == null) (_none = new(device, 1, 1, false, SurfaceFormat.HalfVector2)).SetData([new Microsoft.Xna.Framework.Graphics.PackedVector.HalfVector2(HillShade.None, HillShade.None)]);
            _map.SetValue(_none);
            _size.SetValue(Vector2.One);
            _step.SetValue(1f);                                      // a shader divides by it
            return;
        }
        _map.SetValue(_maps[0]);
        _at.SetValue(new Vector2((float)(_hills!.X0 - _hills.Step / 2 - origin.X), (float)(_hills.Y0 - _hills.Step / 2 - origin.Y)));       // the corner of the picture, half a square off the first point
        _size.SetValue(new Vector2(1f / _hills.Nx, 1f / _hills.Ny));
        _step.SetValue((float)_hills.Step);
        _blend.SetValue(_share);
    }

    /// <summary>Whether a place in the world lies in the shade of a hill.</summary>
    public bool Shades(Flat at, float height) => _now is var (from, to) && height < MathHelper.Lerp(from.At(at.X, at.Y), to.At(at.X, at.Y), _share);

    /// <summary>Another number for every place of the sun that the shade was worked out for. Null: there is none.</summary>
    public int? Shown => _now == null ? null : _shown;

    /// <summary>
    /// Whether all that stands around a place, up to a height, is in the shade of hills until Shown changes. Its own shadow then falls where the hill's does already.
    /// Just behind the border it could reach out of it, because the light comes from lower than the top of the sun's disc: by so little that nobody sees it is missing.
    /// </summary>
    public bool Covers(Flat middle, Flat half, float top)
    {
        if (_now is not var (from, to)) return false;
        top += 2;                                                    // from one corner of the shade to the next it is not quite even
        foreach (var (x, y) in Corners)
        {
            var at = middle + half * new Flat(x, y);
            if (top > from.At(at.X, at.Y) || top > to.At(at.X, at.Y)) return false;
        }
        return true;
    }
    static readonly (int, int)[] Corners = [(0, 0), (-1, -1), (1, -1), (-1, 1), (1, 1)];

    public void Dispose()
    {
        foreach (var t in _maps.Append(_none)) t?.Dispose();
    }
}
