using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CityGen;

namespace CityCelTest;

/// <summary>
/// Hashes of what a world is made of, for Online.Same: two computers with another one of them don't play together. Ends of lines don't count: git gives them to every system in its own way.
/// A model or a color that differs is only drawn otherwise, and is in none of them.
/// </summary>
public static class SameWorld
{
    /// <summary>Of files that were read. In any order.</summary>
    public static byte[] Text(IEnumerable<(string Name, string Text)> files) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(files.Select(f => $"{f.Name}\n{f.Text.Replace("\r", "")}\n").Order(StringComparer.Ordinal))));

    /// <summary>Of the ravines and roads that this region was built with, whether they were read from Content/Land or made. Ask when it has just been built: the next one may read other files.</summary>
    public static byte[] Land(Region region) =>
        SHA256.HashData([.. region.Freeways.Select(f => "road_" + f.Plan.Name).Order(StringComparer.Ordinal).Prepend("ravines").SelectMany(n => Kept.Used(n) is { } hash ? [.. Encoding.UTF8.GetBytes(n), .. hash] : Array.Empty<byte>())]);

    /// <summary>Of the source files that make the world and its traffic: those that the projects embed, as they were when this game was built. Some milliseconds, so the game asks for it on another thread first.</summary>
    public static readonly Lazy<byte[]> Code = new(() => Text(new[] { typeof(SameWorld), typeof(Region), typeof(Traffic.RoadMap) }.SelectMany(t => Sources(t.Assembly))));

    internal static IEnumerable<(string Name, string Text)> Sources(Assembly of) => of.GetManifestResourceNames().Where(n => n.EndsWith(".cs", StringComparison.Ordinal)).Select(n => (n, Kept.Source(of, n)));
}
