using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Unity.Editor.Factories
{
	/// <summary>
	/// Unity editor-specific persistence factory.
	/// </summary>
	public class PersistenceFactoryUnityEditor
	{
		private readonly ILoggerResolver loggerResolver;

		public PersistenceFactoryUnityEditor(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		/// <summary>Builds an EditorPrefs medium for the given key.</summary>
		public EditorPrefsMedium BuildEditorPrefsMedium(
			string key)
		{
			return new EditorPrefsMedium(
				key,
				loggerResolver?.GetLogger<EditorPrefsMedium>());
		}

		/// <summary>Builds an EditorPrefs-with-UUID medium (per-UUID key lists).</summary>
		public EditorPrefsWithUUIDMedium<TUUID> BuildEditorPrefsWithUUIDMedium<TUUID>(
			string keyPrefsSerializedValuesList,
			string keyPrefsValuePrefix,
			TUUID uuid)
		{
			return new EditorPrefsWithUUIDMedium<TUUID>(
				keyPrefsSerializedValuesList,
				keyPrefsValuePrefix,
				uuid,
				loggerResolver?.GetLogger<EditorPrefsWithUUIDMedium<TUUID>>());
		}
	}
}
