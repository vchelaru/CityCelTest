using CityGen;
using Xunit;

public class KeptTests
{
    /// <summary>Two copies of the game, or two sets of tests, may make the same file at once. The larger data makes a clash likely.</summary>
    [Fact]
    public void One_file_can_be_read_and_written_by_many_at_once()
    {
        var folder = Directory.CreateTempSubdirectory("kept").FullName;
        try
        {
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, thread =>
            {
                for (int n = 0; n < 40; n++)
                {
                    int from = (thread + n) % 3;                         // three that take the file from each other
                    var made = Enumerable.Repeat((byte)from, 50_000 + from).ToArray();
                    Assert.Equal(made, Kept.Get(folder, "one", [from.ToString()], () => made));
                }
            });
            Assert.Single(Directory.GetFiles(folder));
        }
        finally { Directory.Delete(folder, true); }
    }
}
