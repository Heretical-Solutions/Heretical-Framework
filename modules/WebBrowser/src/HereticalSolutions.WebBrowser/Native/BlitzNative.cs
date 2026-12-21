using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.WebBrowser
{
	/// <summary>
	/// Low-level P/Invoke bindings to the native Blitz rendering library.
	/// </summary>
	internal static class BlitzNative
	{
		// Platform-specific library name
		private const string LibName =
#if WINDOWS || NET5_0_OR_GREATER
            "blitz";  // On Windows, P/Invoke automatically looks for blitz.dll
#else
			"blitz";  // On Linux/Android, looks for libblitz.so
#endif

		/// <summary>
		/// Result codes from Blitz operations.
		/// </summary>
		public enum BlitzResult
		{
			Success = 0,
			ErrorInvalidHandle = -1,
			ErrorInvalidUrl = -2,
			ErrorLoadFailed = -3,
			ErrorRenderFailed = -4,
			ErrorInvalidParameter = -5,
		}

		/// <summary>
		/// Pixel formats for rendered output.
		/// </summary>
		public enum BlitzPixelFormat
		{
			RGBA8 = 0,
			BGRA8 = 1,
			RGB8 = 2,
		}

		/// <summary>
		/// Initialize the Blitz engine.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		[return: MarshalAs(UnmanagedType.I1)]
		public static extern bool blitz_init();

		/// <summary>
		/// Get the version string.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr blitz_version();

		/// <summary>
		/// Create a rendering context.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr blitz_context_create(
			uint width,
			uint height);

		/// <summary>
		/// Set the base URL for resolving relative resource paths (CSS, images, fonts)
		/// Must be called before blitz_load_html if your HTML contains relative URLs.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern BlitzResult blitz_set_base_url(
			IntPtr ctx,
			[MarshalAs(UnmanagedType.LPStr)] string baseUrl);

		/// <summary>
		/// Extract and set base URL from a file path (automatically extracts directory)
		/// Example: "/path/to/page.html" -> sets base_url to "file:///path/to/".
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern BlitzResult blitz_set_base_url_from_file(
			IntPtr ctx,
			[MarshalAs(UnmanagedType.LPStr)] string filePath);

		/// <summary>
		/// Extract and set base URL from a full URL (automatically extracts directory)
		/// Example: "https://example.com/blog/post.html" -> sets base_url to "https://example.com/blog/".
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern BlitzResult blitz_set_base_url_from_url(
			IntPtr ctx,
			[MarshalAs(UnmanagedType.LPStr)] string url);

		/// <summary>
		/// Load HTML content.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern BlitzResult blitz_load_html(
			IntPtr ctx,
			[MarshalAs(UnmanagedType.LPStr)] string html);

		/// <summary>
		/// Load HTML from URL (blocking - fetches content from network or filesystem)
		/// Automatically sets base_url from the fetched URL
		/// Supports file://, http://, https://, and data: URIs.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
		public static extern BlitzResult blitz_load_url(
			IntPtr ctx,
			[MarshalAs(UnmanagedType.LPStr)] string url);

		/// <summary>
		/// Wait for all network resources (CSS, images, fonts) to finish loading
		/// CRITICAL: Call this after blitz_load_html or blitz_load_url before rendering!
		/// Returns when all pending network requests complete or timeout is reached.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern BlitzResult blitz_wait_for_resources(
			IntPtr ctx,
			uint timeoutSeconds);

		/// <summary>
		/// Set viewport dimensions.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern BlitzResult blitz_set_viewport(
			IntPtr ctx,
			uint width,
			uint height);

		/// <summary>
		/// Render the document
		/// Call blitz_wait_for_resources first if you need external resources (CSS, images).
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern BlitzResult blitz_render(
			IntPtr ctx,
			BlitzPixelFormat format,
			out IntPtr outBuffer,
			out uint outSize);

		/// <summary>
		/// Free a render buffer.
		/// </summary>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void blitz_free_buffer(
			IntPtr buffer,
			uint size);

		/// <summary>
		/// Destroy a rendering context.
		/// </summary>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern void blitz_context_destroy(
			IntPtr ctx);

		/// <summary>
		/// Get the last error message.
		/// </summary>
		/// <returns></returns>
		[DllImport(LibName, CallingConvention = CallingConvention.Cdecl)]
		public static extern IntPtr blitz_get_error();
	}
}
