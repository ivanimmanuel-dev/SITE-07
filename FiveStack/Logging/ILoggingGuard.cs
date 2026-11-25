namespace FiveStack.Logging;

public interface ILoggingGuard
{
    bool CanOperate { get; }
    string? Error { get; }
}

public sealed record LoggingStatus(bool Ready, string? Error, int PendingCount, bool Closed);
