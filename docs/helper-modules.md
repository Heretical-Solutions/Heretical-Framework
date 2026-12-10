# Domain-Specific Helper Modules

Status: **owner-approved policy direction dated 2026-11-29.** This policy supersedes the narrower interpretation that reusable helpers must always be inlined into their consumers. It does not itself import or refactor any module.

## 1. Rule

A coherent **`<Domain>.Helpers`** module/package is a valid first-class Framework module and dependency. Examples include `Math.Helpers`, `Persistence.Helpers`, `Text.Helpers`, and other genuinely domain-scoped helper packages.

A helper module is not a catch-all replacement for the old `Extensions and helpers` folder. Its contents must share a clear domain and dependency contract. Unrelated logging, repository, Unity, persistence, or other dependencies must not be pulled in merely to share a few functions.

The normal project/package overhead is acceptable: separate projects, committed lock files, NuGet/UPM packages where applicable, provenance, tests, package consumers, CI validation, and dependency documentation are all supported. Do not reject a helper module merely because it adds those artifacts.

## 2. Consolidation preference

When a helper is reusable across modules, namespaces, or assemblies, **consolidation is preferred over duplicated source**:

- Math operations, clamps, interpolation, and numeric comparison primitives belong in `Math.Helpers` when they are domain-general.
- Angle conversion/normalization/interpolation and quaternion-related operations belong in `Math.Helpers` when they use the established `System.Numerics` contracts.
- Path normalization/manipulation helpers belong in a coherent path/Persistence helper package when they express that domain's contract.
- String/text helpers belong in an appropriate text/domain helper package.
- Magic values, sentinel strings, format names, and similar shared constants belong in explicitly named domain-specific helper/constant contracts rather than being repeated anonymously.

Do not copy the same helper into multiple projects just to avoid a dependency. Do not use `InternalsVisibleTo` as a hidden substitute for a legitimate shared public helper contract.

## 3. Scope and dependency discipline

- A helper package must have a stable, documented domain and actual consumers; do not create an empty placeholder or speculative catalog.
- Keep unrelated domain concerns separate. `Math.Helpers` does not own paths, logging, persistence, or Unity-specific engine calls.
- Use the ordinary `.Interfaces`/implementation split only where a genuine contract/implementation dependency boundary exists; `.Helpers` is not an instruction to create artificial interface-only packages.
- Preserve existing source behavior unless the dossier explicitly records a change.
- Every helper package gets tests and an isolated consumer with its exact dependency closure, like any other module.
- Coherent helper extraction and its consumer retargets may be reviewed together when the dossier covers them. Do not mix unrelated domain helpers or modules into one catch-all PR.

## 4. Tolerances, sentinel values, and named constants

Do not use one ambiguous global `EPSILON` as if it applied to every numerical operation or scale.

Different tolerances may coexist when they are **verbosely named and documented by purpose, units, and comparison semantics**. For example, a time-update magnitude threshold, timer-duration zero threshold, angular comparison tolerance, and geometric containment tolerance are distinct contracts even if their values happen to match.

Prefer named constants or explicit tolerance parameters with precise semantics. A later change to a named tolerance is a behavioral decision requiring focused tests and migration documentation; it must not be hidden inside a helper consolidation.

## 5. Migration application

For each proposed helper consolidation:

1. Inventory the actual duplicated/related implementations and their consumers.
2. Identify semantic differences, including tolerance values, angle units, null handling, numeric overflow, and exception behavior.
3. Define the smallest coherent domain package and public contract.
4. Record original/target paths and hashes in `migration.json`.
5. Add behavior-preserving tests, including boundary and adversarial cases for mathematical operations.
6. Retarget consumers through normal package/project references.
7. Run the helper package verification and affected consumer tests, not unrelated repository tests.

Existing inlined Synchronization/Persistence helpers are not retroactively defects and are not changed by this policy-only PR. Their consolidation is a subsequent separately reviewed change when selected.
