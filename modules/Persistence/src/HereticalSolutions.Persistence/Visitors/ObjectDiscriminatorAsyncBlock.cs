using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block counterpart of <see cref="ObjectDiscriminator"/>.
	/// </summary>
	public static class ObjectDiscriminatorAsyncBlock
	{
		private const byte NULL_MARKER = 0;

		private const byte VALUE_MARKER = 1;

		/// <summary>
		/// Writes the value into the block window, discriminating on runtime type
		/// when the declared type is object/abstract/interface. Async.
		/// </summary>
		public static async Task<bool> WriteDiscriminatedBlockAsync(
			IAsyncBlockSerializer serializer,
			Type declaredType,
			object value,
			ITypeResolver typeResolver,
			ILogger logger,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return await serializer.SerializeBlockAsync(
					declaredType,
					value,
					asyncContext,
					blockOffset, blockSize, bufferRules);
			}

			if (value == null)
			{
				return await serializer.SerializeBlockAsync<byte>(
					NULL_MARKER,
					asyncContext,
					blockOffset, blockSize, bufferRules);
			}

			if (!await serializer.SerializeBlockAsync<byte>(
				VALUE_MARKER,
				asyncContext,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var runtimeType = value.GetType();

			var typeName = typeResolver.Resolve(runtimeType);

			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorAsyncBlock), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE RUNTIME TYPE: {runtimeType.Name}");

				return false;
			}

			if (!await serializer.SerializeBlockAsync<string>(
				typeName,
				asyncContext,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			return await serializer.SerializeBlockAsync(
				runtimeType,
				value,
				asyncContext,
				blockOffset, blockSize, bufferRules);
		}

		/// <summary>
		/// Reads a value from the block window, discriminating on runtime type when
		/// the declared type is object/abstract/interface. Async.
		/// </summary>
		public static async Task<(bool, object)> ReadDiscriminatedBlockAsync(
			IAsyncBlockSerializer serializer,
			Type declaredType,
			ITypeResolver typeResolver,
			ILogger logger,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return await serializer.DeserializeBlockAsync(
					declaredType,
					asyncContext,
					blockOffset, blockSize, bufferRules);
			}

			var (markerOk, marker) = await serializer.DeserializeBlockAsync<byte>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!markerOk)
			{
				return (false, default);
			}

			if (marker == NULL_MARKER)
			{
				return (true, null);
			}

			var (typeNameOk, typeName) = await serializer.DeserializeBlockAsync<string>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!typeNameOk)
			{
				return (false, default);
			}

			var runtimeType = typeResolver.Resolve(typeName);

			if (runtimeType == null)
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorAsyncBlock), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE TYPE NAME: {typeName}");

				return (false, default);
			}

			return await serializer.DeserializeBlockAsync(
				runtimeType,
				asyncContext,
				blockOffset, blockSize, bufferRules);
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
