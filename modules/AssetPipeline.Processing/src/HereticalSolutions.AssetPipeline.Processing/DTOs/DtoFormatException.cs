using System;

namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// Thrown when a DTO payload is malformed, has an unknown version, or cannot
	/// be migrated. Deterministic-format violations are never silently tolerated.
	/// </summary>
	public class DtoFormatException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public DtoFormatException(string message)
			: base(message)
		{
		}

		/// <summary>Creates the exception with an inner cause.</summary>
		public DtoFormatException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}
}
