using System;
using System.Reflection;
using Silk.NET.Core.Contexts;
using Silk.NET.Core.Loader;
using Silk.NET.SDL;

namespace HereticalSolutions.SilkNETExtensions.Linux
{
	public static class SilkNETExtensionsLinux
	{
		public static Sdl GetApi()
		{
			// Get the type of the internal class `SDLLibraryNameContainer` using the fully qualified name
			Type nameContainerClassType = typeof(Sdl)
				.Assembly
				.GetType("Silk.NET.SDL.SDLLibraryNameContainer");

			if (nameContainerClassType != null)
			{
				object nameContainerInstance = null;

				// Use ConstructorInfo to find the constructor and invoke it directly.
				ConstructorInfo constructorInfo = nameContainerClassType.
					GetConstructor(
						BindingFlags.Public | BindingFlags.Instance,
						null,
						Type.EmptyTypes,
						null);

				if (constructorInfo != null)
				{
					try
					{
						// Create an instance using the constructor.
						nameContainerInstance = constructorInfo.Invoke(null); // Passing null since it's parameterless.

						// logger.Log(
						// "Instance created successfully.");
					}
					catch (Exception)
					{
						// logger.LogError(
						// $"Failed to create instance: {ex.Message}");
					}
				}
				else
				{
					// logger.LogError(
					// "Constructor not found.");
				}

				// Invoke the public method PrintName on the private class instance
				MethodInfo getLibraryNamesMethodInfo = nameContainerClassType
					.GetMethod(
						"GetLibraryNames",
						BindingFlags.Public | BindingFlags.Instance);

				var names = getLibraryNamesMethodInfo.Invoke(
					nameContainerInstance,
					null)
					as string[];

				return new Sdl(
					CreateDefaultContext(
						names));
			}

			throw new Exception("Failed to retrieve SDL library names.");
		}

		public static INativeContext CreateDefaultContext(
			string[] n)
		{
			foreach (string text in n)
			{
				if (TryCreateDefaultNativeContext(
					text,
					out DefaultNativeContext result))
				{
					return (INativeContext)(object)result;
				}
			}

			return Sdl.CreateDefaultContext(n);
		}

		public static bool TryCreateDefaultNativeContext(
			string name,
			out DefaultNativeContext context)
		{
			if (!UnmanagedLibrary.TryCreate(
				name,

				// LibraryLoader.GetPlatformDefaultLoader(),
				new ProxyLibraryLoader(),
				PathResolver.Default,
				out UnmanagedLibrary library))
			{
				context = null;

				return false;
			}

			context = new DefaultNativeContext(
				library);

			return true;
		}
	}
}
