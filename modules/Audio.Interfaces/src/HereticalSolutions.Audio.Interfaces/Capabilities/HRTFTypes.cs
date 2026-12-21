namespace HereticalSolutions.Audio
{
	/// <summary>
	/// Represents a custom HRTF (Head-Related Transfer Function) dataset.
	/// </summary>
	public interface IHRTF
	{
		/// <summary>Unique identifier of the HRTF dataset.</summary>
		string Id { get; }

		/// <summary>Path or identifier of the SOFA file.</summary>
		string SofaFilePath { get; }

		/// <summary>HRTF parameter values extracted from the dataset.</summary>
		HRTFParams Params { get; }

		/// <summary>True if the dataset is currently active.</summary>
		bool IsActive { get; }
	}

	/// <summary>
	/// Parameters for HRTF application on a voice.
	/// </summary>
	public struct HRTFParams
	{
		/// <summary>Enable elevation cues.</summary>
		public bool EnableElevation;

		/// <summary>Enable interaural time delay.</summary>
		public bool EnableInterauralTimeDelay;

		/// <summary>Optional custom EQ curve per frequency band.</summary>
		public float[] CustomEQ;
	}

	/// <summary>
	/// Result of loading a custom HRTF dataset.
	/// </summary>
	public interface IHRTFLoadResult
	{
		/// <summary>True if load succeeded.</summary>
		bool Success { get; }

		/// <summary>The loaded HRTF (null on failure).</summary>
		IHRTF LoadedHRTF { get; }

		/// <summary>Error message when Success is false.</summary>
		string Error { get; }
	}
}
