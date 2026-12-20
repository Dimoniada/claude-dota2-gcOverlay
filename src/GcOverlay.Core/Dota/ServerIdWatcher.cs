namespace GcOverlay.Core.Dota;

public sealed class ServerIdWatcher(string? reconnectPath, ConsoleLogTailer? console, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private DateTime _fileWriteUtc = DateTime.MinValue;
    private ulong? _fromFile;
    private ulong? _fromConsole;
    private DateTime _consoleSeenUtc = DateTime.MinValue;

    public ulong? Poll()
    {
        ReadFileIfChanged();
        foreach (var line in console?.ReadNewLines() ?? [])
        {
            if (ConsoleServerIds.FindIn(line) is { } id)
            {
                _fromConsole = id;
                _consoleSeenUtc = _time.GetUtcNow().UtcDateTime;
            }
        }

        return _fromConsole is { } fromConsole && (_fromFile is null || _consoleSeenUtc > _fileWriteUtc)
            ? fromConsole
            : _fromFile;
    }

    private void ReadFileIfChanged()
    {
        if (reconnectPath is null || !File.Exists(reconnectPath))
        {
            return;
        }

        var writeUtc = File.GetLastWriteTimeUtc(reconnectPath);
        if (writeUtc == _fileWriteUtc)
        {
            return;
        }

        if (ReconnectFile.TryRead(reconnectPath) is { } info)
        {
            _fromFile = info.ServerSteamId;
            _fileWriteUtc = writeUtc;
        }
    }
}
