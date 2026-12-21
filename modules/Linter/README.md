# Linter Module

**Namespace:** `HereticalSolutions.Linter`

## Overview

Engine-independent linting and formatting module that formats C# files by
driving the `dotnet format` CLI with EditorConfig and StyleCop.Analyzers
rulesets. Designed to be reusable across the framework: point it at source
files or generated files, diagnose or fix, and it manages the temporary
project, rulesets, and cleanup itself.

## Features

- **Two modes:**
  - `Diagnose`: report formatting issues without modifying files
  - `Fix`: automatically format files to match the rules
- **Async variants** with optional `IProgress<float>` reporting
- **Two pass strategies** (`ELinterPassMode`): a fixed number of passes, or
  passes until the file content converges (hash-based loop detection with a
  maximum-pass breaker)
- **Ruleset management:** copy `.editorconfig` and `stylecop.ruleset` templates
  into the lint target, with optional custom template directories
- **Optional custom analyzer assemblies:** compile a custom rules source
  directory into a Roslyn analyzer DLL and load it into the temporary project
- **Clean execution:** automatically removes the temporary `.csproj`, copied
  rulesets, analyzer DLLs, and `bin`/`obj` output

## Quick Start

```csharp
using HereticalSolutions.Linter;
using HereticalSolutions.Logging;

// Any ILogger implementation; the linter logs progress and diagnostics
// through it.
ILogger logger = ...;

var linter = new DotnetLinter(logger, templateDirectory: "./Templates");

if (!linter.IsAvailable())
{
    Console.WriteLine("dotnet CLI not found!");
    return;
}

var files = new[] { "MyClass.cs", "AnotherClass.cs" };
var result = linter.Fix(files);

if (result.Success)
{
    Console.WriteLine($"Formatted {result.FormattedFiles.Count} files");
}
else
{
    foreach (var error in result.Errors)
        Console.WriteLine($"Error: {error}");
}
```

## Usage

### Basic Formatting

```csharp
var linter = new DotnetLinter(logger, templateDirectory);
var files = Directory.GetFiles("./Generated", "*.cs");

var result = linter.Fix(files);
```

### Diagnose Only

```csharp
var result = linter.Diagnose(files);

if (!result.Success)
{
    Console.WriteLine("Files need formatting:");
    foreach (var warning in result.Warnings)
        Console.WriteLine($"  {warning}");
}
```

### Async With Progress

```csharp
var progress = new Progress<float>(percent => Console.WriteLine($"{percent:P0}"));
var result = await linter.FixAsync(files, progress);
```

### Custom Rulesets

```csharp
var settings = new LinterSettings
{
    CustomRulesetDirectory = "./MyRules",
    Severity = "warning",
    TargetFramework = "netstandard2.1"
};

linter.PrepareDirectory("./GeneratedCode", settings);
var result = linter.Fix(files);
```

### Manual Cleanup

```csharp
// Cleanup is automatic, but can be called manually
linter.Cleanup("./GeneratedCode", tempFilesToCleanup);
```

## Settings

```csharp
public class LinterSettings
{
    // Auto-cleanup bin/obj folders (default: true)
    public bool AutoCleanup { get; set; } = true;

    // Custom ruleset directory (null = use the linter's template directory)
    public string CustomRulesetDirectory { get; set; }

    // Include generated files (default: true)
    public bool IncludeGenerated { get; set; } = true;

    // Severity level: "info", "warning", "error"
    public string Severity { get; set; } = "info";

    // Target framework for the temporary project
    public string TargetFramework { get; set; } = "netstandard2.1";
}
```

## Template Files

The default ruleset templates are a `.editorconfig` and a `stylecop.ruleset`.
As of the 2026-12-17 owner-directed remediation they are **embedded in the
`HereticalSolutions.Linter` assembly**, so the linter always has working defaults:
when no template directory is supplied, `CopyRulesets` materializes the embedded
templates into the target directory (no `DirectoryNotFoundException`, no on-disk
template directory required).

To tweak the rules with your own copies, supply an explicit override directory:

- pass `templateDirectory` to the `DotnetLinter` constructor, or
- set `LinterSettings.CustomRulesetDirectory` and call `PrepareDirectory`, or
- pass a custom directory per call via `CopyRulesets`' third parameter.

An explicit directory that does not exist still throws `DirectoryNotFoundException`
(you asked for a specific directory); only the *default* (no directory) path uses
the embedded templates.

To use custom rules:

1. Create your own `.editorconfig` and `stylecop.ruleset`
2. Set `CustomRulesetDirectory` in the settings (or `templateDirectory` in the
   constructor)
3. Call `PrepareDirectory()` to copy the rules into the target

## Custom Analyzers

Pass `customAnalyzerSourceDir` to the constructor to compile a directory of
custom Roslyn analyzer sources (`.cs` or `.cs.txt`) into a `netstandard2.0`
analyzer assembly, which is then loaded into the temporary lint project. The
compilation targets `Microsoft.CodeAnalysis.CSharp` and is cached for the
lifetime of the linter instance. A missing or failing custom analyzer source
directory is logged as an error and reported through `LinterResult.Errors`;
the standard rulesets are still applied.

## Requirements

- .NET SDK installed (`dotnet` CLI available — checked by `IsAvailable()`)
- NuGet access for `StyleCop.Analyzers` (auto-referenced by the temporary
  project at lint time)

## How It Works

1. Groups the input files by directory
2. Creates a temporary `.csproj` per directory (with the copied rulesets and
   any compiled custom analyzer DLL)
3. Restores packages, then runs `dotnet format` (style pass, then analyzer
   diagnostics; fix mode repeats analyzer passes until convergence or the
   fixed pass count is reached)
4. Parses MSBuild-style diagnostics from the output into
   `LinterResult.Errors`/`Warnings`
5. Cleans up the temporary project, copied rulesets, analyzer DLLs, and
   `bin`/`obj` automatically

## Troubleshooting

**"dotnet CLI not found"**

- Install the .NET SDK: https://dotnet.microsoft.com/download

**"Template directory not found"**

- Pass a valid `templateDirectory`, or create `<assembly directory>/Linter/Templates`

**"Formatting failed"**

- Check that the files are valid C#
- Verify the `.editorconfig` is present in the target
- Check the raw output in `LinterResult.Output`

**bin/obj folders remain**

- Ensure `AutoCleanup = true` in the settings
- Call `Cleanup()` manually if needed