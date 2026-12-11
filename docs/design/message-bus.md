# MessageBus design

MessageBus is the one shared channel that carries telemetry, commands, command results and alarm events between the modules. It uses the Observer pattern: modules subscribe to a message type and the bus calls them whenever one is published.

The application's startup code creates the bus before the first polling cycle and passes the same instance to every module, including SCADAController. Nothing else creates its own bus, and there is no static instance, so tests can use a fresh bus each time.

## Messages

Every message carries the common fields from REQ-INT-002.

| Field | Meaning |
|---|---|
| MessageId | Unique GUID |
| TimestampUtc | UTC sample time for telemetry; creation time for commands, results and alarm events |
| Source | Module that published it |
| DeviceId | Device it concerns, or null for application-wide messages |
| MessageType | Telemetry, Command, Result or AlarmEvent |

Telemetry published after a control action keeps the time of the reading it repeats. A new MessageId identifies that publication. Controllable devices also increment UpdateSequence under their state lock. The controller, alarm manager and device rows ignore older sequenced updates, so a delayed poll cannot replace a newer command state. Zero permits unsequenced input from existing message producers.

The four types add their own fields.

| Type | Extra fields |
|---|---|
| TelemetryRecord | UpdateSequence, Value (nullable), Unit, OperatingStatus, LocalAlarmState, ControlState, optional fault Reason |
| ControlCommand | CommandId, Action, Payload |
| CommandResult | CommandId, Action, Accepted, Reason, ControlState |
| AlarmEvent | SourceDeviceId, ConditionId, ConditionActive, Acknowledged, Lifecycle |

For commands and results, DeviceId is the target. A result repeats its command's CommandId, target and action. OperatingStatus is Online, Offline or Fault; LocalAlarmState is Normal, Alarm or Unknown; alarm Lifecycle is Raised, ConditionCleared, Acknowledged or Reset.

## Interface

```csharp
public interface IMessageBus
{
    void Publish<T>(T message) where T : Message;
    IDisposable Subscribe<T>(Action<T> handler) where T : Message;
}
```

`Message` is the shared base for the four types above. Subscribe returns a handle. Disposing it removes that subscription, and disposing it twice does nothing.

## Behaviour

- Routing is by exact message type. A handler subscribed to TelemetryRecord never receives a CommandResult.
- Publish calls every active handler for that type exactly once, in the order they subscribed, before it returns.
- The same handler subscribed twice is two subscriptions and is called twice. Each call to Subscribe gets its own handle.
- Publishing with no subscribers does nothing.
- After a handle is disposed, its handler receives no later publications.
- The bus works from a copy of the subscriber list taken when Publish starts. A handler can subscribe or unsubscribe while a publication is in progress without breaking it. The change applies from the next publication. A handler removed during a publication may still receive that one.
- The bus synchronizes subscription and delivery tracking, so Publish and Subscribe are safe to call from different threads. Handlers run on the publishing thread. The WPF integration must move presentation updates to the UI thread.
- A handler that throws does not stop the others. The remaining handlers still run, then Publish throws an AggregateException with the errors.
- A null message or handler throws ArgumentNullException.
- Dispose on the bus is for shutdown. It stops new publications and waits for deliveries already in progress to finish. Subscriptions are removed once nothing is delivering, so a handler in an in-progress delivery can still publish to them. A handler that disposes the bus does not wait for itself; the delivery that finishes last removes the subscriptions. Delivery tracking belongs to each bus, so being inside one bus's handler never affects another bus. Publish or Subscribe from outside a delivery after Dispose starts throws ObjectDisposedException.

## Tests to run

| Check | Expected result |
|---|---|
| Publish each of the four message types to a subscriber of that type | Subscriber receives the same message once |
| Three subscribers to one type, one publication | Each is called once |
| Two publications | Each subscriber is called twice in total |
| Subscribers to different types | Each receives only its own type |
| Publish with no subscribers | No error |
| Dispose a handle, then publish | That handler is not called; the others still are |
| Dispose a handle twice | No error |
| Subscribe the same handler twice | Called twice per publication; disposing one handle leaves the other |
| Unsubscribe from inside a handler | Publication completes; handler gets nothing later |
| Subscribe from inside a handler | New handler gets nothing from the current publication, and receives the next one |
| A handler publishes a different message during delivery | Both publications reach their subscribers once, in order |
| One handler throws | Others still called; AggregateException is thrown |
| Pass the same bus to two modules | A message from one reaches the other |
| Publish and subscribe from several threads | No lost or doubled deliveries |
| Null message or handler | ArgumentNullException |
| Dispose the bus, then publish or subscribe | ObjectDisposedException |
| Dispose while a delivery is still running | Dispose waits until that delivery finishes |
| A handler publishes during that delivery after Dispose starts | Its publication is still delivered; new outside publications are refused |
| A handler disposes the bus | No deadlock; later handlers in that delivery can still publish to subscribers |
| A handler on one bus publishes to a different, disposed bus | ObjectDisposedException |

The shared-instance check also needs the SCADAController startup integration.

SRS references: REQ-FUN-005, 019, 022 and 023, REQ-NFR-002 and 009, and REQ-INT-002 to 004.

## Using the bus

Create the devices with the same bus, then pass them to the controller:

```csharp
using var bus = new MessageBus();
using var input = new SimulationDataReader();

using var fan = new VentilationUnit(input, bus);
var temperature = new TemperatureSensor(input, bus);

using var controller = new SCADAController(bus, [fan, temperature]);
```

Create a command with the target device ID and payload:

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

Keep each subscription handle and dispose it when its owner closes:

```csharp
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

subscription.Dispose();
```
