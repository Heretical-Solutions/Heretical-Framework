# HereticalSolutions.ExtensionsHelpers

Engine-independent extension methods and helpers for Heretical Framework, split from the source
`Assets/Scripts/Framework/Extensions and helpers` folder. The package collects the small, broadly
reusable `string`, `Type`, `Delegate`, `Exception`, math, path, progress, and task extension methods
that the framework scattered across its monolith, under the base `HereticalSolutions` namespace.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.ExtensionsHelpers` | `AddressExtensions` (slash-separated address splitting/hashing), `DelegateExtensions` (invocation-list casting), `ExceptionExtensions` (inner-exception walk), `MathExtensions` (`Clamp<T>`), `PathExtensions` (separator-normalizing path manipulation), `ProgressExtensions` (logging/forwarding `IProgress<float>` factories), `TaskExtensions` (task-exception logging/throwing and synchronous task execution), and `TypeExtensions` (enumerability, generics, attributes, and casting). |

The package targets `net10.0` and is MIT-licensed. Its only first-party dependencies are
`HereticalSolutions.Logging.Interfaces` (for `ILogger`/`ESeverity`/`ILogStatement`, used by
`ProgressExtensions` and `TaskExtensions`) and `HereticalSolutions.Logging` (for the
`LoggingExtensions.TryFormatException` helper used by `TaskExtensions`). There is no dependency-injection
binder.

## Example

```csharp
using HereticalSolutions;

// Path normalization.
string clean = "assets\\models//crate.obj/".SanitizePath();   // "assets/models/crate.obj"
string[] parts = clean.SplitPath();                           // ["assets", "models", "crate.obj"]
string name = clean.GetFileName();                            // "crate.obj"

// Math.
int bounded = ((int)150).Clamp(0, 100);                       // 100

// Types.
bool enumerable = typeof(List<int>).IsTypeEnumerable();       // true
bool hasAttr = typeof(string).HasCustomAttribute<SerializableAttribute>();

// Tasks: run an async operation synchronously and surface its exception.
int result = TaskExtensions.RunSync(() => Task.FromResult(42));
```

## Scope and exclusions

This is the engine-independent (`net10.0`) split of the source folder. The Unity-coupled and
already-migrated source files are deliberately **not** re-landed here:

- `MathHelpers.cs` — the only source file with a `UnityEngine` reference (a commented-out
  `UnityEngine.Mathf.Deg2Rad` block); it is the deferred `ExtensionsHelpers.Unity` adapter candidate and
  its engine-free `Clamp`/threshold content already landed in `HereticalSolutions.Math.Helpers`
  (D-056). See the module dossier.
- `Enumerators/LinkedListEnumerable.cs` and `Enumerators/LinkedListEnumerator.cs` — already landed
  byte-identical in `HereticalSolutions.Bags.Interfaces` under the same `HereticalSolutions` namespace;
  re-landing them would duplicate `HereticalSolutions.LinkedListEnumerable<T>` /
  `HereticalSolutions.LinkedListEnumerator<T>` and break any consumer that references both packages.
- `TypeHelpers.cs` — `GetAllTypesInAllAssemblies` already landed byte-identical in
  `HereticalSolutions.TypeDatabases` (root `HereticalSolutions.TypeHelpers`); re-landing the file would
  duplicate that type. Its remaining methods are deferred (the `RepositoryFactory` overload uses the
  concrete seam D-072 retired; the `CreateGenericDelegate` overloads are unconsumed). See the dossier.

The `.meta` sidecars and the folder's `.Unity` sibling are out of scope. See
`docs/migration/modules/extensions-helpers.md` for the full provenance, exclusions, and the pinned
behavioral quirks (for example, the `TaskExtensions` methods `await` the task before inspecting it, so a
faulted task rethrows its unwrapped cause and the logging lambda is never reached).

## Notes

- `MathExtensions.Clamp<T>` duplicates the clamp already provided by `HereticalSolutions.Math.Helpers`
  (`MathHelpers.Clamp<T>`). They live in different namespaces (`HereticalSolutions` vs
  `HereticalSolutions.Math.Helpers`), so there is no compile-time conflict, but a consumer that imports
  both namespaces and calls `.Clamp(...)` on a value must disambiguate. Consolidation into
  `Math.Helpers` is a future D-055 decision, not made here.
- Several source members carry no `///` XML documentation; the imported sources are preserved without
  rewriting and `CS1591` is suppressed for the package (the FileTracking / Persistence.JSON precedent).
- `TaskExtensions` shares its simple name with `System.Threading.Tasks.TaskExtensions` (a .NET type). A
  consumer that imports both `HereticalSolutions` and `System.Threading.Tasks` and references
  `TaskExtensions` unqualified must disambiguate (for example `HereticalSolutions.TaskExtensions.RunSync(...)`).
  This is inherent to the source naming and is not changed here.