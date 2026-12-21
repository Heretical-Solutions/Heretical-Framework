using System;
using System.Collections.Generic;

using Mono.Cecil;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Enumerates every type in a module, including nested types, without
	/// yielding duplicates.
	/// </summary>
	internal static class TypeWalker
	{
		public static IEnumerable<TypeDefinition> GetAllTypes(
			ModuleDefinition module)
		{
			foreach (var type in module.Types)
			{
				foreach (var flattened in Flatten(type))
					yield return flattened;
			}
		}

		private static IEnumerable<TypeDefinition> Flatten(
			TypeDefinition type)
		{
			yield return type;

			foreach (var nested in type.NestedTypes)
			{
				foreach (var inner in Flatten(nested))
					yield return inner;
			}
		}

		/// <summary>
		/// Whether a member carries <c>[CompilerGenerated]</c>. Cecil exposes
		/// attributes as custom attribute data, so the name is matched directly
		/// rather than through a resolved type.
		/// </summary>
		public static bool HasCompilerGeneratedAttribute(
			ICustomAttributeProvider provider)
		{
			if (provider == null || !provider.HasCustomAttributes)
				return false;

			foreach (var attribute in provider.CustomAttributes)
			{
				var name = attribute.AttributeType?.Name;

				if (name == "CompilerGeneratedAttribute")
					return true;
			}

			return false;
		}
	}
}
