# LabDoor

LabDoor implements IControllableDevice in FiveStack.Devices. Pass the shared IInputSource and IMessageBus to its constructor, then register it with SCADAController. It starts Locked. Lock and Unlock accept no payload and return a correlated CommandResult; accepted actions also publish telemetry.

Poll reads LabDoor.csv as actuator health in percent. Online values must be finite and between 0 and 100. Health below 20 raises the local alarm. Offline, Fault or invalid input publishes a null current value and Unknown alarm, preserves the last valid value/time, and blocks commands. Health samples do not change the lock setting. Dispose removes the command subscription.

Run `dotnet test FiveStack.slnx --configuration Release --filter FullyQualifiedName~LabDoorTests`. Tests cover the shared controller/bus flow, command results, health boundaries, unavailable input and recovery, CSV looping and subscriber errors.
