using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Logging;

/// <summary>
/// A rolling, size-capped log file (design 6.5): <c>gcOverlay.log</c>, then <c>gcOverlay.1.log</c> … up to
/// <paramref name="maxFiles"/> files. Every current secret (API keys) is replaced with *** before a line is written.
/// </summary>
public sealed class FileLoggerProvider(string folder, long maxBytes, int maxFiles, Func<IEnumerable<string>> secrets, LogLevel minLevel = LogLevel.Information)
    : ILoggerProvider
{
    private const string BaseName = "gcOverlay";
    private readonly Lock _gate = new();

    private LogLevel MinLevel => minLevel;

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Write(LogLevel level, string category, string message, Exception? exception)
    {
        var line = new StringBuilder()
            .Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(" [").Append(level).Append("] ").Append(category).Append(": ").Append(message);
        if (exception is not null)
        {
            line.Append(Environment.NewLine).Append(exception);
        }

        var text = Redact(line.Append(Environment.NewLine).ToString());
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var path = PathFor(0);
                var size = File.Exists(path) ? new FileInfo(path).Length : 0;
                if (size > 0 && size + Encoding.UTF8.GetByteCount(text) > maxBytes)
                {
                    Roll();
                }

                File.AppendAllText(path, text, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Logging must never break the app.
            }
        }
    }

    private void Roll()
    {
        var oldest = PathFor(maxFiles - 1);
        if (File.Exists(oldest))
        {
            File.Delete(oldest);
        }

        for (var i = maxFiles - 2; i >= 0; i--)
        {
            if (File.Exists(PathFor(i)))
            {
                File.Move(PathFor(i), PathFor(i + 1), overwrite: true);
            }
        }
    }

    private string PathFor(int index) =>
        Path.Combine(folder, index == 0 ? $"{BaseName}.log" : string.Create(CultureInfo.InvariantCulture, $"{BaseName}.{index}.log"));

    private string Redact(string text)
    {
        foreach (var secret in secrets().Where(s => !string.IsNullOrEmpty(s)))
        {
            text = text.Replace(secret, "***", StringComparison.Ordinal);
        }

        return text;
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= provider.MinLevel && logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Write(logLevel, category, formatter(state, exception), exception);
            }
        }
    }
}
