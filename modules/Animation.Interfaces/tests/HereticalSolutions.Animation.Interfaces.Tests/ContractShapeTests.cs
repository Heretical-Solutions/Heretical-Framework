using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using NUnit.Framework;

namespace HereticalSolutions.Animation.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the animation interfaces package: the
	/// curve, channel-mask, and clip-sink surfaces that the Animation core,
	/// the Animation retargeting core, and the Unity bridges bind to. These
	/// pin the contract shape (member presence, signatures, generic
	/// constraints, and enum layout) so a rename or a removed member in a
	/// future revision fails here before any consumer breaks.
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
		public void PackageExportsExactlyThePinnedContractSurface()
		{
			Assembly package = typeof(ICurve).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.EqualTo(9));

			string[] names = exported
				.Select(type => type.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();

			Assert.That(
				names,
				Is.EqualTo(new[]
				{
					"ChannelBinding",
					"EChannelProperty",
					"ECurveWrap",
					"ETangentMode",
					"IChannelMask",
					"IClipOutputSink",
					"ICurve",
					"ICurve`1",
					"ITimedKey",
				}));

			foreach (Type type in exported)
			{
				Assert.That(
					type.IsInterface || type.IsEnum || type.IsValueType,
					Is.True,
					$"'{type.Name}' must be an interface, an enum, or a value type.");
			}
		}

		[Test]
		public void PackageReferencesNoUnityAssemblies()
		{
			Assembly package = typeof(ICurve).Assembly;

			foreach (AssemblyName reference in package.GetReferencedAssemblies())
			{
				Assert.That(
					reference.Name,
					Does.Not.Contain("Unity"),
					$"The contracts package must stay engine-free; '{reference.Name}' is referenced.");
			}
		}

		[Test]
		public void PackageCarriesNoContractImplementations()
		{
			// The interfaces package must stay contract-only: no concrete
			// class may live in the package, and the one value type may not
			// implement any of the package's contracts (the curves, the
			// channel, the mask, the sampler, and the sink live in the core
			// package).
			Assembly package = typeof(ICurve).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(
				exported.Count(type => !type.IsInterface && !type.IsEnum && !type.IsValueType),
				Is.EqualTo(0));

			Type[] contracts = exported.Where(type => type.IsInterface).ToArray();

			foreach (Type type in exported)
			{
				if (type.IsInterface)
				{
					// An interface is assignable to itself; the gate below is
					// about concrete/data types implementing the contracts.
					continue;
				}

				foreach (Type contract in contracts)
				{
					Assert.That(
						contract.IsAssignableFrom(type),
						Is.False,
						$"'{type.Name}' implements the '{contract.Name}' contract inside the contracts package.");
				}
			}
		}

		[Test]
		public void NonGenericCurveContractExposesTheReadSurface()
		{
			Type contract = typeof(ICurve);

			Assert.That(contract.IsInterface, Is.True);

			PropertyInfo keyCount = RequireProperty(contract, nameof(ICurve.KeyCount));
			PropertyInfo startTime = RequireProperty(contract, nameof(ICurve.StartTime));
			PropertyInfo endTime = RequireProperty(contract, nameof(ICurve.EndTime));
			PropertyInfo wrap = RequireProperty(contract, nameof(ICurve.Wrap));

			Assert.That(keyCount.PropertyType, Is.EqualTo(typeof(int)));
			Assert.That(keyCount.CanWrite, Is.False);
			Assert.That(startTime.PropertyType, Is.EqualTo(typeof(float)));
			Assert.That(startTime.CanWrite, Is.False);
			Assert.That(endTime.PropertyType, Is.EqualTo(typeof(float)));
			Assert.That(endTime.CanWrite, Is.False);
			Assert.That(wrap.PropertyType, Is.EqualTo(typeof(ECurveWrap)));
			Assert.That(wrap.CanRead, Is.True);
			Assert.That(wrap.CanWrite, Is.True);
		}

		[Test]
		public void GenericCurveContractExtendsTheMarkerAndConstrainsKeys()
		{
			Type contract = typeof(ICurve<>);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(
				contract.GetInterfaces(),
				Is.EqualTo(new[] { typeof(ICurve) }));

			Type key = contract.GetGenericArguments()[0];

			Assert.That(
				key.GetGenericParameterConstraints(),
				Is.EqualTo(new[] { typeof(ITimedKey) }));

			MethodInfo addKey = RequireMethod(contract, "AddKey");
			MethodInfo removeKey = RequireMethod(contract, "RemoveKey");
			MethodInfo moveKeyTime = RequireMethod(contract, "MoveKeyTime");
			MethodInfo getKey = RequireMethod(contract, "GetKey");
			MethodInfo setKey = RequireMethod(contract, "SetKey");

			Assert.That(addKey.GetParameters().Length, Is.EqualTo(1));
			Assert.That(addKey.ReturnType, Is.EqualTo(typeof(int)));
			Assert.That(removeKey.GetParameters().Length, Is.EqualTo(1));
			Assert.That(removeKey.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(moveKeyTime.GetParameters().Length, Is.EqualTo(2));
			Assert.That(moveKeyTime.ReturnType, Is.EqualTo(typeof(int)));
			Assert.That(moveKeyTime.GetParameters()[1].ParameterType, Is.EqualTo(typeof(float)));
			Assert.That(getKey.GetParameters().Length, Is.EqualTo(1));
			Assert.That(setKey.GetParameters().Length, Is.EqualTo(2));
			Assert.That(setKey.ReturnType, Is.EqualTo(typeof(void)));
		}

		[Test]
		public void TimedKeyIsAnEmptyMarkerInterface()
		{
			Type contract = typeof(ITimedKey);

			Assert.That(contract.IsInterface, Is.True);
			Assert.That(contract.GetProperties(), Is.Empty);
			Assert.That(contract.GetMethods(), Is.Empty);
		}

		[Test]
		public void ChannelMaskContractTakesBindingsByReadonlyReference()
		{
			Type contract = typeof(IChannelMask);

			Assert.That(contract.IsInterface, Is.True);

			MethodInfo matches = RequireMethod(contract, nameof(IChannelMask.Matches));

			Assert.That(matches.ReturnType, Is.EqualTo(typeof(bool)));

			ParameterInfo[] parameters = matches.GetParameters();

			Assert.That(parameters.Length, Is.EqualTo(1));
			Assert.That(parameters[0].ParameterType.IsByRef, Is.True);
			Assert.That(parameters[0].IsIn, Is.True);
			Assert.That(parameters[0].IsOut, Is.False);
			Assert.That(
				parameters[0].ParameterType.GetElementType(),
				Is.EqualTo(typeof(ChannelBinding)));
		}
	}
}