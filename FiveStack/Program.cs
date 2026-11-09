using System.Globalization;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

using var bus = new MessageBus();
using var input = new SimulationDataReader();

var temperature = new TemperatureSensor(input, bus);
using var ventilation = new VentilationUnit(input, bus);
using var generator = new BackupGenerator(input, bus);
using var lighting = new EmergencyLighting(input, bus);

IMonitoredDevice[] devices =
[
    temperature,
    ventilation,
    generator,
    lighting
];

using var controller = new SCADAController(bus, devices);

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

Console.WriteLine("FiveStack - Sprint 1 terminal demonstration");
Console.WriteLine("Uses CSV input and the shared MessageBus.");
Console.WriteLine("Polling is manual: choose 1 to read the next CSV rows.");
Console.WriteLine("LabDoor is not included in this version.");

while (true)
{
    Console.WriteLine();
    Console.WriteLine("1 - Read next samples from all four devices");
    Console.WriteLine("2 - Start generator");
    Console.WriteLine("3 - Stop generator");
    Console.WriteLine("4 - Turn emergency lighting On");
    Console.WriteLine("5 - Turn emergency lighting Off");
    Console.WriteLine("6 - Set ventilation speed to 60%");
    Console.WriteLine("7 - Try invalid ventilation speed (150%)");
    Console.WriteLine("8 - Try commanding the read-only temperature sensor");
    Console.WriteLine("0 - Exit");
    Console.Write("Choose: ");

    string? choice = Console.ReadLine();

    if (choice is null || choice.Trim() == "0")
    {
        break;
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
}

Console.WriteLine("Demonstration ended.");