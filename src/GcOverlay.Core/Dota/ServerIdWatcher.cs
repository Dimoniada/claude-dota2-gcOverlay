namespace GcOverlay.Core.Dota;

/// <summary>
/// Keeps track of the game server of the owner's current match. The reconnect file is the main source;
/// console.log (only written with -condebug) is the backup.
/// </summary>
public sealed class ServerIdWatcher(string? reconnectPath, ConsoleLogTailer? console, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private DateTime _fileWriteUtc = DateTime.MinValue;
    private ulong? _fromFile;
    private ulong? _fromConsole;
    private DateTime _consoleSeenUtc = DateTime.MinValue;

    /// <summary>
    /// The latest known server ID, or null. The file is re-read only when its write time changed.
    /// A server from console.log wins only when it was seen after the file's last change.
    /// </summary>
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
