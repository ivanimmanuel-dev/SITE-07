using System.Globalization;
using System.Text;
using FiveStack.Messaging;
using Microsoft.VisualBasic.FileIO;

namespace FiveStack.Simulation;

public sealed class SimulationDataReader : IInputSource
{
    private readonly string directory;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, Cursor> cursors = new(StringComparer.Ordinal);
    private bool disposed;

    public SimulationDataReader(string? directory = null, TimeProvider? clock = null)
    {
        this.directory = Path.GetFullPath(directory
            ?? Path.Combine(AppContext.BaseDirectory, "SimulationData"));
        this.clock = clock ?? TimeProvider.System;
    }

    // SCADAController calls this once per device on each polling cycle.
    public InputSample ReadNext(string deviceId)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        string unit = ExpectedUnit(deviceId);
        string path = Path.Combine(directory, deviceId + ".csv");

        try
        {
            if (!cursors.TryGetValue(deviceId, out Cursor? cursor))
            {
                cursor = OpenCursor(path);
                cursors.Add(deviceId, cursor);
            }

            string? line = cursor.Reader.ReadLine();
            if (line is null)
            {
                CloseCursor(deviceId);
                cursor = OpenCursor(path);
                cursors.Add(deviceId, cursor);
                line = cursor.Reader.ReadLine();
                if (line is null)
                {
                    CloseCursor(deviceId);
                    return Fault(deviceId, unit, path, "File contains no data rows.");
                }
            }

            cursor.LineNumber++;
            return ParseSample(deviceId, unit, path, line, cursor.LineNumber);
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException or DecoderFallbackException or InvalidDataException)
        {
            CloseCursor(deviceId);
            return Fault(deviceId, unit, path, error.Message);
        }
    }

    private static Cursor OpenCursor(string path)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        var reader = new StreamReader(stream, new UTF8Encoding(true, true),
            detectEncodingFromByteOrderMarks: false);
        try
        {
            string[]? header = ParseFields(reader.ReadLine());
            string[] expected = ["DeviceId", "Value", "Unit", "Status"];
            if (header is null || !header.SequenceEqual(expected))
                throw new InvalidDataException("Expected header DeviceId,Value,Unit,Status.");
            return new Cursor(reader);
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    private InputSample ParseSample(string deviceId, string unit, string path,
        string line, int lineNumber)
    {
        string[]? fields = ParseFields(line);
        string? error = null;
        double? value = null;
        OperatingStatus? status = null;

        if (fields is null || fields.Length != 4)
            error = "Expected four CSV fields.";
        else if (fields[0] != deviceId)
            error = "DeviceId does not match " + deviceId + ".";
        else if (fields[2] != unit)
            error = "Expected unit " + unit + ".";
        else
        {
            status = fields[3] switch
            {
                "Online" => OperatingStatus.Online,
                "Offline" => OperatingStatus.Offline,
                "Fault" => OperatingStatus.Fault,
                _ => null
            };
            if (status is null)
                error = "Status must be Online, Offline or Fault.";
            else if (status == OperatingStatus.Online)
            {
                if (!double.TryParse(fields[1], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double parsed) || !double.IsFinite(parsed))
                    error = "Online value must be a finite number.";
                else if ((unit == "%" && (parsed < 0 || parsed > 100))
                    || ((unit == "kPa" || unit == "ppm") && parsed < 0))
                    error = "Value is outside the valid range for " + unit + ".";
                else
                    value = parsed;
            }
        }

        if (error is not null)
            return Fault(deviceId, unit, path, "Row " + lineNumber + ": " + error);

        return new InputSample(deviceId, value, unit, status!.Value, UtcNow());
    }

    private static string[]? ParseFields(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;
        using var parser = new TextFieldParser(new StringReader(line));
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        try
        {
            return parser.ReadFields();
        }
        catch (MalformedLineException)
        {
            return null;
        }
    }

    private static string ExpectedUnit(string deviceId) => deviceId switch
    {
        "TemperatureSensor" => "C",
        "PressureSensor" => "kPa",
        "AirQualitySensor" => "ppm",
        "LabDoor" or "VentilationUnit" or "BackupGenerator" or "EmergencyLighting"
            or "FireSuppression" or "AlarmSystem" => "%",
        _ => throw new ArgumentException("Unknown device ID.", nameof(deviceId))
    };

    private DateTime UtcNow() => clock.GetUtcNow().UtcDateTime;

    private InputSample Fault(string deviceId, string unit, string path, string error)
        => new(deviceId, null, unit, OperatingStatus.Fault, UtcNow(), path + ": " + error);

    private void CloseCursor(string deviceId)
    {
        if (cursors.Remove(deviceId, out Cursor? cursor))
            cursor.Reader.Dispose();
    }

    public void Reset()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        foreach (Cursor cursor in cursors.Values)
            cursor.Reader.Dispose();
        cursors.Clear();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Reset();
        disposed = true;
    }

    private sealed class Cursor(StreamReader reader)
    {
        public StreamReader Reader { get; } = reader;
        public int LineNumber { get; set; } = 1;
    }
}
