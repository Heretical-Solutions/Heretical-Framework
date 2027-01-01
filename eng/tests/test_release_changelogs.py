#!/usr/bin/env python3
"""Tests for description-diff changelogs, csproj Version surgery, and git diff filters."""
from pathlib import Path
import sys
import tempfile
import unittest

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1]
if str(ENG) not in sys.path:
    sys.path.insert(0, str(ENG))

import release_changelogs as rc  # noqa: E402


class CsprojXmlSafetyTests(unittest.TestCase):
    def test_description_skips_inline_comments_unicode_and_entities(self):
        xml_text = (
            "<Project><PropertyGroup>"
            "<Description>Engine runtime with cross-platform input "
            "<!-- internal Codex/GPT temporary note 2026-11-09 --> "
            "and shaders &amp; lighting.</Description>"
            "</PropertyGroup></Project>"
        )
        desc = rc.extract_csproj_property(xml_text, "Description")
        self.assertNotIn("GPT", desc)
        self.assertNotIn("<!--", desc)
        self.assertIn("cross-platform input", desc)
        self.assertIn("shaders & lighting", desc)
        self.assertEqual(rc.sanitize_plain("clean\x1b[31mcolor"), "cleancolor")

    def test_set_version_never_corrupts_package_id_or_prose_numbers(self):
        xml_text = (
            "<Project>\n"
            "  <!-- <Version>9.9.9</Version> comment decoy -->\n"
            "  <PropertyGroup>\n"
            "    <Version>1.2.3</Version>\n"
            "    <PackageVersion>4.5.6</PackageVersion>\n"
            "    <PackageId>HereticalSolutions.Sample.1.2.3</PackageId>\n"
            "    <Description>Supports 1.2.3 migration without breaking 1.2.3 semantics.</Description>\n"
            "  </PropertyGroup>\n"
            "</Project>"
        )
        out = rc.set_csproj_version_text(xml_text, "2.0.0-alpha")
        self.assertEqual(rc.extract_csproj_property(out, "Version"), "2.0.0-alpha")
        self.assertEqual(rc.extract_csproj_property(out, "PackageVersion"), "4.5.6")
        self.assertEqual(rc.extract_csproj_property(out, "PackageId"), "HereticalSolutions.Sample.1.2.3")
        self.assertEqual(
            rc.extract_csproj_property(out, "Description"),
            "Supports 1.2.3 migration without breaking 1.2.3 semantics.",
        )
        self.assertIn("<!-- <Version>9.9.9</Version> comment decoy -->", out)

    def test_xml_unsafe_doctype_rejected(self):
        with self.assertRaises(rc.ChangelogError):
            rc.extract_csproj_property(
                '<!DOCTYPE foo [<!ENTITY x "y">]><Project />', "Description"
            )


class DescriptionDiffTests(unittest.TestCase):
    def test_description_diff_reports_add_remove_and_change(self):
        added = "\n".join(rc.diff_description_lines("Supports Windows.", "Supports Windows and Linux."))
        removed = "\n".join(rc.diff_description_lines("Supports Windows and Linux.", "Supports Windows."))
        changed = "\n".join(rc.diff_description_lines("Targeting legacy frameworks.", "Targeting modern frameworks."))
        self.assertIn("Added", added)
        self.assertIn("Linux", added)
        self.assertIn("Removed", removed)
        self.assertIn("Linux", removed)
        self.assertIn("Changed", changed)
        self.assertIn("legacy", changed)
        self.assertIn("modern", changed)

    def test_unchanged_description_reported_cleanly(self):
        s = rc.diff_description_lines("Same exact summary!", "Same   exact summary!")
        self.assertIn("unchanged", s[0].lower())


class CommitAndFileDiffFilteringTests(unittest.TestCase):
    def _init_repo(self):
        td = tempfile.TemporaryDirectory()
        self.addCleanup(td.cleanup)
        root = Path(td.name)
        self._git(root, "init", "-q", "-b", "master")
        self._git(root, "config", "user.email", "test@example.invalid")
        self._git(root, "config", "user.name", "Test Engine CI")

        for mod_dir, proj_folder, pkgid in [
            ("Input", "HereticalSolutions.Input", "HereticalSolutions.Engine.Input"),
            ("InputExtras", "HereticalSolutions.InputExtras", "HereticalSolutions.Engine.InputExtras"),
            ("Rendering", "HereticalSolutions.Rendering", "HereticalSolutions.Rendering"),
        ]:
            proj = root / "modules" / mod_dir / "src" / proj_folder
            proj.mkdir(parents=True)
            csproj = proj / f"{proj_folder}.csproj"
            csproj.write_text(
                f"<Project>\n  <PropertyGroup>\n    <Version>0.1.0-alpha.1</Version>\n"
                f"    <PackageId>{pkgid}</PackageId>\n"
                f"    <Description>{pkgid} package surface.</Description>\n"
                f"  </PropertyGroup>\n</Project>\n",
                encoding="utf-8",
            )
            (root / "modules" / mod_dir / "README.md").write_text(f"# {mod_dir}\n", encoding="utf-8")
            (proj / "Lib.cs").write_text("public class PlaceholderA {}\n", encoding="utf-8")

        (root / ".gitignore").write_text("artifacts/\nbin/\nobj/\n", encoding="utf-8")
        self._git(root, "add", ".")
        self._git(root, "commit", "-q", "-m", "Initial state with packages")
        return root

    def _git(self, root: Path, *args):
        import subprocess
        p = subprocess.run(["git", "-C", str(root), *args], capture_output=True, check=True)
        return p.stdout.decode("utf-8", errors="replace")

    def test_subset_paths_and_version_only_diff_filters_and_description_triggers_bump(self):
        root = self._init_repo()
        cs_input = root / "modules/Input/src/HereticalSolutions.Input/HereticalSolutions.Input.csproj"
        cs_decoy = root / "modules/InputExtras/src/HereticalSolutions.InputExtras/HereticalSolutions.InputExtras.csproj"
        pkg_id_input = "HereticalSolutions.Engine.Input"
        self.assertTrue(pkg_id_input != cs_input.stem,
                        "Regression fixture ensures PackageId != csproj name (the old glob bug did not match Input).")

        base = rc.resolved_commit_hex(root, "HEAD")
        # Pure publish bookkeeping version lines on csproj + feed-state -> non-substantive.
        c1 = cs_input.read_text(encoding="utf-8").replace("0.1.0-alpha.1", "0.1.0-alpha.1.1")
        cs_input.write_text(c1, encoding="utf-8")
        (root / "packaging").mkdir()
        (root / "packaging/feed-state.json").write_text('{"foo": {"version": "1"}}\n')
        self._git(root, "add", ".")
        self._git(root, "commit", "-q", "-m", "chore: publish bookkeeping")
        mechanical_head = rc.resolved_commit_hex(root, "HEAD")

        snap = rc.RepoSnapshot(root)
        scope = ["modules/Input/src/HereticalSolutions.Input", "modules/Input/README.md"]
        self.assertEqual(snap.substantive_changed_files(base, mechanical_head, scope), [])
        self.assertEqual(snap.substantive_commits(base, mechanical_head, scope)[0], [])

        # Sibling-only change must NOT trigger target package when scoped to own csproj/scope.
        cs_decoy2 = cs_decoy.read_text(encoding="utf-8").replace("surface", "new surface")
        cs_decoy.write_text(cs_decoy2, encoding="utf-8")
        self._git(root, "commit", "-q", "-am", "feat: sibling package note")
        sibling_head = rc.resolved_commit_hex(root, "HEAD")
        self.assertEqual(snap.substantive_changed_files(base, sibling_head, scope), [])

        # Input modifier change inside own src triggers even though folder name != PackageId.
        target_file = root / "modules/Input/src/HereticalSolutions.Input/Controller.cs"
        target_file.write_text("public sealed class NewInputController {}\n")
        (root / "modules/Input/README.md").write_text("# Input updated manual\n")
        self._git(root, "add", ".")
        self._git(root, "commit", "-q", "-m", "feat: add Input Controller\n\n<line2 subject body ignored>")

        # Description-only change also must trigger even when Version untouched:
        cs_now = cs_input.read_text(encoding="utf-8")
        cs_input.write_text(
            cs_now.replace(
                "HereticalSolutions.Engine.Input package surface.",
                "HereticalSolutions.Engine.Input gamepad and touch controller package."
            ), encoding="utf-8"
        )
        self._git(root, "commit", "-q", "-am", "docs: refine <Description> for engine input")
        final_head = rc.resolved_commit_hex(root, "HEAD")
        subs = snap.substantive_changed_files(base, final_head, scope)
        self.assertIn("modules/Input/src/HereticalSolutions.Input/Controller.cs", subs)
        self.assertIn(str(cs_input.relative_to(root)).replace("\\", "/"), subs)
        self.assertNotIn(str(cs_decoy.relative_to(root)).replace("\\", "/"), subs)

        commits, omitted = snap.substantive_commits(base, final_head, scope)
        commit_text = " ".join(s for _, s in commits)
        self.assertIn("add Input Controller", commit_text)
        self.assertNotIn("publish bookkeeping", commit_text)

        changelog = rc.compose_package_changelog(
            snap, package_id="HereticalSolutions.Engine.Input",
            old_version="0.1.0-alpha.1.1", version="0.1.1",
            project_rel="modules/Input/src/HereticalSolutions.Input/HereticalSolutions.Input.csproj",
            baseline_sha=base, head_sha=final_head, scope_paths=scope,
        )
        full_md = changelog.markdown()
        self.assertIn("<Description>", full_md)
        self.assertIn("touch controller", full_md)
        self.assertIn("HereticalSolutions.Engine.Input", full_md)
        self.assertIn("0.1.1", full_md)
        # Archive generation test:
        rc.write_release_changelogs(root, [changelog], persist_archive=True)
        self.assertTrue((root / "packaging/changelogs/HereticalSolutions.Engine.Input/0.1.1.md").is_file())
        agg = (root / "packaging/changelogs/CHANGELOG.md").read_text(encoding="utf-8")
        self.assertEqual(sum(1 for ln in agg.splitlines() if ln == "## HereticalSolutions.Engine.Input"), 1)
        # Idempotent re-write doesn't duplicate section.
        rc.regenerate_aggregate_changelog(root)
        self.assertEqual(sum(1 for ln in (root / "packaging/changelogs/CHANGELOG.md").read_text().splitlines() if ln == "## HereticalSolutions.Engine.Input"), 1)

    def test_commit_exists_strictly_rejects_option_and_shell_injection_payloads(self):
        root = self._init_repo()
        real = rc.resolved_commit_hex(root, "HEAD")
        self.assertTrue(rc.commit_exists(root, real))
        self.assertTrue(rc.commit_exists(root, real[:40]))
        self.assertFalse(rc.commit_exists(root, "--exec=touch /tmp/kilo/pwn"))
        self.assertFalse(rc.commit_exists(root, real + " --prune"))
        self.assertFalse(rc.commit_exists(root, "0; rm -rf /"))
        self.assertFalse(rc.commit_exists(root, real + "^1"), "initial commit has no parent so parent lookup must return False")

    def test_malicious_commit_subject_escaped_and_long_notes_bounded(self):
        root = self._init_repo()
        base = rc.resolved_commit_hex(root, "HEAD")
        p = root / "modules/Rendering/src/HereticalSolutions.Rendering/Lib.cs"
        p.write_text("public class Clean {}\n")
        self._git(root, "add", ".")
        self._git(
            root, "commit", "-q",
            "-m", "feat: <img src=x onerror=hack()> & \x1b[2J\x1b[H clean screens"
        )
        head = rc.resolved_commit_hex(root, "HEAD")
        snap = rc.RepoSnapshot(root)
        entry = rc.compose_package_changelog(
            snap, package_id="HereticalSolutions.Rendering", old_version="0.1.0", version="0.1.1",
            project_rel="modules/Rendering/src/HereticalSolutions.Rendering/HereticalSolutions.Rendering.csproj",
            baseline_sha=base, head_sha=head,
        )
        md = entry.markdown()
        self.assertNotIn("<img", md, "HTML tag from untrusted subject cannot pass raw into Markdown XML bodies")
        self.assertNotIn("\x1b", md)
        self.assertIn("&amp;", md)

        # Build a heavily oversized synthetic entry and assert size bound.
        ch = rc.PackageChangelog(
            package_id="P", version="1.0.0", old_version="0.9.0", baseline_sha="a", head_commit="b",
            commits=[("abcdef123456", f"Commit number {i} " + ("text" * 40)) for i in range(400)],
        )
        truncated = ch.markdown()
        self.assertLessEqual(len(truncated), rc.RELEASE_NOTES_MAX_CHARS)
        self.assertTrue(truncated.endswith("\n"))


if __name__ == "__main__":
    unittest.main()
