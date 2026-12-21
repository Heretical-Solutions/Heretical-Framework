namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// Text wire formats supported by
	/// <see cref="IAnimationSerializer"/>.
	/// </summary>
	public enum EWireFormat
	{
		/// <summary>JSON via System.Text.Json.</summary>
		Json,

		/// <summary>YAML via YamlDotNet.</summary>
		Yaml,
	}
}
