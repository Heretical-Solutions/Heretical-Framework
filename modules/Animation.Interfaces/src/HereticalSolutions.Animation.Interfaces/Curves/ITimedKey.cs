namespace HereticalSolutions.Animation.Curves
{
	/// <summary>
	/// Marker interface for the curve key structs. Every key carries a
	/// public <c>Time</c> field (absolute time in seconds); the field is
	/// not part of the interface contract because the keys are mutable
	/// structs used directly by the curve implementations.
	/// </summary>
	public interface ITimedKey
	{
	}
}
