using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async counterpart of <see cref="ObjectDiscriminator"/>. Same
	/// discrimination protocol, async re-entry calls.
	/// </summary>
	public static class ObjectDiscriminatorAsync
	{
		private const byte NULL_MARKER = 0;

		private const byte VALUE_MARKER = 1;

		/// <summary>
		/// Writes the value, discriminating on runtime type when the declared type
		/// is object/abstract/interface. Async.
		/// </summary>
		public static async Task<bool> WriteDiscriminatedAsync(
			IAsyncSerializer serializer,
			Type declaredType,
			object value,
			ITypeResolver typeResolver,
			ILogger logger,
			AsyncExecutionContext asyncContext)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return await serializer.SerializeAsync(
					declaredType,
					value,
					asyncContext);
			}

			if (value == null)
			{
				return await serializer.SerializeAsync<byte>(
					NULL_MARKER,
					asyncContext);
			}

			if (!await serializer.SerializeAsync<byte>(
				VALUE_MARKER,
				asyncContext))
			{
				return false;
			}

			var runtimeType = value.GetType();

			var typeName = typeResolver.Resolve(runtimeType);

			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorAsync), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE RUNTIME TYPE: {runtimeType.Name}");

				return false;
			}

			if (!await serializer.SerializeAsync<string>(
				typeName,
				asyncContext))
			{
				return false;
			}

			return await serializer.SerializeAsync(
				runtimeType,
				value,
				asyncContext);
		}

		/// <summary>
		/// Reads a value, discriminating on runtime type when the declared type is
		/// object/abstract/interface. Async.
		/// </summary>
		public static async Task<(bool, object)> ReadDiscriminatedAsync(
			IAsyncSerializer serializer,
			Type declaredType,
			ITypeResolver typeResolver,
			ILogger logger,
			AsyncExecutionContext asyncContext)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return await serializer.DeserializeAsync(
					declaredType,
					asyncContext);
			}

			var (markerOk, marker) = await serializer.DeserializeAsync<byte>(asyncContext);

			if (!markerOk)
			{
				return (false, default);
			}

			if (marker == NULL_MARKER)
			{
				return (true, null);
			}

			var (typeNameOk, typeName) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!typeNameOk)
			{
				return (false, default);
			}

			var runtimeType = typeResolver.Resolve(typeName);

			if (runtimeType == null)
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorAsync), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE TYPE NAME: {typeName}");

				return (false, default);
			}

			return await serializer.DeserializeAsync(
				runtimeType,
				asyncContext);
		}

		private static bool NeedsDiscrimination(
			Type declaredType)
		{
			return declaredType == typeof(object)
				|| declaredType.IsAbstract
				|| declaredType.IsInterface;
		}
	}
}
