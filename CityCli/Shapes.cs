using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;

namespace CityCli;

/// <summary>The real models. Many things have no body that stops a car, such as wares, pots and signs, so only their models say how far they reach.</summary>
sealed class Shapes
{
    readonly Palette _palette = new(CityFiles.Materials);
    readonly Dictionary<string, MeshFile?> _models = new();
    readonly Dictionary<string, Vector3[]> _corners = new();
    readonly Dictionary<(string, float, float), (Vector3, Vector3)[]> _between = new();

    /// <summary>What was asked for and has no file yet, so nobody knows how far it reaches.</summary>
    public readonly SortedSet<string> Missing = new();

    MeshFile? Model(string name)
    {
        if (_models.TryGetValue(name, out var m)) return m;
        if (Has(name)) return _models[name] = new MeshFile(CityFiles.Model(name), _palette);
        Missing.Add(name);
        return _models[name] = null;
    }

    public bool Has(string name) => Catalog.InCode(name) || File.Exists(CityFiles.Model(name));

    /// <summary>Its corners. None for a model that isn't exported yet.</summary>
    public Vector3[] Of(string name) => _corners.TryGetValue(name, out var c) ? c : _corners[name] = Model(name)?.Corners.Select(v => v.Position).Distinct().ToArray() ?? [];

    /// <summary>Seen from above: how far it reaches from the middle of its box, and where that is.</summary>
    public (double Reach, Vector2 Middle) Reach(string name) => Model(name) is { } m ? (new Vector2(m.Box.Max.X - m.Box.Min.X, m.Box.Max.Y - m.Box.Min.Y).Length() / 2, new Vector2(m.Box.Max.X + m.Box.Min.X, m.Box.Max.Y + m.Box.Min.Y) / 2) : default;

    /// <summary>The outlines of its surfaces between two heights of the model.</summary>
    public (Vector3 A, Vector3 B)[] Between(string name, float low, float high)
    {
        if (_between.TryGetValue((name, low, high), out var kept)) return kept;
        var found = new HashSet<(Vector3, Vector3)>();
        if (Model(name) is { } m)
            for (int i = 0; i + 2 < m.Index.Length; i += 3)
            {
                List<Vector3> face = [m.Corners[m.Index[i]].Position, m.Corners[m.Index[i + 1]].Position, m.Corners[m.Index[i + 2]].Position];
                face = Cut(Cut(face, low, 1), high, -1);
                for (int k = 0; k < face.Count; k++)
                {
                    Vector3 a = face[k] with { Z = 0 }, b = face[(k + 1) % face.Count] with { Z = 0 };
                    if (!found.Contains((b, a))) found.Add((a, b));
                }
            }
        return _between[(name, low, high)] = [.. found];
    }

    /// <summary>The part of a surface above a height, or below it with side -1.</summary>
    static List<Vector3> Cut(List<Vector3> face, float height, int side)
    {
        var left = new List<Vector3>();
        for (int i = 0; i < face.Count; i++)
        {
            Vector3 a = face[i], b = face[(i + 1) % face.Count];
            float over = (a.Z - height) * side, next = (b.Z - height) * side;
            if (over >= 0) left.Add(a);
            if (over * next < 0) left.Add(Vector3.Lerp(a, b, over / (over - next)));
        }
        return left;
    }
}
