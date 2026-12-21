using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using HereticalSolutions.Profiling.DeepProfiling;

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild.Tests
{
	/// <summary>
	/// Task-level tests for <see cref="DeepProfileWeaverTask"/>: the guard
	/// paths, configuration resolution (explicit path, sibling probe, defaults,
	/// parameter overrides), in-place weaving, output-path weaving, symbol
	/// handling, and idempotency. The weave shapes themselves belong to the
	/// weaving engine's suite; these fixtures only exercise the task's
	/// plumbing around the engine.
	/// </summary>
	[TestFixture]
	public class DeepProfileWeaverTaskTests
	{
		private string _tempDirectory;

		[SetUp]
		public void CreateTempDirectory()
		{
			_tempDirectory = Directory.CreateTempSubdirectory("deepprof-weaver-task-").FullName;
		}

		[TearDown]
		public void DeleteTempDirectory()
		{
			Directory.Delete(_tempDirectory, recursive: true);
		}

		private static IReadOnlyList<string> ReferencePaths()
		{
			var directory = Path.GetDirectoryName(
				typeof(DeepProfileWeaverRuntime).Assembly.Location);

			return new List<string>
			{
				Path.Combine(directory, "HereticalSolutions.Profiling.DeepProfiling.dll"),
				Path.Combine(directory, "HereticalSolutions.Profiling.Interfaces.dll"),
			};
		}

		private DeepProfileWeaverTask CreateTask(
			StubBuildEngine engine,
			string assemblyPath,
			IReadOnlyList<string> references = null)
		{
			var task = new DeepProfileWeaverTask
			{
				BuildEngine = engine,
				Assembly = new TaskItem(assemblyPath),
				Enabled = true,
				OverrideEnabled = true,
			};

			if (references != null)
			{
				task.References = references
					.Select(path => (ITaskItem)new TaskItem(path))
					.ToArray();
			}

			return task;
		}

		private string FixturePath(string name = "WeaverTaskFixture")
		{
			return Path.Combine(_tempDirectory, name + ".dll");
		}

		[Test]
		public void Execute_WithoutAssembly_Fails()
		{
			var engine = new StubBuildEngine();
			var task = new DeepProfileWeaverTask { BuildEngine = engine };

			Assert.IsFalse(task.Execute());
			Assert.AreEqual(1, engine.Errors.Count);
			StringAssert.Contains("No assembly was provided.", engine.Errors[0]);
		}

		[Test]
		public void Execute_WithEmptyAssembly_Fails()
		{
			var engine = new StubBuildEngine();
			var task = new DeepProfileWeaverTask
			{
				BuildEngine = engine,
				Assembly = new TaskItem(string.Empty),
			};

			Assert.IsFalse(task.Execute());
			StringAssert.Contains("No assembly was provided.", engine.Errors[0]);
		}

		[Test]
		public void Execute_WithMissingAssembly_Fails()
		{
			var engine = new StubBuildEngine();
			var task = CreateTask(engine, Path.Combine(_tempDirectory, "missing.dll"));

			Assert.IsFalse(task.Execute());
			StringAssert.Contains("Assembly not found", engine.Errors[0]);
		}

		[Test]
		public void Execute_WeavesFixtureInPlace()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);
			byte[] before = File.ReadAllBytes(path);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			CollectionAssert.AreNotEqual(before, File.ReadAllBytes(path));
			Assert.IsFalse(File.Exists(path + ".woven"));
			Assert.IsTrue(engine.Messages.Any(m => m.Contains("3 method ranges woven")));
		}

		[Test]
		public void Execute_SecondRunIsIdempotent()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);

			var first = CreateTask(new StubBuildEngine(), path, ReferencePaths());
			Assert.IsTrue(first.Execute());
			Assert.AreEqual(3, first.WovenRanges);

			var secondEngine = new StubBuildEngine();
			var second = CreateTask(secondEngine, path, ReferencePaths());
			Assert.IsTrue(second.Execute());
			Assert.AreEqual(0, second.WovenRanges);
			Assert.IsTrue(secondEngine.Messages.Any(m => m.Contains("no methods matched")));
		}

		[Test]
		public void Execute_SkipsAssemblyWithoutRuntimeReference()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: false);
			byte[] before = File.ReadAllBytes(path);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(0, task.WovenRanges);
			CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
			Assert.IsTrue(engine.Warnings.Any(w => w.Contains("does not reference")));
		}

		[Test]
		public void Execute_SkipsEngineExcludedAssembly()
		{
			string path = FixturePath("HereticalSolutions.Profiling.ExcludedFixture");
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);
			byte[] before = File.ReadAllBytes(path);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(0, task.WovenRanges);
			CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
			Assert.IsTrue(engine.Messages.Any(m => m.Contains("is not selected for weaving")));
		}

		[Test]
		public void Execute_LoadsExplicitConfigPath()
		{
			string configPath = Path.Combine(_tempDirectory, "weaver.json");
			File.WriteAllText(configPath, "{ \"Enabled\": true }");

			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.OverrideEnabled = false;
			task.ConfigPath = configPath;

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			Assert.IsTrue(engine.Messages.Any(m => m.Contains("Configuration: " + configPath)));
		}

		[Test]
		public void Execute_ProbesSiblingWeaverJson()
		{
			File.WriteAllText(
				Path.Combine(_tempDirectory, "weaver.json"), "{ \"Enabled\": true }");

			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.OverrideEnabled = false;
			task.ProjectDirectory = Path.Combine(_tempDirectory, "no-config-here");

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			Assert.IsTrue(engine.Messages.Any(m => m.Contains("Configuration: ")));
		}

		[Test]
		public void Execute_DisabledConfigSkips()
		{
			string configPath = Path.Combine(_tempDirectory, "weaver.json");
			File.WriteAllText(configPath, "{ \"Enabled\": false }");

			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);
			byte[] before = File.ReadAllBytes(path);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.OverrideEnabled = false;
			task.ConfigPath = configPath;

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(0, task.WovenRanges);
			CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
			Assert.IsTrue(engine.Messages.Any(m => m.Contains("is not selected for weaving")));
		}

		[Test]
		public void Execute_OverrideEnabledTurnsOnWithoutConfigFile()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.ProjectDirectory = Path.Combine(_tempDirectory, "no-config-here");

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			Assert.IsTrue(engine.Messages.Any(
				m => m.Contains("No weaver.json found; using default settings.")));
		}

		[Test]
		public void Execute_WritesToOutputPathWhenNotInPlace()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);
			byte[] before = File.ReadAllBytes(path);

			string destination = Path.Combine(_tempDirectory, "woven", "output.dll");
			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.InPlace = false;
			task.OutputPath = destination;

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			Assert.IsTrue(File.Exists(destination));
			CollectionAssert.AreNotEqual(before, File.ReadAllBytes(destination));
			CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
		}

		[Test]
		public void Execute_InPlaceFalseWithoutOutputPath_Fails()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(path, referenceRuntime: true);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());
			task.InPlace = false;

			Assert.IsFalse(task.Execute());
			Assert.IsTrue(engine.Errors.Any(
				e => e.Contains("InPlace is false but no OutputPath was provided.")));
		}

		[Test]
		public void Execute_WeavesSymbolsWhenPdbPresent()
		{
			string path = FixturePath();
			WeaverTaskFixtureBuilder.WriteFixture(
				path, referenceRuntime: true, withSymbols: true);

			string pdbPath = Path.ChangeExtension(path, ".pdb");
			Assert.IsTrue(File.Exists(pdbPath));
			byte[] pdbBefore = File.ReadAllBytes(pdbPath);

			var engine = new StubBuildEngine();
			var task = CreateTask(engine, path, ReferencePaths());

			Assert.IsTrue(task.Execute());
			Assert.AreEqual(3, task.WovenRanges);
			CollectionAssert.AreNotEqual(pdbBefore, File.ReadAllBytes(pdbPath));
		}
	}
}