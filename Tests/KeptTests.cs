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

    /// <summary>
    /// Content/Land is committed, and every branch that changed the code of the land wrote a new hash into each of its files: two such branches met in 15 files that git can't merge.
    /// The hash of the sources is a line in hashes.txt, and a file changes only when what it holds does.
    /// </summary>
    [Fact]
    public void Other_code_with_the_same_result_changes_a_line_of_text_and_no_file()
    {
        var folder = Directory.CreateTempSubdirectory("kept").FullName;
        try
        {
            string List() => File.ReadAllText(Path.Combine(folder, Kept.Hashes));
            byte[] File_(string name) => File.ReadAllBytes(Path.Combine(folder, name + ".bin"));
            int made = 0;
            byte[] Get(string name, string code, params byte[] result) => Kept.InList(folder, name, [code], () => { made++; return result; }).What;

            Get("road", "code 1", 1, 2, 3);
            Get("far", "code 1", 4, 5);
            Assert.Equal([1, 2, 3], File_("road"));                      // nothing but the result
            var (list, written) = (List(), File.GetLastWriteTimeUtc(Path.Combine(folder, "road.bin")));
            Assert.Equal(["far", "road"], list.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' ')[0]));
            Assert.Equal([1, 2, 3], Get("road", "code 1", 9));
            Assert.Equal(2, made);

            // one branch changes the code: its line of the list, and the file as it was
            Assert.Equal([1, 2, 3], Get("road", "code 2", 1, 2, 3));
            Assert.Equal(3, made);
            Assert.Equal(written, File.GetLastWriteTimeUtc(Path.Combine(folder, "road.bin")));
            var other = List();
            Assert.Single(list.Split('\n').Zip(other.Split('\n')), l => l.First != l.Second);

            // git put the lines of two branches together (merge=union in .gitattributes): the one of this code counts, and the next one that is made leaves a single line
            File.WriteAllText(Path.Combine(folder, Kept.Hashes), list + other + "<<<<<<< nothing that belongs here\n");
            Assert.Equal([1, 2, 3], Get("road", "code 1", 9));
            Assert.Equal([1, 2, 3], Get("road", "code 2", 9));
            Assert.Equal([4, 5], Get("far", "code 1", 9));
            Assert.Equal(3, made);
            Assert.Equal([7], Get("road", "code 3", 7));
            Assert.Equal([7], File_("road"));
            Assert.Single(List().Split('\n'), l => l.StartsWith("road "));

            // a file that is not the one that its line was written for, as when a merge took the other branch's: made again
            File.WriteAllBytes(Path.Combine(folder, "road.bin"), [8]);
            Assert.Equal([7], Get("road", "code 3", 7));
            Assert.Equal(5, made);
            Assert.Equal([7], File_("road"));
            // and without writing, where the files belong to another plan
            Assert.Equal([6], Kept.InList(folder, "road", ["code 4"], () => [6], writes: false).What);
            Assert.Equal([7], File_("road"));
        }
        finally { Directory.Delete(folder, true); }
    }
}
