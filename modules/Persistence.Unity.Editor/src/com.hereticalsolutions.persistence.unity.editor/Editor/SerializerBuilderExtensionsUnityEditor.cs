using HereticalSolutions.Persistence.Builders;

using HereticalSolutions.Persistence.Unity.Editor.Factories;

namespace HereticalSolutions.Persistence.Unity.Editor
{
	/// <summary>
	/// Builder extensions for Unity editor mediums.
	/// </summary>
	public static class SerializerBuilderExtensionsUnityEditor
	{
		/// <summary>Uses an EditorPrefs medium (string-valued; binary formats get auto-Base64).</summary>
		public static ISerializationCommandBuilder AsEditorPrefs(
			this SerializationCommandBuilder builder,
			string key,
			PersistenceFactoryUnityEditor persistenceFactoryUnityEditor)
		{
			return builder.AsMedium(
				() => persistenceFactoryUnityEditor.BuildEditorPrefsMedium(key));
		}

		/// <summary>Uses an EditorPrefs-with-UUID medium (per-UUID key lists).</summary>
		public static ISerializationCommandBuilder AsEditorPrefsWithUUID<TUUID>(
			this SerializationCommandBuilder builder,
			string keyPrefsSerializedValuesList,
			string keyPrefsValuePrefix,
			TUUID uuid,
			PersistenceFactoryUnityEditor persistenceFactoryUnityEditor)
		{
			return builder.AsMedium(
				() => persistenceFactoryUnityEditor.BuildEditorPrefsWithUUIDMedium(
					keyPrefsSerializedValuesList,
					keyPrefsValuePrefix,
					uuid));
		}
	}
}
