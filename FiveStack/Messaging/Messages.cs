namespace FiveStack.Messaging;

public enum MessageType
{
    Telemetry,
    Command,
    Result,
    AlarmEvent
}

public enum OperatingStatus
{
    Online,
    Offline,
    Fault
}

public enum LocalAlarmState
{
    Normal,
    Alarm,
    Unknown
}

public enum AlarmLifecycle
{
    Raised,
    ConditionCleared,
    Acknowledged,
    Reset
}

// Common fields every application message carries (REQ-INT-002).
public abstract record Message
{
    public Guid MessageId { get; init; } = Guid.NewGuid();
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public required string Source { get; init; }
    // Null for application-wide messages. For commands and results it is the target device.
    public string? DeviceId { get; init; }
    public abstract MessageType MessageType { get; }
}

public sealed record TelemetryRecord : Message
{
    public override MessageType MessageType => MessageType.Telemetry;
    // Per-device state order; TimestampUtc still identifies the input sample. Zero is unsequenced.
    public long UpdateSequence { get; init; }
    public double? Value { get; init; }
    public required string Unit { get; init; }
    public required OperatingStatus OperatingStatus { get; init; }
    public required LocalAlarmState LocalAlarmState { get; init; }
    // Empty for read-only sensors.
    public string ControlState { get; init; } = "";
    // Why there is no valid reading: the input fault's cause and file path (REQ-INT-007). Null when healthy.
    public string? Reason { get; init; }
}

public sealed record ControlCommand : Message
{
    public override MessageType MessageType => MessageType.Command;
    public required Guid CommandId { get; init; }
    public required string Action { get; init; }
    // An integer percentage for SetSpeed, Manual or Automatic for SetMode, otherwise null.
    public object? Payload { get; init; }
}

public sealed record CommandResult : Message
{
    public override MessageType MessageType => MessageType.Result;
    public required Guid CommandId { get; init; }
    public required string Action { get; init; }
    public required bool Accepted { get; init; }
    public string Reason { get; init; } = "";
    public string ControlState { get; init; } = "";
}

public sealed record AlarmEvent : Message
{
    public override MessageType MessageType => MessageType.AlarmEvent;
    public required string SourceDeviceId { get; init; }
    public required string ConditionId { get; init; }
    public required bool ConditionActive { get; init; }
    public required bool Acknowledged { get; init; }
    public required AlarmLifecycle Lifecycle { get; init; }
}
