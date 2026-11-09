# MessageBus usage

MessageBus is the one shared channel that carries telemetry, commands, command results and alarm events between SITE-07's modules. Modules subscribe to a message type and the bus calls them whenever one is published. The design and reasons are in `MessageBus-Design.md`. This page is for people using it.

The code is in `FiveStack/Messaging`. The tests are in `FiveStack.Tests/MessageBusTests.cs` and `MessageBusTimingTests.cs`, and their results are in `Tests/Results/MessageBus-Results.md`.

## Setup

You need the .NET 10 SDK. The bus and its tests run on Windows and macOS; only the future WPF dashboard needs Windows. From the repository root:

```
dotnet build FiveStack.slnx
dotnet test FiveStack.slnx
dotnet test FiveStack.slnx --filter "FullyQualifiedName~MessageBus"
```

The last command runs only the MessageBus tests.

## One bus for the whole application

SCADAController creates a single `MessageBus` at startup, before the first polling cycle, and passes the same instance to every module as an `IMessageBus`. A module that creates its own bus will not hear the others. There is no static instance, so tests create a fresh bus each time.

```csharp
using var bus = new MessageBus();
var controller = new SCADAController(bus, devices);
var fan = new VentilationUnit(input, bus);
```

## Messages

All messages come from the `Message` base type and carry `MessageId`, `TimestampUtc`, `Source`, `DeviceId` and `MessageType`. There are four types:

| Type | Used for |
|---|---|
| `TelemetryRecord` | A device's reading, status, local alarm and control state |
| `ControlCommand` | A request to a controllable device (`CommandId`, `Action`, `Payload`) |
| `CommandResult` | The device's answer, with the same `CommandId`, `Accepted`, `Reason` and `ControlState` |
| `AlarmEvent` | A change to a retained alarm (`SourceDeviceId`, `ConditionId`, `Lifecycle`) |

Messages are immutable records. Create one with an object initialiser:

```csharp
var command = new ControlCommand
{
    Source = "SCADAController",
    DeviceId = "VentilationUnit",
    CommandId = Guid.NewGuid(),
    Action = "SetSpeed",
    Payload = 45
};
```

## Subscribing and publishing

```csharp
// Subscribe. Keep the handle, because disposing it unsubscribes.
IDisposable subscription = bus.Subscribe<TelemetryRecord>(record =>
{
    Console.WriteLine($"{record.DeviceId}: {record.Value}");
});

bus.Publish(new TelemetryRecord { /* fields */ });

subscription.Dispose();   // no later messages reach the handler
```

Rules to rely on:

- Routing is by exact message type. A `TelemetryRecord` subscriber never receives a `CommandResult`, and subscribing to `Message` receives nothing.
- Each publication reaches every active subscriber of its type once, in the order they subscribed, before `Publish` returns.
- Handlers run on the publishing thread. A handler that updates WPF controls must hand the work to the UI thread first.
- The bus is safe to use from several threads.
- The bus works from a copy of the subscriber list, so a handler can subscribe, unsubscribe or publish during delivery. A new subscriber starts with the next publication. A handler removed during a delivery may still receive that one.
- Devices receive every command, because routing is by type only. A device must ignore commands whose `DeviceId` is not its own.

## Errors

If a handler throws, the other handlers still run, and then `Publish` throws an `AggregateException` with the errors. Callers that publish on a polling path must catch it, so one failing handler does not stop polling. SCADAController does this.

A null message or handler throws `ArgumentNullException`.

## Shutdown

Disposing the bus stops new publications and waits for any delivery in progress to finish. Subscriptions are then removed, so a delivery that is already running can still publish to them. After that, `Publish` and `Subscribe` throw `ObjectDisposedException`. A handler that disposes the bus does not wait for itself.

Modules should dispose their own subscriptions at shutdown, as `VentilationUnit.Dispose` does.

## Where it is used

| Module | Publishes | Subscribes to | State |
|---|---|---|---|
| Controllable devices (VentilationUnit, and others as they land) | `TelemetryRecord`, `CommandResult` | `ControlCommand` (own `DeviceId` only) | Built |
| VentilationUnit | as above | also `TelemetryRecord` from `AirQualitySensor` | Built |
| Sensors (TemperatureSensor) | `TelemetryRecord` | nothing | Built |
| SCADAController | `ControlCommand` | `TelemetryRecord`, `CommandResult` | In review (#22) |
| AlarmManager | `AlarmEvent` | `TelemetryRecord` | Designed, not built |
| DataLogger | nothing | all four concrete types | Designed, not built |
