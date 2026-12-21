using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.Logging;

namespace HereticalSolutions.ProceduralEnums
{
	/// <summary>
	/// Scans loaded assemblies for procedural enum member declarations
	/// (<see langword="const"/> fields carrying an
	/// <see cref="AProcEnumAttribute"/>).
	/// </summary>
	/// <remarks>
	/// Reflection is a setup-phase operation and allocates. The scan is guarded:
	/// assemblies whose types cannot be loaded
	/// (<see cref="ReflectionTypeLoadException"/> and friends) are skipped with
	/// a warning, never fatal.
	/// </remarks>
	internal static class ProcEnumScanner
	{
		/// <summary>
		/// Finds all <see langword="const"/> <see cref="string"/> fields carrying
		/// <typeparamref name="TAttribute"/> across all loaded assemblies.
		/// </summary>
		/// <typeparam name="TAttribute">
		/// The declaration attribute. Must derive from
		/// <see cref="AProcEnumAttribute"/>.
		/// </typeparam>
		/// <param name="logger">
		/// Optional logger for skipped-assembly warnings. May be null.
		/// </param>
		/// <returns>
		/// One (value, order) pair per discovered member. Never null; empty when
		/// nothing is declared.
		/// </returns>
		public static List<(string value, int order)> ScanStringMembers<TAttribute>(
			ILogger logger = null)
			where TAttribute : AProcEnumAttribute
		{
			var result = new List<(string value, int order)>();

			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (assembly == null)
				{
					continue;
				}

				Type[] types = GetTypesSafely(
					assembly,
					logger);

				if (types == null)
				{
					continue;
				}

				foreach (var type in types)
				{
					if (type == null)
					{
						continue;
					}

					ScanTypeForStringMembers<TAttribute>(
						type,
						result);
				}
			}

			return result;
		}

		private static void ScanTypeForStringMembers<TAttribute>(
			Type type,
			List<(string value, int order)> result)
			where TAttribute : AProcEnumAttribute
		{
			FieldInfo[] fields;

			try
			{
				fields = type.GetFields(
					BindingFlags.Public
					| BindingFlags.NonPublic
					| BindingFlags.Static);
			}
			catch (Exception)
			{
				// A type whose fields cannot be reflected is skipped; it simply
				// contributes no members.
				return;
			}

			foreach (var field in fields)
			{
				// Only const string fields are member declarations.
				if (field.FieldType != typeof(string)
					|| !field.IsLiteral)
				{
					continue;
				}

				var attribute = field.GetCustomAttribute<TAttribute>(
					inherit: false);

				if (attribute == null)
				{
					continue;
				}

				string value = (string)field.GetValue(null);

				result.Add((value, attribute.Order));
			}
		}

		private static Type[] GetTypesSafely(
			Assembly assembly,
			ILogger logger)
		{
			try
			{
				return assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException exception)
			{
				logger?.LogWarning(
					$"SKIPPED ASSEMBLY {assembly.FullName}: TYPES COULD NOT BE LOADED. {exception.Message}");

				// Return whichever types did load so members in them are still
				// discovered.
				return exception.Types;
			}
			catch (Exception exception)
			{
				logger?.LogWarning(
					$"SKIPPED ASSEMBLY {assembly.FullName}: {exception.GetType().Name}. {exception.Message}");

				return null;
			}
		}
	}
}
