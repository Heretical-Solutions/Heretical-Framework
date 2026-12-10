# com.hereticalsolutions.logging.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework logging stack.

- Ported from `Assets/Scripts/Framework/Logging.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (byte-identical sources).
- Runtime assembly: `Heretical.Logging.Unity.CoreCLR`.
- Self-contained: the agnostic core is vendored as precompiled DLLs under
  `Runtime/Plugins/Managed/` (`HereticalSolutions.Logging.dll` and
  `HereticalSolutions.Logging.Interfaces.dll`, net10.0/CoreCLR builds of
  `0.1.0-alpha.1`). No UPM or NuGet dependencies; the assembly definition
  references the vendored DLLs by name.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile is a separate package and must not be
  installed together with this one.

License: MIT, see LICENSE.md.
