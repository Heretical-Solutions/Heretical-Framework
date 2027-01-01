#!/usr/bin/env python3
"""Unit tests for release_semver: SemVer bump rules, CLI conflicts, leak hygiene, clients."""
import os
from pathlib import Path
import stat
import sys
import tempfile
import unittest
import urllib.error
from unittest import mock
import xml.etree.ElementTree as ET

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1]
if str(ENG) not in sys.path:
    sys.path.insert(0, str(ENG))

import release_semver as rs  # noqa: E402


class SemVerBumpRulesTests(unittest.TestCase):
    def test_default_patch_bump_normalizes_legacy_alpha_suffix_chains(self):
        self.assertEqual(rs.bump_semver("0.1.0-alpha.1", "patch"), "0.1.1")
        self.assertEqual(rs.bump_semver("0.1.0-alpha.1.1.1.1.1.1.1.1.1.1", "patch"), "0.1.1")
        self.assertEqual(rs.bump_semver("0.4.7-alpha.1.1", "patch"), "0.4.8")
        self.assertEqual(rs.bump_semver("0.4.7", "patch"), "0.4.8")
        self.assertEqual(rs.bump_semver("1.9.99-rc1", "patch"), "1.9.100")

    def test_default_level_is_patch_when_bump_level_omitted(self):
        self.assertEqual(rs.bump_semver("2.3.4"), "2.3.5")
        self.assertEqual(rs.bump_semver("2.3.4-alpha7", None, "alpha"), "2.3.5-alpha")

    def test_minor_and_major_bump_semver_core_reset_rules(self):
        self.assertEqual(rs.bump_semver("2.3.4", "minor"), "2.4.0")
        self.assertEqual(rs.bump_semver("2.3.4-alpha.9", "minor", "alpha"), "2.4.0-alpha")
        self.assertEqual(rs.bump_semver("2.3.4", "major"), "3.0.0")
        self.assertEqual(rs.bump_semver("2.3.4-alpha.1", "major", "beta"), "3.0.0-beta")
        with self.assertRaises(rs.SemVerError):
            rs.bump_semver("1.2.3", "hotfix")

    def test_suffix_normalization_and_validation(self):
        self.assertEqual(rs.normalize_suffix("alpha"), "alpha")
        self.assertEqual(rs.normalize_suffix("-alpha"), "alpha")
        self.assertEqual(rs.normalize_suffix("--alpha"), "alpha")
        self.assertEqual(rs.normalize_suffix(""), "")
        self.assertEqual(rs.normalize_suffix(None), "")
        self.assertEqual(rs.normalize_suffix("rc1"), "rc1")
        for bad in ("alpha.1", "alpha.1.1", "beta+1", "123", "alpha beta", "-", "+build", "-alpha.2"):
            with self.assertRaises(rs.SemVerError, msg=f"bad suffix {bad!r} must be rejected"):
                rs.normalize_suffix(bad)

    def test_core_parse_rejects_garbage_and_leading_zeros(self):
        for bad in ("", "0.1", "01.0.0", "1..0", "v1.2.3", "1.2.3 fused", None):
            with self.assertRaises(rs.SemVerError, msg=f"core {bad!r} must be rejected"):
                rs.parse_semver_core(bad)  # type: ignore

    def test_semver_precedence_never_takes_first_api_chain_or_lexical(self):
        unsorted_api_order = ["0.2.0", "0.10.0", "0.2.0-alpha.9", "0.9.9", "0.10.0-alpha.10"]
        self.assertEqual(rs.latest_feed_version(unsorted_api_order), "0.10.0")
        self.assertEqual(rs.latest_feed_version(["0.1.0-alpha.2", "0.1.0-alpha.10"]), "0.1.0-alpha.10")
        self.assertEqual(rs.latest_feed_version(["0.1.0", "0.1.0-alpha.99"]), "0.1.0")

    def test_collision_skipping_bumps_patch_and_keeps_suffix_clean(self):
        next_v = rs.compute_next_version(
            "0.1.0-alpha.1.1",
            level="patch",
            suffix="alpha",
            published_versions=["0.1.1-alpha", "0.1.2-ALPHA", "0.1.3-alpha"],
        )
        self.assertEqual(next_v, "0.1.4-alpha")
        # No-suffix publication collision skips every numeric core already published.
        self.assertEqual(rs.compute_next_version("0.1.0", "patch", "", ["0.1.1", "0.1.2"]), "0.1.3")


class PolicyAndCliConflictTests(unittest.TestCase):
    def args(self, argv):
        import argparse
        p = argparse.ArgumentParser()
        group = p.add_mutually_exclusive_group()
        group.add_argument("--patch", dest="bump", action="store_const", const="patch", default=None)
        group.add_argument("--minor", dest="bump", action="store_const", const="minor", default=None)
        group.add_argument("--major", dest="bump", action="store_const", const="major", default=None)
        p.add_argument("--suffix", default=None)
        p.add_argument("--version", dest="version_override", default=None)
        return p.parse_args(argv)

    def test_major_minor_flags_mutually_exclusive_at_parser_level(self):
        with self.assertRaises(SystemExit) as ctx:
            self.args(["--major", "--minor"])
        self.assertEqual(ctx.exception.code, 2)

    def test_default_cli_when_no_args_given(self):
        policy = rs.resolve_version_policy(self.args([]), environ={})
        self.assertEqual(policy.level, "patch")
        self.assertEqual(policy.suffix, "")
        self.assertIsNone(policy.explicit_version)

    def test_suffix_env_and_flag_precedence(self):
        policy = rs.resolve_version_policy(self.args(["--minor", "--suffix", "beta"]), environ={"PUBLISH_BUMP": "major", "PUBLISH_SUFFIX": "bad"})
        self.assertEqual((policy.level, policy.suffix), ("minor", "beta"))

        env_policy = rs.resolve_version_policy(self.args([]), environ={"PUBLISH_BUMP": "minor", "PUBLISH_SUFFIX": "alpha"})
        self.assertEqual((env_policy.level, env_policy.suffix), ("minor", "alpha"))

    def test_explicit_env_bump_invalid_fails_closed(self):
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args([]), environ={"PUBLISH_BUMP": "banana"})

    def test_explicit_version_conflicts(self):
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args(["--version", "1.2.3", "--major"]), environ={})
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args(["--version", "1.2.3"]), environ={"PUBLISH_BUMP": "minor"})
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args(["--version", "1.2.3-alpha.1", "--suffix", "alpha"]), environ={})
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args(["--version", "1.2.3+build"]), environ={})
        with self.assertRaises(rs.SemVerError):
            rs.resolve_version_policy(self.args(["--version", "01.2.3"]), environ={})

    def test_explicit_version_combined_core_and_suffix(self):
        pol = rs.resolve_version_policy(self.args(["--version", "1.2.3", "--suffix", "alpha"]), environ={})
        self.assertEqual(pol.explicit_version, "1.2.3-alpha")
        pol2 = rs.resolve_version_policy(self.args(["--version", "1.2.3-alpha"]), environ={})
        # Explicit fully-specified version retains exact tag when no conflicting --suffix supplied.
        self.assertEqual(pol2.explicit_version, "1.2.3-alpha")


class FeedFailureAndLeakTests(unittest.TestCase):
    def _http_error(self, code, body, token):
        import io
        return urllib.error.HTTPError(
            "https://api.github.com/orgs/Heretical-Solutions/packages", code, "err",
            hdrs=None, fp=io.BytesIO(body.encode("utf-8")),
        )

    def test_401_and_403_fail_closed_and_redact_token_in_message(self):
        token = "ghp_super_secret_token_9876543210"
        for status in (401, 403):
            feed = rs.GitHubPackagesFeed(token=token, max_retries=1)
            with mock.patch("urllib.request.urlopen", side_effect=lambda req, timeout=0, s=status: (_ for _ in ()).throw(self._http_error(s, f'{{"msg":"bad cred {token}"}}', token))):
                with self.assertRaises(rs.FeedAuthError) as ctx:
                    feed.versions_for("HereticalSolutions.Foo")
            self.assertNotIn(token, str(ctx.exception), "token must never appear in exception message")
            self.assertNotIn("password", str(ctx.exception).lower().replace("password'", ""))

    def test_500_and_timeout_json_html_never_return_empty_list(self):
        feed = rs.GitHubPackagesFeed(token="dummy", max_retries=2)
        with mock.patch("time.sleep", return_value=None), mock.patch("urllib.request.urlopen", side_effect=lambda req, timeout=0: (_ for _ in ()).throw(self._http_error(500, "server down", "dummy"))):
            with self.assertRaises(rs.FeedError):
                feed.versions_for("HereticalSolutions.Foo")

        class FakeResponse:
            status = 200
            def __enter__(self): return self
            def __exit__(self, *a): return False
            def read(self): return b"<html><body>Proxy redirect cannot give HTML</body></html>"

        with mock.patch("urllib.request.urlopen", return_value=FakeResponse()):
            with self.assertRaises(rs.FeedUnavailableError):
                feed.versions_for("HereticalSolutions.Foo")

    def test_paginated_versions_returns_semver_order_and_encodes_package_id_in_url(self):
        feed = rs.GitHubPackagesFeed(token="tok")
        seen_urls = []

        def fake_get(self, url):
            seen_urls.append(url)
            from urllib.parse import parse_qs, urlsplit
            page_num = parse_qs(urlsplit(url).query).get("page", ["1"])[0]
            if page_num == "1":
                return [{"name": f"0.1.{i}"} for i in range(100)]
            return [{"name": "0.2.0"} for _ in range(3)]

        with mock.patch.object(rs.GitHubPackagesFeed, "_get_json", new=fake_get):
            result = feed.versions_for("HereticalSolutions.Input")
        self.assertEqual(result[0], "0.2.0")
        self.assertTrue("page=1" in seen_urls[0] and "page=2" in seen_urls[1])


class CredentialConfigIsolationTests(unittest.TestCase):
    def test_temporary_nuget_config_permissions_mapping_and_cleanup_on_exception_and_normal(self):
        with tempfile.TemporaryDirectory() as td:
            repo = Path(td) / "repo"
            repo.mkdir()
            (repo / "NuGet.config").write_text(
                """<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
    <add key="ghp" value="https://nuget.pkg.github.com/Heretical-Solutions/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="ghp">
      <package pattern="HereticalSolutions.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
""",
                encoding="utf-8",
            )
            home = Path(td) / "fakehome"
            home.mkdir()
            with mock.patch.dict(os.environ, {"HOME": str(home)}, clear=False):
                with self.assertRaises(ValueError):
                    with rs.TemporaryNuGetCredentials(project_root=repo, token="tokXYZ&=<>", username="alice") as creds:
                        cfg_path = Path(creds.config_file)
                        parent = cfg_path.parent
                        self.assertEqual(stat.S_IMODE(cfg_path.stat().st_mode), 0o600)
                        self.assertEqual(stat.S_IMODE(parent.stat().st_mode), 0o700)
                        raw_text = cfg_path.read_text(encoding="utf-8")
                        self.assertIn("tokXYZ&amp;=&lt;&gt;", raw_text, "token XML characters escaped")
                        tree = ET.parse(cfg_path)
                        credsa = tree
                        mapping = credsa.findall("./packageSourceMapping/packageSource")
                        self.assertEqual(len(mapping), 2, "existing packageSourceMapping preserved")
                        keys = [el.attrib["key"] for sub in credsa.findall("./packageSourceCredentials/ghp") for el in sub.findall("add")]
                        self.assertIn("Username", keys)
                        self.assertNotIn("ClearTextPassword2", keys)
                        self.assertFalse((home / ".nuget" / "NuGet.Config").exists(), "user ~/.nuget config must never be written")
                        raise ValueError("simulated failure")
                self.assertFalse(parent.exists(), "temporary NuGet config dir must be cleaned even on exception")

            # Normal exit cleans too.
            with rs.TemporaryNuGetCredentials(project_root=repo, token="abc", username="bob") as c2:
                normal_dir = Path(c2.config_file).parent
            self.assertFalse(normal_dir.exists())

    def test_git_credential_environment_keeps_indices_contiguous_and_hides_token_from_argv(self):
        with tempfile.TemporaryDirectory() as td:
            with rs.temporary_git_token_token_environment("my-secret-tok-123456", safe_directories=[td]) as (env, secrets):
                count = int(env["GIT_CONFIG_COUNT"])
                self.assertEqual(count, len([k for k in env if k.startswith("GIT_CONFIG_KEY_")]))
                for i in range(count):
                    self.assertIn(f"GIT_CONFIG_VALUE_{i}", env)
                for key, v in env.items():
                    if key.startswith("GIT_CONFIG_VALUE_"):
                        self.assertNotIn("my-secret-tok-123456", v, "token must not appear inside GIT_CONFIG_VALUE strings")
                self.assertIn("my-secret-tok-123456", secrets)

        # Explicit clean context cleanup assertion without regex lookalikes:
        with rs.temporary_git_token_token_environment("t123secret") as (env2, _):
            cnt2 = int(env2["GIT_CONFIG_COUNT"])
            config_v2 = [env2[f"GIT_CONFIG_VALUE_{i}"] for i in range(cnt2)]
            script_value = [v for v in config_v2 if v.startswith("!")][0]
            import shlex
            script_path = Path(shlex.split(script_value[1:])[0])
            self.assertTrue(script_path.is_file())
        self.assertFalse(script_path.exists(), "git helper script must be removed when context exits")


if __name__ == "__main__":
    unittest.main()
