namespace Torch;

public enum LogLevel { Trace, Information, Warning, Error }

public readonly record struct LogEntry(DateTimeOffset Timestamp, LogLevel Level, string Message);

public sealed class Logger
{
    public event Action<LogEntry>? MessageWritten;

    public void Trace(string message) => Write(LogLevel.Trace, message);
    public void Information(string message) => Write(LogLevel.Information, message);
    public void Warning(string message) => Write(LogLevel.Warning, message);
    public void Error(string message) => Write(LogLevel.Error, message);

    public void Write(LogLevel level, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        MessageWritten?.Invoke(new(DateTimeOffset.UtcNow, level, message));
    }
}
