# HereticalSolutions.TypeConversion

Engine-independent type-conversion contracts and implementations for Heretical Framework.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.TypeConversion.Interfaces` | The generic `ITypeConverter<TTarget>` conversion contract with generic and non-generic `ConvertFromTargetType<TValue>`/`ConvertToTargetType<TValue>` overloads. | None |
| `HereticalSolutions.TypeConversion.JSON.Interfaces` | The `IJSONifier` JSON text-conversion contract (`ToJSON` and the three `TryFromJSON` overloads). | None |
| `HereticalSolutions.TypeConversion` | `StringConverter` (string ↔ primitives, UTF-8 `byte[]`, and JSON fallback) and `TypeConverterWithSerializer<TTarget>` (the serializer-backed conversion channel over an `ISerializationMedium`). | `TypeConversion.Interfaces`, `TypeConversion.JSON.Interfaces`, `Logging.Interfaces`, `Persistence.Interfaces` |
| `HereticalSolutions.TypeConversion.JSON` | `JSONifier` — the JSON conversion channel over a whole-object `ISerializer` and a string medium. | `TypeConversion.JSON.Interfaces`, `Persistence.Interfaces` |

All packages target `net10.0` and are MIT-licensed. No package
in this module carries a third-party dependency; the JSON format package that
consumes `Newtonsoft.Json` lives in `modules/Persistence` as
`HereticalSolutions.Persistence.JSON`.

## Usage

`ITypeConverter<TTarget>` converts between a target type and an arbitrary value type, reporting
success or failure through a `bool` return and an `out` result:

```csharp
using HereticalSolutions.TypeConversion;

ITypeConverter<string> converter = new StringConverter(jsonifier: null, logger: null);

if (converter.ConvertFromTargetType<int>("42", out var number))
{
    // number == 42
}

if (converter.ConvertToTargetType(42, out var text))
{
    // text == "42"
}
```

`TypeConverterWithSerializer<TTarget>` and `JSONifier` convert through a whole-object
`ISerializer` whose command pipeline writes into an `ISerializationMedium` supplied by the
host; wire the same medium instance into the serializer command (`AsMedium`) that the converter
holds, and conversions write/read through that channel. `StringConverter` converts primitives
natively and falls back to an `IJSONifier` for other types.

The `Type`-taking overloads convert through `object` when the value type is only known at runtime.

## Scope

This module lands the conversion contracts (`ITypeConverter<TTarget>`, `IJSONifier`) and the
implementation family named by the migration audit: `StringConverter`,
`TypeConverterWithSerializer<TTarget>`, and `JSONifier`. The serializer-backed converter and
the JSONifier hold the `ISerializationMedium` contract from `Persistence.Interfaces` rather
than a generic medium, so the module stays acyclic against the Persistence implementation.
The composite converters (`ByteArrayConverter`, `TypeConverterWithChain`,
`TypeConverterWithRepository`, `TypeConverterWithDelegateRepository`, `TypeDelegatePair`,
`TypeConversionFactory`) and the JSON conversion factory's Persistence-side composition are a
separate scope; the JSON format package itself lands in `modules/Persistence`.

## Verification

```sh
python3 eng/verify-module.py modules/TypeConversion
```

Builds both target frameworks, runs the contract and behavior tests, inspects
package/provenance, and compiles isolated consumers with the exact declared closures.

See the [module dossier](../../docs/migration/modules/typeconversion-interfaces.md).