#!/usr/bin/env python3
"""Build, test, pack, and inspect the packages of one Framework module.

This is the public-repository variant of the development verifier. It discovers a
module's packages from its `.csproj` files and its test projects from its `tests/`
tree; it performs a locked restore, a `net10.0` Release build and test run, a pack,
and a self-contained package inspection. It does not read any per-module provenance
record, because those remain in the private development repository.
"""
import os
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
os.environ.setdefault("GIT_CONFIG_COUNT", "1")
os.environ.setdefault("GIT_CONFIG_KEY_0", "safe.directory")
os.environ.setdefault("GIT_CONFIG_VALUE_0", str(ROOT))
ARTIFACTS = ROOT / "artifacts"
os.environ.setdefault("NUGET_PACKAGES", str(ARTIFACTS / "nuget-packages"))
os.environ.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
os.environ.setdefault("DOTNET_NOLOGO", "1")


def run(command, **kwargs):
    subprocess.run(command, cwd=ROOT, check=True, **kwargs)


def main():
    if len(sys.argv) != 2:
        raise SystemExit("Usage: eng/verify-module.py modules/<Module>")
    module = (ROOT / sys.argv[1]).resolve()
    if ROOT / "modules" not in module.parents:
        raise RuntimeError("Module must be inside the product modules directory")

    projects = sorted(module.glob("src/*/*.csproj"))
    if not projects:
        raise RuntimeError(f"No package projects found under {module}")

    for project in projects:
        shutil.rmtree(project.parent / "bin", ignore_errors=True)
        shutil.rmtree(project.parent / "obj", ignore_errors=True)
    for test_project in module.glob("tests/*/*.csproj"):
        shutil.rmtree(test_project.parent / "bin", ignore_errors=True)
        shutil.rmtree(test_project.parent / "obj", ignore_errors=True)
    (ARTIFACTS / "packages").mkdir(parents=True, exist_ok=True)
    (ARTIFACTS / "test-results").mkdir(parents=True, exist_ok=True)

    for project in projects:
        run(["dotnet", "restore", str(project), "--locked-mode"])
        run(["dotnet", "build", str(project), "--configuration", "Release", "--no-restore"])

    for test_project in sorted(module.glob("tests/*/*.csproj")):
        run(["dotnet", "restore", str(test_project), "--locked-mode"])
        run(["dotnet", "build", str(test_project), "--configuration", "Release", "--no-restore"])
        run([
            "dotnet", "test", str(test_project), "--configuration", "Release", "--no-build",
            "--framework", "net10.0",
            "--logger",
            f"trx;LogFileName={ARTIFACTS / 'test-results' / (test_project.stem + '.trx')}",
        ])

    commit = os.environ.get("CI_COMMIT_SHA") or subprocess.check_output(
        ["git", "-C", str(ROOT), "rev-parse", "HEAD"], text=True
    ).strip()
    for project in projects:
        run([
            "dotnet", "pack", str(project), "--configuration", "Release", "--no-build",
            "--output", str(ARTIFACTS / "packages"),
            f"-p:RepositoryCommit={commit}",
        ])
        package_id = next(
            (line.split(">")[1].split("<")[0]
             for line in project.read_text(encoding="utf-8").splitlines()
             if "<PackageId>" in line),
            project.stem,
        )
        version = next(
            (line.split(">")[1].split("<")[0]
             for line in project.read_text(encoding="utf-8").splitlines()
             if "<Version" in line and "</Version>" in line),
            None,
        )
        package = ARTIFACTS / "packages" / f"{package_id}.{version}.nupkg"
        run([sys.executable, str(ROOT / "eng" / "inspect-package.py"), str(package), str(module)])

    print(f"Module verified: {module.name} ({len(projects)} package(s))")


if __name__ == "__main__":
    main()
