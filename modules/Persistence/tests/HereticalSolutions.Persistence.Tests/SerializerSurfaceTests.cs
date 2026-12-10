using System;
using System.Linq;
using System.Reflection;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Variant parity guard: the four <see cref="Serializer"/>
	/// partials must present matching public surfaces — every sync operation has
	/// an async counterpart, every whole operation has a block counterpart, and
	/// the async-block variant has both.
	/// </summary>
	[TestFixture]
	public class SerializerSurfaceTests
	{
		private static readonly string[] OperationPrefixes =
		{
			"Serialize",
			"Deserialize",
			"Populate"
		};

		[Test]
		public void Serializer_ImplementsAllFourVariantInterfaces()
		{
			var serializerType = typeof(Serializer);

			Assert.IsTrue(
				typeof(ISerializer).IsAssignableFrom(serializerType),
				"Serializer does not implement ISerializer");

			Assert.IsTrue(
				typeof(IAsyncSerializer).IsAssignableFrom(serializerType),
				"Serializer does not implement IAsyncSerializer");

			Assert.IsTrue(
				typeof(IBlockSerializer).IsAssignableFrom(serializerType),
				"Serializer does not implement IBlockSerializer");

			Assert.IsTrue(
				typeof(IAsyncBlockSerializer).IsAssignableFrom(serializerType),
				"Serializer does not implement IAsyncBlockSerializer");
		}

		[Test]
		public void Serializer_SyncOperations_HaveAsyncCounterparts()
		{
			var syncMethods = GetOperationMethods(typeof(ISerializer));

			var asyncMethodNames = typeof(IAsyncSerializer)
				.GetMethods()
				.Select(m => m.Name)
				.ToHashSet();

			foreach (var syncMethod in syncMethods)
			{
				var expectedAsyncName = syncMethod + "Async";

				Assert.IsTrue(
					asyncMethodNames.Contains(expectedAsyncName),
					$"IAsyncSerializer is missing the async counterpart of ISerializer.{syncMethod} " +
					$"(expected {expectedAsyncName})");
			}
		}

		[Test]
		public void Serializer_SyncOperations_HaveBlockCounterparts()
		{
			var syncMethods = GetOperationMethods(typeof(ISerializer));

			var blockMethodNames = typeof(IBlockSerializer)
				.GetMethods()
				.Select(m => m.Name)
				.ToHashSet();

			foreach (var syncMethod in syncMethods)
			{
				var expectedBlockName = syncMethod + "Block";

				Assert.IsTrue(
					blockMethodNames.Contains(expectedBlockName),
					$"IBlockSerializer is missing the block counterpart of ISerializer.{syncMethod} " +
					$"(expected {expectedBlockName})");
			}
		}

		[Test]
		public void Serializer_SyncOperations_HaveAsyncBlockCounterparts()
		{
			var syncMethods = GetOperationMethods(typeof(ISerializer));

			var asyncBlockMethodNames = typeof(IAsyncBlockSerializer)
				.GetMethods()
				.Select(m => m.Name)
				.ToHashSet();

			foreach (var syncMethod in syncMethods)
			{
				var expectedName = syncMethod + "BlockAsync";

				Assert.IsTrue(
					asyncBlockMethodNames.Contains(expectedName),
					$"IAsyncBlockSerializer is missing the async-block counterpart of ISerializer.{syncMethod} " +
					$"(expected {expectedName})");
			}
		}

		[Test]
		public void Serializer_AsyncOperations_HaveAsyncBlockCounterparts()
		{
			var asyncMethods = typeof(IAsyncSerializer)
				.GetMethods()
				.Select(m => m.Name)
				.Where(IsOperationName)
				.ToList();

			var asyncBlockMethodNames = typeof(IAsyncBlockSerializer)
				.GetMethods()
				.Select(m => m.Name)
				.ToHashSet();

			foreach (var asyncMethod in asyncMethods)
			{
				// SerializeAsync → SerializeBlockAsync
				var expectedName = asyncMethod.Replace("Async", "BlockAsync");

				Assert.IsTrue(
					asyncBlockMethodNames.Contains(expectedName),
					$"IAsyncBlockSerializer is missing the block counterpart of IAsyncSerializer.{asyncMethod} " +
					$"(expected {expectedName})");
			}
		}

		private static System.Collections.Generic.List<string> GetOperationMethods(
			Type interfaceType)
		{
			return interfaceType
				.GetMethods()
				.Select(m => m.Name)
				.Where(IsOperationName)
				.Distinct()
				.ToList();
		}

		private static bool IsOperationName(
			string methodName)
		{
			foreach (var prefix in OperationPrefixes)
			{
				if (methodName.StartsWith(prefix))
				{
					return true;
				}
			}

			return false;
		}
	}
}
