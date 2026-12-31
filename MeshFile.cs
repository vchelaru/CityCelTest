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
        if (Castle.Is(Path.GetFileNameWithoutExtension(path)))
        {
            (Corners, Index, Edges, Materials, Of) = Castle.Make(palette);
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

    MeshFile(MeshFile of, SolidVertex[] corners, int[] index, int[] material, Edge[] edges)
    {
        (Corners, Index, Of, Edges, Materials, Own) = (corners, index, material, edges, of.Materials, of.Own);
        Box = BoundingBox.CreateFromPoints(corners.Select(c => c.Position));
    }

    /// <summary>What is between two heights. Whatever hangs together and is lower than long belongs where its middle is, as a whole. The rest, which is walls, is cut, and reaches down to wall.</summary>
    internal MeshFile Slice(float from, float to, float wall, float longer)
    {
        var parent = new int[Corners.Length];
        var spots = new Dictionary<Vector3, int>(Corners.Length);
        for (int i = 0; i < parent.Length; i++) parent[i] = spots.TryAdd(Corners[i].Position, i) ? i : spots[Corners[i].Position];
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        for (int i = 0; i < Index.Length; i += 3) (parent[Find(Index[i])], parent[Find(Index[i + 1])]) = (Find(Index[i + 1]), Find(Index[i + 2]));
        var ends = new Dictionary<int, (float Low, float High)>();
        for (int i = 0; i < parent.Length; i++)
        {
            float z = Corners[i].Position.Z;
            ends[Find(i)] = ends.TryGetValue(Find(i), out var e) ? (Math.Min(e.Low, z), Math.Max(e.High, z)) : (z, z);
        }
        bool Long(int corner) => ends[Find(corner)] is var e && e.High - e.Low > longer;
        bool Here(int corner) => ends[Find(corner)] is var e && (e.Low + e.High) / 2 is var middle && middle >= from && middle < to;

        var (corners, index, material, edges) = (new List<SolidVertex>(), new List<int>(), new List<int>(), new List<Edge>());
        var moved = new Dictionary<int, int>();
        int Same(int i)
        {
            if (moved.TryGetValue(i, out int at)) return at;
            corners.Add(Corners[i]);
            material.Add(Of[i]);
            return moved[i] = corners.Count - 1;
        }
        for (int i = 0; i < Index.Length; i += 3)
        {
            int a = Index[i];
            if (!Long(a))
            {
                if (Here(a)) index.AddRange([Same(a), Same(Index[i + 1]), Same(Index[i + 2])]);
                continue;
            }
            // floors and roofs of walls that go on are never seen
            if (Math.Abs(Corners[a].Normal.ToVector4().Z) > .5f) continue;
            List<SolidVertex> face = [Corners[a], Corners[Index[i + 1]], Corners[Index[i + 2]]];
            foreach (var (at, up) in new[] { (wall, 1), (to, -1) })
            {
                var cut = new List<SolidVertex>();
                for (int k = 0; k < face.Count; k++)
                {
                    var (p, q) = (face[k], face[(k + 1) % face.Count]);
                    float u = (p.Position.Z - at) * up, v = (q.Position.Z - at) * up;
                    if (u >= 0) cut.Add(p);
                    if (u > 0 && v < 0 || u < 0 && v > 0) cut.Add(p with { Position = Vector3.Lerp(p.Position, q.Position, u / (u - v)) with { Z = at } });
                }
                face = cut;
            }
            if (face.Count < 3 || face.Max(p => p.Position.Z) - face.Min(p => p.Position.Z) < .001f) continue;
            for (int k = 2; k < face.Count; k++) index.AddRange([corners.Count, corners.Count + k - 1, corners.Count + k]);
            corners.AddRange(face);
            material.AddRange(face.Select(_ => Of[a]));
        }
        foreach (var e in Edges)
        {
            if (!spots.TryGetValue(e.A, out int a)) continue;
            if (!Long(a)) { if (Here(a)) edges.Add(e); continue; }
            // across the wall there is a line only at its real ends
            if (Math.Abs(e.A.Z - e.B.Z) < .01f) { if (wall == float.MinValue && e.A.Z < to) edges.Add(e); continue; }
            Vector3 At(float z) => Vector3.Lerp(e.A, e.B, (z - e.A.Z) / (e.B.Z - e.A.Z));
            float low = Math.Max(Math.Min(e.A.Z, e.B.Z), wall), high = Math.Min(Math.Max(e.A.Z, e.B.Z), to);
            if (high - low > .01f) edges.Add(e.A.Z < e.B.Z ? e with { A = At(low), B = At(high) } : e with { A = At(high), B = At(low) });
        }
        return new(this, corners.ToArray(), index.ToArray(), material.ToArray(), edges.ToArray());
    }

    /// <summary>With the model of what lies on it, whose materials come after its own.</summary>
    public MeshFile(string path, Palette palette, string? load) : this(path, palette)
    {
        if (load == null) return;
        var on = new MeshFile(load, palette);
        int corners = Corners.Length;
        Box = BoundingBox.CreateMerged(Box, on.Box);
        (Corners, Edges, Materials) = ([.. Corners, .. on.Corners], [.. Edges, .. on.Edges], [.. Materials, .. on.Materials]);
        (Index, Of) = ([.. Index, .. on.Index.Select(i => i + corners)], [.. Of, .. on.Of.Select(m => m + Own)]);
    }

    /// <summary>How many of its materials aren't those of a load.</summary>
    public readonly int Own;

    /// <summary>For each of its materials whether it is one of these.</summary>
    public bool[] Are(params string[] names) => Array.ConvertAll(Materials, names.Contains);
}
