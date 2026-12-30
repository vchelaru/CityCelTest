#if PLAIN_FOUR
using System.Runtime.CompilerServices;

namespace CityCelTest.Plain;

/// <summary>
/// Four numbers as Vector128 has them, for a compiler that knows no vectors, as the one of the browser version (CityWebNative): there Vector128 is several times slower than plain numbers.
/// The same results. Only what Culling and Occlusion use.
/// </summary>
readonly struct Four(float x, float y, float z, float w)
{
    public readonly float X = x, Y = y, Z = z, W = w;
    public static Four Zero => default;
    public static Four operator +(Four a, Four b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
    public static Four operator -(Four a, Four b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
    public static Four operator *(Four a, Four b) => new(a.X * b.X, a.Y * b.Y, a.Z * b.Z, a.W * b.W);
    public static Four operator /(Four a, Four b) => new(a.X / b.X, a.Y / b.Y, a.Z / b.Z, a.W / b.W);
    public static Four operator *(Four a, float b) => new(a.X * b, a.Y * b, a.Z * b, a.W * b);
    public static Four operator *(float a, Four b) => b * a;
    public static Four operator /(Four a, float b) => new(a.X / b, a.Y / b, a.Z / b, a.W / b);
    public static Four operator -(Four a) => new(-a.X, -a.Y, -a.Z, -a.W);
}

static class Vector128
{
    public static Four Create(float all) => new(all, all, all, all);
    public static Four Create(float x, float y, float z, float w) => new(x, y, z, w);
    public static float GetElement(this Four v, int i) => i switch { 0 => v.X, 1 => v.Y, 2 => v.Z, _ => v.W };
    public static Four WithElement(this Four v, int i, float to) => new(i == 0 ? to : v.X, i == 1 ? to : v.Y, i == 2 ? to : v.Z, i == 3 ? to : v.W);
    public static Four LoadUnsafe(ref float at) => Unsafe.As<float, Four>(ref at);
    public static void StoreUnsafe(this Four v, ref float at) => Unsafe.As<float, Four>(ref at) = v;
    public static Four Max(Four a, Four b) => new(a.X > b.X ? a.X : b.X, a.Y > b.Y ? a.Y : b.Y, a.Z > b.Z ? a.Z : b.Z, a.W > b.W ? a.W : b.W);
    public static Four Min(Four a, Four b) => new(a.X < b.X ? a.X : b.X, a.Y < b.Y ? a.Y : b.Y, a.Z < b.Z ? a.Z : b.Z, a.W < b.W ? a.W : b.W);
    public static bool GreaterThanAny(Four a, Four b) => a.X > b.X || a.Y > b.Y || a.Z > b.Z || a.W > b.W;
    public static bool LessThanAny(Four a, Four b) => GreaterThanAny(b, a);
    public static bool LessThanAll(Four a, Four b) => a.X < b.X && a.Y < b.Y && a.Z < b.Z && a.W < b.W;
    public static (bool, bool, bool, bool) LessThan(Four a, Four b) => (a.X < b.X, a.Y < b.Y, a.Z < b.Z, a.W < b.W);
    public static Four ConditionalSelect((bool X, bool Y, bool Z, bool W) which, Four a, Four b) => new(which.X ? a.X : b.X, which.Y ? a.Y : b.Y, which.Z ? a.Z : b.Z, which.W ? a.W : b.W);
    public static (int, int, int, int) Create(int x, int y, int z, int w) => (x, y, z, w);
    public static Four Shuffle(Four v, (int X, int Y, int Z, int W) from) => new(v.GetElement(from.X), v.GetElement(from.Y), v.GetElement(from.Z), v.GetElement(from.W));
}
#endif
