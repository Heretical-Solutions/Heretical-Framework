using System;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Typed importer failure: no importer for an extension, probe rejection, or
	/// a decode failure. Never a silent empty document.
	/// </summary>
	public class AssetImporterException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public AssetImporterException(string message)
			: base(message)
		{
		}

		/// <summary>Creates the exception with an inner cause.</summary>
		public AssetImporterException(string message, Exception inner)
			: base(message, inner)
		{
		}
	}
}
