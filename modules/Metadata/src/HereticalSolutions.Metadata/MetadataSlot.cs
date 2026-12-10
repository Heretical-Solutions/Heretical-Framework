namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// Default <see cref="IMetadataSlot{T}"/> implementation.
	/// </summary>
	public class MetadataSlot<T>
		: IMetadataSlot<T>
	{
		private T value;

		public MetadataSlot()
		{
			value = default;

			HasValue = false;
		}

		public MetadataSlot(T initialValue)
		{
			value = initialValue;

			HasValue = true;
		}

		#region IMetadataSlot<T>

		public T Value
		{
			get => value;
			set
			{
				this.value = value;

				HasValue = true;
			}
		}

		public bool HasValue { get; private set; }

		public void Clear()
		{
			value = default;

			HasValue = false;
		}

		#endregion
	}
}
