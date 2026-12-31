using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// Instanced draws with fewer calls into OpenGL than MonoGame makes. For every draw MonoGame sets all vertex attributes again and sends both blocks of uniforms, changed or not:
/// 21 calls and 7 KB on a desktop, 47 calls in a browser. Here a vertex array object keeps the attributes of a model, so a draw is: bind it, point at the first copy, draw, bind
/// MonoGame's again.
///
/// It only uses what MonoGame shows to everybody, and OpenGL itself. MonoGame draws the first draw after every change (CelRenderer.Apply, or another depth, blend or
/// rasterizer state), and so sets the program, the uniforms, the textures and the states as it always does. The draws that follow with nothing changed are drawn here. What a shader
/// needs from a kind of vertex, and which buffer of OpenGL belongs to a model, is read back from OpenGL after MonoGame has drawn it once.
/// Whenever something is not as expected (another draw in between, a function that is missing, an unknown buffer), Draw returns false and MonoGame draws.
///
/// MonoGame's own copy of the state stays true: attributes and the index buffer belong to the bound vertex array object, and MonoGame's is bound again after each draw.
/// The buffer for vertices that is bound last isn't part of it, and MonoGame binds its own before every use.
/// </summary>
sealed unsafe class OwnDraws(GraphicsDevice device)
{
    /// <summary>
    /// Off: MonoGame draws everything, also with --monogame-draws. On where it was tried: in a browser and on Windows. --own-draws switches it on elsewhere; on a Mac nobody has run
    /// PictureTests.Own_draws_give_the_same_pixels_as_MonoGames_and_are_really_used yet. See PERFORMANCE.md.
    /// </summary>
    internal static bool On = OperatingSystem.IsBrowser() || OperatingSystem.IsWindows();
    /// <summary>What was drawn here since the last Count, which MonoGame's Metrics don't have.</summary>
    internal int Draws, Triangles;
    /// <summary>For tests: whether it drew anything at all, so that nobody thinks it is on while a renamed function has switched it off.</summary>
    internal static long Drawn;
    /// <summary>How often it asked OpenGL what MonoGame had set: once for each new model and shader.</summary>
    internal static long Learned;
    /// <summary>Why it draws nothing, or null.</summary>
    internal static string? Off { get; private set; }

    EffectPass? _pass;                       // the last one applied, if nobody else has drawn since
    bool _changed = true;                    // since MonoGame drew last
    long _count;                             // MonoGame's draws when we looked last
    DepthStencilState? _depth;
    BlendState? _blend;
    RasterizerState? _raster;
    Color _factor;

    readonly record struct Attribute(uint At, int Size, uint Type, byte Normalized, int Stride, nint Offset, uint Step);
    /// <summary>What a shader reads from a kind of vertex and from a copy. Bad: it wasn't understood, MonoGame draws those.</summary>
    sealed class Layout(Attribute[] own, Attribute[] each, bool bad = false)
    {
        public readonly Attribute[] Own = own, Each = each;
        public readonly bool Bad = bad;
    }
    sealed class Made(uint name, uint places) { public readonly uint Name = name, Places = places; public int Start = -1; }

    readonly Dictionary<(EffectPass, VertexDeclaration), Layout> _layouts = new();
    readonly Dictionary<GraphicsResource, uint> _names = new();
    readonly Dictionary<(VertexBuffer, IndexBuffer, VertexBuffer, Layout), Made> _made = new();
    readonly List<(VertexBuffer, IndexBuffer, VertexBuffer, Layout)> _gone = new();
    readonly List<GraphicsResource> _lost = new();
    int _draws;

    /// <summary>After pass.Apply().</summary>
    public void Applied(EffectPass pass) => (_pass, _changed, _count) = (pass, true, device.Metrics.DrawCount);

    bool Same() => !_changed && ReferenceEquals(device.DepthStencilState, _depth) && ReferenceEquals(device.BlendState, _blend) && ReferenceEquals(device.RasterizerState, _raster) && device.BlendFactor == _factor;

    /// <summary>first: index. start: the first copy in places. False: it didn't draw, and MonoGame has to, followed by Drew.</summary>
    public bool Draw(VertexBuffer vertices, IndexBuffer indices, VertexBuffer places, int start, int first, int triangles, int count)
    {
        if (!On || Off != null) return false;
        if (device.Metrics.DrawCount != _count) _pass = null;            // somebody else drew: which shader and which uniforms are set isn't known until the next Apply
        if (_pass == null || !Same()) return false;
        if (!_layouts.TryGetValue((_pass, vertices.VertexDeclaration), out var layout) || layout.Bad) return false;
        if (!_made.TryGetValue((vertices, indices, places, layout), out var made))
        {
            if (!_names.TryGetValue(vertices, out uint v) || !_names.TryGetValue(indices, out uint i) || !_names.TryGetValue(places, out uint p)) return false;
            uint name;
            _gen(1, &name);
            Called(_callsGen);
            Bind(name);
            _bindBuffer(ElementArrayBuffer, i);
            _bindBuffer(ArrayBuffer, v);
            Called(_callsBuffer, 2);
            foreach (var a in layout.Own) Point(a, 0);
            foreach (var a in layout.Each) { _enable(a.At); _divisor(a.At, a.Step); }
            Called(_callsEnable, layout.Each.Length);
            Called(_callsDivisor, layout.Each.Length);
            _made[(vertices, indices, places, layout)] = made = new(name, p);
        }
        else Bind(made.Name);
        if (made.Start != start)
        {
            _bindBuffer(ArrayBuffer, made.Places);
            Called(_callsBuffer);
            foreach (var a in layout.Each)
            {
                _pointer(a.At, a.Size, a.Type, a.Normalized, a.Stride, (void*)(a.Offset + (nint)start * a.Stride));
                Called(_callsPointer);
            }
            made.Start = start;
        }
        bool wide = indices.IndexElementSize == IndexElementSize.ThirtyTwoBits;
        _drawInstanced(TrianglesMode, triangles * 3, wide ? UnsignedInt : UnsignedShort, (void*)((nint)first * (wide ? 4 : 2)), count);
        Called(_callsDraw);
        Bind(_theirs);
        Draws++;
        Triangles += triangles * count;
        Drawn++;
        if (++_draws % 4096 == 0) Sweep();
        return true;

        void Point(in Attribute a, int from)
        {
            _enable(a.At);
            _pointer(a.At, a.Size, a.Type, a.Normalized, a.Stride, (void*)(a.Offset + (nint)from * a.Stride));
            _divisor(a.At, a.Step);
            Called(_callsEnable);
            Called(_callsPointer);
            Called(_callsDivisor);
        }
    }

    void Bind(uint array)
    {
        _bind(array);
        Called(_callsBind);
    }

    /// <summary>MonoGame has just drawn this, with the pass of Applied.</summary>
    public void Drew(VertexBuffer vertices, IndexBuffer indices, VertexBuffer places, int start)
    {
        bool others = device.Metrics.DrawCount != _count + 1;
        _count = device.Metrics.DrawCount;
        if (others) _pass = null;
        if (!On || Off != null || _pass == null) return;
        (_changed, _depth, _blend, _raster, _factor) = (false, device.DepthStencilState, device.BlendState, device.RasterizerState, device.BlendFactor);
        if (!_began && !Begin()) return;
        bool known = _layouts.TryGetValue((_pass, vertices.VertexDeclaration), out var had);
        if (known && (had!.Bad || _names.ContainsKey(vertices) && _names.ContainsKey(indices) && _names.ContainsKey(places))) return;
        Learned++;
        int index;
        _getInteger(0x8895, &index);
        if (known)
        {
            // only the buffers are new: three questions in place of seventy, which a browser answers slowly
            int own0, each0;
            _getAttribute(had!.Own[0].At, 0x889F, &own0);
            _getAttribute(had.Each[0].At, 0x889F, &each0);
            if (own0 != 0 && each0 != 0 && index != 0) (_names[vertices], _names[indices], _names[places]) = ((uint)own0, (uint)index, (uint)each0);
            return;
        }
        // what MonoGame has set for this draw
        List<Attribute> own = new(), each = new();
        uint v = 0, p = 0;
        bool bad = false;
        for (uint at = 0; at < 16; at++)
        {
            int enabled, size, type, normalized, stride, buffer, step;
            void* pointer;
            _getAttribute(at, 0x8622, &enabled);
            if (enabled == 0) continue;
            _getAttribute(at, 0x8623, &size);
            _getAttribute(at, 0x8624, &stride);
            _getAttribute(at, 0x8625, &type);
            _getAttribute(at, 0x886A, &normalized);
            _getAttribute(at, 0x889F, &buffer);
            _getAttribute(at, 0x88FE, &step);
            _getPointer(at, 0x8645, &pointer);
            if (step == 0)
            {
                bad |= v != 0 && v != (uint)buffer || stride != vertices.VertexDeclaration.VertexStride;
                v = (uint)buffer;
                own.Add(new(at, size, (uint)type, (byte)normalized, stride, (nint)pointer, 0));
            }
            else
            {
                bad |= p != 0 && p != (uint)buffer || stride != places.VertexDeclaration.VertexStride;
                p = (uint)buffer;
                each.Add(new(at, size, (uint)type, (byte)normalized, stride, (nint)pointer - (nint)start * stride, (uint)step));
            }
        }
        bad |= v == 0 || p == 0 || index == 0;
        _layouts[(_pass, vertices.VertexDeclaration)] = new(own.ToArray(), each.ToArray(), bad);
        if (bad) Console.Error.WriteLine($"OwnDraws: not understood, MonoGame draws it: {vertices.Name} with {own.Count} and {each.Count} attributes, buffers {v} {p} {index}");
        if (bad) return;
        (_names[vertices], _names[indices], _names[places]) = (v, (uint)index, p);
    }

    /// <summary>Before each frame.</summary>
    public void Count() => Draws = Triangles = 0;

    /// <summary>Buffers that are gone take their vertex array objects along.</summary>
    void Sweep()
    {
        _gone.Clear();
        foreach (var key in _made.Keys) if (key.Item1.IsDisposed || key.Item2.IsDisposed || key.Item3.IsDisposed) _gone.Add(key);
        foreach (var key in _gone)
        {
            uint name = _made[key].Name;
            _delete(1, &name);
            _made.Remove(key);
        }
        _lost.Clear();
        foreach (var buffer in _names.Keys) if (buffer.IsDisposed) _lost.Add(buffer);
        foreach (var buffer in _lost) _names.Remove(buffer);
    }

    // ---- OpenGL, looked up as MonoGame looks its own functions up: through SDL, which it has loaded on a desktop and which is linked into the page
    const uint ArrayBuffer = 0x8892, ElementArrayBuffer = 0x8893, TrianglesMode = 4, UnsignedShort = 0x1403, UnsignedInt = 0x1405;
    static bool _began;
    static uint _theirs;
    static delegate* unmanaged<int, uint*, void> _gen, _delete;
    static delegate* unmanaged<uint, void> _bind, _enable;
    static delegate* unmanaged<uint, uint, void> _bindBuffer, _divisor;
    static delegate* unmanaged<uint, int, uint, byte, int, void*, void> _pointer;
    static delegate* unmanaged<uint, int, uint, void*, int, void> _drawInstanced;
    static delegate* unmanaged<uint, uint, int*, void> _getAttribute;
    static delegate* unmanaged<uint, uint, void**, void> _getPointer;
    static delegate* unmanaged<uint, int*, void> _getInteger;
    static delegate* unmanaged<uint> _getError;
    static int _callsGen = -1, _callsBind, _callsBuffer, _callsEnable, _callsPointer, _callsDivisor, _callsDraw;

    static void Called(int which, int times = 1)
    {
        if (GlCalls.On) GlCalls.Counts[which] += times;
    }

    [DllImport("mgruntime", EntryPoint = "SDL_GL_GetProcAddress")] static extern nint InPage(byte* name);

    /// <summary>Once, with MonoGame's context current and after it has drawn. False, and Off says why: a function is missing.</summary>
    static bool Begin()
    {
        _began = true;
        try
        {
            delegate* unmanaged<byte*, nint> find = null;
            if (!OperatingSystem.IsBrowser())
            {
                nint sdl = 0;
                foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
                    if (module.ModuleName.Contains("SDL2", StringComparison.OrdinalIgnoreCase) && NativeLibrary.TryLoad(module.FileName, out sdl)) break;
                if (sdl == 0 || !NativeLibrary.TryGetExport(sdl, "SDL_GL_GetProcAddress", out nint address)) return Fail("SDL isn't loaded");
                find = (delegate* unmanaged<byte*, nint>)address;
            }
            string? missing = null;
            nint Find(string name)
            {
                var bytes = System.Text.Encoding.ASCII.GetBytes(name + "\0");
                fixed (byte* b = bytes)
                {
                    nint found = find == null ? InPage(b) : find(b);
                    if (found == 0) missing ??= name;
                    return found;
                }
            }
            _gen = (delegate* unmanaged<int, uint*, void>)Find("glGenVertexArrays");
            _delete = (delegate* unmanaged<int, uint*, void>)Find("glDeleteVertexArrays");
            _bind = (delegate* unmanaged<uint, void>)Find("glBindVertexArray");
            _enable = (delegate* unmanaged<uint, void>)Find("glEnableVertexAttribArray");
            _bindBuffer = (delegate* unmanaged<uint, uint, void>)Find("glBindBuffer");
            _divisor = (delegate* unmanaged<uint, uint, void>)Find("glVertexAttribDivisor");
            _pointer = (delegate* unmanaged<uint, int, uint, byte, int, void*, void>)Find("glVertexAttribPointer");
            _drawInstanced = (delegate* unmanaged<uint, int, uint, void*, int, void>)Find("glDrawElementsInstanced");
            _getAttribute = (delegate* unmanaged<uint, uint, int*, void>)Find("glGetVertexAttribiv");
            _getPointer = (delegate* unmanaged<uint, uint, void**, void>)Find("glGetVertexAttribPointerv");
            _getInteger = (delegate* unmanaged<uint, int*, void>)Find("glGetIntegerv");
            _getError = (delegate* unmanaged<uint>)Find("glGetError");
            if (missing != null) return Fail($"OpenGL has no {missing} here");
            while (_getError() != 0) { }
            // the one that MonoGame draws with: none on a desktop, its own in a page
            int theirs;
            _getInteger(0x85B5, &theirs);
            _theirs = (uint)theirs;
            // and whether such an object can be made and bound here at all
            uint name;
            _gen(1, &name);
            _bind(name);
            _bind(_theirs);
            _delete(1, &name);
            if (name == 0 || _getError() != 0) return Fail("OpenGL makes no vertex array objects here");
            if (_callsGen < 0) (_callsGen, _callsBind, _callsBuffer, _callsEnable, _callsPointer, _callsDivisor, _callsDraw) = (GlCalls.Own("own GenVertexArrays"), GlCalls.Own("own BindVertexArray"), GlCalls.Own("own BindBuffer"), GlCalls.Own("own EnableVertexAttribArray"), GlCalls.Own("own VertexAttribPointer"), GlCalls.Own("own VertexAttribDivisor"), GlCalls.Own("own DrawElementsInstanced"));
            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            return Fail(e.Message);
        }
    }

    static bool Fail(string why)
    {
        Off = why;
        Console.Error.WriteLine($"Own draws are off, MonoGame draws everything: {why}");
        return false;
    }
}
