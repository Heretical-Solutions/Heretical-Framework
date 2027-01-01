#!/usr/bin/env python3
"""Guard tests preventing Drone compile-time envsubst unsupported tokens in `.woodpecker` configs."""
from __future__ import annotations
import importlib.util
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
            "if [[ -v PUBLISH_SUFFIX ]]; then echo present; fi",
            "case " + m + "PUBLISH_BUMP:-patch} in patch) echo ok ;; esac",
            "printf '%s' " + m + "TRIM_KEEP:-1}",
            "echo $PUBLISH_VAR_PLAIN " + m + "P_LY_KEY}",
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


if __name__ == "__main__":
    unittest.main()
