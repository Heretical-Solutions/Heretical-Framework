using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace HereticalSolutions.Profiling.Benchmarks
{
	/// <summary>
	/// Discovers benchmark methods (marked with [Benchmark]) in loaded assemblies.
	/// </summary>
	/// <remarks>
	/// BenchmarkDotNet runs benchmarks as standalone .NET processes, not inside
	/// Unity. This class discovers benchmark candidates in the current AppDomain;
	/// executing them is the caller's responsibility (for example, by handing the
	/// discovered candidates to a BenchmarkDotNet runner).
	/// </remarks>
	public static class BenchmarkDiscovery
	{
		private const string BenchmarkAttributeName = "BenchmarkAttribute";

		/// <summary>
		/// A discovered benchmark method.
		/// </summary>
		public struct BenchmarkInfo
		{
			/// <summary>Fully qualified type name.</summary>
			public string TypeName;

			/// <summary>Method name.</summary>
			public string MethodName;

			/// <summary>Display name for the UI.</summary>
			public string DisplayName;

			/// <summary>Whether the method is a baseline benchmark.</summary>
			public bool IsBaseline;
		}

		/// <summary>
		/// Scans all loaded assemblies for methods marked with an attribute
		/// whose name ends with "BenchmarkAttribute".
		/// </summary>
		/// <returns>List of discovered benchmark methods.</returns>
		public static List<BenchmarkInfo> DiscoverBenchmarks()
		{
			var results = new List<BenchmarkInfo>();

			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				// Skip system assemblies
				string name = assembly.GetName().Name;
				if (name.StartsWith("System")
					|| name.StartsWith("Microsoft")
					|| name.StartsWith("mscorlib")
					|| name.StartsWith("netstandard")
					|| name.StartsWith("Unity")
					|| name.StartsWith("UnityEngine")
					|| name.StartsWith("UnityEditor"))
				{
					continue;
				}

				try
				{
					ScanAssembly(assembly, results);
				}
				catch (ReflectionTypeLoadException)
				{
					// Skip assemblies that fail to load
				}
			}

			return results;
		}

		private static void ScanAssembly(
			Assembly assembly,
			List<BenchmarkInfo> results)
		{
			foreach (var type in assembly.GetTypes())
			{
				if (!type.IsClass || type.IsAbstract)
					continue;

				foreach (var method in type.GetMethods(
					BindingFlags.Public | BindingFlags.Instance))
				{
					foreach (var attr in method.GetCustomAttributes(false))
					{
						string attrName = attr.GetType().Name;

						if (attrName == BenchmarkAttributeName)
						{
							bool isBaseline = false;

							// Check for Baseline = true property
							var baselineProp = attr.GetType().GetProperty("Baseline");
							if (baselineProp != null)
							{
								isBaseline = (bool)(baselineProp.GetValue(attr) ?? false);
							}

							results.Add(new BenchmarkInfo
							{
								TypeName = type.FullName,
								MethodName = method.Name,
								DisplayName = $"{type.Name}.{method.Name}",
								IsBaseline = isBaseline,
							});

							break; // One benchmark attribute per method
						}
					}
				}
			}
		}
	}
}
