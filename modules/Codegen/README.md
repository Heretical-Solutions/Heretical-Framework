# Codegen Module

**Namespace:** `HereticalSolutions.Codegen`

## Overview

Engine-independent Scriban-templated code-generation module. It renders
Scriban templates to C# source through `ScribanCodeGenerator` (attribute-driven
or direct template invocation, with multi-path include loading and optional
`dotnet format` lint integration via the Linter module), and ships
`TemplateBasedSourceGenerator`, a Roslyn incremental source generator that
renders `.scriban` templates to `.g.cs` files beside the attributed source
with `.gmeta` incremental-generation tracking.

## Features

- **Template rendering:** `ICodeGenerator`/`ScribanCodeGenerator` render a
  Scriban template with imported data to `<template>.cs` in the output
  directory; missing templates, template parse errors, and output-directory
  creation are handled with explicit `CodegenResult` outcomes.
- **Attribute-driven generation:** `GenerateFromTemplateAttribute` (template
  `Path`, comma-separated `Parts` variants, `HelperTemplates`) and
  `CodegenDataAttribute` (`Key`/`Value` template data) drive
  `GenerateFromAttributedType`/`GenerateBatch`.
- **Include resolution:** `{{ include "..." }}` resolves through
  `CodegenSettings.TemplateSearchPaths` and `GlobalTemplatesDirectory`
  (multi-path file loader), or through the public `FileIncludeLoader`.
- **Optional lint integration:** `CodegenSettings.RunLinter` routes the
  generated file through the landed `HereticalSolutions.Linter` `DotnetLinter`
  fix pipeline, mapping lint errors to `CodegenResult.Warnings`.
- **Incremental tracking:** `GenerationMetadata`/`GeneratedFileMetadata`
  persist per-source `.gmeta` files (SHA-256 source/template/generated hashes,
  variant, attribute index) so unchanged inputs skip regeneration.
- **Roslyn source generator:** `TemplateBasedSourceGenerator`
  (`IIncrementalGenerator`, `[Generator]`) matches `partial` classes carrying
  `GenerateFromTemplateAttribute`, renders one `.g.cs` per variant, writes the
  file beside the source, and reports `TGEN001`-`TGEN004` diagnostics.

## Dependencies

- `HereticalSolutions.Linter` 0.1.0-alpha.1 (first-party; lint integration)
- `HereticalSolutions.Logging.Interfaces` 0.1.0-alpha.1 (first-party; `ILogger`)
- `Microsoft.CodeAnalysis.CSharp` [5.3.0] (Roslyn; generator + semantic model)
- `Scriban` [7.2.4] (templating engine)
- `Newtonsoft.Json` [13.0.3] (`.gmeta` serialization)

Target framework: `net10.0` only.

## Quick Start

```csharp
using HereticalSolutions.Codegen;
using HereticalSolutions.Logging;

// Any ILogger implementation; it is wired into the optional lint pipeline.
ILogger logger = ...;

var generator = new ScribanCodeGenerator(logger);

var result = generator.GenerateFromTemplate(
    "Templates/Entity.scriban",
    "Generated",
    new { name = "PlayerEntity" });

if (!result.Success)
{
    foreach (var error in result.Errors)
        Console.WriteLine(error);
    return;
}

Console.WriteLine(string.Join(", ", result.GeneratedFiles));
```

### With settings

```csharp
var settings = new CodegenSettings
{
    RunLinter = true,
    TemplateSearchPaths = new List<string> { "./Templates/Shared" },
    GlobalTemplatesDirectory = "./Templates/Global",
};

var result = generator.GenerateFromTemplate(
    "Templates/Entity.scriban",
    "Generated",
    new { name = "PlayerEntity" },
    settings);
```

### Attribute-driven generation

```csharp
[GenerateFromTemplate(Path = "Templates/Entity.scriban", Parts = "Server, Client")]
[CodegenData(Key = "author", Value = "gameplay")]
public partial class PlayerEntity
{
}

var result = generator.GenerateFromAttributedType(typeof(PlayerEntity));
```

`GenerateFromAttributedType` locates the attributed type's source file by
walking up from the executing assembly to an `Assets` directory (the Unity
project layout) and renders each attribute variant beside it.

### Roslyn source generator

Reference the package as an analyzer to run `TemplateBasedSourceGenerator`
during compilation:

```xml
<ProjectReference Include="..." OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

The generator matches `partial` classes carrying
`GenerateFromTemplateAttribute`, renders `{{ class_name }}`, `{{ namespace }}`,
`{{ template_name }}`, `{{ variants }}`, and `CodegenDataAttribute` entries,
writes `<ClassName>.g[.<part>].cs` beside the source, and records
`<SourceFile>.cs.gmeta` incremental metadata.

**Host compatibility:** the generator assembly targets `net10.0` (the product's
single target framework), so it loads only under a .NET 10 SDK compiler. This
is the documented consequence of the `net10.0`-only policy; see the module
dossier.

## Diagnostics

| ID | Severity | Meaning |
| -- | -------- | ------- |
| `TGEN001` | Error | Template generation threw (message included) |
| `TGEN002` | Warning | Template file not found |
| `TGEN003` | Error | Template parse error |
| `TGEN004` | Error | Source file path unavailable |

## Template asset

`src/HereticalSolutions.Codegen/Templates/BaseHelpers.Helper.scriban` provides
general-purpose Scriban helper functions (`indent`, `log_error`,
`log_error_indent`, `generate_inheritance`). It is a module source asset linked
into the test output; it is **not** packed into the NuGet package (the
package-content policy allows only lib/LICENSE/README/nuspec/notices). Copy it
into your project's template search path to use it.

## Tests

```bash
dotnet test modules/Codegen/tests/HereticalSolutions.Codegen.Tests
```

59 deterministic tests: model/contract/metadata fixtures, the
`ScribanCodeGenerator` template pipeline against real temp-directory templates
and includes, `FileIncludeLoader` resolution/failure contracts,
`GenerationMetadata` hash and needs-regeneration arms, and the Roslyn
generator driven end-to-end through `CSharpGeneratorDriver` (generation,
variant parts, missing-template warning, non-partial no-op, path-less source
error, and project-root template include resolution against the real helper
asset).

## Known limitations

- `GenerateFromAttributedType` source-file discovery requires an `Assets`
  directory in an ancestor of the executing assembly (Unity project layout);
  outside such a layout it reports `Could not find source file for type ...`.
- The `RunLinter` execution path drives `dotnet format` through the Linter
  module; the actual formatting run is environment-dependent and covered by
  the Linter module's own test suite. The `RunLinter = false` default path is
  covered here.
- The Roslyn generator assembly targets `net10.0` only (see host
  compatibility above).