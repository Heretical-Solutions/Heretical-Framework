using System;

using Newtonsoft.Json.Serialization;

namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// JSON serialization binder that wraps binder failures in
	/// <see cref="JsonSerializationBinderException"/> so unknown types surface as
	/// logged failures, not crashes.
	/// Courtesy of https://stackoverflow.com/questions/39383098/ignore-missing-types-during-deserialization-of-list
	/// </summary>
	public class JsonSerializationBinder
		: ISerializationBinder
	{
		readonly ISerializationBinder binder;

		public JsonSerializationBinder(
			ISerializationBinder binder)
		{
			if (binder == null)
			{
				throw new ArgumentNullException();
			}

			this.binder = binder;
		}

		/// <inheritdoc/>
		public Type BindToType(
			string assemblyName,
			string typeName)
		{
			try
			{
				return binder.BindToType(assemblyName, typeName);
			}
			catch (Exception exception)
			{
				throw new JsonSerializationBinderException(exception.Message, exception);
			}
		}

		/// <inheritdoc/>
		public void BindToName(
			Type serializedType,
			out string assemblyName,
			out string typeName)
		{
			binder.BindToName(serializedType, out assemblyName, out typeName);
		}
	}
}
