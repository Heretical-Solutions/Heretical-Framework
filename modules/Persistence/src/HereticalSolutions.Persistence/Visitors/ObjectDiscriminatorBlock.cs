using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block counterpart of <see cref="ObjectDiscriminator"/>. Same
	/// discrimination protocol, block re-entry calls.
	/// </summary>
	public static class ObjectDiscriminatorBlock
	{
		private const byte NULL_MARKER = 0;

		private const byte VALUE_MARKER = 1;

		/// <summary>
		/// Writes the value into the block window, discriminating on runtime type
		/// when the declared type is object/abstract/interface.
		/// </summary>
		public static bool WriteDiscriminatedBlock(
			IBlockSerializer serializer,
			Type declaredType,
			object value,
			ITypeResolver typeResolver,
			ILogger logger,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.SerializeBlock(
					declaredType,
					value,
					blockOffset, blockSize, bufferRules);
			}

			if (value == null)
			{
				return serializer.SerializeBlock<byte>(
					NULL_MARKER,
					blockOffset, blockSize, bufferRules);
			}

			if (!serializer.SerializeBlock<byte>(
				VALUE_MARKER,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var runtimeType = value.GetType();

			var typeName = typeResolver.Resolve(runtimeType);

			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorBlock), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE RUNTIME TYPE: {runtimeType.Name}");

				return false;
			}

			if (!serializer.SerializeBlock<string>(
				typeName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			return serializer.SerializeBlock(
				runtimeType,
				value,
				blockOffset, blockSize, bufferRules);
		}

		/// <summary>
		/// Reads a value from the block window, discriminating on runtime type when
		/// the declared type is object/abstract/interface.
		/// </summary>
		public static bool ReadDiscriminatedBlock(
			IBlockSerializer serializer,
			Type declaredType,
			out object value,
			ITypeResolver typeResolver,
			ILogger logger,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			value = default;

			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.DeserializeBlock(
					declaredType,
					out value,
					blockOffset, blockSize, bufferRules);
			}

			if (!serializer.DeserializeBlock<byte>(
				out var marker,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (marker == NULL_MARKER)
			{
				value = null;

				return true;
			}

			if (!serializer.DeserializeBlock<string>(
				out var typeName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var runtimeType = typeResolver.Resolve(typeName);

			if (runtimeType == null)
			{
				logger?
					.Prepare(typeof(ObjectDiscriminatorBlock), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE TYPE NAME: {typeName}");

				return false;
			}

			return serializer.DeserializeBlock(
				runtimeType,
				out value,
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
