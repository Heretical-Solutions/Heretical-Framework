# HereticalSolutions.ProceduralEnums

Engine-independent procedural enums for Heretical Framework: declare enum members
as immutable CRTP types, own them in a contiguous-index registry, and compose
them into a zero-allocation flag set — either from an explicit member set or by
scanning loaded assemblies for declaration attributes.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.ProceduralEnums.Interfaces` | The `IProcEnum<TValue, TEnum>` member surface, the `IProcEnumRegistry<TValue, TEnum>` owner, the `ProcEnumFlags<TValue, TEnum>` flag set, the `AProcEnumAttribute` declaration attribute, and the `Factories.IProcEnumFactory` contract. |
| `HereticalSolutions.ProceduralEnums` | The `ProcEnum<TValue, TEnum>` member, the sealed `ProcEnumRegistry<TValue, TEnum>`, the internal `ProcEnumScanner` assembly scanner, and the `Factories.ProcEnumFactory` implementation (explicit build + attribute-scan build, 64-member cap, duplicate-value and explicit-order validation). |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL. `HereticalSolutions.ProceduralEnums.Interfaces`
has no first-party dependencies; `HereticalSolutions.ProceduralEnums` consumes the
contracts package and `HereticalSolutions.Logging.Interfaces` (an optional
`ILoggerResolver` supplies build-time warnings for assemblies the scanner cannot
reflect; logging is null-tolerant and the resolver may be omitted).

## Example

```csharp
using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

// A concrete member type: derive from ProcEnum and declare the
// (index, value, registry) constructor the factory uses.
public class EPermission : ProcEnum<string, EPermission>
{
    public EPermission(int index, string value, IProcEnumRegistry<string, EPermission> registry)
        : base(index, value, registry)
    {
    }
}

// Declare members as const fields carrying a derived declaration attribute.
public class PermissionAttribute : AProcEnumAttribute
{
    public PermissionAttribute()
        : base()
    {
    }
}

[Permission]
internal static class Permissions
{
    private const string READ = "READ";
    private const string WRITE = "WRITE";
    private const string EXECUTE = "EXECUTE";
}

// Build from the declarations, or from an explicit member set.
var factory = new ProcEnumFactory();

IProcEnumRegistry<string, EPermission> byDeclares =
    factory.BuildFromAttributes<PermissionAttribute, string, EPermission>();

IProcEnumRegistry<string, EPermission> explicitSet =
    factory.Build<string, EPermission>(new[] { ("READ", 0), ("WRITE", 0), ("EXECUTE", 0) });

ProcEnumFlags<string, EPermission> granted = explicitSet.None
    .With(explicitSet["READ"])
    .With(explicitSet["WRITE"]);

bool canRead = granted.Has(explicitSet["READ"]);
```

Members are immutable singletons per registry: `Index` is stable for the lifetime
of a built registry but is **not** stable across builds — serialize by `Value`,
never by `Index`. A registry holds at most 64 members (the flag mask width);
combining members or flag sets from different registries throws.

## Scope

The contracts package keeps the base `HereticalSolutions.ProceduralEnums`
namespace, matching the module convention where a split package keeps its
namespace root. The attribute scan is string-specific: `BuildFromAttributes`
requires `TValue` to be `string` and throws `NotSupportedException` otherwise;
use `Build<TValue, TEnum>` for non-string values.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ProceduralEnums
```

Builds both packages, runs the module test suite (42 inherited source tests plus
an authored guard-coverage fixture), inspects package/provenance, and compiles
consumers with the exact declared closures (1-package contracts consumer and
3-package implementation consumer).

See the [module dossier](../../docs/migration/modules/procedural-enums.md) and
[verification evidence](../../docs/migration/modules/procedural-enums-verification.md).