using System.Numerics;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// Destination for sampled animation values. Implementations write the
	/// evaluated channel values wherever the host keeps its pose state
	/// (e.g. a transform hierarchy) and report their current values back
	/// to the sampler so weighted sampling can blend toward them.
	/// </summary>
	/// <remarks>
	/// <b>Weighted sampling contract:</b> when
	/// <c>ClipSampler.Sample</c> is called with a weight &lt; 1, the
	/// written value is lerped/slerped FROM the value reported by the
	/// corresponding <c>TryGet</c> getter. A getter that returns
	/// <c>false</c> (the sink does not currently track that value) causes
	/// the full, unweighted value to be written instead.
	/// </remarks>
	public interface IClipOutputSink
	{
		/// <summary>Writes the target's local position.</summary>
		void SetLocalPosition(string targetId, in Vector3 value);

		/// <summary>Writes the target's local rotation.</summary>
		void SetLocalRotation(string targetId, in Quaternion value);

		/// <summary>Writes the target's local scale.</summary>
		void SetLocalScale(string targetId, in Vector3 value);

		/// <summary>Writes a custom scalar property of the target.</summary>
		void SetCustomFloat(string targetId, string property, float value);

		/// <summary>Writes a custom vector property of the target.</summary>
		void SetCustomVec3(string targetId, string property, in Vector3 value);

		/// <summary>
		/// Attempts to read the target's current local position.
		/// </summary>
		/// <returns><c>false</c> when the value is not tracked.</returns>
		bool TryGetLocalPosition(string targetId, out Vector3 value);

		/// <summary>
		/// Attempts to read the target's current local rotation.
		/// </summary>
		/// <returns><c>false</c> when the value is not tracked.</returns>
		bool TryGetLocalRotation(string targetId, out Quaternion value);

		/// <summary>
		/// Attempts to read the target's current local scale.
		/// </summary>
		/// <returns><c>false</c> when the value is not tracked.</returns>
		bool TryGetLocalScale(string targetId, out Vector3 value);

		/// <summary>
		/// Attempts to read a custom scalar property of the target.
		/// </summary>
		/// <returns><c>false</c> when the value is not tracked.</returns>
		bool TryGetCustomFloat(string targetId, string property, out float value);

		/// <summary>
		/// Attempts to read a custom vector property of the target.
		/// </summary>
		/// <returns><c>false</c> when the value is not tracked.</returns>
		bool TryGetCustomVec3(string targetId, string property, out Vector3 value);
	}
}
