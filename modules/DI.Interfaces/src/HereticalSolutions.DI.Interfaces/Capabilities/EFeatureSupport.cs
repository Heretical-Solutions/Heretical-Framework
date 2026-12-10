namespace HereticalSolutions.DI
{
	/// <summary>
	/// How a container adapter supports a feature.
	/// </summary>
	public enum EFeatureSupport
	{
		/// <summary>The feature is not available; calling it throws <see cref="ContainerCapabilityException"/>.</summary>
		NotSupported,

		/// <summary>The feature is emulated (e.g. Zenject "scoped" is a sub-container singleton).</summary>
		Emulated,

		/// <summary>The feature is natively supported by the underlying container.</summary>
		Native
	}
}
