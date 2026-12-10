using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Read-only view over the live particle buffer. Spans are valid only until the
	/// next Tick on the source instance. Accessors throw if the corresponding field
	/// is not active in the layout (pay-for-what-you-use).
	/// </summary>
	public interface IParticleBufferView
	{
		/// <summary>Number of alive particles.</summary>
		int AliveCount { get; }

		/// <summary>The layout describing which fields are active.</summary>
		ParticleLayout Layout { get; }

		/// <summary>Whether a field is active.</summary>
		bool HasField(ParticleField field);

		/// <summary>Positions, if the Position field is active.</summary>
		ReadOnlySpan<Vector3> Positions { get; }

		/// <summary>Colors, if the Color field is active.</summary>
		ReadOnlySpan<Vector4> Colors { get; }

		/// <summary>Sizes, if the Size field is active.</summary>
		ReadOnlySpan<float> Sizes { get; }

		/// <summary>Rotations, if the Rotation field is active.</summary>
		ReadOnlySpan<float> Rotations { get; }
	}
}
