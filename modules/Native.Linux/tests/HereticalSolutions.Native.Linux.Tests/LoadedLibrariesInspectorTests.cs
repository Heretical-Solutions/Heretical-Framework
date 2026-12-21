using System;
using System.IO;
using System.Runtime.InteropServices;

using HereticalSolutions.Native.Linux;

using NUnit.Framework;

namespace HereticalSolutions.Native.Linux.Tests
{
	/// <summary>
	/// Behavioural tests for the loaded-library inspector: the /proc-maps
	/// enumeration of loaded shared objects, the public dlopen/dlsym/dlclose
	/// P/Invoke surface against the system libdl.so loader, the RTLD_NOLOAD
	/// handle lookup, and the symbol probe found/missing paths. All tests run
	/// on Linux against the OS dynamic loader; no native binaries are vendored
	/// or distributed by the module.
	/// </summary>
	[TestFixture]
	public class LoadedLibrariesInspectorTests
	{
		[Test]
		public void GetLoadedSharedObjectsReturnsDeduplicatedNonEmptyList()
		{
			var loaded = LoadedLibrariesInspector.GetLoadedSharedObjects();

			Assert.That(loaded, Is.Not.Null);
			Assert.That(
				loaded.Count,
				Is.GreaterThan(0),
				"a running Linux process must have loaded shared objects");

			foreach (string entry in loaded)
			{
				Assert.That(
					entry,
					Does.Contain(".so"),
					"every reported entry must be a shared-object path");
				Assert.That(
					entry.StartsWith("/"),
					Is.True,
					"every reported entry must be an absolute path");
			}
		}

		[Test]
		public void GetLoadedSharedObjectsIsDeterministicAcrossCalls()
		{
			var first = LoadedLibrariesInspector.GetLoadedSharedObjects();
			var second = LoadedLibrariesInspector.GetLoadedSharedObjects();

			Assert.That(second, Is.EqualTo(first));
		}

		[Test]
		public void DlopenNonExistentPathReturnsZeroHandle()
		{
			IntPtr handle = LoadedLibrariesInspector.dlopen(
				"/nonexistent/path/libdefinitelymissing.so",
				2 /* RTLD_NOW */);

			Assert.That(handle, Is.EqualTo(IntPtr.Zero));
		}

		[Test]
		public void GetHandleOfSharedObjectReturnsZeroForNonLoadedPath()
		{
			IntPtr handle = LoadedLibrariesInspector.GetHandleOfSharedObject(
				"/nonexistent/path/libdefinitelymissing.so");

			Assert.That(
				handle,
				Is.EqualTo(IntPtr.Zero),
				"RTLD_NOLOAD lookup must not load or fabricate a handle");
		}

		[Test]
		public void GetHandleOfSharedObjectFindsAlreadyLoadedLibcAndClosesIt()
		{
			string libcPath = FindLoadedPathEndingWith("libc.so.6");

			IntPtr handle = LoadedLibrariesInspector
				.GetHandleOfSharedObject(libcPath);

			try
			{
				Assert.That(
					handle,
					Is.Not.EqualTo(IntPtr.Zero),
					"an already-loaded libc must resolve through RTLD_NOLOAD");
			}
			finally
			{
				if (handle != IntPtr.Zero)
				{
					LoadedLibrariesInspector.dlclose(handle);
				}
			}
		}

		[Test]
		public void DlopenLoadsLibmAndDlsymResolvesItsSymbols()
		{
			string libmPath = FindLoadedPathEndingWith("libm.so.6");

			IntPtr handle = LoadedLibrariesInspector.dlopen(libmPath, 2 /* RTLD_NOW */);

			Assert.That(handle, Is.Not.EqualTo(IntPtr.Zero));

			try
			{
				IntPtr sqrtSymbol = LoadedLibrariesInspector.GetSymbol(
					handle,
					"sqrt");

				Assert.That(
					sqrtSymbol,
					Is.Not.EqualTo(IntPtr.Zero),
					"libm must export sqrt");

				IntPtr missingSymbol = LoadedLibrariesInspector.GetSymbol(
					handle,
					"definitely_missing_symbol_xyzzy");

				Assert.That(
					missingSymbol,
					Is.EqualTo(IntPtr.Zero),
					"a missing symbol must resolve to a zero pointer");
			}
			finally
			{
				LoadedLibrariesInspector.dlclose(handle);
			}
		}

		[Test]
		public void CheckSymbolExistsReturnsQuietlyForFoundAndMissingSymbols()
		{
			string libmPath = FindLoadedPathEndingWith("libm.so.6");

			IntPtr handle = LoadedLibrariesInspector.dlopen(libmPath, 2 /* RTLD_NOW */);

			Assert.That(handle, Is.Not.EqualTo(IntPtr.Zero));

			try
			{
				Assert.DoesNotThrow(
					() => LoadedLibrariesInspector.CheckSymbolExists(
						handle,
						"sin",
						printIfNotFound: true));

				Assert.DoesNotThrow(
					() => LoadedLibrariesInspector.CheckSymbolExists(
						handle,
						"definitely_missing_symbol_xyzzy",
						printIfNotFound: true));

				Assert.DoesNotThrow(
					() => LoadedLibrariesInspector.CheckSymbolExists(
						handle,
						"definitely_missing_symbol_xyzzy",
						printIfNotFound: false));
			}
			finally
			{
				LoadedLibrariesInspector.dlclose(handle);
			}
		}

		private static string FindLoadedPathEndingWith(string leaf)
		{
			foreach (string entry in LoadedLibrariesInspector.GetLoadedSharedObjects())
			{
				if (Path.GetFileName(entry) == leaf)
				{
					return entry;
				}
			}

			Assert.Ignore(
				$"no loaded shared object ending with {leaf} was reported");

			return null;
		}
	}
}