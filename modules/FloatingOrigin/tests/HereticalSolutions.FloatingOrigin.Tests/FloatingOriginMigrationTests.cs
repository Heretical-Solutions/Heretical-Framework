using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.DI;
using HereticalSolutions.FloatingOrigin.DI;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	[TestFixture]
	public class FloatingOriginMigrationTests
	{
		[Test]
		public void Constructor_InfiniteThreshold_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ThresholdRebasePolicy(threshold: float.PositiveInfinity));
		}

		[Test]
		public void Constructor_InfiniteCooldown_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ThresholdRebasePolicy(cooldown: float.PositiveInfinity));
		}

		[Test]
		public void Constructor_InfiniteSnapQuantum_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(
				() => new ThresholdRebasePolicy(snapQuantum: float.PositiveInfinity));
		}

		[Test]
		public void Binder_RegistersOneSharedDefaultProvider()
		{
			var attribute = typeof(FloatingOriginBinder).GetCustomAttribute<BinderAttribute>();

			Assert.IsNotNull(attribute);
			Assert.AreEqual(10, attribute.Priority);
			Assert.AreEqual("FloatingOrigin", attribute.Module);
			CollectionAssert.AreEqual(
				new[]
				{
					typeof(IRebasePolicy),
					typeof(WorldOffsetProvider),
					typeof(IWorldOffsetProvider)
				},
				attribute.BindTargets);

			var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
			new FloatingOriginBinder().Bind(container);
			var registrations = ((ContainerProxy)container).Registrations;

			Assert.AreEqual(3, registrations.Count);
			var policy = registrations.Single(r => r.Service == typeof(IRebasePolicy)).Instance;
			var concrete = registrations.Single(r => r.Service == typeof(WorldOffsetProvider)).Instance;
			var coordinate = registrations.Single(r => r.Service == typeof(IWorldOffsetProvider)).Instance;

			Assert.IsInstanceOf<ThresholdRebasePolicy>(policy);
			Assert.IsInstanceOf<WorldOffsetProvider>(concrete);
			Assert.AreSame(concrete, coordinate);
			Assert.IsNotNull(((WorldOffsetProvider)concrete).Registry);
		}
	}

	public class ContainerProxy : DispatchProxy
	{
		public List<(Type Service, object Instance)> Registrations { get; } =
			new List<(Type Service, object Instance)>();

		protected override object Invoke(MethodInfo targetMethod, object[] args)
		{
			if (targetMethod.Name == "RegisterInstance"
				&& targetMethod.GetGenericArguments().Length == 1)
			{
				Registrations.Add((targetMethod.GetGenericArguments()[0], args[0]));
				return null;
			}

			throw new NotImplementedException(targetMethod.Name);
		}
	}
}
