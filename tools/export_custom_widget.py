#!/usr/bin/env python3
"""Generate and check the single-file HomeCanvas Custom widget export (dms1e4/PFMonitor#24).

The add-on in `widgets/dms1e4_pc_stats/` stays the multi-file canonical
source. This tool bundles it with the pure Dart schema 1 parser
`pc_stats_api.dart` (no HTTP/Flutter/Dio; the HTTP client, TLS pinning and
Bearer header live in `dms1e4_pc_stats.dart`) into one `.dart` file that can
be uploaded from the editor's **Custom widgets** page:

    python3 tools/export_custom_widget.py           # write the export
    python3 tools/export_custom_widget.py --check   # verify it is current

The export holds exactly one `.dart` file, imports no add-on-local files and
declares the top-level `final widgetType = DashboardWidgetType(...)` line the
panel looks for. No token or host address is embedded.
"""

import argparse
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WIDGET_DIR = os.path.join(ROOT, "widgets", "dms1e4_pc_stats")
API_PATH = os.path.join(WIDGET_DIR, "pc_stats_api.dart")
MAIN_PATH = os.path.join(WIDGET_DIR, "dms1e4_pc_stats.dart")
EXPORT_DIR = os.path.join(ROOT, "exports")
EXPORT_PATH = os.path.join(EXPORT_DIR, "dms1e4_pc_stats_custom.dart")

# HomeCanvas lib/services/code_widgets.dart refuses uploads larger than this.
MAX_BYTES = 256 * 1024

IMPORT_LINE = re.compile(
    r"""^[ \t]*import[ \t]+['"]([^'"]+)['"][^;]*;[ \t]*$""",
    re.MULTILINE,
)
LIBRARY_LINE = re.compile(r"^[ \t]*library[ \t]*;[ \t]*$", re.MULTILINE)
DECLARES_WIDGET_TYPE = re.compile(
    r"^[ \t]*final[ \t]+widgetType[ \t]*=[ \t]*DashboardWidgetType[ \t]*\(",
    re.MULTILINE,
)
WIDGET_TYPES_DECL = re.compile(
    r"\n(?:///[^\n]*\n)*final\s+widgetTypes\s*=\s*<DashboardWidgetType>\[[^\]]*\]\s*;\s*$"
)
OWN_IMPORT = "pc_stats_api.dart"
BARE_ISSUE_REF = re.compile(r"(?<!dms1e4/PFMonitor)#[0-9]+\b")
ALLOWED_DART_LIBS = {
    "dart:async",
    "dart:collection",
    "dart:convert",
    "dart:core",
    "dart:io",
    "dart:math",
    "dart:typed_data",
    "dart:ui",
}

HEADER = """// GENERATED FILE — do not edit by hand.
// Single-file export of the HomeCanvas "PC stats" add-on for upload from the
// editor's Custom widgets page on the pinned app-ref (see README.md,
// dms1e4/PFMonitor#24).
// Canonical multi-file sources: widgets/dms1e4_pc_stats/.
// Regenerate with: python3 tools/export_custom_widget.py
"""


def _read(path):
    with open(path, encoding="utf-8", newline="") as f:
        return f.read().replace("\r\n", "\n").replace("\r", "\n")


def _imports(source):
    return [line.strip() for line in IMPORT_LINE.findall(source)]


def _import_lines(source):
    lines = []
    for line in source.splitlines():
        if re.match(r"^\s*import\s+", line):
            lines.append(line.strip())
    return lines


def _strip_library_and_imports(source):
    source = LIBRARY_LINE.sub("", source)
    source = IMPORT_LINE.sub("", source)
    source = re.sub(r"\n{3,}", "\n\n", source)
    return source.strip()


def build_export(api_source, main_source):
    """Bundle the pure Dart parser/contract file and the widget into one file."""
    api_imports = _imports(api_source)
    main_imports = _imports(main_source)
    if OWN_IMPORT not in main_imports:
        raise ValueError(f"{MAIN_PATH} must import {OWN_IMPORT}")

    imports = []
    seen = set()
    for line in _import_lines(main_source) + _import_lines(api_source):
        uri = IMPORT_LINE.match(line)
        if uri and uri.group(1) == OWN_IMPORT:
            continue
        if line in seen:
            continue
        seen.add(line)
        imports.append(line)

    if not any("dart:convert" in line for line in imports):
        imports.insert(0, "import 'dart:convert';")

    api_body = _strip_library_and_imports(api_source)
    main_body = _strip_library_and_imports(main_source)
    main_body, removed = WIDGET_TYPES_DECL.subn("\n", main_body)
    if removed != 1:
        raise ValueError(
            "could not find the final widgetTypes declaration in "
            f"{MAIN_PATH}"
        )
    old = "final pcStatsWidgetType = DashboardWidgetType("
    if main_body.count(old) != 1:
        raise ValueError(
            "expected exactly one pcStatsWidgetType declaration in "
            f"{MAIN_PATH}"
        )
    main_body = main_body.replace(old, "final widgetType = DashboardWidgetType(")
    if "pcStatsWidgetType" in main_body:
        raise ValueError("unresolved pcStatsWidgetType reference in export")
    if main_body.count("final widgetType = DashboardWidgetType(") != 1:
        raise ValueError("export must declare widgetType exactly once")

    return (
        HEADER
        + "\n"
        + "\n".join(imports)
        + "\n\n"
        + api_body
        + "\n\n"
        + main_body.rstrip()
        + "\n"
    )


def validate_export(text):
    """Return a list of requirement violations for a single-file export."""
    errors = []
    raw = text.encode("utf-8")
    if len(raw) > MAX_BYTES:
        errors.append(
            f"export is {len(raw)} bytes, over the {MAX_BYTES}-byte "
            "Custom widget upload limit"
        )
    imports = _imports(text)
    for uri in imports:
        if uri == OWN_IMPORT or uri.endswith(".dart") and "/" not in uri and not uri.startswith("dart:"):
            errors.append(f"export imports own file '{uri}'")
        elif uri.startswith("dart:"):
            if uri not in ALLOWED_DART_LIBS:
                errors.append(f"export imports unsupported library '{uri}'")
        elif uri.startswith("package:"):
            continue
        else:
            errors.append(
                f"export imports relative or non-package file '{uri}'"
            )
    if not DECLARES_WIDGET_TYPE.search(text):
        errors.append(
            "export must declare: final widgetType = DashboardWidgetType(...);"
        )
    if "final widgetTypes" in text:
        errors.append("export should declare widgetType, not widgetTypes")
    if "type: 'dms1e4_pc_stats'" not in text:
        errors.append("export does not declare type 'dms1e4_pc_stats'")
    if not re.search(r"Authorization['\"]?\s*:\s*['\"]Bearer \$token['\"]", text):
        errors.append("export no longer sends the optional Bearer token")
    if "package:crypto/crypto.dart" not in imports:
        errors.append("export must import package:crypto/crypto.dart for pinning")
    if "package:dio/io.dart" not in imports:
        errors.append("export must import package:dio/io.dart for pinning")
    if "SecurityContext(withTrustedRoots: false)" not in text:
        errors.append("export must disable trusted roots for certificate pinning")
    if "badCertificateCallback" not in text:
        errors.append("export must pin the leaf certificate during the TLS handshake")
    if "sha256.convert(cert.der)" not in text:
        errors.append("export must compare the leaf certificate DER SHA-256")
    if "validateCertificate" in text:
        errors.append("export must not use validateCertificate for pinning")
    for term in (
        "install-panel-ca.sh",
        "Aggiornato",
        "Lettura iniziale",
        "Verifica connessione",
        "n/d",
        "utilizzo",
        "Temperatura",
        "impostazioni",
        "trust store",
    ):
        if term in text:
            errors.append(f"export contains forbidden legacy/Italian text: {term}")
    if "1.0.0-fake" in text or "test-only-fake-token" in text:
        errors.append("export contains test-only token or host fixture data")
    for match in BARE_ISSUE_REF.finditer(text):
        errors.append(
            "export contains unqualified PFMonitor issue reference "
            f"'{match.group(0)}'; use dms1e4/PFMonitor#N"
        )
    return errors


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument(
        "--check",
        action="store_true",
        help="verify the committed export matches generation and requirements",
    )
    parser.add_argument(
        "--out",
        default=EXPORT_PATH,
        help="output path (default: exports/dms1e4_pc_stats_custom.dart)",
    )
    args = parser.parse_args(argv)

    text = build_export(_read(API_PATH), _read(MAIN_PATH))
    errors = validate_export(text)
    if errors:
        for error in errors:
            print(f"export: {error}", file=sys.stderr)
        return 1

    if args.check:
        try:
            existing = _read(args.out)
        except OSError as error:
            print(f"export: cannot read {args.out}: {error}", file=sys.stderr)
            return 1
        if existing != text:
            print(
                "export: committed file is out of date; run "
                "python3 tools/export_custom_widget.py",
                file=sys.stderr,
            )
            return 1
        print(f"Custom widget export is current and valid ({len(text.encode('utf-8'))} bytes).")
        return 0

    os.makedirs(os.path.dirname(os.path.abspath(args.out)), exist_ok=True)
    with open(args.out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(
        f"Wrote {os.path.relpath(args.out, ROOT)} "
        f"({len(text.encode('utf-8'))} bytes)."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
