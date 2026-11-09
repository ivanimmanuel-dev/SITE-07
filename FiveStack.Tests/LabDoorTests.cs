using FiveStack.Door;

namespace FiveStack.Tests;

[TestClass]
public sealed class LabDoorTests
{
    [TestMethod]
    public void LockUnlockedDoor_ReportsLocked()
    {
        var door = new LabDoor("LAB-001");
        Assert.AreEqual(CommandStatus.Success, door.Lock());
        Assert.AreEqual(LockState.Locked, door.GetLockState());
    }

    [TestMethod]
    public void UnlockLockedDoor_ReportsUnlocked()
    {
        var door = new LabDoor("LAB-001");
        door.Lock();
        Assert.AreEqual(CommandStatus.Success, door.Unlock());
        Assert.AreEqual(LockState.Unlocked, door.GetLockState());
    }

    [TestMethod]
    public void LockAlreadyLockedDoor_IsAccepted()
    {
        var door = new LabDoor("LAB-001");
        door.Lock();
        Assert.AreEqual(CommandStatus.Success, door.Lock());
        Assert.AreEqual(LockState.Locked, door.GetLockState());
    }

    [TestMethod]
    public void UnlockAlreadyUnlockedDoor_IsAccepted()
    {
        var door = new LabDoor("LAB-001");
        Assert.AreEqual(CommandStatus.Success, door.Unlock());
        Assert.AreEqual(LockState.Unlocked, door.GetLockState());
    }

    [TestMethod]
    public void OfflineDoor_RejectsLock()
    {
        var door = new LabDoor("LAB-001");
        door.SetHealth(DoorHealth.Offline);
        Assert.AreEqual(CommandStatus.DeviceUnavailable, door.Lock());
        Assert.AreEqual(LockState.Unknown, door.GetLockState());
    }

    [TestMethod]
    public void UnknownLockState_RejectsLock()
    {
        var door = new LabDoor("LAB-001");
        door.SetLockState(LockState.Unknown);
        Assert.AreEqual(CommandStatus.InvalidState, door.Lock());
        Assert.AreEqual(LockState.Unknown, door.GetLockState());
    }

    [TestMethod]
    public void OnlineDoor_ReportsHealth()
    {
        var door = new LabDoor("LAB-001");
        door.SetHealth(DoorHealth.Online);
        Assert.AreEqual(DoorHealth.Online, door.GetHealth());
    }

    [TestMethod]
    public void FaultedDoor_RejectsUnlock()
    {
        var door = new LabDoor("LAB-001");
        door.SetHealth(DoorHealth.Error);
        Assert.AreEqual(CommandStatus.DeviceUnavailable, door.Unlock());
        Assert.AreEqual(DoorHealth.Error, door.GetHealth());
    }
}
