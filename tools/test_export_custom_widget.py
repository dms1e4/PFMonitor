#!/usr/bin/env python3
"""Tests for tools/export_custom_widget.py: python3 tools/test_export_custom_widget.py"""

import os
import re
import shutil
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import export_custom_widget as export  # noqa: E402


class ExportTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.api = export._read(export.API_PATH)
        cls.main = export._read(export.MAIN_PATH)
        cls.text = export.build_export(cls.api, cls.main)

    def test_committed_export_matches_generation(self):
        self.assertEqual(export._read(export.EXPORT_PATH), self.text)
        self.assertEqual(export.validate_export(self.text), [])

    def test_single_file_meets_homecanvas_custom_widget_rules(self):
        self.assertTrue(export.DECLARES_WIDGET_TYPE.search(self.text))
        self.assertIn("type: 'dms1e4_pc_stats'", self.text)
        self.assertNotIn("final widgetTypes", self.text)
        self.assertLessEqual(
            len(self.text.encode("utf-8")), export.MAX_BYTES
        )
        imports = export._imports(self.text)
        self.assertFalse(
            [u for u in imports if u.startswith(".") or u.endswith("pc_stats_api.dart")]
        )
        for uri in imports:
            self.assertTrue(
                uri.startswith("dart:") or uri.startswith("package:"),
                uri,
            )
        # No uploaded own files: all non-Dart imports are app/packages.
        self.assertNotIn("import 'pc_stats_api.dart'", self.text)

    def test_export_keeps_the_shared_messages_pinning_and_health_check(self):
        for name in (
            "pcStatsMissingAddressMessage",
            "pcStatsTlsErrorMessage",
            "pcStatsUnauthorizedMessage",
            "pcStatsCpuTempUnavailableNote",
            "CPU temperature unavailable",
            "cpu_temp_unavailable",
            "install.ps1 -Verify",
            "fetchPcStatsHealth",
            "/v1/health",
            "Check connection",
            "widget.dms1e4_pc_stats.checkConnection",
            "withTrustedRoots: false",
            "badCertificateCallback",
            "sha256.convert(cert.der)",
            "Certificate fingerprint (SHA-256)",
        ):
            self.assertIn(name, self.text)
        self.assertIn("'Authorization': 'Bearer $token'", self.text)
        self.assertIn("--rotate-token", self.text)
        self.assertNotIn("install-panel-ca.sh", self.text)
        self.assertNotIn("validateCertificate", self.text)
        self.assertNotIn("Verifica connessione", self.text)
        self.assertNotIn("Aggiornato", self.text)
        self.assertNotIn("Lettura iniziale", self.text)
        self.assertNotIn("n/d", self.text)

    def test_export_is_one_dart_file_in_exports(self):
        files = sorted(os.listdir(export.EXPORT_DIR))
        self.assertIn("dms1e4_pc_stats_custom.dart", files)
        self.assertEqual(
            [f for f in files if f.endswith(".dart")],
            ["dms1e4_pc_stats_custom.dart"],
        )
        self.assertTrue(
            re.match(r"^[a-z][a-z0-9_]*\.dart$", "dms1e4_pc_stats_custom.dart")
        )

    def test_no_bare_pfmonitor_issue_references_in_widget_or_export(self):
        self.assertIn("dms1e4/PFMonitor#24", self.text)
        self.assertIsNone(export.BARE_ISSUE_REF.search(self.text))
        self.assertIsNone(export.BARE_ISSUE_REF.search(export.HEADER))
        widget_root = export.WIDGET_DIR
        text_files = []
        for base, _dirs, files in os.walk(widget_root):
            for name in files:
                if name.endswith((".dart", ".json")):
                    text_files.append(os.path.join(base, name))
        self.assertTrue(text_files)
        for path in sorted(text_files):
            text = export._read(path)
            match = export.BARE_ISSUE_REF.search(text)
            self.assertIsNone(
                match,
                f"{os.path.relpath(path, export.ROOT)} contains bare issue "
                f"reference {match.group(0) if match else ''}",
            )

    def test_validation_refuses_own_import_missing_widget_type_and_oversize(self):
        good = self.text
        self.assertEqual(export.validate_export(good), [])
        self.assertTrue(
            export.validate_export("import 'pc_stats_api.dart';\n" + good)
        )
        self.assertTrue(
            any(
                "unqualified PFMonitor issue" in e
                for e in export.validate_export(good + "\n// #61\n")
            )
        )
        self.assertTrue(
            export.validate_export(
                good.replace("final widgetType = DashboardWidgetType(", "final x = (", 1)
            )
        )
        oversized = good + ("\n// " + "x" * export.MAX_BYTES)
        self.assertTrue(
            any("over the" in e for e in export.validate_export(oversized))
        )
        self.assertTrue(export.validate_export("import 'dart:ffi';\n" + good))
        self.assertTrue(
            export.validate_export(good.replace("withTrustedRoots: false", "withTrustedRoots: true", 1))
        )
        self.assertTrue(
            export.validate_export(good.replace("badCertificateCallback", "certificateCallback", 1))
        )
        self.assertTrue(
            export.validate_export(good + "\nfinal validateCertificate = null;\n")
        )
        self.assertTrue(
            export.validate_export(good + "\n// Aggiornato\n")
        )

    def test_widget_types_declaration_is_required_in_canonical_source(self):
        with self.assertRaises(ValueError):
            export.build_export(self.api, self.main.replace("final widgetTypes", "final otherTypes"))

    def test_check_detects_outdated_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = os.path.join(tmp, os.path.basename(export.EXPORT_PATH))
            shutil.copyfile(export.EXPORT_PATH, out)
            self.assertEqual(export.main(["--check", "--out", out]), 0)
            with open(out, "a", encoding="utf-8") as f:
                f.write("\n// stale\n")
            self.assertEqual(export.main(["--check", "--out", out]), 1)


if __name__ == "__main__":
    unittest.main()
