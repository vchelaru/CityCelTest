using CityGen;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics.PackedVector;

namespace CityCelTest;

/// <summary>A model as art/realtime.py wrote it, in the colors that materials.txt has now.</summary>
sealed class MeshFile
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    readonly record struct Corner(Vector3 Position, NormalizedShort4 Normal, int Material);

    public readonly BoundingBox Box;
    public readonly SolidVertex[] Corners;
    public readonly int[] Index;
    public readonly Edge[] Edges;
    /// <summary>The materials that it uses. One that isn't in materials.txt, as those of people, has its three colors for a name.</summary>
    public readonly string[] Materials;
    /// <summary>Which of them each corner has.</summary>
    public readonly int[] Of;

    public MeshFile(string path, Palette palette)
    {
        if (Catalog.InCode(Path.GetFileNameWithoutExtension(path)))
        {
            (Corners, Index, Edges, Materials, Of) = MadeHere.Make(Path.GetFileNameWithoutExtension(path), palette);
            Box = BoundingBox.CreateFromPoints(Corners.Select(c => c.Position));
            return;
        }
        using var r = new BinaryReader(File.OpenRead(path));
        int corners = r.ReadInt32(), indices = r.ReadInt32(), edges = r.ReadInt32();
        Vector3 Vec() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        Box = new BoundingBox(Vec(), Vec());
        var stored = MemoryMarshal.Cast<byte, Corner>(r.ReadBytes(corners * 24));
        Index = MemoryMarshal.Cast<byte, int>(r.ReadBytes(indices * 4)).ToArray();
        Edges = MemoryMarshal.Cast<byte, Edge>(r.ReadBytes(edges * 64)).ToArray();
        // of each: which paint of a copy takes its place, or 0, and its name
        var used = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())).Split('\n');
        Materials = Array.ConvertAll(used, u => u[2..]);
        var colors = Array.ConvertAll(used, u =>
        {
            var c = u[2] == '#' ? Palette.Of(u[2..].Split(' ')) : palette[u[2..]];
            if (u[0] != '0') c.Mid.A = (byte)(u[0] - '0');
            return c;
        });
        (Corners, Of) = (new SolidVertex[corners], new int[corners]);
        Own = Materials.Length;
        for (int i = 0; i < corners; i++)
        {
            var (position, normal, material) = stored[i];
            var (light, mid, shade) = colors[material];
            Corners[i] = new() { Position = position, Normal = normal, Light = light, Mid = mid, Shade = shade };
            Of[i] = material;
        }
    }

    /// <summary>Whether the model of this file has one of these materials, without its corners being read. A model that is made in code counts as having them.</summary>
    public static bool Has(string path, params string[] materials)
    {
        if (Catalog.InCode(Path.GetFileNameWithoutExtension(path))) return true;
        using var r = new BinaryReader(File.OpenRead(path));
        int corners = r.ReadInt32(), indices = r.ReadInt32(), edges = r.ReadInt32();
        r.BaseStream.Seek(24 + corners * 24L + indices * 4L + edges * 64L, SeekOrigin.Current);
        return Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())).Split('\n').Any(u => materials.Contains(u[2..]));
    }

    /// <summary>With the models of what is on it, whose materials come after its own.</summary>
    public MeshFile(string path, Palette palette, params string[] extras) : this(path, palette)
    {
        foreach (var extra in extras)
        {
            var on = new MeshFile(extra, palette);
            int corners = Corners.Length, materials = Materials.Length;
            Box = BoundingBox.CreateMerged(Box, on.Box);
            (Corners, Edges, Materials) = ([.. Corners, .. on.Corners], [.. Edges, .. on.Edges], [.. Materials, .. on.Materials]);
            (Index, Of) = ([.. Index, .. on.Index.Select(i => i + corners)], [.. Of, .. on.Of.Select(m => m + materials)]);
        }
    }

    /// <summary>How many of its materials aren't those of what is on it.</summary>
    public readonly int Own;

    /// <summary>For each of its materials whether it is one of these.</summary>
    public bool[] Are(params string[] names) => Array.ConvertAll(Materials, names.Contains);
}
