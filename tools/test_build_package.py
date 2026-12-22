#!/usr/bin/env python3
"""Tests for tools/build_package.py: python3 tools/test_build_package.py"""

import io
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile
from contextlib import redirect_stdout, redirect_stderr
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_package as pkg  # noqa: E402

REPO_ROOT = Path(__file__).resolve().parent.parent


def run_git(cwd, *args):
    result = subprocess.run(
        ["git", "-C", str(cwd), *args],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        check=False,
    )
    if result.returncode != 0:
        raise RuntimeError(
            f"git {' '.join(args)} non riuscito: " + result.stderr.decode("utf-8", "replace")
        )


def make_fixture(base_dir, version="0.2.0", overrides=None, add_tracked=None):
    """Create a small git repository with the package's required sources."""
    root = Path(base_dir) / "repo"
    root.mkdir(parents=True, exist_ok=True)
    overrides = overrides or {}
    add_tracked = add_tracked or {}
    for relative in pkg.VERSIONED_FILES:
        if relative in (pkg.HOST_EXE_REL, pkg.WIZARD_EXE_REL, pkg.TRAY_EXE_REL):
            continue
        target = root / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        if relative == "VERSION":
            content = f"{version}\n"
        elif relative.endswith(".csproj"):
            content = (
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                f"<Version>{version}</Version>"
                "</PropertyGroup></Project>\n"
            )
        elif relative.endswith(".sh"):
            content = "#!/usr/bin/env bash\necho ok\n"
        elif relative == f"{pkg.WIDGET_DIR_REL}/addon.json":
            content = (
                '{"name":"PC stats","version":"' + pkg.WIDGET_VERSION + '"'
                ',"kind":"dart","entry":"dms1e4_pc_stats.dart"'
                ',"types":["dms1e4_pc_stats"],"permissions":["network"]}\n'
            )
        elif relative == pkg.CUSTOM_EXPORT_REL:
            content = (
                "final widgetType = DashboardWidgetType(\n"
                "  type: 'dms1e4_pc_stats',\n"
                ");\n"
                "// SecurityContext(withTrustedRoots: false)\n"
                "// badCertificateCallback sha256.convert(cert.der)\n"
            )
        else:
            content = f"contenuto di prova per {relative}\n"
        if relative in overrides:
            content = overrides[relative]
        target.write_text(content, encoding="utf-8", newline="")
    for relative, content in add_tracked.items():
        target = root / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(content, encoding="utf-8", newline="")
    (root / ".gitattributes").write_text("* -text\n", encoding="utf-8", newline="\n")
    run_git(root, "init", "-q")
    run_git(root, "add", "-A")
    binaries = Path(base_dir) / "binaries"
    binaries.mkdir(parents=True, exist_ok=True)
    host = binaries / "HomeCanvasPcStats.exe"
    wizard = binaries / "PFMonitor.Setup.exe"
    host.write_bytes(b"MZ-host-di-prova-" + b"h" * 128)
    wizard.write_bytes(b"MZ-wizard-di-prova-" + b"w" * 128)
    tray = root / pkg.TRAY_EXE_REL
    tray.parent.mkdir(parents=True, exist_ok=True)
    tray.write_bytes(b"MZ-tray-di-prova-" + b"t" * 128)
    return root, host, wizard


class BuildPackageTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.base = Path(self.temp.name)

    def tearDown(self):
        self.temp.cleanup()

    def build(self, root, host, wizard, out_name="out"):
        out_dir = self.base / out_name
        return pkg.build_package(root, out_dir, host_exe=host, wizard_exe=wizard)

    def test_build_and_verify_package(self):
        root, host, wizard = make_fixture(self.base)
        result = self.build(root, host, wizard)
        archive = result["archive"]
        self.assertTrue(archive.is_file())
        self.assertEqual(archive.name, "PFMonitor-0.2.0-windows-x64.zip")
        self.assertEqual(result["version"], "0.2.0")
        self.assertEqual(result["host_sha256"], pkg.sha256_file(host))
        self.assertEqual(result["wizard_sha256"], pkg.sha256_file(wizard))
        self.assertEqual(result["tray_sha256"], pkg.sha256_file(root / pkg.TRAY_EXE_REL))
        release_sums = Path(result["release_sums"])
        self.assertTrue(release_sums.is_file())
        self.assertEqual(release_sums.name, "PFMonitor-0.2.0-SHA256SUMS.txt")
        lines = release_sums.read_text(encoding="utf-8").splitlines()
        self.assertEqual(lines[0], f"{result['archive_sha256']}  {archive.name}")
        self.assertIn(
            f"{pkg.sha256_file(host)}  PFMonitor-0.2.0/{pkg.HOST_EXE_REL}", lines
        )
        self.assertIn(
            f"{pkg.sha256_file(wizard)}  PFMonitor-0.2.0/{pkg.WIZARD_EXE_REL}", lines
        )
        self.assertIn(
            f"{pkg.sha256_file(root / pkg.TRAY_EXE_REL)}  PFMonitor-0.2.0/{pkg.TRAY_EXE_REL}",
            lines,
        )
        self.assertIn(
            f"{pkg.sha256_file(root / pkg.CUSTOM_EXPORT_REL)}  PFMonitor-0.2.0/{pkg.CUSTOM_EXPORT_REL}",
            lines,
        )

        summary = pkg.verify_package(archive)
        self.assertEqual(summary["version"], "0.2.0")
        self.assertEqual(summary["archive_sha256"], result["archive_sha256"])
        self.assertEqual(summary["host_sha256"], pkg.sha256_file(host))
        self.assertEqual(summary["wizard_sha256"], pkg.sha256_file(wizard))
        self.assertEqual(summary["tray_sha256"], pkg.sha256_file(root / pkg.TRAY_EXE_REL))
        self.assertTrue(summary["release_sums_verified"])

        extract_dir = self.base / "extract"
        package_root = pkg.extract_package(archive, extract_dir)
        self.assertEqual(package_root.name, "PFMonitor-0.2.0")
        self.assertTrue((package_root / "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe").is_file())
        self.assertTrue((package_root / "host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe").is_file())
        self.assertTrue((package_root / "host/artifacts/publish/tray-win-x64/PFMonitor.Tray.exe").is_file())
        self.assertTrue((package_root / "host/artifacts/packages/HomeCanvasPcStats-0.2.0-win-x64.zip").is_file())
        self.assertTrue((package_root / "LICENSE").is_file())
        self.assertTrue((package_root / "assets/readme/hero.svg").is_file())
        self.assertTrue((package_root / "widgets/dms1e4_pc_stats/screenshot.png").is_file())
        self.assertTrue((package_root / "THIRD-PARTY-NOTICES.md").is_file())
        self.assertTrue((package_root / "licenses/MPL-2.0.txt").is_file())
        self.assertFalse((package_root / "host/artifacts/publish/win-x64/HomeCanvasPcStats.pdb").exists())
        self.assertFalse((package_root / ".git").exists())
        self.assertFalse((package_root / "host/bin").exists())
        self.assertFalse((package_root / "tools/install-panel-ca.sh").exists())
        self.assertFalse((package_root / "tools/test_install_panel_ca.sh").exists())

        sums = pkg.parse_sha256sums(package_root)
        self.assertIn(pkg.HOST_EXE_REL, sums)
        self.assertIn(pkg.WIZARD_EXE_REL, sums)
        self.assertIn(pkg.TRAY_EXE_REL, sums)
        self.assertIn("LICENSE", sums)
        self.assertIn(pkg.CUSTOM_EXPORT_REL, sums)
        self.assertIn("host/artifacts/packages/HomeCanvasPcStats-0.2.0-win-x64.zip", sums)
        self.assertNotIn("SHA256SUMS.txt", sums)

        host_zip = package_root / "host/artifacts/packages/HomeCanvasPcStats-0.2.0-win-x64.zip"
        with zipfile.ZipFile(host_zip) as archive_zip:
            names = archive_zip.namelist()
            self.assertEqual(names, ["HomeCanvasPcStats.exe"])
            self.assertEqual(archive_zip.read("HomeCanvasPcStats.exe"), host.read_bytes())

        # Deterministic build: building twice gives the same archive bytes.
        second = self.build(root, host, wizard, out_name="out2")
        self.assertEqual(second["archive_sha256"], result["archive_sha256"])
        self.assertEqual(
            Path(second["release_sums"]).read_text(encoding="utf-8"),
            release_sums.read_text(encoding="utf-8"),
        )

    def test_cli_build_and_verify(self):
        root, host, wizard = make_fixture(self.base)
        old_root = pkg.ROOT
        try:
            pkg.ROOT = root
            out_dir = self.base / "cli-out"
            code = pkg.main(
                ["--out", str(out_dir), "--host-exe", str(host), "--wizard-exe", str(wizard)]
            )
            self.assertEqual(code, 0)
            archive = out_dir / "PFMonitor-0.2.0-windows-x64.zip"
            self.assertTrue(archive.is_file())
            self.assertTrue((out_dir / "PFMonitor-0.2.0-SHA256SUMS.txt").is_file())
            self.assertFalse((out_dir / "PFMonitor-0.2.0-private.zip").exists())
            stdout = io.StringIO()
            with redirect_stdout(stdout):
                code = pkg.main(["--verify", str(archive)])
            self.assertEqual(code, 0)
            self.assertIn("OK: pacchetto PFMonitor verificato.", stdout.getvalue())
        finally:
            pkg.ROOT = old_root

    def test_verify_detects_tampering_missing_and_extra_files(self):
        root, host, wizard = make_fixture(self.base)
        result = self.build(root, host, wizard)
        package_root = pkg.extract_package(result["archive"], self.base / "tamper")
        readme = package_root / "README.md"
        original = readme.read_bytes()
        readme.write_bytes(original + b"alterato\n")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package_dir(package_root)
        self.assertIn("SHA-256 non corrispondente", str(ctx.exception))
        readme.write_bytes(original)

        extra = package_root / "README-extra.md"
        extra.write_text("non elencato\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package_dir(package_root)
        self.assertIn("non elencati", str(ctx.exception))
        extra.unlink()

        readme.unlink()
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package_dir(package_root)
        self.assertIn("mancante", str(ctx.exception))
        readme.write_bytes(original)
        pkg.verify_package_dir(package_root)

        sums = package_root / "SHA256SUMS.txt"
        original_sums = sums.read_text(encoding="utf-8")
        sums.write_text("non una riga valida\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError):
            pkg.verify_package_dir(package_root)
        sums.write_text(original_sums, encoding="utf-8")

        host_zip = package_root / "host/artifacts/packages/HomeCanvasPcStats-0.2.0-win-x64.zip"
        host_bytes = host.read_bytes()
        pkg.deterministic_zip(host_zip, [("HomeCanvasPcStats.exe", host_bytes + b"x"), ("extra.txt", b"x")])
        # SHA256SUMS detects the modified host zip before the inner check.
        with self.assertRaises(pkg.PackageError):
            pkg.verify_package_dir(package_root)

    def test_forbidden_files_and_content_are_rejected(self):
        root, host, wizard = make_fixture(self.base)
        # PawnIO artifact and private key/certificates in the sources.
        bad_root, bad_host, bad_wizard = make_fixture(
            self.base / "forbidden",
            add_tracked={"host/PawnIO_setup.exe": "MZ finto\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(bad_root, bad_host, bad_wizard, out_name="bad-out")
        self.assertIn("vietato", str(ctx.exception))

        key_root, key_host, key_wizard = make_fixture(
            self.base / "key",
            add_tracked={
                "notes.txt": "-----BEGIN PRIVATE KEY-----\n" + ("A" * 64) + "\n-----END PRIVATE KEY-----\n"
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(key_root, key_host, key_wizard, out_name="key-out")
        self.assertIn("chiave privata", str(ctx.exception))

        cert_root, cert_host, cert_wizard = make_fixture(
            self.base / "cert",
            add_tracked={
                "notes.txt": "-----BEGIN CERTIFICATE-----\n" + ("A" * 64) + "\n-----END CERTIFICATE-----\n"
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(cert_root, cert_host, cert_wizard, out_name="cert-out")
        self.assertIn("certificato", str(ctx.exception))

        # A bad package directory with a forbidden file is refused by verification too.
        result = self.build(root, host, wizard, out_name="good-out")
        package_root = pkg.extract_package(result["archive"], self.base / "bad-dir")
        (package_root / "ca.key").write_text("PRIVATE\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package_dir(package_root)
        self.assertIn("vietato", str(ctx.exception))

        # Short test fixtures like the ones in the repository tests are not flagged.
        short_root, short_host, short_wizard = make_fixture(
            self.base / "short",
            add_tracked={"test-sample.cs": 'var pem = "-----BEGIN PRIVATE KEY-----\\nMIIB\\n-----END PRIVATE KEY-----\\n";\n'},
        )
        self.assertEqual(self.build(short_root, short_host, short_wizard, out_name="short-out")["version"], "0.2.0")

        token_root, token_host, token_wizard = make_fixture(
            self.base / "token",
            add_tracked={"notes.txt": "ghp_" + ("a" * 36) + "\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(token_root, token_host, token_wizard, out_name="token-out")
        self.assertIn("token", str(ctx.exception))

        suffix_root, suffix_host, suffix_wizard = make_fixture(
            self.base / "suffix",
            add_tracked={"host/leak.pem": "not a real key\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(suffix_root, suffix_host, suffix_wizard, out_name="suffix-out")
        self.assertIn("vietato", str(ctx.exception))

        bundle_root, bundle_host, bundle_wizard = make_fixture(
            self.base / "bundle",
            add_tracked={"bundle/metadata.txt": "runtime extraction folder\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(bundle_root, bundle_host, bundle_wizard, out_name="bundle-out")
        self.assertIn("vietato", str(ctx.exception))

        legacy2_root, legacy2_host, legacy2_wizard = make_fixture(
            self.base / "legacy2",
            add_tracked={"tools/test_install_panel_ca.sh": "#!/usr/bin/env bash\necho old\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(legacy2_root, legacy2_host, legacy2_wizard, out_name="legacy2-out")
        self.assertIn("vietato", str(ctx.exception))

    def test_crlf_shell_script_missing_binaries_and_version_mismatch_are_rejected(self):
        crlf_root, crlf_host, crlf_wizard = make_fixture(
            self.base / "crlf",
            add_tracked={"tools/example.sh": "#!/usr/bin/env bash\r\necho ok\r\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(crlf_root, crlf_host, crlf_wizard, out_name="crlf-out")
        self.assertIn("CR", str(ctx.exception))

        legacy_root, legacy_host, legacy_wizard = make_fixture(
            self.base / "legacy-ca",
            add_tracked={"tools/install-panel-ca.sh": "#!/usr/bin/env bash\necho old\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(legacy_root, legacy_host, legacy_wizard, out_name="legacy-out")
        self.assertIn("vietato", str(ctx.exception))

        root, host, wizard = make_fixture(self.base / "missing-bin")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.build_package(root, self.base / "miss-out", host_exe=host, wizard_exe=self.base / "assente.exe")
        self.assertIn("wizard", str(ctx.exception))

        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.build_package(root, self.base / "miss-tray-out", host_exe=host, wizard_exe=wizard, tray_exe=self.base / "assente.exe")
        self.assertIn("tray", str(ctx.exception))

        mismatch_root, mismatch_host, mismatch_wizard = make_fixture(
            self.base / "mismatch",
            overrides={
                "host/PFMonitor.Setup/PFMonitor.Setup.csproj":
                    '<Project><PropertyGroup><Version>9.9.9</Version></PropertyGroup></Project>\n'
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(mismatch_root, mismatch_host, mismatch_wizard, out_name="mis-out")
        self.assertIn("Versione incoerente", str(ctx.exception))

        tray_mismatch_root, tray_mismatch_host, tray_mismatch_wizard = make_fixture(
            self.base / "tray-mismatch",
            overrides={
                "host/PFMonitor.Tray/PFMonitor.Tray.csproj":
                    '<Project><PropertyGroup><Version>9.9.9</Version></PropertyGroup></Project>\n'
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(tray_mismatch_root, tray_mismatch_host, tray_mismatch_wizard, out_name="tray-mis-out")
        self.assertIn("Versione incoerente", str(ctx.exception))

        widget_root, widget_host, widget_wizard = make_fixture(
            self.base / "widget-version",
            overrides={
                f"{pkg.WIDGET_DIR_REL}/addon.json":
                    '{"name":"PC stats","version":"0.4.0","kind":"dart",'
                    '"entry":"dms1e4_pc_stats.dart","types":["dms1e4_pc_stats"],'
                    '"permissions":["network"]}\n'
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(widget_root, widget_host, widget_wizard, out_name="widget-out")
        self.assertIn("Versione widget incoerente", str(ctx.exception))

        link_root, link_host, link_wizard = make_fixture(
            self.base / "broken-link",
            overrides={"README.md": "[missing](docs/does-not-exist.md)\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(link_root, link_host, link_wizard, out_name="link-out")
        self.assertIn("Link relativi rotti", str(ctx.exception))

        export_root, export_host, export_wizard = make_fixture(
            self.base / "export-missing",
            overrides={pkg.CUSTOM_EXPORT_REL: "final widgetType = DashboardWidgetType();\n"},
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(export_root, export_host, export_wizard, out_name="export-out")
        self.assertIn("Export Custom widget incompleto", str(ctx.exception))

    def test_sidecar_mismatch_and_cli_errors(self):
        root, host, wizard = make_fixture(self.base)
        result = self.build(root, host, wizard)
        release_sums = Path(result["release_sums"])
        original_sums = release_sums.read_text(encoding="utf-8")
        release_sums.write_text(
            ("0" * 64) + "  PFMonitor-0.2.0-windows-x64.zip\n"
            + "\n".join(original_sums.splitlines()[1:]) + "\n",
            encoding="utf-8",
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package(result["archive"])
        self.assertIn("SHA-256 dell'archivio non corrispondente", str(ctx.exception))
        self.assertIn("PFMonitor-0.2.0-SHA256SUMS.txt", str(ctx.exception))
        # Without the separate release checksum file the internal checks still
        # verify the extracted content (provenance must come from the release page).
        release_sums.unlink()
        self.assertFalse(pkg.verify_package(result["archive"])["release_sums_verified"])
        self.assertEqual(pkg.verify_package(result["archive"])["version"], "0.2.0")

        # A wrong hash for a packaged file listed in the release checksum fails.
        result2 = self.build(root, host, wizard, out_name="out-export-bad")
        bad_sums = Path(result2["release_sums"])
        text = bad_sums.read_text(encoding="utf-8")
        lines = text.splitlines()
        export_line = next(i for i, line in enumerate(lines) if line.endswith(f"  PFMonitor-0.2.0/{pkg.CUSTOM_EXPORT_REL}"))
        lines[export_line] = ("f" * 64) + lines[export_line][64:]
        bad_sums.write_text("\n".join(lines) + "\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package(result2["archive"])
        self.assertIn("SHA-256 non corrispondente", str(ctx.exception))
        self.assertIn(pkg.CUSTOM_EXPORT_REL, str(ctx.exception))

        # A missing required line (export) in the release checksum fails.
        result3 = self.build(root, host, wizard, out_name="out-export-missing")
        missing_sums = Path(result3["release_sums"])
        lines = [
            line for line in missing_sums.read_text(encoding="utf-8").splitlines()
            if not line.endswith(f"  PFMonitor-0.2.0/{pkg.CUSTOM_EXPORT_REL}")
        ]
        missing_sums.write_text("\n".join(lines) + "\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package(result3["archive"])
        self.assertIn("hash richiesti", str(ctx.exception))

        stderr = io.StringIO()
        with redirect_stderr(stderr):
            self.assertEqual(pkg.main(["--verify", str(self.base / "assente")]), 1)
        self.assertIn("ERRORE:", stderr.getvalue())

    def test_tracked_git_files_only_are_packaged(self):
        root, host, wizard = make_fixture(self.base)
        # Untracked local junk must never enter the package.
        (root / "notes-local.txt").write_text("non tracciato\n", encoding="utf-8")
        result = self.build(root, host, wizard)
        package_root = pkg.extract_package(result["archive"], self.base / "onlytracked")
        self.assertFalse((package_root / "notes-local.txt").exists())
        self.assertTrue((package_root / "docs/install.md").is_file())


class RepositoryMetadataTests(unittest.TestCase):
    def test_version_and_project_versions_match(self):
        version = pkg.read_version_from_file(REPO_ROOT / "VERSION")
        self.assertEqual(version, "0.2.0")
        pkg.check_csproj_versions(REPO_ROOT, version)

    def test_notices_and_licenses_cover_third_parties_and_exclude_pawnio(self):
        notices = (REPO_ROOT / "THIRD-PARTY-NOTICES.md").read_text(encoding="utf-8")
        for needle in (
            "LibreHardwareMonitorLib",
            "0.9.6",
            "MPL-2.0",
            "PawnIO",
            "NOT included",
            "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032",
        ):
            self.assertIn(needle, notices)
        for license_file in (
            "licenses/MPL-2.0.txt",
            "licenses/MIT.txt",
            "licenses/HidSharp-LICENSE.txt",
            "licenses/Mono.Posix.NETStandard-LICENSE.txt",
            "licenses/HomeCanvas-Widgets-LICENSE.txt",
        ):
            path = REPO_ROOT / license_file
            self.assertTrue(path.is_file(), license_file)
            self.assertGreater(path.stat().st_size, 100, license_file)

    def test_readme_links_to_latest_release_without_a_fixed_version(self):
        readme = (REPO_ROOT / "README.md").read_text(encoding="utf-8")
        self.assertIn(
            "https://img.shields.io/github/v/release/dms1e4/PFMonitor",
            readme,
        )
        self.assertIn(
            "https://github.com/dms1e4/PFMonitor/releases/latest",
            readme,
        )
        self.assertIn("PFMonitor-<version>-windows-x64.zip", readme)
        self.assertIn("PFMonitor-<version>-SHA256SUMS.txt", readme)
        self.assertNotRegex(
            readme,
            r"PFMonitor-0\.\d+\.\d+-(?:windows-x64|SHA256SUMS)",
        )

    def test_package_excludes_legacy_ca_script_and_verify_script_is_documented(self):
        verify_script = (REPO_ROOT / "tools/verify-package.ps1").read_text(encoding="utf-8")
        for needle in (
            "SHA256SUMS.txt",
            "HomeCanvasPcStats.exe",
            "PFMonitor.Setup.exe",
            "PFMonitor.Tray.exe",
            "OK: pacchetto PFMonitor",
            "PawnIO",
        ):
            self.assertIn(needle, verify_script)
        self.assertIn("tools/install-panel-ca.sh", verify_script)
        self.assertIn("Script CA obsoleto", verify_script)
        self.assertNotIn("tools/install-panel-ca.sh", pkg.VERSIONED_FILES)
        self.assertFalse((REPO_ROOT / "tools/install-panel-ca.sh").exists())
        self.assertFalse((REPO_ROOT / "tools/test_install_panel_ca.sh").exists())
        package_doc = (REPO_ROOT / "docs/package.md").read_text(encoding="utf-8")
        for needle in (
            "checksum",
            "provenance",
            "automatic update",
            "PawnIO",
            "SHA256SUMS.txt",
            "PFMonitor-0.2.0-windows-x64.zip",
            "PFMonitor-0.2.0-SHA256SUMS.txt",
            "verify-package.ps1",
            "0.5.1",
            "0.5.2",
            "no CA is installed on the Pi",
            "PFMonitor.Tray.exe",
        ):
            self.assertIn(needle, package_doc)

        release_script = (REPO_ROOT / "tools/build_release.ps1").read_text(encoding="utf-8")
        for needle in (
            "tools/build_package.py",
            "tools/verify-package.ps1",
            "host/build.ps1",
            "host/build-wizard.ps1",
            "host/build-tray.ps1",
            "export_custom_widget.py --check",
            "catalogue.py check --app",
            "PFMonitor-$version-windows-x64.zip",
            "PFMonitor-$version-SHA256SUMS.txt",
            "PFMONITOR_PACKAGE_TEST_ROOT",
        ):
            self.assertIn(needle, release_script)
        self.assertIn("PFMonitor-0.2.0-SHA256SUMS.txt", (REPO_ROOT / "docs/install.md").read_text(encoding="utf-8"))
        self.assertIn("tools/build_release.ps1", (REPO_ROOT / "tools/verify-package.ps1").read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
