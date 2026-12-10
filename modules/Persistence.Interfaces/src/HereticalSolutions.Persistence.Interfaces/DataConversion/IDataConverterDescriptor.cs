using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Self-description of a data converter. The builder walks the
	/// converter chain at <c>Build()</c> time and validates format output type →
	/// converter input types → medium accepted types, producing errors that name
	/// the broken link.
	/// </summary>
	public interface IDataConverterDescriptor
	{
		/// <summary>Whether this converter accepts the given type from above (format side).</summary>
		bool AcceptsInput(
			Type type);

		/// <summary>The type this converter emits downward (medium side), e.g. byte[] for compression.</summary>
		Type OutputType { get; }

		/// <summary>Human/log description, e.g. "LZ4(level=fast)", "Base64", "AES-CBC".</summary>
		string Describe();
	}
}
