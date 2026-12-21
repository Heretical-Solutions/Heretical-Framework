namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The shape of a composite source: several physical sources combined into
	/// one logical value before interaction evaluation (WASD-style axes,
	/// Q/E-style button axis, two 1D axes as one 2D vector).
	/// </summary>
	public enum ECompositeKind : byte
	{
		/// <summary>
		/// Four buttons as a 2D axis. Parts: <c>Up</c>, <c>Down</c>,
		/// <c>Left</c>, <c>Right</c>.
		/// </summary>
		Axis2D = 0,

		/// <summary>
		/// Two buttons as a 1D axis. Parts: <c>Negative</c>, <c>Positive</c>.
		/// </summary>
		ButtonAxis,

		/// <summary>
		/// Two 1D axes as a 2D vector. Parts: <c>X</c>, <c>Y</c>.
		/// </summary>
		DualAxis,
	}
}
