namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Script-side type conversion service.
	/// </summary>
	public interface IDiligentTypeConversions
	{
		/// <summary>
		/// Promotes both values to the wider of their numeric kinds
		/// (Int &lt; Long &lt; Float). False when either is not numeric.
		/// </summary>
		bool TryPromoteNumeric(
			ref DiligentValue a,
			ref DiligentValue b);

		/// <summary>
		/// Explicit conversion between value kinds. False = invalid conversion
		/// (CONV faults on this; TRYCONV yields Null).
		/// </summary>
		bool TryConvert(
			in DiligentValue from,
			EDiligentValueKind to,
			out DiligentValue result);

		/// <summary>Never-throwing display conversion (PRINT, logs).</summary>
		string ToStringValue(
			in DiligentValue value);
	}
}
