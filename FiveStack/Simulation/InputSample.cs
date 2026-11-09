using FiveStack.Messaging;

namespace FiveStack.Simulation;

public sealed record InputSample(
    string DeviceId,
    double? Value,
    string Unit,
    OperatingStatus OperatingStatus,
    DateTime TimestampUtc,
    string? Error = null);
