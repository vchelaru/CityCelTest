using System.Diagnostics;
using System.Runtime.CompilerServices;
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
    static readonly ConditionalWeakTable<GraphicsDevice, OwnDraws> _of = new();
    /// <summary>The one of a device, for all who draw copies with it.</summary>
    internal static OwnDraws Of(GraphicsDevice device) => _of.GetValue(device, d => new(d));

    readonly VertexBufferBinding[] _two = new VertexBufferBinding[2];
    /// <summary>
    /// Draws copies of a model, here or by MonoGame. Whoever calls it has told every pass.Apply() since the last draw of anything else with Applied: after an Apply
    /// that it doesn't know of, it would draw with the shader and the uniforms of before.
    /// False: MonoGame drew it.
    /// </summary>
    public bool Instanced(VertexBuffer vertices, IndexBuffer indices, VertexBuffer places, int start, int first, int triangles, int count)
    {
        if (Draw(vertices, indices, places, start, first, triangles, count)) return true;
        _two[0] = new VertexBufferBinding(vertices);
#if VULKAN
        // spike of issue 105: MonoGame's Vulkan takes the offset of a binding, counted in vertices, as bytes (MGG_GraphicsDevice_SetVertexBuffer). The first copy is named at the draw instead.
        _two[1] = new VertexBufferBinding(places, 0, 1);
        device.SetVertexBuffers(_two);
        device.Indices = indices;
        device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, first, triangles, start, count);
#else
        _two[1] = new VertexBufferBinding(places, start, 1);
        device.SetVertexBuffers(_two);
        device.Indices = indices;
        device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, first, triangles, count);
#endif
        Drew(vertices, indices, places, start);
        return false;
    }

    /// <summary>
    /// Off: MonoGame draws everything, also with --monogame-draws. On where it was tried: in a browser, on Windows and on a Mac. --own-draws switches it on elsewhere; on Linux nobody has run
    /// PictureTests.Own_draws_give_the_same_pixels_as_MonoGames_and_are_really_used yet. See PERFORMANCE-TRIED.md.
    /// </summary>
#if VULKAN
    internal static bool On = false;          // spike of issue 105: these are calls into OpenGL
#else
    internal static bool On = OperatingSystem.IsBrowser() || OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();
#endif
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
    /// <summary>
    /// What a shader reads from a kind of vertex and from a copy: so many of _attributes from First on, those of the vertex first. Bad: it wasn't understood, MonoGame draws those.
    /// No class and no lists of its own: new ones turn up in the middle of a drive, and the budget counts every byte of a frame.
    /// </summary>
    readonly record struct Layout(int First, int Own, int Each, bool Bad);
    readonly Attribute[] _attributes = new Attribute[2048];
    int _used;
    ReadOnlySpan<Attribute> OwnOf(Layout l) => _attributes.AsSpan(l.First, l.Own);
    ReadOnlySpan<Attribute> EachOf(Layout l) => _attributes.AsSpan(l.First + l.Own, l.Each);
    /// <summary>A vertex array object. Start: the copy that it points at. No class: a town brings hundreds of them, and the budget counts every byte of a frame.</summary>
    struct Made { public uint Name, Places; public int Start; }

    readonly Dictionary<(EffectPass, VertexDeclaration), Layout> _layouts = new(256);
    readonly Dictionary<GraphicsResource, uint> _names = new(8192);                // with room, so that none of them grows in the middle of a drive: the budget counts those bytes
    readonly Dictionary<(VertexBuffer, IndexBuffer, VertexBuffer, int), Made> _made = new(8192);       // the number: First of its layout
    int _draws;

    /// <summary>After pass.Apply().</summary>
    public void Applied(EffectPass pass) => (_pass, _changed, _count) = (pass, true, device.Metrics.DrawCount);

    bool Same() => !_changed && ReferenceEquals(device.DepthStencilState, _depth) && ReferenceEquals(device.BlendState, _blend) && ReferenceEquals(device.RasterizerState, _raster) && device.BlendFactor == _factor;

    /// <summary>first: index. start: the first copy in places. False: it didn't draw, and MonoGame has to, followed by Drew.</summary>
    public bool Draw(VertexBuffer vertices, IndexBuffer indices, VertexBuffer places, int start, int first, int triangles, int count)
    {
        if (!On || Off != null) return Left(0);
        if (device.Metrics.DrawCount != _count) _pass = null;            // somebody else drew: which shader and which uniforms are set isn't known until the next Apply
        if (_pass == null) return Left(1);
        if (!Same()) return Left(2);
        if (!_layouts.TryGetValue((_pass, vertices.VertexDeclaration), out var layout)) return Left(3);
        if (layout.Bad) return Left(4);
        ref var made = ref CollectionsMarshal.GetValueRefOrNullRef(_made, (vertices, indices, places, layout.First));
        if (Unsafe.IsNullRef(ref made))
        {
            if (!_names.TryGetValue(vertices, out uint v) || !_names.TryGetValue(indices, out uint i) || !_names.TryGetValue(places, out uint p)) return Left(5);
            uint name;
            _gen(1, &name);
            Called(_callsGen);
            Bind(name);
            _bindBuffer(ElementArrayBuffer, i);
            _bindBuffer(ArrayBuffer, v);
            Called(_callsBuffer, 2);
            foreach (ref readonly var a in OwnOf(layout)) Point(a, 0);
            foreach (ref readonly var a in EachOf(layout)) { _enable(a.At); _divisor(a.At, a.Step); }
            Called(_callsEnable, layout.Each);
            Called(_callsDivisor, layout.Each);
            made = ref CollectionsMarshal.GetValueRefOrAddDefault(_made, (vertices, indices, places, layout.First), out _);
            made = new() { Name = name, Places = p, Start = -1 };
        }
        else Bind(made.Name);
        if (made.Start != start)
        {
            _bindBuffer(ArrayBuffer, made.Places);
            Called(_callsBuffer);
            foreach (ref readonly var a in EachOf(layout))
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

    /// <summary>How often a draw was left to MonoGame, by reason, so that a run with too many calls into OpenGL says why.</summary>
    static readonly string[] Reasons = ["switched off", "somebody else drew since the last Apply", "the first draw after an Apply or another state", "a shader and a kind of vertex seen for the first time", "attributes that it doesn't understand", "a model seen for the first time"];
    internal static readonly long[] LeftTo = new long[Reasons.Length];
    static bool Left(int why)
    {
        LeftTo[why]++;
        return false;
    }

    /// <summary>before: a copy of LeftTo from an earlier moment. What was left to MonoGame since then, for a frame on average.</summary>
    internal static string Told(long[] before, int frames) =>
        $"OwnDraws: {(Off != null ? "off, " + Off : On ? "on" : "off")}; left to MonoGame in a frame: " + string.Join(", ", Reasons.Select((r, i) => (r, n: LeftTo[i] - before[i])).Where(x => x.n > 0).Select(x => FormattableString.Invariant($"{x.n / (double)frames:0.#} {x.r}")).DefaultIfEmpty("nothing"));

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
        if (known && (had.Bad || _names.ContainsKey(vertices) && _names.ContainsKey(indices) && _names.ContainsKey(places))) return;
        Learned++;
        int index;
        _getInteger(0x8895, &index);
        if (known)
        {
            // only the buffers are new: three questions in place of seventy, which a browser answers slowly
            int own0, each0;
            _getAttribute(OwnOf(had)[0].At, 0x889F, &own0);
            _getAttribute(EachOf(had)[0].At, 0x889F, &each0);
            if (own0 != 0 && each0 != 0 && index != 0) (_names[vertices], _names[indices], _names[places]) = ((uint)own0, (uint)index, (uint)each0);
            return;
        }
        // what MonoGame has set for this draw
        Span<Attribute> own = stackalloc Attribute[16], each = stackalloc Attribute[16];
        int owns = 0, eaches = 0;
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
                own[owns++] = new(at, size, (uint)type, (byte)normalized, stride, (nint)pointer, 0);
            }
            else
            {
                bad |= p != 0 && p != (uint)buffer || stride != places.VertexDeclaration.VertexStride;
                p = (uint)buffer;
                each[eaches++] = new(at, size, (uint)type, (byte)normalized, stride, (nint)pointer - (nint)start * stride, (uint)step);
            }
        }
        bad |= v == 0 || p == 0 || index == 0 || _used + owns + eaches > _attributes.Length;
        if (!bad)
        {
            own[..owns].CopyTo(_attributes.AsSpan(_used));
            each[..eaches].CopyTo(_attributes.AsSpan(_used + owns));
        }
        _layouts[(_pass, vertices.VertexDeclaration)] = new(_used, owns, eaches, bad);
        if (bad) Console.Error.WriteLine($"OwnDraws: not understood, MonoGame draws it: {vertices.Name} with {owns} and {eaches} attributes, buffers {v} {p} {index}");
        else _used += owns + eaches;
        if (bad) return;
        (_names[vertices], _names[indices], _names[places]) = (v, (uint)index, p);
    }

    /// <summary>Before each frame.</summary>
    public void Count() => Draws = Triangles = 0;

    /// <summary>Buffers that are gone take their vertex array objects along. Without lists: a jump to another town leaves thousands, and the budget counts every byte of a frame.</summary>
    void Sweep()
    {
        // a Dictionary may lose entries while it is gone through
        foreach (var (key, made) in _made)
            if (key.Item1.IsDisposed || key.Item2.IsDisposed || key.Item3.IsDisposed)
            {
                uint name = made.Name;
                _delete(1, &name);
                _made.Remove(key);
            }
        foreach (var buffer in _names.Keys) if (buffer.IsDisposed) _names.Remove(buffer);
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
                nint address = 0;
                foreach (string file in Sdl())
                    if (NativeLibrary.TryLoad(file, out nint sdl) && NativeLibrary.TryGetExport(sdl, "SDL_GL_GetProcAddress", out address)) break;
                if (address == 0) return Fail("SDL wasn't found among the loaded libraries or under " + AppContext.BaseDirectory);
                find = (delegate* unmanaged<byte*, nint>)address;
            }
            string? missing = null;
            nint Named(string name)
            {
                var bytes = System.Text.Encoding.ASCII.GetBytes(name + "\0");
                fixed (byte* b = bytes) return find == null ? InPage(b) : find(b);
            }
            // OpenGL 2, which a Mac gives a program that doesn't ask for more, has these under the names of the extensions they came from
            var version = (delegate* unmanaged<uint, byte*>)Named("glGetString");
            byte* said = version == null ? null : version(0x1F02);
            bool old = said != null && (said[0] == (byte)'1' || said[0] == (byte)'2') && said[1] == (byte)'.';
            nint Find(string name, string? before = null)
            {
                nint found = old && before != null && Named(name + before) is not 0 and var early ? early : Named(name);
                if (found == 0) missing ??= name;
                return found;
            }
            _gen = (delegate* unmanaged<int, uint*, void>)Find("glGenVertexArrays", "APPLE");
            _delete = (delegate* unmanaged<int, uint*, void>)Find("glDeleteVertexArrays", "APPLE");
            _bind = (delegate* unmanaged<uint, void>)Find("glBindVertexArray", "APPLE");
            _enable = (delegate* unmanaged<uint, void>)Find("glEnableVertexAttribArray");
            _bindBuffer = (delegate* unmanaged<uint, uint, void>)Find("glBindBuffer");
            _divisor = (delegate* unmanaged<uint, uint, void>)Find("glVertexAttribDivisor", "ARB");
            _pointer = (delegate* unmanaged<uint, int, uint, byte, int, void*, void>)Find("glVertexAttribPointer");
            _drawInstanced = (delegate* unmanaged<uint, int, uint, void*, int, void>)Find("glDrawElementsInstanced", "ARB");
            _getAttribute = (delegate* unmanaged<uint, uint, int*, void>)Find("glGetVertexAttribiv");
            _getPointer = (delegate* unmanaged<uint, uint, void**, void>)Find("glGetVertexAttribPointerv");
            _getInteger = (delegate* unmanaged<uint, int*, void>)Find("glGetIntegerv");
            _getError = (delegate* unmanaged<uint>)Find("glGetError");
            if (missing != null) return Fail($"OpenGL has no {missing} here");
            while (_getError() != 0) { }
            // the one that MonoGame draws with: none on a desktop, its own in a page
            int theirs;
            _getInteger(0x85B5, &theirs);             // the same number under both names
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

    /// <summary>
    /// The files that may be the SDL which MonoGame has loaded: loading the same file again gives the same library. First what the process says it has loaded, which on a Mac
    /// is only the program itself, then what MonoGame's package has put beside the game for this system.
    /// </summary>
    internal static IEnumerable<string> Sdl()
    {
        foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
            if (module.ModuleName.Contains("SDL2", StringComparison.OrdinalIgnoreCase) && module.FileName != null) yield return module.FileName;
        string end = OperatingSystem.IsWindows() ? ".dll" : OperatingSystem.IsMacOS() ? ".dylib" : ".so";
        string system = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
        string machine = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        string[] files = [];
        try { files = Directory.GetFiles(AppContext.BaseDirectory, "*SDL2*", SearchOption.AllDirectories); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        // of this machine first: runtimes/linux-x64 before runtimes/linux-arm64
        foreach (string file in files.Where(f => Path.GetFileName(f).Contains(end)).OrderBy(f => f.Contains(system + "-" + machine) ? 0 : f.Contains(Path.DirectorySeparatorChar + system) ? 1 : 2)) yield return file;
    }

    static bool Fail(string why)
    {
        Off = why;
        Console.Error.WriteLine($"Own draws are off, MonoGame draws everything: {why}");
        return false;
    }
}
