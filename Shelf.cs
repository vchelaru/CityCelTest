using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// Large buffers on the graphics card that hold the corners and the indices of many models, one after the other. Before each draw MonoGame tells OpenGL anew where each part of a corner lies,
/// but not when the buffer is still the one of the last draw: that is most of the work of a small draw. Only for the thread that draws.
/// </summary>
sealed class Shelf
{
    const int Corners = 1 << 16, Indices = 1 << 18;                  // on one shelf: 2 to 4 MB, and 1 MB
    static readonly ConditionalWeakTable<GraphicsDevice, Dictionary<object, Shelf>> Open = new();

    /// <summary>For comparisons: with --own-buffers every model has its own.</summary>
    internal static bool On = true;

    readonly GraphicsResource _buffer;
    int _used, _held;
    bool _full;                                                      // another one has taken its place
    Shelf(GraphicsResource buffer) => _buffer = buffer;

    /// <summary>The room of one model: from which corner or index on.</summary>
    public sealed class Room(Shelf shelf, int from) : IDisposable
    {
        bool _gone;
        public int From => from;
        public VertexBuffer AsCorners => (VertexBuffer)shelf._buffer;
        public IndexBuffer AsIndices => (IndexBuffer)shelf._buffer;

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            if (--shelf._held > 0) return;
            if (shelf._full) shelf._buffer.Dispose();
            else shelf._used = 0;
        }
    }

    public static Room ForCorners(GraphicsDevice device, VertexDeclaration kind, int count, bool shared) => Take(device, kind, count, shared ? Corners : 0, most => new VertexBuffer(device, kind, most, BufferUsage.None));
    public static Room ForIndices(GraphicsDevice device, int count, bool shared) => Take(device, typeof(int), count, shared ? Indices : 0, most => new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, most, BufferUsage.WriteOnly));

    static Room Take(GraphicsDevice device, object kind, int count, int most, Func<int, GraphicsResource> make)
    {
        // a large model gets a buffer of its own, and one that is there only for a while. shared: false for that
        if (count > most / 4) return new(new(make(count)) { _full = true, _held = 1 }, 0);
        var open = Open.GetOrCreateValue(device);
        if (!open.TryGetValue(kind, out var shelf) || shelf._used + count > most)
        {
            if (shelf != null) shelf._full = true;
            if (shelf is { _held: 0 }) shelf._buffer.Dispose();
            open[kind] = shelf = new(make(most));
        }
        shelf._held++;
        shelf._used += count;
        return new(shelf, shelf._used - count);
    }
}
