using System.IO.Compression;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Traffic;

namespace CityCelTest;

/// <summary>One person as art/people.py --street wrote them: a model for each picture of each move, and one for far away. art/pack.py explains the file.</summary>
static class Folk
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly record struct Corner(short X, short Y, short Z, sbyte Nx, sbyte Ny, sbyte Nz, byte Lift, byte Color);
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly record struct Side(ushort A, ushort B, sbyte Ax, sbyte Ay, sbyte Az, sbyte Bx, sbyte By, sbyte Bz);
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly record struct Colors(int Light, int Mid, int Shade);

    const float Width = 1.5f;                // of the outline, as for "street" in art/realtime.py

    public static string File(string who) => Path.Combine(CityFiles.Root, "Content", "Models", "People", who + ".people");

    public static IEnumerable<(string Picture, CelModel Near, CelModel Far)> Read(ToGraphics? graphics, string path)
    {
        using var r = new BinaryReader(new GZipStream(System.IO.File.OpenRead(path), CompressionMode.Decompress));
        var colors = Some<Colors>(r, r.ReadInt32());
        for (int left = r.ReadInt32(); left > 0; left--) yield return (r.ReadString(), Model(), Model());

        CelModel Model()
        {
            int corners = r.ReadInt32(), triangles = r.ReadInt32(), edges = r.ReadInt32();
            var v = Array.ConvertAll(Some<Corner>(r, corners), c => new SolidVertex
            {
                Position = new Vector3(c.X, c.Y, c.Z) / 8000, Normal = new NormalizedShort4(c.Nx / 127f, c.Ny / 127f, c.Nz / 127f, c.Lift / 255f),
                Light = Of(colors[c.Color].Light), Mid = Of(colors[c.Color].Mid), Shade = Of(colors[c.Color].Shade),
            });
            var index = Array.ConvertAll(Some<ushort>(r, triangles * 3), i => (int)i);
            // all of one size, so that all levels of detail are one draw
            var lines = Array.ConvertAll(Some<Side>(r, edges), e => new Edge(v[e.A].Position, v[e.B].Position, Vector3.Normalize(new(e.Ax, e.Ay, e.Az)), Vector3.Normalize(new(e.Bx, e.By, e.Bz)), 0, Width, 1.5f, 0));
            return new CelModel(graphics, v, index, lines) { Name = Path.GetFileNameWithoutExtension(path) };
        }
    }

    /// <summary>For each kind of person a batch for each picture, with room for so many copies. Read beside each other, and then handed to the graphics card.</summary>
    public static Batch[][] Batches(ToGraphics graphics, int room)
    {
        var all = PersonKind.All.AsParallel().AsOrdered().Select(k =>
        {
            var work = new List<Action<GraphicsDevice>>();
            var pictures = Read(work.Add, File(k.Name)).ToArray();
            if (!pictures.Select(p => p.Picture).SequenceEqual(k.Pictures)) throw new InvalidDataException($"{File(k.Name)} has other pictures than PersonKind. Write it again: Blender -b -P art/people.py -- --street {k.Name}");
            return (work, Batches: Array.ConvertAll(pictures, p => new Batch(p.Near, new Copy[room], true, moves: true) { Far = p.Far, FarFrom = 2, ShadowMaps = 3, Count = 0 }));
        }).ToArray();
        foreach (var (work, _) in all) foreach (var w in work) graphics(w);
        return Array.ConvertAll(all, a => a.Batches);
    }

    static Color Of(int packed) => new() { PackedValue = (uint)packed };
    static T[] Some<T>(BinaryReader r, int count) where T : unmanaged => MemoryMarshal.Cast<byte, T>(r.ReadBytes(count * Marshal.SizeOf<T>())).ToArray();
}
