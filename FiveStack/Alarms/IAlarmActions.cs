namespace FiveStack.Alarms;

public enum AlarmSummary { Normal, Active, Acknowledged, Cleared }

public sealed record RetainedAlarm(
    string DeviceId, string ConditionId, bool ConditionActive, bool Acknowledged,
    double? Value, string Unit, DateTime TimestampUtc);

// State changes are separate from event delivery. AlarmSystem must still send its
// command result and telemetry if an AlarmEvent subscriber fails.
public sealed record AlarmActionResult(
    bool Accepted, string Reason = "", IReadOnlyList<Exception>? DeliveryErrors = null);

public interface IAlarmActions
{
    AlarmSummary Summary { get; }
    IReadOnlyList<RetainedAlarm> GetAlarms();
    AlarmActionResult Acknowledge();
    AlarmActionResult Reset();
}
