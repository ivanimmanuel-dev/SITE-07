using FiveStack.Messaging;

namespace FiveStack.Tests;

[TestClass]
public sealed class MessageBusTests
{
    private static TelemetryRecord Telemetry(string device = "TemperatureSensor") => new()
    {
        Source = device,
        DeviceId = device,
        Value = 24,
        Unit = "C",
        OperatingStatus = OperatingStatus.Online,
        LocalAlarmState = LocalAlarmState.Normal
    };

    private static ControlCommand Command() => new()
    {
        Source = "SCADAController",
        DeviceId = "LabDoor",
        CommandId = Guid.NewGuid(),
        Action = "Lock"
    };

    private static CommandResult Result(ControlCommand command) => new()
    {
        Source = "LabDoor",
        DeviceId = command.DeviceId,
        CommandId = command.CommandId,
        Action = command.Action,
        Accepted = true,
        ControlState = "Locked"
    };

    private static AlarmEvent Alarm() => new()
    {
        Source = "AlarmManager",
        SourceDeviceId = "TemperatureSensor",
        ConditionId = "TemperatureSensor-High",
        ConditionActive = true,
        Acknowledged = false,
        Lifecycle = AlarmLifecycle.Raised
    };

    [TestMethod]
    public void Publish_Telemetry_ReachesSubscriberOnce()
    {
        var bus = new MessageBus();
        var received = new List<TelemetryRecord>();
        bus.Subscribe<TelemetryRecord>(received.Add);
        var message = Telemetry();

        bus.Publish(message);

        Assert.HasCount(1, received);
        Assert.AreSame(message, received[0]);
    }

    [TestMethod]
    public void Publish_Command_ReachesSubscriberOnce()
    {
        var bus = new MessageBus();
        var received = new List<ControlCommand>();
        bus.Subscribe<ControlCommand>(received.Add);
        var message = Command();

        bus.Publish(message);

        Assert.HasCount(1, received);
        Assert.AreSame(message, received[0]);
    }

    [TestMethod]
    public void Publish_CommandResult_ReachesSubscriberOnce()
    {
        var bus = new MessageBus();
        var received = new List<CommandResult>();
        bus.Subscribe<CommandResult>(received.Add);
        var message = Result(Command());

        bus.Publish(message);

        Assert.HasCount(1, received);
        Assert.AreSame(message, received[0]);
    }

    [TestMethod]
    public void Publish_AlarmEvent_ReachesSubscriberOnce()
    {
        var bus = new MessageBus();
        var received = new List<AlarmEvent>();
        bus.Subscribe<AlarmEvent>(received.Add);
        var message = Alarm();

        bus.Publish(message);

        Assert.HasCount(1, received);
        Assert.AreSame(message, received[0]);
    }

    [TestMethod]
    public void Publish_ThreeSubscribers_EachCalledOnce()
    {
        var bus = new MessageBus();
        var counts = new int[3];
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            bus.Subscribe<TelemetryRecord>(_ => counts[index]++);
        }

        bus.Publish(Telemetry());

        CollectionAssert.AreEqual(new[] { 1, 1, 1 }, counts);
    }

    [TestMethod]
    public void Publish_Twice_EachSubscriberCalledTwice()
    {
        var bus = new MessageBus();
        int count = 0;
        bus.Subscribe<TelemetryRecord>(_ => count++);

        bus.Publish(Telemetry());
        bus.Publish(Telemetry());

        Assert.AreEqual(2, count);
    }

    [TestMethod]
    public void Publish_CallsSubscribersInSubscribeOrder()
    {
        var bus = new MessageBus();
        var order = new List<int>();
        bus.Subscribe<TelemetryRecord>(_ => order.Add(1));
        bus.Subscribe<TelemetryRecord>(_ => order.Add(2));
        bus.Subscribe<TelemetryRecord>(_ => order.Add(3));

        bus.Publish(Telemetry());

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, order);
    }

    [TestMethod]
    public void Publish_OnlyReachesSubscribersOfThatType()
    {
        var bus = new MessageBus();
        int telemetry = 0, commands = 0, results = 0, alarms = 0;
        bus.Subscribe<TelemetryRecord>(_ => telemetry++);
        bus.Subscribe<ControlCommand>(_ => commands++);
        bus.Subscribe<CommandResult>(_ => results++);
        bus.Subscribe<AlarmEvent>(_ => alarms++);

        bus.Publish(Telemetry());

        Assert.AreEqual(1, telemetry);
        Assert.AreEqual(0, commands);
        Assert.AreEqual(0, results);
        Assert.AreEqual(0, alarms);
    }

    [TestMethod]
    public void Publish_WithNoSubscribers_DoesNothing()
    {
        var bus = new MessageBus();

        bus.Publish(Telemetry());
    }

    [TestMethod]
    public void Unsubscribe_StopsLaterMessages_OthersStillReceive()
    {
        var bus = new MessageBus();
        int removed = 0, kept = 0;
        var handle = bus.Subscribe<TelemetryRecord>(_ => removed++);
        bus.Subscribe<TelemetryRecord>(_ => kept++);
        bus.Publish(Telemetry());

        handle.Dispose();
        bus.Publish(Telemetry());

        Assert.AreEqual(1, removed);
        Assert.AreEqual(2, kept);
    }

    [TestMethod]
    public void Unsubscribe_Twice_DoesNothing()
    {
        var bus = new MessageBus();
        int count = 0;
        var handle = bus.Subscribe<TelemetryRecord>(_ => count++);

        handle.Dispose();
        handle.Dispose();
        bus.Publish(Telemetry());

        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void Subscribe_SameHandlerTwice_CalledTwiceUntilOneHandleDisposed()
    {
        var bus = new MessageBus();
        int count = 0;
        Action<TelemetryRecord> handler = _ => count++;
        var first = bus.Subscribe(handler);
        bus.Subscribe(handler);

        bus.Publish(Telemetry());
        first.Dispose();
        bus.Publish(Telemetry());

        Assert.AreEqual(3, count);
    }

    [TestMethod]
    public void Unsubscribe_InsideHandler_GetsNothingLater()
    {
        var bus = new MessageBus();
        int count = 0;
        IDisposable? handle = null;
        handle = bus.Subscribe<TelemetryRecord>(_ =>
        {
            count++;
            handle!.Dispose();
        });

        bus.Publish(Telemetry());
        bus.Publish(Telemetry());

        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public void Subscribe_InsideHandler_NewHandlerStartsNextPublication()
    {
        var bus = new MessageBus();
        int added = 0;
        bool subscribed = false;
        bus.Subscribe<TelemetryRecord>(_ =>
        {
            if (!subscribed)
            {
                subscribed = true;
                bus.Subscribe<TelemetryRecord>(_ => added++);
            }
        });

        bus.Publish(Telemetry());
        Assert.AreEqual(0, added);

        bus.Publish(Telemetry());
        Assert.AreEqual(1, added);
    }

    [TestMethod]
    public void Publish_InsideHandler_BothPublicationsDeliveredOnceInOrder()
    {
        var bus = new MessageBus();
        var log = new List<string>();
        bus.Subscribe<AlarmEvent>(_ =>
        {
            log.Add("alarm-1");
            bus.Publish(Telemetry());
        });
        bus.Subscribe<AlarmEvent>(_ => log.Add("alarm-2"));
        bus.Subscribe<TelemetryRecord>(_ => log.Add("telemetry"));

        bus.Publish(Alarm());

        CollectionAssert.AreEqual(new[] { "alarm-1", "telemetry", "alarm-2" }, log);
    }

    [TestMethod]
    public void Publish_HandlerThrows_OthersStillCalledAndAggregateExceptionThrown()
    {
        var bus = new MessageBus();
        int after = 0;
        bus.Subscribe<TelemetryRecord>(_ => throw new InvalidOperationException("boom"));
        bus.Subscribe<TelemetryRecord>(_ => after++);

        var error = Assert.Throws<AggregateException>(() => bus.Publish(Telemetry()));

        Assert.AreEqual(1, after);
        Assert.HasCount(1, error.InnerExceptions);
        Assert.IsInstanceOfType<InvalidOperationException>(error.InnerExceptions[0]);
    }

    [TestMethod]
    public void TwoModulesGivenSameBus_MessageFromOneReachesTheOther()
    {
        var bus = new MessageBus();
        var sender = new FakeModule(bus);
        var listener = new FakeModule(bus);

        sender.Send(Telemetry());

        Assert.HasCount(1, listener.Received);
    }

    [TestMethod]
    public void Publish_FromSeveralThreads_NoLostOrDoubledDeliveries()
    {
        var bus = new MessageBus();
        int count = 0;
        bus.Subscribe<TelemetryRecord>(_ => Interlocked.Increment(ref count));
        const int threads = 8, perThread = 500;

        Parallel.For(0, threads, _ =>
        {
            for (int i = 0; i < perThread; i++)
            {
                bus.Publish(Telemetry());
            }
        });

        Assert.AreEqual(threads * perThread, count);
    }

    [TestMethod]
    public void SubscribeAndUnsubscribe_WhilePublishing_DoesNotBreakDelivery()
    {
        var bus = new MessageBus();
        int stable = 0;
        bus.Subscribe<TelemetryRecord>(_ => Interlocked.Increment(ref stable));
        const int publishes = 2000;

        Parallel.Invoke(
            () =>
            {
                for (int i = 0; i < publishes; i++)
                {
                    bus.Publish(Telemetry());
                }
            },
            () =>
            {
                for (int i = 0; i < publishes; i++)
                {
                    bus.Subscribe<TelemetryRecord>(_ => { }).Dispose();
                }
            });

        Assert.AreEqual(publishes, stable);
    }

    [TestMethod]
    public void NullMessageOrHandler_ThrowsArgumentNullException()
    {
        var bus = new MessageBus();

        Assert.Throws<ArgumentNullException>(() => bus.Publish<TelemetryRecord>(null!));
        Assert.Throws<ArgumentNullException>(() => bus.Subscribe<TelemetryRecord>(null!));
    }

    [TestMethod]
    public void DisposedBus_PublishOrSubscribe_ThrowsObjectDisposedException()
    {
        var bus = new MessageBus();
        bus.Subscribe<TelemetryRecord>(_ => { });
        bus.Dispose();

        Assert.Throws<ObjectDisposedException>(() => bus.Publish(Telemetry()));
        Assert.Throws<ObjectDisposedException>(() => bus.Subscribe<TelemetryRecord>(_ => { }));
    }

    [TestMethod]
    public void DisposedBus_DisposingOldHandle_DoesNotThrow()
    {
        var bus = new MessageBus();
        var handle = bus.Subscribe<TelemetryRecord>(_ => { });
        bus.Dispose();

        handle.Dispose();
    }

    [TestMethod]
    public void Dispose_WaitsForDeliveryInProgress()
    {
        var bus = new MessageBus();
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        bus.Subscribe<AlarmEvent>(_ =>
        {
            started.Set();
            release.Wait();
        });
        var publishing = Task.Run(() => bus.Publish(Alarm()));
        Assert.IsTrue(started.Wait(5000));

        var disposing = Task.Run(bus.Dispose);

        Assert.IsFalse(disposing.Wait(200), "Dispose returned while a delivery was still running.");
        release.Set();
        Assert.IsTrue(Task.WhenAll(publishing, disposing).Wait(5000));
    }

    [TestMethod]
    public void Dispose_InProgressDeliveryCanStillPublish_NewPublicationsRejected()
    {
        var bus = new MessageBus();
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int telemetry = 0;
        bus.Subscribe<TelemetryRecord>(_ => telemetry++);
        bus.Subscribe<AlarmEvent>(_ =>
        {
            started.Set();
            release.Wait();
            bus.Publish(Telemetry());
        });
        var publishing = Task.Run(() => bus.Publish(Alarm()));
        Assert.IsTrue(started.Wait(5000));
        var disposing = Task.Run(bus.Dispose);

        // Once the bus is closing, a publication from outside the delivery is refused.
        bool closing = SpinWait.SpinUntil(() =>
        {
            try
            {
                bus.Publish(Command());
                return false;
            }
            catch (ObjectDisposedException)
            {
                return true;
            }
        }, 5000);
        Assert.IsTrue(closing);
        release.Set();

        Assert.IsTrue(Task.WhenAll(publishing, disposing).Wait(5000));
        Assert.AreEqual(1, telemetry);
    }

    [TestMethod]
    public void Dispose_FromInsideHandler_DoesNotDeadlock()
    {
        var bus = new MessageBus();
        bus.Subscribe<TelemetryRecord>(_ => bus.Dispose());

        var publishing = Task.Run(() => bus.Publish(Telemetry()));

        Assert.IsTrue(publishing.Wait(5000));
        Assert.Throws<ObjectDisposedException>(() => bus.Publish(Telemetry()));
    }

    [TestMethod]
    public void Dispose_FromInsideHandler_LaterHandlersCanStillPublishToSubscribers()
    {
        var bus = new MessageBus();
        var command = Command();
        var results = new List<CommandResult>();
        bus.Subscribe<CommandResult>(results.Add);
        bus.Subscribe<TelemetryRecord>(_ => bus.Dispose());
        bus.Subscribe<TelemetryRecord>(_ => bus.Publish(Result(command)));

        bus.Publish(Telemetry());

        Assert.HasCount(1, results);
        Assert.AreEqual(command.CommandId, results[0].CommandId);
        Assert.Throws<ObjectDisposedException>(() => bus.Publish(Telemetry()));
    }

    [TestMethod]
    public void DeliveringOnOneBus_DoesNotLetPublishToAnotherDisposedBusThrough()
    {
        var active = new MessageBus();
        var disposed = new MessageBus();
        disposed.Dispose();
        active.Subscribe<TelemetryRecord>(_ => disposed.Publish(Telemetry()));

        var error = Assert.Throws<AggregateException>(() => active.Publish(Telemetry()));

        Assert.IsInstanceOfType<ObjectDisposedException>(error.InnerExceptions[0]);
    }

    private sealed class FakeModule
    {
        private readonly IMessageBus _bus;

        public FakeModule(IMessageBus bus)
        {
            _bus = bus;
            _bus.Subscribe<TelemetryRecord>(Received.Add);
        }

        public List<TelemetryRecord> Received { get; } = new();

        public void Send(TelemetryRecord message) => _bus.Publish(message);
    }
}
