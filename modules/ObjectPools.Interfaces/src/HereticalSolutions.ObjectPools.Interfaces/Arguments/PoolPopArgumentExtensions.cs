namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Typed accessors for reading <see cref="IPoolPopArgument"/> instances from a
	/// pop-argument array.
	/// </summary>
	public static class PoolPopArgumentExtensions
	{
		/// <summary>
		/// Returns the first argument of type <typeparamref name="TArgument"/> in
		/// the array.
		/// </summary>
		/// <typeparam name="TArgument">The argument type to find.</typeparam>
		/// <param name="args">The argument array. May be null.</param>
		/// <param name="value">The found argument, or null/default if absent.</param>
		/// <returns>True if an argument of the requested type was found.</returns>
		public static bool TryGet<TArgument>(
			this IPoolPopArgument[] args,
			out TArgument value)
			where TArgument : class, IPoolPopArgument
		{
			if (args != null)
			{
				for (int i = 0; i < args.Length; i++)
				{
					if (args[i] is TArgument match)
					{
						value = match;

						return true;
					}
				}
			}

			value = null;

			return false;
		}
	}
}
