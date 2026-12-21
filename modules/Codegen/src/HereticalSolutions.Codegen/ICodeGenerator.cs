using System;
using System.Collections.Generic;

namespace HereticalSolutions.Codegen
{
	public interface ICodeGenerator
	{
		CodegenResult GenerateFromTemplate(
			string scribanFilePath,
			string outputDirectory,
			object templateData,
			CodegenSettings settings = null);

		CodegenResult GenerateFromAttributedType(
			Type type,
			CodegenSettings settings = null);

		CodegenResult GenerateBatch(
			IEnumerable<Type> types,
			CodegenSettings settings = null);

		void AddHelperTemplate(
			string name,
			string templatePath);

		void AddDependency(
			string generatedFilePath,
			string dependencyPath);
	}
}
