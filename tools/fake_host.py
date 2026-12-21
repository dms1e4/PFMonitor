#!/usr/bin/env python3
"""Fake HTTPS host for the PFMonitor API contract (schema 1).

Standard library only. Serves the same endpoints as the real Windows host:

    GET /v1/health -> {"status": "ok", "version": "0.1.0-fake"}
    GET /v1/stats  -> schema 1 payload (see docs/api.md)

Usage:
    python3 tools/fake_host.py [--host <private IPv4>] [--port 8765]
                               [--cert CERT.pem --key KEY.pem]
                               [--scenario ok|cpu-missing|nulls|invalid-json|unknown-schema|server-error]
                               [--token TOKEN] [--delay SECONDS]
                               [--request-log FILE] [--once]

The default host is the first active RFC 1918 private IPv4 address of this
machine (10/8, 172.16/12, 192.168/16); loopback (127.0.0.1) is not accepted by
the widget's production address validation (#61). Pass --host to override it.

If --cert/--key are omitted, a temporary self-signed leaf certificate with
SAN IP:<host> is generated with OpenSSL. The printed `fingerprint=<hex>` is
the SHA-256 fingerprint of the DER leaf certificate to pin in the widget.
With --port 0 an ephemeral port is chosen and printed on stdout.
"""

import argparse
import datetime
import hashlib
import hmac
import ipaddress
import json
import os
import re
import shutil
import socket
import ssl
import subprocess
import sys
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

VERSION = "0.1.0-fake"
DEFAULT_PORT = 8765
RFC1918_NETWORKS = tuple(
    ipaddress.ip_network(network)
    for network in ("10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")
)
SCENARIOS = ("ok", "cpu-missing", "nulls", "invalid-json", "unknown-schema", "server-error")
ISSUE_CODES = (
    "cpu_usage_unavailable",
    "cpu_temp_unavailable",
    "gpu_usage_unavailable",
    "gpu_temp_unavailable",
)


def _now_utc():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def stats_body(scenario):
    """Return the raw body served by GET /v1/stats for [scenario]."""
    if scenario == "invalid-json":
        return "{not json"
    if scenario == "server-error":
        return json.dumps({"error": "internal"})

    payload = {
        "schema": 1,
        "host": "FAKE-PC",
        "time": _now_utc(),
        "cpu": {"name": "AMD Ryzen 7 5800X", "usage": 12.4, "temp": 54.0},
        "gpu": {
            "name": "NVIDIA GeForce RTX 4070",
            "usage": 33.0,
            "temp": 61.0,
            "tempKind": "core",
        },
        "issues": [],
    }

    if scenario == "cpu-missing":
        payload["cpu"]["temp"] = None
        payload["issues"] = ["cpu_temp_unavailable"]
    elif scenario == "nulls":
        payload["cpu"] = {"name": "Intel Core i5-11400F", "usage": None, "temp": None}
        payload["gpu"] = {
            "name": "AMD Radeon RX 7600",
            "usage": None,
            "temp": None,
            "tempKind": None,
        }
        payload["issues"] = list(ISSUE_CODES)
    elif scenario == "unknown-schema":
        payload["schema"] = 2
    elif scenario != "ok":
        raise ValueError(f"unknown scenario: {scenario}")

    return json.dumps(payload)


def health_body():
    return json.dumps({"status": "ok", "version": VERSION})


class FakeHostHandler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    server_version = "PFMonitorFakeHost/" + VERSION
    sys_version = ""

    def log_message(self, fmt, *args):  # keep test output quiet
        pass

    def _record_request(self):
        """Append a sanitized request marker when --request-log is set.

        Never writes header values or the bearer token: only method, path and
        whether an Authorization header was present.
        """
        path = self.server.request_log
        if not path:
            return
        line = json.dumps(
            {
                "method": self.command,
                "path": self.path,
                "hasAuthorization": "Authorization" in self.headers,
            },
            sort_keys=True,
        ) + "\n"
        with self.server.request_lock:
            with open(path, "a", encoding="utf-8") as f:
                f.write(line)

    def _send(self, status, body, content_type="application/json; charset=utf-8", extra_headers=None):
        data = body.encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("Connection", "close")
        for key, value in (extra_headers or {}).items():
            self.send_header(key, value)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(data)
        self.close_connection = True

    def _authorized(self):
        token = self.server.required_token
        if not token:
            return True
        supplied = self.headers.get("Authorization", "")
        expected = "Bearer " + token
        return hmac.compare_digest(supplied.encode("utf-8"), expected.encode("utf-8"))

    def do_GET(self):
        self._record_request()
        path = self.path.split("?", 1)[0]
        if path not in ("/v1/health", "/v1/stats"):
            self._send(404, json.dumps({"error": "not_found"}))
            return
        if not self._authorized():
            self._send(401, json.dumps({"error": "unauthorized"}), extra_headers={"WWW-Authenticate": "Bearer"})
            return
        if path == "/v1/health":
            self._send(200, health_body())
            return
        scenario = self.server.scenario
        if scenario == "server-error":
            self._send(500, stats_body(scenario))
            return
        if self.server.delay > 0:
            time.sleep(self.server.delay)
        self._send(200, stats_body(scenario))

    def _method_not_allowed(self):
        self._record_request()
        self._send(405, json.dumps({"error": "method_not_allowed"}), extra_headers={"Allow": "GET"})

    do_POST = _method_not_allowed
    do_PUT = _method_not_allowed
    do_PATCH = _method_not_allowed
    do_DELETE = _method_not_allowed
    do_HEAD = _method_not_allowed
    do_OPTIONS = _method_not_allowed


class FakeHostServer(ThreadingHTTPServer):
    daemon_threads = True
    allow_reuse_address = True

    def __init__(self, address, handler, scenario, token, delay, request_log=None):
        super().__init__(address, handler)
        self.scenario = scenario
        self.required_token = token
        self.delay = delay
        self.request_log = request_log
        self.request_lock = threading.Lock()


def is_rfc1918_ipv4(value):
    """True only for IPv4 addresses in 10/8, 172.16/12 or 192.168/16."""
    try:
        address = ipaddress.ip_address(value)
    except ValueError:
        return False
    return address.version == 4 and any(address in network for network in RFC1918_NETWORKS)


def find_private_ipv4():
    """Return the first active local RFC 1918 IPv4 address, or None.

    Standard library only. Checks hostname resolution and, where available,
    the local interface list (Linux/Unix ioctl or `ipconfig` on Windows).
    Loopback, link-local and public addresses are never returned.
    """
    candidates = []

    def add(value):
        if is_rfc1918_ipv4(value):
            normalized = str(ipaddress.ip_address(value))
            if normalized not in candidates:
                candidates.append(normalized)

    try:
        hostname = socket.gethostname()
        for info in socket.getaddrinfo(hostname, None, socket.AF_INET):
            add(info[4][0])
        for value in socket.gethostbyname_ex(hostname)[2]:
            add(value)
    except OSError:
        pass

    if not candidates and os.name == "nt":
        try:
            output = subprocess.run(
                ["ipconfig"], capture_output=True, text=True, timeout=5
            ).stdout
            for line in output.splitlines():
                if "ipv4" not in line.lower():
                    continue
                for match in re.finditer(r"\b(?:\d{1,3}\.){3}\d{1,3}\b", line):
                    add(match.group(0))
        except (OSError, subprocess.SubprocessError):
            pass
    elif not candidates and sys.platform.startswith("linux"):
        try:
            import fcntl
            import struct

            siocgifaddr = 0x8915
            for _, name in socket.if_nameindex():
                sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                try:
                    packed = fcntl.ioctl(
                        sock.fileno(),
                        siocgifaddr,
                        struct.pack("256s", name[:15].encode("utf-8")),
                    )
                    add(socket.inet_ntoa(packed[20:24]))
                except OSError:
                    pass
                finally:
                    sock.close()
        except (ImportError, OSError, AttributeError):
            pass
    elif not candidates:
        try:
            output = subprocess.run(
                ["ifconfig"], capture_output=True, text=True, timeout=5
            ).stdout
            for match in re.finditer(r"\b(?:\d{1,3}\.){3}\d{1,3}\b", output):
                add(match.group(0))
        except (OSError, subprocess.SubprocessError):
            pass

    return candidates[0] if candidates else None


def _run_openssl(args):
    result = subprocess.run(args, capture_output=True, text=True)
    if result.returncode != 0:
        raise RuntimeError("openssl failed: " + (result.stderr or result.stdout).strip())


def certificate_fingerprint(cert_path):
    """SHA-256 fingerprint (lowercase hex) of the DER leaf certificate."""
    with open(cert_path, encoding="ascii") as f:
        pem = f.read()
    der = ssl.PEM_cert_to_DER_cert(pem)
    return hashlib.sha256(der).hexdigest()


def generate_test_certs(directory, host=None):
    """Create a throwaway self-signed leaf certificate for IP:<host>.

    When [host] is None the first active RFC 1918 IPv4 address of this machine
    is used. Only RFC 1918 IPv4 addresses are accepted for generated test
    certificates (loopback is not accepted by the widget, #61).

    Returns a dict with `cert`, `key` and `fingerprint` (lowercase hex
    SHA-256 of the DER certificate).
    """
    openssl = shutil.which("openssl")
    if not openssl:
        raise RuntimeError("openssl not found on PATH: pass --cert/--key or install OpenSSL")
    if host is None:
        host = find_private_ipv4()
        if host is None:
            raise RuntimeError(
                "no RFC 1918 IPv4 address found on this machine: pass host=<private IPv4>"
            )
    if not is_rfc1918_ipv4(host):
        raise ValueError(
            f"host must be an RFC 1918 IPv4 address (10/8, 172.16/12, 192.168/16) for SAN IP:<host>: {host}"
        )
    os.makedirs(directory, exist_ok=True)
    server_key = os.path.join(directory, "server.key")
    server_crt = os.path.join(directory, "server.crt")

    _run_openssl([openssl, "genrsa", "-out", server_key, "2048"])
    _run_openssl([
        openssl, "req", "-x509", "-new", "-key", server_key, "-sha256",
        "-days", "14",
        "-subj", "/CN=PFMonitor Fake Host/O=PFMonitor",
        "-addext", "basicConstraints=critical,CA:FALSE",
        "-addext", "keyUsage=critical,digitalSignature,keyEncipherment",
        "-addext", "extendedKeyUsage=serverAuth",
        "-addext", "subjectKeyIdentifier=hash",
        "-addext", f"subjectAltName=IP:{host}",
        "-out", server_crt,
    ])
    return {
        "cert": server_crt,
        "key": server_key,
        "fingerprint": certificate_fingerprint(server_crt),
    }


def build_server(host, port, cert, key, scenario, token, delay, request_log=None):
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.minimum_version = ssl.TLSVersion.TLSv1_2
    context.load_cert_chain(certfile=cert, keyfile=key)
    server = FakeHostServer((host, port), FakeHostHandler, scenario, token, delay, request_log)
    server.socket = context.wrap_socket(server.socket, server_side=True)
    return server


def main(argv=None):
    parser = argparse.ArgumentParser(description="PFMonitor fake HTTPS host (schema 1)")
    parser.add_argument(
        "--host",
        default=None,
        help="IPv4 address to bind and use in the generated certificate SAN "
        "(default: first active RFC 1918 private IPv4 address of this machine)",
    )
    parser.add_argument("--port", type=int, default=DEFAULT_PORT)
    parser.add_argument("--cert", help="server certificate PEM (with --key)")
    parser.add_argument("--key", help="server private key PEM (with --cert)")
    parser.add_argument("--scenario", choices=SCENARIOS, default="ok")
    parser.add_argument("--token", help="require Authorization: Bearer TOKEN on both endpoints")
    parser.add_argument("--delay", type=float, default=0.0, help="seconds to wait before /v1/stats answers")
    parser.add_argument(
        "--request-log",
        help="append sanitized JSON lines (method, path, hasAuthorization) for each HTTP request",
    )
    parser.add_argument("--once", action="store_true", help="print the /v1/stats body for the scenario and exit")
    args = parser.parse_args(argv)

    if args.once:
        print(stats_body(args.scenario))
        return 0

    if bool(args.cert) != bool(args.key):
        parser.error("--cert and --key must be given together")

    if args.host is None:
        args.host = find_private_ipv4()
        if args.host is None:
            print(
                "no RFC 1918 IPv4 address found on this machine: pass --host <private IPv4>",
                file=sys.stderr,
            )
            return 2

    tempdir = None
    try:
        if args.cert:
            cert, key = args.cert, args.key
        else:
            tempdir = tempfile.TemporaryDirectory(prefix="pfmonitor-fake-host-")
            generated = generate_test_certs(tempdir.name, args.host)
            cert, key = generated["cert"], generated["key"]
        print(f"fingerprint={certificate_fingerprint(cert)}")
        try:
            server = build_server(
                args.host, args.port, cert, key, args.scenario, args.token, args.delay, args.request_log
            )
        except OSError as exc:
            print(f"cannot start server on {args.host}:{args.port}: {exc}", file=sys.stderr)
            return 1
        port = server.server_address[1]
        print(f"listening https://{args.host}:{port} (scenario={args.scenario}, version={VERSION})")
        print("ready", flush=True)
        try:
            server.serve_forever(poll_interval=0.1)
        except KeyboardInterrupt:
            pass
        finally:
            server.server_close()
        return 0
    finally:
        if tempdir is not None:
            tempdir.cleanup()


if __name__ == "__main__":
    sys.exit(main())
