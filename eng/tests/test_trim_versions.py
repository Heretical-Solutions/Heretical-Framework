#!/usr/bin/env python3
"""Comprehensive trim safety, keep-count, version-ID, HTTP scopes, and wrapper entry tests."""
import contextlib
import http.server
import io
import json
from pathlib import Path
import sys
import tempfile
import threading
import unittest
import urllib.parse
from unittest import mock

sys.dont_write_bytecode = True
ENG = Path(__file__).resolve().parents[1].resolve()
if str(ENG) not in sys.path:
    sys.path.insert(0, str(ENG))

import package_maintenance as pmc

FAKE_SECRET = "fake_secret_token_OFFLINE_ONLY_QWERTY_98765"


class MemoryPackagesTransport:
    """Deterministic REST emulator mirroring GitHub Packages API semantics (integer version IDs)."""

    def __init__(self):
        self.scopes_string = "read:packages, write:packages, delete:packages"
        self.feed_map = {
            "Pkg.Alpha": [
                (1001, "0.1.5"),
                (1002, "0.2.0-alpha.2"),
                (1003, "0.1.0-alpha.1.1.1.1.1"),
                (1004, "0.1.3"),
            ],
            "Pkg.Beta": [(2001, "0.1.0")],
            "OtherOrgPackage.NotInManifest": [(9901, "1.0.0"), (9902, "9.9.9")],
        }
        self.calls_log = []        # list of (method, url, copy_of_headers_dict)
        self.inject_fails_status = {}  # name -> (http_status, payload_dict)
        self.inject_new_version_after_snapshot = None
        self._injected_already = False

    def __call__(self, method: str, url: str, headers: dict, body, timeout_s: float):
        self.calls_log.append((method, url, dict(headers)))
        parts = [p for p in urllib.parse.urlsplit(url).path.split("/") if p]
        resp_common = {"Content-Type": "application/json"}
        if self.scopes_string:
            resp_common["X-OAuth-Scopes"] = self.scopes_string

        if method == "GET" and "versions" not in parts:
            assert "packages" in parts, parts
            return 200, resp_common, json.dumps([{"name": "Pkg.Alpha"}]).encode("utf-8")

        if "versions" not in parts:
            raise AssertionError(f"Unexpected request URL / method route: {method} {url}")

        v_idx = parts.index("versions")
        if v_idx < 2:
            raise AssertionError(f"Cannot parse package id in versions URL: {url}")
        package_name = urllib.parse.unquote(parts[v_idx - 1])

        if method == "GET":
            if package_name not in self.feed_map:
                return 404, resp_common, b'{"message":"not found"}'
            data_out = [{"id": vid, "name": vname} for vid, vname in self.feed_map[package_name]]
            return 200, resp_common, json.dumps(data_out).encode("utf-8")

        if method == "DELETE":
            last_part = parts[-1]
            if not last_part.isdigit():
                raise AssertionError(f"DELETE resource segment must be integer version ID, got {last_part!r} in {url}")
            vid_target = int(last_part)
            avail_list = self.feed_map.get(package_name, [])
            matching_names = [n for vid, n in avail_list if vid == vid_target]
            if not matching_names:
                return 404, resp_common, b'{"message":"already gone"}'
            version_name_found = matching_names[0]

            if self.inject_new_version_after_snapshot and not self._injected_already:
                self._injected_already = True
                in_new_id, in_new_name = self.inject_new_version_after_snapshot
                self.feed_map[package_name].append((in_new_id, in_new_name))

            if version_name_found in self.inject_fails_status:
                fail_code, fail_payload = self.inject_fails_status[version_name_found]
                return fail_code, resp_common, json.dumps(fail_payload).encode("utf-8")

            self.feed_map[package_name] = [(vid, n) for vid, n in avail_list if vid != vid_target]
            return 204, resp_common, b""

        raise AssertionError(f"Unsupported HTTP method in memory transport: {method}")


class TrimToolTests(unittest.TestCase):
    def setUp(self):
        self.td = tempfile.TemporaryDirectory(prefix="trim-tests-")
        self.root = Path(self.td.name)
        pkg_manifest = {
            "schemaVersion": 1,
            "version": "0.1.0-alpha",
            "packages": [
                {"id": "Pkg.Alpha", "version": "0.1.0-alpha", "project": "modules/ALP/A.csproj"},
                {"id": "Pkg.Beta", "version": "0.1.0-alpha", "project": "modules/B/B.csproj"},
            ],
        }
        (self.root / "packaging").mkdir()
        (self.root / "packaging/release-manifest.json").write_text(json.dumps(pkg_manifest))
        # Fixtures files expected path exist for load_package_specs validation:
        (self.root / "modules/ALP").mkdir(parents=True)
        (self.root / "modules/B").mkdir(parents=True)
        for rel, pid in (("modules/ALP/A.csproj", "Pkg.Alpha"), ("modules/B/B.csproj", "Pkg.Beta")):
            (self.root / rel).write_text(f'<Project><PropertyGroup><PackageId>{pid}</PackageId><Version>0.1</Version></PropertyGroup></Project>')
        self.tr = MemoryPackagesTransport()

    def tearDown(self):
        self.td.cleanup()

    def _construct_fake_client(self):
        return pmc.GitHubPackagesAdminClient(
            owner="Heretical-Solutions",
            token=FAKE_SECRET,
            api_base="https://api.github.test/mock",
            transport=self.tr,
            sleeper=lambda _sec: None,
        )

    def run_trim(self, args_rest: list[str], input_env: dict | None = None):
        fake_cli_client = self._construct_fake_client()
        merged_env = {"GITHUB_TOKEN": FAKE_SECRET}
        if input_env:
            merged_env.update(input_env)

        sout, serr = io.StringIO(), io.StringIO()
        with mock.patch.object(pmc, "GitHubPackagesAdminClient", return_value=fake_cli_client), contextlib.redirect_stdout(sout), contextlib.redirect_stderr(serr):
            try:
                exit_code = pmc.main(["--repo-root", str(self.root), "trim", "--owner", "Heretical-Solutions", *args_rest], environ=merged_env)
            except SystemExit as parser_exit:
                exit_code = int(parser_exit.code or 0)
        return int(exit_code), sout.getvalue(), serr.getvalue()

    def delete_calls(self):
        return [(u, tuple(sorted(h.items()))) for (m, u, h) in self.tr.calls_log if m == "DELETE"]

    def test_keep_latest_default_one_uses_integer_version_ids_for_manifest_only(self):
        rc_out, _, err_str = self.run_trim(["--package", "Pkg.Alpha", "--confirm-delete-versions"])
        self.assertEqual(rc_out, 0, err_str)

        deleted_urls = [u for (u, _h) in self.delete_calls()]
        target_ids = sorted(int(u.rsplit("/", 1)[-1]) for u in deleted_urls)
        # Defaults keep count is 1: highest SemVer in Alpha list is "0.2.0-alpha.2" (ID 1002, preset SemVer 0.2.0 beats 0.1.5).
        self.assertEqual(target_ids, [1001, 1003, 1004])
        self.assertFalse(any(u.endswith("/1002") for u in deleted_urls))
        self.assertFalse(any(u.endswith("/2001") for u in deleted_urls), "Beta ID was not in selection so never requested")
        self.assertFalse(any("OtherOrgPackage" in u and "/versions/" in u and u.rsplit("/", 1)[-1].isdigit() for (m, u, _h) in self.tr.calls_log if m == "DELETE"))

        remaining_alpha = [name for _vid, name in self.tr.feed_map["Pkg.Alpha"]]
        self.assertEqual(remaining_alpha, ["0.2.0-alpha.2"])
        self.transport_feed_untouched_betas_check()

        for (_url, hdrs_tuple) in self.delete_calls():
            hdr_map = dict(hdrs_tuple)
            self.assertEqual(hdr_map.get("Authorization"), f"Bearer {FAKE_SECRET}")
        for _m, u, h in self.tr.calls_log:
            self.assertNotIn(FAKE_SECRET, u)

    def transport_feed_untouched_betas_check(self):
        self.assertEqual(self.tr.feed_map["Pkg.Beta"], [(2001, "0.1.0")])
        self.assertEqual(self.tr.feed_map["OtherOrgPackage.NotInManifest"], [(9901, "1.0.0"), (9902, "9.9.9")])

    def test_keep_two_respects_semver_order_and_keeps_top_two(self):
        rc_keep2, _, err_msg = self.run_trim(["--package", "Pkg.Alpha", "--keep", "2", "--confirm-delete-versions"])
        self.assertEqual(rc_keep2, 0, err_msg)
        left_names = {n for _vid, n in self.tr.feed_map["Pkg.Alpha"]}
        self.assertEqual(len(left_names), 2)
        self.assertIn("0.2.0-alpha.2", left_names)
        # Remaining two top versions in SemVer precedence from 4 entries: `0.2.0-alpha.2` and `0.1.5` (since 0.1.5 > 0.1.3):
        self.assertEqual(left_names, {"0.2.0-alpha.2", "0.1.5"})

    def test_dry_run_default_and_forced_TRIM_DRY_RUN_never_call_DELETE(self):
        # Scenario 1: no confirm flag passed.
        rc_d, out_d, _ = self.run_trim(["--dry-run"])
        self.assertEqual(rc_d, 0)
        self.assertEqual(self.delete_calls(), [])
        # Fresh repository fixture still intact server feed count unchanged:
        self.assertEqual(len(self.tr.feed_map["Pkg.Alpha"]), 4)
        out_dir_plan = json.loads((self.root / "artifacts/package-cleanup/trim-plan.json").read_text())
        a_plan = next(p for p in out_dir_plan["plans"] if p["packageId"] == "Pkg.Alpha")
        self.assertEqual(a_plan["keepVersionNames"], ["0.2.0-alpha.2"])
        self.assertIn("DRY RUN", out_d)

        # Scenario 2: fresh new instance where operator passes --confirm-delete-versions BUT sets TRIM_DRY_RUN=1:
        self.tr = MemoryPackagesTransport()
        rc_f, out_f, _ = self.run_trim(["--confirm-delete-versions"], input_env={"TRIM_DRY_RUN": "1"})
        self.assertEqual(rc_f, 0)
        self.assertEqual(self.delete_calls(), [])
        self.assertIn("TRIM DRY RUN", out_f)

    def test_keep_zero_and_non_manifest_package_are_refused_before_any_http_call(self):
        rc0, _o, _err0 = self.run_trim(["--keep", "0", "--confirm-delete-versions"])
        self.assertEqual(rc0, 2)
        self.assertEqual(self.tr.calls_log, [], "keep=0 parser rejects with zero network traffic")

        rc_foreign, _o2, err_foreign = self.run_trim(["--package", "OtherOrgPackage.NotInManifest", "--confirm-delete-versions"])
        self.assertEqual(rc_foreign, 1)
        self.assertIn("release manifest", err_foreign)
        self.assertEqual(self.tr.calls_log, [], "non-manifest package filter refused without even calling feed")

    def test_oauth_scope_header_preflight_halts_before_first_DELETE_if_delete_packages_missing(self):
        self.tr.scopes_string = "read:packages, write:packages"  # intentionally no delete:packages scope
        code_scope_rc, _o, err_sc = self.run_trim(["--confirm-delete-versions"])
        self.assertEqual(code_scope_rc, 3, err_sc)
        self.assertEqual(self.delete_calls(), [])
        self.assertEqual(len(self.tr.calls_log), 1, "only one scope-verification GET may be performed prior to error")

    def test_real_401_or_403_delete_response_aborts_immediately_with_zero_remaining_DELETE_attempts(self):
        # First sorted non-kept candidate in plan is `0.1.5` ID 1001 (after keep 0.2.0-alpha.2):
        self.tr.inject_fails_status["0.1.5"] = (403, {"message": "Forbidden credentials"})
        code_a, _o, err_a = self.run_trim(["--package", "Pkg.Alpha", "--confirm-delete-versions"])
        self.assertEqual(code_a, 3, err_a)
        self.assertEqual(len(self.delete_calls()), 1, "must stop IMMEDIATELY after first 403 — never invade subsequent versions")
        d_url_list = [u for u, _h in self.delete_calls()]
        self.assertTrue(d_url_list[0].endswith("/1001"))
        self.assertNotIn(FAKE_SECRET, err_a)
        rep = json.loads((self.root / "artifacts/package-cleanup/trim-execution-report.json").read_text())
        self.assertFalse(rep["completed"])
        self.assertTrue(rep["abortedOnAuthError"])

        # Repeat also checking HTTP 401 auth token rejected behaviour:
        fresh_tr = MemoryPackagesTransport()
        self.tr = fresh_tr
        fresh_tr.inject_fails_status["0.1.5"] = (401, {"message": "Bad credentials"})
        code_401, _, _ = self.run_trim(["--package", "Pkg.Alpha", "--confirm-delete-versions"])
        self.assertEqual(code_401, 3)
        self.assertEqual(len(self.delete_calls()), 1)

    def test_specific_409_policy_protected_version_records_failure_and_continues_other_versions_and_exits_nonzero(self):
        self.tr.inject_fails_status["0.1.3"] = (409, {"message": "Version protected by feed retention rules"})
        rc_p, _outp, _errp = self.run_trim(["--package", "Pkg.Alpha", "--confirm-delete-versions"])
        self.assertEqual(rc_p, 1)
        remaining_after_conf = {n for _id, n in self.tr.feed_map["Pkg.Alpha"]}
        self.assertEqual(remaining_after_conf, {"0.2.0-alpha.2", "0.1.3"}, "protected version stays while all other deletable versions removed")
        rep_full = json.loads((self.root / "artifacts/package-cleanup/trim-execution-report.json").read_text(encoding="utf-8"))
        self.assertTrue(rep_full["completed"])
        self.assertEqual(rep_full["counts"], {"deleted": 2, "alreadyAbsent": 0, "failed": 1})
        self.assertIn("409", rep_full["failed"][0]["error"])

    def test_concurrently_uploaded_version_after_snapshot_never_gets_deleted_in_current_run(self):
        self.tr.inject_new_version_after_snapshot = (959599, "9.9.9")
        rc_conc, _o, err_conc = self.run_trim(["--package", "Pkg.Alpha", "--confirm-delete-versions"])
        self.assertEqual(rc_conc, 0, err_conc)
        self.assertFalse(any(u.endswith("/959599") for u, _h in self.delete_calls()), "never issue DELETE on new concurrently published ID")
        names_now_remaining = [n for _i, n in self.tr.feed_map["Pkg.Alpha"]]
        self.assertIn("9.9.9", names_now_remaining)

    def test_prerelease_latest_warning_saliently_notifies_operator_and_dry_keeps_it_safe(self):
        self.tr.feed_map["Pkg.Alpha"] = [(7001, "0.1.0-alpha.1"), (7002, "0.1.0-alpha.1.1.1")]
        code_pr, out_pr, _ = self.run_trim(["--package", "Pkg.Alpha", "--dry-run"])
        self.assertEqual(code_pr, 0)
        self.assertIn("pre-release", out_pr)
        pre_plan_doc = json.loads((self.root / "artifacts/package-cleanup/trim-plan.json").read_text(encoding="utf-8"))
        alpha_plan_row = pre_plan_doc["plans"][0]
        self.assertEqual(alpha_plan_row["keepVersionNames"], ["0.1.0-alpha.1.1.1"])
        self.assertTrue(alpha_plan_row["warnings"])

    def test_real_http_transport_to_local_loopback_server_exercises_wire_methods_json_and_basic_auth_bearer(self):
        feed_pairs = {
            "Pkg.Live": [(5011, "0.1.0-alpha.1"), (5012, "0.1.1"), (5013, "0.1.2")],
        }
        incoming_logs = []

        class MinimalGitHubSim(http.server.BaseHTTPRequestHandler):
            def do_GET(self):
                sc = "read:packages, delete:packages"
                clean_path = urllib.parse.urlsplit(self.path).path
                incoming_logs.append(("GET", self.path, self.headers.get("Authorization")))
                if clean_path.endswith("/versions"):
                    payload_arr = [{"id": vid, "name": vn} for vid, vn in feed_pairs["Pkg.Live"]]
                    blob = json.dumps(payload_arr).encode("utf-8")
                    self.send_response(200)
                    self.send_header("Content-Type", "application/json")
                    self.send_header("Content-Length", str(len(blob)))
                    self.send_header("X-OAuth-Scopes", sc)
                    self.end_headers()
                    self.wfile.write(blob)
                else:
                    small_arr = b'[{"name":"Pkg.Live"}]'
                    self.send_response(200)
                    self.send_header("Content-Type", "application/json")
                    self.send_header("Content-Length", str(len(small_arr)))
                    self.send_header("X-OAuth-Scopes", sc)
                    self.end_headers()
                    self.wfile.write(small_arr)

            def do_DELETE(self):
                clean_del_path = self.path.split("?", 1)[0]
                auth_received = self.headers.get("Authorization")
                incoming_logs.append(("DELETE", self.path, auth_received))
                if auth_received != f"Bearer {FAKE_SECRET}":
                    self.send_response(401); self.end_headers(); return
                frag = clean_del_path.rsplit("/", 1)[-1]
                if not frag.isdigit():
                    self.send_response(400); self.end_headers(); return
                target_int = int(frag)
                feed_pairs["Pkg.Live"] = [(i, n) for i, n in feed_pairs["Pkg.Live"] if i != target_int]
                self.send_response(204)
                self.send_header("Content-Length", "0")
                self.end_headers()

            def log_message(self, *a):
                pass

        test_httpd = http.server.ThreadingHTTPServer(("127.0.0.1", 0), MinimalGitHubSim)
        test_httpd.daemon_threads = True
        th = threading.Thread(target=test_httpd.serve_forever, daemon=True)
        th.start()
        try:
            url_root = f"http://127.0.0.1:{test_httpd.server_port}"
            real_client = pmc.GitHubPackagesAdminClient(
                owner="AcmeOrg", token=FAKE_SECRET, api_base=url_root, timeout_s=10.0
            )
            real_client.assert_delete_scope_ready()
            summary_obtained = pmc.execute_trim_with_fresh_package_snapshots(
                real_client, ["Pkg.Live"], keep_count=1, requested_names=["Pkg.Live"], repo_root=self.root
            )
            self.assertTrue(summary_obtained["completed"])
            self.assertEqual([n for _i, n in feed_pairs["Pkg.Live"]], ["0.1.2"])
            for m_type, path_withend, got_auth in incoming_logs:
                self.assertEqual(got_auth, f"Bearer {FAKE_SECRET}")
                self.assertNotIn(FAKE_SECRET, path_withend)
                if m_type == "DELETE":
                    clean_seg = path_withend.split("?", 1)[0].rsplit("/", 1)[-1]
                    self.assertTrue(clean_seg.isdigit())
        finally:
            test_httpd.shutdown()
            test_httpd.server_close()
            th.join(timeout=5)

