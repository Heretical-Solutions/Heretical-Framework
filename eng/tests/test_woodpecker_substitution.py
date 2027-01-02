#!/usr/bin/env python3
"""Guard tests for Woodpecker `.woodpecker` configs.

Covers BOTH execution layers Woodpecker imposes on step ``commands``:
  1. Compile time: Drone ``envsubst`` parses the raw YAML before any shell runs
     (rejects ``${ARGS[@]}``, ``${VAR+x}``, unclosed ``${`` expressions, etc.).
  2. Execution time: the docker backend pipes the generated script into
     ``/bin/sh -e`` (dash on Ubuntu, NOT bash). ``set -euo pipefail``, ``[[ ... ]]``
     and bash arrays fail or behave incorrectly under dash.
"""
from __future__ import annotations
import importlib.util
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1].resolve()
SCRIPT = ENG / "check-woodpecker-substitution.py"
spec = importlib.util.spec_from_file_location("wp_checker_loaded_guard", str(SCRIPT))
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


def extract_steps_commands(yaml_text: str) -> dict[str, list[str]]:
    """Extract ``steps.`` command lists without third-party YAML (PyYAML is not in the CI image)."""
    lines = yaml_text.splitlines()
    steps: dict[str, list[str]] = {}
    in_steps = False
    current_step = None
    in_commands = False
    i = 0
    while i < len(lines):
        line = lines[i]
        stripped = line.strip()
        indent = len(line) - len(line.lstrip(" "))
        if line == "steps:" or line.startswith("steps: "):
            in_steps = True
            i += 1
            continue
        if in_steps and indent == 0 and stripped and not stripped.startswith("#"):
            in_steps = False
        if not in_steps:
            i += 1
            continue
        if indent == 2 and re.match(r"^[A-Za-z0-9_-]+:\s*$", stripped):
            current_step = stripped[:-1]
            steps[current_step] = []
            in_commands = False
        elif current_step is not None and indent == 4 and stripped.startswith("commands:"):
            in_commands = True
        elif current_step is not None and in_commands and re.match(r"^      - (.*)$", line):
            content = line[8:]
            if content == "|" or content.startswith("|"):
                block_lines: list[str] = []
                i += 1
                while i < len(lines):
                    bline = lines[i]
                    if not bline.strip():
                        block_lines.append("")
                        i += 1
                        continue
                    if len(bline) - len(bline.lstrip(" ")) < 8:
                        break
                    block_lines.append(bline[8:])
                    i += 1
                steps[current_step].append("\n".join(block_lines))
                continue
            if not content.lstrip().startswith("#"):
                steps[current_step].append(content.strip())
        elif current_step is not None and in_commands and indent <= 4 and stripped:
            in_commands = False
        i += 1
    return steps


def check_posix_sh_script(script: str) -> tuple[bool, str]:
    """Verify a step script is parseable and portable under Woodpecker's `/bin/sh -e` (dash)."""
    if "pipefail" in script:
        return False, "uses bash-only `pipefail` (Woodpecker executes `/bin/sh -e`, which is dash on Ubuntu)"
    if "[[" in script or "]]" in script:
        return False, "uses bash-only `[[ ... ]]` test (use POSIX `[ ... ]` inside step commands)"
    if re.search(r"\b(?:shopt|declare|typeset)\b", script):
        return False, "uses bash-only shell builtin (`shopt`/`declare`/`typeset`)"
    if re.search(r"(?:^|[;\n]\s*)[A-Za-z_][A-Za-z0-9_]*=\(", script):
        return False, "uses bash array assignment `NAME=(...)` (use `set --` positional accumulation)"
    proc = subprocess.run(["/bin/sh", "-n"], input=script, text=True, capture_output=True, timeout=10)
    if proc.returncode != 0:
        return False, f"/bin/sh -n syntax check rejected script (rc={proc.returncode}): {proc.stderr.strip()}"
    return True, "OK"


class WoodpeckerEnvSubstSyntaxGuaranteeTests(unittest.TestCase):
    def test_every_woodpecker_file_in_repo_passes(self):
        wdir = ENG.parent / ".woodpecker"
        files_list = sorted(list(wdir.glob("*.yaml")) + list(wdir.glob("*.yml")))
        self.assertTrue(len(files_list) > 0)
        for f in files_list:
            raw_txt = f.read_text(encoding="utf-8")
            ok_good, detail_good = mod.check_substitution_error(raw_txt)
            self.assertTrue(ok_good, f"{f}: compile-time lexer rejects file: {detail_good} — examples: {mod.find_expr_errors_in_text(raw_txt)}")

    def test_known_bad_param_forms_fail_and_simple_safe_forms_pass(self):
        m = chr(36) + "{"
        rejected = [
            "exec tool " + m + "ARGS[@]}",
            "exec tool " + m + "ARGS[*]}",
            "if [[ " + '"' + m + "PUBLISH_SUFFIX+x}" + '"' + " ]]; then echo ok; fi",
            m + "FOO[0]}",
            m + "UNCLOSED",
        ]
        for bad_s in rejected:
            ok_bad, _ = mod.check_substitution_error(bad_s)
            self.assertFalse(ok_bad, "Must reject lexer-rejected input: " + repr(bad_s))

        q = chr(34)
        good_samples = [
            "exec tool " + q + "$@" + q,
            "set -- " + q + "$@" + q + " --minor",
            "if [ -n " + q + "$PUBLISH_SUFFIX" + q + " ]; then echo present; fi",
            "case " + q + "$PUBLISH_BUMP" + q + " in patch) echo ok ;; esac",
            "echo $PUBLISH_VAR_PLAIN",
        ]
        for good_s in good_samples:
            ok_good, detail_good = mod.check_substitution_error(good_s)
            self.assertTrue(ok_good, f"Must accept safe sample: {good_s!r} -> {detail_good}")

    def test_cli_reports_bad_yaml_files_and_checks_yaml_comments_raw_lexer_too(self):
        with tempfile.TemporaryDirectory() as td:
            good_p = Path(td) / "ok.yaml"
            bad_p = Path(td) / "bad.yml"
            good_p.write_text("commands:\n  - ls -la\n", encoding="utf-8")
            bad_comment_line = "# warning real bad token in comment: " + chr(36) + "{FOO[0]}"
            bad_p.write_text(bad_comment_line + "\ncommands:\n  - ls\n", encoding="utf-8")
            r0 = subprocess.run([sys.executable, "-B", str(SCRIPT), str(good_p)], capture_output=True, text=True, timeout=30)
            r1 = subprocess.run([sys.executable, "-B", str(SCRIPT), str(bad_p)], capture_output=True, text=True, timeout=30)
            self.assertEqual(r0.returncode, 0, r0.stderr)
            self.assertEqual(r1.returncode, 1)
            self.assertIn("compile-time", r1.stderr)


class WoodpeckerPosixShellTests(unittest.TestCase):
    EXPECTED_EXEC_STEPS = {
        "mark-all-for-bump.yaml": [
            "verify-release-tooling",
            "plan-mark-all-for-bump",
            "create-bump-request-pr",
        ],
        "publish.yaml": ["verify-release-tooling", "publish-framework"],
        "trim-package-versions.yaml": [
            "verify-release-tooling",
            "plan-package-version-trim",
            "execute-package-version-trim",
        ],
    }

    def _load_step_commands(self, filename: str) -> dict[str, list[str]]:
        p = ENG.parent / ".woodpecker" / filename
        steps = extract_steps_commands(p.read_text(encoding="utf-8"))
        for expected in self.EXPECTED_EXEC_STEPS[filename]:
            self.assertIn(expected, steps, f"{filename}: extracted step set missing {expected!r} (extractor drift?)")
            self.assertTrue(steps[expected], f"{filename}/{expected}: no commands extracted")
        return steps

    def test_every_step_command_block_passes_posix_sh_n_and_no_bashisms(self):
        for fn in self.EXPECTED_EXEC_STEPS:
            steps = self._load_step_commands(fn)
            for name, commands in steps.items():
                joined = "\n".join(commands)
                ok, detail = check_posix_sh_script(joined)
                self.assertTrue(ok, f"{fn} step {name!r}: not POSIX /bin/sh compatible -> {detail}")

    def test_posix_guard_rejects_bashisms_that_break_dash(self):
        bad_scripts = [
            "set -euo pipefail\necho hi\n",
            "[[ -n \"$PUBLISH_PACKAGES\" ]] && echo ok\n",
            "ARGS=(--dry-run)\nexec ./tool \"${ARGS[@]}\"\n",
            "ARGS=(--a)\nARGS+=(--b)\n",
            "if [[ -v PUBLISH_SUFFIX ]]; then echo x; fi\n",
        ]
        for bad in bad_scripts:
            ok, detail = check_posix_sh_script(bad)
            self.assertFalse(ok, f"POSIX guard failed to catch bashism: {bad!r}")
        # Even plain `-v` parameter check in unescaped `${PUBLISH_SUFFIX+x}` is envsubst-rejected above.
        ok_good, _ = check_posix_sh_script("set -e\nset -- --dry-run\nif [ -n \"$PUBLISH_PACKAGES\" ]; then set -- \"$@\" --package \"$PUBLISH_PACKAGES\"\nfi\nprintf '%s\\n' \"$@\"\n")
        self.assertTrue(ok_good)

    def test_exec_steps_run_under_bin_sh_e_and_forward_expected_arguments(self):
        tool_scripts = ("mark-all-for-bump.sh", "publish-changed-packages.sh", "trim-package-versions.sh")
        strip_keys = (
            "PUBLISH_BUMP", "PUBLISH_SUFFIX", "PUBLISH_PACKAGES", "PUBLISH_DRY_RUN",
            "MARK_BRANCH_NAME", "BUMP_OPEN_PR_SKIP_CLEAN_GUARD", "PUBLISH_NO_BOOKKEEP",
            "PUBLISH_BOOKKEEPING_BRANCH", "TRIM_KEEP", "TRIM_PACKAGES",
            "MAINTENANCE_DRY_RUN", "MARK_DRY_RUN",
        )

        def run_cli_case(rel_yaml: str, step_name: str, extra_env: dict[str, str]):
            commands = self._load_step_commands(rel_yaml)[step_name]
            script_text = "\n".join(commands)
            # Extracted script blocks self-contained use unbraced `$VAR` only (so Drone compile-time
            # envsubst leaves them byte-identical before `/bin/sh -e` executes). Assert that holds for exec blocks:
            if "exec " in script_text:
                self.assertNotIn("${", script_text, f"{rel_yaml}/{step_name}: exec block must not contain compile-time ${{...}} tokens")
            with tempfile.TemporaryDirectory(prefix="wp-dash-sim-") as td:
                root = Path(td)
                eng_dir = root / "eng"
                eng_dir.mkdir()
                for tool in tool_scripts:
                    stub = eng_dir / tool
                    stub.write_text(
                        '#!/bin/sh\n'
                        'umask 077\n'
                        ': > "$ARGV_OUT"\n'
                        'for item_arg in "$@"; do\n'
                        '  printf "%s\\0" "$item_arg" >> "$ARGV_OUT"\n'
                        'done\n',
                        encoding="utf-8",
                    )
                    stub.chmod(0o755)
                out_file = root / "argv.bin"
                env = {k: v for k, v in os.environ.items() if k not in strip_keys}
                env.update({
                    "PYTHONDONTWRITEBYTECODE": "1",
                    "ARGV_OUT": str(out_file),
                    "CI_COMMIT_BRANCH": extra_env.get("CI_COMMIT_BRANCH", "master"),
                    "CI_COMMIT_SHA": extra_env.get("CI_COMMIT_SHA", "0123456789abcdef"),
                    "GITHUB_TOKEN": "simulation-only-token",
                    "GITHUB_ACTOR": "simulation-user",
                })
                env.update(extra_env)
                proc = subprocess.run(
                    ["/bin/sh", "-e"],
                    input=script_text,
                    cwd=str(root),
                    env=env,
                    text=True,
                    capture_output=True,
                    timeout=20,
                )
                raw = out_file.read_bytes() if out_file.is_file() else b""
                if raw:
                    self.assertEqual(raw[-1:], b"\x00", "argv recorder must emit trailing NUL")
                    argv = [part.decode("utf-8") for part in raw[:-1].split(b"\x00")]
                else:
                    argv = []
                return proc.returncode, argv, proc.stdout, proc.stderr

        # 1. mark-all-for-bump / plan
        for env_in, expected in [
            ({}, ["--dry-run", "--patch"]),
            ({"PUBLISH_BUMP": "patch"}, ["--dry-run", "--patch"]),
            ({"PUBLISH_BUMP": "minor", "PUBLISH_SUFFIX": "alpha"}, ["--dry-run", "--minor"]),
            ({"PUBLISH_BUMP": "major", "PUBLISH_PACKAGES": "HereticalSolutions.Math, HereticalSolutions.DI"},
             ["--dry-run", "--major", "--package", "HereticalSolutions.Math, HereticalSolutions.DI"]),
            ({"PUBLISH_BUMP": "", "PUBLISH_PACKAGES": ""}, ["--dry-run", "--patch"]),
        ]:
            rc, argv, _, stderr = run_cli_case("mark-all-for-bump.yaml", "plan-mark-all-for-bump", env_in)
            self.assertEqual(rc, 0, f"plan-mark-all-for-bump env={env_in} failed: {stderr}")
            self.assertEqual(argv, expected)

        for bad_bump in ("banana", "PATCH"):
            rc_p, _, out_p, err_p = run_cli_case("mark-all-for-bump.yaml", "plan-mark-all-for-bump", {"PUBLISH_BUMP": bad_bump})
            self.assertEqual(rc_p, 2, f"expected exit 2 on invalid PUBLISH_BUMP={bad_bump!r}: out={out_p!r}")
            self.assertIn("Invalid PUBLISH_BUMP value", err_p)
            rc_c, _, _, err_c = run_cli_case("mark-all-for-bump.yaml", "create-bump-request-pr", {"PUBLISH_BUMP": bad_bump})
            self.assertEqual(rc_c, 2, f"create invalid PUBLISH_BUMP must exit 2, got {rc_c}: {err_c}")

        # 2. mark-all-for-bump / create-bump-request-pr (stubs never touch git or GitHub)
        for env_in, expected in [
            ({}, ["--open-pr", "--patch"]),
            ({"PUBLISH_DRY_RUN": "1"}, ["--dry-run", "--patch"]),
            ({"PUBLISH_DRY_RUN": "true"}, ["--dry-run", "--patch"]),
            ({"PUBLISH_DRY_RUN": "yes", "PUBLISH_BUMP": "minor", "PUBLISH_SUFFIX": ""}, ["--dry-run", "--minor"]),
            ({"PUBLISH_DRY_RUN": "1", "PUBLISH_PACKAGES": "PkgA,PkgB", "MARK_BRANCH_NAME": "automation/test-branch",
              "BUMP_OPEN_PR_SKIP_CLEAN_GUARD": "1"},
             ["--dry-run", "--patch", "--package", "PkgA,PkgB", "--branch-name", "automation/test-branch", "--allow-dirty"]),
            ({"MARK_BRANCH_NAME": "custom/name", "BUMP_OPEN_PR_SKIP_CLEAN_GUARD": "0"},
             ["--open-pr", "--patch", "--branch-name", "custom/name"]),
        ]:
            rc, argv, _, stderr = run_cli_case("mark-all-for-bump.yaml", "create-bump-request-pr", env_in)
            self.assertEqual(rc, 0, f"create-bump-request-pr env={env_in} failed: {stderr}")
            self.assertEqual(argv, expected)

        # 3. publish.yaml / publish-framework
        rc, argv, out, stderr = run_cli_case("publish.yaml", "publish-framework", {})
        self.assertEqual(rc, 0, f"publish default failed: {stderr}")
        self.assertEqual(len(argv), 3, f"default publish must pass --confirm-publish and --bookkeeping-branch: {argv}")
        self.assertEqual(argv[:2], ["--confirm-publish", "--bookkeeping-branch"])
        self.assertTrue(argv[2].startswith("automation/framework-publish-"), f"unexpected auto bookkeeping branch: {argv[2]}")

        for cfg_env in ({"PUBLISH_NO_BOOKKEEP": "1"}, {"PUBLISH_NO_BOOKKEEP": "true"}, {"PUBLISH_NO_BOOKKEEP": "1", "PUBLISH_BOOKKEEPING_BRANCH": "ignored"}):
            rc, argv, _, stderr = run_cli_case("publish.yaml", "publish-framework", cfg_env)
            self.assertEqual((rc, argv), (0, ["--confirm-publish"]), f"PUBLISH_NO_BOOKKEEP case failed: {cfg_env} -> {argv} {stderr}")

        rc, argv, _, stderr = run_cli_case(
            "publish.yaml", "publish-framework",
            {"PUBLISH_BOOKKEEPING_BRANCH": "automation/custom-bk", "PUBLISH_PACKAGES": "PkgX,PkgY", "PUBLISH_DRY_RUN": "1"},
        )
        self.assertEqual(rc, 0, stderr)
        self.assertEqual(argv, ["--confirm-publish", "--package", "PkgX,PkgY", "--bookkeeping-branch", "automation/custom-bk"])

        # 4. trim plan and execute (verify explicit --package keeps argv as list so select_manifest_package_ids never iterates raw string chars)
        for step_name, mode_flags in [
            ("plan-package-version-trim", ["--dry-run"]),
            ("execute-package-version-trim", ["--confirm-delete-versions"]),
        ]:
            rc, argv, _, stderr = run_cli_case("trim-package-versions.yaml", step_name, {})
            self.assertEqual((rc, argv), (0, mode_flags), f"{step_name} default mismatch: {stderr}")

            rc, argv, _, stderr = run_cli_case(
                "trim-package-versions.yaml", step_name,
                {"TRIM_KEEP": "3", "TRIM_PACKAGES": "HereticalSolutions.Math,HereticalSolutions.DI", "TRIM_DRY_RUN": "1"},
            )
            self.assertEqual(
                (rc, argv),
                (0, mode_flags + ["--keep", "3", "--package", "HereticalSolutions.Math,HereticalSolutions.DI"]),
                f"{step_name} custom vars mismatch: {stderr}",
            )

    def test_mark_python_env_fallback_for_suffix_and_bump_matches_prior_flag_contract(self):
        if str(ENG) not in sys.path:
            sys.path.insert(0, str(ENG))
        import argparse
        import package_maintenance as pm
        import release_semver as rs

        cases = [
            ({}, argparse.Namespace(bump=None, suffix=None, packages=None), ("patch", "", None)),
            ({"PUBLISH_BUMP": "minor", "PUBLISH_SUFFIX": "alpha"}, argparse.Namespace(bump=None, suffix=None, packages=None), ("minor", "alpha", None)),
            # Explicit empty PUBLISH_SUFFIX selects plain Major.Minor.Patch (no prerelease label).
            ({"PUBLISH_SUFFIX": ""}, argparse.Namespace(bump=None, suffix=None, packages=None), ("patch", "", None)),
            ({"PUBLISH_BUMP": "major"}, argparse.Namespace(bump="minor", suffix="beta", packages=["A"]), ("minor", "beta", ["A"])),
        ]
        for env, ns, expected in cases:
            self.assertEqual(pm.resolve_mark_selection_level_and_suffix(ns, dict(env)), expected)

        with self.assertRaises(ValueError):
            pm.resolve_mark_selection_level_and_suffix(
                argparse.Namespace(bump=None, suffix=None, packages=None),
                {"PUBLISH_BUMP": "bogus"},
            )

        # Publish Python-side env policy resolution (args.bump None so PUBLISH_BUMP and PUBLISH_SUFFIX env apply):
        ns_publish = argparse.Namespace(bump=None, suffix=None, version_override=None)
        policy = rs.resolve_version_policy(ns_publish, {"PUBLISH_BUMP": "minor", "PUBLISH_SUFFIX": "alpha"})
        self.assertEqual((policy.level, policy.suffix), ("minor", "alpha"))
        policy_plain = rs.resolve_version_policy(ns_publish, {"PUBLISH_BUMP": "patch", "PUBLISH_SUFFIX": ""})
        self.assertEqual((policy_plain.level, policy_plain.suffix), ("patch", ""))

    def test_trim_uses_dedicated_delete_secret_isolated_from_publish_token(self):
        """Secret `from_secret` source isolation (stdlib extraction, PyYAML not in the CI image):

        Trim steps read `from_secret` `GITHUB_TRIM_TOKEN` into runtime env var `GITHUB_TOKEN` so Woodpecker supplies
        no delete:packages token to publish/mark/build jobs and vice-versa.
        """
        wdir = ENG.parent / ".woodpecker"

        def extract_step_environment_map(fn: str) -> dict[str, dict[str, str]]:
            lines = (wdir / fn).read_text(encoding="utf-8").splitlines()
            out: dict[str, dict[str, str]] = {}
            in_steps = False
            cur_step = None
            in_env = False
            for line in lines:
                stripped = line.strip()
                indent = len(line) - len(line.lstrip(" "))
                if line == "steps:" or line.startswith("steps: "):
                    in_steps = True
                    continue
                if in_steps and indent == 0 and stripped and not stripped.startswith("#"):
                    in_steps = False
                if not in_steps:
                    continue
                if indent == 2 and re.match(r"^[A-Za-z0-9_-]+:\s*$", stripped):
                    cur_step = stripped[:-1]
                    in_env = False
                elif cur_step is not None and indent == 4 and stripped.startswith("environment:"):
                    out[cur_step] = {}
                    in_env = True
                elif cur_step is not None and in_env and indent == 6 and re.match(r"^      [A-Za-z_][A-Za-z0-9_]*:", line):
                    k, _, val = line.partition(":")
                    out[cur_step][k.strip()] = val.strip()
                elif cur_step is not None and in_env and indent == 8 and stripped.startswith("from_secret:") and out[cur_step]:
                    last_k = list(out[cur_step].keys())[-1]
                    out[cur_step][last_k] = "from_secret:" + stripped.split(":", 1)[1].strip()
                elif cur_step is not None and in_env and indent <= 4 and stripped:
                    in_env = False
            return out

        trim_raw = (wdir / "trim-package-versions.yaml").read_text(encoding="utf-8")
        trim_envs = extract_step_environment_map("trim-package-versions.yaml")
        self.assertIn("plan-package-version-trim", trim_envs, "publish env extractor must find trim execution steps")

        for step_name in ("plan-package-version-trim", "execute-package-version-trim"):
            self.assertEqual(
                trim_envs[step_name].get("GITHUB_TOKEN"),
                "from_secret:GITHUB_TRIM_TOKEN",
                f"{step_name} must source the dedicated GITHUB_TRIM_TOKEN secret into container GITHUB_TOKEN",
            )
        self.assertEqual(trim_raw.count("from_secret: GITHUB_TRIM_TOKEN"), 2)
        # Steps must NOT also source the shared publish token secret via `from_secret` (header prose mentions no such directive):
        self.assertNotIn("from_secret: GITHUB_TOKEN\n", trim_raw + "\n")
        self.assertNotIn("from_secret: GITHUB_TOKEN\r\n", trim_raw)

        for non_trim_file in ("publish.yaml", "mark-all-for-bump.yaml", "consumer.yaml"):
            non_trim_text = (wdir / non_trim_file).read_text(encoding="utf-8")
            self.assertNotIn("GITHUB_TRIM_TOKEN", non_trim_text, f"{non_trim_file} must never reference the delete-capable secret")

        pub_envs = extract_step_environment_map("publish.yaml")
        self.assertEqual(pub_envs["publish-framework"].get("GITHUB_TOKEN"), "from_secret:GITHUB_TOKEN")
        mark_envs = extract_step_environment_map("mark-all-for-bump.yaml")
        self.assertEqual(mark_envs["create-bump-request-pr"].get("GITHUB_TOKEN"), "from_secret:GITHUB_TOKEN")


if __name__ == "__main__":
    unittest.main()
