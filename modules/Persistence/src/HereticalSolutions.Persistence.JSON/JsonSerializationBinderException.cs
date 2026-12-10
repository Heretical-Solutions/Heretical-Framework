using System;

namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// Wraps a JSON.NET binder failure so unknown types surface as logged
	/// failures.
	/// </summary>
	public class JsonSerializationBinderException
		: Exception
	{
		public JsonSerializationBinderException(
			string message,
			Exception innerException)
			: base(message, innerException)
		{
		}
	}
}
