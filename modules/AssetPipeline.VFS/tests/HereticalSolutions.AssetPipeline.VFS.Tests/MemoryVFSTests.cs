using System;
using System.IO;
using System.Linq;
using System.Text;

using HereticalSolutions.AssetPipeline.VFS;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.VFS.Tests
{
	/// <summary>
	/// Behavioral tests for the in-memory virtual file system. The backing
	/// data region is append-only: overwrites and deletions do not compact or
	/// reclaim earlier slots, and these tests pin that source behavior.
	/// </summary>
	[TestFixture]
	public class MemoryVFSTests
	{
		private MemoryVFS vfs;

		[SetUp]
		public void SetUp()
		{
			vfs = new MemoryVFS("test", initialCapacity: 256, blockSize: 64);
		}

		[Test]
		public void Constructor_SetsNameMountAndInitialHeader()
		{
			Assert.AreEqual("test", vfs.Name);
			Assert.IsTrue(vfs.IsMounted);
			Assert.IsNotNull(vfs.Root);
			Assert.IsTrue(vfs.Root.IsDirectory);
			Assert.AreEqual(64, vfs.Header.BlockSize);
			Assert.AreEqual(256, vfs.Header.TotalSize);
			Assert.AreEqual(0, vfs.Header.InodeCount);
			Assert.AreEqual(1, vfs.Header.DentryCount);
			Assert.AreEqual(0, vfs.TotalBytesUsed);
			Assert.AreEqual(256, vfs.TotalCapacity);
		}

		[Test]
		public void Constructor_UsesDefaultsAndNormalizesNullName()
		{
			MemoryVFS defaults = new MemoryVFS("defaults");
			Assert.AreEqual(4096, defaults.Header.TotalSize);
			Assert.AreEqual(64, defaults.Header.BlockSize);

			MemoryVFS unnamed = new MemoryVFS(null);
			Assert.AreEqual(string.Empty, unnamed.Name);

			MemoryVFS clamped = new MemoryVFS("clamped", initialCapacity: 0, blockSize: 0);
			Assert.AreEqual(1, clamped.Header.TotalSize);
			Assert.AreEqual(1, clamped.Header.BlockSize);
		}

		[Test]
		public void CreateDirectory_CreatesNestedDirectories()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/models/characters", out _));
			Assert.IsTrue(vfs.DirectoryExists("/models"));
			Assert.IsTrue(vfs.DirectoryExists("/models/characters"));
			Assert.AreEqual(3, vfs.Header.DentryCount);
		}

		[Test]
		public void CreateDirectory_IsIdempotentAndRootPathsReturnRoot()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/models", out _));
			Assert.IsTrue(vfs.TryCreateDirectory("/models", out _));

			Assert.IsTrue(vfs.TryCreateDirectory("/", out IVFSDentry slash));
			Assert.AreSame(vfs.Root, slash);
			Assert.IsTrue(vfs.TryCreateDirectory(string.Empty, out IVFSDentry empty));
			Assert.AreSame(vfs.Root, empty);
		}

		[Test]
		public void CreateDirectory_FailsOverExistingFile()
		{
			Assert.IsTrue(vfs.TryCreateFile("/entry.txt", out _));
			Assert.IsFalse(vfs.TryCreateDirectory("/entry.txt", out _));
		}

		[Test]
		public void DirectoryExists_RootAlwaysExists()
		{
			Assert.IsTrue(vfs.DirectoryExists("/"));
			Assert.IsTrue(vfs.DirectoryExists(string.Empty));
			Assert.IsFalse(vfs.DirectoryExists("/missing"));
		}

		[Test]
		public void CreateFile_CreatesFileWithInode()
		{
			Assert.IsTrue(vfs.TryCreateFile("/data.txt", out IVFSInode inode));
			Assert.IsTrue(vfs.FileExists("/data.txt"));
			Assert.AreEqual(0, inode.Size);
			Assert.AreEqual(0, inode.DataOffset);
			Assert.AreNotEqual(default(DateTime), inode.CreatedTimestamp);
			Assert.AreEqual(1, vfs.Header.InodeCount);
			Assert.AreEqual(2, vfs.Header.DentryCount);
		}

		[Test]
		public void CreateFile_CreatesMissingParents()
		{
			Assert.IsTrue(vfs.TryCreateFile("/deep/nested/data.txt", out _));
			Assert.IsTrue(vfs.DirectoryExists("/deep/nested"));
			Assert.IsTrue(vfs.FileExists("/deep/nested/data.txt"));
		}

		[Test]
		public void CreateFile_FailsWhenAlreadyPresent()
		{
			Assert.IsTrue(vfs.TryCreateFile("/data.txt", out _));
			Assert.IsFalse(vfs.TryCreateFile("/data.txt", out _));
		}

		[Test]
		public void CreateFile_FailsOverExistingDirectory()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/dir", out _));
			Assert.IsFalse(vfs.TryCreateFile("/dir", out _));
		}

		[Test]
		public void WriteAllBytes_ThenReadAllBytes_RoundTrip()
		{
			byte[] payload = Encoding.UTF8.GetBytes("hello world");
			Assert.IsTrue(vfs.TryWriteAllBytes("/hello.txt", payload));
			Assert.IsTrue(vfs.TryReadAllBytes("/hello.txt", out byte[] data));
			Assert.AreEqual(payload, data);
			Assert.AreEqual(payload.Length, vfs.TotalBytesUsed);
		}

		[Test]
		public void WriteAllBytes_CreatesFileIfMissing()
		{
			Assert.IsTrue(vfs.TryWriteAllBytes("/auto.txt", Encoding.UTF8.GetBytes("auto")));
			Assert.IsTrue(vfs.FileExists("/auto.txt"));
		}

		[Test]
		public void WriteAllBytes_OverwriteKeepsLatestContentAndAppendOnlyAccounting()
		{
			Assert.IsTrue(vfs.TryWriteAllBytes("/f.txt", Encoding.UTF8.GetBytes("first")));
			Assert.IsTrue(vfs.TryWriteAllBytes("/f.txt", Encoding.UTF8.GetBytes("second")));
			Assert.IsTrue(vfs.TryReadAllBytes("/f.txt", out byte[] data));
			Assert.AreEqual("second", Encoding.UTF8.GetString(data));
			Assert.AreEqual(11, vfs.TotalBytesUsed, "Overwrites append to the data region; the old slot is not reclaimed.");
			Assert.AreEqual(1, vfs.Header.InodeCount);
		}

		[Test]
		public void WriteAllBytes_NullDataWritesEmptyFile()
		{
			Assert.IsTrue(vfs.TryWriteAllBytes("/empty.txt", null));
			Assert.IsTrue(vfs.FileExists("/empty.txt"));
			Assert.IsTrue(vfs.TryReadAllBytes("/empty.txt", out byte[] data));
			Assert.AreEqual(0, data.Length);
			Assert.AreEqual(0, vfs.TotalBytesUsed);
		}

		[Test]
		public void WriteAllBytes_FailsOverExistingDirectory()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/dir", out _));
			Assert.IsFalse(vfs.TryWriteAllBytes("/dir", new byte[1]));
		}

		[Test]
		public void OpenRead_StreamsContentsWithSeekAndLength()
		{
			byte[] payload = Encoding.UTF8.GetBytes("streaming data");
			Assert.IsTrue(vfs.TryWriteAllBytes("/s.bin", payload));
			Assert.IsTrue(vfs.TryOpenRead("/s.bin", out Stream stream));
			using (stream)
			{
				Assert.IsTrue(stream.CanRead);
				Assert.IsTrue(stream.CanSeek);
				Assert.IsFalse(stream.CanWrite);
				Assert.AreEqual(payload.Length, stream.Length);

				byte[] buffer = new byte[payload.Length];
				Assert.AreEqual(payload.Length, stream.Read(buffer, 0, buffer.Length));
				Assert.AreEqual(payload, buffer);
				Assert.AreEqual(payload.Length, stream.Position);
				Assert.AreEqual(0, stream.Read(buffer, 0, buffer.Length));

				Assert.AreEqual(2, stream.Seek(2, SeekOrigin.Begin));
				byte[] tail = new byte[payload.Length - 2];
				Assert.AreEqual(tail.Length, stream.Read(tail, 0, tail.Length));
				Assert.AreEqual(Encoding.UTF8.GetString(payload, 2, tail.Length), Encoding.UTF8.GetString(tail));
			}
		}

		[Test]
		public void OpenRead_EmptyFileHasZeroLengthStream()
		{
			Assert.IsTrue(vfs.TryCreateFile("/empty.txt", out _));
			Assert.IsTrue(vfs.TryOpenRead("/empty.txt", out Stream stream));
			using (stream)
			{
				Assert.AreEqual(0, stream.Length);
				Assert.AreEqual(0, stream.Read(new byte[4], 0, 4));
			}
		}

		[Test]
		public void OpenRead_FailsForMissingFileAndDirectory()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/dir", out _));
			Assert.IsFalse(vfs.TryOpenRead("/missing.txt", out Stream missing));
			Assert.IsNull(missing);
			Assert.IsFalse(vfs.TryOpenRead("/dir", out Stream directory));
			Assert.IsNull(directory);
		}

		[Test]
		public void OpenWrite_CommitsOnDispose()
		{
			Assert.IsTrue(vfs.TryOpenWrite("/w.txt", out Stream stream));
			using (stream)
			{
				stream.Write(Encoding.UTF8.GetBytes("written"), 0, 7);
			}
			Assert.IsTrue(vfs.TryReadAllBytes("/w.txt", out byte[] data));
			Assert.AreEqual("written", Encoding.UTF8.GetString(data));
		}

		[Test]
		public void OpenWrite_OverwriteCommitsLatestContent()
		{
			Assert.IsTrue(vfs.TryWriteAllBytes("/w.txt", Encoding.UTF8.GetBytes("first")));
			Assert.IsTrue(vfs.TryOpenWrite("/w.txt", out Stream stream));
			using (stream)
			{
				stream.Write(Encoding.UTF8.GetBytes("second"), 0, 6);
			}
			Assert.IsTrue(vfs.TryReadAllBytes("/w.txt", out byte[] data));
			Assert.AreEqual("second", Encoding.UTF8.GetString(data));
		}

		[Test]
		public void OpenWrite_FailsForExistingDirectory()
		{
			Assert.IsTrue(vfs.TryCreateDirectory("/dir", out _));
			Assert.IsFalse(vfs.TryOpenWrite("/dir", out Stream stream));
			Assert.IsNull(stream);
		}

		[Test]
		public void ListDirectory_ReturnsChildrenAndEmptyForNonDirectory()
		{
			vfs.TryCreateDirectory("/a", out _);
			vfs.TryWriteAllBytes("/a/1.txt", new byte[1]);
			vfs.TryWriteAllBytes("/a/2.txt", new byte[1]);
			vfs.TryCreateDirectory("/a/sub", out _);

			Assert.AreEqual(3, vfs.ListDirectory("/a").Count);
			Assert.AreEqual(0, vfs.ListDirectory("/a/1.txt").Count);
			Assert.AreEqual(0, vfs.ListDirectory("/missing").Count);
		}

		[Test]
		public void GetFiles_AppliesWildcardAndDefaultPattern()
		{
			vfs.TryCreateDirectory("/tex", out _);
			vfs.TryWriteAllBytes("/tex/hero.png", new byte[1]);
			vfs.TryWriteAllBytes("/tex/hero.fbx", new byte[1]);
			vfs.TryWriteAllBytes("/tex/villain.png", new byte[1]);

			Assert.AreEqual(2, vfs.GetFiles("/tex", "*.png").Count);
			Assert.AreEqual(3, vfs.GetFiles("/tex", null).Count);
			Assert.AreEqual(0, vfs.GetFiles("/tex/missing", "*").Count);
		}

		[Test]
		public void GetDirectories_AppliesWildcardAndSkipsFiles()
		{
			vfs.TryCreateDirectory("/chars/hero", out _);
			vfs.TryCreateDirectory("/chars/villain", out _);
			vfs.TryCreateDirectory("/chars/props", out _);
			vfs.TryWriteAllBytes("/chars/notes.txt", new byte[1]);

			Assert.AreEqual(1, vfs.GetDirectories("/chars", "*o").Count);
			Assert.AreEqual("/chars/hero", vfs.GetDirectories("/chars", "*o")[0]);
			Assert.AreEqual(3, vfs.GetDirectories("/chars", null).Count);
		}

		[Test]
		public void DeleteFile_RemovesFileWithoutReclaimingData()
		{
			vfs.TryWriteAllBytes("/x.txt", new byte[10]);
			Assert.IsTrue(vfs.TryDeleteFile("/x.txt"));
			Assert.IsFalse(vfs.FileExists("/x.txt"));
			Assert.AreEqual(10, vfs.TotalBytesUsed, "Deleting a file does not reclaim its data-region slot.");
			Assert.IsFalse(vfs.TryDeleteFile("/x.txt"));
			Assert.IsFalse(vfs.TryDeleteFile("/missing.txt"));
		}

		[Test]
		public void DeleteDirectory_NonRecursiveFailsWhenNotEmpty()
		{
			vfs.TryCreateDirectory("/d", out _);
			vfs.TryWriteAllBytes("/d/f.txt", new byte[1]);
			Assert.IsFalse(vfs.TryDeleteDirectory("/d", false));
			Assert.IsTrue(vfs.DirectoryExists("/d"));
		}

		[Test]
		public void DeleteDirectory_RecursiveRemovesSubtree()
		{
			vfs.TryCreateDirectory("/d/sub", out _);
			vfs.TryWriteAllBytes("/d/f.txt", new byte[1]);
			vfs.TryWriteAllBytes("/d/sub/g.txt", new byte[1]);

			Assert.IsTrue(vfs.TryDeleteDirectory("/d", true));
			Assert.IsFalse(vfs.DirectoryExists("/d"));
			Assert.IsFalse(vfs.FileExists("/d/sub/g.txt"));
		}

		[Test]
		public void DeleteDirectory_FailsForFileAndRoot()
		{
			vfs.TryWriteAllBytes("/f.txt", new byte[1]);
			Assert.IsFalse(vfs.TryDeleteDirectory("/f.txt", true));
			Assert.IsFalse(vfs.TryDeleteDirectory("/", true));
			Assert.IsTrue(vfs.DirectoryExists("/"));
		}

		[Test]
		public void MoveFile_ChangesPathAndKeepsData()
		{
			vfs.TryWriteAllBytes("/src.txt", Encoding.UTF8.GetBytes("moved"));
			Assert.IsTrue(vfs.TryMoveFile("/src.txt", "/dst.txt"));
			Assert.IsFalse(vfs.FileExists("/src.txt"));
			Assert.IsTrue(vfs.FileExists("/dst.txt"));
			Assert.IsTrue(vfs.TryReadAllBytes("/dst.txt", out byte[] data));
			Assert.AreEqual("moved", Encoding.UTF8.GetString(data));
		}

		[Test]
		public void MoveFile_CreatesMissingParentsAndRejectsExistingDestination()
		{
			vfs.TryWriteAllBytes("/src.txt", new byte[1]);
			Assert.IsTrue(vfs.TryMoveFile("/src.txt", "/deep/new/src.txt"));
			Assert.IsTrue(vfs.DirectoryExists("/deep/new"));

			vfs.TryWriteAllBytes("/taken.txt", new byte[1]);
			vfs.TryWriteAllBytes("/other.txt", new byte[1]);
			Assert.IsFalse(vfs.TryMoveFile("/other.txt", "/taken.txt"));
			Assert.IsTrue(vfs.FileExists("/other.txt"));
		}

		[Test]
		public void MoveFile_FailsForDirectoryAndMissingSource()
		{
			vfs.TryCreateDirectory("/dir", out _);
			Assert.IsFalse(vfs.TryMoveFile("/dir", "/elsewhere"));
			Assert.IsFalse(vfs.TryMoveFile("/missing.txt", "/dst.txt"));
		}

		[Test]
		public void MoveDirectory_MovesSubtreeAndRejectsRoot()
		{
			vfs.TryCreateDirectory("/old/sub", out _);
			vfs.TryWriteAllBytes("/old/sub/f.txt", Encoding.UTF8.GetBytes("x"));
			Assert.IsTrue(vfs.TryMoveDirectory("/old", "/new"));
			Assert.IsFalse(vfs.DirectoryExists("/old"));
			Assert.IsTrue(vfs.DirectoryExists("/new/sub"));
			Assert.IsTrue(vfs.FileExists("/new/sub/f.txt"));
			Assert.IsFalse(vfs.TryMoveDirectory("/", "/elsewhere"));
		}

		[Test]
		public void MoveDirectory_FailsForFileAndExistingDestination()
		{
			vfs.TryCreateDirectory("/src", out _);
			vfs.TryCreateDirectory("/dst", out _);
			Assert.IsFalse(vfs.TryMoveDirectory("/src", "/dst"));
			vfs.TryWriteAllBytes("/file.txt", new byte[1]);
			Assert.IsFalse(vfs.TryMoveDirectory("/file.txt", "/moved"));
		}

		[Test]
		public void CopyFile_DuplicatesDataAndRejectsConflicts()
		{
			vfs.TryWriteAllBytes("/orig.txt", Encoding.UTF8.GetBytes("copy me"));
			Assert.IsTrue(vfs.TryCopyFile("/orig.txt", "/dup.txt"));
			Assert.IsTrue(vfs.FileExists("/orig.txt"));
			Assert.IsTrue(vfs.FileExists("/dup.txt"));
			Assert.IsTrue(vfs.TryReadAllBytes("/dup.txt", out byte[] data));
			Assert.AreEqual("copy me", Encoding.UTF8.GetString(data));

			Assert.IsFalse(vfs.TryCopyFile("/missing.txt", "/x.txt"));
			Assert.IsFalse(vfs.TryCopyFile("/orig.txt", "/dup.txt"));
			Assert.IsTrue(vfs.FileExists("/orig.txt"));
		}

		[Test]
		public void Rename_ChangesNameOnlyAndRejectsConflicts()
		{
			vfs.TryWriteAllBytes("/a.txt", Encoding.UTF8.GetBytes("r"));
			Assert.IsTrue(vfs.TryRename("/a.txt", "b.txt"));
			Assert.IsFalse(vfs.FileExists("/a.txt"));
			Assert.IsTrue(vfs.FileExists("/b.txt"));

			vfs.TryWriteAllBytes("/b.txt", new byte[1]);
			vfs.TryWriteAllBytes("/c.txt", new byte[1]);
			Assert.IsFalse(vfs.TryRename("/c.txt", "b.txt"));
			Assert.IsTrue(vfs.FileExists("/c.txt"));
			Assert.IsFalse(vfs.TryRename("/missing.txt", "x.txt"));
			Assert.IsFalse(vfs.TryRename("/", "root"));
		}

		[Test]
		public void TryGetFile_FailsForDirectoryAndMissingPath()
		{
			vfs.TryCreateDirectory("/dir", out _);
			Assert.IsFalse(vfs.TryGetFile("/dir", out _));
			Assert.IsFalse(vfs.TryGetFile("/nope", out _));
		}

		[Test]
		public void TryGetDentry_ResolvesRootNestedAndMissingPaths()
		{
			Assert.IsTrue(vfs.TryGetDentry("/", out IVFSDentry root));
			Assert.AreSame(vfs.Root, root);
			Assert.IsTrue(vfs.TryGetDentry("/models/characters", out _) == false);

			vfs.TryCreateDirectory("/models/characters", out IVFSDentry created);
			Assert.IsTrue(vfs.TryGetDentry("/models/characters", out IVFSDentry found));
			Assert.AreSame(created, found);
			Assert.IsTrue(vfs.TryGetDentry("/models", out IVFSDentry parent));
			Assert.AreSame(parent, found.Parent);
		}

		[Test]
		public void TotalCapacity_GrowsByDoublingAndKeepsDataReadable()
		{
			MemoryVFS small = new MemoryVFS("s", initialCapacity: 8);
			byte[] payload = new byte[1000];
			new Random(12345).NextBytes(payload);
			Assert.IsTrue(small.TryWriteAllBytes("/big.bin", payload));
			Assert.IsTrue(small.TotalCapacity >= 1000);
			Assert.AreEqual(1024, small.TotalCapacity, "The data region grows by doubling from the initial capacity.");
			Assert.IsTrue(small.TryReadAllBytes("/big.bin", out byte[] data));
			Assert.AreEqual(payload, data);
		}

		[Test]
		public void MemoryVFS_IsDispatchableThroughBothContracts()
		{
			Assert.IsTrue(vfs is IVFS);
			Assert.IsTrue(vfs is IReadOnlyVFS);

			IVFS mutable = vfs;
			IReadOnlyVFS readOnly = vfs;
			Assert.AreEqual("test", readOnly.Name);
			Assert.IsTrue(mutable.TryWriteAllBytes("/contract.txt", new byte[3]));
			Assert.IsTrue(readOnly.FileExists("/contract.txt"));
			Assert.AreSame(readOnly.Root, mutable.Root);
			Assert.AreEqual(3, mutable.TotalBytesUsed);
			Assert.AreEqual(256, mutable.TotalCapacity);
		}

		[Test]
		public void ConcreteMetadataRecords_ImplementContractsAndRoundTrip()
		{
			VFSHeader header = new VFSHeader
			{
				TotalSize = 4096,
				BlockSize = 64,
				InodeCount = 2,
				DentryCount = 3,
				InodeRegionOffset = 64,
				DentryRegionOffset = 128,
				DataRegionOffset = 256,
			};
			Assert.IsInstanceOf<IVFSHeader>(header);
			Assert.AreEqual(256, header.DataRegionOffset);

			VFSInode inode = new VFSInode
			{
				Size = 12,
				Permissions = 0b110100100,
				Owner = 1000,
				CreatedTimestamp = new DateTime(2026, 12, 13, 0, 0, 0, DateTimeKind.Utc),
				ModifiedTimestamp = new DateTime(2026, 12, 13, 0, 0, 1, DateTimeKind.Utc),
				DataOffset = 512,
			};
			Assert.IsInstanceOf<IVFSInode>(inode);
			Assert.AreEqual(1000, inode.Owner);
			Assert.AreEqual(512, inode.DataOffset);

			VFSDentry parent = new VFSDentry { Name = string.Empty, IsDirectory = true };
			VFSDentry child = new VFSDentry { Name = "leaf.txt", InodeIndex = 1, Parent = parent };
			parent.MutableChildren.Add(child);
			Assert.IsInstanceOf<IVFSDentry>(child);
			Assert.AreEqual("leaf.txt", child.Name);
			Assert.AreEqual(1, child.InodeIndex);
			Assert.AreSame(parent, child.Parent);
			Assert.AreEqual(1, parent.Children.Count);
			Assert.AreSame(child, parent.Children[0]);
		}

		[Test]
		public void PathNormalization_HandlesSeparatorsAndTrailingSlash()
		{
			Assert.IsTrue(vfs.TryWriteAllBytes(@"models\hero.txt", new byte[1]));
			Assert.IsTrue(vfs.FileExists("/models/hero.txt"));
			Assert.IsTrue(vfs.FileExists(@"models\hero.txt"));
			Assert.IsTrue(vfs.TryWriteAllBytes("/trailing/", new byte[1]));
			Assert.IsTrue(vfs.FileExists("/trailing"));
		}
	}
}