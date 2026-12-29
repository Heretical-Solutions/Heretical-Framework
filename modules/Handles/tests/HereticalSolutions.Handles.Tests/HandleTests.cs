using NUnit.Framework;

namespace HereticalSolutions.Handles.Tests
{
	/// <summary>
	/// Contract and value-semantics tests for the Handle&lt;T&gt; struct:
	/// validity, equality, hashing, string form, and the shared IHandle
	/// surface.
	/// </summary>
	[TestFixture]
	public class HandleTests
	{
		[Test]
		public void NoneIsInvalid()
		{
			Handle<int> none = Handle<int>.None;

			Assert.IsFalse(none.IsValid);
			Assert.AreEqual(0u, none.Index);
			Assert.AreEqual(0, none.Generation);
		}

		[Test]
		public void DefaultIsInvalid()
		{
			Handle<string> handle = default;

			Assert.IsFalse(handle.IsValid);
		}

		[Test]
		public void IssuedHandleIsValid()
		{
			Handle<int> handle = new Handle<int>(0, 1);

			Assert.IsTrue(handle.IsValid);
		}

		[Test]
		public void ZeroGenerationIsInvalid()
		{
			Handle<int> handle = new Handle<int>(5, 0);

			Assert.IsFalse(handle.IsValid);
		}

		[Test]
		public void EqualityComparesIndexAndGeneration()
		{
			Handle<int> left = new Handle<int>(3, 2);
			Handle<int> same = new Handle<int>(3, 2);
			Handle<int> otherGeneration = new Handle<int>(3, 3);
			Handle<int> otherIndex = new Handle<int>(4, 2);

			Assert.AreEqual(left, same);
			Assert.IsTrue(left == same);
			Assert.IsFalse(left != same);

			Assert.AreNotEqual(left, otherGeneration);
			Assert.IsTrue(left != otherGeneration);
			Assert.AreNotEqual(left, otherIndex);
		}

		[Test]
		public void EqualsObjectRejectsNonHandles()
		{
			Handle<int> handle = new Handle<int>(3, 2);

			Assert.IsFalse(handle.Equals("not a handle"));
			Assert.IsFalse(handle.Equals(null));
		}

		[Test]
		public void GetHashCodeIsConsistentWithEquality()
		{
			Handle<int> left = new Handle<int>(3, 2);
			Handle<int> same = new Handle<int>(3, 2);

			Assert.AreEqual(left.GetHashCode(), same.GetHashCode());
		}

		[Test]
		public void ToStringDistinguishesIssuedFromNone()
		{
			Handle<int> issued = new Handle<int>(3, 2);

			Assert.AreEqual("Handle(3:2)", issued.ToString());
			Assert.AreEqual("Handle(None)", Handle<int>.None.ToString());
		}

		[Test]
		public void HandleImplementsIHandle()
		{
			IHandle handle = new Handle<int>(3, 2);

			Assert.IsTrue(handle.IsValid);
			Assert.AreEqual(2, handle.Generation);

			IHandle none = Handle<string>.None;

			Assert.IsFalse(none.IsValid);
			Assert.AreEqual(0, none.Generation);
		}
	}
}