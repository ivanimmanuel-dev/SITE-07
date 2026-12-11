using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Logging;
using FiveStack.Messaging;

namespace FiveStack.wpf;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => execute();
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

// Every visual state the screen uses. The same names drive the XAML triggers and StateIcon.
public static class UiState
{
    public const string None = "";
    public const string Waiting = "Waiting";             // no data yet
    public const string Normal = "Normal";
    public const string Unacked = "Unacked";             // reading alarm, not acknowledged
    public const string Acked = "Acked";                 // reading alarm, acknowledged
    public const string SignalUnacked = "SignalUnacked"; // no signal or fault, not acknowledged
    public const string SignalAcked = "SignalAcked";     // no signal or fault, acknowledged
    public const string Recovered = "Recovered";         // condition gone, not acknowledged
    public const string AwaitingReset = "AwaitingReset"; // condition gone and acknowledged
    public const string Offline = "Offline";
    public const string Fault = "Fault";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Pending = "Pending";
    public const string NoResponse = "NoResponse";
}

public enum ScanMode
{
    Idle,           // launched, never scanned
    Scanning,
    Hold,
    LoggingFailed   // scan stopped because logging failed (REQ-FUN-021)
}

public sealed class RowControl : Observable
{
    private readonly DeviceRow _row;
    private string _speedText = "";
    private bool _isActive;
    private string? _disabledReason = "No data yet";

    public RowControl(DeviceRow row, ControlSpec spec, Action<RowControl> send)
    {
        _row = row;
        Spec = spec;
        Command = new RelayCommand(() => send(this), CanSend);
    }

    public ControlSpec Spec { get; }
    public string Label => Spec.Label;
    public bool IsSpeedInput => Spec.Kind == ControlKind.SpeedInput;
    public bool IsDangerous => Spec.Dangerous;
    public RelayCommand Command { get; }

    // The device's current setting is the one this command selects.
    public bool IsActive { get => _isActive; set => Set(ref _isActive, value); }

    public string SpeedText { get => _speedText; set => Set(ref _speedText, value); }

    // Tooltip on a disabled command; null when the command is available.
    public string? DisabledReason { get => _disabledReason; private set => Set(ref _disabledReason, value); }

    // Extra condition set by the view model, with the reason shown when it is not met.
    public Func<bool>? Extra { get; set; }
    public string? ExtraReason { get; set; }

    private bool Blocked => Spec.BlockedWhen is string blocked
        && _row.Setting.StartsWith(blocked, StringComparison.OrdinalIgnoreCase);

    private bool BaseCanSend() => _row.IsAvailable && !Blocked
        && (Spec.RequiresSetting is null || _row.Setting.StartsWith(Spec.RequiresSetting, StringComparison.OrdinalIgnoreCase));

    private bool CanSend() => BaseCanSend() && (Extra?.Invoke() ?? true);

    public void Refresh()
    {
        DisabledReason = _row.Status switch
        {
            nameof(OperatingStatus.Offline) => "Device offline",
            nameof(OperatingStatus.Fault) => "Device fault",
            UiState.Waiting => "No data yet",
            _ when Blocked => "Activated. Restart required.",
            _ when !BaseCanSend() && Spec.RequiresSetting == "Manual" => "Switch to Manual first",
            _ when !BaseCanSend() && Spec.RequiresSetting == "Armed" => "Arm first",
            _ when !CanSend() => ExtraReason,
            _ => null
        };
        Command.RaiseCanExecuteChanged();
    }
}

public sealed class DeviceRow : Observable
{
    private string _status = UiState.Waiting;
    private LocalAlarmState _localAlarm = LocalAlarmState.Unknown;
    private double _value = double.NaN;
    private DateTime? _lastValid;
    private long _updateSequence;

    private string _valueText = "";
    private string _unitText = "";
    private string _updated = "";
    private string _setting = "";
    private string _settingText = "";
    private string _state = UiState.Waiting;
    private string _conditionTitle = "";
    private string _conditionNote = "";
    private string _conditionIcon = UiState.None;
    private string _lampText = "";
    private string? _reason;
    private string? _conditionToolTip;

    public DeviceRow(DeviceProfile profile, Action<DeviceRow, RowControl> send)
    {
        Profile = profile;
        Controls = new ObservableCollection<RowControl>(
            profile.Controls.Select(spec => new RowControl(this, spec, c => send(this, c))));
    }

    public DeviceProfile Profile { get; }
    public string DeviceId => Profile.DeviceId;
    public string Name => Profile.Name;
    public string Measures => Profile.Measures;
    public bool HasMeasures => Profile.Measures.Length > 0;
    public string Lamp => Profile.Lamp;
    public double ScaleMin => Profile.ScaleMin;
    public double ScaleMax => Profile.ScaleMax;
    public double Low => Profile.Low ?? double.NaN;
    public double High => Profile.High ?? double.NaN;
    public ObservableCollection<RowControl> Controls { get; }
    public bool HasControls => Controls.Count > 0;

    public string Status { get => _status; private set => Set(ref _status, value); }
    public double Value { get => _value; private set => Set(ref _value, value); }
    public string ValueText { get => _valueText; private set => Set(ref _valueText, value); }
    public string UnitText { get => _unitText; private set => Set(ref _unitText, value); }
    public string Updated { get => _updated; private set { if (Set(ref _updated, value)) OnPropertyChanged(nameof(HasUpdated)); } }
    public bool HasUpdated => _updated.Length > 0;
    public string Setting { get => _setting; private set => Set(ref _setting, value); }
    public string SettingText { get => _settingText; private set => Set(ref _settingText, value); }
    public string State { get => _state; private set => Set(ref _state, value); }
    public string ConditionTitle { get => _conditionTitle; private set => Set(ref _conditionTitle, value); }
    public string ConditionNote { get => _conditionNote; private set => Set(ref _conditionNote, value); }
    public string ConditionIcon { get => _conditionIcon; private set => Set(ref _conditionIcon, value); }
    public string LampText { get => _lampText; private set => Set(ref _lampText, value); }

    // Full input-fault detail (file path and cause, REQ-INT-007), shown as a tooltip on the condition.
    public string? ConditionToolTip { get => _conditionToolTip; private set => Set(ref _conditionToolTip, value); }

    // Short cause for the condition cell, and a phrase for the event log and alarm list.
    public string FaultSummary => DescribeFault(_reason).Summary;
    public string FaultPhrase => DescribeFault(_reason).Phrase;
    public bool HasFaultReason => !string.IsNullOrWhiteSpace(_reason);

    public string HealthText => _status == UiState.Waiting ? "" : _status;
    public string HealthIcon => _status switch
    {
        nameof(OperatingStatus.Offline) => UiState.Offline,
        nameof(OperatingStatus.Fault) => UiState.Fault,
        _ => UiState.None
    };

    public bool IsOffline => _status is nameof(OperatingStatus.Offline) or nameof(OperatingStatus.Fault);
    public bool IsFault => _status == nameof(OperatingStatus.Fault);
    public bool IsAlarm => _localAlarm == LocalAlarmState.Alarm;

    // Commands are disabled for offline or faulty devices (REQ-FUN-024).
    public bool IsAvailable => _status == nameof(OperatingStatus.Online);

    public string Reading => double.IsNaN(_value) ? "no reading" : Format(_valueText, _unitText);

    public void Apply(TelemetryRecord t)
    {
        // Dispatcher callbacks can arrive after a newer state has already been rendered.
        if (t.UpdateSequence > 0)
        {
            if (t.UpdateSequence <= _updateSequence)
                return;
            _updateSequence = t.UpdateSequence;
        }
        Status = t.OperatingStatus.ToString();
        OnPropertyChanged(nameof(HealthText));
        OnPropertyChanged(nameof(HealthIcon));
        _localAlarm = t.LocalAlarmState;

        if (t.OperatingStatus == OperatingStatus.Online && t.Value is double v && double.IsFinite(v))
        {
            Value = v;
            ValueText = v.ToString("0.#", CultureInfo.InvariantCulture);
            UnitText = DisplayUnit(t.Unit);
            _lastValid = t.TimestampUtc.ToLocalTime();
            Updated = "";
        }
        else if (_lastValid is null)
        {
            Value = double.NaN;
            ValueText = "No reading";
            UnitText = "";
            Updated = "";
        }
        else
        {
            // Stale: the last valid reading stays visible, in grey, with its time.
            Updated = $"Last valid {_lastValid:HH:mm:ss}";
        }

        _reason = t.OperatingStatus == OperatingStatus.Online ? null : t.Reason;

        string before = Setting;
        Setting = t.ControlState ?? "";
        SettingText = FormatSetting(Setting);

        foreach (var control in Controls)
        {
            control.IsActive = control.Spec.ActiveWhen is string when
                && Setting.StartsWith(when, StringComparison.OrdinalIgnoreCase);

            // Entering Manual mode: start the speed box from the current speed.
            if (control.IsSpeedInput && Setting.StartsWith("Manual", StringComparison.OrdinalIgnoreCase)
                && (!before.StartsWith("Manual", StringComparison.OrdinalIgnoreCase) || control.SpeedText.Length == 0))
            {
                var match = Regex.Match(Setting, @"(\d+)%");
                if (match.Success)
                    control.SpeedText = match.Groups[1].Value;
            }

            control.Refresh();
        }
    }

    // Combine the device's own state with the alarms AlarmManager is retaining for it.
    public void ApplyAlarms(bool activeUnacked, bool activeAcked, bool recoveredUnacked, bool recoveredAcked)
    {
        if (_status == UiState.Waiting)
            return;

        State =
            IsOffline ? (activeUnacked ? UiState.SignalUnacked : UiState.SignalAcked)
            : activeUnacked || (IsAlarm && !activeAcked) ? UiState.Unacked
            : activeAcked ? UiState.Acked
            : recoveredUnacked ? UiState.Recovered
            : recoveredAcked ? UiState.AwaitingReset
            : UiState.Normal;

        string direction = Direction();
        string alarm = direction switch { "LOW" => "Alarm: Low", "HIGH" => "Alarm: High", _ => "Alarm" };
        string signal = IsFault ? "Device fault" : "No signal";

        (ConditionIcon, ConditionTitle, ConditionNote, LampText) = State switch
        {
            UiState.Unacked => (UiState.Unacked, alarm, "", direction.Length > 0 ? direction : "ALARM"),
            UiState.Acked => (UiState.Acked, alarm, "Acknowledged", direction.Length > 0 ? direction : "ALARM"),
            UiState.SignalUnacked => (UiState.Unacked, signal, IsFault ? FaultSummary : "", IsFault ? "FAULT" : "OFFLINE"),
            UiState.SignalAcked => (UiState.Acked, signal, IsFault ? FaultSummary : "Acknowledged", IsFault ? "FAULT" : "OFFLINE"),
            UiState.Recovered => (UiState.Recovered, "Recovered", "", "RECOVERED"),
            UiState.AwaitingReset => (UiState.AwaitingReset, "Recovered", "Awaiting reset", "AWAITING RESET"),
            _ => (UiState.None, "Normal", "", "")
        };

        ConditionToolTip = IsFault && _reason is not null ? _reason : null;
    }

    // Turns the reader's error ("<path>: Row 62: Expected unit %.") into words for the screen.
    public static (string Summary, string Phrase) DescribeFault(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return ("Reported by device", "reported by the device");

        int split = reason.IndexOf(".csv: ", StringComparison.OrdinalIgnoreCase);
        string file = split >= 0 ? System.IO.Path.GetFileName(reason[..(split + 4)]) : "data file";
        string cause = split >= 0 ? reason[(split + 6)..] : reason;

        var row = Regex.Match(cause, @"^Row (\d+):");
        if (row.Success)
            return ($"Invalid data, row {row.Groups[1].Value}", $"invalid data in {file}, row {row.Groups[1].Value}");
        if (cause.Contains("no data rows", StringComparison.OrdinalIgnoreCase))
            return ("Data file empty", $"{file} is empty");
        if (cause.StartsWith("Expected header", StringComparison.OrdinalIgnoreCase))
            return ("Invalid file header", $"invalid header in {file}");
        if (cause.Contains("Could not find", StringComparison.OrdinalIgnoreCase))
            return ("Data file missing", $"{file} is missing");
        return ("Data file unreadable", $"{file} can't be read");
    }

    public string Direction() => DirectionFor(Profile, _value);

    public static string DirectionFor(DeviceProfile profile, double value)
    {
        if (double.IsNaN(value))
            return "";
        if (profile.Low is double low && value < low)
            return "LOW";
        if (profile.High is double high && value > high)
            return "HIGH";
        return "";
    }

    // "19%" but "94 kPa": percent sits on the number, other units take a space.
    public static string Format(string value, string unit) => unit == "%" ? value + "%" : $"{value} {unit}";

    public static string DisplayUnit(string unit) => unit == "C" ? "°C" : unit;

    // "Manual 30%" reads as "Manual: 30%"; AlarmSystem's "Cleared" uses the screen's word, Recovered.
    public static string FormatSetting(string setting)
    {
        if (setting == "Cleared")
            return "Recovered";

        var match = Regex.Match(setting, @"^(Manual|Automatic) (\d+%)(, (.+))?$");
        if (!match.Success)
            return setting;

        string text = $"{match.Groups[1].Value}: {match.Groups[2].Value}";
        return match.Groups[4].Success ? $"{text}, {match.Groups[4].Value.ToLowerInvariant()}" : text;
    }
}

public sealed record AlarmItem(string State, string Icon, string Device, string Reading, string Detail);

public sealed record EventEntry(string Time, string Text, string State);

public sealed class MainDashboardViewModel : Observable, IDisposable
{
    private const int MaxEvents = 200;

    private readonly IController _controller;
    private readonly IAlarmActions _alarms;
    private readonly FireSuppressionActions _fire;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _responseTimer;
    private readonly Dictionary<Guid, string> _titles = new();

    // When each retained alarm was raised and the reading that tripped it. AlarmManager's own time moves
    // with every abnormal reading, so "since" uses the raise time. The tripping value sets the direction
    // a recovered alarm reports ("was Alarm: High"); an active alarm shows its live reading.
    private readonly Dictionary<(string Device, string Condition), (DateTime RaisedAt, double? Value, bool Active)> _raised = new();
    private readonly DeviceRow _alarmRow;

    private bool _disposed;
    private bool _flashOn = true;
    private readonly DispatcherTimer _flashTimer;

    // Scan
    private ScanMode _mode = ScanMode.Idle;
    private bool _hasScanned;
    private DateTime? _lastScan;
    private int _dotStep;

    // Logging
    private string _loggingText = "";
    private string? _loggingDetail;
    private bool _retryVisible;
    private bool _retryEnabled = true;

    // Alarms
    private string _alarmBadgeState = UiState.None;
    private string _alarmBadgeText = "0 Alarms";
    private string _alarmPanelCount = "";
    private string _resetHint = "";
    private int _offlineCount;
    private int _unackedCount;
    private int _retainedCount;

    // Last command
    private Guid? _pendingId;
    private DateTime _sentAt;
    private string _commandTitle = "No command sent.";
    private bool _hasCommand;
    private string _commandOutcome = "";
    private string _commandDetail = "";
    private string _commandState = UiState.None;

    public MainDashboardViewModel(IController controller, IAlarmActions alarms)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _alarms = alarms ?? throw new ArgumentNullException(nameof(alarms));
        _fire = new FireSuppressionActions(controller);

        _dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        foreach (var profile in DeviceProfiles.All)
            Rows.Add(new DeviceRow(profile, Send));

        _alarmRow = Rows.First(r => r.DeviceId == AlarmSystem.Id);
        AcknowledgeAllCommand = new RelayCommand(
            () => Send(_alarmRow, _alarmRow.Controls.First(c => c.Spec.Action == "Acknowledge")),
            () => _alarmRow.IsAvailable && _unackedCount > 0);
        ResetCommand = new RelayCommand(
            () => Send(_alarmRow, _alarmRow.Controls.First(c => c.Spec.Action == "Reset")),
            () => _alarmRow.IsAvailable && _retainedCount > 0);

        // REQ-NFR-003: an outcome should arrive within two seconds.
        _responseTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher) { Interval = TimeSpan.FromSeconds(2) };
        _responseTimer.Tick += (_, _) =>
        {
            _responseTimer.Stop();
            if (_pendingId is null)
                return;
            CommandState = UiState.NoResponse;
            CommandOutcome = "No response";
            CommandDetail = $"Sent at {_sentAt:HH:mm:ss}";
        };

        _flashTimer = new DispatcherTimer(DispatcherPriority.Render, _dispatcher) { Interval = TimeSpan.FromMilliseconds(500) };
        _flashTimer.Tick += (_, _) => FlashOn = !FlashOn;
        _flashTimer.Start();

        // The Alarm System row's commands follow the same rules as the alarm panel's buttons.
        var rowAck = _alarmRow.Controls.First(c => c.Spec.Action == "Acknowledge");
        rowAck.Extra = () => _unackedCount > 0;
        rowAck.ExtraReason = "Nothing to acknowledge";
        var rowReset = _alarmRow.Controls.First(c => c.Spec.Action == "Reset");
        rowReset.Extra = () => _retainedCount > 0;
        rowReset.ExtraReason = "Nothing to reset";

        _controller.TelemetryReceived += OnTelemetry;
        _controller.CommandCompleted += OnCommandCompleted;
    }

    // Shared flash phase: unacknowledged alarms flash together, like a real annunciator.
    public bool FlashOn { get => _flashOn; private set => Set(ref _flashOn, value); }

    public ObservableCollection<DeviceRow> Rows { get; } = new();
    public ObservableCollection<AlarmItem> Alarms { get; } = new();
    public ObservableCollection<EventEntry> Events { get; } = new();

    public RelayCommand AcknowledgeAllCommand { get; }
    public RelayCommand ResetCommand { get; }

    // Set by the window: shows the activation confirmation and returns the operator's choice.
    public Func<string, bool>? ConfirmActivation { get; set; }

    // ---------------- Scan ----------------

    public ScanMode Mode
    {
        get => _mode;
        private set
        {
            if (!Set(ref _mode, value))
                return;
            OnPropertyChanged(nameof(RunLit));
            OnPropertyChanged(nameof(HoldLit));
            OnPropertyChanged(nameof(CanRun));
            OnPropertyChanged(nameof(CanHold));
            OnPropertyChanged(nameof(CanStep));
            OnPropertyChanged(nameof(CanRewind));
            OnPropertyChanged(nameof(ScanText));
        }
    }

    public bool HasScanned
    {
        get => _hasScanned;
        private set { if (Set(ref _hasScanned, value)) OnPropertyChanged(nameof(ShowStartHint)); }
    }

    public bool ShowStartHint => !_hasScanned;

    public bool RunLit => _mode == ScanMode.Scanning;
    public bool HoldLit => _mode == ScanMode.Hold;
    public bool CanRun => _mode != ScanMode.LoggingFailed;
    public bool CanHold => _mode is ScanMode.Scanning or ScanMode.Hold;
    public bool CanStep => _mode != ScanMode.LoggingFailed;
    public bool CanRewind => _mode != ScanMode.LoggingFailed;

    public string ScanText => _mode switch
    {
        ScanMode.Scanning => "Scanning" + new string('.', new[] { 1, 2, 3, 2 }[_dotStep % 4]),
        ScanMode.Hold or ScanMode.LoggingFailed => _lastScan is DateTime t ? $"Scan on hold, data from {t:HH:mm:ss}" : "Scan on hold",
        _ => ""
    };

    public void StartScanning()
    {
        if (_mode == ScanMode.Scanning)
            return;
        Mode = ScanMode.Scanning;
        AddEvent("Scanning started.", UiState.None);
    }

    public void HoldScanning(bool log)
    {
        bool wasScanning = _mode == ScanMode.Scanning;
        Mode = ScanMode.Hold;
        if (log && wasScanning)
            AddEvent("Scan on hold.", UiState.None);
    }

    public void Rewound() => AddEvent("Scan rewound to the first sample.", UiState.None);

    // Called by the window after each completed scan.
    public void ScanCompleted()
    {
        _lastScan = DateTime.Now;
        HasScanned = true;
        _dotStep++;
        OnPropertyChanged(nameof(ScanText));
        OnPropertyChanged(nameof(UpdatedText));
    }

    // The header shows when the scan finished. Unavailable rows show their last valid sample time.
    public string UpdatedText => _lastScan is DateTime t ? $"Updated {t:HH:mm:ss}" : "";

    // ---------------- Logging ----------------

    public string LoggingText { get => _loggingText; private set => Set(ref _loggingText, value); }
    public string? LoggingDetail { get => _loggingDetail; private set => Set(ref _loggingDetail, value); }
    public bool RetryVisible { get => _retryVisible; private set => Set(ref _retryVisible, value); }
    public bool RetryEnabled { get => _retryEnabled; private set => Set(ref _retryEnabled, value); }

    // Show logging status while a fault is active.
    public void ShowLogging(LoggingStatus status, bool retrying)
    {
        string unsaved = status.PendingCount == 1 ? "1 message unsaved" : $"{status.PendingCount} messages unsaved";
        bool failed = status.Error is not null;

        LoggingText = !failed ? ""
            : retrying ? $"Retrying, {unsaved}"
            : $"Logging failed: {ShortError(status.Error!)}. {Capitalize(unsaved)}.";
        LoggingDetail = status.Error;
        RetryVisible = failed;
        RetryEnabled = !retrying;
    }

    public void LoggingFailed()
    {
        Mode = ScanMode.LoggingFailed;
        AddEvent("Logging failed. Scan on hold.", UiState.Unacked);
    }

    public void LoggingRecovered(bool resumeScanning)
    {
        Mode = resumeScanning ? ScanMode.Scanning : (_hasScanned ? ScanMode.Hold : ScanMode.Idle);
        AddEvent(resumeScanning ? "Logging recovered. Scanning resumed." : "Logging recovered.", UiState.Accepted);
    }

    // ---------------- Badges and alarm panel ----------------

    public string AlarmBadgeState { get => _alarmBadgeState; private set => Set(ref _alarmBadgeState, value); }
    public string AlarmBadgeText { get => _alarmBadgeText; private set => Set(ref _alarmBadgeText, value); }
    public string AlarmPanelCount { get => _alarmPanelCount; private set => Set(ref _alarmPanelCount, value); }
    public string ResetHint { get => _resetHint; private set { if (Set(ref _resetHint, value)) OnPropertyChanged(nameof(ShowResetHint)); } }
    public bool ShowResetHint => _resetHint.Length > 0;
    public bool HasNoAlarms => Alarms.Count == 0;
    public bool HasNoEvents => Events.Count == 0;

    public int OfflineCount
    {
        get => _offlineCount;
        private set
        {
            if (!Set(ref _offlineCount, value))
                return;
            OnPropertyChanged(nameof(HasOffline));
            OnPropertyChanged(nameof(OfflineText));
        }
    }

    public bool HasOffline => _offlineCount > 0;
    public string OfflineText => $"{_offlineCount} Offline";

    // ---------------- Last command ----------------

    public string CommandTitle { get => _commandTitle; private set => Set(ref _commandTitle, value); }
    public string CommandOutcome { get => _commandOutcome; private set => Set(ref _commandOutcome, value); }
    public string CommandDetail { get => _commandDetail; private set { if (Set(ref _commandDetail, value)) OnPropertyChanged(nameof(HasCommandDetail)); } }
    public bool HasCommandDetail => _commandDetail.Length > 0;
    public string CommandState
    {
        get => _commandState;
        private set { if (Set(ref _commandState, value)) OnPropertyChanged(nameof(HasCommandOutcome)); }
    }
    public bool HasCommandOutcome => _commandState != UiState.None || _commandOutcome.Length > 0;

    // ---------------- Telemetry ----------------

    private void OnTelemetry(TelemetryRecord telemetry)
    {
        if (_disposed)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed)
                return;

            var row = Rows.FirstOrDefault(r => r.DeviceId == telemetry.DeviceId);
            if (row is null)
                return;

            bool first = row.Status == UiState.Waiting;
            string beforeStatus = row.Status;
            bool wasOffline = row.IsOffline;
            bool beforeAlarm = row.IsAlarm;

            row.Apply(telemetry);

            if (row.IsOffline && (first || beforeStatus != row.Status))
                AddEvent(!row.IsFault ? $"{row.Name}: no signal."
                        : row.HasFaultReason ? $"{row.Name} fault: {row.FaultPhrase}."
                        : $"{row.Name} reported a fault.",
                    row.IsFault ? UiState.Fault : UiState.Offline);
            else if (!first && wasOffline && !row.IsOffline)
                AddEvent(beforeStatus == nameof(OperatingStatus.Fault) ? $"{row.Name} fault cleared." : $"{row.Name} signal restored.",
                    UiState.None);

            if (!row.IsOffline && row.IsAlarm && (first || !beforeAlarm))
            {
                string direction = row.Direction();
                AddEvent(direction.Length > 0
                        ? $"{row.Name} alarm: {Title(direction)} at {row.Reading}."
                        : $"{row.Name} alarm at {row.Reading}.",
                    UiState.Unacked);
            }
            else if (!first && beforeAlarm && !row.IsAlarm && !row.IsOffline)
            {
                AddEvent($"{row.Name} recovered at {row.Reading}.", UiState.Recovered);
            }

            RefreshAlarms();
        });
    }

    // ---------------- Commands ----------------

    private void Send(DeviceRow row, RowControl control)
    {
        if (_disposed)
            return;

        var spec = control.Spec;
        object? payload = spec.Payload;

        if (spec.Kind == ControlKind.SpeedInput)
        {
            // The device validates the value and explains a rejection (REQ-USE-003).
            payload = int.TryParse(control.SpeedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int speed)
                ? speed
                : control.SpeedText;
        }

        string title = CommandTitleFor(row, spec.Action, payload);

        try
        {
            Guid id;
            if (spec.Dangerous && row.DeviceId == FireSuppression.Id)
            {
                var sent = _fire.RequestActivation(() => ConfirmActivation?.Invoke(row.Name) ?? false);
                if (sent is null)
                {
                    ShowCommand(title, UiState.None, "Cancelled", "Nothing was sent.");
                    AddEvent($"{title}: cancelled. Nothing was sent.", UiState.None);
                    return;
                }
                id = sent.Value;
            }
            else
            {
                id = _controller.SendCommand(row.DeviceId, spec.Action, payload);
            }

            // Results arrive through the dispatcher, so this always runs first.
            _titles[id] = title;
            _pendingId = id;
            _sentAt = DateTime.Now;
            ShowCommand(title, UiState.Pending, "Pending", "");
            _responseTimer.Stop();
            _responseTimer.Start();
        }
        catch (Exception ex)
        {
            string reason = Sentence(ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message);
            ShowCommand(title, UiState.Rejected, "Not sent", reason);
            AddEvent($"{title}: not sent. {reason}", UiState.Rejected);
        }
    }

    private void OnCommandCompleted(CommandResult result)
    {
        if (_disposed)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed)
                return;

            var row = Rows.FirstOrDefault(r => r.DeviceId == result.DeviceId);
            string title = _titles.Remove(result.CommandId, out var known)
                ? known
                : row is null ? result.Action : CommandTitleFor(row, result.Action, null);

            if (result.CommandId == _pendingId)
            {
                _pendingId = null;
                _responseTimer.Stop();
            }

            string at = DateTime.Now.ToString("HH:mm:ss");
            bool alarmCommand = result.DeviceId == AlarmSystem.Id;

            if (result.Accepted)
            {
                string now = DeviceRow.FormatSetting(result.ControlState ?? "");
                ShowCommand(title, UiState.Accepted, $"Accepted at {at}",
                    alarmCommand || now.Length == 0 ? "" : $"Now {now}.");
                AddEvent(result.Action switch
                {
                    "Acknowledge" when alarmCommand => "All alarms acknowledged.",
                    "Reset" when alarmCommand => "Alarms reset.",
                    _ => $"{title}: accepted."
                }, UiState.Accepted);
            }
            else
            {
                string reason = Sentence(result.Reason);
                ShowCommand(title, UiState.Rejected, $"Rejected at {at}",
                    alarmCommand ? reason : $"{reason} Setting unchanged.");
                AddEvent($"{title}: rejected. {reason}", UiState.Rejected);
            }

            RefreshAlarms();
        });
    }

    // The command panel shows its empty state until the first action.
    public bool HasCommand { get => _hasCommand; private set => Set(ref _hasCommand, value); }

    private void ShowCommand(string title, string state, string outcome, string detail)
    {
        HasCommand = true;
        CommandTitle = title;
        CommandOutcome = outcome;
        CommandState = state;
        CommandDetail = detail;
    }

    private static string CommandTitleFor(DeviceRow row, string action, object? payload) => action switch
    {
        "SetSpeed" => payload is null ? $"Set {row.Name} speed" : $"Set {row.Name} speed to {payload}%",
        "SetMode" => payload is null ? $"Set {row.Name} mode" : $"Set {row.Name} to {payload}",
        "On" => $"Turn on {row.Name}",
        "Off" => $"Turn off {row.Name}",
        "Acknowledge" when row.DeviceId == AlarmSystem.Id => "Acknowledge all alarms",
        "Reset" when row.DeviceId == AlarmSystem.Id => "Reset alarms",
        _ => $"{action} {row.Name}"
    };

    // ---------------- Polling ----------------

    // Polls every device once. Returns false when the scan failed.
    public bool Refresh()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(MainDashboardViewModel));

        try
        {
            _controller.PollOnce();
            return true;
        }
        catch (Exception ex)
        {
            // A scan blocked by a logging fault is reported by the logging state, not here.
            if (_mode == ScanMode.LoggingFailed)
                return false;

            string message = ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message;
            _dispatcher.BeginInvoke(() =>
            {
                if (!_disposed && _mode != ScanMode.LoggingFailed)
                    AddEvent($"Scan failed. {Sentence(message)}", UiState.Unacked);
            });
            return false;
        }
    }

    // ---------------- Alarms ----------------

    private void RefreshAlarms()
    {
        var retained = _alarms.GetAlarms();

        foreach (var row in Rows)
        {
            var mine = retained.Where(a => a.DeviceId == row.DeviceId).ToList();
            row.ApplyAlarms(
                activeUnacked: mine.Any(a => a.ConditionActive && !a.Acknowledged),
                activeAcked: mine.Any(a => a.ConditionActive && a.Acknowledged),
                recoveredUnacked: mine.Any(a => !a.ConditionActive && !a.Acknowledged),
                recoveredAcked: mine.Any(a => !a.ConditionActive && a.Acknowledged));
        }

        foreach (var alarm in retained)
        {
            var key = (alarm.DeviceId, alarm.ConditionId);
            bool known = _raised.TryGetValue(key, out var seen);
            bool reRaised = alarm.ConditionActive && (!known || !seen.Active);
            _raised[key] = reRaised || !known
                ? (alarm.TimestampUtc, alarm.Value, alarm.ConditionActive)
                : (seen.RaisedAt, seen.Value, alarm.ConditionActive);
        }
        foreach (var gone in _raised.Keys.Where(k => !retained.Any(a => (a.DeviceId, a.ConditionId) == k)).ToList())
            _raised.Remove(gone);

        Alarms.Clear();
        foreach (var alarm in retained
                     .OrderBy(a => a.ConditionActive ? (a.Acknowledged ? 1 : 0) : (a.Acknowledged ? 3 : 2))
                     .ThenByDescending(a => _raised[(a.DeviceId, a.ConditionId)].RaisedAt))
        {
            var trip = _raised[(alarm.DeviceId, alarm.ConditionId)];
            var row = Rows.FirstOrDefault(r => r.DeviceId == alarm.DeviceId);
            string name = row?.Name ?? alarm.DeviceId;
            bool signal = alarm.ConditionId == AlarmManager.InputFaultCondition;

            string condition = signal
                ? (row?.IsFault == true && alarm.ConditionActive
                    ? (row.HasFaultReason ? $"Device fault, {row.FaultPhrase}" : "Device fault")
                    : "No signal")
                : row is null || trip.Value is not double v ? "Alarm"
                : DeviceRow.DirectionFor(row.Profile, v) switch { "LOW" => "Alarm: Low", "HIGH" => "Alarm: High", _ => "Alarm" };

            // Live reading while active; the event log keeps the exact values.
            string reading = signal || !alarm.ConditionActive || alarm.Value is not double value ? ""
                : DeviceRow.Format(value.ToString("0.#", CultureInfo.InvariantCulture), DeviceRow.DisplayUnit(alarm.Unit));

            // Active alarms show the current abnormal reading; recovered ones retain the condition.
            string since = $"since {trip.RaisedAt.ToLocalTime():HH:mm:ss}";
            string was = signal ? "was unavailable" : $"was {condition}";
            (string state, string icon, string shown, string detail) = (alarm.ConditionActive, alarm.Acknowledged) switch
            {
                (true, false) => (signal ? UiState.SignalUnacked : UiState.Unacked, UiState.Unacked, reading, $"{condition}, {since}"),
                (true, true) => (signal ? UiState.SignalAcked : UiState.Acked, UiState.Acked, reading, $"{condition}, acknowledged, {since}"),
                (false, false) => (UiState.Recovered, UiState.Recovered, "", $"Recovered, {was}"),
                (false, true) => (UiState.AwaitingReset, UiState.AwaitingReset, "", $"Awaiting reset, {was}")
            };

            Alarms.Add(new AlarmItem(state, icon, name, shown, detail));
        }
        OnPropertyChanged(nameof(HasNoAlarms));

        int active = retained.Count(a => a.ConditionActive);
        int recovered = retained.Count - active;
        _unackedCount = retained.Count(a => !a.Acknowledged);
        _retainedCount = retained.Count;

        if (active > 0)
        {
            AlarmBadgeState = retained.Any(a => a.ConditionActive && !a.Acknowledged) ? UiState.Unacked : UiState.Acked;
            AlarmBadgeText = active == 1 ? "1 Alarm" : $"{active} Alarms";
            AlarmPanelCount = $"{active} active";
        }
        else if (recovered > 0)
        {
            AlarmBadgeState = UiState.Recovered;
            AlarmBadgeText = $"{recovered} Recovered";
            AlarmPanelCount = $"{recovered} recovered";
        }
        else
        {
            AlarmBadgeState = UiState.None;
            AlarmBadgeText = "0 Alarms";
            AlarmPanelCount = "";
        }

        ResetHint =
            retained.Count == 0 ? ""
            : active > 0 ? $"Reset needs every alarm recovered. {active} still active."
            : _unackedCount > 0 ? "Acknowledge every alarm before reset."
            : "Ready to reset.";

        OfflineCount = Rows.Count(r => r.IsOffline);
        AcknowledgeAllCommand.RaiseCanExecuteChanged();
        ResetCommand.RaiseCanExecuteChanged();
        foreach (var control in _alarmRow.Controls)
            control.Refresh();
    }

    // ---------------- Helpers ----------------

    private void AddEvent(string text, string state)
    {
        void Add()
        {
            Events.Insert(0, new EventEntry(DateTime.Now.ToString("HH:mm:ss"), text, state));
            if (Events.Count == 1)
                OnPropertyChanged(nameof(HasNoEvents));
            while (Events.Count > MaxEvents)
                Events.RemoveAt(Events.Count - 1);
        }

        if (_dispatcher.CheckAccess())
            Add();
        else
            _dispatcher.BeginInvoke(Add);
    }

    // "SQLite Error 5: 'database is locked'." reads as "database is locked".
    private static string ShortError(string error)
    {
        var quoted = Regex.Match(error, "'([^']+)'");
        string text = quoted.Success ? quoted.Groups[1].Value : error.Split('\n')[0];
        int stop = text.IndexOf(". ", StringComparison.Ordinal);
        if (stop > 0)
            text = text[..stop];
        return text.Trim().TrimEnd('.');
    }

    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static string Title(string word) =>
        word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant();

    private static string Sentence(string? text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0)
            return "No reason given.";
        return text.EndsWith('.') ? text : text + ".";
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _responseTimer.Stop();
        _flashTimer.Stop();
        _controller.TelemetryReceived -= OnTelemetry;
        _controller.CommandCompleted -= OnCommandCompleted;
    }
}
