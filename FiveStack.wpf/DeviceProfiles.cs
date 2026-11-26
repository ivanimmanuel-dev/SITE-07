using System.Collections.Generic;

namespace FiveStack.wpf;

public enum ControlKind
{
    Button,
    SpeedInput
}

// One command in a device row.
//   ActiveWhen      start of the device setting this command selects, so the current setting lights up
//   RequiresSetting start of the setting the device must be in before this command is offered
//   BlockedWhen     start of a setting in which the device rejects this command, so it is not offered
//   Dangerous       irreversible; drawn in red and confirmed before it is sent (REQ-USE-004)
public sealed record ControlSpec(
    string Label,
    string Action,
    object? Payload = null,
    string? ActiveWhen = null,
    string? RequiresSetting = null,
    string? BlockedWhen = null,
    ControlKind Kind = ControlKind.Button,
    bool Dangerous = false);

// Presentation facts for one device: names, what a percentage reading measures,
// the alarm limits from REQ-FUN-016 and the named commands.
public sealed record DeviceProfile(
    string DeviceId,
    string Lamp,
    string Name,
    string Measures,
    double ScaleMin,
    double ScaleMax,
    double? Low,
    double? High,
    IReadOnlyList<ControlSpec> Controls);

public static class DeviceProfiles
{
    private static readonly ControlSpec[] None = [];

    public static readonly IReadOnlyList<DeviceProfile> All =
    [
        new("LabDoor", "DOOR", "Lab Door", "Actuator", 0, 100, 20, null,
            [new("Lock", "Lock", ActiveWhen: "Locked"),
             new("Unlock", "Unlock", ActiveWhen: "Unlocked")]),
        new("TemperatureSensor", "TEMP", "Temperature", "", 0, 50, null, 30, None),
        new("PressureSensor", "PRESS", "Pressure", "", 70, 140, 95, 115, None),
        new("AirQualitySensor", "AIR", "Air Quality", "", 0, 1500, null, 1000, None),
        new("VentilationUnit", "VENT", "Ventilation", "Fan", 0, 100, 20, null,
            [new("Manual", "SetMode", "Manual", ActiveWhen: "Manual"),
             new("Auto", "SetMode", "Automatic", ActiveWhen: "Automatic"),
             new("Set", "SetSpeed", RequiresSetting: "Manual", Kind: ControlKind.SpeedInput)]),
        new("BackupGenerator", "GEN", "Backup Generator", "Fuel level", 0, 100, 20, null,
            [new("Start", "Start", ActiveWhen: "Running"),
             new("Stop", "Stop", ActiveWhen: "Stopped")]),
        new("EmergencyLighting", "LIGHT", "Emergency Lighting", "Battery", 0, 100, 20, null,
            [new("On", "On", ActiveWhen: "On"),
             new("Off", "Off", ActiveWhen: "Off")]),
        new("FireSuppression", "FIRE", "Fire Suppression", "Suppressant level", 0, 100, 20, null,
            // Once activated, the device rejects everything until the application restarts.
            [new("Arm", "Arm", ActiveWhen: "Armed", BlockedWhen: "Activated"),
             new("Activate", "Activate", ActiveWhen: "Activated", RequiresSetting: "Armed", BlockedWhen: "Activated",
                 Dangerous: true)]),
        new("AlarmSystem", "ALARM", "Alarm System", "Signal strength", 0, 100, 20, null,
            [new("Acknowledge all", "Acknowledge", ActiveWhen: "Acknowledged"),
             new("Reset", "Reset")])
    ];
}
