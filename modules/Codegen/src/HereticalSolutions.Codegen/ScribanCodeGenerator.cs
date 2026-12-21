using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HereticalSolutions.Linter;
using Scriban;
using Scriban.Runtime;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Codegen
{
	public class ScribanCodeGenerator
		: ICodeGenerator
	{
		private readonly Dictionary<string, string> helperTemplates = new Dictionary<string, string>();

		private readonly Dictionary<string, List<string>> dependencies = new Dictionary<string, List<string>>();

		private readonly ILogger logger;

		public ScribanCodeGenerator(
			ILogger logger)
		{
			this.logger = logger;
		}

		/// <inheritdoc/>
		public CodegenResult GenerateFromTemplate(
			string scribanFilePath,
			string outputDirectory,
			object templateData,
			CodegenSettings settings = null)
		{
			var result = new CodegenResult();

			if (!File.Exists(scribanFilePath))
			{
				result.Success = false;

				result
					.Errors
					.Add($"Template file not found: {scribanFilePath}");

				return result;
			}

			if (!Directory.Exists(outputDirectory))
			{
				try
				{
					Directory.CreateDirectory(outputDirectory);
				}
				catch (Exception ex)
				{
					result.Success = false;

					result
						.Errors
						.Add($"Failed to create output directory: {ex.Message}");

					return result;
				}
			}

			try
			{
				var templateText = File.ReadAllText(scribanFilePath);

				var templateContext = new TemplateContext();

				var scriptObject = new ScriptObject();

				if (templateData != null)
				{
					scriptObject.Import(templateData);
				}

				templateContext.PushGlobal(scriptObject);

				var searchPaths = new List<string>();

				if (settings?.TemplateSearchPaths != null)
				{
					searchPaths.AddRange(settings.TemplateSearchPaths);
				}

				if (!string.IsNullOrEmpty(settings?.GlobalTemplatesDirectory))
				{
					searchPaths.Add(settings.GlobalTemplatesDirectory);
				}

				templateContext.TemplateLoader = new MultiPathFileIncludeLoader(searchPaths);

				var template = Template.Parse(
					templateText,
					scribanFilePath);

				if (template.HasErrors)
				{
					result.Success = false;

					result
						.Errors
						.AddRange(template
							.Messages
							.Select(m =>
								m.Message));

					return result;
				}

				var generatedCode = template.Render(templateContext);

				var outputFileName = Path.GetFileNameWithoutExtension(scribanFilePath) + ".cs";

				var outputPath = Path.Combine(
					outputDirectory,
					outputFileName);

				File.WriteAllText(
					outputPath,
					generatedCode,
					Encoding.UTF8);

				result
					.GeneratedFiles
					.Add(outputPath);

				if (settings != null
					&& settings.RunLinter)
				{
					var linter = new DotnetLinter(
						logger: logger);

					if (linter.IsAvailable())
					{
						var linterResult = linter.Fix(new[] { outputPath });

						if (!linterResult.Success)
						{
							result
								.Warnings
								.AddRange(linterResult
									.Errors
									.Select(e =>
										$"Linter: {e}"));
						}
					}
					else
					{
						result
							.Warnings
							.Add("Linter requested but dotnet CLI not available");
					}
				}

				result.Success = true;
			}
			catch (Exception ex)
			{
				result.Success = false;

				result
					.Errors
					.Add($"Code generation failed: {ex.Message}");
			}

			return result;
		}

		/// <inheritdoc/>
		public CodegenResult GenerateFromAttributedType(
			Type type,
			CodegenSettings settings = null)
		{
			var result = new CodegenResult();

			var attributes = type.GetCustomAttributes(
				typeof(GenerateFromTemplateAttribute),
				false)
				.Cast<GenerateFromTemplateAttribute>()
				.ToList();

			if (attributes.Count == 0)
			{
				result.Success = false;

				result
					.Errors
					.Add($"Type {type.Name} has no GenerateFromTemplateAttribute");

				return result;
			}

			var assembly = type.Assembly;

			var sourceFile = FindSourceFile(type);

			if (string.IsNullOrEmpty(sourceFile))
			{
				result.Success = false;

				result
					.Errors
					.Add($"Could not find source file for type {type.Name}");

				return result;
			}

			var sourceDirectory = Path.GetDirectoryName(sourceFile);

			foreach (var attr in attributes)
			{
				var templatePath = GetTemplatePath(
					type,
					sourceDirectory,
					attr);

				if (!File.Exists(templatePath))
				{
					result
						.Errors
						.Add($"Template not found: {templatePath}");

					continue;
				}

				var parts = string.IsNullOrEmpty(attr.Parts)
					? new[] { string.Empty }
					: attr
						.Parts
						.Split(',')
						.Select(p =>
							p.Trim())
						.ToArray();

				foreach (var part in parts)
				{
					var templateData = BuildTemplateDataFromAttributes(
						type,
						part);

					var partResult = GenerateFromTemplate(
						templatePath,
						sourceDirectory,
						templateData,
						settings);

					result
						.GeneratedFiles
						.AddRange(partResult.GeneratedFiles);

					result
						.Errors
						.AddRange(partResult.Errors);

					result
						.Warnings
						.AddRange(partResult.Warnings);
				}
			}

			result.Success = result
				.Errors
				.Count == 0;

			return result;
		}

		/// <inheritdoc/>
		public CodegenResult GenerateBatch(
			IEnumerable<Type> types,
			CodegenSettings settings = null)
		{
			var result = new CodegenResult();

			foreach (var type in types)
			{
				var typeResult = GenerateFromAttributedType(
					type,
					settings);

				result
					.GeneratedFiles
					.AddRange(typeResult.GeneratedFiles);

				result
					.Errors
					.AddRange(typeResult.Errors);

				result
					.Warnings
					.AddRange(typeResult.Warnings);
			}

			result.Success = result
				.Errors
				.Count == 0;

			return result;
		}

		/// <inheritdoc/>
		public void AddHelperTemplate(
			string name,
			string templatePath)
		{
			helperTemplates[name] = templatePath;
		}

		/// <inheritdoc/>
		public void AddDependency(
			string generatedFilePath,
			string dependencyPath)
		{
			if (!dependencies.ContainsKey(generatedFilePath))
			{
				dependencies[generatedFilePath] = new List<string>();
			}

			dependencies[generatedFilePath]
				.Add(dependencyPath);
		}

		private string GetTemplatePath(
			Type type,
			string sourceDirectory,
			GenerateFromTemplateAttribute attr)
		{
			if (!string.IsNullOrEmpty(attr.Path))
			{
				var normalizedPath = attr
					.Path
					.Replace(
						"/",
						Path
							.DirectorySeparatorChar
							.ToString());

				return Path.GetFullPath(Path.Combine(
					sourceDirectory,
					normalizedPath));
			}

			return Path.Combine(
				sourceDirectory,
				$"{type.Name}.scriban");
		}

		private object BuildTemplateDataFromAttributes(
			Type type,
			string part)
		{
			var data = new Dictionary<string, object>
			{
				["namespace"] = type.Namespace,
				["class_name"] = type.Name,
				["variants"] = new[] { part },
			};

			var codegenDataAttrs = type.GetCustomAttributes(
				typeof(CodegenDataAttribute),
				false)
				.Cast<CodegenDataAttribute>();

			foreach (var attr in codegenDataAttrs)
			{
				if (!string.IsNullOrEmpty(attr.Key)
					&& attr.Value != null)
				{
					data[attr.Key] = attr.Value;
				}
			}

			return data;
		}

		private string FindSourceFile(Type type)
		{
			var assemblyLocation = type
				.Assembly
				.Location;

			if (string.IsNullOrEmpty(assemblyLocation))
			{
				return null;
			}

			var assemblyDir = Path.GetDirectoryName(assemblyLocation);

			var projectRoot = FindProjectRoot(assemblyDir);

			if (string.IsNullOrEmpty(projectRoot))
			{
				return null;
			}

			var possibleFiles = Directory.GetFiles(
				projectRoot,
				"*.cs",
				SearchOption.AllDirectories)
				.Where(f =>
					!f.Contains(".g."));

			foreach (var file in possibleFiles)
			{
				var content = File.ReadAllText(file);

				if (content.Contains($"class {type.Name}")
					|| content.Contains($"partial class {type.Name}"))
				{
					return file;
				}
			}

			return null;
		}

		private string FindProjectRoot(string directory)
		{
			var current = directory;

			while (!string.IsNullOrEmpty(current))
			{
				if (Directory.Exists(Path.Combine(
					current,
					"Assets")))
				{
					return Path.Combine(
						current,
						"Assets");
				}

				var parent = Directory.GetParent(current);

				current = parent?.FullName;
			}

			return null;
		}

		private class MultiPathFileIncludeLoader
			: Scriban.Runtime.ITemplateLoader
		{
			private readonly List<string> searchPaths;

			public MultiPathFileIncludeLoader(List<string> searchPaths)
			{
				this.searchPaths = searchPaths ?? new List<string>();
			}

			public string GetPath(
				TemplateContext context,
				Scriban.Parsing.SourceSpan callerSpan,
				string templateName)
			{
				foreach (var basePath in searchPaths)
				{
					var fullPath = Path.Combine(
						basePath,
						templateName);

					if (File.Exists(fullPath))
					{
						return fullPath;
					}
				}

				return templateName;
			}

			public string Load(
				TemplateContext context,
				Scriban.Parsing.SourceSpan callerSpan,
				string templatePath)
			{
				foreach (var basePath in searchPaths)
				{
					var fullPath = Path.Combine(
						basePath,
						templatePath);

					if (File.Exists(fullPath))
					{
						return File.ReadAllText(fullPath);
					}
				}

				throw new FileNotFoundException($"Included template not found: {templatePath}");
			}

			public System.Threading.Tasks.ValueTask<string> LoadAsync(
				TemplateContext context,
				Scriban.Parsing.SourceSpan callerSpan,
				string templatePath)
			{
				return new System.Threading.Tasks.ValueTask<string>(Load(
					context,
					callerSpan,
					templatePath));
			}
		}
	}
}
