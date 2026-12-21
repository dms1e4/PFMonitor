#!/usr/bin/env python3
"""Tests for tools/fake_host.py: python3 tools/test_fake_host.py"""

import hashlib
import http.client
import json
import os
import shutil
import ssl
import subprocess
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake_host  # noqa: E402

FAKE_HOST = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fake_host.py")


class FakeHostTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        if not shutil.which("openssl"):
            raise unittest.SkipTest("openssl not available")
        cls.host = fake_host.find_private_ipv4()
        if cls.host is None:
            raise unittest.SkipTest(
                "no RFC 1918 private IPv4 address available on this machine"
            )
        cls.tempdir = tempfile.TemporaryDirectory(prefix="pfmonitor-fake-host-test-")
        cls.setup = fake_host.generate_test_certs(cls.tempdir.name, cls.host)
        cls.cert = cls.setup["cert"]
        cls.key = cls.setup["key"]
        cls.fingerprint = cls.setup["fingerprint"]
        # A self-signed leaf is its own trust anchor for this test-only client.
        cls.ssl_context = ssl.create_default_context(cafile=cls.cert)

    @classmethod
    def tearDownClass(cls):
        cls.tempdir.cleanup()

    def start(self, *extra):
        proc = subprocess.Popen(
            [
                sys.executable,
                FAKE_HOST,
                "--host",
                self.host,
                "--port",
                "0",
                "--cert",
                self.cert,
                "--key",
                self.key,
                *extra,
            ],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
        )
        self.addCleanup(self._stop, proc)
        fingerprint = None
        line = ""
        prefix = f"listening https://{self.host}:"
        for _ in range(8):
            line = proc.stdout.readline().strip()
            if line.startswith("fingerprint="):
                fingerprint = line.split("=", 1)[1]
            if line.startswith(prefix):
                break
        if not line.startswith(prefix):
            stderr = proc.stderr.read()
            self.fail(f"fake host did not start: {line!r} stderr={stderr!r}")
        self.assertEqual(fingerprint, self.fingerprint)
        port = int(line.split(prefix, 1)[1].split(" ", 1)[0])
        ready = proc.stdout.readline().strip()
        self.assertEqual(ready, "ready")
        return port

    @staticmethod
    def _stop(proc):
        if proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=5)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait(timeout=5)
        for stream in (proc.stdout, proc.stderr):
            if stream:
                stream.close()

    def request(self, port, path, method="GET", headers=None, timeout=5):
        conn = http.client.HTTPSConnection(self.host, port, context=self.ssl_context, timeout=timeout)
        try:
            conn.request(method, path, headers=headers or {})
            response = conn.getresponse()
            body = response.read().decode("utf-8", "replace")
            return response.status, dict(response.getheaders()), body
        finally:
            conn.close()

    def test_private_host_is_rfc1918_and_generated_certs_reject_loopback(self):
        self.assertTrue(fake_host.is_rfc1918_ipv4(self.host))
        for value in ("127.0.0.1", "127.1", "169.254.169.254", "8.8.8.8", "::1", "not-an-ip"):
            self.assertFalse(fake_host.is_rfc1918_ipv4(value), value)
        for network in ("10.0.0.0", "10.255.255.255", "172.16.0.0", "172.31.255.255", "192.168.0.0", "192.168.255.255"):
            self.assertTrue(fake_host.is_rfc1918_ipv4(network), network)
        with tempfile.TemporaryDirectory(prefix="pfmonitor-fake-loopback-") as tmp:
            with self.assertRaises(ValueError):
                fake_host.generate_test_certs(tmp, "127.0.0.1")

    def test_self_signed_leaf_fingerprint_and_san(self):
        self.assertRegex(self.fingerprint, r"^[0-9a-f]{64}$")
        with open(self.cert, encoding="ascii") as f:
            pem = f.read()
        self.assertEqual(
            self.fingerprint,
            hashlib.sha256(ssl.PEM_cert_to_DER_cert(pem)).hexdigest(),
        )
        openssl = shutil.which("openssl")
        out = subprocess.run(
            [openssl, "x509", "-in", self.cert, "-noout", "-subject", "-issuer", "-ext", "subjectAltName"],
            capture_output=True,
            text=True,
            check=True,
        ).stdout
        subjects = [line for line in out.splitlines() if line.startswith(("subject=", "issuer="))]
        self.assertEqual(len(subjects), 2)
        self.assertEqual(subjects[0].split("=", 1)[1], subjects[1].split("=", 1)[1])
        self.assertIn(f"IP Address:{self.host}", out)

    def test_health_and_stats_over_https(self):
        port = self.start("--scenario", "ok")
        status, headers, body = self.request(port, "/v1/health")
        self.assertEqual(status, 200)
        self.assertEqual(json.loads(body), {"status": "ok", "version": fake_host.VERSION})
        self.assertIn("application/json", headers.get("Content-Type", ""))

        status, _, body = self.request(port, "/v1/stats")
        self.assertEqual(status, 200)
        stats = json.loads(body)
        self.assertEqual(stats["schema"], 1)
        self.assertEqual(stats["host"], "FAKE-PC")
        self.assertRegex(stats["time"], r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$")
        self.assertEqual(stats["cpu"], {"name": "AMD Ryzen 7 5800X", "usage": 12.4, "temp": 54.0})
        self.assertEqual(stats["gpu"]["tempKind"], "core")
        self.assertEqual(stats["issues"], [])

    def test_scenarios(self):
        port = self.start("--scenario", "cpu-missing")
        stats = json.loads(self.request(port, "/v1/stats")[2])
        self.assertIsNone(stats["cpu"]["temp"])
        self.assertEqual(stats["issues"], ["cpu_temp_unavailable"])
        self.assertEqual(self.request(port, "/v1/health")[0], 200)

        port = self.start("--scenario", "nulls")
        stats = json.loads(self.request(port, "/v1/stats")[2])
        self.assertIsNone(stats["cpu"]["usage"])
        self.assertIsNone(stats["gpu"]["temp"])
        self.assertIsNone(stats["gpu"]["tempKind"])
        self.assertEqual(set(stats["issues"]), set(fake_host.ISSUE_CODES))

        port = self.start("--scenario", "unknown-schema")
        self.assertEqual(json.loads(self.request(port, "/v1/stats")[2])["schema"], 2)

        port = self.start("--scenario", "invalid-json")
        status, _, body = self.request(port, "/v1/stats")
        self.assertEqual(status, 200)
        self.assertEqual(body, "{not json")

        port = self.start("--scenario", "server-error")
        status, _, _ = self.request(port, "/v1/stats")
        self.assertEqual(status, 500)

    def test_routes_and_methods(self):
        port = self.start()
        self.assertEqual(self.request(port, "/other")[0], 404)
        status, headers, _ = self.request(port, "/v1/stats", method="POST")
        self.assertEqual(status, 405)
        self.assertEqual(headers.get("Allow"), "GET")
        self.assertEqual(self.request(port, "/v1/health", method="DELETE")[0], 405)

    def test_plain_http_is_not_served(self):
        port = self.start()
        conn = http.client.HTTPConnection(self.host, port, timeout=5)
        try:
            with self.assertRaises((OSError, http.client.HTTPException)):
                conn.request("GET", "/v1/health")
                conn.getresponse()
        finally:
            conn.close()

    def test_untrusted_client_rejects_certificate(self):
        port = self.start()
        untrusted = ssl.create_default_context()
        conn = http.client.HTTPSConnection(self.host, port, context=untrusted, timeout=5)
        try:
            with self.assertRaises(ssl.SSLCertVerificationError):
                conn.request("GET", "/v1/health")
                conn.getresponse()
        finally:
            conn.close()

    def test_bearer_token(self):
        port = self.start("--token", "fake-test-token")
        status, headers, _ = self.request(port, "/v1/health")
        self.assertEqual(status, 401)
        self.assertEqual(headers.get("WWW-Authenticate"), "Bearer")
        self.assertEqual(self.request(port, "/v1/stats")[0], 401)
        self.assertEqual(self.request(port, "/v1/stats", headers={"Authorization": "Bearer wrong"})[0], 401)
        self.assertEqual(self.request(port, "/v1/health", headers={"Authorization": "Bearer fake-test-token"})[0], 200)
        self.assertEqual(self.request(port, "/v1/stats", headers={"Authorization": "Bearer fake-test-token"})[0], 200)

    def test_delay_applies_to_stats(self):
        port = self.start("--delay", "0.4")
        start = __import__("time").monotonic()
        self.assertEqual(self.request(port, "/v1/stats")[0], 200)
        self.assertGreaterEqual(__import__("time").monotonic() - start, 0.35)

    def test_once_prints_scenario_body(self):
        out = subprocess.run(
            [sys.executable, FAKE_HOST, "--scenario", "cpu-missing", "--once"],
            capture_output=True, text=True, check=True,
        ).stdout
        stats = json.loads(out)
        self.assertEqual(stats["schema"], 1)
        self.assertEqual(stats["issues"], ["cpu_temp_unavailable"])

    def test_request_log_records_sanitized_requests_without_token(self):
        log = os.path.join(self.tempdir.name, "requests.jsonl")
        port = self.start("--token", "fake-test-token", "--request-log", log)
        self.assertEqual(self.request(port, "/v1/health")[0], 401)
        self.assertEqual(
            self.request(port, "/v1/stats", headers={"Authorization": "Bearer fake-test-token"})[0],
            200,
        )
        with open(log, encoding="utf-8") as f:
            lines = [json.loads(line) for line in f if line.strip()]
        self.assertEqual(len(lines), 2)
        self.assertEqual(lines[0]["method"], "GET")
        self.assertEqual(lines[0]["path"], "/v1/health")
        self.assertIs(lines[0]["hasAuthorization"], False)
        self.assertEqual(lines[1]["path"], "/v1/stats")
        self.assertIs(lines[1]["hasAuthorization"], True)
        with open(log, encoding="utf-8") as f:
            raw_log = f.read()
        self.assertNotIn("fake-test-token", raw_log)


if __name__ == "__main__":
    unittest.main()
