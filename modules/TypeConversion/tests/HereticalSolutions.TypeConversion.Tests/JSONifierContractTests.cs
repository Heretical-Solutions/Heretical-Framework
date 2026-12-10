using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.TypeConversion.JSON;

using NUnit.Framework;

namespace HereticalSolutions.TypeConversion.Tests
{
	[TestFixture]
	public class JSONifierContractTests
	{
		[Test]
		public void IJSONifier_IsPublicInterfaceInContractAssembly()
		{
			Type contract = typeof(
				IJSONifier);

			Assert.IsTrue(
				contract.IsInterface);

			Assert.IsFalse(
				contract.IsPublic == false);

			Assert.AreEqual(
				"HereticalSolutions.TypeConversion.JSON.Interfaces",
				contract.Assembly.GetName().Name);

			Assert.AreEqual(
				"HereticalSolutions.TypeConversion.JSON",
				contract.Namespace);
		}

		[Test]
		public void IJSONifier_DeclaresExactlyTheFourConversionMembers()
		{
			MethodInfo[] methods = typeof(
					IJSONifier)
				.GetMethods(BindingFlags.Public | BindingFlags.Instance);

			Assert.AreEqual(
				4,
				methods.Length);

			CollectionAssert.Contains(
				methods.Select(
					m => m.Name),
				nameof(IJSONifier.ToJSON));

			Assert.AreEqual(
				3,
				methods.Count(
					m => m.Name == nameof(IJSONifier.TryFromJSON)));
		}

		[Test]
		public void JSONifier_ImplementsTheContract()
		{
			Assert.IsTrue(
				typeof(
					JSONifier)
					.GetInterfaces()
					.Contains(
						typeof(
							IJSONifier)));
		}

		[Test]
		public void JSONifier_Constructor_TakesSerializerAndMedium()
		{
			ConstructorInfo constructor = typeof(
					JSONifier)
				.GetConstructors()
				.Single();

			Assert.AreEqual(
				2,
				constructor.GetParameters().Length);

			Assert.AreEqual(
				typeof(
					HereticalSolutions.Persistence.ISerializer),
				constructor.GetParameters()[0].ParameterType);

			Assert.AreEqual(
				typeof(
					HereticalSolutions.Persistence.ISerializationMedium),
				constructor.GetParameters()[1].ParameterType);
		}
	}
}