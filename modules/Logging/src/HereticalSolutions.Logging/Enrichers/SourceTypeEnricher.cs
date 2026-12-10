namespace HereticalSolutions.Logging
{
	/// <summary>
	/// Prepends the source type name to the log message.
	/// Format: [ClassName] message.
	/// </summary>
	public class SourceTypeEnricher
		: ILogEnricher
	{
		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			string sourceName = entry.SourceName;

			if (string.IsNullOrEmpty(sourceName))
			{
				if (entry.SourceType != null)
				{
					sourceName = entry
						.SourceType
						.Name;
				}
				else
				{
					return;
				}
			}

			entry.Message = string.Concat(
				entry.Message ?? string.Empty,
				"[",
				sourceName,
				"] ");
		}

		#endregion
	}
}
