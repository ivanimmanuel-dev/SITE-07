using System.Globalization;
using FiveStack.Controllers;
using FiveStack.Devices;

// One shared bus, the reader, nine devices and the controller, created in startup order.
// An optional argument names another data folder, e.g. the test fixtures for the Sprint 1 checks.
using var host = new PrototypeHost(args.Length > 0 ? args[0] : null, enableLogging: true);
var controller = host.Controller;

controller.TelemetryReceived += record =>
{
    string value = record.Value?.ToString(
        "0.##", CultureInfo.InvariantCulture) ?? "Unavailable";

    Console.WriteLine(
        $"[READING] {record.DeviceId}: {value} {record.Unit}" +
        $" | Status: {record.OperatingStatus}" +
        $" | Local alarm: {record.LocalAlarmState}" +
        $" | Control: {record.ControlState}");
};

controller.CommandCompleted += result =>
{
    Console.WriteLine(
        $"[RESULT] {result.DeviceId} / {result.Action}" +
        $" | {(result.Accepted ? "ACCEPTED" : "REJECTED")}" +
        $" | State: {result.ControlState}" +
        $" | Command ID: {result.CommandId}");

    if (!string.IsNullOrWhiteSpace(result.Reason))
    {
        Console.WriteLine($"  Reason: {result.Reason}");
    }
};

Console.WriteLine("SITE-07 SCADA simulation");
Console.WriteLine("Uses CSV input and the shared MessageBus.");
Console.WriteLine("Choose 1 to read the next CSV rows once, or 11 to poll once per second.");
Console.WriteLine("Readings must arrive before a device accepts commands.");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 - Read next samples from all nine devices");
    Console.WriteLine("2 - Start generator");
    Console.WriteLine("3 - Stop generator");
    Console.WriteLine("4 - Turn emergency lighting On");
    Console.WriteLine("5 - Turn emergency lighting Off");
    Console.WriteLine("6 - Set ventilation speed to 60%");
    Console.WriteLine("7 - Try invalid ventilation speed (150%)");
    Console.WriteLine("8 - Try commanding the read-only temperature sensor");
    Console.WriteLine("9 - Lock the lab door");
    Console.WriteLine("10 - Unlock the lab door");
    Console.WriteLine("11 - Poll once per second for 10 seconds");
    Console.WriteLine("12 - Acknowledge retained alarms");
    Console.WriteLine("13 - Reset cleared and acknowledged alarms");
    Console.WriteLine("14 - Show retained alarms");
    Console.WriteLine("15 - Retry logging");
    Console.WriteLine("16 - Show logging status");
    Console.WriteLine("0 - Exit");
    Console.Write("Choose: ");

    string? choice = Console.ReadLine();

    if (choice is null || choice.Trim() == "0")
    {
        if (await host.Logger!.TryCloseAsync())
            break;
        Console.WriteLine("Cannot close while messages are unsaved. Restore storage and choose 15 to retry.");
        if (choice is null)
            await Task.Delay(1000);
        continue;
    }

    try
    {
        switch (choice.Trim())
        {
            case "1":
                controller.PollOnce();
                break;
            case "2":
                controller.SendCommand(BackupGenerator.Id, "Start");
                break;
            case "3":
                controller.SendCommand(BackupGenerator.Id, "Stop");
                break;
            case "4":
                controller.SendCommand(EmergencyLighting.Id, "On");
                break;
            case "5":
                controller.SendCommand(EmergencyLighting.Id, "Off");
                break;
            case "6":
                controller.SendCommand(
                    VentilationUnit.Id, "SetSpeed", 60);
                break;
            case "7":
                controller.SendCommand(
                    VentilationUnit.Id, "SetSpeed", 150);
                break;
            case "8":
                controller.SendCommand(
                    TemperatureSensor.Id, "Start");
                break;
            case "9":
                controller.SendCommand(LabDoor.Id, "Lock");
                break;
            case "10":
                controller.SendCommand(LabDoor.Id, "Unlock");
                break;
            case "11":
                await PollingLoop.RunAsync(
                    controller.PollOnce,
                    TimeSpan.FromSeconds(1),
                    cycles: 10,
                    onError: failure => Console.WriteLine($"[ERROR] {failure.Message}"));
                break;
            case "12":
                controller.SendCommand(AlarmSystem.Id, "Acknowledge");
                break;
            case "13":
                controller.SendCommand(AlarmSystem.Id, "Reset");
                break;
            case "14":
                break;
            case "15":
                Console.WriteLine(await host.Logger!.RetryAsync() ? "Logging restored." : host.Logger.Error);
                break;
            case "16":
                Console.WriteLine($"[LOGGING] Ready: {host.Logger!.CanOperate} | Pending: {host.Logger.PendingCount} | Error: {host.Logger.Error}");
                break;
            default:
                Console.WriteLine("Choose an option from the menu.");
                break;
        }
    }
    catch (AggregateException error)
    {
        foreach (var failure in error.Flatten().InnerExceptions)
        {
            Console.WriteLine($"[ERROR] {failure.Message}");
        }
    }

    if (choice.Trim() is "1" or "11" or "12" or "13" or "14")
    {
        ShowAlarms();
    }
}

void ShowAlarms()
{
    Console.WriteLine($"[ALARMS] {host.AlarmManager.Summary}");
    var alarms = host.AlarmManager.GetAlarms();
    if (alarms.Count == 0)
    {
        Console.WriteLine("  No retained alarms.");
        return;
    }

    foreach (var alarm in alarms.OrderBy(a => a.DeviceId).ThenBy(a => a.ConditionId))
    {
        string value = alarm.Value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "Unavailable";
        Console.WriteLine(
            $"  {alarm.DeviceId} / {alarm.ConditionId}" +
            $" | {(alarm.ConditionActive ? "Active" : "Cleared")}" +
            $" | {(alarm.Acknowledged ? "Acknowledged" : "Not acknowledged")}" +
            $" | Recorded value: {value} {alarm.Unit}" +
            $" | Recorded at: {alarm.TimestampUtc:O}");
    }
}

Console.WriteLine("Demonstration ended.");
