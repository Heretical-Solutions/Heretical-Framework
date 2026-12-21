using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Snapshot implementation — captures bus volumes and RTPC values; restores
	/// (optionally linearly blended over a duration, ticked by the board Update).
	/// </summary>
	public class Snapshot : ISnapshot
	{
		private readonly ControlBoard board;

		// in-progress blend state
		private Dictionary<string, float> blendFromBus;
		private Dictionary<string, float> blendFromRtpc;
		private Dictionary<string, float> blendToBus;
		private Dictionary<string, float> blendToRtpc;
		private float blendElapsed;
		private float blendDuration;
		private bool blending;

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public Dictionary<string, float> BusValues { get; } = new Dictionary<string, float>();

		/// <inheritdoc/>
		public Dictionary<string, float> RtpcValues { get; } = new Dictionary<string, float>();

		/// <inheritdoc/>
		public event EventHandler<ISnapshot> Restored;

		/// <summary>Creates the snapshot.</summary>
		public Snapshot(ControlBoard board, string name)
		{
			this.board = board;
			Name = name;
		}

		/// <inheritdoc/>
		public void Capture(IControlBoard board)
		{
			BusValues.Clear();
			foreach (var bus in board.Buses)
				BusValues[bus.Name] = bus.Volume;

			RtpcValues.Clear();
			foreach (var rtpc in board.Rtpcs)
				RtpcValues[rtpc.Name] = rtpc.Value;
		}

		/// <inheritdoc/>
		public void Restore(IControlBoard board, float blendDuration = 0f, SnapshotBlend blend = SnapshotBlend.None)
		{
			if (blendDuration > 0f && blend == SnapshotBlend.Linear)
			{
				// Capture current values as blend-from
				blendFromBus = new Dictionary<string, float>();
				foreach (var kv in BusValues)
				{
					var bus = board.GetBus(kv.Key);
					if (bus != null)
						blendFromBus[kv.Key] = bus.Volume;
				}
				blendFromRtpc = new Dictionary<string, float>();
				foreach (var kv in RtpcValues)
				{
					var rtpc = board.GetRtpc(kv.Key);
					if (rtpc != null)
						blendFromRtpc[kv.Key] = rtpc.Value;
				}
				blendToBus = BusValues;
				blendToRtpc = RtpcValues;
				blendElapsed = 0f;
				this.blendDuration = blendDuration;
				blending = true;
			}
			else
			{
				ApplyNow(board);
			}
			Restored?.Invoke(this, this);
		}

		private void ApplyNow(IControlBoard target)
		{
			foreach (var kv in BusValues)
			{
				var bus = target.GetBus(kv.Key);
				if (bus != null)
					bus.Volume = kv.Value;
			}
			foreach (var kv in RtpcValues)
			{
				var rtpc = target.GetRtpc(kv.Key);
				if (rtpc != null)
					rtpc.Value = kv.Value;
			}
		}

		/// <summary>Ticked by the owning board each Update when blending.</summary>
		internal void Tick(float deltaTime)
		{
			if (!blending) return;

			blendElapsed += deltaTime;
			float t = blendDuration > 0f ? Math.Clamp(blendElapsed / blendDuration, 0f, 1f) : 1f;

			foreach (var kv in blendToBus)
			{
				if (blendFromBus.TryGetValue(kv.Key, out float from))
				{
					var bus = board.GetBus(kv.Key);
					if (bus != null)
						bus.Volume = from + (kv.Value - from) * t;
				}
			}

			foreach (var kv in blendToRtpc)
			{
				if (blendFromRtpc.TryGetValue(kv.Key, out float from))
				{
					var rtpc = board.GetRtpc(kv.Key);
					if (rtpc != null)
						rtpc.Value = from + (kv.Value - from) * t;
				}
			}

			if (t >= 1f)
				blending = false;
		}

		internal bool IsBlending => blending;

		/// <inheritdoc/>
		public void Dispose()
		{
			blending = false;
		}
	}
}
