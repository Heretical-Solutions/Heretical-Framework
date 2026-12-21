using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AssetPipeline.VFS;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.VFS.Tests
{
	/// <summary>
	/// Contract-shape tests for the VFS contracts package. The package carries
	/// no VFS implementation, so every public surface is pinned by reflection.
	/// </summary>
	[TestFixture]
	public class VFSContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IReadOnlyVFS),
			typeof(IVFS),
			typeof(IVFSPersistence),
			typeof(IVFSDentry),
			typeof(IVFSHeader),
			typeof(IVFSInode),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheSixPublicInterfacesInOneNamespace()
		{
			Type[] exported = typeof(IReadOnlyVFS).Assembly.GetExportedTypes();

			Assert.AreEqual(6, exported.Length, "The contracts package must expose exactly six public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.AssetPipeline.VFS"),
				"Every public type must live in the normalized namespace HereticalSolutions.AssetPipeline.VFS.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type == expected);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.IsFalse(actual.IsGenericTypeDefinition, $"{expected.Name} must not be generic.");
			}
		}

		[Test]
		public void IVFS_DerivesFromIReadOnlyVFS()
		{
			Assert.IsTrue(
				typeof(IVFS).GetInterfaces().Contains(typeof(IReadOnlyVFS)),
				"IVFS must derive from IReadOnlyVFS.");
		}

		[Test]
		public void IReadOnlyVFS_PreservesMemberSignatures()
		{
			Type contract = typeof(IReadOnlyVFS);

			Assert.AreEqual(4, DeclaredProperties(contract).Length, "IReadOnlyVFS must declare four properties.");
			AssertProperty(contract, "Name", typeof(string));
			AssertProperty(contract, "IsMounted", typeof(bool));
			AssertProperty(contract, "Header", typeof(IVFSHeader));
			AssertProperty(contract, "Root", typeof(IVFSDentry));

			Assert.AreEqual(9, DeclaredMethods(contract).Length, "IReadOnlyVFS must declare nine methods.");
			AssertMethod(contract, "FileExists", typeof(bool), new[] { typeof(string) });
			AssertMethod(contract, "DirectoryExists", typeof(bool), new[] { typeof(string) });
			AssertOutMethod(contract, "TryGetFile", typeof(bool), typeof(string), typeof(IVFSInode));
			AssertOutMethod(contract, "TryGetDentry", typeof(bool), typeof(string), typeof(IVFSDentry));
			AssertMethod(contract, "ListDirectory", typeof(IReadOnlyList<IVFSDentry>), new[] { typeof(string) });
			AssertMethod(contract, "GetFiles", typeof(IReadOnlyList<string>), new[] { typeof(string), typeof(string) });
			AssertMethod(contract, "GetDirectories", typeof(IReadOnlyList<string>), new[] { typeof(string), typeof(string) });
			AssertOutMethod(contract, "TryReadAllBytes", typeof(bool), typeof(string), typeof(byte[]));
			AssertOutMethod(contract, "TryOpenRead", typeof(bool), typeof(string), typeof(Stream));
		}

		[Test]
		public void IVFS_PreservesDeclaredMemberSignatures()
		{
			Type contract = typeof(IVFS);

			Assert.AreEqual(2, DeclaredProperties(contract).Length, "IVFS must declare two properties beyond IReadOnlyVFS.");
			AssertProperty(contract, "TotalBytesUsed", typeof(long));
			AssertProperty(contract, "TotalCapacity", typeof(long));

			Assert.AreEqual(10, DeclaredMethods(contract).Length, "IVFS must declare ten methods beyond IReadOnlyVFS.");
			AssertOutMethod(contract, "TryCreateDirectory", typeof(bool), typeof(string), typeof(IVFSDentry));
			AssertOutMethod(contract, "TryCreateFile", typeof(bool), typeof(string), typeof(IVFSInode));
			AssertMethod(contract, "TryWriteAllBytes", typeof(bool), new[] { typeof(string), typeof(byte[]) });
			AssertOutMethod(contract, "TryOpenWrite", typeof(bool), typeof(string), typeof(Stream));
			AssertMethod(contract, "TryDeleteFile", typeof(bool), new[] { typeof(string) });
			AssertMethod(contract, "TryDeleteDirectory", typeof(bool), new[] { typeof(string), typeof(bool) });
			AssertMethod(contract, "TryMoveFile", typeof(bool), new[] { typeof(string), typeof(string) });
			AssertMethod(contract, "TryMoveDirectory", typeof(bool), new[] { typeof(string), typeof(string) });
			AssertMethod(contract, "TryCopyFile", typeof(bool), new[] { typeof(string), typeof(string) });
			AssertMethod(contract, "TryRename", typeof(bool), new[] { typeof(string), typeof(string) });
		}

		[Test]
		public void IVFSPersistence_PreservesMemberSignatures()
		{
			Type contract = typeof(IVFSPersistence);

			Assert.AreEqual(0, DeclaredProperties(contract).Length, "IVFSPersistence must declare no properties.");
			Assert.AreEqual(4, DeclaredMethods(contract).Length, "IVFSPersistence must declare four methods.");

			AssertMethod(contract, "Save", typeof(void), new[] { typeof(IVFS), typeof(string) });
			AssertMethod(contract, "Save", typeof(void), new[] { typeof(IVFS), typeof(Stream) });

			MethodInfo loadFromString = SingleMethod(contract, "Load", new[] { typeof(string), typeof(string) });
			MethodInfo loadFromStream = SingleMethod(contract, "Load", new[] { typeof(Stream), typeof(string) });
			Assert.AreEqual(typeof(IVFS), loadFromString.ReturnType);
			Assert.AreEqual(typeof(IVFS), loadFromStream.ReturnType);
			Assert.IsTrue(loadFromString.GetParameters()[1].IsOptional, "Load's name parameter must be optional.");
			Assert.IsTrue(loadFromStream.GetParameters()[1].IsOptional, "Load's name parameter must be optional.");
			Assert.IsNull(loadFromString.GetParameters()[1].DefaultValue);
			Assert.IsNull(loadFromStream.GetParameters()[1].DefaultValue);
		}

		[Test]
		public void IVFSDentry_PreservesMemberSignatures()
		{
			Type contract = typeof(IVFSDentry);

			Assert.AreEqual(0, DeclaredMethods(contract).Length, "IVFSDentry must declare no methods.");
			Assert.AreEqual(5, DeclaredProperties(contract).Length, "IVFSDentry must declare five properties.");
			AssertProperty(contract, "Name", typeof(string));
			AssertProperty(contract, "InodeIndex", typeof(long));
			AssertProperty(contract, "IsDirectory", typeof(bool));
			AssertProperty(contract, "Parent", typeof(IVFSDentry));
			AssertProperty(contract, "Children", typeof(IReadOnlyList<IVFSDentry>));
		}

		[Test]
		public void IVFSHeader_PreservesMemberSignatures()
		{
			Type contract = typeof(IVFSHeader);

			Assert.AreEqual(0, DeclaredMethods(contract).Length, "IVFSHeader must declare no methods.");
			Assert.AreEqual(7, DeclaredProperties(contract).Length, "IVFSHeader must declare seven properties.");
			AssertProperty(contract, "TotalSize", typeof(long));
			AssertProperty(contract, "BlockSize", typeof(long));
			AssertProperty(contract, "InodeCount", typeof(long));
			AssertProperty(contract, "DentryCount", typeof(long));
			AssertProperty(contract, "InodeRegionOffset", typeof(long));
			AssertProperty(contract, "DentryRegionOffset", typeof(long));
			AssertProperty(contract, "DataRegionOffset", typeof(long));
		}

		[Test]
		public void IVFSInode_PreservesMemberSignatures()
		{
			Type contract = typeof(IVFSInode);

			Assert.AreEqual(0, DeclaredMethods(contract).Length, "IVFSInode must declare no methods.");
			Assert.AreEqual(6, DeclaredProperties(contract).Length, "IVFSInode must declare six properties.");
			AssertProperty(contract, "Size", typeof(long));
			AssertProperty(contract, "Permissions", typeof(int));
			AssertProperty(contract, "Owner", typeof(int));
			AssertProperty(contract, "CreatedTimestamp", typeof(DateTime));
			AssertProperty(contract, "ModifiedTimestamp", typeof(DateTime));
			AssertProperty(contract, "DataOffset", typeof(long));
		}

		private static PropertyInfo[] DeclaredProperties(Type contract)
			=> contract.GetProperties().Where(property => property.DeclaringType == contract).ToArray();

		private static MethodInfo[] DeclaredMethods(Type contract)
			=> contract.GetMethods().Where(method => method.DeclaringType == contract && !method.IsSpecialName).ToArray();

		private static MethodInfo SingleMethod(Type contract, string name, Type[] parameterTypes)
		{
			MethodInfo[] matches = DeclaredMethods(contract)
				.Where(method => method.Name == name && method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameterTypes))
				.ToArray();
			Assert.AreEqual(1, matches.Length, $"Exactly one {name} overload must match the pinned parameter types.");
			return matches[0];
		}

		private static void AssertProperty(Type contract, string name, Type expectedType)
		{
			PropertyInfo property = DeclaredProperties(contract).Single(candidate => candidate.Name == name);
			Assert.AreEqual(expectedType, property.PropertyType, $"{contract.Name}.{name} must have type {expectedType}.");
			Assert.IsNull(property.SetMethod, $"{contract.Name}.{name} must be read-only on the contract.");
			Assert.IsTrue(property.GetMethod.IsPublic);
		}

		private static void AssertMethod(Type contract, string name, Type expectedReturnType, Type[] parameterTypes)
		{
			MethodInfo method = SingleMethod(contract, name, parameterTypes);
			Assert.AreEqual(expectedReturnType, method.ReturnType, $"{contract.Name}.{name} must return {expectedReturnType}.");
			Assert.IsTrue(method.IsAbstract, $"{contract.Name}.{name} must be abstract on the contract.");
		}

		private static void AssertOutMethod(Type contract, string name, Type expectedReturnType, Type firstParameterType, Type outParameterType)
		{
			MethodInfo method = SingleMethod(contract, name, new[] { firstParameterType, outParameterType.MakeByRefType() });
			Assert.AreEqual(expectedReturnType, method.ReturnType, $"{contract.Name}.{name} must return {expectedReturnType}.");
			Assert.IsTrue(method.IsAbstract, $"{contract.Name}.{name} must be abstract on the contract.");
			Assert.IsTrue(method.GetParameters()[1].IsOut, $"{contract.Name}.{name} second parameter must be out.");
		}
	}
}