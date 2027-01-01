#!/usr/bin/env python3
"""Guard `eng/release-manifest.py` (public variant) on per-package mixed `<Version>`s.

Promotion restores the canonical public release-manifest override; a stale uniform-only
manifest script was previously reintroduced over the per-package variant and broke real
per-package publishes after pack. This test exercises the actual CLI (`--write`/`--verify`)
against a staged mixed-version project layout and verifies real-repo consistency.
"""
from __future__ import annotations
import json
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2].resolve()


class ReleaseManifestGeneratorTests(unittest.TestCase):
    def test_real_public_manifest_verifies_cleanly(self):
        proc = subprocess.run(
            [sys.executable, "-B", "eng/release-manifest.py", "--verify"],
            cwd=str(ROOT), capture_output=True, text=True, timeout=60,
        )
        self.assertEqual(proc.returncode, 0, f"{proc.stdout}\n{proc.stderr}")

    def test_public_generator_handles_mixed_versions_and_exclusions_without_uniform_requirement(self):
        with tempfile.TemporaryDirectory(prefix="rel-manifest-test-") as td:
            work = Path(td)
            (work / "eng").mkdir()
            (work / "packaging").mkdir()
            shutil.copy2(ROOT / "eng/release-manifest.py", work / "eng/release-manifest.py")
            shutil.copy2(ROOT / "eng/release_semver.py", work / "eng/release_semver.py")

            def make_cs(module: str, proj: str, pid: str, version: str):
                cs_dir = work / "modules" / module / "src" / proj
                cs_dir.mkdir(parents=True)
                (cs_dir / f"{proj}.csproj").write_text(
                    f'<Project>\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n'
                    f'    <Version>{version}</Version>\n    <PackageId>{pid}</PackageId>\n'
                    f'  </PropertyGroup>\n</Project>\n',
                    encoding="utf-8",
                )
                return cs_dir / f"{proj}.csproj"

            make_cs("A", "Fixture.A", "Fixture.A", "0.1.1")
            cs_b = make_cs("B", "Fixture.B", "Fixture.B", "0.2.0-alpha")
            make_cs("ExcludedM", "Fixture.ParamsExcluded", "Fixture.ParamsExcluded", "9.9.9")
            (work / "packaging/excluded-modules.txt").write_text("ExcludedM\n", encoding="utf-8")

            write0 = subprocess.run([sys.executable, "-B", "eng/release-manifest.py", "--write"], cwd=str(work), capture_output=True, text=True, timeout=30)
            self.assertEqual(write0.returncode, 0, f"{write0.stdout}\n{write0.stderr}")
            verify0 = subprocess.run([sys.executable, "-B", "eng/release-manifest.py", "--verify"], cwd=str(work), capture_output=True, text=True, timeout=30)
            self.assertEqual(verify0.returncode, 0, f"{verify0.stdout}\n{verify0.stderr}")

            data = json.loads((work / "packaging/release-manifest.json").read_text(encoding="utf-8"))
            ids = [p["id"] for p in data["packages"]]
            self.assertEqual(set(ids), {"Fixture.A", "Fixture.B"}, data)
            by_id = {p["id"]: p["version"] for p in data["packages"]}
            self.assertEqual(by_id, {"Fixture.A": "0.1.1", "Fixture.B": "0.2.0-alpha"}, by_id)

            # Staleness detection rejects a changed `<Version>` until rewritten:
            cs_b.write_text(cs_b.read_text(encoding="utf-8").replace("<Version>0.2.0-alpha</Version>", "<Version>0.2.1-alpha</Version>"), encoding="utf-8")
            verify_stale = subprocess.run([sys.executable, "-B", "eng/release-manifest.py", "--verify"], cwd=str(work), capture_output=True, text=True, timeout=30)
            self.assertNotEqual(verify_stale.returncode, 0, "Manifest verify must fail on stale version mismatch")

            write2 = subprocess.run([sys.executable, "-B", "eng/release-manifest.py", "--write"], cwd=str(work), capture_output=True, text=True, timeout=30)
            verify2 = subprocess.run([sys.executable, "-B", "eng/release-manifest.py", "--verify"], cwd=str(work), capture_output=True, text=True, timeout=30)
            self.assertEqual(write2.returncode, 0, write2.stderr)
            self.assertEqual(verify2.returncode, 0, verify2.stderr)


if __name__ == "__main__":
    unittest.main()
