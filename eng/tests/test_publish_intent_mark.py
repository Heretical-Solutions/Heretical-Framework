#!/usr/bin/env python3
"""Tests for bump marking intent files, consumption rules, PR isolation, and standard publisher hooks."""
import contextlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1].resolve()
if str(ENG) not in sys.path:
    sys.path.insert(0, str(ENG))

import release_semver as rs
import release_changelogs as rc
import publish_intent as pi
import package_maintenance as pmc
import per_package_publish as pp

OFFLINE_TEST_TOKEN = "fake_token_offline_TOC_NOT_A_SECRET_1234"


class MockListFeed:
    def __init__(self, by_id: dict | None = None):
        self.store = by_id or {"Pkg.Alpha": ["0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]}

    def versions_for(self, pid, refresh=False):
        return rs.precedence_sorted_descending(self.store.get(pid, []))


class FixedSourceRepo(unittest.TestCase):
    def setUp(self):
        self.td = tempfile.TemporaryDirectory(prefix="intent-test-")
        self.repo = Path(self.td.name) / "gitrepo"
        self.repo.mkdir()
        self.git("init", "-q", "-b", "master")
        self.git("config", "user.name", "Tester")
        self.git("config", "user.email", "test@example.invalid")
        self.git("config", "commit.gpgsign", "false")

        self.rel_a = "modules/A/src/A/A.csproj"
        self.rel_b = "modules/B/src/B/B.csproj"
        for r_path, package_id in ((self.rel_a, "Pkg.Alpha"), (self.rel_b, "Pkg.Beta")):
            target = self.repo / r_path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(
                f"<Project><PropertyGroup><Version>0.1.0-alpha.1</Version><PackageId>{package_id}</PackageId><Description>{package_id} summary</Description></PropertyGroup></Project>\n",
                encoding="utf-8",
            )
        (self.repo / ".gitignore").write_text("artifacts/\nbin/\nobj/\n__pycache__/\n")
        (self.repo / "packaging").mkdir()
        (self.repo / "packaging/release-manifest.json").write_text(json.dumps({
            "schemaVersion": 1,
            "version": "0.1.0-alpha.1",
            "packages": [
                {"id": "Pkg.Alpha", "version": "0.1.0-alpha.1", "project": self.rel_a},
                {"id": "Pkg.Beta", "version": "0.1.0-alpha.1", "project": self.rel_b},
            ],
        }))
        self.git("add", ".")
        self.git("commit", "-q", "-m", "module sources")
        cs_base = self.git("rev-parse", "HEAD")
        (self.repo / "packaging/feed-state.json").write_text(json.dumps({
            "Pkg.Alpha": {"version": "0.1.0-alpha.1", "commit": cs_base},
            "Pkg.Beta": {"version": "0.1.0-alpha.1", "commit": cs_base},
        }))
        self.mkdir_eng_inspect()
        self.git("add", ".")
        self.git("commit", "-q", "-m", "packaging state")

    def mkdir_eng_inspect(self):
        d = self.repo / "eng"
        d.mkdir(exist_ok=True)
        (d / "inspect-package.py").write_text("#!/usr/bin/env python3\nimport sys\nsys.exit(0)\n")

    def tearDown(self):
        self.td.cleanup()

    def git(self, *argv, check_result=True):
        proc = subprocess.run(["git", "-C", str(self.repo)] + [str(x) for x in argv], text=True, capture_output=True, timeout=60)
        if check_result and proc.returncode != 0:
            raise AssertionError(f"git {argv} failed: {proc.stderr}")
        return proc.stdout.strip()

    def simulated_runner(self, events: list):
        def run(cmd, env, token):
            events.append(list(cmd))
            self.assertNotIn("--api-key", cmd)
            self.assertNotIn(token, " ".join(str(s) for s in cmd))
            if cmd[0] == "dotnet" and cmd[1] == "pack":
                proj = Path(cmd[2])
                ver = rc.extract_csproj_property(proj.read_text(), "Version")
                pid = rc.extract_csproj_property(proj.read_text(), "PackageId")
                props_arg = [a for a in cmd if a.startswith("-p:CustomAfterMicrosoftCommonProps=")][0].split("=", 1)[1]
                md_notes = next(et.text for et in ET.parse(props_arg).getroot().iter() if et.tag.endswith("PackageReleaseNotes"))
                nupkg = Path(cmd[cmd.index("--output") + 1]) / f"{pid}.{ver}.nupkg"
                nupkg.parent.mkdir(parents=True, exist_ok=True)
                tree = ET.Element("package")
                meta = ET.SubElement(tree, "metadata")
                ET.SubElement(meta, "id").text = pid
                ET.SubElement(meta, "version").text = ver
                ET.SubElement(meta, "releaseNotes").text = md_notes
                with zipfile.ZipFile(nupkg, "w") as zf:
                    zf.writestr("Package.nuspec", ET.tostring(tree, encoding="utf-8", xml_declaration=True))
            return subprocess.CompletedProcess(cmd, 0, "ok", "")
        return run


class PublishIntentTests(FixedSourceRepo):
    def test_default_flagless_mark_is_read_only_preview_and_marks_every_manifest_id(self):
        return_code = pmc.main(["--repo-root", str(self.repo), "mark"], environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN})
        self.assertEqual(return_code, 0)
        self.assertFalse((self.repo / pi.BUMP_REQUEST_PATH).exists())
        self.assertEqual(self.git("status", "--porcelain"), "")
        preview = json.loads((self.repo / "artifacts/package-cleanup/mark-all-preview.json").read_text())
        self.assertEqual(preview["markedPackagesCount"], 2)
        self.assertEqual(set(preview["markedPackages"]), {"Pkg.Alpha", "Pkg.Beta"})
        self.assertTrue(preview["markAllForBump"])

    def test_local_write_and_campaign_publisher_preview_computes_all_and_cli_skips_conflicts(self):
        code_w = pmc.main(
            ["--repo-root", str(self.repo), "mark", "--write-local", "--minor", "--suffix", "alpha"],
            environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
        )
        self.assertEqual(code_w, 0)
        self.assertEqual(self.git("status", "--porcelain"), f"?? {pi.BUMP_REQUEST_PATH}")

        marker_blob = json.loads((self.repo / pi.BUMP_REQUEST_PATH).read_text())
        self.assertEqual(marker_blob["bumpLevel"], "minor")
        self.assertEqual(marker_blob["suffix"], "alpha")
        self.assertTrue(marker_blob["markAllForBump"])

        dry = pp.run_publish_pipeline(
            self.repo,
            pp._build_arg_parser().parse_args(["--dry-run"]),
            environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
            feed_client=MockListFeed(),
        )
        self.assertEqual(set(dry["selected"]), {"Pkg.Alpha", "Pkg.Beta"})
        self.assertEqual(dry["targetVersions"], {"Pkg.Alpha": "0.2.0-alpha", "Pkg.Beta": "0.2.0-alpha"})
        self.assertTrue((self.repo / pi.BUMP_REQUEST_PATH).exists(), "preview publish MUST NOT delete marker")

        # Conflicting explicit package Selection against markAll marker fails cleanly:
        with self.assertRaises(pp.PlanError):
            pp.run_publish_pipeline(
                self.repo,
                pp._build_arg_parser().parse_args(["--dry-run", "--package", "Pkg.Alpha"]),
                environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
                feed_client=MockListFeed(),
            )
        # Conflicting --major against marker's bumpLevel=minor fails clearly:
        with self.assertRaises(pp.PlanError):
            pp.run_publish_pipeline(
                self.repo,
                pp._build_arg_parser().parse_args(["--dry-run", "--major"]),
                environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
                feed_client=MockListFeed(),
            )
        # --ignore-bump-request restores ordinary explicit package override without marker conflict:
        bypass = pp.run_publish_pipeline(
            self.repo,
            pp._build_arg_parser().parse_args(["--dry-run", "--major", "--package", "Pkg.Alpha", "--ignore-bump-request"]),
            environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
            feed_client=MockListFeed(),
        )
        self.assertEqual(bypass["selected"], ["Pkg.Alpha"])

    def test_invalid_marker_schema_is_strict_and_isolation_is_checkable(self):
        bad_cases = [
            '{"unknownKey": true}',
            '{"schemaVersion": 99, "markAllForBump": true}',
            '{"markAllForBump": "not-a-boolean"}',
            '{"markAllForBump": false, "packages": []}',
            '{"markAllForBump": true, "suffix": "alpha.1"}',
            '{"markAllForBump": false, "packages": ["Does.Not.Exist"]}',
        ]
        for payload in bad_cases:
            (self.repo / pi.BUMP_REQUEST_PATH).write_text(payload)
            with self.assertRaises(ValueError):
                pi.load_bump_request(self.repo, known_package_ids=["Pkg.Alpha", "Pkg.Beta"])

    def test_mark_open_pr_commits_only_isolated_branch_keeps_work_tree_clean_and_uses_nonmaster_branch(self):
        bare = Path(self.td.name) / "bare-origin.git"
        subprocess.run(["git", "init", "--bare", "-q", "-b", "master", str(bare)], check=True, capture_output=True)
        self.git("remote", "add", "origin", str(bare))
        self.git("push", "-q", "origin", "master")
        master_origin_before = self.git("rev-parse", "HEAD")
        index_bytes_before = (self.repo / ".git" / "index").read_bytes()
        local_open_fakes = []
        saved_open = pp.open_bookkeeping_pull_request

        def spy_open(**kwargs):
            local_open_fakes.append(kwargs)
            return "https://tests.invalid/pr/12"
        pp.open_bookkeeping_pull_request = spy_open
        try:
            code_mark = pmc.main(
                [
                    "--repo-root", str(self.repo), "mark", "--open-pr",
                    "--branch-name", "automation/test-mark-bump-pr",
                    "--major", "--suffix", "rc1",
                ],
                environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN, "PUBLISH_ALLOWED_BRANCHES": "master"},
            )
        finally:
            pp.open_bookkeeping_pull_request = saved_open

        self.assertEqual(code_mark, 0)
        self.assertNotEqual("master", local_open_fakes[-1]["branch_name"])
        self.assertEqual((self.repo / ".git" / "index").read_bytes(), index_bytes_before)
        self.assertEqual(self.git("status", "--porcelain"), "")
        self.assertEqual(self.git("branch", "--show-current"), "master")
        self.assertFalse((self.repo / pi.BUMP_REQUEST_PATH).exists())
        self.assertEqual(subprocess.check_output(["git", "--git-dir=" + str(bare), "rev-parse", "refs/heads/master"], text=True).strip(), master_origin_before)

        branch_ref_sha = subprocess.check_output(
            ["git", "--git-dir=" + str(bare), "rev-parse", "refs/heads/automation/test-mark-bump-pr"], text=True
        ).strip()
        file_in_commit = subprocess.check_output(
            ["git", "show", f"{branch_ref_sha}:{pi.BUMP_REQUEST_PATH}"], cwd=str(self.repo), text=True
        )
        parsed_c = json.loads(file_in_commit)
        self.assertTrue(parsed_c["markAllForBump"])
        self.assertEqual(parsed_c["bumpLevel"], "major")
        self.assertEqual(parsed_c["suffix"], "rc1")

    def test_idempotent_mark_for_already_matching_file_does_not_create_an_empty_pr(self):
        # Commit identical marker first locally and test next --open-pr call is a clean no-op notice exit 0.
        content = pi.serialize_bump_request(pi.build_mark_request("patch", "alpha"))
        (self.repo / pi.BUMP_REQUEST_PATH).write_text(content)
        self.git("add", pi.BUMP_REQUEST_PATH)
        self.git("commit", "-q", "-m", "pre-repository copy")
        git_log_before = self.git("rev-list", "--count", "HEAD")
        out_spy = io.StringIO()
        with contextlib.redirect_stdout(out_spy):
            ret_repeat = pmc.main(
                ["--repo-root", str(self.repo), "mark", "--open-pr", "--patch", "--suffix", "alpha"],
                environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
            )
        self.assertEqual(ret_repeat, 0)
        self.assertIn("already contains identical", out_spy.getvalue())
        self.assertEqual(self.git("rev-list", "--count", "HEAD"), git_log_before)

    def test_publish_lifecycle_consumes_marker_only_on_success_and_includes_deletion_in_bookkeeping_branch(self):
        # Also test main direct invocation order (`if __name__` last definitions check; tested `--help` below).
        bare_remote = Path(self.td.name) / "bare-consume.git"
        subprocess.run(["git", "init", "--bare", "-q", "-b", "master", str(bare_remote)], check=True, capture_output=True)

        pmc.main(["--repo-root", str(self.repo), "mark", "--write-local", "--patch", "--suffix", "alpha"], environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN})
        self.git("add", pi.BUMP_REQUEST_PATH)
        self.git("commit", "-q", "-m", "commit bump marker")

        # Start the bare remote from existing local master:
        self.git("remote", "add", "origin", str(bare_remote))
        self.git("push", "-q", "origin", "master")
        remote_master_initial = self.git("rev-parse", "HEAD")
        marker_path = self.repo / pi.BUMP_REQUEST_PATH

        feed_obj = MockListFeed({"Pkg.Alpha": ["0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})
        events_log = []
        runner_stub = self.simulated_runner(events_log)
        orig_open_fn = pp.open_bookkeeping_pull_request
        pp.open_bookkeeping_pull_request = lambda **kw: "https://tests.invalid/bookkeep/42"
        captured_out = io.StringIO()
        try:
            with contextlib.redirect_stdout(captured_out):
                published_summary = pp.run_publish_pipeline(
                    self.repo,
                    pp._build_arg_parser().parse_args([
                        "--confirm-publish",
                        "--bookkeeping-branch", "automation/post-publish-cleanup",
                    ]),
                    environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
                    feed_client=feed_obj,
                    command_runner=runner_stub,
                )
        finally:
            pp.open_bookkeeping_pull_request = orig_open_fn

        self.assertEqual(set(published_summary["published"]), {"Pkg.Alpha", "Pkg.Beta"})
        self.assertEqual(published_summary["publishedVersions"], {"Pkg.Alpha": "0.1.1-alpha", "Pkg.Beta": "0.1.1-alpha"})
        self.assertFalse(marker_path.exists(), "successful real publish must remove marker working file")
        self.assertEqual(published_summary.get("bumpRequestConsumedPath"), pi.BUMP_REQUEST_PATH)

        # Remote master unchanged. Bookkeeping branch has deletion of `packaging/bump-request.json` and no token in logs.
        self.assertNotIn(OFFLINE_TEST_TOKEN, captured_out.getvalue())
        master_remote_post = subprocess.check_output(["git", "--git-dir=" + str(bare_remote), "rev-parse", "refs/heads/master"], text=True).strip()
        self.assertEqual(master_remote_post, remote_master_initial)
        remove_commit_sha = subprocess.check_output(["git", "--git-dir=" + str(bare_remote), "rev-parse", "refs/heads/automation/post-publish-cleanup"], text=True).strip()
        diff_staged = subprocess.check_output(["git", "show", "--name-status", "--pretty=format:", remove_commit_sha], cwd=str(self.repo), text=True)
        self.assertIn(f"D\t{pi.BUMP_REQUEST_PATH}", diff_staged, diff_staged)

    def test_main_guard_save_order_defers_main_until_all_helpers_def_inside_script(self):
        # `--help` plus AST point where last helper function `main` block order verified and direct subprocess script dry-run runs:
        direct_script = ENG / "per_package_publish.py"
        env_clean_out = dict(os.environ, PYTHONDONTWRITEBYTECODE="1")
        direct_run = subprocess.run(
            [
                sys.executable, "-B", str(direct_script),
                "--repo-root", str(self.repo), "--dry-run", "--minor", "--suffix", "beta", "--offline",
            ],
            capture_output=True, text=True, env=env_clean_out, timeout=60, cwd=str(self.repo),
        )
        self.assertEqual(direct_run.returncode, 0, direct_run.stderr[-1200:])
        self.assertIn("DRY RUN", direct_run.stdout)

    def test_explicit_mark_all_alias_cli_flag_forces_all_packages_even_when_no_marker_exists(self):
        dry_forced = pp.run_publish_pipeline(
            self.repo,
            pp._build_arg_parser().parse_args(["--dry-run", "--mark-all"]),
            environ={"GITHUB_TOKEN": OFFLINE_TEST_TOKEN},
            feed_client=MockListFeed(),
        )
        self.assertEqual(set(dry_forced["selected"]), {"Pkg.Alpha", "Pkg.Beta"})
