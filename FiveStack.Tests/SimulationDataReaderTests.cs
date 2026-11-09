using System.Globalization;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class SimulationDataReaderTests
{
    private string directory = null!;
    private SimulationDataReader reader = null!;

    [TestInitialize]
    public void Setup()
    {
        directory = Path.Combine(Path.GetTempPath(), "SITE07-ReaderTests-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        reader = new SimulationDataReader(directory, new StepClock());
    }

    [TestCleanup]
    public void Cleanup()
    {
        reader.Dispose();
        string target = Path.GetFullPath(directory);
        string prefix = Path.Combine(Path.GetFullPath(Path.GetTempPath()), "SITE07-ReaderTests-");
        if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unexpected test directory.");
        Directory.Delete(target, recursive: true);
    }

    private void Write(string device, params string[] rows)
    {
        File.WriteAllLines(Path.Combine(directory, device + ".csv"),
            new[] { "DeviceId,Value,Unit,Status" }.Concat(rows));
    }

    [TestMethod]
    public void ReadNext_LoopsWithFreshUtcTimestamps()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online",
            "TemperatureSensor,31,C,Online", "TemperatureSensor,26,C,Online");
        InputSample[] samples = Enumerable.Range(0, 4)
            .Select(_ => reader.ReadNext("TemperatureSensor")).ToArray();
        CollectionAssert.AreEqual(new double?[] { 24, 31, 26, 24 },
            samples.Select(sample => sample.Value).ToArray());
        for (int i = 0; i < samples.Length; i++)
        {
            Assert.AreEqual(DateTimeKind.Utc, samples[i].TimestampUtc.Kind);
            Assert.IsNull(samples[i].Error);
            if (i > 0)
                Assert.IsTrue(samples[i].TimestampUtc > samples[i - 1].TimestampUtc);
        }
    }

    [TestMethod]
    public void ReadNext_KeepsIndependentDevicePositions()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online", "TemperatureSensor,25,C,Online");
        Write("PressureSensor", "PressureSensor,100,kPa,Online", "PressureSensor,101,kPa,Online");
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
        Assert.AreEqual(100d, reader.ReadNext("PressureSensor").Value);
        Assert.AreEqual(25d, reader.ReadNext("TemperatureSensor").Value);
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
        Assert.AreEqual(101d, reader.ReadNext("PressureSensor").Value);
    }

    [TestMethod]
    [DataRow("TemperatureSensor", "C", "-12.5", true)]
    [DataRow("PressureSensor", "kPa", "0", true)]
    [DataRow("PressureSensor", "kPa", "115", true)]
    [DataRow("PressureSensor", "kPa", "-1", false)]
    [DataRow("AirQualitySensor", "ppm", "0", true)]
    [DataRow("AirQualitySensor", "ppm", "1001", true)]
    [DataRow("AirQualitySensor", "ppm", "-1", false)]
    [DataRow("LabDoor", "%", "0", true)]
    [DataRow("LabDoor", "%", "100", true)]
    [DataRow("LabDoor", "%", "-1", false)]
    [DataRow("LabDoor", "%", "101", false)]
    [DataRow("VentilationUnit", "%", "75", true)]
    [DataRow("BackupGenerator", "%", "50", true)]
    [DataRow("EmergencyLighting", "%", "80", true)]
    [DataRow("FireSuppression", "%", "60", true)]
    [DataRow("AlarmSystem", "%", "19", true)]
    public void ReadNext_ValidatesDeviceRanges(string device, string unit, string value, bool valid)
    {
        Write(device, $"{device},{value},{unit},Online");
        InputSample sample = reader.ReadNext(device);
        Assert.AreEqual(valid ? OperatingStatus.Online : OperatingStatus.Fault, sample.OperatingStatus);
        Assert.AreEqual(device, sample.DeviceId);
        Assert.AreEqual(unit, sample.Unit);
        if (valid)
        {
            Assert.AreEqual(double.Parse(value, CultureInfo.InvariantCulture), sample.Value);
            Assert.IsNull(sample.Error);
        }
        else
        {
            Assert.IsNull(sample.Value);
            Assert.IsNotNull(sample.Error);
        }
    }

    [TestMethod]
    [DataRow("abc")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("-Infinity")]
    [DataRow("1e9999")]
    [DataRow("")]
    public void ReadNext_RejectsInvalidOnlineNumbers(string value)
    {
        Write("TemperatureSensor", $"TemperatureSensor,{value},C,Online");
        InputSample sample = reader.ReadNext("TemperatureSensor");
        Assert.AreEqual(OperatingStatus.Fault, sample.OperatingStatus);
        Assert.IsNull(sample.Value);
        StringAssert.Contains(sample.Error!, "TemperatureSensor.csv");
        StringAssert.Contains(sample.Error!, "Row 2");
    }

    [TestMethod]
    [DataRow("OtherDevice,24,C,Online")]
    [DataRow("TemperatureSensor,24,kPa,Online")]
    [DataRow("TemperatureSensor,24,C,Unknown")]
    [DataRow("TemperatureSensor,24,C,0")]
    [DataRow("TemperatureSensor,24,C")]
    [DataRow("TemperatureSensor,24,C,Online,extra")]
    [DataRow("\"TemperatureSensor,24,C,Online")]
    [DataRow("")]
    public void ReadNext_AdvancesPastBadRows(string row)
    {
        Write("TemperatureSensor", row, "TemperatureSensor,25,C,Online");
        Assert.AreEqual(OperatingStatus.Fault, reader.ReadNext("TemperatureSensor").OperatingStatus);
        Assert.AreEqual(25d, reader.ReadNext("TemperatureSensor").Value);
    }

    [TestMethod]
    [DataRow("Offline")]
    [DataRow("Fault")]
    public void ReadNext_AcceptsUnavailableRowsWithNoValue(string status)
    {
        Write("AlarmSystem", $"AlarmSystem,,%,{status}");
        InputSample sample = reader.ReadNext("AlarmSystem");
        Assert.AreEqual(Enum.Parse<OperatingStatus>(status), sample.OperatingStatus);
        Assert.IsNull(sample.Value);
        Assert.IsNull(sample.Error);
    }

    [TestMethod]
    public void ReadNext_UsesInvariantCultureAndQuotedCsvFields()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-CA");
            Write("TemperatureSensor", "\"TemperatureSensor\",\"24.5\",\"C\",\"Online\"");
            Assert.AreEqual(24.5, reader.ReadNext("TemperatureSensor").Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [TestMethod]
    public void ReadNext_MissingFileRecoversWithoutInterruptingAnotherDevice()
    {
        Write("PressureSensor", "PressureSensor,105,kPa,Online", "PressureSensor,106,kPa,Online");
        Assert.AreEqual(OperatingStatus.Fault, reader.ReadNext("TemperatureSensor").OperatingStatus);
        Assert.AreEqual(105d, reader.ReadNext("PressureSensor").Value);
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online");
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
        Assert.AreEqual(106d, reader.ReadNext("PressureSensor").Value);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("Wrong,Header")]
    [DataRow("DeviceId,Value,Unit,Status\n")]
    public void ReadNext_RecoversFromEmptyOrInvalidHeaderFile(string contents)
    {
        string path = Path.Combine(directory, "TemperatureSensor.csv");
        File.WriteAllText(path, contents);
        InputSample fault = reader.ReadNext("TemperatureSensor");
        Assert.AreEqual(OperatingStatus.Fault, fault.OperatingStatus);
        StringAssert.Contains(fault.Error!, path);
        Write("TemperatureSensor", "TemperatureSensor,26,C,Online");
        Assert.AreEqual(26d, reader.ReadNext("TemperatureSensor").Value);
    }

    [TestMethod]
    public void ReadNext_RecoversWhenLockedFileIsReleased()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online");
        using (var locked = new FileStream(Path.Combine(directory, "TemperatureSensor.csv"),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.AreEqual(OperatingStatus.Fault, reader.ReadNext("TemperatureSensor").OperatingStatus);
        }
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
    }

    [TestMethod]
    public void ReadNext_RejectsInvalidUtf8AndRecovers()
    {
        string path = Path.Combine(directory, "TemperatureSensor.csv");
        File.WriteAllBytes(path, [0xff, 0xfe, 0xff]);
        Assert.AreEqual(OperatingStatus.Fault, reader.ReadNext("TemperatureSensor").OperatingStatus);
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online");
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
    }

    [TestMethod]
    public void Reset_RewindsAllFilesAndReleasesHandles()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online", "TemperatureSensor,25,C,Online");
        Write("LabDoor", "LabDoor,100,%,Online", "LabDoor,19,%,Online");
        reader.ReadNext("TemperatureSensor");
        reader.ReadNext("LabDoor");
        reader.Reset();
        using (File.Open(Path.Combine(directory, "TemperatureSensor.csv"), FileMode.Open,
            FileAccess.ReadWrite, FileShare.None)) { }
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
        Assert.AreEqual(100d, reader.ReadNext("LabDoor").Value);
    }

    [TestMethod]
    public void NewReader_StartsAtFirstRow()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online", "TemperatureSensor,25,C,Online");
        reader.ReadNext("TemperatureSensor");
        reader.Dispose();
        reader = new SimulationDataReader(directory);
        Assert.AreEqual(24d, reader.ReadNext("TemperatureSensor").Value);
    }

    [TestMethod]
    public void Dispose_IsIdempotentAndClosesFiles()
    {
        Write("TemperatureSensor", "TemperatureSensor,24,C,Online");
        reader.ReadNext("TemperatureSensor");
        reader.Dispose();
        reader.Dispose();
        using (File.Open(Path.Combine(directory, "TemperatureSensor.csv"), FileMode.Open,
            FileAccess.ReadWrite, FileShare.None)) { }
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.ReadNext("TemperatureSensor"));
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.Reset());
    }

    [TestMethod]
    public void ReadNext_RejectsUnregisteredDeviceIds()
    {
        Assert.ThrowsExactly<ArgumentException>(() => reader.ReadNext("../OtherDevice"));
    }

    [TestMethod]
    public void DefaultReader_CanReadAllNineShippedFiles()
    {
        using var shipped = new SimulationDataReader();
        string[] devices = ["TemperatureSensor", "PressureSensor", "AirQualitySensor", "LabDoor",
            "VentilationUnit", "BackupGenerator", "EmergencyLighting", "FireSuppression", "AlarmSystem"];
        foreach (string device in devices)
        {
            InputSample sample = shipped.ReadNext(device);
            Assert.AreEqual(OperatingStatus.Online, sample.OperatingStatus, sample.Error);
        }
    }

    private sealed class StepClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 11, 8, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()
        {
            DateTimeOffset sampleTime = now;
            now = now.AddSeconds(1);
            return sampleTime;
        }
    }
}
