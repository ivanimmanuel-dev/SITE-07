using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class AirQualitySensorTests
{
    private sealed class Input(string id, string unit, double value) : IInputSource
    {
        public InputSample Sample = new(id, value, unit, OperatingStatus.Online, DateTime.UtcNow);
        public InputSample ReadNext(string deviceId) => Sample;
        public void Reset() { }
        public void Dispose() { }
    }

    [TestMethod]
    [DataRow(0.0, LocalAlarmState.Normal)]
    [DataRow(999.0, LocalAlarmState.Normal)]
    [DataRow(1000.0, LocalAlarmState.Normal)]
    [DataRow(1001.0, LocalAlarmState.Alarm)]
    public void AirQualityThresholdPublishesSourceAndReading(double value, LocalAlarmState alarm)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", value);
        var sensor = new AirQualitySensor(input, bus);
        TelemetryRecord? record = null;
        using var sub = bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        Assert.IsNotNull(record);
        Assert.AreEqual(AirQualitySensor.Id, record.Source);
        Assert.AreEqual(AirQualitySensor.Id, record.DeviceId);
        Assert.AreEqual(value, record.Value);
        Assert.AreEqual("ppm", record.Unit);
        Assert.AreEqual(alarm, record.LocalAlarmState);
        Assert.AreEqual(input.Sample.TimestampUtc, record.TimestampUtc);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void AirQualityInvalidValueFaultsAndRetainsLastValidReading(double invalid)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", 850);
        var sensor = new AirQualitySensor(input, bus);
        TelemetryRecord? record = null;
        using var sub = bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        var time = sensor.LastValidTimestampUtc;
        input.Sample = input.Sample with { Value = invalid, TimestampUtc = DateTime.UtcNow.AddSeconds(1) };
        sensor.Poll();
        Assert.AreEqual(OperatingStatus.Fault, record!.OperatingStatus);
        Assert.IsNull(record.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
        Assert.AreEqual(850.0, sensor.LastValidValue);
        Assert.AreEqual(time, sensor.LastValidTimestampUtc);
    }

    [TestMethod]
    [DataRow("wrong", "ppm", OperatingStatus.Online)]
    [DataRow("AirQualitySensor", "kPa", OperatingStatus.Online)]
    [DataRow("AirQualitySensor", "ppm", OperatingStatus.Offline)]
    [DataRow("AirQualitySensor", "ppm", OperatingStatus.Fault)]
    public void AirQualityRejectsUnavailableOrMismatchedSamplesAndRecovers(string id, string unit, OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", 1001);
        var sensor = new AirQualitySensor(input, bus);
        sensor.Poll();
        input.Sample = input.Sample with { DeviceId = id, Unit = unit, OperatingStatus = status };
        sensor.Poll();
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
        Assert.AreEqual(1001.0, sensor.LastValidValue);
        input.Sample = input.Sample with { DeviceId = AirQualitySensor.Id, Unit = "ppm", OperatingStatus = OperatingStatus.Online, Value = 900 };
        sensor.Poll();
        Assert.AreEqual(LocalAlarmState.Normal, sensor.LocalAlarmState);
        Assert.AreEqual(900.0, sensor.LastValidValue);
    }

}
