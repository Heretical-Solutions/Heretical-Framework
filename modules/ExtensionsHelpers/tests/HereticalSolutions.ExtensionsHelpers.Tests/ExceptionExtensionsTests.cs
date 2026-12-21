using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class ExceptionExtensionsTests
	{
		[Test]
		public void InnerExceptionsAndSelf_SingleException()
		{
			Exception exception = new InvalidOperationException("alone");

			List<Exception> result = exception.InnerExceptionsAndSelf().ToList();

			Assert.AreEqual(1, result.Count);
			Assert.AreSame(exception, result[0]);
		}

		[Test]
		public void InnerExceptionsAndSelf_TwoNested()
		{
			Exception inner = new InvalidOperationException("inner");
			Exception outer = new Exception("outer", inner);

			List<Exception> result = outer.InnerExceptionsAndSelf().ToList();

			Assert.AreEqual(2, result.Count);
			Assert.AreSame(outer, result[0]);
			Assert.AreSame(inner, result[1]);
		}

		[Test]
		public void InnerExceptionsAndSelf_ThreeNested()
		{
			Exception deepest = new Exception("deepest");
			Exception middle = new Exception("middle", deepest);
			Exception top = new Exception("top", middle);

			List<Exception> result = top.InnerExceptionsAndSelf().ToList();

			Assert.AreEqual(3, result.Count);
			Assert.AreSame(top, result[0]);
			Assert.AreSame(middle, result[1]);
			Assert.AreSame(deepest, result[2]);
		}

		[Test]
		public void InnerExceptionsAndSelf_NullReceiverYieldsEmpty()
		{
			Exception exception = null;

			List<Exception> result = exception.InnerExceptionsAndSelf().ToList();

			Assert.IsEmpty(result);
		}
	}
}