namespace FiveStack.Messaging;

public interface IMessageBus
{
    // Calls every active handler subscribed to the message's type, once each.
    void Publish<T>(T message) where T : Message;

    // Disposing the returned handle removes the subscription.
    IDisposable Subscribe<T>(Action<T> handler) where T : Message;
}
