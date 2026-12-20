using GcOverlay.Core.Dota;
using GcOverlay.Core.Gsi;
using GcOverlay.Core.Steam;
using GcOverlay.Probe;
using Microsoft.Extensions.Logging;

// Composition root of the probe: wires the Core pieces together and records everything to a .jsonl file.
ProbeOptions options;
try
{
    options = ProbeOptions.Parse(args, Environment.GetEnvironmentVariable);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 64;
}

var dota = new DotaInstallLocator(new WindowsRegistryReader()).FindDotaFolder();
if (dota is null)
{
    Console.Error.WriteLine("Dota 2 not found. Is Steam installed?");
    return 1;
}

using var loggerFactory = LoggerFactory.Create(builder => builder
    .AddSimpleConsole(o => o.SingleLine = true)
    .SetMinimumLevel(LogLevel.Warning));

var existingToken = GsiConfigWriter.TryReadToken(dota);
var config = existingToken is null ? GsiConfig.CreateNew(options.Port) : new GsiConfig(options.Port, existingToken);
Console.WriteLine($"Dota 2 found:        {dota}");
Console.WriteLine($"Game data feed file: {GsiConfigWriter.Install(dota, config)}");

using var recorder = new ProbeRecorder(Environment.CurrentDirectory, TimeProvider.System, Console.Out);
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
ISteamWebApi? steam = options.SteamKey is { } key ? new SteamWebApiClient(http, key) : null;
var session = new ProbeSession(
    steam,
    new ConsoleLogTailer(ConsoleLogTailer.DefaultPath(dota)),
    recorder,
    TimeProvider.System,
    options.SteamKey);

await using var listener = new GsiListener(config, loggerFactory.CreateLogger<GsiListener>());
listener.PayloadReceived += session.OnGsiPayload;
try
{
    listener.Start();
}
catch (GsiListenerException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

Console.WriteLine();
Console.WriteLine(existingToken is null
    ? "Restart Dota 2 now if it is running."
    : "Using the existing game data feed file. Restart Dota 2 only if it was already running before the first probe run.");
Console.WriteLine("Optional: add -condebug to Dota's launch options.");
if (steam is null)
{
    Console.WriteLine("No Steam key given, so Steam calls are skipped. Use --steam-key <key> or set GCO_STEAM_KEY.");
}

Console.WriteLine($"Recording to {recorder.FilePath}. Press Ctrl+C to stop.");
Console.WriteLine();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
try
{
    while (await timer.WaitForNextTickAsync(stop.Token))
    {
        await session.TickAsync(stop.Token);
    }
}
catch (OperationCanceledException)
{
    // Ctrl+C
}

Console.WriteLine();
Console.WriteLine($"Done. Send {recorder.FilePath} to Claude.");
return 0;
