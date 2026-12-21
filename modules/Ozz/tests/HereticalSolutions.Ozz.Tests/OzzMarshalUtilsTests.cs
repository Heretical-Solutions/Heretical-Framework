using System;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Tests
{
	/// <summary>
	/// Managed-surface tests for the marshalling helpers. All tests operate on
	/// memory the test itself allocates (HGlobal) or managed arrays; no test
	/// calls a P/Invoke entry point, so the suite is hermetic.
	/// </summary>
	[TestFixture]
	public class OzzMarshalUtilsTests
	{
		[Test]
		public void PtrToUtf8_NullPointer_ReturnsNull()
		{
			Assert.IsNull(MarshalUtils.PtrToUtf8(IntPtr.Zero));
		}

		[Test]
		public void PtrToUtf8_RoundTrips_AllocatedUtf8()
		{
			IntPtr ptr = MarshalUtils.AllocUtf8("hip.L");
			try
			{
				Assert.AreEqual("hip.L", MarshalUtils.PtrToUtf8(ptr));
			}
			finally
			{
				Marshal.FreeHGlobal(ptr);
			}
		}

		[Test]
		public void PtrToUtf8_EmptyString_ReturnsEmpty()
		{
			IntPtr ptr = MarshalUtils.AllocUtf8(string.Empty);
			try
			{
				Assert.AreEqual(string.Empty, MarshalUtils.PtrToUtf8(ptr));
			}
			finally
			{
				Marshal.FreeHGlobal(ptr);
			}
		}

		[Test]
		public void AllocUtf8_Null_ReturnsZero()
		{
			Assert.AreEqual(IntPtr.Zero, MarshalUtils.AllocUtf8(null));
		}

		[Test]
		public void AllocUtf8_Writes_NulTerminated_Utf8Bytes()
		{
			IntPtr ptr = MarshalUtils.AllocUtf8("ab");
			try
			{
				byte[] raw = new byte[3];
				Marshal.Copy(ptr, raw, 0, 3);
				Assert.AreEqual((byte)'a', raw[0]);
				Assert.AreEqual((byte)'b', raw[1]);
				Assert.AreEqual(0, raw[2]);
			}
			finally
			{
				Marshal.FreeHGlobal(ptr);
			}
		}

		[Test]
		public void StringToUtf8Ptr_NullString_PassesZeroPointer()
		{
			IntPtr seen = new IntPtr(-1);
			int result = MarshalUtils.StringToUtf8Ptr(null, p =>
			{
				seen = p;
				return 7;
			});
			Assert.AreEqual(IntPtr.Zero, seen);
			Assert.AreEqual(7, result);
		}

		[Test]
		public void StringToUtf8Ptr_NonNull_PassesUtf8Buffer()
		{
			string read = null;
			MarshalUtils.StringToUtf8Ptr("xyz", p =>
			{
				byte[] raw = new byte[4];
				Marshal.Copy(p, raw, 0, 4);
				read = Encoding.UTF8.GetString(raw, 0, 3) + (raw[3] == 0 ? "<nul>" : "<no-nul>");
				return 0;
			});
			Assert.AreEqual("xyz<nul>", read);
		}

		[Test]
		public void WithPinned_NullOrEmpty_PassesZeroPointer()
		{
			IntPtr seen = new IntPtr(-1);
			MarshalUtils.WithPinned((float[])null, p => seen = p);
			Assert.AreEqual(IntPtr.Zero, seen);
			MarshalUtils.WithPinned(new float[0], p => seen = p);
			Assert.AreEqual(IntPtr.Zero, seen);
		}

		[Test]
		public void WithPinned_Array_PassesReadablePointer()
		{
			float[] data = { 1f, 2f, 3f };
			float[] read = null;
			MarshalUtils.WithPinned(data, p =>
			{
				read = new float[3];
				Marshal.Copy(p, read, 0, 3);
			});
			Assert.IsNotNull(read);
			Assert.AreEqual(1f, read[0]);
			Assert.AreEqual(2f, read[1]);
			Assert.AreEqual(3f, read[2]);
		}

		[Test]
		public void WithPinned_WithResult_NullAndArrayPaths()
		{
			int zeroResult = MarshalUtils.WithPinned((float[])null, p => p == IntPtr.Zero ? -1 : -2);
			Assert.AreEqual(-1, zeroResult);

			float[] data = { 4f };
			int sum = MarshalUtils.WithPinned(data, p =>
			{
				float[] read = new float[1];
				Marshal.Copy(p, read, 0, 1);
				return (int)read[0];
			});
			Assert.AreEqual(4, sum);
		}
	}
}