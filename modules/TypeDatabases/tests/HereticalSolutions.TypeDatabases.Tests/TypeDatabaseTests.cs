using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.TypeDatabases;
using HereticalSolutions.TypeDatabases.Factories;

using NUnit.Framework;

namespace HereticalSolutions.TypeDatabases.Tests
{
	public sealed class SampleType
	{
	}

	public sealed class OuterFixture
	{
		public sealed class InnerFixture
		{
		}
	}

	[TestFixture]
	public class TypeDatabaseTests
	{
		private static IOneToOneMap<Type, int> NewHashMap()
		{
			return new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<Type, int>();
		}

		private static IOneToOneMap<Type, string> NewFullNameMap()
		{
			return new OneToOneMapFactory(null)
				.BuildDictionaryOneToOneMap<Type, string>();
		}

		private static HashTypeDatabase NewHashDatabase()
		{
			return new HashTypeDatabase(NewHashMap());
		}

		private static FullNameTypeDatabase NewFullNameDatabase()
		{
			return new FullNameTypeDatabase(NewFullNameMap());
		}

		private static TypeDatabaseFactory NewFactory()
		{
			return new TypeDatabaseFactory(new OneToOneMapFactory(null));
		}

		private static Type EmitSameFullNameType(string fullName)
		{
			AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(
				new AssemblyName("TdCollisionAssembly" + Guid.NewGuid().ToString("N")),
				AssemblyBuilderAccess.Run);

			ModuleBuilder module = assembly.DefineDynamicModule("Main");

			TypeBuilder builder = module.DefineType(
				fullName,
				TypeAttributes.Public | TypeAttributes.Class);

			return builder.CreateType();
		}

		// ---------- HashTypeDatabase ----------

		[Test]
		public void Hash_TryAdd_AddsBothSides()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.HasType(typeof(string)));
			Assert.IsTrue(database.TryGetIDByType(typeof(string), out int id));
			Assert.IsTrue(database.HasTypeID(id));
			Assert.IsTrue(database.TryGetTypeByID(id, out Type back));
			Assert.AreSame(typeof(string), back);
			Assert.IsTrue(database.AllTypes.Contains(typeof(string)));
			Assert.IsTrue(database.AllTypeIDs.Contains(id));
			Assert.AreEqual(database.AllTypes.Count(), database.AllTypeIDs.Count());
		}

		[Test]
		public void Hash_TryAdd_ReturnsFalse_ForDuplicate()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsFalse(database.TryAdd(typeof(string)));
			Assert.AreEqual(1, database.AllTypes.Count());
			Assert.AreEqual(1, database.AllTypeIDs.Count());
		}

		[Test]
		public void Hash_TryAdd_ReturnsFalse_ForRightCollision_AndRollsBack()
		{
			HashTypeDatabase database = NewHashDatabase();

			Type first = EmitSameFullNameType("TdCollision.SameName");
			Type second = EmitSameFullNameType("TdCollision.SameName");

			Assert.AreNotSame(first, second);
			Assert.AreEqual(first.FullName, second.FullName);

			Assert.IsTrue(database.TryAdd(first));

			Assert.IsFalse(database.TryAdd(second));

			Assert.IsFalse(database.HasType(second));
			Assert.IsTrue(database.HasType(first));

			Assert.IsTrue(database.TryGetIDByType(first, out int id));
			Assert.IsTrue(database.HasTypeID(id));
			Assert.IsTrue(database.TryGetTypeByID(id, out Type back));
			Assert.AreSame(first, back);
		}

		[Test]
		public void Hash_TryAdd_GenericInstantiation_RoundTrips()
		{
			HashTypeDatabase database = NewHashDatabase();

			Type type = typeof(Dictionary<string, int>);

			Assert.IsNotNull(type.FullName);
			Assert.IsTrue(type.FullName.Contains("["));
			Assert.IsTrue(type.FullName.Contains("`"));

			Assert.IsTrue(database.TryAdd(type));
			Assert.IsTrue(database.HasType(type));
			Assert.IsTrue(database.TryGetIDByType(type, out int id));
			Assert.IsTrue(database.HasTypeID(id));
			Assert.IsTrue(database.TryGetTypeByID(id, out Type back));
			Assert.AreSame(type, back);
		}

		[Test]
		public void Hash_TryAdd_NestedType_RoundTrips()
		{
			HashTypeDatabase database = NewHashDatabase();

			Type type = typeof(OuterFixture.InnerFixture);

			Assert.IsNotNull(type.FullName);
			Assert.IsTrue(type.FullName.Contains("+"));

			Assert.IsTrue(database.TryAdd(type));
			Assert.IsTrue(database.HasType(type));
			Assert.IsTrue(database.TryGetIDByType(type, out int id));
			Assert.IsTrue(database.HasTypeID(id));
		}

		[Test]
		public void Hash_TryAdd_NullFullName_Throws()
		{
			HashTypeDatabase database = NewHashDatabase();

			Type genericParameter = typeof(List<>).GetGenericArguments()[0];

			Assert.IsNull(genericParameter.FullName);
			Assert.Throws<NullReferenceException>(() => database.TryAdd(genericParameter));
		}

		[Test]
		public void Hash_TryRemove_ClearsBothSides()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.TryGetIDByType(typeof(string), out int id));

			Assert.IsTrue(database.TryRemove(typeof(string)));

			Assert.IsFalse(database.HasType(typeof(string)));
			Assert.IsFalse(database.HasTypeID(id));
			Assert.AreEqual(0, database.AllTypes.Count());
		}

		[Test]
		public void Hash_TryRemove_Absent_ReturnsFalse()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsFalse(database.TryRemove(typeof(string)));
		}

		[Test]
		public void Hash_UnknownLookups_ReturnFalse()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsFalse(database.HasType(typeof(string)));
			Assert.IsFalse(database.HasTypeID(12345));
			Assert.IsFalse(database.TryGetIDByType(typeof(string), out int _));
			Assert.IsFalse(database.TryGetTypeByID(12345, out Type _));
		}

		[Test]
		public void Hash_AllTypesAndAllTypeIDs_AreOneToOne()
		{
			HashTypeDatabase database = NewHashDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.TryAdd(typeof(int)));
			Assert.IsTrue(database.TryAdd(typeof(SampleType)));

			List<Type> types = database.AllTypes.ToList();
			List<int> ids = database.AllTypeIDs.ToList();

			Assert.AreEqual(3, types.Count);
			Assert.AreEqual(3, ids.Count);

			foreach (Type type in types)
			{
				Assert.IsTrue(database.TryGetIDByType(type, out int id));
				Assert.IsTrue(ids.Contains(id));
			}
		}

		[Test]
		public void Hash_InterfaceDispatch_Works()
		{
			ITypeDatabase<int> database = NewHashDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.HasType(typeof(string)));
			Assert.IsTrue(database.TryRemove(typeof(string)));
			Assert.IsFalse(database.HasType(typeof(string)));
		}

		[Test]
		public void Hash_ManyTypes_AllRoundTrip()
		{
			HashTypeDatabase database = NewHashDatabase();

			List<Type> types = typeof(TypeDatabaseTests).Assembly
				.GetTypes()
				.Where(type => type.FullName != null)
				.Take(50)
				.ToList();

			int added = 0;

			foreach (Type type in types)
			{
				if (database.TryAdd(type))
				{
					added++;
				}
			}

			Assert.Greater(added, 0);

			foreach (Type type in types)
			{
				if (!database.HasType(type))
				{
					continue;
				}

				Assert.IsTrue(database.TryGetIDByType(type, out int id));
				Assert.IsTrue(database.HasTypeID(id));
				Assert.IsTrue(database.TryGetTypeByID(id, out Type back));
				Assert.AreSame(type, back);
			}
		}

		// ---------- FullNameTypeDatabase ----------

		[Test]
		public void FullName_TryAdd_AddsBothSides()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.HasType(typeof(string)));
			Assert.IsTrue(database.TryGetIDByType(typeof(string), out string name));
			Assert.AreEqual(typeof(string).FullName, name);
			Assert.IsTrue(database.HasTypeID(name));
			Assert.IsTrue(database.TryGetTypeByID(name, out Type back));
			Assert.AreSame(typeof(string), back);
			Assert.IsTrue(database.AllTypes.Contains(typeof(string)));
			Assert.IsTrue(database.AllTypeIDs.Contains(name));
		}

		[Test]
		public void FullName_TryAdd_ReturnsFalse_ForDuplicate()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsFalse(database.TryAdd(typeof(string)));
			Assert.AreEqual(1, database.AllTypes.Count());
		}

		[Test]
		public void FullName_TryAdd_NullFullName_Throws_AndRetainsLeftEntry()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Type genericParameter = typeof(List<>).GetGenericArguments()[0];

			Assert.IsNull(genericParameter.FullName);
			Assert.Throws<ArgumentNullException>(() => database.TryAdd(genericParameter));

			// The underlying map adds the left entry before the null right key throws, so the
			// partial mutation is observable: the type is present with a null identifier.
			Assert.IsTrue(database.HasType(genericParameter));
			Assert.IsTrue(database.TryGetIDByType(genericParameter, out string id));
			Assert.IsNull(id);
		}

		[Test]
		public void FullName_TryRemove_ClearsBothSides()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.TryGetIDByType(typeof(string), out string name));

			Assert.IsTrue(database.TryRemove(typeof(string)));

			Assert.IsFalse(database.HasType(typeof(string)));
			Assert.IsFalse(database.HasTypeID(name));
			Assert.AreEqual(0, database.AllTypes.Count());
		}

		[Test]
		public void FullName_TryRemove_Absent_ReturnsFalse()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsFalse(database.TryRemove(typeof(string)));
		}

		[Test]
		public void FullName_UnknownLookups_ReturnFalse()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsFalse(database.HasType(typeof(string)));
			Assert.IsFalse(database.HasTypeID("Some.Unknown.Type"));
			Assert.IsFalse(database.TryGetIDByType(typeof(string), out string _));
			Assert.IsFalse(database.TryGetTypeByID("Some.Unknown.Type", out Type _));
		}

		[Test]
		public void FullName_AllTypesAndAllTypeIDs_AreOneToOne()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.TryAdd(typeof(int)));
			Assert.IsTrue(database.TryAdd(typeof(SampleType)));

			List<Type> types = database.AllTypes.ToList();
			List<string> names = database.AllTypeIDs.ToList();

			Assert.AreEqual(3, types.Count);
			Assert.AreEqual(3, names.Count);

			foreach (Type type in types)
			{
				Assert.IsTrue(database.TryGetIDByType(type, out string name));
				Assert.AreEqual(type.FullName, name);
			}
		}

		[Test]
		public void FullName_InterfaceDispatch_Works()
		{
			ITypeDatabase<string> database = NewFullNameDatabase();

			Assert.IsTrue(database.TryAdd(typeof(string)));
			Assert.IsTrue(database.HasType(typeof(string)));
			Assert.IsTrue(database.TryRemove(typeof(string)));
			Assert.IsFalse(database.HasType(typeof(string)));
		}

		[Test]
		public void FullName_GenericInstantiation_RoundTrips()
		{
			FullNameTypeDatabase database = NewFullNameDatabase();

			Type type = typeof(Dictionary<string, int>);

			Assert.IsTrue(database.TryAdd(type));
			Assert.IsTrue(database.HasTypeID(type.FullName));
			Assert.IsTrue(database.TryGetTypeByID(type.FullName, out Type back));
			Assert.AreSame(type, back);
		}

		// ---------- TypeDatabaseFactory ----------

		[Test]
		public void Factory_BuildHash_NonEmpty_AndContainsKnownTypes()
		{
			HashTypeDatabase database = NewFactory().BuildHashTypeDatabase();

			Assert.Greater(database.AllTypes.Count(), 0);
			Assert.IsTrue(database.HasType(typeof(SampleType)));
			Assert.IsTrue(database.HasType(typeof(string)));
		}

		[Test]
		public void Factory_BuildHash_EntriesRoundTrip()
		{
			HashTypeDatabase database = NewFactory().BuildHashTypeDatabase();

			int checkedCount = 0;

			foreach (Type type in database.AllTypes.Take(100))
			{
				Assert.IsTrue(database.TryGetIDByType(type, out int id));
				Assert.IsTrue(database.HasTypeID(id));
				Assert.IsTrue(database.TryGetTypeByID(id, out Type back));
				Assert.AreSame(type, back);
				checkedCount++;
			}

			Assert.Greater(checkedCount, 0);
		}

		[Test]
		public void Factory_BuildHash_SecondBuild_IsIdempotentPerType()
		{
			TypeDatabaseFactory factory = NewFactory();

			factory.BuildHashTypeDatabase();

			HashTypeDatabase database = factory.BuildHashTypeDatabase();

			Assert.IsTrue(database.HasType(typeof(SampleType)));

			int before = database.AllTypes.Count();

			Assert.IsFalse(database.TryAdd(typeof(SampleType)));
			Assert.AreEqual(before, database.AllTypes.Count());
		}

		[Test]
		public void Factory_BuildFullName_NonEmpty_AndContainsKnownTypes()
		{
			FullNameTypeDatabase database = NewFactory().BuildFullNameTypeDatabase();

			Assert.Greater(database.AllTypes.Count(), 0);
			Assert.IsTrue(database.HasType(typeof(SampleType)));
			Assert.IsTrue(database.HasType(typeof(string)));
		}

		[Test]
		public void Factory_BuildFullName_EntriesRoundTrip()
		{
			FullNameTypeDatabase database = NewFactory().BuildFullNameTypeDatabase();

			int checkedCount = 0;

			foreach (Type type in database.AllTypes.Take(100))
			{
				Assert.IsTrue(database.TryGetIDByType(type, out string name));
				Assert.AreEqual(type.FullName, name);
				Assert.IsTrue(database.HasTypeID(name));
				Assert.IsTrue(database.TryGetTypeByID(name, out Type back));
				Assert.AreSame(type, back);
				checkedCount++;
			}

			Assert.Greater(checkedCount, 0);
		}

		[Test]
		public void Factory_BuildFullName_SecondBuild_IsIdempotentPerType()
		{
			TypeDatabaseFactory factory = NewFactory();

			factory.BuildFullNameTypeDatabase();

			FullNameTypeDatabase database = factory.BuildFullNameTypeDatabase();

			Assert.IsTrue(database.HasType(typeof(SampleType)));

			int before = database.AllTypes.Count();

			Assert.IsFalse(database.TryAdd(typeof(SampleType)));
			Assert.AreEqual(before, database.AllTypes.Count());
		}

		[Test]
		public void Factory_NullLoggerResolver_IsAccepted()
		{
			TypeDatabaseFactory factory = new TypeDatabaseFactory(new OneToOneMapFactory(null));

			Assert.DoesNotThrow(() => factory.BuildHashTypeDatabase());
			Assert.DoesNotThrow(() => factory.BuildFullNameTypeDatabase());
		}

		[Test]
		public void Factory_BuildsIndependentDatabases()
		{
			TypeDatabaseFactory factory = NewFactory();

			HashTypeDatabase first = factory.BuildHashTypeDatabase();
			HashTypeDatabase second = factory.BuildHashTypeDatabase();

			Assert.IsTrue(first.TryRemove(typeof(SampleType)));

			Assert.IsFalse(first.HasType(typeof(SampleType)));
			Assert.IsTrue(second.HasType(typeof(SampleType)));
		}

		// ---------- TypeHelpers ----------

		[Test]
		public void TypeHelpers_ReturnsNonEmpty_AndContainsKnownTypes()
		{
			HereticalSolutions.TypeHelpers.GetAllTypesInAllAssemblies(out Type[] types);

			Assert.IsNotNull(types);
			Assert.Greater(types.Length, 0);
			Assert.IsTrue(types.Contains(typeof(string)));
			Assert.IsTrue(types.Contains(typeof(SampleType)));
		}

		[Test]
		public void TypeHelpers_ReturnsNoNullEntries()
		{
			HereticalSolutions.TypeHelpers.GetAllTypesInAllAssemblies(out Type[] types);

			Assert.IsFalse(types.Any(type => type == null));
		}

		[Test]
		public void TypeHelpers_IsDeclaredInRootNamespace()
		{
			Assert.AreEqual("HereticalSolutions", typeof(HereticalSolutions.TypeHelpers).Namespace);
			Assert.AreEqual("HereticalSolutions.TypeHelpers", typeof(HereticalSolutions.TypeHelpers).FullName);
		}

		// ---------- Contract shape ----------

		[Test]
		public void Contract_ITypeDatabase_IsInterfaceWithExpectedMembers()
		{
			Type contract = typeof(ITypeDatabase<>);

			Assert.IsTrue(contract.IsInterface);
			Assert.IsTrue(contract.IsGenericTypeDefinition);

			List<string> methodNames = contract.GetMethods().Select(method => method.Name).ToList();

			Assert.Contains("HasType", methodNames);
			Assert.Contains("HasTypeID", methodNames);
			Assert.Contains("TryGetIDByType", methodNames);
			Assert.Contains("TryGetTypeByID", methodNames);
			Assert.Contains("TryAdd", methodNames);
			Assert.Contains("TryRemove", methodNames);

			Assert.IsNotNull(contract.GetProperty("AllTypes"));
			Assert.IsNotNull(contract.GetProperty("AllTypeIDs"));

			MethodInfo tryAdd = contract.GetMethod("TryAdd");

			Assert.AreEqual(typeof(bool), tryAdd.ReturnType);
			Assert.AreEqual(typeof(Type), tryAdd.GetParameters()[0].ParameterType);

			MethodInfo tryGetIDByType = contract.GetMethod("TryGetIDByType");
			ParameterInfo[] parameters = tryGetIDByType.GetParameters();

			Assert.AreEqual(typeof(Type), parameters[0].ParameterType);
			Assert.IsTrue(parameters[1].IsOut);
		}

		[Test]
		public void Contract_BothImplementationsImplementITypeDatabase()
		{
			Assert.IsTrue(typeof(ITypeDatabase<int>).IsAssignableFrom(typeof(HashTypeDatabase)));
			Assert.IsTrue(typeof(ITypeDatabase<string>).IsAssignableFrom(typeof(FullNameTypeDatabase)));
		}

		[Test]
		public void Hash_And_FullName_AreIndependent()
		{
			HashTypeDatabase hash = NewHashDatabase();
			FullNameTypeDatabase fullName = NewFullNameDatabase();

			Assert.IsTrue(hash.TryAdd(typeof(string)));
			Assert.IsFalse(fullName.HasType(typeof(string)));
		}
	}
}
