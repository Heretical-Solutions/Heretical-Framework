using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Shared type-discrimination helper. Used by collection
	/// visitors when the declared element/value type is <see cref="object"/>,
	/// abstract, or an interface: writes a null marker, else a value marker +
	/// portable type name (via <see cref="ITypeResolver"/>) + re-entry with the
	/// concrete runtime type. Read mirrors.
	/// </summary>
	/// <remarks>
	/// Not a registered visitor — an ObjectVisitor registered for typeof(object)
	/// would match everything via base-type walk. Discrimination
	/// is inline, per member/element/value.
	/// </remarks>
	public static class ObjectDiscriminator
	{
		private const byte NULL_MARKER = 0;

		private const byte VALUE_MARKER = 1;

		/// <summary>
		/// Writes the value, discriminating on runtime type when the declared type
		/// is object/abstract/interface.
		/// </summary>
		public static bool WriteDiscriminated(
			ISerializer serializer,
			Type declaredType,
			object value,
			ILogger logger = null)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.Serialize(
					declaredType,
					value);
			}

			// Null marker
			if (value == null)
			{
				return serializer.Serialize<byte>(NULL_MARKER);
			}

			if (!serializer.Serialize<byte>(VALUE_MARKER))
			{
				return false;
			}

			// Type name
			var typeResolver = ResolveTypeResolver(serializer);

			var runtimeType = value.GetType();

			var typeName = typeResolver.Resolve(runtimeType);

			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(typeof(ObjectDiscriminator), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE RUNTIME TYPE: {runtimeType.Name}");

				return false;
			}

			if (!serializer.Serialize<string>(typeName))
			{
				return false;
			}

			// Value with concrete runtime type
			return serializer.Serialize(
				runtimeType,
				value);
		}

		/// <summary>
		/// Reads a value, discriminating on runtime type when the declared type is
		/// object/abstract/interface.
		/// </summary>
		public static bool ReadDiscriminated(
			ISerializer serializer,
			Type declaredType,
			out object value,
			ILogger logger = null)
		{
			value = default;

			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.Deserialize(
					declaredType,
					out value);
			}

			// Marker
			if (!serializer.Deserialize<byte>(out var marker))
			{
				return false;
			}

			if (marker == NULL_MARKER)
			{
				value = null;

				return true;
			}

			// Type name
			if (!serializer.Deserialize<string>(out var typeName))
			{
				return false;
			}

			var typeResolver = ResolveTypeResolver(serializer);

			var runtimeType = typeResolver.Resolve(typeName);

			if (runtimeType == null)
			{
				logger?
					.Prepare(typeof(ObjectDiscriminator), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE TYPE NAME: {typeName}");

				return false;
			}

			// Value with concrete runtime type
			return serializer.Deserialize(
				runtimeType,
				out value);
		}

		private static bool NeedsDiscrimination(
			Type declaredType)
		{
			return declaredType == typeof(object)
				|| declaredType.IsAbstract
				|| declaredType.IsInterface;
		}

		private static ITypeResolver ResolveTypeResolver(
			ISerializer serializer)
		{
			// The type resolver is shared infrastructure; the visitors that use
			// the discriminator hold it. For the static helper, resolve from the
			// current command's visitor chain when possible, else build a default.
			// (Visitors pass their own resolver via the overloads below.)
			if (serializer.CurrentCommand.Visitor is RootSerializerVisitor root)
			{
				// RootSerializerVisitor exposes its resolver through the type visitor
				// — but to keep the helper decoupled, visitors should use the
				// overloads that take an explicit resolver. This fallback builds a
				// default resolver with built-in aliases.
				return new TypeResolver();
			}

			return new TypeResolver();
		}

		/// <summary>
		/// Overload with an explicit resolver (preferred — visitors hold their own).
		/// </summary>
		public static bool WriteDiscriminated(
			ISerializer serializer,
			Type declaredType,
			object value,
			ITypeResolver typeResolver,
			ILogger logger = null)
		{
			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.Serialize(
					declaredType,
					value);
			}

			if (value == null)
			{
				return serializer.Serialize<byte>(NULL_MARKER);
			}

			if (!serializer.Serialize<byte>(VALUE_MARKER))
			{
				return false;
			}

			var runtimeType = value.GetType();

			var typeName = typeResolver.Resolve(runtimeType);

			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(typeof(ObjectDiscriminator), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE RUNTIME TYPE: {runtimeType.Name}");

				return false;
			}

			if (!serializer.Serialize<string>(typeName))
			{
				return false;
			}

			return serializer.Serialize(
				runtimeType,
				value);
		}

		/// <summary>
		/// Overload with an explicit resolver (preferred — visitors hold their own).
		/// </summary>
		public static bool ReadDiscriminated(
			ISerializer serializer,
			Type declaredType,
			out object value,
			ITypeResolver typeResolver,
			ILogger logger = null)
		{
			value = default;

			bool needsDiscrimination = NeedsDiscrimination(declaredType);

			if (!needsDiscrimination)
			{
				return serializer.Deserialize(
					declaredType,
					out value);
			}

			if (!serializer.Deserialize<byte>(out var marker))
			{
				return false;
			}

			if (marker == NULL_MARKER)
			{
				value = null;

				return true;
			}

			if (!serializer.Deserialize<string>(out var typeName))
			{
				return false;
			}

			var runtimeType = typeResolver.Resolve(typeName);

			if (runtimeType == null)
			{
				logger?
					.Prepare(typeof(ObjectDiscriminator), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE TYPE NAME: {typeName}");

				return false;
			}

			return serializer.Deserialize(
				runtimeType,
				out value);
		}
	}
}
