using GcOverlay.Core.Dota;

namespace GcOverlay.Core.Tests.Dota;

public class VdfParserTests
{
    [Fact]
    public void Parses_nested_blocks()
    {
        var root = VdfParser.Parse("\"a\" { \"b\" \"1\" }");

        Assert.Equal("1", root.Children["a"].Children["b"].Value);
    }

    [Fact]
    public void Child_keys_are_case_insensitive()
    {
        var root = VdfParser.Parse("\"LibraryFolders\" { }");

        Assert.True(root.Children.ContainsKey("libraryfolders"));
    }

    [Fact]
    public void Unescapes_backslashes_and_quotes()
    {
        var root = VdfParser.Parse("\"path\" \"C:\\\\Games\\\\Steam \\\"X\\\"\"");

        Assert.Equal("C:\\Games\\Steam \"X\"", root.Children["path"].Value);
    }

    [Fact]
    public void Ignores_line_comments()
    {
        var root = VdfParser.Parse("// header comment\n\"a\" \"1\" // trailing\n\"b\" \"2\"");

        Assert.Equal("1", root.Children["a"].Value);
        Assert.Equal("2", root.Children["b"].Value);
    }

    [Fact]
    public void Throws_on_unbalanced_braces()
    {
        Assert.Throws<FormatException>(() => VdfParser.Parse("\"a\" { \"b\" \"1\""));
    }

    [Fact]
    public void FindLibrariesWithApp_returns_only_libraries_listing_app()
    {
        const string vdf = """
            "libraryfolders"
            {
            	"0"
            	{
            		"path"		"C:\\Program Files (x86)\\Steam"
            		"apps"
            		{
            			"228980"		"123"
            		}
            	}
            	"1"
            	{
            		"path"		"D:\\Steam Library"
            		"apps"
            		{
            			"570"		"456"
            		}
            	}
            }
            """;

        var libraries = SteamLibraries.FindLibrariesWithApp(VdfParser.Parse(vdf), "570");

        Assert.Equal(["D:\\Steam Library"], libraries);
    }
}
