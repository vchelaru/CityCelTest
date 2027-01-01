using System.Numerics;

namespace Online;

/// <summary>
/// What a ram bar on the nose of a car does, in the city and in events alike: the front that rams the side or the back of another car takes nothing, and front against front both take a little.
/// Walls, pillars and all else that isn't a car still hurt.
/// </summary>
public static class RamBar
{
    /// <summary>The share of a hit that the front takes: from the front of another car, and from what is no car. 0: none. 1: as without a bar.</summary>
    public const float Nose = .25f, Solid = 1;

    /// <summary>The share of a hit that is left. way: of the push into the car, in its own directions. met: of the push into the other car, in the directions of that one, or null when it was no car.</summary>
    public static float Share(Vector2 way, Vector2? met) =>
        Event.FaceOf(way) != Face.Front ? 1 : met is not { } other ? Solid : Event.FaceOf(other) == Face.Front ? Nose : 0;
}
