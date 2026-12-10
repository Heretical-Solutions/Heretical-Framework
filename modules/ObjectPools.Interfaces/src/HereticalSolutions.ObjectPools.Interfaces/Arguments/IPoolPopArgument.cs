namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Marker interface for an argument passed to
	/// <see cref="IPool{T}.Pop(IPoolPopArgument[])"/> and its async equivalent.
	/// Concrete arguments carry data (duration, variant, address, transform) that
	/// the pool or its decorators act on. Use
	/// <see cref="PoolPopArgumentExtensions.TryGet{TArgument}"/> to read a typed
	/// argument from the array.
	/// </summary>
	public interface IPoolPopArgument
	{
	}
}
