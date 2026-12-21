namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The kind of payload an <see cref="InputValue"/> carries and an action
	/// declares it expects.
	/// </summary>
	public enum EInputValueKind : byte
	{
		/// <summary>No value / uninitialized.</summary>
		None = 0,

		/// <summary>Digital button (actuated or not).</summary>
		Button,

		/// <summary>Single analog axis (trigger, slider, scroll).</summary>
		Float,

		/// <summary>Two-dimensional value (stick, trackpad, touch point, mouse delta).</summary>
		Vector2,

		/// <summary>Three-dimensional value (gyroscope, accelerometer, magnetometer).</summary>
		Vector3,
	}
}
