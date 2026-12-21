using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Antlr4.Runtime;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Lang
{
	/// <summary>
	/// DiligentLang source → DiligentProgram. Single pass: parse with ANTLR,
	/// then walk the parse tree emitting typed bytecode (slot-allocated,
	/// manifest-checked). Errors carry line/column and did-you-mean hints.
	/// </summary>
	public sealed class DiligentLangCompiler
	{
		private readonly DiligentEnvironmentManifest manifest;

		private readonly int hostEventCount;

		public DiligentLangCompiler(DiligentEnvironmentManifest manifest = null)
		{
			this.manifest = manifest ?? new DiligentEnvironmentManifest();

			this.hostEventCount = this.manifest.Events.Count;
		}

		public DiligentCompilationResult Compile(string source, string programName = "script")
		{
			var errors = new List<DiligentCompileError>();

			var parseTree = Parse(source, errors);

			if (parseTree == null)
				return Fail(errors);

			var emitter = new DiligentLangEmitter(programName, manifest, hostEventCount, errors);

			try
			{
				emitter.EmitProgram(parseTree);
			}
			catch (DiligentCompileException exception)
			{
				errors.Add(exception.Error);
			}
			catch (Exception exception)
			{
				errors.Add(new DiligentCompileError(
					$"INTERNAL COMPILER ERROR: {exception.Message}", 0, 0));
			}

			if (errors.Count > 0)
				return Fail(errors);

			var program = emitter.Builder.Build();

			return new DiligentCompilationResult
			{
				Success = true,
				Program = program,
				Errors = new DiligentCompileError[0],
				Listing = Bytecode.DiligentDisassembler.Disassemble(program)
			};
		}

		/// <summary>Compile a single expression/statement for the REPL.</summary>
		public DiligentCompilationResult CompileExpression(string line, string programName = "repl")
		{
			// Wrap: evaluate the expression into slot 0 so the machine's
			// ExitCode carries it.
			string wrapped = $"local __repl_result = ({line})\nreturn __repl_result";

			return Compile(wrapped, programName);
		}

		private static DiligentCompilationResult Fail(List<DiligentCompileError> errors)
		{
			return new DiligentCompilationResult
			{
				Success = false,
				Errors = errors.ToArray()
			};
		}

		private static DiligentLangParser.ProgramContext Parse(
			string source,
			List<DiligentCompileError> errors)
		{
			var inputStream = new AntlrInputStream(source);

			var lexer = new DiligentLangLexer(inputStream);

			var errorListener = new DiligentLangErrorListener(errors);

			lexer.RemoveErrorListeners();
			lexer.AddErrorListener(errorListener);

			var tokenStream = new CommonTokenStream(lexer);

			var parser = new DiligentLangParser(tokenStream);

			parser.RemoveErrorListeners();
			parser.AddErrorListener(errorListener);

			var tree = parser.program();

			return errors.Count > 0 ? null : tree;
		}

		private sealed class DiligentLangErrorListener
			: Antlr4.Runtime.IAntlrErrorListener<int>,
			Antlr4.Runtime.IAntlrErrorListener<Antlr4.Runtime.IToken>
		{
			private readonly List<DiligentCompileError> errors;

			public DiligentLangErrorListener(List<DiligentCompileError> errors)
			{
				this.errors = errors;
			}

			public void SyntaxError(
				System.IO.TextWriter output,
				IRecognizer recognizer,
				int offendingSymbol,
				int line,
				int charPositionInLine,
				string msg,
				RecognitionException e)
			{
				errors.Add(new DiligentCompileError(msg, line, charPositionInLine));
			}

			public void SyntaxError(
				System.IO.TextWriter output,
				IRecognizer recognizer,
				IToken offendingSymbol,
				int line,
				int charPositionInLine,
				string msg,
				RecognitionException e)
			{
				errors.Add(new DiligentCompileError(msg, line, charPositionInLine));
			}
		}
	}

	/// <summary>Internal: a single hard compile failure with a span.</summary>
	internal sealed class DiligentCompileException : Exception
	{
		public DiligentCompileException(DiligentCompileError error)
			: base(error.Message)
		{
			Error = error;
		}

		public DiligentCompileError Error { get; }
	}
}
