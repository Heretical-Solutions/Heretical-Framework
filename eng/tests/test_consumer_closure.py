import importlib.util
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location(
    "consumer_closure", ROOT / "eng" / "consumer-closure.py"
)
consumer_closure = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(consumer_closure)

# The consumer project is generated inside the verification script; read its
# direct PackageReference set from that single source so the test tracks it.
CONSUMER_SCRIPT = ROOT / "eng" / "verify-github-consumer.sh"
MANIFEST = json.loads(
    (ROOT / "packaging" / "release-manifest.json").read_text(encoding="utf-8")
)
MANIFEST_IDS = {entry["id"] for entry in MANIFEST["packages"]}


def direct_ids():
    text = CONSUMER_SCRIPT.read_text(encoding="utf-8")
    return re.findall(r'<PackageReference Include="([^"]+)"', text)


class DerivedClosureTests(unittest.TestCase):
    def test_closure_is_sorted(self):
        closure = consumer_closure.derive_closure(direct_ids())
        self.assertEqual(closure, sorted(closure))

    def test_closure_includes_promoted_impl_dependencies(self):
        closure = set(consumer_closure.derive_closure(direct_ids()))
        self.assertIn("HereticalSolutions.Metadata", closure)
        self.assertIn("HereticalSolutions.Math.Helpers", closure)

    def test_closure_is_subset_of_manifest(self):
        closure = set(consumer_closure.derive_closure(direct_ids()))
        self.assertTrue(closure <= MANIFEST_IDS)

    def test_every_direct_package_is_in_manifest(self):
        for package_id in direct_ids():
            self.assertIn(package_id, MANIFEST_IDS)

    def test_unknown_direct_package_is_rejected(self):
        with self.assertRaises(RuntimeError):
            consumer_closure.derive_closure(direct_ids() + ["HereticalSolutions.NotReal"])


if __name__ == "__main__":
    unittest.main()
