using GcOverlay.Core.Logging;
using GcOverlay.Core.Tests.TestDoubles;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Tests.Logging;

public class FileLoggerProviderTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string LogFile(string suffix = "") => _temp.Combine($"gcoverlay{suffix}.log");

    [Fact]
    public void Logger_writes_and_rolls_at_max_bytes()
    {
        using (var provider = new FileLoggerProvider(_temp.Path, maxBytes: 300, maxFiles: 3, () => []))
        {
            var logger = provider.CreateLogger("Test");
            for (var i = 0; i < 10; i++)
            {
                logger.LogInformation("line number {Number} with some padding text", i);
            }
        }

        Assert.True(File.Exists(LogFile()));
        Assert.True(File.Exists(LogFile(".1")));
        Assert.True(new FileInfo(LogFile()).Length <= 300);
        Assert.Contains("line number 9", File.ReadAllText(LogFile()));
    }

    [Fact]
    public void Logger_keeps_max_files()
    {
        using (var provider = new FileLoggerProvider(_temp.Path, maxBytes: 120, maxFiles: 3, () => []))
        {
            var logger = provider.CreateLogger("Test");
            for (var i = 0; i < 50; i++)
            {
                logger.LogWarning("entry {Number} padded to fill the file quickly", i);
            }
        }

        Assert.Equal(
            ["gcOverlay.1.log", "gcOverlay.2.log", "gcOverlay.log"],
            Directory.GetFiles(_temp.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Logger_redacts_secrets()
    {
        var secret = "TOPSECRET-KEY";
        using (var provider = new FileLoggerProvider(_temp.Path, maxBytes: 100_000, maxFiles: 3, () => [secret, ""]))
        {
            var logger = provider.CreateLogger("Test");
            logger.LogError(new InvalidOperationException($"failed with {secret}"), "Request with key={Key}", secret);
        }

        var text = File.ReadAllText(LogFile());
        Assert.DoesNotContain(secret, text);
        Assert.Contains("***", text);
        Assert.Contains("[Error] Test", text);
    }

    [Fact]
    public void Debug_messages_are_skipped()
    {
        using (var provider = new FileLoggerProvider(_temp.Path, maxBytes: 100_000, maxFiles: 3, () => []))
        {
            provider.CreateLogger("Test").LogDebug("noise");
        }

        Assert.False(File.Exists(LogFile()) && File.ReadAllText(LogFile()).Contains("noise", StringComparison.Ordinal));
    }
}
