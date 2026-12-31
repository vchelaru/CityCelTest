using System.Numerics;

namespace CarPhysics;

public enum Surface { Road, Sidewalk, Grass }

/// <summary>The ground at a point. Slope: meters up for each meter along x and along y.</summary>
public readonly record struct GroundPoint(float Height, Surface Surface, Vector2 Slope = default);
