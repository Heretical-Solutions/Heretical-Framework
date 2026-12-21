using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using HereticalSolutions.Logging;

using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Linter
{
	public class DotnetLinter : ILinter
	{
		/// <summary>
		/// Number of passes to run when using FixedPasses mode.
		/// </summary>
		private const int FIXED_PASSES_COUNT = 1;

		/// <summary>
		/// Maximum number of passes allowed in UntilClean mode before giving up.
		/// Acts as a loop breaker to prevent infinite formatting cycles.
		/// </summary>
		private const int MAX_UNTILCLEAN_PASSES = 10;

		/// <summary>
		/// How the linter handles multiple passes.
		/// </summary>
		private readonly ELinterPassMode passMode;

		private readonly string templateDirectory;

		private readonly ILogger logger;

		private readonly string customAnalyzerSourceDir;

		private string compiledAnalyzerDllPath;

		public DotnetLinter(
			ILogger logger,
			string templateDirectory = null,
			string customAnalyzerSourceDir = null,
			ELinterPassMode passMode = ELinterPassMode.UntilClean)
		{
			// Owner-approved 2026-12-17: the lint templates are embedded in the
			// assembly, so the default templateDirectory is null — CopyRulesets
			// materializes the embedded defaults unless an explicit override
			// directory (constructor or per-call) is supplied. End users can
			// tweak their own copies via the override paths.
			this.templateDirectory = string.IsNullOrEmpty(templateDirectory)
				? null
				: templateDirectory;

			this.logger = logger;
			this.customAnalyzerSourceDir = customAnalyzerSourceDir;
			this.passMode = passMode;
		}

		public bool IsAvailable()
		{
			var (output, error, exitCode) = RunProcessAndGetOutput("dotnet", "--version", null);

			return exitCode == 0;
		}

		public void PrepareDirectory(
			string targetDirectory,
			LinterSettings settings)
		{
			CopyRulesets(
				targetDirectory,
				new List<string>(),
				settings.CustomRulesetDirectory);
		}

		public void CopyRulesets(
			string targetDirectory,
			List<string> tempFilesToCleanup,
			string customTemplateDirectory = null)
		{
			var sourceDirectory = !string.IsNullOrEmpty(customTemplateDirectory)
				? customTemplateDirectory
				: templateDirectory;

			if (!string.IsNullOrEmpty(sourceDirectory) && Directory.Exists(sourceDirectory))
			{
				// Explicit override directory supplied by the caller — copy from disk.
				CopyFromDirectory(
					sourceDirectory,
					targetDirectory,
					tempFilesToCleanup);
				return;
			}

			if (!string.IsNullOrEmpty(sourceDirectory))
			{
				throw new DirectoryNotFoundException(
					$"Template directory not found: {sourceDirectory}");
			}

			// No override directory: materialize the embedded default templates
			// (owner-approved 2026-12-17) so consumers always have working defaults.
			CopyFromEmbedded(
				targetDirectory,
				tempFilesToCleanup);
		}

		private void CopyFromDirectory(
			string sourceDirectory,
			string targetDirectory,
			List<string> tempFilesToCleanup)
		{
			var editorConfigPath = Path.Combine(
				sourceDirectory,
				".editorconfig");

			var rulesetPath = Path.Combine(
				sourceDirectory,
				"stylecop.ruleset");

			if (File.Exists(editorConfigPath))
			{
				var targetEditorConfig = Path.Combine(
					targetDirectory,
					".editorconfig");

				if (!File.Exists(targetEditorConfig))
				{
					File.Copy(
						editorConfigPath,
						targetEditorConfig);
				}

				if (!tempFilesToCleanup.Contains(targetEditorConfig))
					tempFilesToCleanup.Add(targetEditorConfig);
			}

			if (File.Exists(rulesetPath))
			{
				var targetRuleset = Path.Combine(
					targetDirectory,
					"stylecop.ruleset");

				if (!File.Exists(targetRuleset))
				{
					File.Copy(
						rulesetPath,
						targetRuleset);
				}

				if (!tempFilesToCleanup.Contains(targetRuleset))
					tempFilesToCleanup.Add(targetRuleset);
			}
		}

		private void CopyFromEmbedded(
			string targetDirectory,
			List<string> tempFilesToCleanup)
		{
			var assembly = System
				.Reflection
				.Assembly
				.GetExecutingAssembly();

			string[] names = assembly.GetManifestResourceNames();

			WriteEmbeddedResource(
				assembly,
				names,
				".editorconfig",
				Path.Combine(targetDirectory, ".editorconfig"),
				tempFilesToCleanup);

			WriteEmbeddedResource(
				assembly,
				names,
				"stylecop.ruleset",
				Path.Combine(targetDirectory, "stylecop.ruleset"),
				tempFilesToCleanup);
		}

		private void WriteEmbeddedResource(
			System.Reflection.Assembly assembly,
			string[] names,
			string suffix,
			string targetPath,
			List<string> tempFilesToCleanup)
		{
			string resourceName = null;

			foreach (string name in names)
			{
				if (name.EndsWith(suffix, System.StringComparison.Ordinal))
				{
					resourceName = name;
					break;
				}
			}

			if (resourceName == null)
			{
				throw new InvalidOperationException(
					$"Embedded lint template '{suffix}' is missing from the assembly.");
			}

			if (File.Exists(targetPath))
				return;

			using (System.IO.Stream resource = assembly.GetManifestResourceStream(resourceName))
			using (FileStream destination = File.Create(targetPath))
			{
				resource.CopyTo(destination);
			}

			if (!tempFilesToCleanup.Contains(targetPath))
				tempFilesToCleanup.Add(targetPath);
		}

		private bool CompileCustomAnalyzers(
			List<string> tempFilesToCleanup)
		{
			if (string.IsNullOrEmpty(customAnalyzerSourceDir))
			{
				return true; // Not an error — just nothing to compile
			}

			if (!Directory.Exists(customAnalyzerSourceDir))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Custom analyzer source directory not found: {customAnalyzerSourceDir}");

				return false;
			}

			// Search for both .cs and .cs.txt files (Unity ignores .txt, regular .NET projects use .cs)
			var csFiles = Directory.GetFiles(
				customAnalyzerSourceDir,
				"*.cs",
				SearchOption.AllDirectories)
				.Concat(Directory.GetFiles(
					customAnalyzerSourceDir,
					"*.cs.txt",
					SearchOption.AllDirectories))
				.Distinct()
				.ToArray();

			if (csFiles.Length == 0)
			{
				return true;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log($"Compiling {csFiles.Length} custom analyzer source files from: {customAnalyzerSourceDir}");

			// Create a temp build directory outside Assets/ so Unity doesn't track it
			var tempBuildDir = Path.Combine(
				Path.GetTempPath(),
				$"linter_analyzer_build_{Guid.NewGuid():N}");

			try
			{
				Directory.CreateDirectory(tempBuildDir);

				// Copy all source files to temp build directory, stripping .txt extension if present
				foreach (var file in csFiles)
				{
					var fileName = Path.GetFileName(file);

					if (fileName.EndsWith(".cs.txt"))
					{
						fileName = fileName.Substring(0, fileName.Length - 4);
					}

					var destFile = Path.Combine(tempBuildDir, fileName);

					File.Copy(file, destFile, overwrite: true);
				}

				// Generate .csproj targeting netstandard2.0 for Roslyn analyzer compatibility
				var projectPath = Path.Combine(
					tempBuildDir,
					"Linter.CustomRules.csproj");

				var projectContent = new StringBuilder();
				projectContent.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
				projectContent.AppendLine("  <PropertyGroup>");
				projectContent.AppendLine("    <TargetFramework>netstandard2.0</TargetFramework>");
				projectContent.AppendLine("    <AssemblyName>Linter.CustomRules</AssemblyName>");
				projectContent.AppendLine("    <EnableDefaultCompileItems>true</EnableDefaultCompileItems>");
				projectContent.AppendLine("  </PropertyGroup>");
				projectContent.AppendLine("  <ItemGroup>");
				projectContent.AppendLine("    <PackageReference Include=\"Microsoft.CodeAnalysis.CSharp\" Version=\"4.8.0\" PrivateAssets=\"all\" />");
				projectContent.AppendLine("    <PackageReference Include=\"Microsoft.CodeAnalysis.CSharp.Workspaces\" Version=\"4.8.0\" PrivateAssets=\"all\" />");
				projectContent.AppendLine("    <PackageReference Include=\"System.Composition\" Version=\"8.0.0\" PrivateAssets=\"all\" />");
				projectContent.AppendLine("  </ItemGroup>");
				projectContent.AppendLine("</Project>");

				File.WriteAllText(projectPath, projectContent.ToString());

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log($"Building custom analyzers in: {tempBuildDir}");

				var (buildOutput, buildError, buildExitCode) = RunProcessAndGetOutput(
					"dotnet",
					$"build \"{projectPath}\" -c Release",
					tempBuildDir);

				if (buildExitCode != 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Failed to build custom analyzers (exit code {buildExitCode}):\n{buildOutput}\n{buildError}");

					return false;
				}

				// Locate the output DLL
				var outputDll = Path.Combine(
					tempBuildDir,
					"bin",
					"Release",
					"netstandard2.0",
					"Linter.CustomRules.dll");

				if (!File.Exists(outputDll))
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Custom analyzer DLL not found at expected path: {outputDll}");

					return false;
				}

				// Cache the path
				compiledAnalyzerDllPath = outputDll;

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log($"Custom analyzers compiled successfully: {outputDll}");

				return true;
			}
			catch (Exception ex)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"Exception while compiling custom analyzers: {ex.Message}");

				return false;
			}
			finally
			{
				// Schedule temp build directory for cleanup (will be deleted after linting)
				if (Directory.Exists(tempBuildDir))
				{
					tempFilesToCleanup.Add(tempBuildDir);
				}
			}
		}

		public LinterResult Diagnose(
			IEnumerable<string> filePaths)
		{
			return RunLinterWithProgress(filePaths, null, verify: true);
		}

		public LinterResult Fix(
			IEnumerable<string> filePaths)
		{
			return RunLinterWithProgress(filePaths, null, verify: false);
		}

		public async Task<LinterResult> DiagnoseAsync(
			IEnumerable<string> filePaths,
			IProgress<float> progress = null)
		{
			return await Task.Run(() => RunLinterWithProgress(filePaths, progress, true));
		}

		public async Task<LinterResult> FixAsync(
			IEnumerable<string> filePaths,
			IProgress<float> progress = null)
		{
			return await Task.Run(() => RunLinterWithProgress(filePaths, progress, false));
		}

		private LinterResult RunLinterWithProgress(
			IEnumerable<string> filePaths,
			IProgress<float> progress,
			bool verify)
		{
			var result = new LinterResult();

			var tempFilesToCleanup = new List<string>();

			var fileList = filePaths.ToList();

			if (fileList.Count == 0)
			{
				result.Success = false;

				result.Errors.Add("No files to lint");

				return result;
			}

			if (!CompileCustomAnalyzers(tempFilesToCleanup))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("Failed to compile custom analyzers — custom rules will not be checked.");
			}

			var filesByDirectory = fileList
				.GroupBy(f => Path.GetDirectoryName(f))
				.ToList();

			bool allSucceeded = true;

			int processed = 0;

			foreach (var dirGroup in filesByDirectory)
			{
				var directory = dirGroup.Key;
				
				var files = dirGroup.Select(f => Path.GetFileName(f)).ToList();

				var fileStartFraction = (float)processed / fileList.Count;
				var fileEndFraction = (float)(processed + files.Count) / fileList.Count;

				var fileProgress = progress != null
					? new Progress<float>(f =>
						progress.Report(fileStartFraction + f * (fileEndFraction - fileStartFraction)))
					: null;

				var dirResult = RunLinterInDirectory(
					directory,
					files,
					verify,
					fileProgress);

				if (!dirResult.Success)
					allSucceeded = false;

				result.Errors.AddRange(dirResult.Errors);

				result.Warnings.AddRange(dirResult.Warnings);

				result.FormattedFiles.AddRange(dirResult.FormattedFiles);

				result.Output += dirResult.Output + "\n";

				processed += files.Count;

				progress?.Report(
					(float)processed / fileList.Count);
			}

			Cleanup(
				string.Empty,
				tempFilesToCleanup);

			result.Success = allSucceeded;

			return result;
		}

		public void Cleanup(
			string directory,
			List<string> tempFilesToCleanup)
		{
			if (!string.IsNullOrEmpty(directory))
			{
				var binPath = Path.Combine(directory, "bin");

				var objPath = Path.Combine(directory, "obj");

				if (Directory.Exists(binPath))
				{
					try
					{
						Directory.Delete(binPath, recursive: true);
					}
					catch
					{
					}
				}

				if (Directory.Exists(objPath))
				{
					try
					{
						Directory.Delete(objPath, recursive: true);
					}
					catch
					{
					}
				}
			}

			foreach (var tempFile in tempFilesToCleanup)
			{
				if (File.Exists(tempFile))
				{
					try
					{
						File.Delete(tempFile);
					}
					catch
					{
					}
				}
				else if (Directory.Exists(tempFile))
				{
					try
					{
						Directory.Delete(tempFile, recursive: true);
					}
					catch
					{
					}
				}
			}

			tempFilesToCleanup.Clear();
		}

		private LinterResult RunLinterInDirectory(
			string directoryPath,
			List<string> fileNames,
			bool verify,
			IProgress<float> progress = null)
		{
			var result = new LinterResult();

			var tempFilesToCleanup = new List<string>();

			void Report(float fraction) => progress?.Report(fraction);
			Report(0f);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Processing directory: {directoryPath}");

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Files to lint: {fileNames.Count}");

			foreach (var fileName in fileNames)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"  - {fileName}");
			}

			if (!Directory.Exists(directoryPath))
			{
				result.Success = false;

				result.Errors.Add(
					$"Directory not found: {directoryPath}");

				return result;
			}

			var tempProjectPath = Path.Combine(
				directoryPath,
				$".temp_format_{Guid.NewGuid():N}.csproj");
			
			tempFilesToCleanup.Add(tempProjectPath);

			CopyRulesets(
				directoryPath,
				tempFilesToCleanup);

			Report(0.05f);

			// If custom analyzers were compiled, copy the DLL to the working directory
			// so dotnet format can load it via <Analyzer Include="..." />
			string analyzerDllName = null;

			if (!string.IsNullOrEmpty(compiledAnalyzerDllPath)
				&& File.Exists(compiledAnalyzerDllPath))
			{
				analyzerDllName = Path.GetFileName(compiledAnalyzerDllPath);

				var analyzerTarget = Path.Combine(
					directoryPath,
					analyzerDllName);

				File.Copy(
					compiledAnalyzerDllPath,
					analyzerTarget,
					overwrite: true);

				tempFilesToCleanup.Add(analyzerTarget);

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log($"Custom analyzer DLL loaded: {analyzerTarget}");
			}
			else if (!string.IsNullOrEmpty(compiledAnalyzerDllPath))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning($"Custom analyzer DLL not found at: {compiledAnalyzerDllPath}");
			}

			try
			{
				var compileItems = string.Join(
					"\n    ",
					fileNames.Select(f => $"<Compile Include=\"{f}\" />"));

				StringBuilder stringBuilder = new StringBuilder();

				stringBuilder.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
				stringBuilder.AppendLine("  <PropertyGroup>");
				stringBuilder.AppendLine("    <TargetFramework>netstandard2.1</TargetFramework>");
				stringBuilder.AppendLine("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>");
				stringBuilder.AppendLine("  </PropertyGroup>");
				stringBuilder.AppendLine("  <PropertyGroup>");
				stringBuilder.AppendLine("    <CodeAnalysisRuleSet>stylecop.ruleset</CodeAnalysisRuleSet>");
				stringBuilder.AppendLine("  </PropertyGroup>");
				stringBuilder.AppendLine("  <ItemGroup>");
				stringBuilder.AppendLine("    <PackageReference Include=\"StyleCop.Analyzers\" Version=\"1.2.0-beta.556\" />");
				stringBuilder.AppendLine("  </ItemGroup>");

				if (!string.IsNullOrEmpty(analyzerDllName))
				{
					stringBuilder.AppendLine("  <ItemGroup>");
					stringBuilder.AppendLine($"    <Analyzer Include=\"{analyzerDllName}\" />");
					stringBuilder.AppendLine("  </ItemGroup>");
				}

				stringBuilder.AppendLine("  <ItemGroup>");
				stringBuilder.AppendLine($"    {compileItems}");
				stringBuilder.AppendLine("  </ItemGroup>");
				stringBuilder.AppendLine("</Project>");

				var projectContent = stringBuilder.ToString();

				File.WriteAllText(
					tempProjectPath,
					projectContent);

				Report(0.1f);

				var verifyArg = verify
					? "--verify-no-changes"
					: "";

				// Restore NuGet packages explicitly
				var (restoreOutput, restoreError, restoreExitCode) = RunProcessAndGetOutput(
					"dotnet",
					$"restore \"{tempProjectPath}\"",
					directoryPath);

				if (restoreExitCode != 0)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"NuGet restore failed (exit code {restoreExitCode}):\n{restoreOutput}\n{restoreError}");

					result.Success = false;
					
					result.Errors.Add($"NuGet restore failed: {restoreError}");

					Cleanup(
						directoryPath,
						tempFilesToCleanup);

					return result;
				}

				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log("NuGet restore completed successfully.");

				// Step 1: Run style formatting (whitespace, indentation, etc.)
				var styleArgs = $"format \"{tempProjectPath}\" --no-restore --severity info --include-generated {verifyArg}";

				Report(0.2f);

				// Run multiple passes so rules that depend on each other converge
				// (e.g. LINT0002 splits chains → LINT0001 then splits arguments)
				bool anyFailed = false;
				string allOutput = string.Empty;

				RunDotnetCommand(
					directoryPath,
					styleArgs,
					"style format",
					ref anyFailed,
					ref allOutput,
					result.Errors,
					result.Warnings);

				// Step 2: Run analyzer diagnostics (StyleCop, custom rules like LINT0001, etc.)
				var analyzerArgs = $"format analyzers \"{tempProjectPath}\" --severity info {verifyArg}";

				if (verify)
				{
					// DIAGNOSE MODE: Only run once — no need to check the same thing twice
					logger
						.Prepare(GetType(), ESeverity.VERBOSE)
						.Log("Running analyzer diagnostics (single pass, verify mode)");

					RunDotnetCommand(
						directoryPath,
						analyzerArgs,
						"analyzer diagnostics",
						ref anyFailed,
						ref allOutput,
						result.Errors,
						result.Warnings);

					Report(0.8f);
				}
				else
				{
					// FIX MODE: Run multiple passes
					int pass = 0;
					bool previousPassHadChanges = true;

					if (passMode == ELinterPassMode.FixedPasses)
					{
						// FIXED PASSES MODE: Run exactly FIXED_PASSES_COUNT times
						int maxPasses = FIXED_PASSES_COUNT;
						logger
							.Prepare(GetType(), ESeverity.VERBOSE)
							.Log($"Running {maxPasses} fixed analyzer passes");

						for (pass = 0; pass < maxPasses; pass++)
						{
							var passBase = 0.2f + (0.6f * pass / maxPasses);

							logger
								.Prepare(GetType(), ESeverity.VERBOSE)
								.Log($"Analyzer fix pass {pass + 1}/{maxPasses}");

							bool passFailed = false;
							string passOutput = string.Empty;
							var passErrors = new List<string>();
							var passWarnings = new List<string>();

							RunDotnetCommand(
								directoryPath,
								analyzerArgs,
								$"analyzer diagnostics (pass {pass + 1})",
								ref passFailed,
								ref passOutput,
								passErrors,
								passWarnings);

							anyFailed |= passFailed;
							allOutput += passOutput + "\n";
							result.Errors.AddRange(passErrors);
							result.Warnings.AddRange(passWarnings);

							Report(passBase + 0.6f / maxPasses);
						}
					}
					else
					{
						// UNTIL CLEAN MODE: Run passes until no changes or MAX_UNTILCLEAN_PASSES reached
						int maxPasses = MAX_UNTILCLEAN_PASSES;
						logger
							.Prepare(GetType(), ESeverity.VERBOSE)
							.Log($"Running analyzer passes until clean (max {maxPasses})");

						// IMPORTANT: We CANNOT rely on the dotnet format exit code to
						// detect whether a pass changed anything. In fix mode,
						// `dotnet format analyzers` returns exit code 0 even when it
						// applied fixes (and even when fix collisions left work for a
						// later pass). Keying convergence off the exit code therefore
						// stops the loop after a single pass and the rules never
						// converge (e.g. LINT0008's colon split being dropped by a
						// colliding LINT0001 fix is never re-applied).
						//
						// Instead, we detect changes by hashing the actual target
						// files before and after each pass and comparing.
						var targetFilePaths = fileNames
							.Select(f => Path.Combine(directoryPath, f))
							.ToList();

						string previousHash = ComputeFilesHash(targetFilePaths);

						while (pass < maxPasses && previousPassHadChanges)
						{
							var passBase = 0.2f + (0.6f * pass / maxPasses);

							logger
								.Prepare(GetType(), ESeverity.VERBOSE)
								.Log($"Analyzer fix pass {pass + 1}/{maxPasses}");

							bool passFailed = false;
							string passOutput = string.Empty;
							var passErrors = new List<string>();
							var passWarnings = new List<string>();

							RunDotnetCommand(
								directoryPath,
								analyzerArgs,
								$"analyzer diagnostics (pass {pass + 1})",
								ref passFailed,
								ref passOutput,
								passErrors,
								passWarnings);

							// Detect changes by comparing file content hashes before
							// and after the pass. If nothing changed, the rules have
							// converged and we can stop.
							var currentHash = ComputeFilesHash(targetFilePaths);
							previousPassHadChanges = currentHash != previousHash;
							previousHash = currentHash;

							anyFailed |= passFailed;
							allOutput += passOutput + "\n";
							result.Errors.AddRange(passErrors);
							result.Warnings.AddRange(passWarnings);

							pass++;

							Report(passBase + 0.6f / maxPasses);
						}

						// Loop breaker: if we hit max passes and still had changes, report error
						if (pass >= maxPasses && previousPassHadChanges)
						{
							logger
								.Prepare(GetType(), ESeverity.ERROR)
								.LogError($"Linter reached maximum pass limit ({maxPasses}) without converging. " +
									"This may indicate a formatting loop. Please review the files above.");

							result.Errors.Add(
								$"Linter did not converge after {maxPasses} passes. " +
								"Possible infinite formatting loop detected.");
						}
						else if (pass > 1)
						{
							logger
								.Prepare(GetType(), ESeverity.INFO)
								.Log($"Linter converged after {pass} passes.");
						}
					}
				}

				result.Output = allOutput;

				Report(0.9f);

				if (!anyFailed)
				{
					result.Success = true;
					result.FormattedFiles.AddRange(fileNames.Select(f => Path.Combine(directoryPath, f)));

					logger
						.Prepare(
							GetType(),
							ESeverity.VERBOSE)
						.Log($"Successfully formatted {fileNames.Count} files");
				}
				else
				{
					result.Success = false;

					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError($"Format completed with errors (see error list above)");
				}

				Cleanup(
					directoryPath,
					tempFilesToCleanup);
			}
			catch (Exception ex)
			{
				result.Success = false;
				result.Errors.Add($"Failed to run dotnet format: {ex.Message}");

				Cleanup(
					directoryPath,
					tempFilesToCleanup);
			}

			return result;
		}

		/// <summary>
		/// Runs a process with async stream reading to avoid deadlocks.
		/// Returns (stdout, stderr, exitCode).
		/// </summary>
		private static (string output, string error, int exitCode) RunProcessAndGetOutput(
			string fileName,
			string arguments,
			string workingDirectory)
		{
			var process = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = fileName,
					Arguments = arguments,
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					CreateNoWindow = true,
					WorkingDirectory = workingDirectory ?? string.Empty
				}
			};

			var outputBuilder = new StringBuilder();
			var errorBuilder = new StringBuilder();

			process.OutputDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					outputBuilder.AppendLine(e.Data);
				}
			};

			process.ErrorDataReceived += (sender, e) =>
			{
				if (e.Data != null)
				{
					errorBuilder.AppendLine(e.Data);
				}
			};

			try
			{
				process.Start();
				process.BeginOutputReadLine();
				process.BeginErrorReadLine();
				process.WaitForExit();

				return (outputBuilder.ToString(), errorBuilder.ToString(), process.ExitCode);
			}
			catch
			{
				return (string.Empty, "Failed to start process", -1);
			}
		}

		private void RunDotnetCommand(
			string workingDirectory,
			string arguments,
			string stepDescription,
			ref bool anyFailed,
			ref string allOutput,
			List<string> errors,
			List<string> warnings)
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"Executing {stepDescription}: dotnet {arguments}");

			var (output, error, exitCode) = RunProcessAndGetOutput(
				"dotnet",
				arguments,
				workingDirectory);

			logger
				.Prepare(
					GetType(),
					ESeverity.VERBOSE)
				.Log($"{stepDescription} completed with exit code: {exitCode}");

			if (!string.IsNullOrEmpty(output))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.VERBOSE)
					.Log($"Output: {output}");
			}

			if (!string.IsNullOrEmpty(error))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning($"Error stream: {error}");
			}

			allOutput += output + "\n";

			ParseDiagnostics(output, errors, warnings);
			ParseDiagnostics(error, errors, warnings);

			if (exitCode != 0)
			{
				anyFailed = true;
			}
		}

		/// <summary>
		/// Computes a combined content hash of the given files. Used by
		/// UntilClean mode to detect whether a formatting pass actually
		/// changed any file content.
		///
		/// We hash file content (not timestamps) so that a pass which
		/// rewrites a file with identical bytes is correctly treated as
		/// "no change", allowing the convergence loop to terminate. Files
		/// that are missing are treated as empty so that creation/deletion
		/// is still reflected in the hash.
		/// </summary>
		private static string ComputeFilesHash(
			IEnumerable<string> filePaths)
		{
			using (var sha = System.Security.Cryptography.SHA256.Create())
			{
				var combined = new StringBuilder();

				foreach (var filePath in filePaths.OrderBy(p => p, StringComparer.Ordinal))
				{
					combined.Append(filePath);
					combined.Append('\0');

					if (File.Exists(filePath))
					{
						try
						{
							var bytes = File.ReadAllBytes(filePath);
							var hash = sha.ComputeHash(bytes);
							combined.Append(Convert.ToBase64String(hash));
						}
						catch
						{
							// If we cannot read a file, treat it as unknown
							// content so the pass is considered "changed" and
							// the loop errs on the side of running again.
							combined.Append(Guid.NewGuid().ToString("N"));
						}
					}
					else
					{
						combined.Append("<missing>");
					}

					combined.Append('\n');
				}

				return combined.ToString();
			}
		}

		private static void ParseDiagnostics(
			string text,
			List<string> errors,
			List<string> warnings)
		{
			if (string.IsNullOrEmpty(text))
			{
				return;
			}

			foreach (var line in text.Split('\n'))
			{
				var trimmed = line.Trim();

				if (trimmed.Length == 0)
				{
					continue;
				}

				// MSBuild diagnostic format:
				//   path/file.cs(line,col): error RULEID: message [project]
				//   path/file.cs(line,col): warning RULEID: message [project]
				int colonIndex = trimmed.IndexOf(':');

				if (colonIndex < 0)
				{
					continue;
				}

				string afterColon = trimmed.Substring(colonIndex + 1).TrimStart();
				
				if (afterColon.StartsWith("error "))
				{
					errors.Add(trimmed);
				}
				else if (afterColon.StartsWith("warning "))
				{
					warnings.Add(trimmed);
				}
			}
		}
	}
}
