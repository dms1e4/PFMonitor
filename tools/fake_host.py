#!/usr/bin/env python3
"""Fake HTTPS host for the PFMonitor API contract (schema 1).

Standard library only. Serves the same endpoints as the real Windows host:

    GET /v1/health -> {"status": "ok", "version": "0.1.0-fake"}
    GET /v1/stats  -> schema 1 payload (see docs/api.md)

Usage:
    python3 tools/fake_host.py [--host 127.0.0.1] [--port 8765]
                               [--cert CERT.pem --key KEY.pem]
                               [--scenario ok|cpu-missing|nulls|invalid-json|unknown-schema|server-error]
                               [--token TOKEN] [--delay SECONDS] [--once]

If --cert/--key are omitted, temporary test certificates (CA + server with
SAN IP:127.0.0.1, DNS:localhost) are generated with OpenSSL and the CA path
is printed on stdout. With --port 0 an ephemeral port is chosen and printed.
"""

import argparse
import datetime
import hmac
import json
import os
import shutil
import ssl
import subprocess
import sys
import tempfile
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

VERSION = "0.1.0-fake"
DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 8765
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

    def __init__(self, address, handler, scenario, token, delay):
        super().__init__(address, handler)
        self.scenario = scenario
        self.required_token = token
        self.delay = delay


def _run_openssl(args):
    result = subprocess.run(args, capture_output=True, text=True)
    if result.returncode != 0:
        raise RuntimeError("openssl failed: " + (result.stderr or result.stdout).strip())


def generate_test_certs(directory):
    """Create a throwaway CA and server certificate for 127.0.0.1/localhost."""
    openssl = shutil.which("openssl")
    if not openssl:
        raise RuntimeError("openssl not found on PATH: pass --cert/--key or install OpenSSL")
    os.makedirs(directory, exist_ok=True)
    ca_key = os.path.join(directory, "ca.key")
    ca_crt = os.path.join(directory, "ca.crt")
    server_key = os.path.join(directory, "server.key")
    server_csr = os.path.join(directory, "server.csr")
    server_crt = os.path.join(directory, "server.crt")
    ext = os.path.join(directory, "server.ext")

    _run_openssl([openssl, "genrsa", "-out", ca_key, "3072"])
    _run_openssl([
        openssl, "req", "-x509", "-new", "-key", ca_key, "-sha256", "-days", "30",
        "-subj", "/CN=PFMonitor Fake Host Test CA/O=PFMonitor",
        "-addext", "basicConstraints=critical,CA:TRUE,pathlen:0",
        "-addext", "keyUsage=critical,keyCertSign,cRLSign",
        "-addext", "subjectKeyIdentifier=hash",
        "-out", ca_crt,
    ])
    _run_openssl([openssl, "genrsa", "-out", server_key, "2048"])
    _run_openssl([openssl, "req", "-new", "-key", server_key, "-subj", "/CN=localhost", "-out", server_csr])
    with open(ext, "w", encoding="ascii") as f:
        f.write(
            "basicConstraints=critical,CA:FALSE\n"
            "keyUsage=critical,digitalSignature,keyEncipherment\n"
            "extendedKeyUsage=serverAuth\n"
            "subjectKeyIdentifier=hash\n"
            "authorityKeyIdentifier=keyid,issuer\n"
            "subjectAltName=IP:127.0.0.1,DNS:localhost\n"
        )
    _run_openssl([
        openssl, "x509", "-req", "-in", server_csr, "-CA", ca_crt, "-CAkey", ca_key,
        "-CAcreateserial", "-out", server_crt, "-days", "14", "-sha256", "-extfile", ext,
    ])
    return ca_crt, server_crt, server_key


def build_server(host, port, cert, key, scenario, token, delay):
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.minimum_version = ssl.TLSVersion.TLSv1_2
    context.load_cert_chain(certfile=cert, keyfile=key)
    server = FakeHostServer((host, port), FakeHostHandler, scenario, token, delay)
    server.socket = context.wrap_socket(server.socket, server_side=True)
    return server


def main(argv=None):
    parser = argparse.ArgumentParser(description="PFMonitor fake HTTPS host (schema 1)")
    parser.add_argument("--host", default=DEFAULT_HOST)
    parser.add_argument("--port", type=int, default=DEFAULT_PORT)
    parser.add_argument("--cert", help="server certificate PEM (with --key)")
    parser.add_argument("--key", help="server private key PEM (with --cert)")
    parser.add_argument("--scenario", choices=SCENARIOS, default="ok")
    parser.add_argument("--token", help="require Authorization: Bearer TOKEN on both endpoints")
    parser.add_argument("--delay", type=float, default=0.0, help="seconds to wait before /v1/stats answers")
    parser.add_argument("--once", action="store_true", help="print the /v1/stats body for the scenario and exit")
    args = parser.parse_args(argv)

    if args.once:
        print(stats_body(args.scenario))
        return 0

    if bool(args.cert) != bool(args.key):
        parser.error("--cert and --key must be given together")

    tempdir = None
    try:
        if args.cert:
            cert, key = args.cert, args.key
        else:
            tempdir = tempfile.TemporaryDirectory(prefix="pfmonitor-fake-host-")
            ca, cert, key = generate_test_certs(tempdir.name)
            print(f"ca={ca}")
        try:
            server = build_server(args.host, args.port, cert, key, args.scenario, args.token, args.delay)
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
