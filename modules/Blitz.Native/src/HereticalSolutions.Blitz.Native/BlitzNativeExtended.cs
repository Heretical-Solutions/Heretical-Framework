using System;
using System.Runtime.InteropServices;

namespace HereticalSolutions.Blitz
{
    /// <summary>
    /// Extended Blitz native functions for scrolling, user agents, and hyperlinks
    /// Version 0.4.9+
    /// </summary>
    public static class BlitzNativeExtended
    {
        private const string DLL_NAME = "blitz";

        #region Enums

        /// <summary>
        /// Predefined user agent presets for different browsers and platforms
        /// </summary>
        public enum BlitzUserAgent
        {
            FirefoxLinux = 0,
            FirefoxWindows = 1,
            FirefoxMacOS = 2,
            ChromeWindows = 3,
            ChromeMacOS = 4,
            SafariMacOS = 5,
            SafariiOS = 6,          // Mobile
            ChromeAndroid = 7,      // Mobile
        }

        #endregion

        #region Structs

        /// <summary>
        /// Represents a clickable hyperlink in the rendered document
        /// Coordinates are VIEWPORT-RELATIVE (scroll-adjusted, ready for click detection)
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct BlitzHyperlink
        {
            public float x;           // X position in viewport pixels (scroll already subtracted)
            public float y;           // Y position in viewport pixels (scroll already subtracted)
            public float width;       // Width in pixels
            public float height;      // Height in pixels
            public IntPtr href;       // Pointer to null-terminated URL string
            public IntPtr title;      // Pointer to null-terminated title string (or null)
            public uint node_id;      // Internal node ID

            /// <summary>
            /// Get the URL as a C# string
            /// </summary>
            public string GetHref()
            {
                return href != IntPtr.Zero ? Marshal.PtrToStringAnsi(href) : string.Empty;
            }

            /// <summary>
            /// Get the title as a C# string (empty if no title attribute)
            /// </summary>
            public string GetTitle()
            {
                return title != IntPtr.Zero ? Marshal.PtrToStringAnsi(title) : string.Empty;
            }

            /// <summary>
            /// Check if a point is inside this hyperlink's bounding box
            /// </summary>
            public bool Contains(float pointX, float pointY)
            {
                return pointX >= x && pointX <= (x + width) &&
                       pointY >= y && pointY <= (y + height);
            }
        }

        #endregion

        #region Scroll Functions

        /// <summary>
        /// Set the scroll position for rendering
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="scrollX">Horizontal scroll offset in pixels (0 = left edge)</param>
        /// <param name="scrollY">Vertical scroll offset in pixels (0 = top edge)</param>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl)]
        public static extern void blitz_set_scroll(IntPtr ctx, int scrollX, int scrollY);

        /// <summary>
        /// Get the current scroll position
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="scrollX">Output: current horizontal scroll offset</param>
        /// <param name="scrollY">Output: current vertical scroll offset</param>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl)]
        public static extern void blitz_get_scroll(IntPtr ctx, out int scrollX, out int scrollY);

        /// <summary>
        /// Get the total document size (including content outside the viewport)
        /// Use this to calculate scrollbar sizes and ranges
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="width">Output: total document width in pixels</param>
        /// <param name="height">Output: total document height in pixels</param>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl)]
        public static extern void blitz_get_document_size(IntPtr ctx, out uint width, out uint height);

        #endregion

        #region User Agent Functions

        /// <summary>
        /// Set user agent from a preset (Firefox, Chrome, Safari, etc.)
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="preset">User agent preset</param>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl)]
        public static extern void blitz_set_user_agent_preset(IntPtr ctx, BlitzUserAgent preset);

        /// <summary>
        /// Set a custom user agent string
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="userAgent">Custom user agent string</param>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern void blitz_set_user_agent_custom(IntPtr ctx, string userAgent);

        #endregion

        #region Hyperlink Functions

        /// <summary>
        /// Get all hyperlinks in the document with their bounding boxes
        /// The returned pointer is valid until the next call to this function,
        /// or until the document is reloaded, or the context is destroyed.
        /// </summary>
        /// <param name="ctx">Blitz context</param>
        /// <param name="count">Output: number of hyperlinks found</param>
        /// <returns>Pointer to array of BlitzHyperlink structs</returns>
        [DllImport(DLL_NAME, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr blitz_get_hyperlinks(IntPtr ctx, out uint count);

        #endregion

        #region Helper Methods

        /// <summary>
        /// Get all hyperlinks as a managed array
        /// </summary>
        public static BlitzHyperlink[] GetHyperlinksArray(IntPtr ctx)
        {
            IntPtr linksPtr = blitz_get_hyperlinks(ctx, out uint count);
            
            if (linksPtr == IntPtr.Zero || count == 0)
                return Array.Empty<BlitzHyperlink>();

            BlitzHyperlink[] links = new BlitzHyperlink[count];
            int structSize = Marshal.SizeOf<BlitzHyperlink>();

            for (int i = 0; i < count; i++)
            {
                IntPtr itemPtr = IntPtr.Add(linksPtr, i * structSize);
                links[i] = Marshal.PtrToStructure<BlitzHyperlink>(itemPtr);
            }

            return links;
        }

        /// <summary>
        /// Find the hyperlink at a specific point (e.g., mouse position)
        /// </summary>
        public static BlitzHyperlink? FindHyperlinkAtPoint(IntPtr ctx, float x, float y)
        {
            var links = GetHyperlinksArray(ctx);
            
            foreach (var link in links)
            {
                if (link.Contains(x, y))
                    return link;
            }

            return null;
        }

        #endregion
    }
}
