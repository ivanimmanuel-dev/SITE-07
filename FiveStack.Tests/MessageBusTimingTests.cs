using System.Diagnostics;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

// REQ-NFR-003 asks for each telemetry update and command outcome to reach the HMI within
// two seconds, with measured timings. These tests measure the MessageBus share of that
// budget. The asserted limits are deliberately generous so a slow build machine does not
// fail them, and the measured numbers are printed and recorded in Tests/Results.
[TestClass]
public sealed class MessageBusTimingTests
{
    public TestContext TestContext { get; set; } = null!;

    private const double OneCycleLimitMs = 100;
    private const double CommandRoundTripLimitMs = 100;

    private static readonly string[] Devices =
    [
        "LabDoor", "VentilationUnit", "BackupGenerator", "EmergencyLighting", "FireSuppression",
        "AlarmSystem", "TemperatureSensor", "PressureSensor", "AirQualitySensor"
    ];

    private static TelemetryRecord Telemetry(string device) => new()
    {
        Source = device,
        DeviceId = device,
        Value = 24,
        Unit = "C",
        OperatingStatus = OperatingStatus.Online,
        LocalAlarmState = LocalAlarmState.Normal
    };

    private static double Percentile(List<double> sorted, double fraction) =>
        sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * fraction) - 1)];

    private static string Summary(string label, List<double> milliseconds)
    {
        var sorted = milliseconds.OrderBy(x => x).ToList();
        return $"{label}: n={sorted.Count} mean={sorted.Average():F4} ms " +
               $"p50={Percentile(sorted, 0.50):F4} ms p99={Percentile(sorted, 0.99):F4} ms max={sorted[^1]:F4} ms";
    }

    [TestMethod]
    public void NineDeviceCycle_WithFourSubscribers_DeliversEachUpdateWellInsideTwoSeconds()
    {
        using var bus = new MessageBus();
        // Stand-ins for the controller, DataLogger, AlarmManager and dashboard.
        int delivered = 0;
        for (int i = 0; i < 4; i++)
        {
            bus.Subscribe<TelemetryRecord>(_ => delivered++);
        }
        var messages = Devices.Select(Telemetry).ToArray();

        // Warm up so JIT compilation is not counted.
        for (int i = 0; i < 50; i++)
        {
            foreach (var message in messages) bus.Publish(message);
        }
        delivered = 0;

        const int cycles = 1000;
        var cycleMs = new List<double>(cycles);
        var publishMs = new List<double>(cycles * Devices.Length);
        for (int cycle = 0; cycle < cycles; cycle++)
        {
            long cycleStart = Stopwatch.GetTimestamp();
            foreach (var message in messages)
            {
                long start = Stopwatch.GetTimestamp();
                bus.Publish(message);
                publishMs.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            cycleMs.Add(Stopwatch.GetElapsedTime(cycleStart).TotalMilliseconds);
        }

        TestContext.WriteLine(Summary("one publish (9 devices x 4 subscribers)", publishMs));
        TestContext.WriteLine(Summary("one full 9-device polling cycle", cycleMs));
        Assert.AreEqual(cycles * Devices.Length * 4, delivered, "Every update must reach every subscriber once.");
        Assert.IsLessThan(OneCycleLimitMs, cycleMs.Max(), "A 9-device cycle should take far less than 100 ms.");
    }

    [TestMethod]
    public void NineDevicesPublishingConcurrently_AllUpdatesDeliveredQuickly()
    {
        using var bus = new MessageBus();
        int delivered = 0;
        for (int i = 0; i < 4; i++)
        {
            bus.Subscribe<TelemetryRecord>(_ => Interlocked.Increment(ref delivered));
        }
        const int perDevice = 500;

        var stopwatch = Stopwatch.StartNew();
        Parallel.ForEach(Devices, new ParallelOptions { MaxDegreeOfParallelism = Devices.Length }, device =>
        {
            var message = Telemetry(device);
            for (int i = 0; i < perDevice; i++) bus.Publish(message);
        });
        stopwatch.Stop();

        TestContext.WriteLine(
            $"9 threads x {perDevice} updates x 4 subscribers = {delivered} deliveries in {stopwatch.Elapsed.TotalMilliseconds:F2} ms");
        Assert.AreEqual(Devices.Length * perDevice * 4, delivered);
        Assert.IsLessThan(2000, stopwatch.Elapsed.TotalMilliseconds, "4,500 updates must finish inside the two-second budget.");
    }

    [TestMethod]
    public void CommandRoundTrip_ThroughRealVentilationUnit_ReturnsResultAndTelemetryQuickly()
    {
        using var bus = new MessageBus();
        using var input = new SteadyInput();
        using var unit = new VentilationUnit(input, bus);
        unit.Poll();

        var resultAt = new List<long>();
        var telemetryAt = new List<long>();
        bus.Subscribe<CommandResult>(_ => resultAt.Add(Stopwatch.GetTimestamp()));
        bus.Subscribe<TelemetryRecord>(t =>
        {
            if (t.Source == "VentilationUnit") telemetryAt.Add(Stopwatch.GetTimestamp());
        });

        // Warm up.
        for (int i = 0; i < 50; i++) Send(bus, i % 101);
        resultAt.Clear();
        telemetryAt.Clear();

        const int rounds = 1000;
        var resultMs = new List<double>(rounds);
        var telemetryMs = new List<double>(rounds);
        for (int i = 0; i < rounds; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Send(bus, i % 101);
            resultMs.Add(Stopwatch.GetElapsedTime(start, resultAt[i]).TotalMilliseconds);
            telemetryMs.Add(Stopwatch.GetElapsedTime(start, telemetryAt[i]).TotalMilliseconds);
        }

        TestContext.WriteLine(Summary("command -> CommandResult", resultMs));
        TestContext.WriteLine(Summary("command -> updated telemetry", telemetryMs));
        Assert.AreEqual(rounds, resultAt.Count);
        Assert.IsLessThan(CommandRoundTripLimitMs, resultMs.Max());
        Assert.IsLessThan(CommandRoundTripLimitMs, telemetryMs.Max());
    }

    private static void Send(IMessageBus bus, int speed) => bus.Publish(new ControlCommand
    {
        Source = "SCADAController",
        DeviceId = "VentilationUnit",
        CommandId = Guid.NewGuid(),
        Action = "SetSpeed",
        Payload = speed
    });

    private sealed class SteadyInput : IInputSource
    {
        public InputSample ReadNext(string deviceId) =>
            new(deviceId, 90, "%", OperatingStatus.Online, DateTime.UtcNow);

        public void Reset() { }

        public void Dispose() { }
    }
}
