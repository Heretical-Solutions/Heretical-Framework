using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Volumes;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Anchor that aggregates several child anchors: the position is the
	/// centroid of the children, the interest volume the union of theirs,
	/// and the radii the per-child maxima. Used for split-screen or
	/// party-follow scenarios where one logical interest covers several
	/// physical viewpoints.
	/// </summary>
	public sealed class CompositeStreamingAnchor : IStreamingAnchor
	{
		private readonly List<IStreamingAnchor> children = new List<IStreamingAnchor>();

		private IStreamingVolume volumeOverride;

		public CompositeStreamingAnchor(int id, IEnumerable<IStreamingAnchor> children = null)
		{
			Id = id;

			if (children != null)
				this.children.AddRange(children);
		}

		/// <inheritdoc/>
		public int Id { get; }

		/// <summary>Child anchors (mutable).</summary>
		public List<IStreamingAnchor> Children => children;

		/// <summary>
		/// Optional volume override; when set it replaces the computed union
		/// of child volumes.
		/// </summary>
		public IStreamingVolume VolumeOverride
		{
			get => volumeOverride;
			set => volumeOverride = value;
		}

		/// <inheritdoc/>
		public Vector3 Position
		{
			get
			{
				if (children.Count == 0)
					return Vector3.Zero;

				Vector3 sum = Vector3.Zero;

				for (int i = 0; i < children.Count; i++)
					sum += children[i].Position;

				return sum / children.Count;
			}
		}

		/// <inheritdoc/>
		public IStreamingVolume Volume
		{
			get
			{
				if (volumeOverride != null)
					return volumeOverride;

				if (children.Count == 0)
					return null;

				if (children.Count == 1)
					return children[0].Volume;

				var volumes = new List<IStreamingVolume>(children.Count);

				for (int i = 0; i < children.Count; i++)
				{
					IStreamingVolume childVolume = children[i].Volume;

					if (childVolume != null)
						volumes.Add(childVolume);
				}

				if (volumes.Count == 0)
					return null;

				return new CompositeStreamingVolume(volumes, ECompositeOperation.Union);
			}
		}

		/// <inheritdoc/>
		public float LoadRadius
		{
			get
			{
				float result = 0f;

				for (int i = 0; i < children.Count; i++)
					if (children[i].LoadRadius > result)
						result = children[i].LoadRadius;

				return result;
			}
		}

		/// <inheritdoc/>
		public float UnloadRadius
		{
			get
			{
				float result = 0f;

				for (int i = 0; i < children.Count; i++)
					if (children[i].UnloadRadius > result)
						result = children[i].UnloadRadius;

				return result;
			}
		}
	}
}
