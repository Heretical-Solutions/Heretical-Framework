using System.Numerics;

namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Reverb zone definition for environmental audio.
	/// </summary>
	public interface IReverbZone
	{
		/// <summary>Reverb type (e.g., EFX Reverb).</summary>
		EffectType EffectType { get; set; }

		/// <summary>Room size.</summary>
		float Size { get; set; }

		/// <summary>Dampening.</summary>
		float Dampening { get; set; }

		/// <summary>Decay time.</summary>
		float Decay { get; set; }
	}

	/// <summary>
	/// Acoustic space definition (geometric acoustics).
	/// </summary>
	public interface IAcousticSpace
	{
		/// <summary>Unique identifier of the acoustic space.</summary>
		string Id { get; }

		/// <summary>Underlying mesh geometry data.</summary>
		MeshGeometry Geometry { get; }

		/// <summary>Whether the space is 3D.</summary>
		bool Is3D { get; }
	}

	/// <summary>
	/// Reverb settings provided to a driver when creating a reverb zone.
	/// </summary>
	public struct ReverbSettings
	{
		/// <summary>Room size.</summary>
		public float Size;

		/// <summary>Dampening factor.</summary>
		public float Dampening;

		/// <summary>Decay time.</summary>
		public float Decay;

		/// <summary>Pre-delay in milliseconds.</summary>
		public int PreDelay;
	}

	/// <summary>
	/// Mesh geometry for reverb zones and occlusion (driver-agnostic DTO).
	/// </summary>
	public struct MeshGeometry
	{
		/// <summary>Vertex buffer.</summary>
		public Vector3[] Vertices;

		/// <summary>Triangle indices (groups of three).</summary>
		public int[] Triangles;

		/// <summary>Optional explicit index buffer if Triangles is not used.</summary>
		public int[] Indices;
	}
}
