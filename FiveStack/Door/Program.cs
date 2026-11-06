
using System;
using FiveStack.Door;

class Program
{
    static int passed = 0;
    static int failed = 0;

    static void Test(string name, bool condition)
    {
        if (condition)
        {
            Console.WriteLine($"PASS: {name}");
            passed++;
        }
        else
        {
            Console.WriteLine($"FAIL: {name}");
            failed++;
        }
    }

    static void Main()
    {
        LabDoor door = new LabDoor("LAB-001");

        // T01: Lock an unlocked door
        Test("T01 - Lock unlocked door",
            door.Lock() == CommandStatus.Success &&
            door.GetLockState() == LockState.Locked);

        // T02: Unlock a locked door
        Test("T02 - Unlock locked door",
            door.Unlock() == CommandStatus.Success &&
            door.GetLockState() == LockState.Unlocked);

        // T03: Lock an already locked door
        door.Lock();
        Test("T03 - Lock already locked door",
            door.Lock() == CommandStatus.Success &&
            door.GetLockState() == LockState.Locked);

        // T04: Unlock an already unlocked door
        door.Unlock();
        Test("T04 - Unlock already unlocked door",
            door.Unlock() == CommandStatus.Success &&
            door.GetLockState() == LockState.Unlocked);

        // T05: Command sent while device is offline
        door.SetHealth(DoorHealth.Offline);
        Test("T05 - Offline command rejected",
            door.Lock() == CommandStatus.DeviceUnavailable);

        // T06: Unknown lock state
        door.SetHealth(DoorHealth.Online);
        door.SetLockState(LockState.Unknown);
        Test("T06 - Invalid state rejected",
            door.Lock() == CommandStatus.InvalidState);

        // T07: Door health reading
        door.SetHealth(DoorHealth.Online);
        Test("T07 - Health monitoring",
            door.GetHealth() == DoorHealth.Online);

        // T08: Device reports an error
        door.SetHealth(DoorHealth.Error);
        Test("T08 - Device failure",
            door.Unlock() == CommandStatus.DeviceUnavailable &&
            door.GetHealth() == DoorHealth.Error);

        Console.WriteLine();
        Console.WriteLine($"Passed: {passed}");
        Console.WriteLine($"Failed: {failed}");
    }
}
