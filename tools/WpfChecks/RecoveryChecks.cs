using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Logging;
using FiveStack.Messaging;
using FiveStack.Simulation;
using FiveStack.wpf;
using Microsoft.Data.Sqlite;

internal static class RecoveryChecks
{
    public static int Run(string output)
    {
        int passed = 0, failed = 0;
        void Check(bool condition, string name)
        {
            Console.WriteLine($"{(condition ? "PASS" : "FAIL")} {name}");
            if (condition) passed++; else failed++;
        }

        var app = new App();
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            var row = new DeviceRow(DeviceProfiles.All.Single(p => p.DeviceId == LabDoor.Id), (_, _) => { });
            var newest = new TelemetryRecord
            {
                Source = LabDoor.Id, DeviceId = LabDoor.Id, Unit = "%",
                Value = 100, OperatingStatus = OperatingStatus.Online,
                LocalAlarmState = LocalAlarmState.Normal, ControlState = "Unlocked", UpdateSequence = 2
            };
            row.Apply(newest);
            row.Apply(newest with { ControlState = "Locked", UpdateSequence = 1 });
            Check(row.Setting == "Unlocked", "Older dispatcher update cannot replace the current row setting");

            CheckFailedClose(output, Check);
        }
        catch (Exception error)
        {
            failed++;
            Console.Error.WriteLine(error);
        }
        finally
        {
            app.Shutdown();
        }
        Console.WriteLine($"Results: {passed} passed, {failed} failed.");
        Console.WriteLine($"Artifacts: {output}");
        return failed == 0 ? 0 : 1;
    }

    private static void CheckFailedClose(string output, Action<bool, string> check)
    {
        using var bus = new MessageBus();
        using var input = new SimulationDataReader(Path.Combine(AppContext.BaseDirectory, "SimulationData"));
        var store = new PausedSqliteStore(Path.Combine(output, "close-recovery.db"));
        var logger = new DataLogger(bus, store);
        if (!logger.FlushAsync().GetAwaiter().GetResult())
            throw new IOException(logger.Error);
        using var alarms = new AlarmManager(bus);
        IMonitoredDevice[] devices =
        [
            new TemperatureSensor(input, bus), new PressureSensor(input, bus),
            new AirQualitySensor(input, bus), new LabDoor(input, bus),
            new VentilationUnit(input, bus), new BackupGenerator(input, bus),
            new EmergencyLighting(input, bus), new FireSuppression(input, bus),
            new AlarmSystem(input, bus, alarms)
        ];
        using var controller = new SCADAController(bus, devices, logger);
        var window = new MainWindow(controller, input, alarms, logger)
        {
            Opacity = 0, Left = -30000, Top = -30000
        };
        var vm = (MainDashboardViewModel)window.DataContext;
        using var locker = new SqliteConnection($"Data Source={store.DatabasePath};Pooling=False");
        locker.Open();
        bool locked = false, sawDialog = false;
        var dismiss = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        dismiss.Tick += (_, _) =>
        {
            foreach (var dialog in Application.Current.Windows.OfType<DialogWindow>().ToArray())
            {
                sawDialog = true;
                dialog.Close();
            }
        };
        dismiss.Start();
        try
        {
            window.Show();
            controller.PollOnce();
            vm.HoldScanning(log: false);
            vm.ScanCompleted();
            logger.FlushAsync().GetAwaiter().GetResult();
            PumpFor(50);

            using (var command = locker.CreateCommand())
            {
                command.CommandText = "BEGIN EXCLUSIVE";
                command.ExecuteNonQuery();
                locked = true;
            }
            store.PauseNextWrite = true;
            bus.Publish(new TelemetryRecord
            {
                Source = TemperatureSensor.Id, DeviceId = TemperatureSensor.Id,
                Unit = "C", Value = 24, OperatingStatus = OperatingStatus.Online,
                LocalAlarmState = LocalAlarmState.Normal
            });
            if (!store.Captured.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Storage did not reach the write barrier.");

            window.Close();
            store.Release.Set();
            PumpUntil(() => sawDialog, 5000);
            PumpFor(50);
            check(window.IsVisible && !logger.Status.Closed, "Unsaved data prevents closing");
            check(logger.Error?.Contains("database is locked") == true && logger.PendingCount == 1,
                "Actual SQLite lock retains the unsaved message");
            check(vm.Mode == ScanMode.LoggingFailed, "Failed close restores the logging-failure state");
            check(vm.RetryVisible, "Retry logging remains visible after the close dialog");

            using (var command = locker.CreateCommand())
            {
                command.CommandText = "ROLLBACK";
                command.ExecuteNonQuery();
                locked = false;
            }
            typeof(MainWindow).GetMethod("RetryLogging_Click", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(window, [window, new RoutedEventArgs()]);
            PumpUntil(() => logger.CanOperate && logger.PendingCount == 0 && !vm.RetryVisible, 5000);
            check(vm.Mode == ScanMode.Hold, "Retry saves pending data and restores held operation");
            window.Close();
            PumpUntil(() => logger.Status.Closed && !window.IsVisible, 5000);
            check(logger.PendingCount == 0, "Window closes cleanly after recovery");
        }
        finally
        {
            dismiss.Stop();
            store.Release.Set();
            if (locked)
            {
                using var command = locker.CreateCommand();
                command.CommandText = "ROLLBACK";
                command.ExecuteNonQuery();
            }
            if (!logger.Status.Closed)
            {
                logger.RetryAsync().GetAwaiter().GetResult();
                window.Close();
                PumpUntil(() => logger.Status.Closed, 5000);
            }
            vm.Dispose();
            logger.DisposeAsync().AsTask().GetAwaiter().GetResult();
            foreach (var device in devices)
                (device as IDisposable)?.Dispose();
            store.Captured.Dispose();
            store.Release.Dispose();
        }
    }

    private static void PumpUntil(Func<bool> condition, int timeoutMs)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < timeoutMs) PumpFor(10);
        if (!condition()) throw new TimeoutException("Recovery check timed out.");
    }

    private static void PumpFor(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private sealed class PausedSqliteStore(string path) : IMessageStore
    {
        private readonly SqliteMessageStore _inner = new(path);
        public string DatabasePath => _inner.DatabasePath;
        public bool PauseNextWrite;
        public ManualResetEventSlim Captured { get; } = new();
        public ManualResetEventSlim Release { get; } = new();

        public void Initialize() => _inner.Initialize();
        public void Write(ReceivedMessage message)
        {
            if (PauseNextWrite)
            {
                PauseNextWrite = false;
                Captured.Set();
                if (!Release.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Storage publication was not released.");
            }
            _inner.Write(message);
        }
        public void Dispose() => _inner.Dispose();
    }
}
