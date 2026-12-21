using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace HereticalSolutions.Profiling.DeepProfiling.Generator
{
	/// <summary>
	/// Roslyn source generator that auto-instruments methods marked with
	/// <c>[DeepProfile]</c> by wrapping them in a profiling scope at compile time.
	/// </summary>
	/// <remarks>
	/// <para>
	/// C# has no way to rewrite an existing method body from a source generator,
	/// so instrumentation is expressed with <b>partial methods</b> (C# 9). You
	/// declare the method yourself as <c>partial</c>, and the generator emits the
	/// implementation that opens a profiling scope, calls the body you wrote in a
	/// paired <c>...Body</c> partial, and closes the scope:
	/// </para>
	/// <code>
	/// [DeepProfile(Category = "Physics")]
	/// public partial class PhysicsEngine
	/// {
	///     public partial void Simulate(float dt);
	///
	///     // The generator emits this for you; write the body in _Body.
	///     // partial void Simulate_Body(float dt) { ... }
	/// }
	/// </code>
	/// <para>
	/// For a whole class, annotate the class and declare each method you want
	/// instrumented as <c>partial</c>; the generator emits wrappers for all of
	/// them. Methods marked <c>[DeepProfileExclude]</c> are skipped.
	/// </para>
	/// <para>
	/// Because everything happens at compile time this is AOT-safe, works under
	/// both Mono and IL2CPP, and costs nothing when no method is marked.
	/// </para>
	/// </remarks>
	[Generator]
	public class DeepProfileGenerator
		: ISourceGenerator
	{
		private const string DeepProfileAttributeName = "DeepProfile";
		private const string DeepProfileExcludeAttributeName = "DeepProfileExclude";

		private static readonly DiagnosticDescriptor NotPartial = new DiagnosticDescriptor(
			id: "DPROF001",
			title: "DeepProfile target must be partial",
			messageFormat: "'{0}.{1}' is marked [DeepProfile] but is not declared 'partial'; it cannot be instrumented",
			category: "HereticalSolutions.Profiling.DeepProfiling",
			defaultSeverity: DiagnosticSeverity.Warning,
			isEnabledByDefault: true);

		private static readonly DiagnosticDescriptor NotClassPartial = new DiagnosticDescriptor(
			id: "DPROF002",
			title: "DeepProfile class must be partial",
			messageFormat: "'{0}' is marked [DeepProfile] but is not declared 'partial'; no methods were instrumented",
			category: "HereticalSolutions.Profiling.DeepProfiling",
			defaultSeverity: DiagnosticSeverity.Warning,
			isEnabledByDefault: true);

		/// <inheritdoc/>
		public void Initialize(
			GeneratorInitializationContext context)
		{
			context.RegisterForSyntaxNotifications(
				() => new SyntaxReceiver());
		}

		/// <inheritdoc/>
		public void Execute(
			GeneratorExecutionContext context)
		{
			if (!(context.SyntaxReceiver is SyntaxReceiver receiver))
				return;

			// Group candidate methods by their containing type so we can emit one
			// partial class per type and avoid duplicate hint names.
			var byType = new Dictionary<INamedTypeSymbol, List<IMethodSymbol>>(
				SymbolEqualityComparer.Default);

			foreach (var methodDeclaration in receiver.CandidateMethods)
			{
				var model = context.Compilation.GetSemanticModel(
					methodDeclaration.SyntaxTree);

				if (!(model.GetDeclaredSymbol(methodDeclaration) is IMethodSymbol method))
					continue;

				// Class-level [DeepProfile] covers its methods without needing the
				// attribute on each one.
				bool classMarked = HasAttribute(method.ContainingType, DeepProfileAttributeName);
				bool methodMarked = HasAttribute(method, DeepProfileAttributeName);

				if (!classMarked && !methodMarked)
					continue;

				if (HasAttribute(method, DeepProfileExcludeAttributeName))
					continue;

				// We can only supply an implementation for a *declaration* of a
				// partial method. If the symbol already has an implementation
				// part, this is that implementation and must be skipped.
				if (method.PartialImplementationPart != null)
					continue;

				if (!method.IsPartialDefinition)
				{
					context.ReportDiagnostic(
						Diagnostic.Create(
							NotPartial,
							methodDeclaration.GetLocation(),
							method.ContainingType.Name,
							method.Name));

					continue;
				}

				if (!byType.TryGetValue(method.ContainingType, out var list))
				{
					list = new List<IMethodSymbol>();
					byType[method.ContainingType] = list;
				}

				list.Add(method);
			}

			foreach (var pair in byType)
			{
				// A wrapper is emitted as another part of the same type, so the
				// user's declaration must itself be partial.
				if (!IsPartial(pair.Key))
				{
					context.ReportDiagnostic(
						Diagnostic.Create(
							NotClassPartial,
							pair.Key.Locations.Length > 0
								? pair.Key.Locations[0]
								: Location.None,
							pair.Key.ToDisplayString()));

					continue;
				}

				string source = GenerateWrapperClass(pair.Key, pair.Value);

				if (string.IsNullOrEmpty(source))
					continue;

				string hintName = MakeHintName(pair.Key);

				context.AddSource(
					hintName,
					SourceText.From(source, Encoding.UTF8));
			}
		}

		private static bool IsPartial(
			INamedTypeSymbol type)
		{
			foreach (var reference in type.DeclaringSyntaxReferences)
			{
				if (reference.GetSyntax() is TypeDeclarationSyntax decl
					&& decl.Modifiers.Any(SyntaxKind.PartialKeyword))
				{
					return true;
				}
			}

			return false;
		}

		// -------------------------------------------------------------------
		// Generation
		// -------------------------------------------------------------------

		private static string GenerateWrapperClass(
			INamedTypeSymbol type,
			List<IMethodSymbol> methods)
		{
			var sb = new StringBuilder();

			bool classMarked = HasAttribute(type, DeepProfileAttributeName);

			sb.AppendLine("// <auto-generated />");
			sb.AppendLine("// Generated by HereticalSolutions.Profiling.DeepProfiling.Generator.");
			sb.AppendLine("#nullable enable");
			sb.AppendLine();

			string ns = type.ContainingNamespace?.IsGlobalNamespace == true
				? null
				: type.ContainingNamespace?.ToDisplayString();

			if (!string.IsNullOrEmpty(ns))
			{
				sb.AppendLine($"namespace {ns}");
				sb.AppendLine("{");
			}

			string indent = string.IsNullOrEmpty(ns) ? "" : "\t";

			sb.AppendLine($"{indent}partial class {type.Name}");
			sb.AppendLine($"{indent}{{");

			foreach (var method in methods)
			{
				string category = GetCategory(method, classMarked);

				EmitWrapper(sb, method, category, indent + "\t");
			}

			sb.AppendLine($"{indent}}}");

			if (!string.IsNullOrEmpty(ns))
				sb.AppendLine("}");

			return sb.ToString();
		}

		private static void EmitWrapper(
			StringBuilder sb,
			IMethodSymbol method,
			string category,
			string indent)
		{
			string markerName = $"{method.ContainingType.Name}.{method.Name}";
			string returnType = method.ReturnType.ToDisplayString();
			bool returnsVoid = method.ReturnsVoid;

			string typeParams = "";
			string typeArgs = "";

			if (method.TypeParameters.Length > 0)
			{
				var tp = new List<string>();
				var ta = new List<string>();

				foreach (var t in method.TypeParameters)
				{
					tp.Add(t.Name);
					ta.Add(t.Name);
				}

				typeParams = "<" + string.Join(", ", tp) + ">";
				typeArgs = "<" + string.Join(", ", ta) + ">";
			}

			string paramList = GetParameterList(method);
			string argList = GetArgumentList(method);

			sb.AppendLine();

			// IMPORTANT: the *declaration* the user wrote is partial and has no
			// body. The generator cannot add a body to it directly, so instead we
			// require the user's partial declaration to be the outer method and
			// the generator provides the implementing part. That means the
			// original signature here must match exactly (modifiers included).
			sb.Append(indent);
			sb.Append("public partial ");
			sb.Append(returnsVoid ? "void " : returnType + " ");
			sb.Append(method.Name);
			sb.Append(typeParams);
			sb.Append("(");
			sb.Append(paramList);
			sb.AppendLine(")");
			sb.AppendLine(indent + "{");

			// Scope open.
			sb.AppendLine(
				indent + "\tvar __deepProfileSession = global::HereticalSolutions.Profiling.DeepProfiling.DeepProfileRuntime.Session;");
			sb.AppendLine(indent + "\tif (__deepProfileSession != null && __deepProfileSession.IsEnabled)");
			sb.AppendLine(indent + "\t{");
			sb.AppendLine(
				indent + "\t\tusing (global::HereticalSolutions.Profiling.DeepProfiling.DeepProfileRuntime.BeginScope(" +
				SymbolDisplay.FormatLiteral(markerName, true) + ", " +
				SymbolDisplay.FormatLiteral(category, true) + "))");
			sb.AppendLine(indent + "\t\t{");

			// Body call.
			string call = $"{method.Name}_Body{typeArgs}({argList})";

			if (returnsVoid)
			{
				sb.AppendLine(indent + "\t\t\t" + call + ";");
				sb.AppendLine(indent + "\t\t}");
				sb.AppendLine(indent + "\t}");
			}
			else
			{
				sb.AppendLine(indent + "\t\t\treturn " + call + ";");
				sb.AppendLine(indent + "\t\t}");
				sb.AppendLine(indent + "\t}");
				sb.AppendLine();
				sb.AppendLine(indent + "\treturn " + call + ";");
			}

			sb.AppendLine(indent + "}");
		}

		// -------------------------------------------------------------------
		// Helpers
		// -------------------------------------------------------------------

		private static string MakeHintName(
			INamedTypeSymbol type)
		{
			string ns = type.ContainingNamespace?.IsGlobalNamespace == true
				? ""
				: type.ContainingNamespace?.ToDisplayString() ?? "";

			string raw = (string.IsNullOrEmpty(ns) ? type.Name : ns + "." + type.Name)
				+ ".DeepProfile.g.cs";

			return raw.Replace('<', '_').Replace('>', '_');
		}

		private static string GetCategory(
			IMethodSymbol method,
			bool classMarked)
		{
			string fromMethod = ReadCategoryArgument(method);

			if (!string.IsNullOrEmpty(fromMethod))
				return fromMethod;

			if (classMarked)
			{
				string fromClass = ReadCategoryArgument(method.ContainingType);

				if (!string.IsNullOrEmpty(fromClass))
					return fromClass;
			}

			return method.ContainingNamespace?.ToDisplayString() ?? "";
		}

		private static string ReadCategoryArgument(
			ISymbol symbol)
		{
			foreach (var attr in symbol.GetAttributes())
			{
				string name = attr.AttributeClass?.Name ?? "";

				if (name != DeepProfileAttributeName
					&& name != DeepProfileAttributeName + "Attribute")
				{
					continue;
				}

				foreach (var namedArg in attr.NamedArguments)
				{
					if (namedArg.Key == "Category"
						&& namedArg.Value.Value is string categoryValue)
					{
						return categoryValue;
					}
				}
			}

			return null;
		}

		private static bool HasAttribute(
			ISymbol symbol,
			string attributeName)
		{
			if (symbol == null)
				return false;

			foreach (var attr in symbol.GetAttributes())
			{
				string name = attr.AttributeClass?.Name ?? "";

				if (name == attributeName
					|| name == attributeName + "Attribute")
				{
					return true;
				}
			}

			return false;
		}

		private static string GetParameterList(
			IMethodSymbol method)
		{
			var parts = new List<string>();

			foreach (var param in method.Parameters)
			{
				string modifier = param.RefKind == RefKind.Ref ? "ref "
					: param.RefKind == RefKind.Out ? "out "
					: param.RefKind == RefKind.In ? "in "
					: "";

				parts.Add($"{modifier}{param.Type.ToDisplayString()} {param.Name}");
			}

			return string.Join(", ", parts);
		}

		private static string GetArgumentList(
			IMethodSymbol method)
		{
			var parts = new List<string>();

			foreach (var param in method.Parameters)
			{
				string modifier = param.RefKind == RefKind.Ref ? "ref "
					: param.RefKind == RefKind.Out ? "out "
					: param.RefKind == RefKind.In ? "in "
					: "";

				parts.Add($"{modifier}{param.Name}");
			}

			return string.Join(", ", parts);
		}

		/// <summary>
		/// Collects methods whose declaration mentions a DeepProfile attribute,
		/// plus classes annotated with [DeepProfile] (whose methods are then
		/// examined for the partial declaration).
		/// </summary>
		private class SyntaxReceiver
			: ISyntaxReceiver
		{
			public List<MethodDeclarationSyntax> CandidateMethods { get; } =
				new List<MethodDeclarationSyntax>();

			public List<ClassDeclarationSyntax> CandidateClasses { get; } =
				new List<ClassDeclarationSyntax>();

			public void OnVisitSyntaxNode(
				SyntaxNode syntaxNode)
			{
				if (syntaxNode is MethodDeclarationSyntax methodDecl)
				{
					if (methodDecl.Modifiers.Any(SyntaxKind.PartialKeyword)
						|| HasAnyAttribute(methodDecl.AttributeLists))
					{
						CandidateMethods.Add(methodDecl);
					}
				}
				else if (syntaxNode is ClassDeclarationSyntax classDecl
					&& HasAnyAttribute(classDecl.AttributeLists))
				{
					CandidateClasses.Add(classDecl);
				}
			}

			private static bool HasAnyAttribute(
				SyntaxList<AttributeListSyntax> attributeLists)
			{
				foreach (var list in attributeLists)
				{
					foreach (var attr in list.Attributes)
					{
						if (attr.Name.ToString().Contains(DeepProfileAttributeName))
							return true;
					}
				}

				return false;
			}
		}
	}
}
