#!/usr/bin/env python3
"""Integration/unit tests for unified per_package_publish SemVer + changelogs + execution gates."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1]
if str(ENG) not in sys.path:
    sys.path.insert(0, str(ENG))

import per_package_publish as pp  # noqa: E402
import release_changelogs as rc  # noqa: E402
import release_semver as rs  # noqa: E402


class GateGuardedTests(unittest.TestCase):
    def test_cli_rejects_conflicting_bump_flags_with_exit_code_2(self):
        publisher_script = Path(__file__).resolve().parents[1] / "per_package_publish.py"
        for pair in (("--major", "--minor"), ("--minor", "--patch"), ("--version", "1.0.0", "--minor")):
            proc = subprocess.run(
                [sys.executable, "-B", str(publisher_script), *pair, "--dry-run", "--offline"],
                capture_output=True, text=True, timeout=30,
            )
            self.assertEqual(proc.returncode, 2, f"CLI {pair} must fail as conflict, got {proc.stdout} {proc.stderr}")
            self.assertIn("error:", proc.stderr.lower())


class _TempGitEnvironmentMixin(unittest.TestCase):
    def setUp(self):
        self._outer_tmp = tempfile.mkdtemp(prefix="hp-test-run-")
        self._prior_tempdir = tempfile.tempdir
        tempfile.tempdir = self._outer_tmp
        self.root = Path(tempfile.mkdtemp(prefix="repo-", dir=self._outer_tmp)).resolve()
        self._make_git("init", "-q", "-b", "master")
        self._make_git("config", "user.email", "test@example.invalid")
        self._make_git("config", "user.name", "Release Test")

        self.pkg_a_dir = self.root / "modules/Foo/src/HereticalSolutions.Foo"
        self.pkg_b_dir = self.root / "modules/Bar/src/HereticalSolutions.Bar"
        self.pkg_a_dir.mkdir(parents=True)
        self.pkg_b_dir.mkdir(parents=True)
        self.rel_a = "modules/Foo/src/HereticalSolutions.Foo/Foo.csproj"
        self.rel_b = "modules/Bar/src/HereticalSolutions.Bar/Bar.csproj"
        self.cs_a = self.root / self.rel_a
        self.cs_b = self.root / self.rel_b

        self._write_cs(self.cs_a, "Pkg.Alpha", "0.1.0-alpha.1.1", "Alpha tooling for objects.")
        self._write_cs(
            self.cs_b, "Pkg.Beta", "0.1.0-alpha.1", "Beta dependent component.",
            '<ItemGroup><ProjectReference Include="../../../Foo/src/HereticalSolutions.Foo/Foo.csproj" /></ItemGroup>',
        )
        (self.root / ".gitignore").write_text("artifacts/\nbin/\nobj/\n")
        (self.root / "packaging").mkdir()
        (self.root / "packaging/release-manifest.json").write_text(json.dumps({
            "schemaVersion": 1,
            "version": "0.1.0-alpha.1",
            "packages": [
                {"id": "Pkg.Alpha", "version": "0.1.0-alpha.1", "project": self.rel_a},
                {"id": "Pkg.Beta", "version": "0.1.0-alpha.1", "project": self.rel_b},
            ],
        }, indent=2))
        (self.root / "eng").mkdir()
        (self.root / "eng/inspect-package.py").write_text(
            "#!/usr/bin/env python3\n"
            "import sys\n"
            "assert '--expect-version' in sys.argv, 'expect--version flag must be passed by publisher'\n"
            "assert (len(sys.argv) > sys.argv.index('--expect-version') + 1)\n"
        )
        self._make_git("add", ".")
        self._make_git("commit", "-q", "-m", "initial package sources")
        baseline = self._make_git("rev-parse", "HEAD")
        (self.root / "packaging/feed-state.json").write_text(json.dumps({
            "Pkg.Alpha": {"version": "0.1.0-alpha.1.1", "commit": baseline},
            "Pkg.Beta": {"version": "0.1.0-alpha.1", "commit": baseline},
        }, indent=2))
        self._make_git("add", ".")
        self._make_git("commit", "-q", "-m", "publish bookkeeping baseline")

        # Introduce real source change ONLY on packages matching test intentions per-test helper:
        self.feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1.1", "0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})

    def tearDown(self):
        tempfile.tempdir = self._prior_tempdir
        shutil.rmtree(self._outer_tmp, ignore_errors=True)

    def _make_git(self, *args) -> str:
        proc = subprocess.run(["git", "-C", str(self.root), *args], capture_output=True, text=True, check=True)
        return proc.stdout.strip()

    def _write_cs(self, path, pid, ver, desc, extra=""):
        path.write_text(
            f'<Project>\n  <PropertyGroup>\n    <Version>{ver}</Version>\n'
            f'    <PackageId>{pid}</PackageId>\n    <Description>{desc}</Description>\n  </PropertyGroup>\n'
            f'  {extra}\n</Project>\n',
            encoding="utf-8",
        )

    def args(self, argv):
        return pp._build_arg_parser().parse_args(argv)

    def test_dependency_ordering_uses_project_reference_cSharp_files(self):
        specs, _ = pp.load_package_specs(self.root)
        adj = pp.project_reference_graph(self.root, specs)
        self.assertIn("Pkg.Alpha", adj["Pkg.Beta"])
        self.assertNotIn("Pkg.Beta", adj["Pkg.Alpha"])
        order = pp.topological_ids({"Pkg.Beta", "Pkg.Alpha"}, adj)
        self.assertEqual(order, ["Pkg.Alpha", "Pkg.Beta"])

        # Cycle detection fails closed, not infinite loop.
        adj["Pkg.Alpha"].add("Pkg.Beta")
        with self.assertRaises(pp.PlanError):
            pp.topological_ids({"Pkg.Beta", "Pkg.Alpha"}, adj)

    def test_version_or_description_only_changes_do_not_spam_every_package_but_description_does(self):
        # Pure version sync commit -> nothing selected in automatic mode.
        text_b = self.cs_b.read_text(encoding="utf-8")
        self.cs_b.write_text(text_b.replace("<Version>0.1.0-alpha.1</Version>", "<Version>0.1.0-alpha.1.4</Version>", 1), encoding="utf-8")
        # Commit version line change + run dry-run (no description change!). Should skip because Version line only.
        self._make_git("commit", "-q", "-am", "bump version only")
        dry = pp.run_publish_pipeline(self.root, self.args(["--dry-run"]), environ={"GITHUB_TOKEN": "fake"}, feed_client=self.feed)
        self.assertEqual(dry["selected"], [], dry)

        # Change ONLY <Description> (not Version): must trigger package Beta.
        self._write_cs(self.cs_b, "Pkg.Beta", "0.1.0-alpha.1.4", "Updated beta component summary with FPS telemetry.")
        self._make_git("commit", "-q", "-am", "docs: clarify description of beta package")
        dry2 = pp.run_publish_pipeline(self.root, self.args(["--dry-run"]), environ={"GITHUB_TOKEN": "fake"}, feed_client=self.feed)
        self.assertIn("Pkg.Beta", dry2["selected"], dry)

        # Patch default from highest feed bumping from record `0.1.0-alpha.1` gives `0.1.1` (dropping alpha, core increments!).
        self.assertEqual(dry2["targetVersions"].get("Pkg.Beta"), "0.1.1", dry2["targetVersions"])

    def test_unknown_package_id_refused_and_dry_run_never_touches_state(self):
        before = {p.as_posix(): p.read_bytes() for p in (self.cs_a, self.cs_b, self.root / "packaging/feed-state.json", self.root / "packaging/release-manifest.json")}
        with self.assertRaises(pp.PlanError):
            pp.run_publish_pipeline(self.root, self.args(["--dry-run", "--package", "Does.Not.Exist"]), environ={"GITHUB_TOKEN": "x"}, feed_client=self.feed)
        for path_str, content in before.items():
            self.assertEqual(Path(path_str).read_bytes(), content, f"dry run must not modify {path_str}")
        proc_after = subprocess.run(["git", "-C", str(self.root), "status", "--porcelain"], capture_output=True, text=True)
        self.assertEqual(proc_after.stdout.strip(), "")

    def test_semi_auth_failure_halts_before_any_command_execution(self):
        class AuthBoomFeed:
            def versions_for(self, pid, refresh=False):
                raise rs.FeedAuthError("denied (redacted)")

        returned_commands = []
        with self.assertRaises(rs.FeedAuthError):
            pp.run_publish_pipeline(
                self.root, self.args(["--confirm-publish", "--package", "Pkg.Alpha", "--allow-dirty", "--allowed-branches", "master"]),
                environ={"GITHUB_TOKEN": "tok"}, feed_client=AuthBoomFeed(),
                command_runner=lambda *a: returned_commands.append(a),
            )
        # No package should be packed/pushed before feed queries complete base.
        self.assertFalse(any(isinstance(c[0], list) and len(c[0]) > 1 and c[0][0] == "dotnet" and c[0][1] == "nuget" and "push" in c[0] for c in returned_commands if isinstance(c[0], list)))


class FakeSemVerFeed:
    def __init__(self, initial):
        self.store = {k: list(v) for k, v in initial.items()}

    def versions_for(self, package_id, refresh=False):
        if package_id not in self.store:
            return []
        return rs.precedence_sorted_descending(self.store[package_id])


class ExecutionAndPackIntegrityTests(_TempGitEnvironmentMixin):
    def _install_fake_executor(self):
        events = []
        self.events = events

        def runner(cmd, env, token):
            assert token not in " ".join(str(s) for s in cmd), "token must never appear in subprocess argv"
            cred_file = env.get("RestoreConfigFile")
            self.assertIsNotNone(cred_file)
            self.assertTrue(Path(cred_file).is_file(), "isolated RestoreConfigFile must exist during commands")
            record = [x for x in cmd]
            events.append(record)
            if cmd[0] == "dotnet" and len(cmd) > 1 and cmd[1] == "pack":
                proj = Path(cmd[2])
                pkgid = rc.extract_csproj_property(proj.read_text(), "PackageId")
                version = rc.extract_csproj_property(proj.read_text(), "Version")
                out_path = Path(cmd[cmd.index("--output") + 1]) / f"{pkgid}.{version}.nupkg"
                props_path_arg = next((a.split("=", 1)[1] for a in cmd if a.startswith("-p:CustomAfterMicrosoftCommonProps=")), "")
                assert props_path_arg and Path(props_path_arg).is_file(), "expected MSBuild props file path in pack switches"
                assert not any("\n" in str(x) for x in cmd if str(x).startswith('-p:')), "no MSBuild -p: switch may contain newlines"
                notes_tree = ET.fromstring(Path(props_path_arg).read_text(encoding="utf-8"))
                notes_raw = "".join(next(el for el in notes_tree.iter() if el.tag.rsplit("}", 1)[-1] == "PackageReleaseNotes").itertext())
                xml_doc = ET.Element("package", xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd")
                metadata = ET.SubElement(xml_doc, "metadata")
                ET.SubElement(metadata, "id").text = pkgid
                ET.SubElement(metadata, "version").text = version
                ET.SubElement(metadata, "releaseNotes").text = notes_raw
                ET.indent(xml_doc)
                with zipfile.ZipFile(out_path, "w") as z:
                    z.writestr(f"{pkgid}.nuspec", ET.tostring(xml_doc, encoding="utf-8", xml_declaration=True))
                # Intra-repo dep version correctness check: if csproj B packs, its ProjectReference target A's
                # csproj <Version> must equal target selected version (not -p:Version global corruption).
                nonlocal_has_global_version_flag = any(a == "-p:Version" or a.startswith("-p:Version=") or a.startswith("-p:PackageVersion=") for a in cmd)
                assert not nonlocal_has_global_version_flag, f"Global version override passed into project pack!::{cmd}"
            return subprocess.CompletedProcess(cmd, 0, "ok", "")

        self.runner = runner

    def test_full_publish_orders_dependencies_bumps_patch_by_default_and_persists_changelogs_and_secrets_gone(self):
        self._install_fake_executor()
        # Real source changes on BOTH A and B so both bump.
        (self.pkg_a_dir / "NewFeature.cs").write_text("public sealed class FeatureA {}\n")
        (self.pkg_b_dir / "Consumer.cs").write_text("public sealed class ConsumerB {}\n")
        self._make_git("add", ".")
        self._make_git("commit", "-q", "-m", "feat: plugin-facing alpha & beta changes")
        # This time let A change first and B unchanged to test non-published <Version> restore!
        # Restore B source files to baseline state of feed-state commit except commit history not change A:
        # Reset B's only user file by scoring baseline commit before base: skip B via --package Alpha only.
        feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})
        env = {"GITHUB_TOKEN": "fake-token-value-1234567"}

        summary = pp.run_publish_pipeline(
            self.root,
            self.args(["--confirm-publish", "--package", "Pkg.Alpha"]),
            environ=env,
            feed_client=feed,
            command_runner=self.runner,
        )
        self.assertEqual(summary["published"], ["Pkg.Alpha"])
        self.assertEqual(summary["publishedVersions"]["Pkg.Alpha"], "0.1.1")

        # Pack then inspect BEFORE push; no --api-key on push; push uses --configfile.
        push_indices = [i for i, c in enumerate(self.events) if c[0] == "dotnet" and len(c) > 2 and c[1:3] == ["nuget", "push"]]
        inspect_indices = [i for i, c in enumerate(self.events) if c[0] != "dotnet" and "inspect-package.py" in " ".join(c)]
        pack_indices = [i for i, c in enumerate(self.events) if c[0] == "dotnet" and len(c) > 1 and c[1] == "pack"]
        self.assertEqual(len(push_indices), 1, self.events)
        self.assertTrue(pack_indices and inspect_indices)
        self.assertLess(max(pack_indices), push_indices[0], "all packs before first upload")
        # Strong semantic order:
        first_push = push_indices[0]
        self.assertTrue(all(i < first_push for i in inspect_indices))
        push_cmd = self.events[push_indices[0]]
        self.assertIn("--configfile", push_cmd)
        self.assertNotIn("--api-key", push_cmd)
        self.assertNotIn("--force", push_cmd)

        # Non-selected Pkg.Beta csproj untouched on disk back to exact original.
        state_now = pp.load_feed_state(self.root)
        self.assertEqual(state_now["Pkg.Alpha"]["version"], "0.1.1")

        # test isolate leftover credential folders inside our own `tempfile.tempdir` sandbox: none remain.
        leftovers = [e for e in os.listdir(self._outer_tmp) if "ci-nuget" in e or "gitcred" in e or "hs-bookkeep" in e]
        self.assertEqual(leftovers, [], f"Credential directories must be cleaned after execution: {leftovers}")

        changelog_store = self.root / "packaging/changelogs/Pkg.Alpha/0.1.1.md"
        self.assertTrue(changelog_store.is_file())

    def test_inspection_failure_of_one_package_prevents_all_package_uploads(self):
        self._install_fake_executor()
        orig_runner = self.runner

        def fail_inspector_runner(cmd, env, token):
            if cmd[0] != "dotnet":
                # Inspection fails intentionally.
                return subprocess.CompletedProcess(cmd, 7, "", "nuspec metadata payload bad")
            return orig_runner(cmd, env, token)

        with self.assertRaises(pp.PlanError):
            pp.run_publish_pipeline(
                self.root,
                self.args(["--confirm-publish", "--package", "Pkg.Alpha,Pkg.Beta"]),
                environ={"GITHUB_TOKEN": "fake-key-long-secret"},
                feed_client=FakeSemVerFeed({"Pkg.Alpha": ["0.1.1"], "Pkg.Beta": ["0.1.1"]}),
                command_runner=fail_inspector_runner,
            )
        all_calls = list(self.events)
        pushed = [c for c in all_calls if c[0] == "dotnet" and c[1:3] == ["nuget", "push"]]
        self.assertEqual(pushed, [], "An inspection failure for one package must block ALL uploads (pack+inspect all before any push)")

    def test_publish_args_environment_variable_parses_cli_flags_without_shell_eval(self):
        import subprocess as _sp
        publisher_script = str(Path(__file__).resolve().parents[1] / 'per_package_publish.py')

        # Real flag string parsed into --minor and --suffix alpha (exercise via temp csproj repo created by parent fixture):
        p = _sp.run(
            [sys.executable, '-B', publisher_script, '--repo-root', str(self.root), '--dry-run', '--offline', '--package', 'Pkg.Alpha'],
            env={**os.environ, 'PUBLISH_ARGS': '--minor --suffix alpha', 'GITHUB_TOKEN': '', 'GH_PACKAGES_PAT': ''},
            capture_output=True, text=True, timeout=60,
        )
        out_all = p.stdout + p.stderr
        self.assertEqual(p.returncode, 0, out_all)
        self.assertIn('0.2.0-alpha', out_all, out_all)

        sentinel = Path(self._outer_tmp) / 'should_never_be_created_sentinel_file'
        inj = _sp.run(
            [sys.executable, '-B', publisher_script, '--repo-root', str(self.root), '--dry-run', '--offline'],
            env={**os.environ, 'PUBLISH_ARGS': f'$(touch {sentinel}) ; touch {sentinel}', 'GITHUB_TOKEN': ''},
            capture_output=True, text=True, timeout=60,
        )
        self.assertEqual(inj.returncode, 2)
        self.assertFalse(sentinel.exists(), "PUBLISH_ARGS must NEVER be fed through a shell (no $(...) or ; execution)")

    def test_bookkeeping_commit_tree_keeps_user_git_index_untouched_and_pushes_only_branch(self):
        bare = self.root.parent / "bare-origin.git"
        subprocess.run(["git", "init", "--bare", "-q", "-b", "master", str(bare)], check=True)
        self._make_git("remote", "add", "origin", str(bare))
        self._make_git("push", "-q", "origin", "master")
        head_master_before = self._make_git("rev-parse", "HEAD")
        remote_master_before = subprocess.check_output(["git", "-C", str(bare), "rev-parse", "refs/heads/master"], text=True).strip()

        # Simulate user staged work in the primary worktree index that must not be hijacked:
        (self.root / "README.user-staged").write_text("pending user index content\n")
        self._make_git("add", "README.user-staged")
        index_before = (self.root / ".git" / "index").read_bytes()

        changelogs_target = Path("packaging/changelogs/Pkg.Alpha/9.9.9-test.md")
        (self.root / changelogs_target).parent.mkdir(parents=True)
        (self.root / changelogs_target).write_text("## Changelog note test.\n")
        untracked_left_alone = Path("worklog-untracked.txt")
        (self.root / untracked_left_alone).write_text("still untracked normally\n")

        new_sha = pp.emit_bookkeeping_branch(
            repo_root=self.root,
            source_head=head_master_before,
            branch_name="automation/test-bookkeeping",
            files_to_commit=[str(changelogs_target.as_posix())],
            commit_message="chore: test bookkeep commit without touching user index",
            token="fake-test-tok",
        )
        self.assertTrue(len(new_sha) == 40)
        # Working index file byte-equal (our plumbing used private GIT_INDEX_FILE exclusively).
        self.assertEqual((self.root / ".git" / "index").read_bytes(), index_before)
        self.assertEqual(self._make_git("branch", "--show-current"), "master")
        # Remote master untouched, remote automation branch created and contains ONLY intended files in the commit delta:
        self.assertEqual(subprocess.check_output(["git", "-C", str(bare), "rev-parse", "refs/heads/master"], text=True).strip(), remote_master_before)
        delta_files = subprocess.check_output(["git", "show", "--name-only", "--pretty=format:", new_sha], cwd=str(self.root), text=True).strip()
        self.assertEqual(delta_files, changelogs_target.as_posix())

    def test_token_redaction_when_push_fails_and_temp_credentials_cleaned(self):
        secret = "github_secret_TOK_ShouldNeverLeak_666777"

        def failing_runner(cmd, env, token):
            if cmd[0] == "dotnet" and cmd[1] == "pack":
                proj = Path(cmd[2])
                pkgid = rc.extract_csproj_property(proj.read_text(), "PackageId")
                version = rc.extract_csproj_property(proj.read_text(), "Version")
                out_path = Path(cmd[cmd.index("--output") + 1]) / f"{pkgid}.{version}.nupkg"
                out_path.parent.mkdir(parents=True, exist_ok=True)
                props_file_arg = next((a.split("=", 1)[1] for a in cmd if a.startswith("-p:CustomAfterMicrosoftCommonProps=")), "")
                notes_text_from_props = ET.fromstring(Path(props_file_arg).read_text(encoding="utf-8")).find(".//PackageReleaseNotes").text
                fake_pkg_tree = ET.Element("package")
                fake_meta = ET.SubElement(fake_pkg_tree, "metadata")
                ET.SubElement(fake_meta, "id").text = pkgid
                ET.SubElement(fake_meta, "version").text = version
                ET.SubElement(fake_meta, "releaseNotes").text = notes_text_from_props
                with zipfile.ZipFile(out_path, "w") as z:
                    z.writestr(f"{pkgid}.nuspec", ET.tostring(fake_pkg_tree, encoding="utf-8", xml_declaration=True))
                return subprocess.CompletedProcess(cmd, 0, "", "")
            if cmd[0] != "dotnet":
                return subprocess.CompletedProcess(cmd, 0, "", "")
            return subprocess.CompletedProcess(cmd, 1, "", f"HTTP rejected request token {secret}")

        with self.assertRaises(pp.PlanError) as ctx:
            pp.run_publish_pipeline(
                self.root,
                self.args(["--confirm-publish", "--package", "Pkg.Alpha"]),
                environ={"GITHUB_TOKEN": secret},
                feed_client=FakeSemVerFeed({}),
                command_runner=failing_runner,
            )
        self.assertNotIn(secret, str(ctx.exception), "token must never leak into release failure message")
        credit_left = os.listdir(tempfile.tempdir or "/tmp")
        tmp_credit_paths = [x for x in credit_left if str(x).startswith("heretical-ci-nuget-") or str(x).startswith("heretical-ci-gitcred-")]
        self.assertEqual(tmp_credit_paths, [], f"Temporary credential directories remained on failure: {tmp_credit_paths}")

    def test_nu5104_preflight_blocks_partial_stable_subset_before_any_pack(self):
        before_a = self.cs_a.read_bytes()
        before_b = self.cs_b.read_bytes()
        invoked = []

        def recorder(cmd, env, token):
            invoked.append(cmd)
            return subprocess.CompletedProcess(cmd, 0, "", "")

        # Beta depends on Alpha via ProjectReference. Packing Beta only leaves Alpha at feed prerelease `0.1.0-alpha.1`,
        # which NuGet NU5104 would reject on Beta's stable `0.1.1` target.
        feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})
        with self.assertRaises(pp.PlanError) as ctx:
            pp.run_publish_pipeline(
                self.root,
                self.args(["--confirm-publish", "--package", "Pkg.Beta"]),
                environ={"GITHUB_TOKEN": "fake-token"}, feed_client=feed,
                command_runner=recorder,
            )
        msg = str(ctx.exception)
        self.assertIn("NU5104", msg)
        self.assertIn("Pkg.Beta", msg)
        self.assertIn("Pkg.Alpha", msg)
        self.assertEqual(invoked, [], "Preflight must reject before any pack/inspect/push command is spawned")
        self.assertEqual(self.cs_a.read_bytes(), before_a)
        self.assertEqual(self.cs_b.read_bytes(), before_b)

    def test_nu5104_preflight_allows_closed_wave_and_sets_all_selected_csproj_versions_before_pack(self):
        self._install_fake_executor()
        orig_runner = self.runner
        proj_a_target_checked = []

        def checking_runner(cmd, env, token):
            if cmd[0] == "dotnet" and len(cmd) > 1 and cmd[1] == "pack":
                cs_file = Path(cmd[2])
                doc = ET.fromstring(cs_file.read_text(encoding="utf-8"))
                cur_version = next((el.text for el in doc.iter() if el.tag.endswith("Version")), None)
                for el in doc.iter():
                    if el.tag.endswith("ProjectReference"):
                        ref_path = (cs_file.parent / el.attrib["Include"]).resolve()
                        rt = ET.fromstring(ref_path.read_text(encoding="utf-8"))
                        ref_ver = next((x.text for x in rt.iter() if x.tag.endswith("Version")), None)
                        # When packing the dependent, prerequisite selected dependency version must already be new target:
                        self.assertEqual(ref_ver, "0.1.1", f"{ref_path.name} Version must already be target 0.1.1 during pack")
                        proj_a_target_checked.append(str(ref_path))
                self.assertIn(cur_version, ("0.1.1",))
            return orig_runner(cmd, env, token)

        feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})
        summary = pp.run_publish_pipeline(
            self.root,
            self.args(["--confirm-publish", "--mark-all"]),
            environ={"GITHUB_TOKEN": "fake-token"}, feed_client=feed,
            command_runner=checking_runner,
        )
        self.assertEqual(set(summary["published"]), {"Pkg.Alpha", "Pkg.Beta"})
        self.assertTrue(proj_a_target_checked, "Expected at least one ProjectReference version assertion to run")
        # Packed target csprojs persist `<Version>` on disk for manifest synchronization after successful pack:
        self.assertIn("<Version>0.1.1</Version>", self.cs_a.read_text(encoding="utf-8"))
        self.assertIn("<Version>0.1.1</Version>", self.cs_b.read_text(encoding="utf-8"))

    def test_nu5104_preflight_external_prerelease_package_nu5104_optout_is_project_scoped(self):
        self._install_fake_executor()
        (self.root / "Directory.Packages.props").write_text(
            '<Project>\n  <ItemGroup>\n    <PackageVersion Include="ManifoldNET" Version="[1.0.7-alpha]" />\n'
            '  </ItemGroup>\n</Project>\n',
            encoding="utf-8",
        )
        self._write_cs(
            self.cs_a, "Pkg.Alpha", "0.1.0-alpha.1.1", "Alpha tooling for objects.",
            '<ItemGroup><PackageReference Include="ManifoldNET" /></ItemGroup>',
        )
        self._make_git("add", ".")
        self._make_git("commit", "-q", "-m", "add external prerelease pin for preflight test")
        feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1.1"]})
        with self.assertRaises(pp.PlanError) as ctx:
            pp.run_publish_pipeline(
                self.root, self.args(["--confirm-publish", "--package", "Pkg.Alpha"]),
                environ={"GITHUB_TOKEN": "fake-token"}, feed_client=feed,
                command_runner=self.runner,
            )
        self.assertIn("ManifoldNET", str(ctx.exception))
        self.assertIn("1.0.7-alpha", str(ctx.exception))
        self.assertEqual(self.events, [])

        # Explicit project-scoped NU5104 NoWarn (as used for upstream prerelease-only pins) opts out cleanly:
        txt = self.cs_a.read_text(encoding="utf-8").replace(
            "<Description>", "<NoWarn>$(NoWarn);nu5104</NoWarn>\n    <Description>", 1
        )
        self.cs_a.write_text(txt, encoding="utf-8")
        self._make_git("add", ".")
        self._make_git("commit", "-q", "-m", "suppress NU5104 for intentional project pin")
        summary = pp.run_publish_pipeline(
            self.root, self.args(["--confirm-publish", "--package", "Pkg.Alpha"]),
            environ={"GITHUB_TOKEN": "fake-token"}, feed_client=feed,
            command_runner=self.runner,
        )
        self.assertEqual(summary["published"], ["Pkg.Alpha"])

    def test_nu5104_preflight_prerelease_targets_bypass_stable_only_restriction(self):
        self._install_fake_executor()
        feed = FakeSemVerFeed({"Pkg.Alpha": ["0.1.0-alpha.1"], "Pkg.Beta": ["0.1.0-alpha.1"]})
        summary = pp.run_publish_pipeline(
            self.root,
            self.args(["--confirm-publish", "--package", "Pkg.Beta", "--suffix", "alpha"]),
            environ={"GITHUB_TOKEN": "fake-token"}, feed_client=feed,
            command_runner=self.runner,
        )
        self.assertEqual(summary["published"], ["Pkg.Beta"])
        self.assertTrue(summary["publishedVersions"]["Pkg.Beta"].endswith("-alpha"), summary["publishedVersions"])


if __name__ == "__main__":
    unittest.main()
