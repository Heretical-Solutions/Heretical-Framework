using Newtonsoft.Json;

namespace HereticalSolutions.DiligentScript.Node
{
	/// <summary>
	/// JSON (de)serializer for <see cref="DiligentGraphDocument"/> (.dsnode).
	/// </summary>
	public static class DiligentGraphSerializer
	{
		private static readonly JsonSerializerSettings settings = new JsonSerializerSettings
		{
			Formatting = Formatting.Indented,
			NullValueHandling = NullValueHandling.Ignore
		};

		public static string ToJson(DiligentGraphDocument document)
		{
			return JsonConvert.SerializeObject(document, settings);
		}

		public static DiligentGraphDocument FromJson(string json)
		{
			return JsonConvert.DeserializeObject<DiligentGraphDocument>(json, settings);
		}
	}
}
