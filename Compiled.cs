using System.Reflection;
using System.Runtime.CompilerServices;

namespace CityCelTest;

/// <summary>What runs for the first time while somebody drives, as a bump, is compiled right then, and that frame takes 6 ms longer. So all of it is compiled while the city loads.</summary>
static class Compiled
{
    /// <summary>All methods of the assemblies of these types, on another thread. In a browser everything is compiled already.</summary>
    public static void Ahead(params Type[] of)
    {
        if (OperatingSystem.IsBrowser()) return;
        Task.Run(() =>
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var type in of.SelectMany(t => t.Assembly.GetTypes()).Where(t => !t.ContainsGenericParameters))
                foreach (var m in type.GetMethods(all).Concat<MethodBase>(type.GetConstructors(all)))
                    if (!m.IsAbstract && !m.ContainsGenericParameters) RuntimeHelpers.PrepareMethod(m.MethodHandle);
        });
    }
}
