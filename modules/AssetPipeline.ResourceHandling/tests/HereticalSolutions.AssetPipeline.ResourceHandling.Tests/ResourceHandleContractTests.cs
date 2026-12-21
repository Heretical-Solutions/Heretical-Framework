using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AssetPipeline.ResourceHandling;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.ResourceHandling.Tests
{
	/// <summary>
	/// Pure-contract tests for the resource-handle contracts package. The
	/// package carries no implementation, so the surface is pinned by
	/// reflection: generic arity, constraints, member signatures, and
	/// enumeration property types.
	/// </summary>
	[TestFixture]
	public class ResourceHandleContractTests
	{
		[Test]
		public void ContractSurface_ExposesExactlyTheSingleResourceHandleInterface()
		{
			Type[] exported = typeof(
				IResourceHandleRegistry<,>).Assembly.GetExportedTypes();

			CollectionAssert.AreEqual(
				new[] { typeof(IResourceHandleRegistry<,>) },
				exported);

			Assert.AreEqual(
				"HereticalSolutions.AssetPipeline.ResourceHandling",
				typeof(IResourceHandleRegistry<,>).Namespace);
		}

		[Test]
		public void Interface_PinsGenericArityAndConstraints()
		{
			Type contract = typeof(
				IResourceHandleRegistry<,>);

			Assert.IsTrue(
				contract.IsInterface);

			Assert.IsTrue(
				contract.IsGenericTypeDefinition);

			Assert.AreEqual(
				2,
				contract.GetGenericArguments().Length);

			GenericParameterAttributes resourceAttributes = contract
				.GetGenericArguments()[0]
				.GenericParameterAttributes;

			GenericParameterAttributes handleAttributes = contract
				.GetGenericArguments()[1]
				.GenericParameterAttributes;

			Assert.IsTrue(
				resourceAttributes.HasFlag(
					GenericParameterAttributes.ReferenceTypeConstraint));

			Assert.IsFalse(
				handleAttributes.HasFlag(
					GenericParameterAttributes.ReferenceTypeConstraint));

			Assert.IsTrue(
				handleAttributes.HasFlag(
					GenericParameterAttributes.NotNullableValueTypeConstraint));
		}

		[Test]
		public void Interface_PinsMemberSignatures()
		{
			Type contract = typeof(
				IResourceHandleRegistry<,>);

			Type resource = contract.GetGenericArguments()[0];

			Type handle = contract.GetGenericArguments()[1];

			Assert.AreEqual(
				6,
				contract.GetMethods().Count(
					method => !method.IsSpecialName));

			MethodInfo has = contract.GetMethod(
				"Has",
				new[] { handle });

			Assert.IsNotNull(has);
			Assert.AreEqual(
				typeof(bool),
				has.ReturnType);

			MethodInfo get = contract.GetMethod(
				"Get",
				new[] { handle });

			Assert.IsNotNull(get);
			Assert.AreEqual(
				resource,
				get.ReturnType);

			MethodInfo tryGet = contract.GetMethod(
				"TryGet",
				new[] { handle, resource.MakeByRefType() });

			Assert.IsNotNull(tryGet);
			Assert.AreEqual(
				typeof(bool),
				tryGet.ReturnType);
			Assert.IsTrue(
				tryGet.GetParameters()[1].IsOut);

			MethodInfo tryAllocate = contract.GetMethod(
				"TryAllocate",
				new[] { handle.MakeByRefType(), resource.MakeByRefType() });

			Assert.IsNotNull(tryAllocate);
			Assert.AreEqual(
				typeof(bool),
				tryAllocate.ReturnType);
			Assert.IsTrue(
				tryAllocate.GetParameters()[0].IsOut);
			Assert.IsTrue(
				tryAllocate.GetParameters()[1].IsOut);

			MethodInfo remove = contract.GetMethod(
				"Remove",
				new[] { handle });

			Assert.IsNotNull(remove);
			Assert.AreEqual(
				typeof(void),
				remove.ReturnType);

			MethodInfo tryRemove = contract.GetMethod(
				"TryRemove",
				new[] { handle });

			Assert.IsNotNull(tryRemove);
			Assert.AreEqual(
				typeof(bool),
				tryRemove.ReturnType);

			PropertyInfo allHandles = contract.GetProperty(
				"AllHandles");

			Assert.IsNotNull(allHandles);
			Assert.AreEqual(
				typeof(IEnumerable<>).MakeGenericType(handle),
				allHandles.PropertyType);
			Assert.IsNotNull(
				allHandles.GetMethod);
			Assert.IsNull(
				allHandles.SetMethod);

			PropertyInfo allResources = contract.GetProperty(
				"AllResources");

			Assert.IsNotNull(allResources);
			Assert.AreEqual(
				typeof(IEnumerable<>).MakeGenericType(resource),
				allResources.PropertyType);
			Assert.IsNotNull(
				allResources.GetMethod);
			Assert.IsNull(
				allResources.SetMethod);
		}

		[Test]
		public void Interface_ClosesOverReferenceResourceAndValueTypeHandle()
		{
			Type closed = typeof(
				IResourceHandleRegistry<string, int>);

			Assert.IsTrue(
				closed.IsInterface);

			Assert.IsTrue(
				closed.IsGenericType);

			Type[] closedArguments = closed.GetGenericArguments();

			Assert.AreEqual(
				2,
				closedArguments.Length);

			Assert.AreEqual(
				typeof(string),
				closedArguments[0]);

			Assert.AreEqual(
				typeof(int),
				closedArguments[1]);

			MethodInfo get = closed.GetMethod(
				"Get");

			Assert.IsNotNull(get);
			Assert.AreEqual(
				typeof(string),
				get.ReturnType);

			PropertyInfo allHandles = closed.GetProperty(
				"AllHandles");

			Assert.IsNotNull(allHandles);
			Assert.AreEqual(
				typeof(IEnumerable<int>),
				allHandles.PropertyType);
		}
	}
}