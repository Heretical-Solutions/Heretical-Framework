using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Unity.Factories
{
	/// <summary>
	/// Unity-specific persistence factory.
	/// </summary>
	public class PersistenceFactoryUnity
	{
		private readonly ILoggerResolver loggerResolver;

		public PersistenceFactoryUnity(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds a PlayerPrefs medium for the given key.</summary>
		public PlayerPrefsMedium BuildPlayerPrefsMedium(
			string key)
		{
			return new PlayerPrefsMedium(
				key,
				loggerResolver?.GetLogger<PlayerPrefsMedium>());
		}
	}
}
