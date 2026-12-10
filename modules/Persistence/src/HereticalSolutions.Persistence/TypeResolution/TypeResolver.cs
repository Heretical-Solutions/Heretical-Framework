using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Bidirectional type ↔ portable name resolution (never
	/// AssemblyQualifiedName). Built-in aliases for C# keywords and common
	/// framework types; consumer-registered aliases; fallback to FullName with
	/// loaded-assembly scan on read.
	/// </summary>
	public class TypeResolver
		: ITypeResolver
	{
		private readonly Dictionary<string, Type> aliasToType;

		private readonly Dictionary<Type, string> typeToAlias;

		private readonly ILogger logger;

		public TypeResolver(
			ILogger logger = null)
		{
			aliasToType = new Dictionary<string, Type>();

			typeToAlias = new Dictionary<Type, string>();

			this.logger = logger;

			RegisterBuiltInAliases();
		}

		#region ITypeResolver

		/// <inheritdoc/>
		public string Resolve(
			Type type)
		{
			if (type == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("CANNOT RESOLVE NULL TYPE");

				return null;
			}

			if (typeToAlias.TryGetValue(
				type,
				out var alias))
			{
				return alias;
			}

			// Fallback: FullName (portable, no assembly info)
			return type.FullName;
		}

		/// <inheritdoc/>
		public Type Resolve(
			string typeName)
		{
			if (string.IsNullOrEmpty(typeName))
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("CANNOT RESOLVE NULL OR EMPTY TYPE NAME");

				return null;
			}

			if (aliasToType.TryGetValue(
				typeName,
				out var type))
			{
				return type;
			}

			// Try Type.GetType (handles assembly-qualified names and mscorlib types)
			type = Type.GetType(typeName);

			if (type != null)
			{
				return type;
			}

			// Scan loaded assemblies for FullName match
			foreach (var assembly in AppDomain
				.CurrentDomain
				.GetAssemblies())
			{
				type = assembly.GetType(typeName);

				if (type != null)
				{
					return type;
				}
			}

			logger?
				.Prepare(
					GetType(),
					ESeverity.ERROR)
				.LogError(
					$"COULD NOT RESOLVE TYPE NAME: {typeName}");

			return null;
		}

		/// <inheritdoc/>
		public void Register(
			string alias,
			Type type)
		{
			aliasToType[alias] = type;

			typeToAlias[type] = alias;
		}

		#endregion

		private void RegisterBuiltInAliases()
		{
			// C# keyword aliases
			Register("bool", typeof(bool));
			Register("byte", typeof(byte));
			Register("sbyte", typeof(sbyte));
			Register("char", typeof(char));
			Register("decimal", typeof(decimal));
			Register("double", typeof(double));
			Register("float", typeof(float));
			Register("int", typeof(int));
			Register("uint", typeof(uint));
			Register("long", typeof(long));
			Register("ulong", typeof(ulong));
			Register("short", typeof(short));
			Register("ushort", typeof(ushort));
			Register("string", typeof(string));
			Register("object", typeof(object));

			// Common framework types
			Register("DateTime", typeof(DateTime));
			Register("TimeSpan", typeof(TimeSpan));
			Register("Guid", typeof(Guid));
			Register("Type", typeof(Type));
		}
	}
}
