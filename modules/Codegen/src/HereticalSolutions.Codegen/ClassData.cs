using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HereticalSolutions.Codegen
{
	// Data class to hold class information
	public class ClassData
	{
		public ClassDeclarationSyntax ClassDeclaration { get; set; }

		public INamedTypeSymbol ClassSymbol { get; set; }

		public AttributeData Attribute { get; set; }

		public int AttributeIndex { get; set; }
	}
}
