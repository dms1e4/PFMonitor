#!/usr/bin/env python3
"""Build and verify the private PFMonitor distribution package (#27).

The private package contains the monorepo sources (tracked files only), the
prebuilt self-contained `win-x64` host executable, the guided Windows wizard
(#39), a self-contained host ZIP, VERSION, SHA256SUMS.txt, third-party notices
and licenses. It never includes PawnIO, token/config files, private keys or
generated certificates.

    python3 tools/build_package.py [--out dist]
    python3 tools/build_package.py --verify dist/PFMonitor-0.1.0-private.zip

Exit code 0 only when the package (or the verification) succeeds. Only
Python's standard library, git and the prebuilt Windows executables built by
host/build.ps1 and host/build-wizard.ps1 are needed.
"""

import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parent.parent
VERSION_RE = re.compile(r"^\d+\.\d+\.\d+$")
SHA_LINE_RE = re.compile(r"^([0-9a-fA-F]{64})  (.+)$")
FIXED_ZIP_DATE = (2026, 1, 1, 0, 0, 0)

HOST_EXE_REL = "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe"
WIZARD_EXE_REL = "host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe"

VERSIONED_FILES = (
    "VERSION",
    "README.md",
    "PIANO_PC_STATS.md",
    "THIRD-PARTY-NOTICES.md",
    "docs/install.md",
    "docs/api.md",
    "docs/package.md",
    "licenses/MPL-2.0.txt",
    "licenses/MIT.txt",
    "licenses/HidSharp-LICENSE.txt",
    "licenses/Mono.Posix.NETStandard-LICENSE.txt",
    "licenses/HomeCanvas-Widgets-LICENSE.txt",
    "host/install.ps1",
    "host/uninstall.ps1",
    "host/InstallerCommon.ps1",
    "host/InstallerCertificates.ps1",
    "host/InstallerPawnio.ps1",
    "host/InstallerVerify.ps1",
    "host/build.ps1",
    "host/build-wizard.ps1",
    "host/HomeCanvasPcStats/HomeCanvasPcStats.csproj",
    "host/PFMonitor.Setup/PFMonitor.Setup.csproj",
    "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe",
    "host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe",
    "tools/install-panel-ca.sh",
    "tools/build_package.py",
    "tools/verify-package.ps1",
    "exports/dms1e4_pc_stats_custom.dart",
    "widgets/dms1e4_pc_stats/addon.json",
    "widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart",
)

FORBIDDEN_DIR_PARTS = {
    ".git",
    ".app",
    ".venv",
    ".dart_tool",
    ".fake-host",
    "__pycache__",
    "bin",
    "obj",
}
FORBIDDEN_NAMES = {
    "token.json",
    "config.json",
    "install.json",
    "ca.key",
    "server.key",
    "server.crt",
    "ca.crt",
    "pawnio_setup.exe",
}
FORBIDDEN_SUFFIXES = (".pfx", ".p12", ".snk", ".pdb", ".user", ".tmp", ".log")
ALLOWED_ARTIFACT_PREFIXES = (
    "host/artifacts/publish/win-x64/HomeCanvasPcStats.exe",
    "host/artifacts/publish/wizard-win-x64/PFMonitor.Setup.exe",
)
PRIVATE_KEY_RE = re.compile(
    rb"-----BEGIN [A-Z ]*PRIVATE KEY-----[\r\n]+[A-Za-z0-9+/=]{40,}"
)
CERTIFICATE_RE = re.compile(
    rb"-----BEGIN CERTIFICATE-----[\r\n]+[A-Za-z0-9+/=]{40,}"
)


class PackageError(Exception):
    """A package build or verification rule failed."""


def sha256_bytes(data):
    return hashlib.sha256(data).hexdigest()


def sha256_file(path):
    digest = hashlib.sha256()
    with open(path, "rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def read_version_from_file(path):
    version = Path(path).read_text(encoding="utf-8").strip()
    if not VERSION_RE.match(version):
        raise PackageError(f"VERSION non valida in {path}: {version!r}")
    return version


def csproj_version(path):
    text = Path(path).read_text(encoding="utf-8")
    match = re.search(r"<Version>([^<]+)</Version>", text)
    if not match:
        raise PackageError(f"<Version> non trovata in {path}")
    return match.group(1).strip()


def host_zip_rel(version):
    return f"host/artifacts/packages/HomeCanvasPcStats-{version}-win-x64.zip"


def check_csproj_versions(package_root, version):
    for relative in (
        "host/HomeCanvasPcStats/HomeCanvasPcStats.csproj",
        "host/PFMonitor.Setup/PFMonitor.Setup.csproj",
    ):
        path = Path(package_root) / relative
        if not path.is_file():
            raise PackageError(f"File di progetto mancante: {relative}")
        actual = csproj_version(path)
        if actual != version:
            raise PackageError(
                f"Versione incoerente in {relative}: {actual} != VERSION {version}"
            )


def is_forbidden_path(relative, version=None, allow_artifacts=False):
    rel = str(PurePosixPath(relative))
    if rel.startswith("/") or ".." in PurePosixPath(rel).parts:
        return True
    parts = PurePosixPath(rel).parts
    if any(part in FORBIDDEN_DIR_PARTS for part in parts):
        return True
    name = parts[-1].lower()
    if name in FORBIDDEN_NAMES or name.endswith(FORBIDDEN_SUFFIXES):
        return True
    if name.startswith("pawnio") and name.endswith(
        (".exe", ".dll", ".sys", ".msi", ".cab", ".zip", ".inf", ".cat")
    ):
        return True
    if rel.lower().startswith("host/artifacts/"):
        if not allow_artifacts:
            return True
        allowed = set(ALLOWED_ARTIFACT_PREFIXES)
        if version:
            allowed.add(host_zip_rel(version))
        if rel not in allowed:
            return True
    return False


def scan_file_content(relative, data):
    if is_forbidden_path(relative, allow_artifacts=True):
        return
    if PRIVATE_KEY_RE.search(data):
        raise PackageError(
            f"Possibile chiave privata nel file {relative}: pacchetto rifiutato"
        )
    if CERTIFICATE_RE.search(data):
        raise PackageError(
            f"Possibile certificato PEM incorporato in {relative}: pacchetto rifiutato"
        )
    if relative.endswith(".sh") and b"\r" in data:
        raise PackageError(
            f"Lo script {relative} contiene CR: deve avere fine riga LF prima del pacchetto"
        )


def git_tracked_files(root):
    result = subprocess.run(
        ["git", "-C", str(root), "ls-files", "-z", "--cached"],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        check=False,
    )
    if result.returncode != 0:
        raise PackageError(
            "git ls-files non riuscito: " + result.stderr.decode("utf-8", "replace")
        )
    files = []
    for raw in result.stdout.split(b"\0"):
        if not raw:
            continue
        rel = raw.decode("utf-8")
        if not (Path(root) / rel).is_file():
            raise PackageError(f"File tracciato mancante nella working tree: {rel}")
        files.append(rel)
    return sorted(set(files))


def read_git_blob(root, relative):
    result = subprocess.run(
        ["git", "-C", str(root), "cat-file", "blob", f":{relative}"],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        check=False,
    )
    if result.returncode != 0:
        raise PackageError(
            f"Lettura del contenuto tracciato non riuscita per {relative}: "
            + result.stderr.decode("utf-8", "replace")
        )
    return result.stdout


def deterministic_zip(zip_path, entries, prefix=""):
    """Write entries [(relative_path, bytes)] with fixed metadata."""
    zip_path = Path(zip_path)
    zip_path.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for relative, data in sorted(entries, key=lambda item: item[0]):
            name = f"{prefix}/{relative}" if prefix else relative
            info = zipfile.ZipInfo(name, date_time=FIXED_ZIP_DATE)
            info.compress_type = zipfile.ZIP_DEFLATED
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)


def collect_tree_entries(root):
    root = Path(root)
    entries = []
    for path in sorted(root.rglob("*")):
        if path.is_file():
            entries.append((path.relative_to(root).as_posix(), path.read_bytes()))
    return entries


def write_sha256sums(package_root):
    package_root = Path(package_root)
    lines = []
    for path in sorted(p for p in package_root.rglob("*") if p.is_file()):
        relative = path.relative_to(package_root).as_posix()
        if relative == "SHA256SUMS.txt":
            continue
        lines.append(f"{sha256_file(path)}  {relative}")
    (package_root / "SHA256SUMS.txt").write_text(
        "\n".join(lines) + "\n", encoding="utf-8", newline="\n"
    )


def build_package(root, out_dir, host_exe=None, wizard_exe=None):
    root = Path(root).resolve()
    out_dir = Path(out_dir).resolve()
    version = read_version_from_file(root / "VERSION")
    check_csproj_versions(root, version)

    host_exe = Path(host_exe).resolve() if host_exe else root / HOST_EXE_REL
    wizard_exe = Path(wizard_exe).resolve() if wizard_exe else root / WIZARD_EXE_REL
    for label, path in (("host", host_exe), ("wizard", wizard_exe)):
        if not path.is_file() or path.stat().st_size == 0:
            raise PackageError(
                f"Eseguibile {label} mancante o vuoto: {path}. "
                "Eseguire host/build.ps1 e host/build-wizard.ps1."
            )

    tracked = git_tracked_files(root)
    if not tracked:
        raise PackageError("Nessun file tracciato da git: impossibile creare il pacchetto.")
    for required in VERSIONED_FILES:
        if required in (HOST_EXE_REL, WIZARD_EXE_REL):
            continue
        if required not in tracked:
            raise PackageError(
                f"File obbligatorio non tracciato da git: {required}. Eseguire git add."
            )

    package_dir_name = f"PFMonitor-{version}"
    archive_name = f"{package_dir_name}-private.zip"
    out_dir.mkdir(parents=True, exist_ok=True)
    archive_path = out_dir / archive_name
    sidecar_path = out_dir / f"{archive_name}.sha256"

    with tempfile.TemporaryDirectory(prefix="pfmonitor-package-") as temp:
        staging_root = Path(temp) / package_dir_name
        for relative in tracked:
            if is_forbidden_path(relative):
                raise PackageError(f"File vietato tra i sorgenti del pacchetto: {relative}")
            # Legge il contenuto canonico dall'indice git: i file di testo sono LF
            # indipendentemente dal checkout Windows e il pacchetto è riproducibile.
            data = read_git_blob(root, relative)
            scan_file_content(relative, data)
            destination = staging_root / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(data)

        # Verifica che i file obbligatori siano davvero presenti nella copia
        # (gli eseguibili host/wizard vengono aggiunti subito sotto).
        for required in VERSIONED_FILES:
            if required in (HOST_EXE_REL, WIZARD_EXE_REL):
                continue
            if not (staging_root / required).is_file():
                raise PackageError(f"File obbligatorio mancante nel pacchetto: {required}")

        host_dest = staging_root / HOST_EXE_REL
        host_dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(host_exe, host_dest)
        wizard_dest = staging_root / WIZARD_EXE_REL
        wizard_dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(wizard_exe, wizard_dest)

        host_zip_path = staging_root / host_zip_rel(version)
        deterministic_zip(
            host_zip_path,
            [("HomeCanvasPcStats.exe", host_dest.read_bytes())],
        )

        for path in sorted(p for p in staging_root.rglob("*") if p.is_file()):
            relative = path.relative_to(staging_root).as_posix()
            if is_forbidden_path(relative, version=version, allow_artifacts=True):
                raise PackageError(f"File vietato nel pacchetto: {relative}")
            scan_file_content(relative, path.read_bytes())

        write_sha256sums(staging_root)
        verify_package_dir(staging_root)

        entries = collect_tree_entries(staging_root)
        deterministic_zip(archive_path, entries, prefix=package_dir_name)
        archive_hash = sha256_file(archive_path)
        sidecar_path.write_text(
            f"{archive_hash}  {archive_name}\n", encoding="utf-8", newline="\n"
        )

        with tempfile.TemporaryDirectory(prefix="pfmonitor-package-check-") as check_temp:
            extracted = extract_package(archive_path, Path(check_temp))
            summary = verify_package_dir(extracted)

    return {
        "version": version,
        "archive": archive_path,
        "archive_sha256": archive_hash,
        "sidecar": sidecar_path,
        "host_sha256": summary["host_sha256"],
        "wizard_sha256": summary["wizard_sha256"],
        "host_zip_sha256": summary["host_zip_sha256"],
        "host_zip": host_zip_path.name,
        "files": summary["files"],
    }


def parse_sha256sums(package_root):
    sums_path = Path(package_root) / "SHA256SUMS.txt"
    if not sums_path.is_file():
        raise PackageError("SHA256SUMS.txt mancante nel pacchetto")
    expected = {}
    for number, raw_line in enumerate(
        sums_path.read_text(encoding="utf-8").splitlines(), start=1
    ):
        if not raw_line.strip():
            continue
        match = SHA_LINE_RE.match(raw_line)
        if not match:
            raise PackageError(f"SHA256SUMS.txt riga {number} non valida: {raw_line!r}")
        digest = match.group(1).lower()
        relative = match.group(2)
        pure = PurePosixPath(relative)
        if (
            relative.startswith("/")
            or "\\" in relative
            or ".." in pure.parts
            or relative == "SHA256SUMS.txt"
        ):
            raise PackageError(f"Percorso non valido in SHA256SUMS.txt: {relative!r}")
        if relative in expected:
            raise PackageError(f"Voce duplicata in SHA256SUMS.txt: {relative}")
        expected[relative] = digest
    return expected


def verify_sha256sums(package_root):
    package_root = Path(package_root)
    expected = parse_sha256sums(package_root)
    actual_files = {
        p.relative_to(package_root).as_posix()
        for p in package_root.rglob("*")
        if p.is_file() and p.relative_to(package_root).as_posix() != "SHA256SUMS.txt"
    }
    missing = sorted(set(expected) - actual_files)
    if missing:
        raise PackageError("File elencati in SHA256SUMS.txt ma assenti: " + ", ".join(missing))
    extra = sorted(actual_files - set(expected))
    if extra:
        raise PackageError("File non elencati in SHA256SUMS.txt: " + ", ".join(extra))
    for relative in sorted(expected):
        actual = sha256_file(package_root / relative)
        if actual != expected[relative]:
            raise PackageError(
                f"SHA-256 non corrispondente per {relative}: atteso {expected[relative]}, trovato {actual}"
            )
    return expected


def verify_host_zip(package_root, version):
    package_root = Path(package_root)
    zip_path = package_root / host_zip_rel(version)
    if not zip_path.is_file():
        raise PackageError(f"ZIP self-contained host mancante: {host_zip_rel(version)}")
    host_path = package_root / HOST_EXE_REL
    try:
        with zipfile.ZipFile(zip_path) as archive:
            names = sorted(info.filename for info in archive.infolist() if not info.is_dir())
            if names != ["HomeCanvasPcStats.exe"]:
                raise PackageError(
                    "Lo ZIP self-contained host deve contenere solo HomeCanvasPcStats.exe, "
                    f"trovati: {names}"
                )
            embedded = archive.read("HomeCanvasPcStats.exe")
    except zipfile.BadZipFile as exc:
        raise PackageError(f"ZIP host non valido: {exc}") from exc
    if sha256_bytes(embedded) != sha256_file(host_path):
        raise PackageError(
            "HomeCanvasPcStats.exe nello ZIP host non coincide con l'eseguibile del pacchetto"
        )


def verify_package_dir(package_root):
    package_root = Path(package_root).resolve()
    if not package_root.is_dir():
        raise PackageError(f"Cartella pacchetto non trovata: {package_root}")
    version = read_version_from_file(package_root / "VERSION")
    check_csproj_versions(package_root, version)

    for relative in VERSIONED_FILES:
        path = package_root / relative
        if not path.is_file():
            raise PackageError(f"File obbligatorio mancante: {relative}")
    if not (package_root / host_zip_rel(version)).is_file():
        raise PackageError(f"ZIP self-contained host mancante: {host_zip_rel(version)}")

    for path in sorted(p for p in package_root.rglob("*") if p.is_file()):
        relative = path.relative_to(package_root).as_posix()
        if is_forbidden_path(relative, version=version, allow_artifacts=True):
            raise PackageError(f"File vietato nel pacchetto: {relative}")
        scan_file_content(relative, path.read_bytes())

    if not (package_root / "tools" / "install-panel-ca.sh").read_bytes().endswith(b"\n"):
        raise PackageError("tools/install-panel-ca.sh deve terminare con newline LF")
    if b"\r" in (package_root / "tools" / "install-panel-ca.sh").read_bytes():
        raise PackageError("tools/install-panel-ca.sh deve avere fine riga LF")

    expected = verify_sha256sums(package_root)
    verify_host_zip(package_root, version)

    return {
        "version": version,
        "files": len(expected) + 1,
        "host_sha256": sha256_file(package_root / HOST_EXE_REL),
        "wizard_sha256": sha256_file(package_root / WIZARD_EXE_REL),
        "host_zip_sha256": sha256_file(package_root / host_zip_rel(version)),
    }


def extract_package(archive_path, destination):
    archive_path = Path(archive_path)
    destination = Path(destination)
    with zipfile.ZipFile(archive_path) as archive:
        members = archive.infolist()
        if not members:
            raise PackageError("Archivio del pacchetto vuoto")
        roots = set()
        for info in members:
            name = info.filename
            pure = PurePosixPath(name)
            if name.startswith("/") or ".." in pure.parts or "\\" in name:
                raise PackageError(f"Voce non sicura nell'archivio: {name}")
            roots.add(pure.parts[0])
            target = destination / name
            if info.is_dir():
                target.mkdir(parents=True, exist_ok=True)
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            with archive.open(info) as source, open(target, "wb") as output:
                shutil.copyfileobj(source, output)
    if len(roots) != 1:
        raise PackageError(f"Radice inattesa nell'archivio: {sorted(roots)}")
    root_name = next(iter(roots))
    package_root = destination / root_name
    if not (package_root / "VERSION").is_file():
        raise PackageError("VERSION mancante nella radice del pacchetto")
    return package_root


def verify_package(path):
    path = Path(path).resolve()
    if path.is_dir():
        summary = verify_package_dir(path)
        summary["archive_sha256"] = None
        return summary
    if not path.is_file():
        raise PackageError(f"Percorso del pacchetto non trovato: {path}")
    archive_hash = sha256_file(path)
    sidecar = path.with_name(path.name + ".sha256")
    if sidecar.is_file():
        parts = sidecar.read_text(encoding="utf-8").strip().split()
        if len(parts) < 1 or parts[0].lower() != archive_hash:
            raise PackageError(
                f"SHA-256 dell'archivio non corrispondente a {sidecar.name}: "
                f"atteso {parts[0] if parts else 'n/d'}, trovato {archive_hash}"
            )
    with tempfile.TemporaryDirectory(prefix="pfmonitor-package-verify-") as temp:
        package_root = extract_package(path, Path(temp))
        summary = verify_package_dir(package_root)
    summary["archive_sha256"] = archive_hash
    return summary


def print_summary(summary, archive=None):
    print(f"Versione: {summary['version']}")
    if archive is not None:
        print(f"Pacchetto: {archive}")
        print(f"SHA-256 pacchetto: {summary.get('archive_sha256') or sha256_file(archive)}")
    print(f"Host HomeCanvasPcStats.exe SHA-256: {summary['host_sha256']}")
    print(f"Wizard PFMonitor.Setup.exe SHA-256: {summary['wizard_sha256']}")
    print(f"ZIP self-contained host SHA-256: {summary['host_zip_sha256']}")
    print(f"File verificati: {summary['files']}")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", default=str(ROOT / "dist"),
                        help="cartella di uscita per il pacchetto (default: dist)")
    parser.add_argument("--verify", metavar="PERCORSO",
                        help="verifica una cartella estratta o lo ZIP del pacchetto")
    parser.add_argument("--host-exe", help="eseguibile host alternativo (solo per test)")
    parser.add_argument("--wizard-exe", help="eseguibile wizard alternativo (solo per test)")
    args = parser.parse_args(argv)
    try:
        if args.verify:
            summary = verify_package(args.verify)
            print_summary(summary, archive=Path(args.verify) if Path(args.verify).is_file() else None)
            print("OK: pacchetto PFMonitor verificato.")
            return 0
        result = build_package(
            ROOT,
            Path(args.out),
            host_exe=args.host_exe,
            wizard_exe=args.wizard_exe,
        )
        print(f"Pacchetto creato: {result['archive']}")
        print(f"File checksum: {result['sidecar']}")
        print_summary(
            {
                "version": result["version"],
                "archive_sha256": result["archive_sha256"],
                "host_sha256": result["host_sha256"],
                "wizard_sha256": result["wizard_sha256"],
                "host_zip_sha256": result["host_zip_sha256"],
                "files": result["files"],
            },
            archive=result["archive"],
        )
        print("OK: pacchetto PFMonitor creato e verificato.")
        return 0
    except (PackageError, OSError) as exc:
        print(f"ERRORE: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
