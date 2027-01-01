using CityCelTest;
using Xunit;

namespace CityCli.Tests;

public class FolderTests
{
    /// <summary>A command in a folder finds the city's files there. Tests after it that read CityFiles.Root looked for cars/van.txt in that folder, which was gone.</summary>
    [Fact]
    public void After_a_folder_is_gone_the_citys_files_are_the_real_ones_again()
    {
        using (var f = new Folder())
        {
            CityFiles.FindRoot();
            Assert.Equal(f.Root, CityFiles.Root);
        }
        Assert.Equal(Folder.Real, CityFiles.Root);
    }
}
