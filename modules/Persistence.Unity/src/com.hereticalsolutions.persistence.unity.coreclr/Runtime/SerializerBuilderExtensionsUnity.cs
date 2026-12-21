using HereticalSolutions.Persistence.Builders;

namespace HereticalSolutions.Persistence.Unity
{
	/// <summary>
	/// Builder extensions for Unity mediums and path settings.
	/// </summary>
	public static class SerializerBuilderExtensionsUnity
	{
		/// <summary>Sets the target path relative to the application data folder.</summary>
		public static ISerializationCommandBuilder FromApplicationDataPath(
			this SerializationCommandBuilder builder,
			string relativePath)
		{
			return builder.WithPath(
				new FileAtApplicationDataPathSettings { RelativePath = relativePath }.FullPath);
		}

		/// <summary>Sets the target path relative to the persistent data folder.</summary>
		public static ISerializationCommandBuilder FromPersistentDataPath(
			this SerializationCommandBuilder builder,
			string relativePath)
		{
			return builder.WithPath(
				new FileAtPersistentDataPathSettings { RelativePath = relativePath }.FullPath);
		}

		/// <summary>Uses a PlayerPrefs medium (string-valued; binary formats get auto-Base64).</summary>
		public static ISerializationCommandBuilder AsPlayerPrefs(
			this SerializationCommandBuilder builder,
			string key,
			Factories.PersistenceFactoryUnity persistenceFactoryUnity)
		{
			return builder.AsMedium(
				() => persistenceFactoryUnity.BuildPlayerPrefsMedium(key));
		}
	}
}
