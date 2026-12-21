using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.BlockoutBrush;

using NUnit.Framework;

namespace HereticalSolutions.BlockoutBrush.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the interfaces package: the document-command
	/// and material-catalog seams that the core, the IO layers, and the Unity
	/// adapters bind to. These pin the contract shape (member presence and
	/// signatures) so a rename or a removed member in a future revision fails
	/// here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				method,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				property,
				Is.Not.Null,
				$"'{type.Name}' must expose '{name}'.");

			return property;
		}

		[Test]
		public void DocumentCommandContractExposesTheUndoSurface()
		{
			Type contract = typeof(IDocumentCommand);

			Assert.That(contract.IsInterface, Is.True);

			PropertyInfo description = RequireProperty(contract, nameof(IDocumentCommand.Description));

			Assert.That(description.PropertyType, Is.EqualTo(typeof(string)));
			Assert.That(description.CanRead, Is.True);
			Assert.That(description.CanWrite, Is.False);

			MethodInfo doMethod = RequireMethod(contract, nameof(IDocumentCommand.Do));

			Assert.That(doMethod.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(doMethod.GetParameters(), Is.Empty);

			MethodInfo undoMethod = RequireMethod(contract, nameof(IDocumentCommand.Undo));

			Assert.That(undoMethod.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(undoMethod.GetParameters(), Is.Empty);
		}

		[Test]
		public void MaterialCatalogContractExposesTheEnumerationSurface()
		{
			Type contract = typeof(IMaterialCatalog);

			Assert.That(contract.IsInterface, Is.True);

			PropertyInfo all = RequireProperty(contract, nameof(IMaterialCatalog.All));

			Assert.That(
				all.PropertyType,
				Is.EqualTo(typeof(IEnumerable<MaterialInfo>)));
			Assert.That(all.CanRead, Is.True);
			Assert.That(all.CanWrite, Is.False);

			MethodInfo tryGet = RequireMethod(contract, nameof(IMaterialCatalog.TryGet));

			Assert.That(tryGet.ReturnType, Is.EqualTo(typeof(bool)));

			ParameterInfo[] tryGetParameters = tryGet.GetParameters();

			Assert.That(tryGetParameters.Length, Is.EqualTo(2));
			Assert.That(tryGetParameters[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(tryGetParameters[1].ParameterType.IsByRef, Is.True);
			Assert.That(
				tryGetParameters[1].ParameterType.GetElementType(),
				Is.EqualTo(typeof(MaterialInfo)));

			MethodInfo search = RequireMethod(contract, nameof(IMaterialCatalog.Search));

			Assert.That(
				search.ReturnType,
				Is.EqualTo(typeof(IEnumerable<MaterialInfo>)));

			ParameterInfo[] searchParameters = search.GetParameters();

			Assert.That(searchParameters.Length, Is.EqualTo(2));
			Assert.That(searchParameters[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(searchParameters[1].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(searchParameters[1].HasDefaultValue, Is.True);
			Assert.That(searchParameters[1].DefaultValue, Is.Null);
		}

		[Test]
		public void InterfacesPackageCarriesNoContractImplementations()
		{
			// The interfaces package must stay contract-only: no concrete type
			// in the package may implement one of its contracts (the geometry
			// carriers and the issue record are data; the document command
			// stack and the material catalogs live in the core/adapter
			// packages).
			Assembly package = typeof(IDocumentCommand).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.GreaterThan(0));

			foreach (Type contract in exported.Where(type => type.IsInterface))
			{
				foreach (Type type in exported)
				{
					if (type.IsInterface || type.IsValueType)
					{
						continue;
					}

					Assert.That(
						contract.IsAssignableFrom(type),
						Is.False,
						$"'{type.Name}' implements the '{contract.Name}' contract inside the contracts package.");
				}
			}
		}
	}
}