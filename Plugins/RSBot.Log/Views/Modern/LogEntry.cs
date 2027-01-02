using System;
using RSBot.Core;

namespace RSBot.Log.Views.Modern;

public sealed class LogEntry
{
    public LogEntry(DateTime time, string message, LogLevel level)
    {
        Time = time;
        Message = message;
        Level = level;
    }

    public DateTime Time { get; }

    public string Message { get; }

    public LogLevel Level { get; }

    public string Display => $"[{Time:HH:mm:ss}]\t<{Level}>\t{Message}";
}
