
namespace LabDoorProject
{
	public class LabDoor : ILabDoor
	{
		public string DoorId { get; }

		private DoorHealth health;
		private LockState lockState;

		public LabDoor(string doorId)
		{
			DoorId = doorId;
			health = DoorHealth.Online;
			lockState = LockState.Unlocked;
		}

		public DoorHealth GetHealth()
		{
			return health;
		}

		public LockState GetLockState()
		{
			return health == DoorHealth.Online
				? lockState
				: LockState.Unknown;
		}

		public DoorStatus GetStatus()
		{
			return new DoorStatus
			{
				DoorId = DoorId,
				Health = health,
				LockState = GetLockState()
			};
		}

		public CommandStatus Lock()
		{
			if (health != DoorHealth.Online)
				return CommandStatus.DeviceUnavailable;

			if (lockState == LockState.Unknown)
				return CommandStatus.InvalidState;

			lockState = LockState.Locked;
			return CommandStatus.Success;
		}

		public CommandStatus Unlock()
		{
			if (health != DoorHealth.Online)
				return CommandStatus.DeviceUnavailable;

			if (lockState == LockState.Unknown)
				return CommandStatus.InvalidState;

			lockState = LockState.Unlocked;
			return CommandStatus.Success;
		}

		// Methods for simulated device testing
		public void SetHealth(DoorHealth newHealth)
		{
			health = newHealth;
		}

		public void SetLockState(LockState newState)
		{
			lockState = newState;
		}
	}
}
