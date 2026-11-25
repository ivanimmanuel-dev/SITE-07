namespace FiveStack.Logging;

/// <summary>Called only by DataLogger's serialized background worker.</summary>
public interface IMessageStore : IDisposable
{
    void Initialize();
    void Write(ReceivedMessage message);
}
