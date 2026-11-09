# PressureSensor

PressureSensor implements IMonitoredDevice in FiveStack.Devices. Its constructor takes the shared IInputSource and IMessageBus. Register it with SCADAController; each Poll reads PressureSensor.csv and publishes a TelemetryRecord. It has no control commands.

Online readings must have the correct device ID and kPa unit and a finite, nonnegative value. Readings below 95 or above 115 raise the local alarm; 95 and 115 are Normal. Offline, Fault or invalid samples publish no current value and Unknown alarm, while retaining the last valid reading/time. Valid input restores the normal alarm calculation.

Run `dotnet test FiveStack.slnx --configuration Release --filter FullyQualifiedName~PressureSensorTests`. Tests cover boundaries, bad values, identity/units, recovery, read-only command rejection and independent CSV replay with LabDoor.
