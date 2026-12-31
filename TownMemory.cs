using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>
/// --memory, or --memory Sakura,Tenjin: puts the car into one town after the other, twice, and tells how much memory is kept in each once everything there is made. With --alone one thread does all the work of the last jump, as in a browser, which takes longer.
/// The memory of a browser never shrinks and has an end, so it matters what is kept and also what a jump needs on its way: MemoryTests limits both.
/// </summary>
public sealed class TownMemory(string? places, bool alone)
{
    readonly string[] Places = places?.Split(',') ?? ["Sakura", "Shinto", "Tenjin", "Shinto", "Sakura", "Shinto", "Tenjin", "Sakura"];
    const int Frames = 6;
    int _place = -1, _n = Frames;

    /// <summary>Before each frame. False: all places are done.</summary>
    public bool Next(CityGame game)
    {
        if (++_n < Frames) { game.Drive(default, 1 / 60f); return true; }
        if (_place >= 0) Tell(game);
        if (++_place == Places.Length) return false;
        _n = 0;
        if (alone && _place == Places.Length - 1)
        {
            game.Settle();                               // what other threads began
            CityGen.Beside.BeAlone();
        }
        game.Surroundings.Waited = 0;
        var (at, heading) = CityRuns.Standing(Places[_place], game.Region);
        game.Put(at, heading);
        game.Settle();
        return true;
    }

    void Tell(CityGame game)
    {
        long kept = GC.GetTotalMemory(true);
        string more = "";
        if (!OperatingSystem.IsBrowser() && GC.GetGCMemoryInfo(GCKind.FullBlocking) is var info)
            more = FormattableString.Invariant($", large objects {info.GenerationInfo[3].SizeAfterBytes >> 20} MB, heap taken {info.TotalCommittedBytes >> 20} MB");
        Console.WriteLine(FormattableString.Invariant($"{Places[_place]}: kept {kept >> 20} MB{more}, on the card {OnCard(game.Batches) >> 20} MB in {game.Batches.Length} batches, waited for the card {game.Surroundings.Waited}"));
    }

    /// <summary>The bytes of the models.</summary>
    static long OnCard(Batch[] batches) => batches.SelectMany(b => new[] { b.Model, b.Far, b.Farthest, b.Distant }).OfType<CelModel>().Distinct().Sum(m => Of(m.Solid) + Of(m.SolidIndex) + (m.CasterIndex == m.SolidIndex ? 0 : Of(m.CasterIndex)) + Of(m.Lines) + Of(m.LineIndex));
    static long Of(VertexBuffer? b) => b == null ? 0 : (long)b.VertexCount * b.VertexDeclaration.VertexStride;
    static long Of(IndexBuffer? b) => b == null ? 0 : (long)b.IndexCount * (b.IndexElementSize == IndexElementSize.SixteenBits ? 2 : 4);
}
