using CarPhysics;

namespace CityCelTest;

/// <summary>Ground that is not level. It is solid all the way down, so nothing is ever below it. Null outside of it.</summary>
public interface IRough
{
    GroundPoint? At(double x, double y);
}
