using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using Scriban;
using Scriban.Runtime;

namespace HereticalSolutions.Codegen
{
	[Generator]
	public class TemplateBasedSourceGenerator
		: IIncrementalGenerator
	{
		public void Initialize(IncrementalGeneratorInitializationContext context)
		{
			var classDeclarations = context.SyntaxProvider
				.CreateSyntaxProvider(
					predicate: static (node, _) =>
						IsCandidateClass(node),
					transform: static (ctx, _) =>
						GetSemanticTargetsForGeneration(ctx))
				.SelectMany(static (items, _) =>
					items);

			context.RegisterSourceOutput(
				classDeclarations,
				static (spc, classData) =>
					Execute(
						spc,
						classData));
		}

		private static bool IsCandidateClass(SyntaxNode node)
		{
			return node is ClassDeclarationSyntax classDecl
				&& classDecl
					.Modifiers
					.Any(m =>
						m.Text == "partial")
				&& classDecl
					.AttributeLists
					.Count > 0;
		}

		private static IEnumerable<ClassData> GetSemanticTargetsForGeneration(GeneratorSyntaxContext context)
		{
			var classDecl = (ClassDeclarationSyntax)context.Node;

			var symbol = context
				.SemanticModel
				.GetDeclaredSymbol(classDecl);

			if (symbol is not INamedTypeSymbol classSymbol)
			{
				yield break;
			}

			var attributes = classSymbol
				.GetAttributes()
				.Where(ad =>
					ad.AttributeClass?.Name == "GenerateFromTemplateAttribute")
				.ToList();

			if (attributes.Count == 0)
			{
				yield break;
			}

			for (int i = 0; i < attributes.Count; i++)
			{
				yield return new ClassData
				{
					ClassDeclaration = classDecl,
					ClassSymbol = classSymbol,
					Attribute = attributes[i],
					AttributeIndex = i,
				};
			}
		}

		private static void Execute(
			SourceProductionContext context,
			ClassData classData)
		{
			try
			{
				ProcessClass(
					context,
					classData);
			}
			catch (Exception ex)
			{
				ReportError(
					context,
					classData.ClassDeclaration,
					"TGEN001",
					"Template Generation Error",
					$"Failed to generate code: {ex.Message}");
			}
		}

		private static void ProcessClass(
			SourceProductionContext context,
			ClassData classData)
		{
			var classDecl = classData.ClassDeclaration;

			var classSymbol = classData.ClassSymbol;

			var attribute = classData.Attribute;

			var attributeIndex = classData.AttributeIndex;

			var sourceFilePath = classDecl
				.SyntaxTree
				.FilePath;

			if (string.IsNullOrEmpty(sourceFilePath))
			{
				ReportError(
					context,
					classDecl,
					"TGEN004",
					"Source Path Error",
					"Unable to determine source file path");

				return;
			}

			var sourceDirectory = Path.GetDirectoryName(sourceFilePath);

			var className = classSymbol.Name;

			var templateRelativePath = GetAttributeValue<string>(
				attribute,
				"Path");

			string templatePath;

			if (!string.IsNullOrEmpty(templateRelativePath))
			{
				var normalizedPath = templateRelativePath.Replace(
					"/",
					Path
						.DirectorySeparatorChar
						.ToString());

				templatePath = Path.GetFullPath(Path.Combine(
					sourceDirectory,
					normalizedPath));
			}
			else
			{
				templatePath = Path.Combine(
					sourceDirectory,
					$"{className}.scriban");
			}

			if (!File.Exists(templatePath))
			{
				ReportWarning(
					context,
					classDecl,
					"TGEN002",
					"Template Not Found",
					$"Template file not found: {templatePath}");

				return;
			}

			var partsString = GetAttributeValue<string>(
				attribute,
				"Parts");

			var parts = string.IsNullOrEmpty(partsString)
				? new[] { string.Empty }
				: partsString
					.Split(',')
					.Select(v =>
						v.Trim())
					.ToArray();

			var metaFilePath = GenerationMetadata.GetMetaFilePath(sourceFilePath);

			var metadata = GenerationMetadata.Load(metaFilePath) ?? new GenerationMetadata
			{
				SourceHash = GenerationMetadata.ComputeFileHash(sourceFilePath),
			};

			foreach (var part in parts)
			{
				GenerateForPart(
					context,
					classDecl,
					classSymbol,
					attribute,
					attributeIndex,
					sourceFilePath,
					sourceDirectory,
					className,
					templatePath,
					part,
					metadata);
			}

			metadata.SourceHash = GenerationMetadata.ComputeFileHash(sourceFilePath);

			metadata.LastGenerated = DateTime.UtcNow;

			metadata.Save(metaFilePath);
		}

		private static void GenerateForPart(
			SourceProductionContext context,
			ClassDeclarationSyntax classDecl,
			INamedTypeSymbol classSymbol,
			AttributeData attribute,
			int attributeIndex,
			string sourceFilePath,
			string sourceDirectory,
			string className,
			string templatePath,
			string part,
			GenerationMetadata metadata)
		{
			var outputFileName = string.IsNullOrEmpty(part)
				? $"{className}.g.cs"
				: $"{className}.g.{part}.cs";

			var outputPath = Path.Combine(
				sourceDirectory,
				outputFileName);

			if (metadata != null)
			{
				if (!metadata.NeedsRegenerationForFile(
					sourceFilePath,
					templatePath,
					outputPath,
					part,
					attributeIndex))
				{
					if (File.Exists(outputPath))
					{
						var existingCode = File.ReadAllText(outputPath);

						context.AddSource(
							outputFileName,
							SourceText.From(
								existingCode,
								Encoding.UTF8));
					}

					return;
				}
			}

			if (File.Exists(outputPath))
			{
				File.Delete(outputPath);
			}

			var templateData = BuildTemplateData(
				classSymbol,
				attribute,
				Path.GetFileName(templatePath),
				part);

			var templateText = File.ReadAllText(templatePath);

			var templateContext = new TemplateContext();

			var scriptObject = new ScriptObject();

			scriptObject.Import(templateData);

			templateContext.PushGlobal(scriptObject);

			// Build search paths: source directory + Codegen/Templates
			var searchPaths = new List<string> { sourceDirectory };

			// Find project root and add Codegen/Templates
			var projectRoot = FindProjectRoot(sourceDirectory);

			if (!string.IsNullOrEmpty(projectRoot))
			{
				var codegenTemplatesPath = Path.Combine(
					projectRoot,
					"Scripts",
					"Framework",
					"Codegen",
					"Templates");

				if (Directory.Exists(codegenTemplatesPath))
				{
					searchPaths.Add(codegenTemplatesPath);
				}
			}

			templateContext.TemplateLoader = new MultiPathTemplateLoader(searchPaths);

			var template = Template.Parse(
				templateText,
				templatePath);

			if (template.HasErrors)
			{
				var errors = string.Join(
					", ",
					template
						.Messages
						.Select(m =>
							m.Message));

				ReportError(
					context,
					classDecl,
					"TGEN003",
					"Template Parse Error",
					$"Template parsing failed: {errors}");

				return;
			}

			var generatedCode = template.Render(templateContext);

			File.WriteAllText(
				outputPath,
				generatedCode,
				Encoding.UTF8);

			metadata.UpdateGeneratedFile(
				templatePath,
				outputPath,
				part,
				attributeIndex);

			context.AddSource(
				outputFileName,
				SourceText.From(
					generatedCode,
					Encoding.UTF8));
		}

		private static object BuildTemplateData(
			INamedTypeSymbol classSymbol,
			AttributeData attribute,
			string templateName,
			string part)
		{
			var data = new Dictionary<string, object>
			{
				["namespace"] = classSymbol
					.ContainingNamespace
					.ToDisplayString(),
				["class_name"] = classSymbol.Name,
				["template_name"] = templateName,
				["variants"] = new[] { part },
			};

			var codegenDataAttrs = classSymbol.GetAttributes()
				.Where(ad =>
					ad.AttributeClass?.Name == "CodegenDataAttribute");

			foreach (var attr in codegenDataAttrs)
			{
				var key = GetAttributeValue<string>(
					attr,
					"Key");

				var value = GetAttributeValue<object>(
					attr,
					"Value");

				if (key != null
					&& value != null)
				{
					data[key] = value;
				}
			}

			return data;
		}

		private static T GetAttributeValue<T>(
			AttributeData attribute,
			string propertyName)
		{
			var namedArg = attribute.NamedArguments
				.FirstOrDefault(kvp =>
					kvp.Key == propertyName);

			if (namedArg.Key != null)
			{
				var typedConstant = namedArg.Value;

				if (typedConstant.Kind == TypedConstantKind.Array)
				{
					var values = typedConstant.Values
						.Select(v =>
							v.Value?.ToString())
						.Where(v =>
							v != null)
						.ToArray();

					return (T)(object)values;
				}

				return (T)typedConstant.Value;
			}

			return default;
		}

		private static void ReportError(
			SourceProductionContext context,
			ClassDeclarationSyntax classDecl,
			string id,
			string title,
			string message)
		{
			context.ReportDiagnostic(
				Diagnostic.Create(
					new DiagnosticDescriptor(
						id,
						title,
						message,
						"CodeGeneration",
						DiagnosticSeverity.Error,
						true),
					classDecl.GetLocation()));
		}

		private static void ReportWarning(
			SourceProductionContext context,
			ClassDeclarationSyntax classDecl,
			string id,
			string title,
			string message)
		{
			context.ReportDiagnostic(
				Diagnostic.Create(
					new DiagnosticDescriptor(
						id,
						title,
						message,
						"CodeGeneration",
						DiagnosticSeverity.Warning,
						true),
					classDecl.GetLocation()));
		}

		private static string FindProjectRoot(string directory)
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

		private class MultiPathTemplateLoader
			: Scriban.Runtime.ITemplateLoader
		{
			private readonly List<string> searchPaths;

			public MultiPathTemplateLoader(List<string> searchPaths)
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
