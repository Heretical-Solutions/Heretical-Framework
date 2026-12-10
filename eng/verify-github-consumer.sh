#!/usr/bin/env bash
# Verify a real GitHub Packages consumer using the published coordinated release.
set -euo pipefail
ROOT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd -P)"
MANIFEST="$ROOT/packaging/release-manifest.json"
LOCAL_CONFIG="$ROOT/artifacts/credentials/github-nuget.config"
if [[ -n "${GITHUB_NUGET_CONFIG:-}" ]]; then
  CONFIG="$GITHUB_NUGET_CONFIG"
elif [[ -f "$LOCAL_CONFIG" ]]; then
  CONFIG="$LOCAL_CONFIG"
else
  CONFIG="${NUGET_CONFIG_FILE:-${HOME:-/root}/.nuget/NuGet/NuGet.Config}"
fi
CONSUMER="$ROOT/artifacts/verification/github-consumer"
if [[ ! -f "$CONFIG" ]]; then
  printf 'error: configure read:packages credentials with eng/configure-github-nuget.sh first\n' >&2
  exit 2
fi
python3 "$ROOT/eng/release-manifest.py" --verify
VERSION="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1],encoding="utf-8"))["version"])' "$MANIFEST")"
# Enforce the version guard loudly instead of via a silent step-level evaluate gate:
# the coordinated manifest is the source of truth, and any explicit RELEASE_VERSION
# must match it. In CI an explicit version is required, so a consumer run cannot
# pass by having been silently skipped.
REQUESTED_VERSION="${RELEASE_VERSION:-}"
if [[ -n "$REQUESTED_VERSION" && "$REQUESTED_VERSION" != "$VERSION" ]]; then
  printf 'error: RELEASE_VERSION=%s does not match the coordinated manifest version %s\n' \
    "$REQUESTED_VERSION" "$VERSION" >&2
  exit 2
fi
if [[ -z "$REQUESTED_VERSION" && -n "${CI:-}" ]]; then
  printf 'error: consumer verification requires an explicit RELEASE_VERSION (manifest version %s)\n' \
    "$VERSION" >&2
  exit 2
fi
EXPECTED_PACKAGES=(
  HereticalSolutions.Allocations
  HereticalSolutions.Allocations.Async
  HereticalSolutions.Allocations.Async.Interfaces
  HereticalSolutions.Allocations.Interfaces
  HereticalSolutions.Asynchronous
  HereticalSolutions.Builders
  HereticalSolutions.Logging.Interfaces
  HereticalSolutions.Metadata.Interfaces
  HereticalSolutions.MVVM
  HereticalSolutions.MVVM.Interfaces
  HereticalSolutions.LifetimeManagement.Interfaces
  HereticalSolutions.Logging
  HereticalSolutions.SpacePartitioning
  HereticalSolutions.SpacePartitioning.Interfaces
  HereticalSolutions.FloatingOrigin
  HereticalSolutions.FloatingOrigin.Interfaces
  HereticalSolutions.FloatingOrigin.DI
  HereticalSolutions.DI.Interfaces
  HereticalSolutions.Frustum
  HereticalSolutions.Frustum.Interfaces
  HereticalSolutions.Volumes
  HereticalSolutions.Volumes.Interfaces
  HereticalSolutions.Grid
  HereticalSolutions.Grid.Interfaces
  HereticalSolutions.Culling
  HereticalSolutions.Culling.Interfaces
  HereticalSolutions.Particles
  HereticalSolutions.Particles.Interfaces
  HereticalSolutions.Networking.FileTransfer
  HereticalSolutions.Networking.FileTransfer.Interfaces
  HereticalSolutions.ObjectPools
  HereticalSolutions.ObjectPools.Interfaces
  HereticalSolutions.ObjectPools.DI
  HereticalSolutions.ObjectPools.Decorators
  HereticalSolutions.ObjectPools.Decorators.Adoption
  HereticalSolutions.ObjectPools.Decorators.Cleanup
  HereticalSolutions.ObjectPools.Decorators.Timers
  HereticalSolutions.Collections
  HereticalSolutions.Collections.Interfaces
  HereticalSolutions.Collections.DI
  HereticalSolutions.Collections.Concurrent
  HereticalSolutions.Collections.Unmanaged
  HereticalSolutions.Readline
  HereticalSolutions.Readline.Interfaces
  HereticalSolutions.Readline.DI
  HereticalSolutions.Repositories
  HereticalSolutions.Repositories.Interfaces
  HereticalSolutions.Repositories.DI
  HereticalSolutions.Repositories.Async
  HereticalSolutions.Repositories.Async.Interfaces
  HereticalSolutions.Repositories.Concurrent
  HereticalSolutions.Repositories.TypeExtensions
  HereticalSolutions.Stateful.Interfaces
  HereticalSolutions.Delegates
  HereticalSolutions.Delegates.Interfaces
  HereticalSolutions.Delegates.Async.Interfaces
  HereticalSolutions.Delegates.Async
  HereticalSolutions.Delegates.Concurrent
  HereticalSolutions.Delegates.DI
  HereticalSolutions.Bags.NonAlloc
  HereticalSolutions.Bags.Interfaces
  HereticalSolutions.Synchronization.DI
  HereticalSolutions.Synchronization.Interfaces
  HereticalSolutions.Synchronization.Time
  HereticalSolutions.Synchronization.Time.Interfaces
  HereticalSolutions.Synchronization.Time.TimerManagers
  HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces
  HereticalSolutions.Synchronization.Time.Timers
  HereticalSolutions.Synchronization.Time.Timers.Interfaces
  HereticalSolutions.Synchronization.Time.Timers.Persistence
  HereticalSolutions.FSM.Interfaces
)
printf 'Consumer verification: version=%s selected-packages=%d config=%s\n' \
  "$VERSION" "${#EXPECTED_PACKAGES[@]}" "$CONFIG"
rm -rf -- "$CONSUMER"
mkdir -p -- "$CONSUMER"
cp -- "$CONFIG" "$CONSUMER/NuGet.config"
cat > "$CONSUMER/Directory.Build.props" <<'EOF'
<Project />
EOF
cat > "$CONSUMER/Directory.Packages.props" <<'EOF'
<Project />
EOF
cat > "$CONSUMER/PackageConsumer.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFrameworks>net10.0</TargetFrameworks>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="HereticalSolutions.Allocations.Async" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.MVVM" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.SpacePartitioning" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.FloatingOrigin.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Frustum" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Volumes" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Grid" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Culling" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Particles" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Networking.FileTransfer" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.Decorators" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.Decorators.Adoption" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.Decorators.Cleanup" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.ObjectPools.Decorators.Timers" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Collections" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Collections.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Collections.Concurrent" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Collections.Unmanaged" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Readline" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Readline.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Repositories" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Repositories.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Repositories.Async" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Repositories.Concurrent" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Repositories.TypeExtensions" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates.Async.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates.Async" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates.Concurrent" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Delegates.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Bags.NonAlloc" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.Timers.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.DI" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.TimerManagers" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.Timers" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.Synchronization.Time.Timers.Persistence" Version="$VERSION" />
    <PackageReference Include="HereticalSolutions.FSM.Interfaces" Version="$VERSION" />
  </ItemGroup>
</Project>
EOF
cat > "$CONSUMER/Program.cs" <<'EOF'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using HereticalSolutions.Allocations;
using HereticalSolutions.Allocations.Async;
using HereticalSolutions.Allocations.Async.Factories;
using HereticalSolutions.Asynchronous;
using HereticalSolutions.Bags.Factories;
using HereticalSolutions.Collections;
using HereticalSolutions.Collections.DI;
using HereticalSolutions.Collections.Factories;
using HereticalSolutions.Collections.Concurrent.Factories;
using HereticalSolutions.Collections.Unmanaged;
using HereticalSolutions.Culling;
using HereticalSolutions.Delegates;
using HereticalSolutions.Delegates.Async;
using HereticalSolutions.Delegates.Async.Factories;
using HereticalSolutions.Delegates.Concurrent;
using HereticalSolutions.Delegates.Concurrent.Factories;
using HereticalSolutions.Delegates.DI;
using HereticalSolutions.Delegates.Factories;
using HereticalSolutions.DI;
using HereticalSolutions.FloatingOrigin;
using HereticalSolutions.FloatingOrigin.DI;
using HereticalSolutions.Frustum;
using HereticalSolutions.FSM;
using HereticalSolutions.Grid;
using HereticalSolutions.Logging;
using HereticalSolutions.Metadata;
using HereticalSolutions.MVVM;
using HereticalSolutions.Networking.FileTransfer;
using HereticalSolutions.ObjectPools;
using HereticalSolutions.ObjectPools.Builders;
using HereticalSolutions.ObjectPools.DI;
using HereticalSolutions.ObjectPools.Factories;
using HereticalSolutions.ObjectPools.Decorators;
using HereticalSolutions.ObjectPools.Decorators.Timers;
using HereticalSolutions.ObjectPools.Decorators.Timers.Factories;
using HereticalSolutions.ObjectPools.Decorators.Adoption;
using HereticalSolutions.ObjectPools.Decorators.Cleanup;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Builders;
using HereticalSolutions.ObjectPools.Decorators.Cleanup.Factories;
using HereticalSolutions.Particles;
using HereticalSolutions.Readline;
using HereticalSolutions.Readline.DI;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Async;
using HereticalSolutions.Repositories.Async.Factories;
using HereticalSolutions.Repositories.DI;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Repositories.TypeExtensions;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Synchronization;
using HereticalSolutions.Synchronization.DI;
using HereticalSolutions.Synchronization.Time;
using HereticalSolutions.Synchronization.Time.Factories;
using HereticalSolutions.Synchronization.Time.TimerManagers;
using HereticalSolutions.Synchronization.Time.TimerManagers.Factories;
using HereticalSolutions.Synchronization.Time.Timers;
using HereticalSolutions.Synchronization.Time.Timers.Factories;
using HereticalSolutions.Volumes;

var context = new AsyncAllocationContext<string>(
    new AllocationDescriptor { Rule = EAllocationAmountRule.ADD_ONE },
    () => AsyncAllocationDelegates.InstanceAllocationDelegate("github"),
    new AsyncDelegateAllocationCallback<string>((_, __) => System.Threading.Tasks.Task.CompletedTask));
if (await context.AllocationDelegate() != "github")
    throw new Exception("GitHub Allocations.Async consumer failed.");
var property = new ObservableProperty<int>(1);
property.Value = 2;
if (property.Value != 2)
    throw new Exception("GitHub MVVM consumer failed.");
var extent = new AABB2(-Vector2.One, Vector2.One);
var index = SpacePartitioningFactory.CreateLooseQuadtree<int>(extent);
index.Insert(7, AABB2.FromCenterSize(Vector2.Zero, Vector2.One));
var results = new int[1];
if (index.Query(extent, results) != 1 || results[0] != 7)
    throw new Exception("GitHub SpacePartitioning consumer failed.");
var container = DispatchProxy.Create<IRegistrationContainer, ContainerProxy>();
new FloatingOriginBinder().Bind(container);
var registrations = ((ContainerProxy)container).Registrations;
var provider = registrations.Single(r => r.Service == typeof(WorldOffsetProvider)).Instance;
var coordinate = registrations.Single(r => r.Service == typeof(IWorldOffsetProvider)).Instance;
if (!ReferenceEquals(provider, coordinate))
    throw new Exception("GitHub FloatingOrigin DI consumer failed.");
var frustumProjection = Matrix4x4.CreateOrthographic(10f, 10f, 1f, 20f);
var frustum = Frustum3Ops.ExtractFromViewProjection(in frustumProjection);
var frustumBounds = new AABB3(new Vector3(-1f, -1f, -6f), new Vector3(1f, 1f, -4f));
var frustumPoint = new Vector3(0f, 0f, -5f);
if (FrustumQueries.ClassifyAABB(in frustum, in frustumBounds) != EFrustumClassification.Inside
    || FrustumQueries.ClosestPoint(in frustum, frustumPoint) != frustumPoint)
    throw new Exception("GitHub Frustum consumer failed.");
var volumeRegistry = new VolumeRegistry();
var volume = new VolumeInstance(new SphereVolume(Vector3.Zero, 1f));
volumeRegistry.Add(volume);
var volumeVisitor = new VolumeVisitor();
volumeRegistry.QueryPoint(Vector3.Zero, ref volumeVisitor);
if (volumeRegistry.Count != 1 || volumeVisitor.Count != 1)
    throw new Exception("GitHub Volumes consumer failed.");
var gridTopology = new GridTopology<CellData8>();
var gridInstance = new GridInstance<CellData8>(1, 2, 2, GridPlacement.Identity(Vector2.One));
gridTopology.Register<CellData8>(gridInstance);
var gridAddress = new GridAddress(1, new GridCoordinates(1, 1));
var gridCell = new CellData8 { SurfaceType = 9 };
if (!gridTopology.TryWriteCell(gridAddress, gridCell)
    || !gridTopology.TryReadCell(gridAddress, out var readGridCell)
    || readGridCell.SurfaceType != 9)
    throw new Exception("GitHub Grid consumer failed.");
var cullingView = new CullingView(Vector3.Zero, ulong.MaxValue);
var cullingGroup = new CullingGroup("github");
var cullingItem = new CullingItem(AABB3.FromCenterRadius(new Vector3(0f, 0f, -10f), 1f));
cullingGroup.Add(cullingItem);
if (cullingGroup.Update(in cullingView) != 1 || !cullingGroup.IsVisible(cullingItem, 0))
    throw new Exception("GitHub Culling consumer failed.");
var particles = new ParticleSystemFactory().Create(new ParticleSystemSettings());
particles.Play();
particles.Tick(1f);
if (!particles.IsAlive || particles.Stats == null || particles.Stats.AliveCount <= 0 || particles.Stats.PoolCapacity != 1000)
    throw new Exception("GitHub Particles consumer failed.");
particles.Dispose();
var fileTransferClient = new TransferClient(new FileTransferSettings());
var transferCheckpoint = new TransferCheckpoint { Url = "https://example.com/a.bin", DestinationPath = "a.bin", Mode = EAcquisitionMode.KnownSize, TotalBytes = 0 };
var transferCheckpointText = new CheckpointJsonSerializer().Serialize(transferCheckpoint);
if (new CheckpointJsonSerializer().Deserialize(transferCheckpointText).Url != transferCheckpoint.Url)
    throw new Exception("GitHub Networking.FileTransfer consumer failed.");
fileTransferClient.Dispose();
var readlineConsole = new DevConsole(10, 10);
var readlineResult = readlineConsole.ExecuteCommand("echo github");
if (!readlineResult.Success || !readlineConsole.Output.Snapshot().Any(message => message.Text == "github"))
    throw new Exception("GitHub Readline consumer failed.");
var readlineContainer = DispatchProxy.Create<IRegistrationContainer, ReadlineContainerProxy>();
new ReadlineBinder().Bind(readlineContainer);
var readlineRegistration = ((ReadlineContainerProxy)readlineContainer).LastRegistrationTypes;
if (readlineRegistration == null || readlineRegistration[0] != typeof(ICommandRegistry) || readlineRegistration[1] != typeof(CommandRegistry))
    throw new Exception("GitHub Readline.DI consumer failed.");
var poolPolicy = new PoolPolicyBuilder()
    .WithInitialPopulation(AllocationAmount.One())
    .WithGrowth(GrowthRule.Fixed(2))
    .Build();
if (poolPolicy.InitialPopulation.Count != 1 || poolPolicy.Growth.Rule != EGrowthRule.ADD_FIXED)
    throw new Exception("GitHub ObjectPools.Interfaces consumer failed.");
try
{
    new PoolPolicyBuilder().WithMinCapacity(-1).Build();
    throw new Exception("GitHub ObjectPools accepted an illegal policy.");
}
catch (PoolPolicyException)
{
}
IPoolPopArgument[] poolArgs = new IPoolPopArgument[] { new PoolArgument() };
if (!poolArgs.TryGet(out PoolArgument poolArgument) || poolArgument == null)
    throw new Exception("GitHub ObjectPools pop-argument helper failed.");
var collectionsBuffer = new CircularBuffer<int>(new int[3]);
collectionsBuffer.TryProduce(1);
collectionsBuffer.TryProduce(2);
collectionsBuffer.TryProduce(3);
if (collectionsBuffer.TryProduce(4) || !collectionsBuffer.TryConsume(out var collectionsFirst) || collectionsFirst != 1)
    throw new Exception("GitHub Collections buffer consumer failed.");
if (!collectionsBuffer.TryProduce(4) || !collectionsBuffer.TryConsume(out var collectionsSecond) || collectionsSecond != 2)
    throw new Exception("GitHub Collections wrap-around failed.");
var collectionsLeaf = new BPlusTreeNode<int> { IsLeaf = true, Keys = new[] { 1, 2, 3 }, KeysCount = 3 };
var collectionsSum = 0;
foreach (var collectionsKey in new BPlusTreeEnumerable<int>(collectionsLeaf))
    collectionsSum += collectionsKey;
if (collectionsSum != 6 || !typeof(IBPlusTree<int>).IsAssignableFrom(typeof(BPlusTree<int>)))
    throw new Exception("GitHub Collections tree surface failed.");
// Rung 3 (D-041) local-only additions: the ObjectPools implementation is now a
// reachable TIP package and Collections' CollectionFactory is landed. These
// exercises mirror the module-level local-package consumers; real-feed
// verification of this block requires the published coordinated release.
var githubPoolPolicy = new PoolPolicyBuilder()
    .WithInitialPopulation(AllocationAmount.Fixed(2))
    .WithGrowth(GrowthRule.Fixed(2))
    .WithDrainResponse(EDrainResponse.EXPAND)
    .Build();
var githubPoolAllocated = 0;
IPool<int> githubPool = new ObjectPoolBuilder<int>(PoolCoreFactories.Instance)
    .New()
    .WithPolicy(githubPoolPolicy)
    .WithStorage(EPoolStorageKind.STACK)
    .WithAllocationDelegate(() => ++githubPoolAllocated)
    .WithSyncStrategy(NullSyncStrategy.Instance)
    .Build();
var githubPoolA = githubPool.Pop();
var githubPoolB = githubPool.Pop();
if (githubPoolA == githubPoolB)
    throw new Exception("GitHub ObjectPools issued the same element twice.");
var githubPoolAfterInitial = githubPoolAllocated;
githubPool.Push(githubPoolA);
githubPool.Push(githubPoolB);
var githubPoolRecycled = githubPool.Pop();
if (githubPoolAllocated != githubPoolAfterInitial
    || (githubPoolRecycled != githubPoolA && githubPoolRecycled != githubPoolB))
    throw new Exception("GitHub ObjectPools recycling failed.");
var githubCollectionFactory = new CollectionFactory(new PoolCoreFactory(), null);
IBPlusTree<int> githubFactoryTree = githubCollectionFactory.BuildBPlusTree<int>();
for (var githubTreeKey = 0; githubTreeKey < 50; githubTreeKey++)
    githubFactoryTree.Insert(githubTreeKey);
if (!githubFactoryTree.Search(25) || githubFactoryTree.Count != 50)
    throw new Exception("GitHub Collections factory tree failed.");
// Rung 4 (D-041) local-only addition: the deferred Collections DI binder is now a
// reachable TIP package. Real-feed verification of this block requires the
// published coordinated release.
var collectionsBinderAttribute = typeof(CollectionsBinder).GetCustomAttribute<BinderAttribute>();
if (collectionsBinderAttribute == null
    || collectionsBinderAttribute.Priority != 10
    || collectionsBinderAttribute.Module != "Collections"
    || collectionsBinderAttribute.BindTargets.Length != 1
    || collectionsBinderAttribute.BindTargets[0] != typeof(ICollectionFactory))
    throw new Exception("GitHub Collections.DI binder metadata failed.");
var collectionsContainer = DispatchProxy.Create<IRegistrationContainer, CollectionsContainerProxy>();
new CollectionsBinder().Bind(collectionsContainer);
var collectionsRegistration = ((CollectionsContainerProxy)collectionsContainer).LastRegistrationTypes;
if (collectionsRegistration == null
    || collectionsRegistration[0] != typeof(ICollectionFactory)
    || collectionsRegistration[1] != typeof(CollectionFactory))
    throw new Exception("GitHub Collections.DI consumer failed.");
// Rung 5 (D-041) local-only addition: the deferred ObjectPools DI binder is now a
// reachable TIP package. Real-feed verification of this block requires the
// published coordinated release.
var objectPoolsBinderAttribute = typeof(ObjectPoolsBinder).GetCustomAttribute<BinderAttribute>();
if (objectPoolsBinderAttribute == null
    || objectPoolsBinderAttribute.Priority != 20
    || objectPoolsBinderAttribute.Module != "ObjectPools"
    || objectPoolsBinderAttribute.BindTargets.Length != 3
    || objectPoolsBinderAttribute.BindTargets[0] != typeof(IPoolCoreFactory)
    || objectPoolsBinderAttribute.BindTargets[1] != typeof(IPoolStorageFactory)
    || objectPoolsBinderAttribute.BindTargets[2] != typeof(IPoolLeaseFactory))
    throw new Exception("GitHub ObjectPools.DI binder metadata failed.");
var objectPoolsContainer = DispatchProxy.Create<IRegistrationContainer, ObjectPoolsContainerProxy>();
new ObjectPoolsBinder().Bind(objectPoolsContainer);
var objectPoolsProxy = (ObjectPoolsContainerProxy)objectPoolsContainer;
if (objectPoolsProxy.Singletons.Count != 2
    || objectPoolsProxy.Singletons[0][0] != typeof(IPoolCoreFactory) || objectPoolsProxy.Singletons[0][1] != typeof(PoolCoreFactory)
    || objectPoolsProxy.Singletons[1][0] != typeof(IPoolStorageFactory) || objectPoolsProxy.Singletons[1][1] != typeof(PoolStorageFactory)
    || objectPoolsProxy.Instances.Count != 1
    || objectPoolsProxy.Instances[0].Service != typeof(IPoolLeaseFactory)
    || !ReferenceEquals(objectPoolsProxy.Instances[0].Instance, PoolLeaseFactory.Instance))
    throw new Exception("GitHub ObjectPools.DI consumer failed.");
// Repositories (Wave C item 4, D-042) local-only addition: the dictionary and
// B+ tree repository backings are now reachable TIP packages, and the B+ tree
// factory seam is the accepted ICollectionFactory contract, so this exercises the
// real merged CollectionFactory behind the interface. These exercises mirror the
// module-level local-package consumers; real-feed verification of this block
// requires the published coordinated release.
var githubRepositoryFactory = new RepositoryFactory(null);
IRepository<string, int> githubDictionary = githubRepositoryFactory.BuildDictionaryRepository<string, int>();
githubDictionary.Add("a", 1);
githubDictionary.AddOrUpdate("b", 2);
if (!githubDictionary.Has("a") || githubDictionary.Get("a") != 1 || !githubDictionary.TryGet("b", out var githubB) || githubB != 2 || githubDictionary.Count != 2)
    throw new Exception("GitHub Repositories dictionary backing failed.");
if (!githubDictionary.TryRemove("a") || githubDictionary.TryRemove("a"))
    throw new Exception("GitHub Repositories dictionary removal failed.");
var githubTreeFactory = new BPlusTreeRepositoryFactory(
    new CollectionFactory(new PoolCoreFactory(), null),
    null);
IRepository<string, int> githubTree = githubTreeFactory.BuildBPlusTreeRepository<string, int>();
githubTree.Add("c", 3);
githubTree.Add("a", 1);
githubTree.Add("b", 2);
if (!githubTree.TryGet("b", out var githubTreeB) || githubTreeB != 2 || githubTree.Count != 3)
    throw new Exception("GitHub Repositories B+ tree backing failed.");
var githubTreeKeys = new List<string>();
foreach (var githubTreeKey in githubTree.Keys)
    githubTreeKeys.Add(githubTreeKey);
if (string.Join(",", githubTreeKeys) != "a,b,c")
    throw new Exception("GitHub Repositories B+ tree ordering failed.");
githubTree.Clear();
if (githubTree.Count != 0)
    throw new Exception("GitHub Repositories B+ tree clear failed.");
IInstanceRepository githubInstances = githubRepositoryFactory.BuildDictionaryInstanceRepository();
githubInstances.Add<string>("hello");
githubInstances.Add(typeof(int), 42);
if (!githubInstances.Has<string>() || githubInstances.Get<string>() != "hello" || !githubInstances.TryGet<int>(out var githubInt) || githubInt != 42 || githubInstances.Count != 2)
    throw new Exception("GitHub Repositories instance registry failed.");
githubInstances.Dispose();
if (githubInstances.Count != 0)
    throw new Exception("GitHub Repositories instance clear failed.");
// Repositories.DI (D-042) local-only addition: the deferred Repositories DI binder
// is now a reachable TIP package. Real-feed verification of this block requires the
// published coordinated release.
var repositoriesBinderAttribute = typeof(RepositoriesBinder).GetCustomAttribute<BinderAttribute>();
if (repositoriesBinderAttribute == null
    || repositoriesBinderAttribute.Priority != 10
    || repositoriesBinderAttribute.Module != "Repositories"
    || repositoriesBinderAttribute.BindTargets.Length != 2
    || repositoriesBinderAttribute.BindTargets[0] != typeof(IRepositoryFactory)
    || repositoriesBinderAttribute.BindTargets[1] != typeof(RepositoryFactory))
    throw new Exception("GitHub Repositories.DI binder metadata failed.");
var repositoriesContainer = DispatchProxy.Create<IRegistrationContainer, RepositoriesContainerProxy>();
new RepositoriesBinder().Bind(repositoriesContainer);
var repositoriesProxy = (RepositoriesContainerProxy)repositoriesContainer;
if (repositoriesProxy.Factories.Count != 2
    || repositoriesProxy.Factories[0] != typeof(RepositoryFactory)
    || repositoriesProxy.Factories[1] != typeof(IRepositoryFactory))
    throw new Exception("GitHub Repositories.DI consumer failed.");
// Repositories satellites (D-042 follow-on) local-only addition: the async,
// concurrent, and type-extension satellites are now reachable TIP packages (the
// async contracts package is transitive through the async implementation). These
// exercises mirror the module-level local-package consumers; real-feed
// verification of this block requires the published coordinated release.
var githubAsyncFactory = new AsyncRepositoryFactory(new RepositoryFactory(null), null);
IAsyncRepository<string, int> githubAsyncRepository = await githubAsyncFactory.BuildAsyncDictionaryRepository<string, int>();
await githubAsyncRepository.AddAsync("a", 1);
await githubAsyncRepository.AddOrUpdateAsync("b", 2);
if (!await githubAsyncRepository.HasAsync("a")
    || await githubAsyncRepository.GetAsync("a") != 1
    || await githubAsyncRepository.GetCountAsync() != 2)
    throw new Exception("GitHub Repositories.Async round-trip failed.");
IAsyncInstanceRepository githubAsyncInstances = await githubAsyncFactory.BuildAsyncDictionaryInstanceRepository();
await githubAsyncInstances.AddAsync<string>("hello");
if (!await githubAsyncInstances.HasAsync<string>())
    throw new Exception("GitHub Repositories.Async instance registry failed.");
var githubConcurrentFactory = new ConcurrentRepositoryFactory(new RepositoryFactory(null), null);
IRepository<string, int> githubConcurrentRepository = githubConcurrentFactory.BuildConcurrentDictionaryRepository<string, int>();
if (!githubConcurrentRepository.TryAdd("contended", 1) || githubConcurrentRepository.TryAdd("contended", 2))
    throw new Exception("GitHub Repositories.Concurrent atomic TryAdd failed.");
if (!githubConcurrentRepository.TryRemove("contended") || githubConcurrentRepository.Count != 0)
    throw new Exception("GitHub Repositories.Concurrent removal failed.");
IInstanceRepository githubConcurrentInstances = githubConcurrentFactory.BuildConcurrentDictionaryInstanceRepository();
githubConcurrentInstances.Add<string>("hello");
if (githubConcurrentInstances.Get<string>() != "hello" || githubConcurrentInstances.Count != 1)
    throw new Exception("GitHub Repositories.Concurrent instance registry failed.");
IRepository<Type, object> githubTypeRepository = githubRepositoryFactory.BuildDictionaryRepository<Type, object>();
githubTypeRepository.Add(typeof(string), "text");
if (!githubTypeRepository.HasTypeOrDerivatives<string, object>()
    || !githubTypeRepository.TryGetByTypeOrDerivative<string, object>(out var githubTypeValue)
    || (string)githubTypeValue != "text"
    || githubTypeRepository.HasTypeOrDerivatives<Uri, object>())
    throw new Exception("GitHub Repositories.TypeExtensions probe failed.");
// Delegates (Wave C item 5, D-043) local-only addition: the reworked publisher
// and subscription factories are now reachable TIP packages and are built with the
// real merged PoolCoreFactory and NonAllocBagFactory, exercising the pool-of-bags
// snapshot path. Real-feed verification of this block requires the published
// coordinated release.
var githubPublisherFactory = new PublisherFactory(
    new PoolCoreFactory(),
    new NonAllocBagFactory(),
    null);
var githubSubscriptionFactory = new SubscriptionFactory(null);
var githubBroadcaster = githubPublisherFactory.BuildBroadcasterSingleArg<int>();
var githubReceived = 0;
var githubSubscription = githubSubscriptionFactory.BuildSubscriptionSingleArg<int>(value => githubReceived = value);
if (!githubSubscription.Subscribe(githubBroadcaster))
    throw new Exception("GitHub Delegates subscribe failed.");
githubBroadcaster.Publish(42);
if (githubReceived != 42 || githubBroadcaster.SubscriptionCount != 1)
    throw new Exception("GitHub Delegates publish failed.");
if (!githubSubscription.Unsubscribe() || githubBroadcaster.SubscriptionCount != 0)
    throw new Exception("GitHub Delegates unsubscribe failed.");
githubBroadcaster.Publish(7);
if (githubReceived != 42)
    throw new Exception("GitHub Delegates detached handler fired.");
var githubPinger = githubPublisherFactory.BuildPinger();
var githubPooledFactory = new PooledSubscriptionFactory(new PoolCoreFactory(), null);
var githubPooledA = githubPooledFactory.BuildSubscriptionNoArgs(() => { });
githubPooledA.Subscribe(githubPinger);
githubPinger.Publish();
githubPooledA.Dispose();
var githubPooledB = githubPooledFactory.BuildSubscriptionNoArgs(() => { });
if (!ReferenceEquals(githubPooledA, githubPooledB))
    throw new Exception("GitHub Delegates pooled subscription recycling failed.");
githubPooledB.Subscribe(githubPinger);
githubPinger.Publish();
githubPooledB.Unsubscribe();
githubPinger.Cleanup();
// Delegates.DI (Wave C item 5, D-043) local-only addition: the owner-approved Option-A
// reworked DI binder is now a reachable TIP package, registering only the accepted V2
// surface (logger resolver instance + non-alloc bag factory singleton + publisher/
// subscription factories) over the already-registered IPoolCoreFactory. Real-feed
// verification of this block requires the published coordinated release.
var delegatesBinderAttribute = typeof(DelegatesBinder).GetCustomAttribute<BinderAttribute>();
if (delegatesBinderAttribute == null
    || delegatesBinderAttribute.Priority != 10
    || delegatesBinderAttribute.Module != "Delegates"
    || delegatesBinderAttribute.Dependencies.Length != 1
    || delegatesBinderAttribute.Dependencies[0] != typeof(ObjectPoolsBinder)
    || delegatesBinderAttribute.BindTargets.Length != 4
    || delegatesBinderAttribute.BindTargets[0] != typeof(ILoggerResolver)
    || delegatesBinderAttribute.BindTargets[1] != typeof(INonAllocBagFactory)
    || delegatesBinderAttribute.BindTargets[2] != typeof(IPublisherFactory)
    || delegatesBinderAttribute.BindTargets[3] != typeof(ISubscriptionFactory))
    throw new Exception("GitHub Delegates.DI binder metadata failed.");
var delegatesContainer = DispatchProxy.Create<IRegistrationContainer, DelegatesContainerProxy>();
new DelegatesBinder().Bind(delegatesContainer);
var delegatesProxy = (DelegatesContainerProxy)delegatesContainer;
if (delegatesProxy.Instances.Count != 1
    || delegatesProxy.Instances[0].Service != typeof(ILoggerResolver)
    || !(delegatesProxy.Instances[0].Instance is LoggerResolver))
    throw new Exception("GitHub Delegates.DI logger-resolver instance registration failed.");
if (delegatesProxy.Singletons.Count != 1
    || delegatesProxy.Singletons[0][0] != typeof(INonAllocBagFactory)
    || delegatesProxy.Singletons[0][1] != typeof(NonAllocBagFactory))
    throw new Exception("GitHub Delegates.DI bag-factory singleton registration failed.");
if (delegatesProxy.Factories.Count != 2
    || delegatesProxy.Factories[0] != typeof(IPublisherFactory)
    || delegatesProxy.Factories[1] != typeof(ISubscriptionFactory))
    throw new Exception("GitHub Delegates.DI factory registrations failed.");
// Synchronization.DI (Wave C item 6, D-046) local-only addition: the owner-precedented
// Option-A-style DI binder is now a reachable TIP package, registering the timer/
// time-updater/timer-manager factories over the accepted V2 delegate/pool contracts
// resolved from DelegatesBinder/ObjectPoolsBinder. Real-feed verification of this
// block requires the published coordinated release.
var synchronizationBinderAttribute = typeof(SynchronizationBinder).GetCustomAttribute<BinderAttribute>();
if (synchronizationBinderAttribute == null
    || synchronizationBinderAttribute.Priority != 20
    || synchronizationBinderAttribute.Module != "Synchronization"
    || synchronizationBinderAttribute.Dependencies.Length != 2
    || synchronizationBinderAttribute.Dependencies[0] != typeof(DelegatesBinder)
    || synchronizationBinderAttribute.Dependencies[1] != typeof(ObjectPoolsBinder)
    || synchronizationBinderAttribute.BindTargets.Length != 3
    || synchronizationBinderAttribute.BindTargets[0] != typeof(TimerFactory)
    || synchronizationBinderAttribute.BindTargets[1] != typeof(TimeUpdaterFactory)
    || synchronizationBinderAttribute.BindTargets[2] != typeof(TimerManagerFactory))
    throw new Exception("GitHub Synchronization.DI binder metadata failed.");
var synchronizationContainer = DispatchProxy.Create<IRegistrationContainer, SyncContainerProxy>();
new SynchronizationBinder().Bind(synchronizationContainer);
var synchronizationProxy = (SyncContainerProxy)synchronizationContainer;
if (synchronizationProxy.Factories.Count != 3
    || synchronizationProxy.Factories[0] != typeof(TimerFactory)
    || synchronizationProxy.Factories[1] != typeof(TimeUpdaterFactory)
    || synchronizationProxy.Factories[2] != typeof(TimerManagerFactory))
    throw new Exception("GitHub Synchronization.DI factory registrations failed.");
// ObjectPools.Decorators.Timers (Wave C decorator queue, D-044 append) local-only
// addition: the auto-return timers decorator is now a reachable TIP package. Exercises
// the real decorator over a stub inner lease pool + stub timer manager (the package's
// exact 17-package closure excludes the Synchronization/ObjectPools impls). Real-feed
// verification of this block requires the published coordinated release.
var objPoolTimersMetadata = new AllocatedTimerMetadata();
var objPoolTimersSubscription = new PoolTimersSubscription();
objPoolTimersMetadata.PushToPoolOnTimeoutSubscription = objPoolTimersSubscription;
var objPoolTimersTimer = new PoolTimersTimer();
var objPoolTimersManager = new PoolTimersManager(objPoolTimersTimer);
var objPoolTimersInner = new PoolTimersLeasePool();
objPoolTimersInner.Metadata = objPoolTimersMetadata;
TimerDecoratorLeasePool<int> objPoolTimersDecorator = null;
objPoolTimersSubscription.OnInvoked = _ => objPoolTimersDecorator.Push(objPoolTimersInner.CurrentLease);
objPoolTimersDecorator = TimerDecoratorPoolFactory.Instance.BuildTimerDecoratorLeasePool<int>(objPoolTimersInner, objPoolTimersManager, 5f, null);
var objPoolTimersLease = objPoolTimersDecorator.Pop();
if (objPoolTimersMetadata.TimerHandle == null || objPoolTimersTimer.CurrentDuration != 5f || !objPoolTimersSubscription.Active)
    throw new Exception("GitHub ObjectPools.Decorators.Timers pop/arm failed.");
objPoolTimersTimer.RaiseFinish();
if (objPoolTimersMetadata.TimerHandle != null || objPoolTimersSubscription.Active || !objPoolTimersManager.Freed)
    throw new Exception("GitHub ObjectPools.Decorators.Timers timeout push-back failed.");
if (!ReferenceEquals(objPoolTimersDecorator.Pop(), objPoolTimersLease))
    throw new Exception("GitHub ObjectPools.Decorators.Timers lease was not returned to the pool.");
if (typeof(IContainsAllocatedTimer).GetProperty("PushToPoolOnTimeoutSubscription").PropertyType != typeof(ISubscriptionSingleArg<ITimer>))
    throw new Exception("GitHub ObjectPools.Decorators.Timers retarget failed.");
Console.WriteLine("GitHub ObjectPools.Decorators.Timers exercise passed.");
// Delegates.Async.Interfaces (Wave C item 5, D-043 owner Option C) local-only
// addition: the async delegate contracts satellite is now a reachable TIP package
// (contracts only — the Async/Concurrent IMPLEMENTATION satellites remain deferred
// on the core-impl internal-handshake decision). This exercise mirrors the
// module-level interface-only consumer: reflect the async-contract surface and
// implement a stub over the public core contracts. There is no async
// implementation, pool, or decorator edge here. Real-feed verification of this
// block requires the published coordinated release.
if (!typeof(ISubscription).IsAssignableFrom(typeof(IAsyncSubscriptionNoArgs))
    || !typeof(ISubscribable).IsAssignableFrom(typeof(IAsyncSubscribableNoArgs))
    || !typeof(IAsyncPublisherNoArgs).IsAssignableFrom(typeof(IAsyncPinger))
    || !typeof(IAsyncSubscribableNoArgs).IsAssignableFrom(typeof(IAsyncPinger))
    || !typeof(IDisposable).IsAssignableFrom(typeof(IAsyncPinger)))
    throw new Exception("GitHub Delegates.Async.Interfaces contract surface failed.");
var githubAsyncPublisherBuilder = typeof(IAsyncPublisherFactory).GetMethod("BuildAsyncBroadcasterThreeArgs");
if (githubAsyncPublisherBuilder == null
    || !githubAsyncPublisherBuilder.IsGenericMethodDefinition
    || githubAsyncPublisherBuilder.GetGenericArguments().Length != 3)
    throw new Exception("GitHub Delegates.Async.Interfaces publisher factory failed.");
var githubAsyncSubscriptionBuilder = typeof(IAsyncSubscriptionFactory).GetMethod("BuildAsyncSubscriptionTwoArgs");
if (githubAsyncSubscriptionBuilder == null
    || !githubAsyncSubscriptionBuilder.IsGenericMethodDefinition
    || githubAsyncSubscriptionBuilder.GetGenericArguments().Length != 2)
    throw new Exception("GitHub Delegates.Async.Interfaces subscription factory failed.");
IAsyncSubscriptionNoArgs githubAsyncSubscription = new GithubAsyncSubscriptionStub();
if (!githubAsyncSubscription.Subscribe(new GithubAsyncSubscribableStub()) || !githubAsyncSubscription.Active)
    throw new Exception("GitHub Delegates.Async.Interfaces subscribe failed.");
githubAsyncSubscription.InvokeAsync(new AsyncExecutionContext()).GetAwaiter().GetResult();
if (!githubAsyncSubscription.Unsubscribe() || githubAsyncSubscription.Active)
    throw new Exception("GitHub Delegates.Async.Interfaces unsubscribe failed.");
// Delegates.Async + Delegates.Concurrent (Wave C item 5, D-043 Option B) local-only
// addition: the two implementation satellites are now reachable TIP packages,
// landing after the owner promoted the core lifecycle handshake (ISubscriptionLifecycle
// public, SubscriptionBase ctor protected) so the separate assemblies need no friend
// coupling. The async round-trip awaits handlers in order; the concurrent round-trip
// builds the reworked PooledConcurrentSubscriptionFactory, whose per-type pools are
// LockSyncStrategy-backed (the V1 concurrent decorator pool's monitor guard inlined
// into PoolCore). Real-feed verification of this block requires the published
// coordinated release.
var githubAsyncPublisherFactory = new AsyncPublisherFactory(
    new PoolCoreFactory(),
    new NonAllocBagFactory(),
    null);
var githubAsyncSubscriptionFactory = new AsyncSubscriptionFactory(null);
var githubAsyncPinger = githubAsyncPublisherFactory.BuildAsyncPinger();
var githubAsyncOrder = new List<int>();
var githubAsyncSubA = githubAsyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
    async ctx => { githubAsyncOrder.Add(1); await System.Threading.Tasks.Task.Yield(); });
var githubAsyncSubB = githubAsyncSubscriptionFactory.BuildAsyncSubscriptionNoArgs(
    async ctx => { githubAsyncOrder.Add(2); await System.Threading.Tasks.Task.Yield(); });
githubAsyncSubA.Subscribe(githubAsyncPinger);
githubAsyncSubB.Subscribe(githubAsyncPinger);
githubAsyncPinger.PublishAsync(new AsyncExecutionContext()).GetAwaiter().GetResult();
if (githubAsyncOrder.Count != 2 || githubAsyncOrder[0] != 1 || githubAsyncOrder[1] != 2)
    throw new Exception("GitHub Delegates.Async sequential order failed.");
githubAsyncSubA.Unsubscribe();
githubAsyncPinger.PublishAsync(new AsyncExecutionContext()).GetAwaiter().GetResult();
if (githubAsyncOrder.Count != 3 || githubAsyncOrder[2] != 2)
    throw new Exception("GitHub Delegates.Async unsubscribe failed.");
var githubConcurrentPublisherFactory = new ConcurrentPublisherFactory(
    new PoolCoreFactory(),
    new NonAllocBagFactory(),
    null);
var githubConcurrentSubscriptionFactory = new ConcurrentSubscriptionFactory(null);
var githubPooledConcurrentFactory = new PooledConcurrentSubscriptionFactory(new PoolCoreFactory(), null);
var githubConcurrentPinger = githubConcurrentPublisherFactory.BuildPinger();
var githubConcurrentCount = 0;
var githubConcurrentSub = githubConcurrentSubscriptionFactory.BuildSubscriptionNoArgs(() => githubConcurrentCount++);
githubConcurrentSub.Subscribe(githubConcurrentPinger);
githubConcurrentPinger.Publish();
if (githubConcurrentCount != 1)
    throw new Exception("GitHub Delegates.Concurrent publish failed.");
githubConcurrentSub.Unsubscribe();
var githubPooledConcurrentSub = githubPooledConcurrentFactory.BuildSubscriptionNoArgs(() => githubConcurrentCount += 10);
githubPooledConcurrentSub.Subscribe(githubConcurrentPinger);
githubConcurrentPinger.Publish();
if (githubConcurrentCount != 11)
    throw new Exception("GitHub Delegates.Concurrent pooled publish failed.");
githubPooledConcurrentSub.Dispose();
// ObjectPools.Decorators (Wave C decorator rung, D-044) local-only addition: the
// three dependency-clean decorator packages are now reachable TIP packages. This
// exercise wraps a real merged builder pool in the sync Cleanup decorator and
// builds a CompositePoolRouter over a real merged repository. Real-feed
// verification of this block requires the published coordinated release.
var githubDecoratedPool = new ObjectPoolBuilder<List<int>>(PoolCoreFactories.Instance)
    .New()
    .WithPolicy(githubPoolPolicy)
    .WithStorage(EPoolStorageKind.STACK)
    .WithAllocationDelegate(() => new List<int>())
    .WithSyncStrategy(NullSyncStrategy.Instance)
    .DecoratedWithListCleanup(CleanupDecoratorPoolFactory.Instance)
    .Build();
if (!(githubDecoratedPool is ListCleanupDecoratorPool<List<int>>))
    throw new Exception("GitHub ObjectPools.Decorators.Cleanup builder failed.");
var githubDecoratedList = githubDecoratedPool.Pop();
githubDecoratedList.Add(1);
githubDecoratedPool.Push(githubDecoratedList);
if (githubDecoratedList.Count != 0)
    throw new Exception("GitHub ObjectPools.Decorators.Cleanup clear failed.");
if (!typeof(IPool<IPoolLease<int>>).IsAssignableFrom(typeof(ADecoratorLeasePool<int>))
    || !typeof(IPool<IPoolLease<int>>).IsAssignableFrom(typeof(CompositePoolRouter<byte, int>)))
    throw new Exception("GitHub ObjectPools.Decorators base surface failed.");
var githubRouterRepository = githubRepositoryFactory.BuildDictionaryRepository<byte, ILeasePool<int>>();
var githubRouter = new GithubCompositePoolRouter(githubRouterRepository);
var githubRouterChild = new GithubLeasePool();
githubRouter.AddChild(0, githubRouterChild);
var githubRouterLease = githubRouter.Pop();
githubRouter.Push(githubRouterLease);
if (!ReferenceEquals(githubRouterLease, githubRouterChild.LastPushed))
    throw new Exception("GitHub ObjectPools.Decorators router routing failed.");
if (!githubRouter.RemoveChild(0) || githubRouter.ChildPools.Count != 0)
    throw new Exception("GitHub ObjectPools.Decorators router child removal failed.");
// Collections satellites (Wave C item 2, D-045) local-only addition: the two
// deferred engine-free satellites are now reachable TIP packages. The concurrent
// tree is built over the real merged CollectionFactory and exercised
// single-threaded (insert/search/remove plus a CT3-style snapshot enumeration);
// the MPMC ring buffer runs a single-producer/single-consumer smoke; the
// unmanaged pool allocates and frees over a caller-owned Marshal.AllocHGlobal
// block released in finally (the pool never owns the memory). Real-feed
// verification of this block requires the published coordinated release.
var githubConcurrentFactory = new ConcurrentCollectionFactory(
    new CollectionFactory(new PoolCoreFactory(), null),
    null);
IBPlusTree<int> githubConcurrentTree = githubConcurrentFactory.BuildConcurrentBPlusTree<int>();
for (var githubConcurrentKey = 0; githubConcurrentKey < 64; githubConcurrentKey++)
    githubConcurrentTree.Insert(githubConcurrentKey);
if (!githubConcurrentTree.Search(42) || githubConcurrentTree.Count != 64)
    throw new Exception("GitHub Collections.Concurrent tree failed.");
if (!githubConcurrentTree.Remove(42) || githubConcurrentTree.Search(42) || githubConcurrentTree.Count != 63)
    throw new Exception("GitHub Collections.Concurrent removal failed.");
var githubConcurrentSum = 0;
var githubConcurrentSeen = 0;
foreach (var githubConcurrentSnapshotKey in githubConcurrentTree.All)
{
    githubConcurrentSum += githubConcurrentSnapshotKey;
    githubConcurrentSeen++;
}
if (githubConcurrentSeen != 63 || githubConcurrentSum != 2016 - 42)
    throw new Exception("GitHub Collections.Concurrent snapshot failed.");
IBPlusTreeMap<int, string> githubConcurrentMap = githubConcurrentFactory.BuildConcurrentBPlusTreeMap<int, string>();
githubConcurrentMap.TryInsert(5, "five");
if (!githubConcurrentMap.Search(5, out var githubConcurrentMapped) || githubConcurrentMapped != "five")
    throw new Exception("GitHub Collections.Concurrent map failed.");
IConcurrentCircularBuffer<int> githubConcurrentBuffer = githubConcurrentFactory.BuildMPMCCircularBuffer<int>(4);
if (!githubConcurrentBuffer.TryProduce(7)
    || !githubConcurrentBuffer.TryConsume(out var githubConcurrentConsumed)
    || githubConcurrentConsumed != 7)
    throw new Exception("GitHub Collections.Concurrent MPMC buffer failed.");
if (githubConcurrentBuffer.TryConsume(out _))
    throw new Exception("GitHub Collections.Concurrent consumed from an empty buffer.");
if (Enum.GetValues(typeof(EAllocationStatus)).Length != 2
    || (int)EAllocationStatus.FREE != 0
    || (int)EAllocationStatus.USED != 1)
    throw new Exception("GitHub Collections.Unmanaged status contract failed.");
unsafe
{
    const int githubUnmanagedElementSize = 8;
    const int githubUnmanagedCapacity = 3;
    IntPtr githubUnmanagedMemory = Marshal.AllocHGlobal(githubUnmanagedElementSize * githubUnmanagedCapacity);
    IntPtr githubUnmanagedDescriptors = Marshal.AllocHGlobal(sizeof(MemoryPoolAllocationDescriptor) * githubUnmanagedCapacity);
    try
    {
        byte* githubUnmanagedMem = (byte*)githubUnmanagedMemory;
        MemoryPoolAllocationDescriptor* githubUnmanagedDescs = (MemoryPoolAllocationDescriptor*)githubUnmanagedDescriptors;
        for (var githubUnmanagedIndex = 0; githubUnmanagedIndex < githubUnmanagedCapacity; githubUnmanagedIndex++)
            githubUnmanagedDescs[githubUnmanagedIndex] = new MemoryPoolAllocationDescriptor(
                githubUnmanagedMem + githubUnmanagedIndex * githubUnmanagedElementSize);
        var githubUnmanagedPool = new MemoryPool(
            githubUnmanagedMem,
            githubUnmanagedElementSize * githubUnmanagedCapacity,
            githubUnmanagedElementSize,
            githubUnmanagedCapacity,
            githubUnmanagedDescs);
        var githubUnmanagedFirst = (IntPtr)githubUnmanagedPool.PopPointer();
        if (githubUnmanagedFirst == IntPtr.Zero)
            throw new Exception("GitHub Collections.Unmanaged pool pop failed.");
        githubUnmanagedPool.PushPointer((void*)githubUnmanagedFirst);
        if ((IntPtr)githubUnmanagedPool.PopPointer() != githubUnmanagedFirst)
            throw new Exception("GitHub Collections.Unmanaged pool reuse failed.");
    }
    finally
    {
        Marshal.FreeHGlobal(githubUnmanagedMemory);
        Marshal.FreeHGlobal(githubUnmanagedDescriptors);
    }
}
// Synchronization (Wave C item 6, D-046) local-only addition: the root and Timers
// CONTRACT packages are now reachable TIP packages (rung 1 of the corrected
// root-first ladder). This exercises the accepted contract surface and the
// behavior-preserving V1->V2 delegate retarget; the Timers implementation arrives
// at rung 2. Real-feed verification of this block requires the published
// coordinated release.
if (typeof(ISynchronizationSubscriber).GetProperty("SynchronizationSubscription").PropertyType != typeof(ISubscription))
    throw new Exception("GitHub Synchronization subscriber retarget failed.");
if ((int)ETimerState.INACTIVE != 0
    || (int)ETimerState.STARTED != 1
    || (int)ETimerState.PAUSED != 2
    || (int)ETimerState.FINISHED != 3)
    throw new Exception("GitHub Synchronization timer state contract failed.");
if (typeof(ITimer).GetProperty("OnStart").PropertyType != typeof(ISubscribableSingleArg<ITimer>))
    throw new Exception("GitHub Synchronization timer subscribable retarget failed.");
if (!typeof(IValueTimer<float>).IsAssignableFrom(typeof(IFloatTimer))
    || !typeof(ISynchronizable).IsAssignableFrom(typeof(IWallClockTimer))
    || !typeof(ISynchronizable).IsAssignableFrom(typeof(ITickTimer)))
    throw new Exception("GitHub Synchronization timer derivation failed.");
var githubSynchronizable = new GithubSynchronizable();
var githubProvider = new GithubProvider();
ISynchronizationProvider githubPlainProvider = githubProvider;
githubPlainProvider.Subscribe(githubSynchronizable);
if (githubProvider.Count != 1)
    throw new Exception("GitHub Synchronization provider contract failed.");
githubSynchronizable.Synchronize();
if (githubSynchronizable.Ticks != 1)
    throw new Exception("GitHub Synchronization synchronizable contract failed.");
githubPlainProvider.UnsubscribeAll();
if (githubProvider.Count != 0)
    throw new Exception("GitHub Synchronization provider clear failed.");
if (new GithubSubscriber().SynchronizationSubscription == null)
    throw new Exception("GitHub Synchronization subscriber contract failed.");
Console.WriteLine("GitHub Synchronization contracts exercise passed.");
// Synchronization rung 2 (D-046) local-only addition: the Timers IMPLEMENTATION
// and the PLAIN Persistence DTOs are now reachable TIP packages. This constructs
// real timers through the reworked factories fed by the merged V2
// PublisherFactory/SubscriptionFactory and exercises the state transitions, the
// retargeted On* subscribable surface, and the DTO round-trip. Real-feed
// verification of this block requires the published coordinated release.
var syncPublisherFactory = new PublisherFactory(new PoolCoreFactory(), new NonAllocBagFactory(), null);
var syncSubscriptionFactory = new SubscriptionFactory(null);
var syncTimerFactory = new TimerFactory(syncPublisherFactory, syncSubscriptionFactory);
var syncFloatTimer = syncTimerFactory.BuildFloatTimer("float", 5f);
syncFloatTimer.Start();
syncFloatTimer.Synchronize(2f);
if (syncFloatTimer.State != ETimerState.STARTED || syncFloatTimer.TimeElapsed != 2f)
    throw new Exception("GitHub Synchronization FloatTimer advance failed.");
syncFloatTimer.Pause();
if (syncFloatTimer.State != ETimerState.PAUSED)
    throw new Exception("GitHub Synchronization FloatTimer pause failed.");
syncFloatTimer.Resume();
syncFloatTimer.Finish();
if (syncFloatTimer.State != ETimerState.FINISHED)
    throw new Exception("GitHub Synchronization FloatTimer finish failed.");
var syncFloatDto = syncFloatTimer.CaptureState();
var syncFloatRestored = syncTimerFactory.BuildFloatTimer("float", 5f);
syncFloatRestored.RestoreState(syncFloatDto);
if (syncFloatRestored.State != ETimerState.FINISHED)
    throw new Exception("GitHub Synchronization FloatTimer DTO round-trip failed.");
var syncTickTimer = syncTimerFactory.BuildTickTimer("tick", 2u);
syncTickTimer.Start();
syncTickTimer.Synchronize();
syncTickTimer.Synchronize();
if (syncTickTimer.State != ETimerState.FINISHED || syncTickTimer.TicksElapsed != 2u)
    throw new Exception("GitHub Synchronization TickTimer advance failed.");
var syncWallClockFactory = new WallClockTimerFactory(syncPublisherFactory, syncSubscriptionFactory);
var syncWallClockTimer = syncWallClockFactory.BuildWallClockTimer("wall", TimeSpan.FromSeconds(5));
syncWallClockTimer.Start();
syncWallClockTimer.Abort();
if (syncWallClockTimer.State != ETimerState.INACTIVE)
    throw new Exception("GitHub Synchronization WallClockTimer abort failed.");
var syncWallDto = syncWallClockTimer.CaptureState();
if (syncWallDto.ID != "wall")
    throw new Exception("GitHub Synchronization WallClockTimer DTO capture failed.");
if (typeof(ITimer).GetProperty("OnStart").PropertyType != typeof(ISubscribableSingleArg<ITimer>))
    throw new Exception("GitHub Synchronization timer subscribable surface failed.");
Console.WriteLine("GitHub Synchronization Timers exercise passed.");
// Synchronization rung 3 (D-046) local-only addition: the Time and TimerManagers
// layers are now reachable TIP packages. This builds the real updater/manager chain
// over the merged V2 factories, drives a time updater, and exercises a pooled timer
// through start/attach/synchronize/finish/detach/free. Real-feed verification of
// this block requires the published coordinated release.
var sync3Publisher = new PublisherFactory(new PoolCoreFactory(), new NonAllocBagFactory(), null);
var sync3Subscriptions = new SubscriptionFactory(null);
var sync3Timers = new TimerFactory(sync3Publisher, sync3Subscriptions);
var sync3Updaters = new TimeUpdaterFactory(sync3Subscriptions, sync3Publisher, sync3Timers);
var sync3Updater = sync3Updaters.BuildTimeUpdater("root", scalable: true, scale: 2f);
sync3Updater.Synchronize(0.5f);
if (sync3Updater.Accumulator.TimeElapsed != 1f)
    throw new Exception("GitHub Synchronization TimeUpdater failed.");
var sync3Tick = sync3Updaters.BuildTickUpdater("ticks");
sync3Tick.Synchronize();
if (sync3Tick.Accumulator.TicksElapsed != 1u)
    throw new Exception("GitHub Synchronization TickUpdater failed.");
var sync3Managers = new TimerManagerFactory(sync3Updaters, sync3Timers, sync3Subscriptions, new PoolCoreFactory());
var sync3Manager = sync3Managers.BuildTimerManager("manager");
var sync3Handle = sync3Manager.AllocateTimer();
sync3Handle.Timer.Start(1f);
if (!((TimerHandle)sync3Handle).Attached)
    throw new Exception("GitHub Synchronization TimerHandle attach failed.");
sync3Manager.TimeUpdater.Synchronize(1f);
if (sync3Handle.Timer.State != ETimerState.FINISHED || ((TimerHandle)sync3Handle).Attached)
    throw new Exception("GitHub Synchronization TimerHandle detach failed.");
sync3Manager.FreeTimer(sync3Handle);
if (sync3Handle.IsValid)
    throw new Exception("GitHub Synchronization freed handle stayed valid.");
Console.WriteLine("GitHub Synchronization Time/TimerManagers exercise passed.");
// FSM (Wave C item 7, D-047) local-only addition: the rung-1 data-model
// contracts package is now a reachable TIP package. This exercises the seven
// exported types only (enums, DTO fields, and the progress struct); the
// transition/state/machine interfaces, implementations, and behavior tests are
// rung 2. Real-feed verification of this block requires the published
// coordinated release.
var githubFsmState = new SStateDTO<string>
{
    StateKey = "idle",
    StateTypeName = "GitHub.IdleState",
    ChildStateKeys = new[] { "child" }
};
if (githubFsmState.StateKey != "idle" || githubFsmState.StateTypeName != "GitHub.IdleState" || githubFsmState.ChildStateKeys.Length != 1)
    throw new Exception("GitHub FSM state DTO failed.");
var githubFsmTransition = new STransitionDTO<string>
{
    TransitionID = "go",
    FromStateKey = "idle",
    ToStateKey = "run",
    Order = ETransitionOrder.PARALLEL,
    GuardName = "Guard"
};
if (githubFsmTransition.TransitionID != "go" || githubFsmTransition.FromStateKey != "idle"
    || githubFsmTransition.ToStateKey != "run" || githubFsmTransition.Order != ETransitionOrder.PARALLEL
    || githubFsmTransition.GuardName != "Guard")
    throw new Exception("GitHub FSM transition DTO failed.");
var githubFsmMachine = new SStateMachineDTO<string>
{
    InitialStateKey = "idle",
    States = new[] { githubFsmState },
    Transitions = new[] { githubFsmTransition }
};
if (githubFsmMachine.InitialStateKey != "idle" || githubFsmMachine.States.Length != 1 || githubFsmMachine.Transitions.Length != 1)
    throw new Exception("GitHub FSM state machine DTO failed.");
if ((int)ETransitionOrder.EXIT_THEN_ENTER != 0 || (int)ETransitionOrder.ENTER_THEN_EXIT != 1 || (int)ETransitionOrder.PARALLEL != 2)
    throw new Exception("GitHub FSM transition order enum failed.");
if ((int)ETransitionPhase.EXIT != 0 || (int)ETransitionPhase.ENTER != 1)
    throw new Exception("GitHub FSM transition phase enum failed.");
if ((int)ETransitionState.UNINITIALISED != 0 || (int)ETransitionState.QUEUED != 1 || (int)ETransitionState.IN_PROGRESS != 2
    || (int)ETransitionState.COMPLETED != 3 || (int)ETransitionState.ABORTED != 4)
    throw new Exception("GitHub FSM transition state enum failed.");
var githubFsmProgress = new STransitionProgress(ETransitionPhase.EXIT, 1f, "done");
if (githubFsmProgress.Phase != ETransitionPhase.EXIT || githubFsmProgress.Percentage != 1f || githubFsmProgress.Message != "done")
    throw new Exception("GitHub FSM transition progress failed.");
Console.WriteLine("GitHub FSM contracts exercise passed.");
Console.WriteLine("Real GitHub Packages consumer passed with transitive dependencies.");

public sealed class PoolArgument : IPoolPopArgument
{
}

public sealed class GithubAsyncSubscriptionStub : IAsyncSubscriptionNoArgs
{
    public bool Active { get; private set; }
    public bool Subscribe(IAsyncSubscribableNoArgs publisher) { if (Active) return false; Active = true; return true; }
    public bool Unsubscribe() { if (!Active) return false; Active = false; return true; }
    public void Cleanup() => Unsubscribe();
    public void Dispose() => Unsubscribe();
    public System.Threading.Tasks.Task InvokeAsync(AsyncExecutionContext asyncContext) => System.Threading.Tasks.Task.CompletedTask;
}

public sealed class GithubAsyncSubscribableStub : IAsyncSubscribableNoArgs
{
    public int SubscriptionCount => 0;
    public void UnsubscribeAll() { }
    public bool Subscribe(IAsyncSubscriptionNoArgs subscription) => true;
    public bool Unsubscribe(IAsyncSubscriptionNoArgs subscription) => true;
    public HereticalSolutions.LinkedListEnumerable<IAsyncSubscriptionNoArgs> AllSubscriptions =>
        new HereticalSolutions.LinkedListEnumerable<IAsyncSubscriptionNoArgs>(null);
}

public sealed class GithubCompositePoolRouter : CompositePoolRouter<byte, int>
{
    public GithubCompositePoolRouter(IRepository<byte, ILeasePool<int>> childPools)
        : base(childPools, null) { }
    protected override byte SelectKey(IPoolPopArgument[] args) => 0;
    protected override byte ExtractKeyFromLease(IPoolLease<int> lease) => 0;
    protected override void StampMetadata(IPoolLease<int> lease, byte key) { }
}

public sealed class GithubLeasePool : ILeasePool<int>
{
    public IPoolLease<int> LastPushed { get; private set; }
    public IPoolLease<int> Pop() => new GithubLease();
    public IPoolLease<int> Pop(IPoolPopArgument[] args) => Pop();
    public bool TryPop(out IPoolLease<int> element) { element = Pop(); return true; }
    public void Push(IPoolLease<int> element) { LastPushed = element; }
    public bool TryAdopt(int externalValue, out IPoolLease<int> lease)
    {
        lease = new GithubLease { Value = externalValue };
        return true;
    }
}

public sealed class GithubLease : IPoolLease<int>
{
    public int Value { get; set; }
    public EPoolLeaseStatus Status => EPoolLeaseStatus.POPPED;
    public IMetadata Metadata => null;
    public void Push() { }
}

public struct CullingItem : ICullable
{
    public AABB3 Box;
    public CullingItem(AABB3 box) { Box = box; }
    public AABB3 Bounds => Box;
    public ulong CullingMask => ulong.MaxValue;
    public float MaxViewDistance => float.PositiveInfinity;
}

public struct VolumeVisitor : IVolumeQueryVisitor
{
    public int Count;
    public bool Visit(IVolumeInstance instance)
    {
        Count++;
        return true;
    }
}

public class ReadlineContainerProxy : DispatchProxy
{
    public Type[] LastRegistrationTypes { get; private set; }
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
        {
            LastRegistrationTypes = targetMethod.GetGenericArguments();
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class CollectionsContainerProxy : DispatchProxy
{
    public Type[] LastRegistrationTypes { get; private set; }
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
        {
            LastRegistrationTypes = targetMethod.GetGenericArguments();
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class ObjectPoolsContainerProxy : DispatchProxy
{
    public List<Type[]> Singletons { get; } = new List<Type[]>();
    public List<(Type Service, object Instance)> Instances { get; } = new List<(Type, object)>();
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
        {
            Singletons.Add(targetMethod.GetGenericArguments());
            return null;
        }
        if (targetMethod.Name == "RegisterInstance" && targetMethod.GetGenericArguments().Length == 1)
        {
            Instances.Add((targetMethod.GetGenericArguments()[0], args[0]));
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class RepositoriesContainerProxy : DispatchProxy
{
    public List<Type> Factories { get; } = new List<Type>();
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterFactory" && targetMethod.GetGenericArguments().Length == 1)
        {
            Factories.Add(targetMethod.GetGenericArguments()[0]);
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class DelegatesContainerProxy : DispatchProxy
{
    public List<(Type Service, object Instance)> Instances { get; } = new List<(Type, object)>();
    public List<Type[]> Singletons { get; } = new List<Type[]>();
    public List<Type> Factories { get; } = new List<Type>();
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterInstance" && targetMethod.GetGenericArguments().Length == 1)
        {
            Instances.Add((targetMethod.GetGenericArguments()[0], args[0]));
            return null;
        }
        if (targetMethod.Name == "RegisterSingleton" && targetMethod.GetGenericArguments().Length == 2)
        {
            Singletons.Add(targetMethod.GetGenericArguments());
            return null;
        }
        if (targetMethod.Name == "RegisterFactory" && targetMethod.GetGenericArguments().Length == 1)
        {
            Factories.Add(targetMethod.GetGenericArguments()[0]);
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class ContainerProxy : DispatchProxy
{
    public List<(Type Service, object Instance)> Registrations { get; } = new List<(Type Service, object Instance)>();
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterInstance" && targetMethod.GetGenericArguments().Length == 1)
        {
            Registrations.Add((targetMethod.GetGenericArguments()[0], args[0]));
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public class SyncContainerProxy : DispatchProxy
{
    public List<Type> Factories { get; } = new List<Type>();
    protected override object Invoke(MethodInfo targetMethod, object[] args)
    {
        if (targetMethod.Name == "RegisterFactory" && targetMethod.GetGenericArguments().Length == 1)
        {
            Factories.Add(targetMethod.GetGenericArguments()[0]);
            return null;
        }
        throw new NotImplementedException(targetMethod.Name);
    }
}

public sealed class PoolTimersMetadata : IMetadata
{
    private readonly Dictionary<Type, object> map = new Dictionary<Type, object>();
    public bool Has<TMetadata>() => map.ContainsKey(typeof(TMetadata));
    public bool Has(Type valueType) => map.ContainsKey(valueType);
    public TMetadata Get<TMetadata>() => (TMetadata)map[typeof(TMetadata)];
    public object Get(Type valueType) => map[valueType];
    public bool TryGet<TMetadata>(out TMetadata value)
    {
        if (map.TryGetValue(typeof(TMetadata), out var o)) { value = (TMetadata)o; return true; }
        value = default; return false;
    }
    public bool TryGet(Type valueType, out object valueObject) => map.TryGetValue(valueType, out valueObject);
    public bool TryAdd<TMetadata>(TMetadata value) { if (map.ContainsKey(typeof(TMetadata))) return false; map[typeof(TMetadata)] = value; return true; }
    public bool TryAdd(Type valueType, object valueObject) { if (map.ContainsKey(valueType)) return false; map[valueType] = valueObject; return true; }
    public void Set<TMetadata>(TMetadata value) => map[typeof(TMetadata)] = value;
    public void Set(Type valueType, object valueObject) => map[valueType] = valueObject;
    public bool Remove<TMetadata>() => map.Remove(typeof(TMetadata));
    public bool Remove(Type valueType) => map.Remove(valueType);
    public void Clear() => map.Clear();
    public IEnumerable<Type> Keys => map.Keys;
}

public sealed class PoolTimersLease : IPoolLease<int>
{
    public int Value { get; set; }
    public EPoolLeaseStatus Status => EPoolLeaseStatus.POPPED;
    public IMetadata Metadata { get; set; }
    public void Push() { }
}

public sealed class PoolTimersLeasePool : ILeasePool<int>
{
    private readonly Stack<PoolTimersLease> stack = new Stack<PoolTimersLease>();
    private readonly PoolTimersMetadata container = new PoolTimersMetadata();
    public AllocatedTimerMetadata Metadata { get; set; }
    public PoolTimersLease CurrentLease { get; private set; }

    public IPoolLease<int> Pop()
    {
        container.Set<IContainsAllocatedTimer>(Metadata);
        var lease = stack.Count > 0 ? stack.Pop() : new PoolTimersLease();
        lease.Metadata = container;
        CurrentLease = lease;
        return lease;
    }
    public IPoolLease<int> Pop(IPoolPopArgument[] args) => Pop();
    public bool TryPop(out IPoolLease<int> lease) { lease = Pop(); return true; }
    public void Push(IPoolLease<int> lease) { stack.Push((PoolTimersLease)lease); }
    public bool TryAdopt(int externalValue, out IPoolLease<int> lease) { lease = null; return false; }
}

public sealed class PoolTimersSubscription : ISubscriptionSingleArg<ITimer>
{
    private ISubscribableSingleArg<ITimer> publisher;
    public Action<ITimer> OnInvoked;
    public bool Active => publisher != null;
    public bool Subscribe(ISubscribableSingleArg<ITimer> p) { if (publisher != null) return false; publisher = p; p.Subscribe(this); return true; }
    public bool Unsubscribe() { if (publisher == null) return false; publisher.Unsubscribe(this); publisher = null; return true; }
    public void Invoke(ITimer arg) => OnInvoked?.Invoke(arg);
    public void Cleanup() { }
    public void Dispose() { }
}

public sealed class PoolTimersSubscribable : ISubscribableSingleArg<ITimer>
{
    private readonly List<ISubscriptionSingleArg<ITimer>> subs = new List<ISubscriptionSingleArg<ITimer>>();
    public int SubscriptionCount => subs.Count;
    public void UnsubscribeAll() => subs.Clear();
    public bool Subscribe(ISubscriptionSingleArg<ITimer> s) { subs.Add(s); return true; }
    public bool Unsubscribe(ISubscriptionSingleArg<ITimer> s) => subs.Remove(s);
    public HereticalSolutions.LinkedListEnumerable<ISubscriptionSingleArg<ITimer>> AllSubscriptions => default;
    public void Publish(ITimer value) { for (int i = subs.Count - 1; i >= 0; i--) subs[i].Invoke(value); }
    public void Cleanup() { subs.Clear(); }
    public void Dispose() { subs.Clear(); }
}

public sealed class PoolTimersTimer : IFloatTimer
{
    private readonly PoolTimersSubscribable onFinish = new PoolTimersSubscribable();
    public string ID => "stub";
    public ETimerState State { get; private set; } = ETimerState.INACTIVE;
    public float ProgressNormal => 0f;
    public bool Accumulate { get; set; }
    public bool Repeat { get; set; }
    public bool FlushTimeElapsedOnRepeat { get; set; }
    public bool FireRepeatCallbackOnFinish { get; set; }
    public float TimeElapsed { get; private set; }
    public float Countdown => CurrentDuration - TimeElapsed;
    public float CurrentDuration { get; private set; }
    public float DefaultDuration => 0f;
    public ISubscribableSingleArg<ITimer> OnStart => null;
    public ISubscribableSingleArg<ITimer> OnStartRepeated => null;
    public ISubscribableSingleArg<ITimer> OnPause => null;
    public ISubscribableSingleArg<ITimer> OnResume => null;
    public ISubscribableSingleArg<ITimer> OnFinish => onFinish;
    public ISubscribableSingleArg<ITimer> OnFinishRepeated => null;
    public ISubscribableSingleArg<ITimer> OnAbort => null;
    public ISubscription SynchronizationSubscription => null;
    public void Reset() { TimeElapsed = 0f; CurrentDuration = 0f; State = ETimerState.INACTIVE; }
    public void Reset(float duration) { TimeElapsed = 0f; CurrentDuration = duration; State = ETimerState.INACTIVE; }
    public void Start() => State = ETimerState.STARTED;
    public void Start(float duration) { CurrentDuration = duration; State = ETimerState.STARTED; }
    public void Pause() => State = ETimerState.PAUSED;
    public void Resume() => State = ETimerState.STARTED;
    public void Resume(float duration) { CurrentDuration = duration; State = ETimerState.STARTED; }
    public void Abort() => State = ETimerState.INACTIVE;
    public void Finish() { State = ETimerState.FINISHED; onFinish.Publish(this); }
    public void Synchronize(float delta) => TimeElapsed += delta;
    public void RaiseFinish() { State = ETimerState.FINISHED; onFinish.Publish(this); }
}

public sealed class PoolTimersHandle : ITimerHandle
{
    public PoolTimersHandle(ITimerManager owner, IFloatTimer timer) { Owner = owner; Timer = timer; }
    public IFloatTimer Timer { get; }
    public ITimerManager Owner { get; }
    public bool IsValid { get; private set; } = true;
    public void Free() => IsValid = false;
}

public sealed class PoolTimersManager : ITimerManager
{
    private readonly PoolTimersTimer timer;
    public string ID => "stub manager";
    private PoolTimersHandle handle;
    public PoolTimersManager(PoolTimersTimer timer) { this.timer = timer; }
    public bool Allocated { get; private set; }
    public bool Freed { get; private set; }
    public ITimeUpdater TimeUpdater => null;
    public ITimerHandle AllocateTimer() { Allocated = true; Freed = false; handle = new PoolTimersHandle(this, timer); return handle; }
    public void FreeTimer(ITimerHandle h) { Freed = true; h.Free(); }
}

public sealed class GithubSynchronizable : ISynchronizable
{
    public int Ticks;
    public void Synchronize() { Ticks++; }
}

public sealed class GithubProvider : ISynchronizationProvider
{
    private readonly List<ISynchronizable> items = new List<ISynchronizable>();
    public int Count => items.Count;
    public void Subscribe(ISynchronizable synchronizable) { items.Add(synchronizable); }
    public void Unsubscribe(ISynchronizable synchronizable) { items.Remove(synchronizable); }
    public void UnsubscribeAll() { items.Clear(); }
}

public sealed class GithubSubscriber : ISynchronizationSubscriber
{
    public ISubscription SynchronizationSubscription { get; } = new GithubSubscription();
}

public sealed class GithubSubscription : ISubscription
{
    public bool Active => true;
    public bool Unsubscribe() => true;
    public void Cleanup() { }
    public void Dispose() { }
}
EOF
dotnet restore "$CONSUMER/PackageConsumer.csproj" \
  --configfile "$CONSUMER/NuGet.config" --packages "$CONSUMER/packages"
python3 "$ROOT/eng/check-consumer.py" "$CONSUMER/obj/project.assets.json" \
  "${EXPECTED_PACKAGES[@]}"
python3 "$ROOT/eng/verify-feed-consumer.py" \
  "$CONSUMER/obj/project.assets.json" \
  "https://nuget.pkg.github.com/Heretical-Solutions/index.json" \
  "Heretical-Solutions" \
  "${EXPECTED_PACKAGES[@]}"
for tfm in net10.0; do
  dotnet run --project "$CONSUMER/PackageConsumer.csproj" --configuration Release --no-restore --framework "$tfm"
done
printf 'Consumer summary: %d selected packages verified at %s against %s (passed)\n' \
  "${#EXPECTED_PACKAGES[@]}" "$VERSION" "Heretical-Solutions"
