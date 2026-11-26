using FiveStack.Controllers;
using Microsoft.Data.Sqlite;

namespace FiveStack.Tests;

[TestClass]
public sealed class LoggerIntegrationTests
{
    [TestMethod]
    public async Task HostPersistsDeviceReadingsCommandsResultsAndAlarms()
    {
        using var folder = new SqliteDataLoggerTests.LogTestFolder();
        using (var host = new PrototypeHost(Fixtures.SimulationData, enableLogging: true, databasePath: folder.Database))
        {
            host.Controller.PollOnce();
            host.Controller.SendCommand("LabDoor", "Unlock");
            host.Controller.PollOnce();
            Assert.IsTrue(await host.Logger!.FlushAsync());
        }

        using var connection = folder.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(DISTINCT DeviceId) FROM Messages WHERE MessageType = 'Telemetry'";
        Assert.AreEqual(9L, command.ExecuteScalar());
        command.CommandText = "SELECT COUNT(DISTINCT MessageType) FROM Messages";
        Assert.AreEqual(4L, command.ExecuteScalar());
    }

    [TestMethod]
    public async Task HostPausesOnStartupStorageFailureAndCanRecover()
    {
        using var folder = new SqliteDataLoggerTests.LogTestFolder();
        var blocked = Path.Combine(folder.Path, "blocked");
        File.WriteAllText(blocked, "blocks directory creation");
        using var host = new PrototypeHost(Fixtures.SimulationData, enableLogging: true, databasePath: Path.Combine(blocked, "activity.db"));
        Assert.IsFalse(host.Logger!.CanOperate);
        Assert.ThrowsExactly<AggregateException>(host.Controller.PollOnce);
        host.Controller.SendCommand("LabDoor", "Unlock");
        Assert.IsFalse(await host.Logger.TryCloseAsync());
        File.Delete(blocked);
        Assert.IsTrue(await host.Logger.RetryAsync());
        host.Controller.PollOnce();
        Assert.IsTrue(await host.Logger.FlushAsync());
    }
}
