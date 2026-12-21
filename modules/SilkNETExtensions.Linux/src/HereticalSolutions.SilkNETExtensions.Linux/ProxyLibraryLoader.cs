using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HereticalSolutions.Native.Linux;
using Silk.NET.Core.Loader;

namespace HereticalSolutions.SilkNETExtensions.Linux
{
	internal class ProxyLibraryLoader
		: LibraryLoader
	{
		// Cache to track loaded libraries
		private readonly Dictionary<string, nint> loadedLibraries;

		private readonly LibraryLoader innerLibraryLoader;

		private readonly MethodInfo coreLoadNativeLibraryMethodInfo;

		private readonly MethodInfo coreLoadFunctionPointerMethodInfo;

		private readonly MethodInfo coreFreeNativeLibraryMethodInfo;

		public ProxyLibraryLoader()
		{
			loadedLibraries = new Dictionary<string, nint>();

			var libraries = LoadedLibrariesInspector.GetLoadedSharedObjects();

			foreach (var library in libraries)
			{
				IntPtr handle = LoadedLibrariesInspector.GetHandleOfSharedObject(
					library);

				if (handle != IntPtr.Zero)
				{
					string libraryName = Path.GetFileName(
						library);

					loadedLibraries[libraryName] = handle;

					// logger.Log(
					// $"Preloaded library '{library}' with handle {handle}");
				}
			}

			// Create an instance of the UnixLibraryLoader
			innerLibraryLoader = LibraryLoader.GetPlatformDefaultLoader();

			coreLoadNativeLibraryMethodInfo =
				innerLibraryLoader
					.GetType()
					.GetMethod(
						"CoreLoadNativeLibrary",
						BindingFlags.NonPublic | BindingFlags.Instance);

			coreLoadFunctionPointerMethodInfo =
				innerLibraryLoader
					.GetType()
					.GetMethod(
						"CoreLoadFunctionPointer",
						BindingFlags.NonPublic | BindingFlags.Instance);

			coreFreeNativeLibraryMethodInfo =
				innerLibraryLoader
					.GetType()
					.GetMethod(
						"CoreFreeNativeLibrary",
						BindingFlags.NonPublic | BindingFlags.Instance);
		}

		// Override CoreLoadNativeLibrary to first check if the library is loaded
		protected override nint CoreLoadNativeLibrary(string name)
		{
			// Check if the library has already been loaded
			if (loadedLibraries.TryGetValue(
				name,
				out var existingHandle))
			{
				// logger.Log(
				// $"Library '{name}' already loaded. Returning existing handle");
				return existingHandle;
			}

			// If not loaded, fall back to UnixLibraryLoader to load it
			// nint handle = innerLibraryLoader.CoreLoadNativeLibrary(name);
			nint handle = (nint)coreLoadNativeLibraryMethodInfo.Invoke(
				innerLibraryLoader,
				new object[] { name });

			// If successful, add it to our loaded library cache
			if (handle != IntPtr.Zero)
			{
				loadedLibraries[name] = handle;
			}

			return handle;
		}

		// Optionally, override other methods for function pointer loading, freeing libraries, etc.
		protected override nint CoreLoadFunctionPointer(
			nint handle,
			string functionName)
		{
			// return innerLibraryLoader.CoreLoadFunctionPointer(
			// handle,
			// functionName);
			return (nint)coreLoadFunctionPointerMethodInfo.Invoke(
				innerLibraryLoader,
				new object[] { handle, functionName });
		}

		protected override void CoreFreeNativeLibrary(
			nint handle)
		{
			// innerLibraryLoader.CoreFreeNativeLibrary(
			// handle);
			coreFreeNativeLibraryMethodInfo.Invoke(
				innerLibraryLoader,
				new object[] { handle });
		}
	}
}
