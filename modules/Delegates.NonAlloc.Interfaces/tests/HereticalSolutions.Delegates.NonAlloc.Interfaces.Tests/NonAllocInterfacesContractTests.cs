using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Delegates.NonAlloc;

using NUnit.Framework;

namespace HereticalSolutions.Delegates.NonAlloc.Interfaces.Tests
{
	[TestFixture]
	public class NonAllocInterfacesContractTests
	{
		private const string BaseNamespace = "HereticalSolutions.Delegates.NonAlloc";
		private const string ContractsAssembly = "HereticalSolutions.Delegates.NonAlloc.Interfaces";

		private static readonly Type[] AllContracts =
		{
			typeof(IInvokableNoArgs),
			typeof(IInvokableSingleArg),
			typeof(IInvokableMultipleArgs),
			typeof(IInvokableSingleArgGeneric<>),
			typeof(INonAllocSubscribable),
			typeof(INonAllocSubscription),
			typeof(INonAllocSubscriptionContext<>),
		};

		[Test]
		public void AllSevenContracts_AreVisibleInterfaces()
		{
			foreach (var type in AllContracts)
			{
				Assert.IsTrue(type.IsInterface, type.Name);
				Assert.IsTrue(type.IsVisible, type.Name);
			}

			Assert.IsFalse(typeof(IInvokableNoArgs).IsGenericTypeDefinition);
			Assert.IsFalse(typeof(IInvokableSingleArg).IsGenericTypeDefinition);
			Assert.IsFalse(typeof(IInvokableMultipleArgs).IsGenericTypeDefinition);
			Assert.IsFalse(typeof(INonAllocSubscribable).IsGenericTypeDefinition);
			Assert.IsFalse(typeof(INonAllocSubscription).IsGenericTypeDefinition);
			Assert.IsTrue(typeof(IInvokableSingleArgGeneric<>).IsGenericTypeDefinition);
			Assert.IsTrue(typeof(INonAllocSubscriptionContext<>).IsGenericTypeDefinition);
			Assert.AreEqual(1, typeof(IInvokableSingleArgGeneric<>).GetGenericArguments().Length);
			Assert.AreEqual(1, typeof(INonAllocSubscriptionContext<>).GetGenericArguments().Length);
		}

		[Test]
		public void AllContracts_LiveInBaseNamespaceAndContractsAssembly()
		{
			foreach (var type in AllContracts)
			{
				Assert.AreEqual(BaseNamespace, type.Namespace, type.Name);
				Assert.AreEqual(ContractsAssembly, type.Assembly.GetName().Name, type.Name);
			}
		}

		[Test]
		public void IInvokableNoArgs_ExposesExactlyParameterlessInvoke()
		{
			var methods = DeclaredMethods(typeof(IInvokableNoArgs));

			Assert.AreEqual(1, methods.Length);
			Assert.AreEqual("Invoke", methods[0].Name);
			Assert.AreEqual(typeof(void), methods[0].ReturnType);
			Assert.AreEqual(0, methods[0].GetParameters().Length);
			Assert.AreEqual(0, DeclaredProperties(typeof(IInvokableNoArgs)).Length);
		}

		[Test]
		public void IInvokableMultipleArgs_ExposesExactlyObjectArrayInvoke()
		{
			var methods = DeclaredMethods(typeof(IInvokableMultipleArgs));

			Assert.AreEqual(1, methods.Length);
			Assert.AreEqual("Invoke", methods[0].Name);
			Assert.AreEqual(typeof(void), methods[0].ReturnType);

			var parameters = methods[0].GetParameters();
			Assert.AreEqual(1, parameters.Length);
			Assert.IsTrue(parameters[0].ParameterType.IsArray);
			Assert.AreEqual(typeof(object), parameters[0].ParameterType.GetElementType());
			Assert.AreEqual(0, DeclaredProperties(typeof(IInvokableMultipleArgs)).Length);
		}

		[Test]
		public void IInvokableSingleArg_MatchesSourceSignature()
		{
			var properties = DeclaredProperties(typeof(IInvokableSingleArg));
			Assert.AreEqual(1, properties.Length);
			Assert.AreEqual("ValueType", properties[0].Name);
			Assert.AreEqual(typeof(Type), properties[0].PropertyType);
			Assert.IsNotNull(properties[0].GetMethod);
			Assert.IsNull(properties[0].SetMethod);

			var methods = DeclaredMethods(typeof(IInvokableSingleArg));
			Assert.AreEqual(2, methods.Length);

			var generic = methods.Single(method => method.IsGenericMethodDefinition);
			Assert.AreEqual("Invoke", generic.Name);
			Assert.AreEqual(1, generic.GetGenericArguments().Length);
			Assert.AreEqual(typeof(void), generic.ReturnType);
			var genericParameters = generic.GetParameters();
			Assert.AreEqual(1, genericParameters.Length);
			Assert.AreEqual(generic.GetGenericArguments()[0], genericParameters[0].ParameterType);

			var erased = methods.Single(method => !method.IsGenericMethodDefinition);
			Assert.AreEqual("Invoke", erased.Name);
			Assert.AreEqual(typeof(void), erased.ReturnType);
			var erasedParameters = erased.GetParameters();
			Assert.AreEqual(2, erasedParameters.Length);
			Assert.AreEqual(typeof(Type), erasedParameters[0].ParameterType);
			Assert.AreEqual(typeof(object), erasedParameters[1].ParameterType);
		}

		[Test]
		public void IInvokableSingleArgGeneric_MatchesSourceSignature()
		{
			var value = typeof(IInvokableSingleArgGeneric<>).GetGenericArguments()[0];
			var methods = DeclaredMethods(typeof(IInvokableSingleArgGeneric<>));

			Assert.AreEqual(2, methods.Length);
			Assert.AreEqual(0, DeclaredProperties(typeof(IInvokableSingleArgGeneric<>)).Length);

			foreach (var method in methods)
			{
				Assert.AreEqual("Invoke", method.Name);
				Assert.AreEqual(typeof(void), method.ReturnType);

				var parameters = method.GetParameters();
				Assert.AreEqual(1, parameters.Length);
				Assert.IsTrue(
					parameters[0].ParameterType == value
						|| parameters[0].ParameterType == typeof(object),
					parameters[0].ParameterType.ToString());
			}

			Assert.IsTrue(methods.Any(method => method.GetParameters()[0].ParameterType == value));
			Assert.IsTrue(methods.Any(method => method.GetParameters()[0].ParameterType == typeof(object)));
		}

		[Test]
		public void INonAllocSubscribable_MatchesSourceSignature()
		{
			var properties = DeclaredProperties(typeof(INonAllocSubscribable));
			Assert.AreEqual(1, properties.Length);
			Assert.AreEqual("AllSubscriptions", properties[0].Name);
			Assert.AreEqual(
				typeof(IEnumerable<>).MakeGenericType(typeof(INonAllocSubscription)),
				properties[0].PropertyType);
			Assert.IsNotNull(properties[0].GetMethod);
			Assert.IsNull(properties[0].SetMethod);

			var methods = DeclaredMethods(typeof(INonAllocSubscribable));
			Assert.AreEqual(3, methods.Length);

			foreach (var name in new[] { "Subscribe", "Unsubscribe" })
			{
				var method = methods.Single(candidate => candidate.Name == name);
				Assert.AreEqual(typeof(bool), method.ReturnType);
				var parameters = method.GetParameters();
				Assert.AreEqual(1, parameters.Length);
				Assert.AreEqual(typeof(INonAllocSubscription), parameters[0].ParameterType);
			}

			var unsubscribeAll = methods.Single(method => method.Name == "UnsubscribeAll");
			Assert.AreEqual(typeof(void), unsubscribeAll.ReturnType);
			Assert.AreEqual(0, unsubscribeAll.GetParameters().Length);
		}

		[Test]
		public void INonAllocSubscription_MatchesSourceSignature()
		{
			var properties = DeclaredProperties(typeof(INonAllocSubscription));
			Assert.AreEqual(1, properties.Length);
			Assert.AreEqual("Active", properties[0].Name);
			Assert.AreEqual(typeof(bool), properties[0].PropertyType);
			Assert.IsNotNull(properties[0].GetMethod);
			Assert.IsNull(properties[0].SetMethod);

			var methods = DeclaredMethods(typeof(INonAllocSubscription));
			Assert.AreEqual(2, methods.Length);

			var subscribe = methods.Single(method => method.Name == "Subscribe");
			Assert.AreEqual(typeof(bool), subscribe.ReturnType);
			var subscribeParameters = subscribe.GetParameters();
			Assert.AreEqual(1, subscribeParameters.Length);
			Assert.AreEqual(typeof(INonAllocSubscribable), subscribeParameters[0].ParameterType);

			var unsubscribe = methods.Single(method => method.Name == "Unsubscribe");
			Assert.AreEqual(typeof(bool), unsubscribe.ReturnType);
			Assert.AreEqual(0, unsubscribe.GetParameters().Length);
		}

		[Test]
		public void INonAllocSubscriptionContext_MatchesSourceSignature()
		{
			var invokable = typeof(INonAllocSubscriptionContext<>).GetGenericArguments()[0];

			var properties = DeclaredProperties(typeof(INonAllocSubscriptionContext<>));
			Assert.AreEqual(1, properties.Length);
			Assert.AreEqual("Delegate", properties[0].Name);
			Assert.AreEqual(invokable, properties[0].PropertyType);
			Assert.IsNotNull(properties[0].GetMethod);
			Assert.IsNull(properties[0].SetMethod);

			var methods = DeclaredMethods(typeof(INonAllocSubscriptionContext<>));
			Assert.AreEqual(4, methods.Length);

			foreach (var name in new[] { "ValidateActivation", "ValidateTermination" })
			{
				var method = methods.Single(candidate => candidate.Name == name);
				Assert.AreEqual(typeof(bool), method.ReturnType);
				var parameters = method.GetParameters();
				Assert.AreEqual(1, parameters.Length);
				Assert.AreEqual(typeof(INonAllocSubscribable), parameters[0].ParameterType);
			}

			var activate = methods.Single(method => method.Name == "Activate");
			Assert.AreEqual(typeof(void), activate.ReturnType);
			var activateParameters = activate.GetParameters();
			Assert.AreEqual(1, activateParameters.Length);
			Assert.AreEqual(typeof(INonAllocSubscribable), activateParameters[0].ParameterType);

			var terminate = methods.Single(method => method.Name == "Terminate");
			Assert.AreEqual(typeof(void), terminate.ReturnType);
			Assert.AreEqual(0, terminate.GetParameters().Length);
		}

		[Test]
		public void AllSignatureTypes_AreBclContractTypesOrGenericParameters()
		{
			var types = new List<Type>();

			foreach (var contract in AllContracts)
			{
				types.AddRange(contract.GetGenericArguments());

				foreach (var property in DeclaredProperties(contract))
				{
					types.Add(property.PropertyType);
					types.AddRange(property.PropertyType.GetGenericArguments());
				}

				foreach (var method in DeclaredMethods(contract))
				{
					types.Add(method.ReturnType);
					types.AddRange(method.GetGenericArguments());

					foreach (var parameter in method.GetParameters())
					{
						types.Add(parameter.ParameterType);
						types.AddRange(parameter.ParameterType.GetGenericArguments());
					}
				}
			}

			foreach (var type in types)
			{
				Assert.IsTrue(
					type.IsGenericParameter
						|| type.Namespace == BaseNamespace
						|| (type.Namespace != null && type.Namespace.StartsWith("System", StringComparison.Ordinal)),
					type.FullName ?? type.Name);
			}
		}

		[Test]
		public void Assembly_ReferencesNoFirstPartyAssemblies()
		{
			var references = typeof(IInvokableNoArgs)
				.Assembly
				.GetReferencedAssemblies()
				.Where(reference => reference.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal))
				.ToArray();

			Assert.AreEqual(0, references.Length);
		}

		private static MethodInfo[] DeclaredMethods(Type type)
		{
			return type.GetMethods(
					BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
				.Where(method => !method.IsSpecialName)
				.ToArray();
		}

		private static PropertyInfo[] DeclaredProperties(Type type)
		{
			return type.GetProperties(
				BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
		}
	}
}