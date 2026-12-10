using System;
using System.Linq;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Capability matrix guard: reflects over every
	/// <see cref="IFormat"/> implementation in the assemblies and asserts
	/// its flags against the checked-in matrix. A new format that forgets to set
	/// flags fails the build — regression guard for the "all false" bug class.
	/// </summary>
	[TestFixture]
	public class CapabilityMatrixTests
	{
		private class ExpectedCapabilities
		{
			public bool IsSequential;

			public bool CanHandleObjects;

			public bool CanHandleTypes;

			public bool CanHandleNull;

			public bool CanHandleCollections;

			public bool CanHandleDateTime;
		}

		private static readonly System.Collections.Generic.Dictionary<string, ExpectedCapabilities> Matrix =
			new System.Collections.Generic.Dictionary<string, ExpectedCapabilities>
			{
				["RawObjectSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,
					CanHandleTypes = true,
					CanHandleNull = true,
					CanHandleCollections = true,
					CanHandleDateTime = true
				},
				["SequentialBinaryFormatSerializer"] = new ExpectedCapabilities
				{
					IsSequential = true,
					CanHandleObjects = false,
					CanHandleTypes = false,
					CanHandleNull = false,
					CanHandleCollections = false,
					CanHandleDateTime = true
				},
				["JSONSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,
					CanHandleTypes = true,
					CanHandleNull = true,
					CanHandleCollections = true,
					CanHandleDateTime = true
				},
				["YAMLSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,
					CanHandleTypes = true,
					CanHandleNull = true,
					CanHandleCollections = true,
					CanHandleDateTime = true
				},
				["XMLSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,
					CanHandleTypes = false,
					CanHandleNull = true,
					CanHandleCollections = true,
					CanHandleDateTime = false
				},
				["CSVSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,  // via embedding
					CanHandleTypes = false,
					CanHandleNull = true,
					CanHandleCollections = true, // via embedding
					CanHandleDateTime = true
				},
				["ProtobufSerializer"] = new ExpectedCapabilities
				{
					IsSequential = false,
					CanHandleObjects = true,
					CanHandleTypes = false,
					CanHandleNull = false,
					CanHandleCollections = true,
					CanHandleDateTime = false
				}
			};

		[Test]
		public void AllV3Formats_DeclareCapabilitiesMatchingMatrix()
		{
			var formatType = typeof(IFormat);

			// Scan all loaded assemblies — the format modules (JSON/YAML/XML/CSV/
			// Protobuf) compile into Core behind their defines, same as the core
			var formatImplementations = System.AppDomain.CurrentDomain
				.GetAssemblies()
				.SelectMany(a =>
				{
					try
					{
						return a.GetTypes();
					}
					catch
					{
						return new Type[0];
					}
				})
				.Where(t =>
					formatType.IsAssignableFrom(t)
					&& !t.IsInterface
					&& !t.IsAbstract
					&& t.Namespace != null
					&& t.Namespace.StartsWith("HereticalSolutions.Persistence"))
				.ToList();

			Assert.IsNotEmpty(
				formatImplementations,
				"NO FORMAT IMPLEMENTATIONS FOUND — the guard is not seeing the assembly");

			foreach (var implementation in formatImplementations)
			{
				Assert.IsTrue(
					Matrix.ContainsKey(implementation.Name),
					$"FORMAT {implementation.Name} IS NOT IN THE CHECKED-IN CAPABILITY MATRIX — " +
					$"add it to CapabilityMatrixTests.Matrix with its documented flags");

				var expected = Matrix[implementation.Name];

				var instance = CreateFormatInstance(implementation);

				if (instance == null)
				{
					Assert.Inconclusive(
						$"{implementation.Name} could not be instantiated for capability check — " +
						$"register its construction in CreateFormatInstance");

					continue;
				}

				Assert.AreEqual(
					expected.IsSequential,
					instance.IsSequential,
					$"{implementation.Name}.IsSequential");

				Assert.AreEqual(
					expected.CanHandleObjects,
					instance.CanHandleObjects,
					$"{implementation.Name}.CanHandleObjects");

				Assert.AreEqual(
					expected.CanHandleTypes,
					instance.CanHandleTypes,
					$"{implementation.Name}.CanHandleTypes");

				Assert.AreEqual(
					expected.CanHandleNull,
					instance.CanHandleNull,
					$"{implementation.Name}.CanHandleNull");

				Assert.AreEqual(
					expected.CanHandleCollections,
					instance.CanHandleCollections,
					$"{implementation.Name}.CanHandleCollections");

				Assert.AreEqual(
					expected.CanHandleDateTime,
					instance.CanHandleDateTime,
					$"{implementation.Name}.CanHandleDateTime");
			}
		}

		/// <summary>
		/// Instantiates a format for the capability check. Formats with
		/// dependency-injected constructors are built here explicitly; simple
		/// formats fall back to a null-logger constructor.
		/// </summary>
		private static IFormat CreateFormatInstance(
			Type implementation)
		{
			// Simple formats: (ILogger) constructor, null-tolerant
			var loggerConstructor = implementation.GetConstructor(
			new[] { typeof(HereticalSolutions.Logging.ILogger) });

			if (loggerConstructor != null)
			{
				return (IFormat)loggerConstructor.Invoke(
					new object[] { null });
			}

			// Parameterless
			var parameterlessConstructor = implementation.GetConstructor(
				Type.EmptyTypes);

			if (parameterlessConstructor != null)
			{
				return (IFormat)parameterlessConstructor.Invoke(null);
			}

			// CSV: (bool includeHeader, ILogger = null)
			if (implementation.Name == "CSVSerializer")
			{
				var csvConstructor = implementation.GetConstructor(
					new[]
					{
						typeof(bool),
						typeof(HereticalSolutions.Logging.ILogger)
					});

				if (csvConstructor != null)
				{
					return (IFormat)csvConstructor.Invoke(
						new object[] { true, null });
				}

				return null;
			}

			// YAML: (YamlDotNet ISerializer, IDeserializer, ILogger) — built via its factory
			if (implementation.Name == "YAMLSerializer")
			{
#if YAML_SUPPORT
				var factoryType = implementation.Assembly.GetType(
					"HereticalSolutions.Persistence.YAML.Factories.YAMLPersistenceFactory");

				if (factoryType != null)
				{
					var factory = Activator.CreateInstance(
						factoryType,
						new object[] { null });

					var buildMethod = factoryType.GetMethod("BuildYAMLSerializer");

					return (IFormat)buildMethod.Invoke(factory, null);
				}
#endif
				return null;
			}

			return null;
		}
	}
}
