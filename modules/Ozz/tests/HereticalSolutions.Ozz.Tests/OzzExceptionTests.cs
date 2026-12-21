using System;
using NUnit.Framework;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Tests
{
	/// <summary>
	/// Managed-surface tests for <see cref="OzzException"/> and the logger
	/// surface. The exception message formatting (result enum + numeric code +
	/// optional detail) is the contract the runtime relies on for diagnostics;
	/// no test calls a P/Invoke entry point, so the suite is hermetic.
	/// </summary>
	[TestFixture]
	public class OzzExceptionTests
	{
		[Test]
		public void Ctor_FormatsResultCodeAndApiName()
		{
			var ex = new OzzException(OzzC.ozzc_Result.OZZC_IO_ERROR, "ozzc_skeleton_load_mem");
			Assert.AreEqual(OzzC.ozzc_Result.OZZC_IO_ERROR, ex.Result);
			Assert.AreEqual("ozzc_skeleton_load_mem", ex.ApiName);
			StringAssert.Contains("ozzc_skeleton_load_mem", ex.Message);
			StringAssert.Contains("OZZC_IO_ERROR", ex.Message);
			StringAssert.Contains("(2)", ex.Message);
		}

		[Test]
		public void Ctor_WithDetail_AppendsDetail()
		{
			var ex = new OzzException(OzzC.ozzc_Result.OZZC_INVALID_ARG, "ozzc_track_sample", "null buffer");
			Assert.AreEqual("ozzc_track_sample", ex.ApiName);
			Assert.AreEqual(OzzC.ozzc_Result.OZZC_INVALID_ARG, ex.Result);
			StringAssert.EndsWith("— null buffer", ex.Message);
			StringAssert.Contains("(1)", ex.Message);
		}

		[Test]
		public void Result_Values_MatchSourceEnum()
		{
			Assert.AreEqual(0, (int)OzzC.ozzc_Result.OZZC_OK);
			Assert.AreEqual(1, (int)OzzC.ozzc_Result.OZZC_INVALID_ARG);
			Assert.AreEqual(2, (int)OzzC.ozzc_Result.OZZC_IO_ERROR);
			Assert.AreEqual(3, (int)OzzC.ozzc_Result.OZZC_OUT_OF_MEMORY);
			Assert.AreEqual(4, (int)OzzC.ozzc_Result.OZZC_UNSUPPORTED);
			Assert.AreEqual(5, Enum.GetValues(typeof(OzzC.ozzc_Result)).Length);
		}

		[Test]
		public void NullOzzLogger_InstanceIsSharedAndNoOps()
		{
			Assert.IsNotNull(NullOzzLogger.Instance);
			Assert.AreSame(NullOzzLogger.Instance, NullOzzLogger.Instance);
			NullOzzLogger.Instance.Log("x");
			NullOzzLogger.Instance.LogWarning("x");
			NullOzzLogger.Instance.LogError("x");
		}
	}
}