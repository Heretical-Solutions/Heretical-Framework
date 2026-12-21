using System;
using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Fixed-position streaming anchor with settable radii.
	/// </summary>
	public class PositionStreamingAnchor : IStreamingAnchor
	{
		private Vector3 position;
		private IStreamingVolume volume;
		private float loadRadius;
		private float unloadRadius;

		public PositionStreamingAnchor(
			int id,
			Vector3 position,
			IStreamingVolume volume,
			float loadRadius,
			float unloadRadius)
		{
			if (unloadRadius < loadRadius)
				throw new ArgumentException(
					$"[PositionStreamingAnchor] UnloadRadius ({unloadRadius}) must be >= LoadRadius ({loadRadius})",
					nameof(unloadRadius));

			Id = id;
			this.position = position;
			this.volume = volume;
			this.loadRadius = loadRadius;
			this.unloadRadius = unloadRadius;
		}

		/// <inheritdoc/>
		public int Id { get; }

		/// <inheritdoc/>
		public Vector3 Position
		{
			get => position;
			set => position = value;
		}

		/// <inheritdoc/>
		public IStreamingVolume Volume
		{
			get => volume;
			set => volume = value;
		}

		/// <inheritdoc/>
		public float LoadRadius
		{
			get => loadRadius;
			set
			{
				if (unloadRadius < value)
					throw new ArgumentException(
						$"[PositionStreamingAnchor] LoadRadius ({value}) exceeds UnloadRadius ({unloadRadius})",
						nameof(value));

				loadRadius = value;
			}
		}

		/// <inheritdoc/>
		public float UnloadRadius
		{
			get => unloadRadius;
			set
			{
				if (value < loadRadius)
					throw new ArgumentException(
						$"[PositionStreamingAnchor] UnloadRadius ({value}) must be >= LoadRadius ({loadRadius})",
						nameof(value));

				unloadRadius = value;
			}
		}
	}
}
