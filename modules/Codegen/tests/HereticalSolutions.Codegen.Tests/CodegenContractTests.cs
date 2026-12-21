using System;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace HereticalSolutions.Codegen.Tests
{
	[TestFixture]
	public class CodegenContractTests
	{
		[Test]
		public void ICodeGenerator_Surface_HasTheFiveContractMethods()
		{
			var methods = typeof(ICodeGenerator)
				.GetMethods()
				.ToList();

			Assert.AreEqual(5, methods.Count);

			var generateFromTemplate = methods.Single(m => m.Name == "GenerateFromTemplate");
			Assert.AreEqual(typeof(CodegenResult), generateFromTemplate.ReturnType);
			Assert.AreEqual(
				new[] { typeof(string), typeof(string), typeof(object), typeof(CodegenSettings) },
				generateFromTemplate.GetParameters().Select(p => p.ParameterType).ToArray());
			Assert.IsTrue(generateFromTemplate.GetParameters()[3].IsOptional);

			var generateFromAttributedType = methods.Single(m => m.Name == "GenerateFromAttributedType");
			Assert.AreEqual(typeof(CodegenResult), generateFromAttributedType.ReturnType);
			Assert.AreEqual(
				new[] { typeof(Type), typeof(CodegenSettings) },
				generateFromAttributedType.GetParameters().Select(p => p.ParameterType).ToArray());
			Assert.IsTrue(generateFromAttributedType.GetParameters()[1].IsOptional);

			var generateBatch = methods.Single(m => m.Name == "GenerateBatch");
			Assert.AreEqual(typeof(CodegenResult), generateBatch.ReturnType);
			Assert.AreEqual(
				new[] { typeof(System.Collections.Generic.IEnumerable<Type>), typeof(CodegenSettings) },
				generateBatch.GetParameters().Select(p => p.ParameterType).ToArray());
			Assert.IsTrue(generateBatch.GetParameters()[1].IsOptional);

			var addHelperTemplate = methods.Single(m => m.Name == "AddHelperTemplate");
			Assert.AreEqual(typeof(void), addHelperTemplate.ReturnType);
			Assert.AreEqual(
				new[] { typeof(string), typeof(string) },
				addHelperTemplate.GetParameters().Select(p => p.ParameterType).ToArray());

			var addDependency = methods.Single(m => m.Name == "AddDependency");
			Assert.AreEqual(typeof(void), addDependency.ReturnType);
			Assert.AreEqual(
				new[] { typeof(string), typeof(string) },
				addDependency.GetParameters().Select(p => p.ParameterType).ToArray());
		}

		[Test]
		public void ScribanCodeGenerator_ImplementsICodeGenerator_WithLoggerConstructor()
		{
			Assert.IsTrue(typeof(ICodeGenerator).IsAssignableFrom(typeof(ScribanCodeGenerator)));

			var constructor = typeof(ScribanCodeGenerator)
				.GetConstructors()
				.Single();

			var parameters = constructor.GetParameters();

			Assert.AreEqual(1, parameters.Length);
			Assert.AreEqual(typeof(HereticalSolutions.Logging.ILogger), parameters[0].ParameterType);
			Assert.AreEqual("logger", parameters[0].Name);
		}

		[Test]
		public void GenerateFromTemplateAttribute_UsageAndDefaults_MatchSourceContract()
		{
			var usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(
				typeof(GenerateFromTemplateAttribute),
				typeof(AttributeUsageAttribute));

			Assert.IsNotNull(usage);
			Assert.AreEqual(AttributeTargets.Class, usage.ValidOn);
			Assert.IsTrue(usage.AllowMultiple);

			var attribute = new GenerateFromTemplateAttribute();

			Assert.AreEqual(string.Empty, attribute.Path);
			Assert.IsNull(attribute.Parts);
			Assert.IsNull(attribute.HelperTemplates);
		}

		[Test]
		public void CodegenDataAttribute_UsageAndDefaults_MatchSourceContract()
		{
			var usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(
				typeof(CodegenDataAttribute),
				typeof(AttributeUsageAttribute));

			Assert.IsNotNull(usage);
			Assert.AreEqual(AttributeTargets.Class, usage.ValidOn);
			Assert.IsTrue(usage.AllowMultiple);

			var attribute = new CodegenDataAttribute();

			Assert.IsNull(attribute.Key);
			Assert.IsNull(attribute.Value);
		}

		[Test]
		public void TemplateBasedSourceGenerator_ImplementsIncrementalGenerator_WithGeneratorAttribute()
		{
			Assert.IsTrue(typeof(IIncrementalGenerator).IsAssignableFrom(typeof(TemplateBasedSourceGenerator)));

			var generatorAttribute = Attribute.GetCustomAttribute(
				typeof(TemplateBasedSourceGenerator),
				typeof(GeneratorAttribute));

			Assert.IsNotNull(generatorAttribute);

			var initialize = typeof(TemplateBasedSourceGenerator)
				.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance);

			Assert.IsNotNull(initialize);
			Assert.AreEqual(typeof(void), initialize.ReturnType);

			var parameters = initialize.GetParameters();

			Assert.AreEqual(1, parameters.Length);
			Assert.AreEqual(typeof(IncrementalGeneratorInitializationContext), parameters[0].ParameterType);
		}

		[Test]
		public void ClassData_CarrierProperties_MatchSourceContract()
		{
			var type = typeof(ClassData);

			Assert.AreEqual(typeof(ClassDeclarationSyntax), type.GetProperty("ClassDeclaration").PropertyType);
			Assert.AreEqual(typeof(INamedTypeSymbol), type.GetProperty("ClassSymbol").PropertyType);
			Assert.AreEqual(typeof(AttributeData), type.GetProperty("Attribute").PropertyType);
			Assert.AreEqual(typeof(int), type.GetProperty("AttributeIndex").PropertyType);
		}
	}
}