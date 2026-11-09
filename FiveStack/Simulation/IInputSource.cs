namespace FiveStack.Simulation;

public interface IInputSource : IDisposable
{
    InputSample ReadNext(string deviceId);
    void Reset();
}
