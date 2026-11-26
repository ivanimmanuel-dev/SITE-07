# MessageBus usage

MessageBus is the one shared channel that carries telemetry, commands, command results and alarm events between SITE-07's modules. Modules subscribe to a message type and the bus calls them whenever one is published. The design and reasons are in [MessageBus design](../design/message-bus.md). This page is for people using it.

The code is in `FiveStack/Messaging`. The tests are in `FiveStack.Tests/MessageBusTests.cs` and `MessageBusTimingTests.cs`, and their results are in [MessageBus results](../testing/message-bus-results.md).

## Setup

You need the .NET 10 SDK. Use Windows to build the full solution, which includes the WPF console. The core bus code and its test project also run on macOS. From the repository root:

```
dotnet build FiveStack.slnx
dotnet test FiveStack.slnx
dotnet test FiveStack.slnx --filter "FullyQualifiedName~MessageBus"
```

The last command runs only the MessageBus tests.

## One bus for the whole application

The application's startup code creates a single `MessageBus` before the first polling cycle and passes the same instance to every module as an `IMessageBus`. SCADAController does not create the bus. It receives it in its constructor, together with the devices it polls, so the devices must be created first. A module that creates its own bus will not hear the others. There is no static instance, so tests create a fresh bus each time.

```csharp
using var bus = new MessageBus();
using var input = new SimulationDataReader();

// Create the devices first, each with the same bus.
using var fan = new VentilationUnit(input, bus);
var temperature = new TemperatureSensor(input, bus);

// The controller receives the bus and the devices it will poll.
using var controller = new SCADAController(bus, [fan, temperature]);
```

`using var` disposes in the reverse order, so the controller and devices release their subscriptions before the bus is disposed.

## Messages

All messages come from the `Message` base type and carry `MessageId`, `TimestampUtc`, `Source`, `DeviceId` and `MessageType`. There are four types:

| Type | Used for |
|---|---|
| `TelemetryRecord` | A device's reading, status, local alarm and control state |
| `ControlCommand` | A request to a controllable device (`CommandId`, `Action`, `Payload`) |
| `CommandResult` | The device's answer, with the same `CommandId`, `Accepted`, `Reason` and `ControlState` |
| `AlarmEvent` | A change to a retained alarm (`SourceDeviceId`, `ConditionId`, `Lifecycle`) |

Messages use init-only record properties. Payload objects can still be mutable; DataLogger snapshots their contents on receipt. Create a command with an object initialiser:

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

bus.Publish(new TelemetryRecord
{
    Source = "TemperatureSensor",
    DeviceId = "TemperatureSensor",
    Value = 24,
    Unit = "C",
    OperatingStatus = OperatingStatus.Online,
    LocalAlarmState = LocalAlarmState.Normal
});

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

If a handler throws, the other handlers still run, and then `Publish` throws an `AggregateException` with the errors.

SCADAController's `PollOnce` does not hide these errors. It polls every device even if one fails, then throws one `AggregateException` with all of them. `SendCommand` also throws one after it has attempted both the command and any rejection. Polling is scheduled by the WPF window or the terminal's PollingLoop. Each reports cycle failures and keeps later cycles available.

A null message or handler throws `ArgumentNullException`.

## Shutdown

Disposing the bus stops new publications and waits for any delivery in progress to finish. Subscriptions are then removed, so a delivery that is already running can still publish to them. After that, `Publish` and `Subscribe` throw `ObjectDisposedException`. A handler that disposes the bus does not wait for itself.

Modules should dispose their own subscriptions at shutdown, as `VentilationUnit.Dispose` does.

## Where it is used

| Module | Publishes | Subscribes to |
|---|---|---|
| Six controllable devices | `TelemetryRecord`, `CommandResult` | `ControlCommand` (own `DeviceId` only) |
| VentilationUnit | As above | Also `TelemetryRecord` from `AirQualitySensor` |
| Three read-only sensors | `TelemetryRecord` | Nothing |
| SCADAController | `ControlCommand`, and `CommandResult` for its own rejections | `TelemetryRecord`, `CommandResult` |
| AlarmManager | `AlarmEvent` | `TelemetryRecord` |
| DataLogger | Nothing | All four concrete types |
