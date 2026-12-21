using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.AssetPipeline;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the interfaces package: the namespace
	/// identity, the interface hierarchies, the exception and link-record
	/// hierarchies, and the member surface of every contract. These pin the
	/// contract shape (member presence and signatures) so a rename or a removed
	/// member in a future revision fails here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static readonly Type[] AllContractTypes =
		{
			typeof(AssetRuntimeException),
			typeof(AssetMountException),
			typeof(AssetLoadException),
			typeof(AssetTypeMismatchException),
			typeof(AssetLink),
			typeof(VFSLink),
			typeof(OSLink),
			typeof(RTLink),
			typeof(Symlink),
			typeof(Hardlink),
			typeof(Chainlink),
			typeof(ChainlinkVariant),
			typeof(ChainlinkRecord),
			typeof(AssetLinkKind),
			typeof(AssetLinkTags),
			typeof(ArchiveCodecId),
			typeof(ArchiveEntry),
			typeof(ArchiveInfo),
			typeof(ArchiveLocator),
			typeof(DependencyEdge),
			typeof(OffendingAsset),
			typeof(UnmountResult),
			typeof(IArchiveWriter),
			typeof(IAssetArchive),
			typeof(IAssetArchiveSource),
			typeof(IAssetMaterializer<,>),
			typeof(IAssetMaterializerRegistry),
			typeof(IMaterializeContext),
			typeof(IAssetRecord),
			typeof(IAssetRef<>),
			typeof(IAssetRuntime),
			typeof(IAsyncAssetRef<>),
			typeof(IPayloadDeserializer),
			typeof(IReadOnlyArchiveManifest),
			typeof(IReadOnlyAssetRuntime),
			typeof(IRuntimeIntegrityChecker),
			typeof(IWorkScheduler),
		};

		private static MethodInfo RequireMethod(Type type, string name)
		{
			return RequireMethod(type, name, null);
		}

		private static MethodInfo RequireMethod(Type type, string name, Type[] signature)
		{
			MethodInfo method = signature == null
				? type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance)
				: type.GetMethod(name, signature);

			Assert.That(
				method,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				property,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return property;
		}

		[Test]
		public void EveryContractTypeLivesInTheLandedNamespace()
		{
			Assert.That(AllContractTypes.Length, Is.EqualTo(37));

			foreach (Type type in AllContractTypes)
			{
				Assert.That(
					type.Namespace,
					Is.EqualTo("HereticalSolutions.AssetPipeline"),
					$"{type.Name} must live in the landed namespace (D-015 strip of the source generation segment).");
			}
		}

		[Test]
		public void RuntimeContractsComposeTheExpectedHierarchies()
		{
			Assert.That(typeof(IAssetRuntime).IsInterface, Is.True);
			Assert.That(
				typeof(IAssetRuntime).GetInterface(nameof(IReadOnlyAssetRuntime)),
				Is.Not.Null,
				"IAssetRuntime must extend IReadOnlyAssetRuntime.");
			Assert.That(
				typeof(IAssetRuntime).GetInterface(nameof(IAssetMaterializerRegistry)),
				Is.Not.Null,
				"IAssetRuntime must extend IAssetMaterializerRegistry.");

			Assert.That(
				typeof(IAssetRef<>).GetInterface(nameof(IDisposable)),
				Is.Not.Null,
				"IAssetRef<T> must extend IDisposable.");
			Assert.That(
				typeof(IAsyncAssetRef<>).GetInterface(nameof(IDisposable)),
				Is.Not.Null,
				"IAsyncAssetRef<T> must extend IDisposable.");
			Assert.That(
				typeof(IAssetArchive).GetInterface(nameof(IDisposable)),
				Is.Not.Null,
				"IAssetArchive must extend IDisposable.");
		}

		[Test]
		public void ExceptionHierarchyPinsTheTypedRuntimeErrors()
		{
			Assert.That(typeof(AssetRuntimeException).BaseType, Is.EqualTo(typeof(Exception)));

			Type[] sealedSubclasses =
			{
				typeof(AssetMountException),
				typeof(AssetLoadException),
				typeof(AssetTypeMismatchException),
			};

			foreach (Type type in sealedSubclasses)
			{
				Assert.That(type.BaseType, Is.EqualTo(typeof(AssetRuntimeException)), $"{type.Name} must derive from AssetRuntimeException.");
				Assert.That(type.IsSealed, Is.True, $"{type.Name} must be sealed.");
			}

			Assert.That(RequireProperty(typeof(AssetMountException), nameof(AssetMountException.ArchiveName)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetMountException), nameof(AssetMountException.Errors)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetLoadException), nameof(AssetLoadException.Guid)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetLoadException), nameof(AssetLoadException.AssetName)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetLoadException), nameof(AssetLoadException.Reason)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetTypeMismatchException), nameof(AssetTypeMismatchException.RequestedType)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(AssetTypeMismatchException), nameof(AssetTypeMismatchException.ActualType)), Is.Not.Null);
		}

		[Test]
		public void LinkRecordsComposeTheAssetLinkHierarchy()
		{
			Assert.That(typeof(AssetLink).IsAbstract, Is.True);
			Assert.That(RequireProperty(typeof(AssetLink), nameof(AssetLink.Kind)), Is.Not.Null);

			Type[] sealedKinds =
			{
				typeof(VFSLink),
				typeof(OSLink),
				typeof(RTLink),
				typeof(Symlink),
				typeof(Hardlink),
				typeof(Chainlink),
			};

			foreach (Type type in sealedKinds)
			{
				Assert.That(type.IsSealed, Is.True, $"{type.Name} must be sealed.");
				Assert.That(type.BaseType, Is.EqualTo(typeof(AssetLink)), $"{type.Name} must derive from AssetLink.");
			}

			Assert.That(RequireProperty(typeof(VFSLink), nameof(VFSLink.Path)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(OSLink), nameof(OSLink.RelativePath)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(RTLink), nameof(RTLink.Instance)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(Symlink), nameof(Symlink.TargetName)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(Hardlink), nameof(Hardlink.TargetGuid)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(Chainlink), nameof(Chainlink.Name)), Is.Not.Null);
			Assert.That(RequireProperty(typeof(Chainlink), nameof(Chainlink.Variants)), Is.Not.Null);
		}

		[Test]
		public void ArchiveWriterContractExposesTheBakeSurface()
		{
			Type contract = typeof(IArchiveWriter);

			RequireProperty(contract, nameof(IArchiveWriter.DefaultCodec));
			RequireProperty(contract, nameof(IArchiveWriter.BlockSize));
			RequireProperty(contract, nameof(IArchiveWriter.RecipeContentHash));

			MethodInfo addEntry = RequireMethod(contract, nameof(IArchiveWriter.AddEntry));
			ParameterInfo[] addEntryParameters = addEntry.GetParameters();
			Assert.That(addEntryParameters.Length, Is.EqualTo(7));
			Assert.That(addEntryParameters[0].ParameterType, Is.EqualTo(typeof(Guid)));
			Assert.That(addEntryParameters[6].ParameterType, Is.EqualTo(typeof(ArchiveCodecId?)));
			Assert.That(addEntryParameters[6].IsOptional, Is.True);

			Assert.That(RequireMethod(contract, nameof(IArchiveWriter.AddChainlink)).GetParameters()[1].ParameterType, Is.EqualTo(typeof(ChainlinkVariant[])));
			Assert.That(RequireMethod(contract, nameof(IArchiveWriter.AddDependencyEdge)).GetParameters()[1].ParameterType, Is.EqualTo(typeof(Guid[])));
			Assert.That(RequireMethod(contract, nameof(IArchiveWriter.Finalize)).GetParameters()[0].ParameterType, Is.EqualTo(typeof(System.IO.Stream)));
		}

		[Test]
		public void ArchiveContractsExposeTheDirectoryAndSourceSurface()
		{
			Type archive = typeof(IAssetArchive);
			RequireProperty(archive, nameof(IAssetArchive.Info));
			RequireProperty(archive, nameof(IAssetArchive.Manifest));
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryGetEntry), new[] { typeof(string), typeof(ArchiveEntry).MakeByRefType() }), Is.Not.Null);
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryGetEntry), new[] { typeof(Guid), typeof(ArchiveEntry).MakeByRefType() }), Is.Not.Null);
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryOpenRead), new[] { typeof(string), typeof(System.IO.Stream).MakeByRefType() }), Is.Not.Null);
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryOpenRead), new[] { typeof(Guid), typeof(System.IO.Stream).MakeByRefType() }), Is.Not.Null);
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryReadAllBytes), new[] { typeof(string), typeof(byte[]).MakeByRefType() }), Is.Not.Null);
			Assert.That(archive.GetMethod(nameof(IAssetArchive.TryReadAllBytes), new[] { typeof(Guid), typeof(byte[]).MakeByRefType() }), Is.Not.Null);

			Type manifest = typeof(IReadOnlyArchiveManifest);
			Assert.That(RequireProperty(manifest, nameof(IReadOnlyArchiveManifest.Entries)).PropertyType, Is.EqualTo(typeof(System.Collections.Generic.IReadOnlyList<ArchiveEntry>)));
			Assert.That(RequireProperty(manifest, nameof(IReadOnlyArchiveManifest.Chainlinks)).PropertyType, Is.EqualTo(typeof(System.Collections.Generic.IReadOnlyList<ChainlinkRecord>)));
			Assert.That(RequireProperty(manifest, nameof(IReadOnlyArchiveManifest.Dependencies)).PropertyType, Is.EqualTo(typeof(System.Collections.Generic.IReadOnlyList<DependencyEdge>)));

			Type source = typeof(IAssetArchiveSource);
			MethodInfo open = RequireMethod(source, nameof(IAssetArchiveSource.Open));
			Assert.That(open.ReturnType, Is.EqualTo(typeof(IAssetArchive)));
			Assert.That(open.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ArchiveLocator)));
		}

		[Test]
		public void RuntimeContractsExposeTheMountLeaseAndRegistrationSurface()
		{
			Type runtime = typeof(IAssetRuntime);
			MethodInfo mount = RequireMethod(runtime, nameof(IAssetRuntime.Mount));
			Assert.That(mount.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(mount.GetParameters()[0].ParameterType, Is.EqualTo(typeof(IAssetArchive)));
			Assert.That(mount.GetParameters()[1].IsOptional, Is.True);

			MethodInfo unmount = RequireMethod(runtime, nameof(IAssetRuntime.Unmount));
			Assert.That(unmount.ReturnType, Is.EqualTo(typeof(UnmountResult)));
			Assert.That(unmount.GetParameters()[0].ParameterType, Is.EqualTo(typeof(IAssetArchive)));

			MethodInfo[] acquireMethods = runtime
				.GetMethods(BindingFlags.Public | BindingFlags.Instance)
				.Where(method => method.Name == "Acquire" || method.Name == "AcquireAsync")
				.ToArray();

			Assert.That(
				acquireMethods.Any(method =>
					!method.IsGenericMethodDefinition
					&& method.GetParameters().Length == 1
					&& method.GetParameters()[0].ParameterType == typeof(Guid)),
				Is.True,
				"IAssetRuntime must expose the untyped Acquire(Guid) lease.");
			Assert.That(
				acquireMethods.Any(method =>
					method.IsGenericMethodDefinition
					&& method.GetParameters().Length == 1
					&& method.GetParameters()[0].ParameterType == typeof(Guid)),
				Is.True,
				"IAssetRuntime must expose Acquire<T>(Guid)/AcquireAsync<T>(Guid).");
			Assert.That(
				acquireMethods.Any(method =>
					method.IsGenericMethodDefinition
					&& method.GetParameters().Length == 1
					&& method.GetParameters()[0].ParameterType == typeof(string)),
				Is.True,
				"IAssetRuntime must expose Acquire<T>(string)/AcquireAsync<T>(string).");
			Assert.That(RequireMethod(runtime, nameof(IAssetRuntime.RegisterDeserializer)), Is.Not.Null);
			Assert.That(RequireMethod(runtime, nameof(IAssetRuntime.UnregisterDeserializer)), Is.Not.Null);

			Type readOnly = typeof(IReadOnlyAssetRuntime);
			Assert.That(readOnly.GetMethod(nameof(IReadOnlyAssetRuntime.TryGet), new[] { typeof(Guid), typeof(IAssetRecord).MakeByRefType() }), Is.Not.Null);
			Assert.That(readOnly.GetMethod(nameof(IReadOnlyAssetRuntime.TryGet), new[] { typeof(string), typeof(IAssetRecord).MakeByRefType() }), Is.Not.Null);
			Assert.That(RequireMethod(readOnly, nameof(IReadOnlyAssetRuntime.GetVariants)).ReturnType, Is.EqualTo(typeof(System.Collections.Generic.IReadOnlyList<IAssetRecord>)));
			Assert.That(RequireProperty(readOnly, nameof(IReadOnlyAssetRuntime.Loaded)).PropertyType, Is.EqualTo(typeof(System.Collections.Generic.IEnumerable<IAssetRecord>)));
		}

		[Test]
		public void LeaseContractsExposeTheRefcountAndAsyncSurface()
		{
			Type lease = typeof(IAssetRef<int>);
			Assert.That(RequireProperty(lease, "Guid").PropertyType, Is.EqualTo(typeof(Guid)));
			Assert.That(RequireProperty(lease, "IsValid").PropertyType, Is.EqualTo(typeof(bool)));
			Assert.That(RequireProperty(lease, "Value").PropertyType, Is.EqualTo(typeof(int)));

			Type asyncLease = typeof(IAsyncAssetRef<int>);
			Assert.That(RequireProperty(asyncLease, "Progress").PropertyType, Is.EqualTo(typeof(float)));
			Assert.That(RequireProperty(asyncLease, "IsCompleted").PropertyType, Is.EqualTo(typeof(bool)));
			Assert.That(RequireProperty(asyncLease, "IsCanceled").PropertyType, Is.EqualTo(typeof(bool)));
			Assert.That(RequireProperty(asyncLease, "Error").PropertyType, Is.EqualTo(typeof(Exception)));
			Assert.That(RequireMethod(asyncLease, "Result").ReturnType, Is.EqualTo(typeof(IAssetRef<int>)));
			Assert.That(RequireMethod(asyncLease, "Cancel").ReturnType, Is.EqualTo(typeof(void)));
		}

		[Test]
		public void MaterializerContractsExposeTheCompositionSeam()
		{
			Type materializer = typeof(IAssetMaterializer<string, int>);
			Assert.That(RequireProperty(materializer, "TypeTag").PropertyType, Is.EqualTo(typeof(string)));
			MethodInfo materialize = RequireMethod(materializer, "Materialize");
			Assert.That(materialize.ReturnType, Is.EqualTo(typeof(int)));
			Assert.That(materialize.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(materialize.GetParameters()[1].ParameterType, Is.EqualTo(typeof(IMaterializeContext)));

			Type context = typeof(IMaterializeContext);
			Assert.That(RequireProperty(context, nameof(IMaterializeContext.Runtime)).PropertyType, Is.EqualTo(typeof(IAssetRuntime)));
			Assert.That(RequireProperty(context, nameof(IMaterializeContext.Guid)).PropertyType, Is.EqualTo(typeof(Guid)));
			Assert.That(RequireProperty(context, nameof(IMaterializeContext.Name)).PropertyType, Is.EqualTo(typeof(string)));

			Type registry = typeof(IAssetMaterializerRegistry);
			Assert.That(RequireMethod(registry, nameof(IAssetMaterializerRegistry.UnregisterMaterializer)).ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(RequireMethod(registry, nameof(IAssetMaterializerRegistry.HasMaterializer)).ReturnType, Is.EqualTo(typeof(bool)));
		}

		[Test]
		public void DeserializerSchedulerAndIntegrityContractsPinTheirSeams()
		{
			Type deserializer = typeof(IPayloadDeserializer);
			Assert.That(RequireProperty(deserializer, nameof(IPayloadDeserializer.CanDeserializeOffMainThread)).PropertyType, Is.EqualTo(typeof(bool)));
			MethodInfo deserialize = RequireMethod(deserializer, nameof(IPayloadDeserializer.Deserialize));
			Assert.That(deserialize.ReturnType, Is.EqualTo(typeof(object)));
			Assert.That(deserialize.GetParameters()[0].ParameterType, Is.EqualTo(typeof(System.IO.Stream)));
			Assert.That(deserialize.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));

			Type scheduler = typeof(IWorkScheduler);
			Assert.That(RequireMethod(scheduler, nameof(IWorkScheduler.Enqueue)).GetParameters()[0].ParameterType, Is.EqualTo(typeof(Action)));

			Type checker = typeof(IRuntimeIntegrityChecker);
			MethodInfo verify = RequireMethod(checker, "Verify");
			Assert.That(verify.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(verify.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string[]).MakeByRefType()));
		}

		[Test]
		public void TheContractsPackageCarriesNoRuntimeOrArchiveImplementations()
		{
			Assembly assembly = typeof(IAssetRuntime).Assembly;

			Type[] implementors = assembly.GetExportedTypes()
				.Where(type =>
					!type.IsInterface
					&& !type.IsAbstract
					&& (typeof(IAssetRuntime).IsAssignableFrom(type)
						|| typeof(IAssetArchive).IsAssignableFrom(type)
						|| typeof(IAssetMaterializerRegistry).IsAssignableFrom(type)))
				.ToArray();

			Assert.That(
				implementors,
				Is.Empty,
				"The contracts package must not carry runtime/archive implementations; they land with the sibling modules.");
		}
	}
}