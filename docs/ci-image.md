# Framework CI Image

The validation and publication workflows use `heretical-framework-ci:0.2.0`, a cached image containing the exact .NET SDK and Python required by the verification scripts. The image is built once per toolchain revision, then reused by every step. **No .NET or Python installation is performed during a pipeline step.**

## Why this image exists

The upstream SDK image supplies .NET but not Python. Installing Python per step wasted bandwidth and, when attempted in a separate prerequisite container, did not make it available to the next container because the mutable layer was discarded. The accepted solution is to install Python once while building this immutable image, not repeatedly inside pipelines. This is toolchain provisioning, not a shared mutable package cache. The corrected rationale and the distinction from the earlier over-broad “no shared cache” interpretation are recorded in the [CI and publication quickstart](ci-publication-quickstart.md).

## Contents and provenance

`packaging/ci/Dockerfile` is built from the immutable SDK base:

```text
mcr.microsoft.com/dotnet/sdk:10.0.301@sha256:ea8bde36c11b6e7eec2656d0e59101d4462f6bd630730f2c8201ed0572b295d5
```

It adds Python `3.12.3` and minimal runtime libraries. .NET is supplied by that base image, not installed by a pipeline script. Python is installed by the Dockerfile's `RUN` command once, when the image is built. The image definition also verifies the exact .NET/Python versions.

`packaging/ci-image.json` records the current local image tag, immutable Docker image ID, base digest, and expected tool versions. The `pull:false` setting in all three workflows means the agent reuses the local image instead of resolving or downloading an image for every step. This is an immutable toolchain, not a mutable package or source cache.

## Reference packs for the hermetic consumer restore

Every module verification ends with an isolated package consumer that restores with a **cleared `packageSources`** set and only `artifacts/packages` as a source, so product packages resolve only from the freshly built local feed (never NuGet.org). Since the D-103 net10.0-only transformation, that consumer targets **`net10.0` only**; SDK `10.0.301` bundles the **10.0.x** reference packs under `/usr/share/dotnet/packs`, so the hermetic restore needs no seeded packs.

**Current image left as-is under D-103 (option a).** The cached `heretical-framework-ci:0.2.0` image still pre-seeds the .NET 8 (`8.0.28`) targeting and runtime-host packs that earlier `net8.0` consumers required (D-099). They are now **unused** by the net10-only consumer restore and are harmless; no image change was made in Phase 0c because rebuilding the image is owner-side. `eng/build-ci-image.sh`'s `check_tools` still asserts the three `8.0.28` pack folders exist, so the image remains internally consistent. Removing the net8 pack seeding from `packaging/ci/Dockerfile`, `eng/build-ci-image.sh`, and `packaging/ci-image.json` is a deferred cleanup that requires an owner-authorized image rebuild on each agent; it is **not** part of Phase 0c.

This is the SDK packs folder, not a NuGet package cache: no NuGet source is added at consumer-restore time, and the downloaded packages are removed after extraction. Product packages still resolve only from `artifacts/packages`; the reference packs resolve from the image, so the hermetic guarantee holds.

## Build or refresh on the agent

Run once on the machine hosting the scoped agent, from the product repository root:

```sh
eng/build-ci-image.sh
```

The script builds the image, verifies the tools, and records the resulting immutable image ID. Review the Dockerfile and generated manifest together. If the tag is rebuilt after a deliberate toolchain change, commit the new `packaging/ci-image.json` with that reviewed change so agents detect and reject mismatched cached images.

Do not run the build inside a pipeline step. Image creation is an operator/host provisioning action. No service is started or stopped by the script.

For a different local tag, set `HERETICAL_CI_IMAGE` before building and update `packaging/ci-image.json` and the workflow references in the same reviewed change.

## Check before validation/publication

```sh
eng/check-ci-image.sh
```

`eng/check-ci-image.sh` runs `eng/build-ci-image.sh --check`. `eng/release-preflight.sh` invokes the same check before workflow linting. On a new agent, run `eng/build-ci-image.sh` once before starting the pipeline.

The same host/agent-vs-in-container split applies to the workflow lint that follows. After `eng/check-workflow.py` validates the step structure and dependency-graph acyclicity, the preflight runs `woodpecker-cli lint`. The Woodpecker CLI is a host/agent-side tool and is **not** in this image (which installs only .NET and Python), so in-container the CLI lint is **skipped with a loud warning** when no CLI is reachable via `WOODPECKER_CLI`, `PATH`, or the workspace fallback — the preflight proceeds and the rest of the checks still fail closed. The CLI lint is not equivalent to `check-workflow.py`: it additionally validates Woodpecker's own workflow schema/semantics, so the in-container path validates less; run the CLI lint on the host/agent. See the [CI and publication quickstart](ci-publication-quickstart.md) §3.

### How the image is verified: agent/host vs in-container

The check verifies the same toolchain in both contexts, but it cannot use `docker image inspect` from inside the image, because a pipeline step **is** the image:

- **Agent/host (Docker CLI present).** `build-ci-image.sh --check` compares the cached image's immutable ID (`docker image inspect`) against `packaging/ci-image.json`, then runs the toolchain assertions through `docker run` on that image. This is the strict, ID-pinned check and is unchanged.
- **In-container (publish/validate steps, no Docker CLI).** Workflows run `image: heretical-framework-ci:0.2.0` with `pull: false`, so the step's own environment is the image and there is **no Docker CLI, daemon, or socket** inside the step container. The check detects the missing Docker CLI and verifies the running environment against the committed manifest instead: the exact .NET version, exact Python version, the seeded .NET 8 reference pack folders, the Python modules used by the tooling, the SDK policy (`check-sdk-policy.py --ci`), and the reviewed `packaging/ci/Dockerfile` hash. This is a real identity check, not a skip: the pipeline pins the tag and `pull: false`, and the environment must match every pinned value or the preflight fails.

The two modes run the identical assertion set. Only the image-ID `docker image inspect` comparison is conditional on a Docker CLI being available; the in-container mode replaces that single, impossible-in-container check with the manifest-pinned environment identity above. The Docker **build** path (`docker build …`) is unaffected and still runs only on the agent/host.

Because the environment check reads `packaging/ci-image.json`, the manifest must remain the reviewed source of truth: a rebuilt image whose toolchain changed must be committed here so in-container steps detect and reject a mismatched cached image.

## What is and is not shared

- Each step still runs in its own container with a fresh writable layer.
- The shared workspace is supplied by Woodpecker; source and produced files follow normal workspace persistence.
- Only the immutable base image is shared. No mutable system package state is shared between steps.
- No host Docker socket, credentials, Framework source, NuGet package cache, apt cache, or build artifacts are baked into the image. (The pre-seeded .NET 8 reference packs above are part of the SDK packs folder, not a NuGet package cache.)
- NuGet restore still uses the committed lock files. The current workspace-local `artifacts/nuget-packages` directory is reused within a workspace as an optimization; it is not a shared cache required for correctness.
- `eng/install-prerequisites.sh` remains only a **manual host fallback** for an independently provisioned machine without Python. It is not called by CI workflows and must not be used as a substitute for building the CI image.

## Updating the toolchain

1. Change the Dockerfile/base/tool versions in a reviewed change.
2. Run `eng/build-ci-image.sh` on each affected agent.
3. Run `eng/check-ci-image.sh` and the full validation suite through the updated image.
4. Commit the image definition and new manifest.
5. Update secret image restrictions to the new tag when required.
6. Start/restart the agent if needed and run `validate` again.

No production services, agent configuration, or registry credentials are modified by these scripts. If a remote registry is introduced later, publishing this image requires a separate owner-approved provenance/distribution decision; the current design is local-agent-only.
