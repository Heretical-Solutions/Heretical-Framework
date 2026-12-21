using System;
using System.Collections.Generic;

namespace HereticalSolutions.Audio.ControlBoard
{
	/// <summary>
	/// Bus implementation. Hierarchy product computed via the owning board,
	/// which coordinates solo state centrally across the board.
	/// </summary>
	public class Bus : IBus
	{
		private readonly ControlBoard board;
		private readonly List<IBus> children = new List<IBus>();

		private float volume = 1f;
		private bool muted = false;
		private bool soloed = false;

		/// <inheritdoc/>
		public Guid Id { get; } = Guid.NewGuid();

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public IBus Parent { get; }

		/// <inheritdoc/>
		public IReadOnlyList<IBus> Children => children;

		/// <inheritdoc/>
		public float Volume
		{
			get => volume;
			set
			{
				float clamped = Math.Clamp(value, 0f, 1f);
				if (Math.Abs(clamped - volume) < float.Epsilon) return;
				volume = clamped;
				VolumeChanged?.Invoke(this, new BusValueChangedEventArgs(this));
			}
		}

		/// <inheritdoc/>
		public bool IsMuted
		{
			get => muted;
			set
			{
				if (muted == value) return;
				muted = value;
				VolumeChanged?.Invoke(this, new BusValueChangedEventArgs(this));
			}
		}

		/// <inheritdoc/>
		public bool IsSoloed
		{
			get => soloed;
			set
			{
				if (soloed == value) return;
				soloed = value;
				board?.NotifySoloChanged(this);
				VolumeChanged?.Invoke(this, new BusValueChangedEventArgs(this));
			}
		}

		/// <inheritdoc/>
		public float EffectiveVolume
		{
			get
			{
				if (muted) return 0f;
				if (board != null && board.AnySoloed && !SelfOrAncestorSoloed())
					return 0f;

				float v = volume;
				var parent = Parent;
				while (parent != null)
				{
					if (parent.IsMuted) return 0f;
					v *= parent.Volume;
					parent = parent.Parent;
				}
				return v;
			}
		}

		private bool SelfOrAncestorSoloed()
		{
			IBus node = this;
			while (node != null)
			{
				if (node.IsSoloed) return true;
				node = node.Parent;
			}
			return false;
		}

		/// <inheritdoc/>
		public event EventHandler<BusValueChangedEventArgs> VolumeChanged;

		internal Bus(ControlBoard board, string name, IBus parent)
		{
			this.board = board;
			Name = name;
			Parent = parent;
			(parent as Bus)?.children.Add(this);
		}

		internal void Detach()
		{
			(Parent as Bus)?.children.Remove(this);
		}

		/// <inheritdoc/>
		public void Dispose() => Detach();
	}

	/// <summary>Master bus (root).</summary>
	public class MasterBus : Bus, IMasterBus
	{
		internal MasterBus(ControlBoard board, string name)
			: base(board, name, null)
		{
		}
	}
}
