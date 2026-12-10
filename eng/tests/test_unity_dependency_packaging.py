import gzip
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[2]
TOOL = ROOT / "eng/pack-unity-dependencies.py"
sys.path.insert(0, str(ROOT / "eng"))
import importlib.util
spec = importlib.util.spec_from_file_location("unity_packaging", TOOL)
unity_packaging = importlib.util.module_from_spec(spec)
spec.loader.exec_module(unity_packaging)


class UnityDependencyPackagingTests(unittest.TestCase):
    def setUp(self):
        (ROOT / "artifacts").mkdir(parents=True, exist_ok=True)
        self.temp = tempfile.TemporaryDirectory(dir=ROOT / "artifacts")
        self.root = Path(self.temp.name)
        self.packages = self.root / "packages"
        self.packages.mkdir()
        self.nupkgs = self.root / "nupkgs"
        self.nupkgs.mkdir()

    def tearDown(self):
        self.temp.cleanup()

    def make_nupkg(self, name, version, files, unsafe=None):
        path = self.nupkgs / f"{name}.{version}.nupkg"
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr(f"{name}.nuspec", f"<package><metadata><id>{name}</id><version>{version}</version></metadata></package>")
            archive.writestr("LICENSE.MIT.txt", "Test license")
            archive.writestr("README.md", "Test package")
            for file_name, content in files.items():
                archive.writestr(file_name, content)
            if unsafe:
                archive.writestr(unsafe, "bad")
        return path

    def lock(self, packages, tfm="net10.0"):
        path = self.root / "lock.json"
        path.write_text(json.dumps({"schemaVersion": 1, "tfm": tfm, "packages": packages}))
        return path

    def package(self, name="Example", version="1.0.0", upm="com.hereticalsolutions.dependencies.example", **kwargs):
        path = self.nupkgs / f"{name}.{version}.nupkg"
        result = {
            "id": name, "version": version, "nupkg": f"nupkgs/{path.name}",
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
            "upmName": upm, "upmVersion": "0.1.0-alpha.1",
        }
        result.update(kwargs)
        return result

    def build(self, lock):
        output = self.root / "upm"
        subprocess.run(
            [sys.executable, str(TOOL), str(lock), "--output", str(output)],
            cwd=ROOT, check=True, capture_output=True, text=True,
        )
        return output

    def test_exact_tfm_graph_native_layout_and_deterministic_tarball(self):
        self.make_nupkg("Example", "1.0.0", {
            "lib/net9.0/Example.dll": b"standard",
            "lib/net10.0/Example.dll": b"net10",
        })
        self.make_nupkg("Example.Native", "1.0.0", {
            "runtimes/linux-x64/native/libexample.so": b"linux-native",
        })
        lock = self.lock([
            self.package(dependencies=["Example.Native"]),
            self.package("Example.Native", upm="com.hereticalsolutions.dependencies.example-native", rids=["linux-x64"]),
        ])
        output = self.build(lock)
        managed = output / "com.hereticalsolutions.dependencies.example/Runtime/Plugins/Managed/Example.dll"
        self.assertEqual(b"net10", managed.read_bytes())
        self.assertFalse((output / "com.hereticalsolutions.dependencies.example/lib").exists())
        native = output / "com.hereticalsolutions.dependencies.example-native/Runtime/Plugins/Native/linux-x64/libexample.so"
        self.assertEqual(b"linux-native", native.read_bytes())
        native_meta = native.with_name(native.name + ".meta").read_text()
        self.assertIn("Linux64:", native_meta)
        self.assertIn("OS: Linux", native_meta)
        self.assertIn("CPU: x86_64", native_meta)
        self.assertNotIn("Any:\n      enabled: 1", native_meta)
        self.assertIn("Editor:\n      enabled: 1", native_meta)
        package_json = json.loads((output / "com.hereticalsolutions.dependencies.example/package.json").read_text())
        self.assertEqual({"com.hereticalsolutions.dependencies.example-native": "0.1.0-alpha.1"}, package_json["dependencies"])
        provenance = json.loads((output / "com.hereticalsolutions.dependencies.example/Runtime/NuGet/provenance.json").read_text())
        self.assertEqual("net10.0", provenance["tfm"])
        nuspec = next(item for item in provenance["files"] if item["path"] == "Runtime/NuGet/Example.nuspec")
        self.assertEqual(hashlib.sha256((output / "com.hereticalsolutions.dependencies.example/Runtime/NuGet/Example.nuspec").read_bytes()).hexdigest(), nuspec["sha256"])
        first = next(output.glob("com.hereticalsolutions.dependencies.example-*.tgz"))
        first_hash = hashlib.sha256(first.read_bytes()).hexdigest()
        second_output = self.build(lock)
        second = next(second_output.glob("com.hereticalsolutions.dependencies.example-*.tgz"))
        self.assertEqual(first_hash, hashlib.sha256(second.read_bytes()).hexdigest())
        with tarfile.open(first, "r:gz") as archive:
            self.assertTrue(all(m.name.startswith("package/") for m in archive.getmembers()))
            self.assertTrue(all(m.uid == 0 and m.gid == 0 and m.mtime == 0 for m in archive.getmembers()))

    def test_hash_mismatch_fails(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"})
        package = self.package()
        package["sha256"] = "0" * 64
        with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
            unity_packaging.project_package(package, json.loads(self.lock([package]).read_text()), self.root, self.root / "out")

    def test_mixed_managed_and_native_requires_selected_tfm(self):
        self.make_nupkg("Example", "1.0.0", {
            "lib/net9.0/Example.dll": b"standard",
            "runtimes/linux-x64/native/libexample.so": b"native",
        })
        package = self.package(rids=["linux-x64"])
        with self.assertRaisesRegex(ValueError, "No lib/net10.0"):
            unity_packaging.project_package(package, json.loads(self.lock([package]).read_text()), self.root, self.root / "out")

    def test_manifest_package_id_traversal_fails(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"})
        package = self.package()
        package["id"] = "../escape"
        with self.assertRaisesRegex(ValueError, "Unsafe NuGet package ID"):
            unity_packaging.validate_manifest(json.loads(self.lock([package]).read_text()))

    def test_output_path_containment_fails(self):
        with self.assertRaisesRegex(ValueError, "Unsafe output path"):
            unity_packaging.write_file(self.root / "package", "../../escape.txt", b"bad", "com.hereticalsolutions.dependencies.example")

    def test_unverified_rid_fails_before_packaging(self):
        self.make_nupkg("Example.Native", "1.0.0", {"runtimes/osx/native/libexample.dylib": b"mac"})
        package = self.package("Example.Native", upm="com.hereticalsolutions.dependencies.example-native", rids=["osx"])
        with self.assertRaisesRegex(ValueError, "Unsupported native RID"):
            unity_packaging.validate_manifest(json.loads(self.lock([package]).read_text()))

    def test_missing_exact_tfm_fails_instead_of_falling_back(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net9.0/Example.dll": b"standard"})
        package = self.package()
        with self.assertRaisesRegex(ValueError, "No lib/net10.0"):
            unity_packaging.project_package(package, json.loads(self.lock([package]).read_text()), self.root, self.root / "out")

    def test_unsafe_archive_path_fails(self):
        path = self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"}, "../outside.txt")
        package = self.package()
        with self.assertRaisesRegex(ValueError, "Unsafe package path"):
            unity_packaging.project_package(package, json.loads(self.lock([package]).read_text()), self.root, self.root / "out")

    def test_missing_rid_fails(self):
        self.make_nupkg("Example.Native", "1.0.0", {"runtimes/osx/native/libexample.dylib": b"mac"})
        package = self.package("Example.Native", upm="com.hereticalsolutions.dependencies.example-native", rids=["linux-x64"])
        with self.assertRaisesRegex(ValueError, "No native assets"):
            unity_packaging.project_package(package, json.loads(self.lock([package]).read_text()), self.root, self.root / "out")

    def test_missing_dependency_and_cycle_fail(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"})
        with self.assertRaisesRegex(ValueError, "Missing locked dependency"):
            unity_packaging.validate_manifest(json.loads(self.lock([self.package(dependencies=["Missing"])]).read_text()))
        with self.assertRaisesRegex(ValueError, "Self-dependency"):
            unity_packaging.validate_manifest(json.loads(self.lock([self.package(dependencies=["Example"])]).read_text()))

    def test_manifest_requires_explicit_profile_and_complete_lock(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"})
        with self.assertRaisesRegex(ValueError, "TFM"):
            unity_packaging.validate_manifest({"schemaVersion": 1, "tfm": "net8.0", "packages": [self.package()]})
        with self.assertRaisesRegex(ValueError, "non-empty"):
            unity_packaging.validate_manifest({"schemaVersion": 1, "tfm": "net10.0", "packages": []})

    def test_cli_rejects_output_outside_ignored_artifacts(self):
        self.make_nupkg("Example", "1.0.0", {"lib/net10.0/Example.dll": b"assembly"})
        lock = self.lock([self.package()])
        output = ROOT / "modules/should-not-write"
        result = subprocess.run([sys.executable, str(TOOL), str(lock), "--output", str(output)], cwd=ROOT, capture_output=True, text=True)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("ignored artifacts", result.stderr)
        self.assertFalse(output.exists())


if __name__ == "__main__":
    unittest.main()
