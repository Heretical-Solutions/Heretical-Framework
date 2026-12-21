using System;
using System.Runtime.InteropServices;
using System.Text;
using NUnit.Framework;

// The binding declares its contract types nested inside the static BlitzNativeExtended
// class; these test-local aliases keep the fixture readable (C# 9 type aliases).
using BlitzHyperlink = HereticalSolutions.Blitz.BlitzNativeExtended.BlitzHyperlink;
using BlitzUserAgent = HereticalSolutions.Blitz.BlitzNativeExtended.BlitzUserAgent;

namespace HereticalSolutions.Blitz.Native.Tests
{
	/// <summary>
	/// Managed-surface tests for <see cref="BlitzNativeExtended"/>. These exercise the
	/// declared enum ordering, the <see cref="BlitzHyperlink"/> sequential-layout contract
	/// against the C ABI, the ANSI string marshalling helpers, and the hit-testing geometry.
	/// No test calls a P/Invoke entry point, so the suite is hermetic and needs no native
	/// library; the native-dependent entry points are left to consumer/runtime verification.
	/// </summary>
	[TestFixture]
	public class BlitzNativeExtendedTests
	{
		[Test]
		public void BlitzUserAgent_DeclaresEightPresetsWithSourceOrder()
		{
			Assert.AreEqual(0, (int)BlitzUserAgent.FirefoxLinux);
			Assert.AreEqual(1, (int)BlitzUserAgent.FirefoxWindows);
			Assert.AreEqual(2, (int)BlitzUserAgent.FirefoxMacOS);
			Assert.AreEqual(3, (int)BlitzUserAgent.ChromeWindows);
			Assert.AreEqual(4, (int)BlitzUserAgent.ChromeMacOS);
			Assert.AreEqual(5, (int)BlitzUserAgent.SafariMacOS);
			Assert.AreEqual(6, (int)BlitzUserAgent.SafariiOS);
			Assert.AreEqual(7, (int)BlitzUserAgent.ChromeAndroid);
			Assert.AreEqual(8, Enum.GetValues(typeof(BlitzUserAgent)).Length);
		}

		[Test]
		public void BlitzHyperlink_Contains_PointInsideBounds_ReturnsTrue()
		{
			BlitzHyperlink link = CreateLink(10f, 20f, 100f, 30f);
			Assert.IsTrue(link.Contains(50f, 35f));
			Assert.IsTrue(link.Contains(10f, 20f));
			Assert.IsTrue(link.Contains(110f, 50f));
		}

		[Test]
		public void BlitzHyperlink_Contains_PointOutsideBounds_ReturnsFalse()
		{
			BlitzHyperlink link = CreateLink(10f, 20f, 100f, 30f);
			Assert.IsFalse(link.Contains(9f, 35f));
			Assert.IsFalse(link.Contains(11f, 19f));
			Assert.IsFalse(link.Contains(111f, 35f));
			Assert.IsFalse(link.Contains(50f, 51f));
			Assert.IsFalse(link.Contains(-100f, -100f));
		}

		[Test]
		public void BlitzHyperlink_Contains_BoundaryPoints_AreInclusive()
		{
			BlitzHyperlink link = CreateLink(10f, 20f, 100f, 30f);
			Assert.IsTrue(link.Contains(10f, 20f));
			Assert.IsTrue(link.Contains(110f, 20f));
			Assert.IsTrue(link.Contains(10f, 50f));
			Assert.IsTrue(link.Contains(110f, 50f));
		}

		[Test]
		public void BlitzHyperlink_GetHref_WithoutPointer_ReturnsEmptyString()
		{
			BlitzHyperlink link = default;
			link.href = IntPtr.Zero;
			Assert.AreEqual(string.Empty, link.GetHref());
		}

		[Test]
		public void BlitzHyperlink_GetTitle_WithoutPointer_ReturnsEmptyString()
		{
			BlitzHyperlink link = default;
			link.title = IntPtr.Zero;
			Assert.AreEqual(string.Empty, link.GetTitle());
		}

		[Test]
		public void BlitzHyperlink_GetHref_ReadsNullTerminatedAnsiFromUnmanagedMemory()
		{
			IntPtr pointer = Marshal.AllocHGlobal(64);
			try
			{
				WriteAnsi(pointer, "https://example.com");
				BlitzHyperlink link = default;
				link.href = pointer;
				Assert.AreEqual("https://example.com", link.GetHref());
			}
			finally
			{
				Marshal.FreeHGlobal(pointer);
			}
		}

		[Test]
		public void BlitzHyperlink_GetHref_EmptyStringAtPointer_ReturnsEmptyString()
		{
			IntPtr pointer = Marshal.AllocHGlobal(8);
			try
			{
				WriteAnsi(pointer, string.Empty);
				BlitzHyperlink link = default;
				link.href = pointer;
				Assert.AreEqual(string.Empty, link.GetHref());
			}
			finally
			{
				Marshal.FreeHGlobal(pointer);
			}
		}

		[Test]
		public void BlitzHyperlink_GetTitle_ReadsNullTerminatedAnsiFromUnmanagedMemory()
		{
			IntPtr pointer = Marshal.AllocHGlobal(64);
			try
			{
				WriteAnsi(pointer, "Example Domain");
				BlitzHyperlink link = default;
				link.title = pointer;
				Assert.AreEqual("Example Domain", link.GetTitle());
			}
			finally
			{
				Marshal.FreeHGlobal(pointer);
			}
		}

		[Test]
		public void BlitzHyperlink_StructSize_MatchesSequentialCLayout()
		{
			// Four floats (16 bytes) + two pointers + one uint, sequential layout; the
			// struct size rounds up to the alignment of its largest member:
			// 40 bytes on a 64-bit host (pointer-aligned), 28 bytes on a 32-bit host.
			int expected = IntPtr.Size == 8 ? 40 : 28;
			Assert.AreEqual(expected, Marshal.SizeOf<BlitzHyperlink>());
		}

		[Test]
		public void BlitzHyperlink_FieldOffsets_MatchSequentialCLayout()
		{
			bool is64Bit = IntPtr.Size == 8;
			Assert.AreEqual(0, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.x)).ToInt32());
			Assert.AreEqual(4, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.y)).ToInt32());
			Assert.AreEqual(8, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.width)).ToInt32());
			Assert.AreEqual(12, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.height)).ToInt32());
			Assert.AreEqual(16, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.href)).ToInt32());
			Assert.AreEqual(is64Bit ? 24 : 20, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.title)).ToInt32());
			Assert.AreEqual(is64Bit ? 32 : 24, Marshal.OffsetOf<BlitzHyperlink>(nameof(BlitzHyperlink.node_id)).ToInt32());
		}

		private static BlitzHyperlink CreateLink(float x, float y, float width, float height)
		{
			BlitzHyperlink link = default;
			link.x = x;
			link.y = y;
			link.width = width;
			link.height = height;
			link.href = IntPtr.Zero;
			link.title = IntPtr.Zero;
			link.node_id = 7;
			return link;
		}

		private static void WriteAnsi(IntPtr pointer, string value)
		{
			byte[] text = Encoding.ASCII.GetBytes(value);
			for (int i = 0; i < text.Length; i++)
			{
				Marshal.WriteByte(pointer, i, text[i]);
			}

			Marshal.WriteByte(pointer, text.Length, 0);
		}
	}
}