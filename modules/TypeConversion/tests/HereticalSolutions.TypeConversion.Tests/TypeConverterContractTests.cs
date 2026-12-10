using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.TypeConversion;

using NUnit.Framework;

namespace HereticalSolutions.TypeConversion.Tests
{
	[TestFixture]
	public class TypeConverterContractTests
	{
		private const string BaseNamespace = "HereticalSolutions.TypeConversion";

		[Test]
		public void Type_IsPublicSingleArityGenericInterface()
		{
			var type = typeof(ITypeConverter<>);

			Assert.IsTrue(type.IsInterface);
			Assert.IsTrue(type.IsGenericTypeDefinition);
			Assert.AreEqual(1, type.GetGenericArguments().Length);
			Assert.IsTrue(type.IsVisible);
		}

		[Test]
		public void Type_LivesInBaseNamespaceAndContractsAssembly()
		{
			var type = typeof(ITypeConverter<>);

			Assert.AreEqual(BaseNamespace, type.Namespace);
			Assert.AreEqual("HereticalSolutions.TypeConversion.Interfaces", type.Assembly.GetName().Name);
		}

		[Test]
		public void Type_ExposesExactlyFourPublicMethods()
		{
			var methods = DeclaredMethods();

			Assert.AreEqual(4, methods.Length);
			Assert.AreEqual(2, methods.Count(method => method.Name == "ConvertFromTargetType"));
			Assert.AreEqual(2, methods.Count(method => method.Name == "ConvertToTargetType"));
		}

		[Test]
		public void ConvertFromTargetType_GenericOverload_MatchesSignature()
		{
			var target = TargetParameter();
			var method = SingleGenericMethod("ConvertFromTargetType");
			var parameters = method.GetParameters();

			Assert.AreEqual(typeof(bool), method.ReturnType);
			Assert.AreEqual(1, method.GetGenericArguments().Length);
			Assert.AreEqual(2, parameters.Length);
			Assert.AreEqual(target, parameters[0].ParameterType);
			Assert.IsFalse(parameters[0].IsOut);
			Assert.AreEqual(method.GetGenericArguments()[0], parameters[1].ParameterType.GetElementType());
			Assert.IsTrue(parameters[1].IsOut);
		}

		[Test]
		public void ConvertFromTargetType_NonGenericOverload_MatchesSignature()
		{
			var target = TargetParameter();
			var method = SingleNonGenericMethod("ConvertFromTargetType");
			var parameters = method.GetParameters();

			Assert.AreEqual(typeof(bool), method.ReturnType);
			Assert.AreEqual(3, parameters.Length);
			Assert.AreEqual(typeof(Type), parameters[0].ParameterType);
			Assert.AreEqual(target, parameters[1].ParameterType);
			Assert.AreEqual(typeof(object), parameters[2].ParameterType.GetElementType());
			Assert.IsTrue(parameters[2].IsOut);
		}

		[Test]
		public void ConvertToTargetType_GenericOverload_MatchesSignature()
		{
			var target = TargetParameter();
			var method = SingleGenericMethod("ConvertToTargetType");
			var parameters = method.GetParameters();

			Assert.AreEqual(typeof(bool), method.ReturnType);
			Assert.AreEqual(1, method.GetGenericArguments().Length);
			Assert.AreEqual(2, parameters.Length);
			Assert.AreEqual(method.GetGenericArguments()[0], parameters[0].ParameterType);
			Assert.AreEqual(target, parameters[1].ParameterType.GetElementType());
			Assert.IsTrue(parameters[1].IsOut);
		}

		[Test]
		public void ConvertToTargetType_NonGenericOverload_MatchesSignature()
		{
			var target = TargetParameter();
			var method = SingleNonGenericMethod("ConvertToTargetType");
			var parameters = method.GetParameters();

			Assert.AreEqual(typeof(bool), method.ReturnType);
			Assert.AreEqual(3, parameters.Length);
			Assert.AreEqual(typeof(Type), parameters[0].ParameterType);
			Assert.AreEqual(typeof(object), parameters[1].ParameterType);
			Assert.AreEqual(target, parameters[2].ParameterType.GetElementType());
			Assert.IsTrue(parameters[2].IsOut);
		}

		[Test]
		public void AllSignatureTypes_AreBclOrGenericParameters()
		{
			var types = new List<Type>();

			foreach (var method in DeclaredMethods())
			{
				types.Add(method.ReturnType);

				foreach (var argument in method.GetGenericArguments())
				{
					types.Add(argument);
				}

				foreach (var parameter in method.GetParameters())
				{
					types.Add(parameter.ParameterType.IsByRef
						? parameter.ParameterType.GetElementType()
						: parameter.ParameterType);
				}
			}

			foreach (var type in types)
			{
				Assert.IsTrue(
					type.IsGenericParameter
						|| (type.Namespace != null && type.Namespace.StartsWith("System", StringComparison.Ordinal)),
					type.FullName ?? type.Name);
			}
		}

		[Test]
		public void Assembly_ReferencesNoFirstPartyAssemblies()
		{
			var references = typeof(ITypeConverter<>)
				.Assembly
				.GetReferencedAssemblies()
				.Where(reference => reference.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal))
				.ToArray();

			Assert.AreEqual(0, references.Length);
		}

		private static MethodInfo[] DeclaredMethods()
		{
			return typeof(ITypeConverter<>).GetMethods(
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
		}

		private static Type TargetParameter()
		{
			return typeof(ITypeConverter<>).GetGenericArguments()[0];
		}

		private static MethodInfo SingleGenericMethod(string name)
		{
			return DeclaredMethods()
				.Single(method => method.Name == name && method.IsGenericMethodDefinition);
		}

		private static MethodInfo SingleNonGenericMethod(string name)
		{
			return DeclaredMethods()
				.Single(method => method.Name == name && !method.IsGenericMethodDefinition);
		}
	}
}
