using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Builds the draw order for alive particles per the renderer's sort mode.
	/// Fills <c>indices</c> with a permutation of [0, count). Allocation-free: the
	/// scratch arrays are owned by the caller and reused every frame.
	/// </summary>
	public static class ParticleSortOrder
	{
		/// <summary>
		/// Fill <paramref name="indices"/> with the draw order for <paramref name="count"/>
		/// alive particles. <paramref name="keys"/> is scratch of the same length.
		/// </summary>
		public static void BuildOrder(
			ParticlePool pool,
			int count,
			ParticleSortMode mode,
			in ParticleRenderContext ctx,
			int[] indices,
			float[] keys)
		{
			for (int i = 0; i < count; i++)
				indices[i] = i;

			switch (mode)
			{
				case ParticleSortMode.None:
					return;

				case ParticleSortMode.ByDepth:
					// Far-to-near: ascending sort of NEGATIVE distance squared.
					for (int i = 0; i < count; i++)
					{
						Vector3 p = pool.GetVector3(i, ParticleFields.Position);
						float d = Vector3.DistanceSquared(p, ctx.CameraPosition);
						keys[i] = -d;
					}
					Array.Sort(keys, indices, 0, count);
					return;

				case ParticleSortMode.OldestInFront:
					// Oldest first: ascending sort of NEGATIVE age.
					for (int i = 0; i < count; i++)
						keys[i] = -pool.GetScalar(i, ParticleFields.Age);
					Array.Sort(keys, indices, 0, count);
					return;

				case ParticleSortMode.YoungestInFront:
					for (int i = 0; i < count; i++)
						keys[i] = pool.GetScalar(i, ParticleFields.Age);
					Array.Sort(keys, indices, 0, count);
					return;
			}
		}
	}
}
