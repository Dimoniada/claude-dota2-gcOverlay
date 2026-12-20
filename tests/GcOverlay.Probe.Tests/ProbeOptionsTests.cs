using GcOverlay.Core.Gsi;
using GcOverlay.Probe;

namespace GcOverlay.Probe.Tests;

public class ProbeOptionsTests
{
    private static string? NoEnv(string _) => null;

    [Fact]
    public void Reads_key_and_port_from_args()
    {
        var options = ProbeOptions.Parse(["--steam-key", "ABC", "--port", "50000"], NoEnv);

        Assert.Equal(new ProbeOptions("ABC", 50000), options);
    }

    [Fact]
    public void Falls_back_to_env_key()
    {
        var options = ProbeOptions.Parse([], name => name == "GCO_STEAM_KEY" ? "FROM-ENV" : null);

        Assert.Equal("FROM-ENV", options.SteamKey);
    }

    [Fact]
    public void Defaults_port_52790()
    {
        Assert.Equal(GsiConfig.DefaultPort, ProbeOptions.Parse([], NoEnv).Port);
        Assert.Equal(52790, GsiConfig.DefaultPort);
    }

    [Theory]
    [InlineData("--port", "abc")]
    [InlineData("--port", "70000")]
    [InlineData("--steam-key")]
    [InlineData("--unknown")]
    public void Rejects_bad_arguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => ProbeOptions.Parse(args, NoEnv));
    }
}
