using System;

using NUnit.Framework;

namespace HereticalSolutions.Allocations.Tests
{
	/// <summary>
	/// Covers <see cref="DelegateAllocationCallback{T}"/>.
	/// </summary>
	[TestFixture]
	public class DelegateAllocationCallbackTests
	{
		[Test]
		public void OnAllocated_InvokesWrappedActionWithInstance()
		{
			string received = null;

			var callback = new DelegateAllocationCallback<string>(
				(instance) => received = instance);

			callback.OnAllocated("x");

			Assert.AreEqual("x", received);
		}

		[Test]
		public void Constructor_NullAction_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => new DelegateAllocationCallback<string>(null));
		}
	}
}
