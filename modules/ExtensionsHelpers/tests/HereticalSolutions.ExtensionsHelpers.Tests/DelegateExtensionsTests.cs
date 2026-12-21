using System;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class DelegateExtensionsTests
	{
		[Test]
		public void CastInvocationListToObjects_PreservesInstances()
		{
			Action first = () => { };
			Action second = () => { };
			Delegate combined = Delegate.Combine(first, second);

			object[] result = combined.GetInvocationList().CastInvocationListToObjects();

			Assert.AreEqual(2, result.Length);
			Assert.AreSame(first, result[0]);
			Assert.AreSame(second, result[1]);
		}

		[Test]
		public void CastInvocationListToObjects_SingleDelegate()
		{
			Action single = () => { };

			object[] result = single.GetInvocationList().CastInvocationListToObjects();

			Assert.AreEqual(1, result.Length);
			Assert.AreSame(single, result[0]);
		}

		[Test]
		public void CastInvocationListToActions_MulticastAction()
		{
			Action first = () => { };
			Action second = () => { };
			Delegate combined = Delegate.Combine(first, second);

			Action[] result = combined.GetInvocationList().CastInvocationListToActions();

			Assert.AreEqual(2, result.Length);
			Assert.AreSame(first, result[0]);
			Assert.AreSame(second, result[1]);
		}

		[Test]
		public void CastInvocationListToGenericActions_MulticastGeneric()
		{
			Action<int> first = _ => { };
			Action<int> second = _ => { };
			Delegate combined = Delegate.Combine(first, second);

			Action<int>[] result = combined.GetInvocationList().CastInvocationListToGenericActions<int>();

			Assert.AreEqual(2, result.Length);
			Assert.AreSame(first, result[0]);
			Assert.AreSame(second, result[1]);
		}

		[Test]
		public void CastInvocationListToActions_IncompatibleDelegateThrows()
		{
			// The invocation list holds Action<int> instances, which cannot
			// cast to Action; the pinned source performs a bare (Action) cast.
			Action<int> first = _ => { };
			Action<int> second = _ => { };
			Delegate combined = Delegate.Combine(first, second);

			Assert.Throws<InvalidCastException>(
				() => combined.GetInvocationList().CastInvocationListToActions());
		}

		[Test]
		public void CastInvocationListToGenericActions_IncompatibleDelegateThrows()
		{
			// The invocation list holds Action instances, which cannot cast to
			// Action<int>; the pinned source performs a bare (Action<int>) cast.
			Action first = () => { };
			Action second = () => { };
			Delegate combined = Delegate.Combine(first, second);

			Assert.Throws<InvalidCastException>(
				() => combined.GetInvocationList().CastInvocationListToGenericActions<int>());
		}
	}
}