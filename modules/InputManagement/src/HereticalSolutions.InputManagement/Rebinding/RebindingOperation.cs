using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The "press anything to bind" listen operation. The manager runs it
	/// during the update loop: it watches drained source values for the next
	/// actuation matching its class filter, captures the winning source path,
	/// then completes. UI-agnostic — a remap UI drives it and reads the
	/// result. Dispose or <see cref="Cancel"/> to abort.
	/// </summary>
	public sealed class RebindingOperation
		: IRebindingOperation
	{
		private readonly DeviceRegistry deviceRegistry;

		private readonly EDeviceClass classFilter;

		private readonly float timeoutSeconds;

		private readonly double startTime;

		private bool isActive;

		private bool hasResult;

		private string capturedSourcePath;

		// Actuation threshold for "did the user touch this source".

		private const float ACTUATION_THRESHOLD = 0.5f;

		public RebindingOperation(
			DeviceRegistry deviceRegistry,
			EDeviceClass classFilter,
			float timeoutSeconds,
			double startTime)
		{
			this.deviceRegistry = deviceRegistry;

			this.classFilter = classFilter;

			this.timeoutSeconds = timeoutSeconds;

			this.startTime = startTime;

			isActive = true;

			hasResult = false;

			capturedSourcePath = null;
		}

		/// <inheritdoc/>
		public bool IsActive => isActive;

		/// <inheritdoc/>
		public bool HasResult => hasResult;

		/// <inheritdoc/>
		public string CapturedSourcePath => capturedSourcePath;

		/// <inheritdoc/>
		public event Action<IRebindingOperation> Completed;

		/// <inheritdoc/>
		public event Action<IRebindingOperation> Canceled;

		/// <inheritdoc/>
		public void Cancel()
		{
			if (!isActive)
			{
				return;
			}

			isActive = false;

			Canceled?.Invoke(this);
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Cancel();
		}

		/// <summary>
		/// Advances the operation one tick. Called by the manager after the
		/// event drain, before action evaluation. Returns false when the
		/// operation finished (completed, timed out, or canceled) and should
		/// be dropped from the manager's list.
		/// </summary>
		internal bool Tick(double currentTime)
		{
			if (!isActive)
			{
				return false;
			}

			// Timeout.

			if (timeoutSeconds > 0f
				&& (currentTime - startTime) >= timeoutSeconds)
			{
				Cancel();

				return false;
			}

			// Scan devices in the class filter for a fresh actuation.

			var devices = deviceRegistry.Devices;

			for (int d = 0; d < devices.Count; d++)
			{
				var device = devices[d];

				if (!device.IsConnected)
				{
					continue;
				}

				if ((device.Class & classFilter) == 0)
				{
					continue;
				}

				if (!(device is InputDeviceState state))
				{
					continue;
				}

				int sourceCount = state.SourceCount;

				for (int s = 0; s < sourceCount; s++)
				{
					var current = state.ReadSource(s);

					if (!current.IsActuated(ACTUATION_THRESHOLD))
					{
						continue;
					}

					var previous = state.ReadPreviousSource(s);

					// Rising edge only — ignore sources already held when the
					// operation started (e.g. the confirm key that opened the
					// remap dialog).

					if (previous.IsActuated(ACTUATION_THRESHOLD))
					{
						continue;
					}

					// Capture.

					capturedSourcePath = BuildPath(
						device,
						state.GetSourceId(s));

					hasResult = true;

					isActive = false;

					Completed?.Invoke(this);

					return false;
				}
			}

			return true;
		}

		private static string BuildPath(
			IInputDevice device,
			string sourceId)
		{
			// Class-scope gamepad/sensor paths so a binding follows any pad;
			// keyboard/mouse/touch stay unscoped (there is effectively one).

			switch (device.Class)
			{
				case EDeviceClass.Gamepad:
					return "gamepad:" + sourceId;

				case EDeviceClass.Sensor:
					return "sensor:" + sourceId;

				default:
					return sourceId;
			}
		}
	}
}
