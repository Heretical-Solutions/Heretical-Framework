namespace HereticalSolutions.DI
{
	/// <summary>
	/// Reports which container features an adapter supports, and how.
	/// </summary>
	public interface ICapabilityProvider
	{
		/// <summary>
		/// Returns the support level for a feature.
		/// </summary>
		EFeatureSupport SupportLevel(EContainerFeature feature);
	}
}
