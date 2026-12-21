using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Marshalling helpers for the ozz_c C API. The API uses <c>const char*</c>
	/// (UTF-8) for strings and raw pointers for buffers. These helpers keep the
	/// pinning/encoding in one place so the handle wrappers stay readable.
	/// </summary>
	public static class MarshalUtils
	{
		/// <summary>
		/// Reads a NUL-terminated UTF-8 string from an unmanaged pointer.
		/// Returns <c>null</c> for a null pointer. The caller must not free the
		/// pointer — it points into C-owned memory.
		/// </summary>
		public static string PtrToUtf8(IntPtr ptr)
		{
			if (ptr == IntPtr.Zero) return null;
			// Marshal.PtrToStringAnsi uses the system ANSI codepage; ozz uses
			// plain ASCII joint names so this is safe, but use UTF-8 explicitly
			// to be correct for any non-ASCII names.
			int len = 0;
			while (Marshal.ReadByte(ptr, len) != 0) len++;
			if (len == 0) return string.Empty;
			byte[] bytes = new byte[len];
			Marshal.Copy(ptr, bytes, 0, len);
			return Encoding.UTF8.GetString(bytes);
		}

		/// <summary>
		/// Allocates a UTF-8 string, passes the pointer to <paramref name="call"/>,
		/// then frees it. Use for C APIs taking <c>const char*</c> by value.
		/// </summary>
		public static T StringToUtf8Ptr<T>(string s, Func<IntPtr, T> call)
		{
			if (s == null) return call(IntPtr.Zero);
			byte[] bytes = Encoding.UTF8.GetBytes(s + "\0");
			GCHandle pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
			try
			{
				return call(pin.AddrOfPinnedObject());
			}
			finally
			{
				pin.Free();
			}
		}

		/// <summary>
		/// Allocates an unmanaged UTF-8 buffer for <paramref name="s"/> and
		/// returns the pointer. Caller must <see cref="Marshal.FreeHGlobal"/> it.
		/// </summary>
		public static IntPtr AllocUtf8(string s)
		{
			if (s == null) return IntPtr.Zero;
			byte[] bytes = Encoding.UTF8.GetBytes(s);
			IntPtr ptr = Marshal.AllocHGlobal(bytes.Length + 1);
			Marshal.Copy(bytes, 0, ptr, bytes.Length);
			Marshal.WriteByte(ptr, bytes.Length, 0);
			return ptr;
		}

		/// <summary>
		/// Pins an array for a scope and runs <paramref name="action"/> with
		/// the pinned pointer. Unpins in <c>finally</c>.
		/// </summary>
		public static void WithPinned<T>(T[] array, Action<IntPtr> action)
			where T : struct
		{
			if (array == null || array.Length == 0)
			{
				action(IntPtr.Zero);
				return;
			}
			GCHandle pin = GCHandle.Alloc(array, GCHandleType.Pinned);
			try
			{
				action(pin.AddrOfPinnedObject());
			}
			finally
			{
				pin.Free();
			}
		}

		/// <summary>Scoped-pin with a return value.</summary>
		public static TResult WithPinned<T, TResult>(T[] array, Func<IntPtr, TResult> func)
			where T : struct
		{
			if (array == null || array.Length == 0)
				return func(IntPtr.Zero);
			GCHandle pin = GCHandle.Alloc(array, GCHandleType.Pinned);
			try
			{
				return func(pin.AddrOfPinnedObject());
			}
			finally
			{
				pin.Free();
			}
		}
	}
}
