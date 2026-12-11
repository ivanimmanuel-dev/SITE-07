using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Logging;
using FiveStack.Messaging;
using FiveStack.Simulation;
using FiveStack.wpf;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main(string[] args)
    {
        string mode = args.FirstOrDefault() ?? "functional";
        if (mode is not ("functional" or "presentation" or "recovery"))
        {
            Console.Error.WriteLine("Use functional, presentation or recovery.");
            return 2;
        }

        var output = Path.GetFullPath(Path.Combine("TestResults", "wpf-checks", mode, Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(output);
        if (mode == "recovery") return RecoveryChecks.Run(output);
        var app = new App();
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            using var bus = new MessageBus();
            using var input = new SimulationDataReader(Path.Combine(AppContext.BaseDirectory, "SimulationData"));
            var logger = new DataLogger(bus, new SqliteMessageStore(Path.Combine(output, "activity.db")));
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
            var window = new MainWindow(controller, input, alarms, logger);
            var viewModel = (MainDashboardViewModel)window.DataContext;
            try
            {
                if (!logger.FlushAsync().GetAwaiter().GetResult())
                    throw new IOException(logger.Error);
                Pump();
                if (mode == "functional")
                    CheckFunctions(window, viewModel, controller, input, logger);
                else
                    CheckPresentation(window, viewModel, controller);
                Capture(window, Path.Combine(output, "console.png"));
            }
            finally
            {
                Invoke(window, "Hold_Click");
                logger.FlushAsync().GetAwaiter().GetResult();
                window.Close();
                PumpUntil(() => !window.IsVisible && logger.Status.Closed, 5000);
                viewModel.Dispose();
                logger.DisposeAsync().AsTask().GetAwaiter().GetResult();
                foreach (var device in devices)
                    (device as IDisposable)?.Dispose();
            }
        }
        catch (Exception error)
        {
            _failed++;
            Console.Error.WriteLine(error);
        }
        finally
        {
            app.Shutdown();
        }
        Console.WriteLine($"Results: {_passed} passed, {_failed} failed.");
        Console.WriteLine($"Artifacts: {output}");
        return _failed == 0 ? 0 : 1;
    }

    private static void CheckFunctions(MainWindow window, MainDashboardViewModel vm,
        SCADAController controller, SimulationDataReader input, DataLogger logger)
    {
        DeviceRow Row(string id) => vm.Rows.Single(row => row.DeviceId == id);
        void Scan()
        {
            if (!vm.Refresh()) throw new InvalidOperationException("Polling failed.");
            Pump();
            vm.ScanCompleted();
        }
        void Send(string id, string action, object? payload = null)
        {
            Row(id).Controls.Single(control => control.Spec.Action == action
                && (payload is null || Equals(payload, control.Spec.Payload))).Command.Execute(null);
            Pump();
        }

        Invoke(window, "Step_Click");
        PumpUntil(() => vm.HasScanned, 5000);
        Check(vm.HasScanned, "Step completes a scan");
        Check(vm.Rows.Count == 9 && vm.Rows.All(row => row.Status == "Online"), "Nine Online rows");
        Check(Row("LabDoor").Setting == "Locked" && Row("VentilationUnit").Setting == "Manual 30%"
            && Row("BackupGenerator").Setting == "Stopped" && Row("EmergencyLighting").Setting == "Off"
            && Row("FireSuppression").Setting == "Disarmed" && Row("AlarmSystem").Setting == "Normal",
            "Initial device settings");
        string light = Row("EmergencyLighting").Setting;
        Send("LabDoor", "Unlock");
        Check(Row("LabDoor").Setting == "Unlocked" && Row("EmergencyLighting").Setting == light
            && vm.CommandState == UiState.Accepted, "Unlock feedback and target isolation");
        Send("LabDoor", "Lock");
        Check(Row("LabDoor").Setting == "Locked" && vm.CommandState == UiState.Accepted, "Lock feedback");

        var initialTime = controller.GetLatestTelemetry("TemperatureSensor")!.TimestampUtc;
        int heartbeats = 0;
        var heartbeat = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        heartbeat.Tick += (_, _) => heartbeats++;
        heartbeat.Start();
        try
        {
            Invoke(window, "Run_Click");
            PumpFor(4200);
        }
        finally
        {
            Invoke(window, "Hold_Click");
            heartbeat.Stop();
        }
        // Let any in-progress worker scan finish before resetting its input.
        var scan = (SemaphoreSlim)typeof(MainWindow).GetField("_readerGate", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        PumpUntil(() => scan.CurrentCount == 1, 5000);
        Check(controller.GetLatestTelemetry("TemperatureSensor")!.TimestampUtc > initialTime
            && vm.Mode == ScanMode.Hold, "Run advances readings and Hold pauses scanning");
        Check(heartbeats >= 20, "Dispatcher remains responsive during timed scanning");
        Console.WriteLine($"Dispatcher callbacks in 4.2 seconds: {heartbeats}");

        input.Reset();
        Scan();
        Send("BackupGenerator", "Start");
        Check(Row("BackupGenerator").Setting == "Running", "Generator Start");
        Send("BackupGenerator", "Stop");
        Send("EmergencyLighting", "On");
        Check(Row("EmergencyLighting").Setting == "On", "Lighting On");
        Send("EmergencyLighting", "Off");
        var speed = Row("VentilationUnit").Controls.Single(control => control.IsSpeedInput);
        speed.SpeedText = "150";
        speed.Command.Execute(null);
        Pump();
        Check(vm.CommandState == UiState.Rejected && Row("VentilationUnit").Setting == "Manual 30%",
            "Invalid fan speed preserves the setting");
        speed.SpeedText = "65";
        speed.Command.Execute(null);
        Pump();
        Check(Row("VentilationUnit").Setting == "Manual 65%", "Manual fan speed");
        Send("VentilationUnit", "SetMode", "Automatic");
        Check(Row("VentilationUnit").Setting.StartsWith("Automatic 30%"), "Automatic ventilation with normal air quality");
        Send("FireSuppression", "Arm");
        vm.ConfirmActivation = _ => false;
        Send("FireSuppression", "Activate");
        Check(Row("FireSuppression").Setting == "Armed" && vm.CommandOutcome == "Cancelled", "Cancelled activation");
        vm.ConfirmActivation = _ => true;
        Send("FireSuppression", "Activate");
        Check(Row("FireSuppression").Setting == "Activated", "Confirmed activation");

        bool disabled = false, retainedValue = false, retainedTime = false, automaticHigh = false;
        for (int sample = 1; sample < 120; sample++)
        {
            Scan();
            var door = Row("LabDoor");
            if (door.Status == "Fault")
            {
                disabled |= door.Controls.All(control => !control.Command.CanExecute(null));
                retainedValue |= door.ValueText != "No reading";
                retainedTime |= door.Updated.StartsWith("Last valid");
            }
            automaticHigh |= Row("VentilationUnit").Setting.StartsWith("Automatic 80%");
        }
        Check(disabled, "Fault disables door controls");
        Check(retainedTime, "Fault retains the last valid time");
        Check(retainedValue, "Fault retains the last valid reading");
        Check(automaticHigh, "Automatic ventilation reaches 80% during the air-quality alarm");
        vm.AcknowledgeAllCommand.Execute(null);
        Pump();
        Check(vm.Rows.All(row => row.State is UiState.AwaitingReset or UiState.Normal), "Recovered alarms acknowledged");
        vm.ResetCommand.Execute(null);
        Pump();
        Check(vm.Alarms.Count == 0 && vm.Rows.All(row => row.State == UiState.Normal), "Reset removes recovered alarms");
        vm.ShowLogging(new LoggingStatus(false, "Isolated database: permission denied", 3, false), false);
        Check(vm.LoggingText.Contains("Isolated database"), "Logging display preserves the supplied error");
        Check(logger.FlushAsync().GetAwaiter().GetResult() && logger.PendingCount == 0, "Queued messages saved to SQLite");
    }

    private static void CheckPresentation(MainWindow window, MainDashboardViewModel vm, SCADAController controller)
    {
        window.Width = 1280;
        window.Height = 720;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.Top = -10000;
        window.ShowInTaskbar = false;
        window.Opacity = 0;
        window.Show();
        Pump();
        var root = (FrameworkElement)window.Content;
        var telemetryTimes = new List<double>();
        for (int sample = 0; sample < 20; sample++)
        {
            var clock = Stopwatch.StartNew();
            var poll = Task.Run(controller.PollOnce);
            PumpUntil(() => poll.IsCompleted, 5000);
            poll.GetAwaiter().GetResult();
            Pump();
            vm.ScanCompleted();
            root.UpdateLayout();
            Pump();
            telemetryTimes.Add(clock.Elapsed.TotalMilliseconds);
            Check(vm.Rows.All(row => row.ValueText == controller.GetLatestTelemetry(row.DeviceId)!.Value!.Value
                .ToString("0.#", CultureInfo.InvariantCulture)), $"Nine bound readings, sample {sample + 1}");
        }
        var commandTimes = new List<double>();
        var door = vm.Rows.Single(row => row.DeviceId == "LabDoor");
        for (int actionNumber = 0; actionNumber < 20; actionNumber++)
        {
            string action = actionNumber % 2 == 0 ? "Unlock" : "Lock";
            var clock = Stopwatch.StartNew();
            door.Controls.Single(control => control.Spec.Action == action).Command.Execute(null);
            Pump();
            root.UpdateLayout();
            Pump();
            commandTimes.Add(clock.Elapsed.TotalMilliseconds);
            Check(vm.CommandState == UiState.Accepted && door.Setting == (action == "Unlock" ? "Unlocked" : "Locked"),
                $"Bound door outcome {actionNumber + 1}");
        }
        Console.WriteLine($"Telemetry maximum: {telemetryTimes.Max():F2} ms; command maximum: {commandTimes.Max():F2} ms.");
        Check(telemetryTimes.Max() < 2000 && commandTimes.Max() < 2000, "Binding and layout updates within two seconds");
        var names = Descendants(root).OfType<TextBlock>().Where(text => text.DataContext is DeviceRow row && text.Text == row.Name).ToList();
        Check(names.Count == 9, "Nine rendered device names");
        foreach (var text in names)
        {
            var measured = new FormattedText(text.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                text.FontSize, Brushes.White, VisualTreeHelper.GetDpi(text).PixelsPerDip);
            Check(measured.Width <= ((FrameworkElement)text.Parent).ActualWidth + 0.5 || text.TextWrapping == TextWrapping.Wrap,
                $"Name fits: {text.Text}");
        }
    }

    private static void Check(bool passed, string description)
    {
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {description}");
        if (passed) _passed++; else _failed++;
    }

    private static void Invoke(Window window, string handler) => typeof(MainWindow)
        .GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(window, [window, new RoutedEventArgs()]);

    private static void PumpUntil(Func<bool> condition, int timeoutMs)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < timeoutMs) PumpFor(10);
        if (!condition()) throw new TimeoutException("WPF check timed out.");
    }

    private static void PumpFor(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void Capture(Window window, string path)
    {
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(1264, 681));
        root.Arrange(new Rect(0, 0, 1264, 681));
        root.UpdateLayout();
        var image = new RenderTargetBitmap(1264, 681, 96, 96, PixelFormats.Pbgra32);
        image.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
