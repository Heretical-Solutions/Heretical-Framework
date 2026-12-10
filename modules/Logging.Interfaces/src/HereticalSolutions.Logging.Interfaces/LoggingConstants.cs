namespace HereticalSolutions.Logging
{
	public static class LoggingConstants
	{
		public const string DEFAULT_RECURSION_PREVENTION_PREFIX = "[*]";

		public static string RecursionPreventionPrefix =
			DEFAULT_RECURSION_PREVENTION_PREFIX;

		public const string METADATA_KEY_STACK_TRACE = "STACK_TRACE";

		public const string METADATA_KEY_UNITY_CONTEXT_OBJECT = "UNITY_CONTEXT_OBJECT";

		public const string METADATA_KEY_RICH_TEXT = "RICH_TEXT";

		public const string METADATA_KEY_RECURSION_PREVENTION = "RECURSION_PREVENTION";

		/// <summary>
		/// Metadata key for marking a log as originating from Unity's own log callback.
		/// Used to prevent re-sending Unity logs back into Unity sink.
		/// </summary>
		public const string METADATA_KEY_FROM_UNITY = "FROM_UNITY";
	}
}
