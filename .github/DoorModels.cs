
namespace LabDoorProject
{
	public enum DoorHealth
	{
		Online,
		Offline,
		Error
	}

	public enum LockState
	{
		Locked,
		Unlocked,
		Unknown
	}

	public enum CommandStatus
	{
		Success,
		Failed,
		DeviceUnavailable,
		InvalidState
	}

	public class DoorStatus
	{
		public string DoorId { get; set; } = "";
		public DoorHealth Health { get; set; }
		public LockState LockState { get; set; }
	}
}
