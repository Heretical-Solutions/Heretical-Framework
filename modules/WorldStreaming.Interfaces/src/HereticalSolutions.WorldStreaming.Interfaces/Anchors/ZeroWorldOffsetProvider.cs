using System.Numerics;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Identity world-offset provider: streaming space == global space.
	/// Ships as the default; the FloatingOrigin module replaces it with a
	/// real rebase adapter.
	/// </summary>
	public sealed class ZeroWorldOffsetProvider : IWorldOffsetProvider
	{
		/// <summary>Always <see cref="Vector3.Zero"/>.</summary>
		public Vector3 CurrentOffset => Vector3.Zero;

		/// <summary>Never raised.</summary>
		public event System.Action<Vector3> OffsetChanged
		{
			add { }
			remove { }
		}
	}
}
