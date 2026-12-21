import importlib.util
import io
import json
from pathlib import Path
import sys
import tempfile
import types
import unittest
from contextlib import redirect_stdout, redirect_stderr

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("feed_versions", ROOT / "eng/feed_versions.py")
feed_versions = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(feed_versions)


class DecisionTests(unittest.TestCase):
    def test_decide_publishes_new_version(self):
        self.assertEqual(feed_versions.decide("0.1.0-alpha.2", ["0.1.0-alpha.1"]), "publish")

    def test_decide_skips_exact_published_version(self):
        self.assertEqual(feed_versions.decide("0.1.0-alpha.1", ["0.1.0-alpha.1"]), "skip")

    def test_decide_is_case_insensitive(self):
        self.assertEqual(feed_versions.decide("0.1.0-Alpha.1", ["0.1.0-alpha.1"]), "skip")

    def test_decide_publishes_when_feed_empty(self):
        self.assertEqual(feed_versions.decide("0.1.0-alpha.1", []), "publish")


class MockFeedTests(unittest.TestCase):
    def test_mock_lookup_is_case_insensitive(self):
        mock = {"HereticalSolutions.A": ["0.1.0-alpha.1"]}
        self.assertEqual(
            feed_versions.published_from_mock(mock, "hereticalsolutions.a"),
            {"0.1.0-alpha.1"},
        )

    def test_mock_missing_id_is_empty(self):
        self.assertEqual(feed_versions.published_from_mock({}, "Unknown"), set())

    def test_mock_default_key(self):
        self.assertEqual(
            feed_versions.published_from_mock({"*": ["9.9.9"]}, "Anything"), {"9.9.9"}
        )


class PaginationTests(unittest.TestCase):
    def test_collect_versions_follows_next_link(self):
        pages = {
            "u1": ([{"name": "1.0.0"}, {"name": "2.0.0"}], '<https://api/p2>; rel="next"'),
            "https://api/p2": ([{"name": "3.0.0"}], None),
        }
        self.assertEqual(
            feed_versions.collect_versions("u1", lambda url: pages[url]),
            {"1.0.0", "2.0.0", "3.0.0"},
        )

    def test_collect_versions_404_is_empty(self):
        self.assertEqual(feed_versions.collect_versions("u1", lambda url: (None, None)), set())

    def test_collect_versions_skips_unnamed_entries(self):
        pages = {"u1": ([{"name": "1.0.0"}, {"id": 5}], None)}
        self.assertEqual(feed_versions.collect_versions("u1", lambda url: pages[url]), {"1.0.0"})


class ConflictTests(unittest.TestCase):
    def test_detects_409(self):
        self.assertTrue(feed_versions.is_duplicate_conflict("Response status code does not indicate success: 409 (Conflict)."))

    def test_detects_already_exists(self):
        self.assertTrue(feed_versions.is_duplicate_conflict("The version 1.0.0 already exists."))

    def test_generic_error_is_not_a_conflict(self):
        self.assertFalse(feed_versions.is_duplicate_conflict("401 Unauthorized"))

    def test_push_success(self):
        runner = lambda *a, **k: types.SimpleNamespace(returncode=0, stdout="OK", stderr="")
        self.assertEqual(feed_versions.push_package("x.nupkg", "feed", "tok", runner=runner)[0], "published")

    def test_push_duplicate_is_a_skip(self):
        runner = lambda *a, **k: types.SimpleNamespace(returncode=1, stdout="", stderr="409 Conflict: already exists")
        self.assertEqual(feed_versions.push_package("x.nupkg", "feed", "tok", runner=runner)[0], "skipped")

    def test_push_generic_failure_raises(self):
        runner = lambda *a, **k: types.SimpleNamespace(returncode=1, stdout="", stderr="401 Unauthorized")
        with self.assertRaises(feed_versions.FeedError):
            feed_versions.push_package("x.nupkg", "feed", "tok", runner=runner)


class MainDryRunTests(unittest.TestCase):
    def setUp(self):
        (ROOT / "artifacts").mkdir(parents=True, exist_ok=True)
        self.temp = tempfile.TemporaryDirectory(dir=ROOT / "artifacts")
        self.root = Path(self.temp.name)
        self.version = "0.1.0-alpha.1"
        self.packages = self.root / "packages"
        self.packages.mkdir()
        self.manifest = self.root / "release-manifest.json"
        payload = {
            "version": self.version,
            "owner": "Heretical-Solutions",
            "packages": [
                {"id": "HereticalSolutions.A", "version": self.version, "project": "modules/A"},
                {"id": "HereticalSolutions.B", "version": self.version, "project": "modules/B"},
            ],
        }
        self.manifest.write_text(json.dumps(payload), encoding="utf-8")
        for item in payload["packages"]:
            (self.packages / f"{item['id']}.{self.version}.nupkg").write_text("x", encoding="utf-8")

    def tearDown(self):
        self.temp.cleanup()

    def run_main(self, *extra, feed_state):
        mock = self.root / "feed.json"
        mock.write_text(json.dumps(feed_state), encoding="utf-8")
        argv = [
            "--manifest", str(self.manifest),
            "--version", self.version,
            "--packages-dir", str(self.packages),
            "--feed-state-file", str(mock),
            *extra,
        ]
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = feed_versions.main(argv)
        return code, out.getvalue(), err.getvalue()

    def test_dry_run_reports_publish_and_skip(self):
        code, out, _ = self.run_main("--dry-run", feed_state={"hereticalsolutions.a": [self.version]})
        self.assertEqual(code, 0)
        self.assertIn("would skip", out)
        self.assertIn("would publish", out)
        self.assertIn("would-publish=1 would-skip=1 failed=0", out)

    def test_dry_run_missing_package_fails(self):
        (self.packages / f"HereticalSolutions.B.{self.version}.nupkg").unlink()
        code, out, _ = self.run_main("--dry-run", feed_state={})
        self.assertEqual(code, 1)
        self.assertIn("FAILED", out)
        self.assertIn("failed=1", out)

    def test_version_mismatch_is_rejected(self):
        argv = [
            "--manifest", str(self.manifest),
            "--version", "9.9.9",
            "--packages-dir", str(self.packages),
            "--dry-run",
        ]
        with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
            with self.assertRaises(feed_versions.FeedError):
                feed_versions.main(argv)


if __name__ == "__main__":
    unittest.main()
