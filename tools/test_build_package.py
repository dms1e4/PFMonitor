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


def make_fixture(base_dir, version="0.1.0", overrides=None, add_tracked=None):
    """Create a small git repository with the package's required sources."""
    root = Path(base_dir) / "repo"
    root.mkdir(parents=True, exist_ok=True)
    overrides = overrides or {}
    add_tracked = add_tracked or {}
    for relative in pkg.VERSIONED_FILES:
        if relative in (pkg.HOST_EXE_REL, pkg.WIZARD_EXE_REL):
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
        self.assertEqual(archive.name, "PFMonitor-0.1.0-private.zip")
        self.assertEqual(result["version"], "0.1.0")
        self.assertEqual(result["host_sha256"], pkg.sha256_file(host))
        self.assertEqual(result["wizard_sha256"], pkg.sha256_file(wizard))
        sidecar = Path(result["sidecar"])
        self.assertTrue(sidecar.is_file())
        self.assertEqual(
            sidecar.read_text(encoding="utf-8"),
            f"{result['archive_sha256']}  {archive.name}\n",
        )

        summary = pkg.verify_package(archive)
        self.assertEqual(summary["version"], "0.1.0")
        self.assertEqual(summary["archive_sha256"], result["archive_sha256"])
        self.assertEqual(summary["host_sha256"], pkg.sha256_file(host))
        self.assertEqual(summary["wizard_sha256"], pkg.sha256_file(wizard))

        extract_dir = self.base / "extract"
        package_root = pkg.extract_package(archive, extract_dir)
        self.assertEqual(package_root.name, "PFMonitor-0.1.0")
        self.assertTrue((package_root / "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe").is_file())
        self.assertTrue((package_root / "host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe").is_file())
        self.assertTrue((package_root / "host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip").is_file())
        self.assertTrue((package_root / "THIRD-PARTY-NOTICES.md").is_file())
        self.assertTrue((package_root / "licenses/MPL-2.0.txt").is_file())
        self.assertFalse((package_root / "host/artifacts/publish/win-x64/HomeCanvasPcStats.pdb").exists())
        self.assertFalse((package_root / ".git").exists())
        self.assertFalse((package_root / "host/bin").exists())

        sums = pkg.parse_sha256sums(package_root)
        self.assertIn(pkg.HOST_EXE_REL, sums)
        self.assertIn(pkg.WIZARD_EXE_REL, sums)
        self.assertIn("host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip", sums)
        self.assertNotIn("SHA256SUMS.txt", sums)

        host_zip = package_root / "host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip"
        with zipfile.ZipFile(host_zip) as archive_zip:
            names = archive_zip.namelist()
            self.assertEqual(names, ["HomeCanvasPcStats.exe"])
            self.assertEqual(archive_zip.read("HomeCanvasPcStats.exe"), host.read_bytes())

        # Deterministic build: building twice gives the same archive bytes.
        second = self.build(root, host, wizard, out_name="out2")
        self.assertEqual(second["archive_sha256"], result["archive_sha256"])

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
            archive = out_dir / "PFMonitor-0.1.0-private.zip"
            self.assertTrue(archive.is_file())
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

        host_zip = package_root / "host/artifacts/packages/HomeCanvasPcStats-0.1.0-win-x64.zip"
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
        self.assertEqual(self.build(short_root, short_host, short_wizard, out_name="short-out")["version"], "0.1.0")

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

        mismatch_root, mismatch_host, mismatch_wizard = make_fixture(
            self.base / "mismatch",
            overrides={
                "host/PFMonitor.Setup/PFMonitor.Setup.csproj":
                    '<Project><PropertyGroup><Version>0.2.0</Version></PropertyGroup></Project>\n'
            },
        )
        with self.assertRaises(pkg.PackageError) as ctx:
            self.build(mismatch_root, mismatch_host, mismatch_wizard, out_name="mis-out")
        self.assertIn("Versione incoerente", str(ctx.exception))

    def test_sidecar_mismatch_and_cli_errors(self):
        root, host, wizard = make_fixture(self.base)
        result = self.build(root, host, wizard)
        sidecar = Path(result["sidecar"])
        sidecar.write_text("0" * 64 + "  PFMonitor-0.1.0-private.zip\n", encoding="utf-8")
        with self.assertRaises(pkg.PackageError) as ctx:
            pkg.verify_package(result["archive"])
        self.assertIn(".sha256", str(ctx.exception))
        self.assertIn("non corrispondente", str(ctx.exception))
        # Without sidecar the internal checks still verify the extracted content.
        sidecar.unlink()
        self.assertEqual(pkg.verify_package(result["archive"])["version"], "0.1.0")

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
        self.assertEqual(version, "0.1.0")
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

    def test_package_excludes_legacy_ca_script_and_verify_script_is_documented(self):
        verify_script = (REPO_ROOT / "tools/verify-package.ps1").read_text(encoding="utf-8")
        for needle in (
            "SHA256SUMS.txt",
            "HomeCanvasPcStats.exe",
            "PFMonitor.Setup.exe",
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
            "verifica-package",
        ):
            # The PowerShell script name is verify-package.ps1.
            if needle == "verifica-package":
                needle = "verify-package.ps1"
            self.assertIn(needle, package_doc)


if __name__ == "__main__":
    unittest.main()
