
namespace LabDoorProject
{
    public interface ILabDoor
    {
        string DoorId { get; }

        DoorHealth GetHealth();

        LockState GetLockState();

        DoorStatus GetStatus();

        CommandStatus Lock();

        CommandStatus Unlock();
    }
}
