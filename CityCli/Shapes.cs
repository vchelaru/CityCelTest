using CityCelTest;
using Microsoft.Xna.Framework;

namespace CityCli;

/// <summary>The corners of the real models. Many things have no body that stops a car, such as wares, pots and signs, so only their models say how far they reach.</summary>
sealed class Shapes
{
    readonly Palette _palette = new(CityFiles.Materials);
    readonly Dictionary<string, Vector3[]> _corners = new();

    /// <summary>None for a model that isn't exported yet.</summary>
    public Vector3[] Of(string name) => _corners.TryGetValue(name, out var c) ? c : _corners[name] =
        HomeShapes.Is(name) || File.Exists(CityFiles.Model(name)) ? new MeshFile(CityFiles.Model(name), _palette).Corners.Select(v => v.Position).Distinct().ToArray() : [];
}
