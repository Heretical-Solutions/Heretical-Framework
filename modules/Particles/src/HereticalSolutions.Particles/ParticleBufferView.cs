using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Read-only view over the live pool, exposed to hosts. Resolves the well-known
	/// fields to typed spans where active; all spans are valid only until the next Tick.
	/// </summary>
	public sealed class ParticleBufferView : IParticleBufferView
	{
		private readonly ParticlePool pool;

		public ParticleBufferView(ParticlePool pool)
		{
			this.pool = pool;
		}

		public int AliveCount
		{
			get { return pool.AliveCount; }
		}

		public ParticleLayout Layout
		{
			get { return pool.Layout; }
		}

		public bool HasField(ParticleField field)
		{
			return pool.HasField(field);
		}

		// The typed span accessors use unsafe pointer→span conversion over the pool block.
		// They throw if the field is inactive (pay-for-what-you-use, honest contract).

		public unsafe System.ReadOnlySpan<Vector3> Positions
		{
			get
			{
				int offset = pool.Layout.OffsetOf(ParticleFields.Position.Id);
				return new System.ReadOnlySpan<Vector3>(
					(byte*)pool.BasePointer + offset,
					pool.AliveCount);
			}
		}

		public unsafe System.ReadOnlySpan<Vector4> Colors
		{
			get
			{
				int offset = pool.Layout.OffsetOf(ParticleFields.Color.Id);
				return new System.ReadOnlySpan<Vector4>(
					(byte*)pool.BasePointer + offset,
					pool.AliveCount);
			}
		}

		public unsafe System.ReadOnlySpan<float> Sizes
		{
			get
			{
				int offset = pool.Layout.OffsetOf(ParticleFields.Size.Id);
				return new System.ReadOnlySpan<float>(
					(byte*)pool.BasePointer + offset,
					pool.AliveCount);
			}
		}

		public unsafe System.ReadOnlySpan<float> Rotations
		{
			get
			{
				int offset = pool.Layout.OffsetOf(ParticleFields.Rotation.Id);
				return new System.ReadOnlySpan<float>(
					(byte*)pool.BasePointer + offset,
					pool.AliveCount);
			}
		}
	}
}
