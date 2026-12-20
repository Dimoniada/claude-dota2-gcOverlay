using GcOverlay.Core.Settings;

namespace GcOverlay.Core.Tests.Settings;

public class AppPathsTests
{
    [Fact]
    public void Folders_use_the_name_with_a_small_g() =>
        Assert.Equal("gcOverlay", AppPaths.AppFolderName);
}
