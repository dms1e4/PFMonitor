import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:home_canvas/dashboard/dashboard_model.dart';
import 'package:home_canvas/dashboard/dashboard_theme.dart';
import 'package:home_canvas/dashboard/widget_registry.dart';
import 'package:home_canvas/dashboard/widgets/custom/addons/dms1e4_pc_stats/dms1e4_pc_stats.dart';
import 'package:home_canvas/dashboard/widgets/custom/addons/dms1e4_pc_stats/pc_stats_api.dart';

/// Test-only token, clearly not a real credential.
const String _fakeToken = 'test-only-fake-token';

class _FakeHostSetup {
  _FakeHostSetup({
    required this.host,
    required this.tempDir,
    required this.certPath,
    required this.keyPath,
    required this.fingerprint,
  });

  final String host;
  final Directory tempDir;
  final String certPath;
  final String keyPath;
  final String fingerprint;
}

bool _isRfc1918Ipv4(String address) {
  final parts = address.split('.');
  if (parts.length != 4) return false;
  final octets = <int>[];
  for (final part in parts) {
    final value = int.tryParse(part);
    if (value == null || value < 0 || value > 255) return false;
    if (part.length > 1 && part.startsWith('0')) return false;
    octets.add(value);
  }
  final first = octets[0];
  final second = octets[1];
  return first == 10 ||
      (first == 172 && second >= 16 && second <= 31) ||
      (first == 192 && second == 168);
}

/// Finds a local RFC 1918 private IPv4 address for real-TLS fake-host tests.
///
/// The widget only accepts RFC 1918 addresses (dms1e4/PFMonitor#61), so
/// loopback cannot be used here. When no such address is available the tests
/// are skipped with a clear reason.
Future<String?> _findRfc1918Address() async {
  final interfaces = await NetworkInterface.list(
    type: InternetAddressType.IPv4,
    includeLoopback: false,
  );
  for (final interface in interfaces) {
    for (final address in interface.addresses) {
      if (_isRfc1918Ipv4(address.address)) return address.address;
    }
  }
  return null;
}

class _FakeHost {
  _FakeHost(this.process, this.port);

  final Process process;
  final int port;

  Future<void> stop() async {
    try {
      process.kill();
    } catch (_) {}
    try {
      await process.exitCode.timeout(const Duration(seconds: 5));
    } on TimeoutException {
      try {
        process.kill(ProcessSignal.sigkill);
      } catch (_) {}
    }
  }
}

String _findFakeHost() {
  final configured = Platform.environment['PFMONITOR_FAKE_HOST'];
  if (configured != null &&
      configured.isNotEmpty &&
      File(configured).existsSync()) {
    return File(configured).absolute.path;
  }
  final tools = Platform.environment['PFMONITOR_TOOLS'];
  if (tools != null && tools.isNotEmpty) {
    final candidate = File('$tools${Platform.pathSeparator}fake_host.py');
    if (candidate.existsSync()) return candidate.absolute.path;
  }
  var directory = Directory.current.absolute;
  for (var depth = 0; depth < 8; depth++) {
    final candidates = <String>[
      '${directory.path}/tools/fake_host.py',
      '${directory.path}/../tools/fake_host.py',
      '${directory.path}/../catalogue/tools/fake_host.py',
      '${directory.path}/catalogue/tools/fake_host.py',
    ];
    for (final candidate in candidates) {
      if (File(candidate).existsSync()) return File(candidate).absolute.path;
    }
    final parent = directory.parent;
    if (parent.path == directory.path) break;
    directory = parent;
  }
  throw StateError(
    'tools/fake_host.py not found: set PFMONITOR_FAKE_HOST to its path.',
  );
}

String _python() {
  final configured = Platform.environment['PFMONITOR_PYTHON'];
  if (configured != null && configured.isNotEmpty) return configured;
  return Platform.isWindows ? 'python' : 'python3';
}

Future<_FakeHostSetup> _createSetup(String host) async {
  final script = _findFakeHost();
  final toolsDir = File(script).parent.path;
  final tempDir = await Directory.systemTemp.createTemp(
    'pfmonitor-widget-test-',
  );
  final result = await Process.run(_python(), <String>[
    '-c',
    'import json, sys; sys.path.insert(0, sys.argv[1]); import fake_host; '
        'print(json.dumps(fake_host.generate_test_certs(sys.argv[2], sys.argv[3])))',
    toolsDir,
    tempDir.path,
    host,
  ]);
  if (result.exitCode != 0) {
    try {
      tempDir.deleteSync(recursive: true);
    } catch (_) {}
    throw StateError('Could not generate test certificates: ${result.stderr}');
  }
  final generated = jsonDecode(result.stdout as String) as Map<String, dynamic>;
  return _FakeHostSetup(
    host: host,
    tempDir: tempDir,
    certPath: generated['cert'] as String,
    keyPath: generated['key'] as String,
    fingerprint: generated['fingerprint'] as String,
  );
}

Future<_FakeHost> _startFakeHost(
  _FakeHostSetup setup, {
  String scenario = 'ok',
  String? token,
  double? delay,
  int port = 0,
  String? requestLog,
}) async {
  final args = <String>[
    _findFakeHost(),
    '--host',
    setup.host,
    '--port',
    '$port',
    '--cert',
    setup.certPath,
    '--key',
    setup.keyPath,
    '--scenario',
    scenario,
  ];
  if (token != null) args.addAll(<String>['--token', token]);
  if (delay != null) args.addAll(<String>['--delay', delay.toString()]);
  if (requestLog != null) {
    args.addAll(<String>['--request-log', requestLog]);
  }
  final process = await Process.start(_python(), args);
  final ready = Completer<_FakeHost>();
  final stderrBuffer = StringBuffer();
  process.stderr.transform(utf8.decoder).listen(stderrBuffer.write);
  int? boundPort;
  String? printedFingerprint;
  final listeningPrefix = 'listening https://${setup.host}:';
  process.stdout
      .transform(utf8.decoder)
      .transform(const LineSplitter())
      .listen(
        (line) {
          if (line.startsWith('fingerprint=')) {
            printedFingerprint = line.substring('fingerprint='.length).trim();
          }
          if (line.startsWith(listeningPrefix)) {
            final rest = line.substring(listeningPrefix.length);
            boundPort = int.tryParse(rest.split(' ').first);
          }
          if (line.trim() == 'ready' &&
              boundPort != null &&
              printedFingerprint == setup.fingerprint &&
              !ready.isCompleted) {
            ready.complete(_FakeHost(process, boundPort!));
          }
        },
        onDone: () {
          if (!ready.isCompleted) {
            ready.completeError(
              StateError('Fake host did not start: ${stderrBuffer.toString()}'),
            );
          }
        },
      );
  try {
    return await ready.future.timeout(const Duration(seconds: 20));
  } catch (_) {
    try {
      process.kill();
    } catch (_) {}
    rethrow;
  }
}

/// Bypasses Flutter test's mock HTTP override so tests reach the real local
/// fake host; the production client still pins the leaf certificate itself.
Future<T> _withRealHttp<T>(Future<T> Function() action) async {
  final previous = HttpOverrides.current;
  HttpOverrides.global = null;
  try {
    return await action();
  } finally {
    HttpOverrides.global = previous;
  }
}

DashboardWidgetContext _ctx(
  String address, {
  String? token,
  String? fingerprint,
}) {
  final options = <String, dynamic>{'address': address};
  if (fingerprint != null) options['fingerprint'] = fingerprint;
  if (token != null) options['token'] = token;
  return DashboardWidgetContext(
    config: DashboardWidgetConfig(
      id: 'w1',
      type: pcStatsType,
      x: 0,
      y: 0,
      width: 3,
      height: 3,
      options: options,
    ),
    theme: kBuiltInThemes.first,
  );
}

String _colonFingerprint(String fingerprint) {
  final upper = fingerprint.toUpperCase();
  return [for (var i = 0; i < upper.length; i += 2) upper.substring(i, i + 2)]
      .join(':');
}

String _readLogIfPresent(String path) {
  final file = File(path);
  return file.existsSync() ? file.readAsStringSync() : '';
}

void main() {
  late _FakeHostSetup setup;
  late _FakeHostSetup impostorSetup;
  late String host;
  var hasSetup = false;

  setUpAll(() async {
    final found = await _findRfc1918Address();
    if (found == null) return;
    host = found;
    setup = await _createSetup(host);
    impostorSetup = await _createSetup(host);
    hasSetup = true;
    expect(impostorSetup.fingerprint, isNot(setup.fingerprint));
  });

  tearDownAll(() {
    if (!hasSetup) return;
    for (final dir in <Directory>[setup.tempDir, impostorSetup.tempDir]) {
      try {
        dir.deleteSync(recursive: true);
      } catch (_) {}
    }
  });

  void privateHostTest(String description, Future<void> Function() body) {
    test(description, () async {
      if (!hasSetup) {
        markTestSkipped(
          'No RFC 1918 IPv4 address available for the fake-host tests.',
        );
        return;
      }
      await body();
    });
  }

  privateHostTest(
    'fetches a complete response over HTTPS with the pinned cert',
    () async {
      final server = await _startFakeHost(setup, scenario: 'ok');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      final snapshot = await _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      );

      expect(snapshot.schema, 1);
      expect(snapshot.host, 'FAKE-PC');
      expect(snapshot.cpu.usage, 12.4);
      expect(snapshot.cpu.temp, 54.0);
      expect(snapshot.gpu.usage, 33.0);
      expect(snapshot.gpu.temp, 61.0);
      expect(snapshot.gpu.tempKind, 'core');
      expect(snapshot.issues, isEmpty);
    },
  );

  privateHostTest(
    'normalizes uppercase, colon-separated and spaced fingerprint input',
    () async {
      final server = await _startFakeHost(setup, scenario: 'ok');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      final raw =
          ' ${_colonFingerprint(setup.fingerprint).replaceAll(':', ' : ')} ';
      final snapshot = await _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: raw)),
      );
      expect(snapshot.host, 'FAKE-PC');
    },
  );

  privateHostTest(
    'checks /v1/health over HTTPS with pin, token and without exposing it',
    () async {
      final log = '${setup.tempDir.path}/health-requests.jsonl';
      final server = await _startFakeHost(
        setup,
        scenario: 'server-error',
        token: _fakeToken,
        requestLog: log,
      );
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';

      await _withRealHttp(() async {
        final health = await fetchPcStatsHealth(
          _ctx(address, token: _fakeToken, fingerprint: setup.fingerprint),
        );
        expect(health.isOk, isTrue);
        expect(health.version, startsWith('0.1.0'));

        Object? unauthorized;
        try {
          await fetchPcStatsHealth(
            _ctx(address, fingerprint: setup.fingerprint),
          );
        } catch (error) {
          unauthorized = error;
        }
        expect(unauthorized, isA<PcStatsHttpException>());
        expect((unauthorized! as PcStatsHttpException).statusCode, 401);
        expect(unauthorized.toString(), isNot(contains(_fakeToken)));
        expect(
          pcStatsErrorFor(unauthorized).message,
          isNot(contains(_fakeToken)),
        );

        Object? wrongPin;
        try {
          await fetchPcStatsHealth(
            _ctx(
              address,
              token: _fakeToken,
              fingerprint: impostorSetup.fingerprint,
            ),
          );
        } catch (error) {
          wrongPin = error;
        }
        expect(wrongPin, isA<PcStatsTlsException>());
      });

      final lines = _readLogIfPresent(log).trim().split('\n');
      expect(lines, hasLength(2));
      final value = _readLogIfPresent(log);
      expect(value, isNot(contains(_fakeToken)));
    },
  );

  privateHostTest(
    'rejects an impostor certificate with no request and no token sent',
    () async {
      final first = await _startFakeHost(setup, scenario: 'ok');
      final port = first.port;
      await first.stop();
      final log = '${setup.tempDir.path}/impostor-requests.jsonl';
      final impostor = await _startFakeHost(
        impostorSetup,
        scenario: 'ok',
        token: _fakeToken,
        port: port,
        requestLog: log,
      );
      addTearDown(impostor.stop);

      final address = 'https://$host:$port';
      await expectLater(
        _withRealHttp(
          () => fetchPcStats(
            _ctx(address, token: _fakeToken, fingerprint: setup.fingerprint),
          ),
        ),
        throwsA(isA<PcStatsTlsException>()),
      );
      final content = _readLogIfPresent(log);
      expect(content, isEmpty);
      expect(content, isNot(contains(_fakeToken)));
    },
  );

  privateHostTest(
    'rejects a wrong fingerprint before any request or token reaches the host',
    () async {
      final log = '${setup.tempDir.path}/wrong-pin-requests.jsonl';
      final server = await _startFakeHost(
        setup,
        scenario: 'ok',
        token: _fakeToken,
        requestLog: log,
      );
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      await expectLater(
        _withRealHttp(
          () => fetchPcStats(
            _ctx(
              address,
              token: _fakeToken,
              fingerprint: impostorSetup.fingerprint,
            ),
          ),
        ),
        throwsA(isA<PcStatsTlsException>()),
      );
      final content = _readLogIfPresent(log);
      expect(content, isEmpty);
      expect(content, isNot(contains(_fakeToken)));
    },
  );

  privateHostTest(
    'rejects missing or invalid fingerprint without any network request',
    () async {
      final log = '${setup.tempDir.path}/missing-pin-requests.jsonl';
      final server = await _startFakeHost(
        setup,
        scenario: 'ok',
        requestLog: log,
      );
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';

      await expectLater(
        _withRealHttp(() => fetchPcStats(_ctx(address))),
        throwsA(
          isA<PcStatsConfigurationException>().having(
            (e) => e.problem,
            'problem',
            PcStatsConfigurationProblem.fingerprintMissing,
          ),
        ),
      );
      await expectLater(
        _withRealHttp(
          () => fetchPcStatsHealth(
            _ctx(address, fingerprint: 'not-a-fingerprint'),
          ),
        ),
        throwsA(
          isA<PcStatsConfigurationException>().having(
            (e) => e.problem,
            'problem',
            PcStatsConfigurationProblem.fingerprintInvalid,
          ),
        ),
      );
      expect(_readLogIfPresent(log), isEmpty);
    },
  );

  privateHostTest(
    'rejects matching cert when host or port differs from the base',
    () async {
      // This test checks only the pinned client handshake behaviour: it
      // instantiates pcStatsHttpClient directly, bypassing
      // parsePcStatsAddress, so the wrong base host/port cannot be accepted by
      // the widget's RFC 1918 address validation (dms1e4/PFMonitor#61).
      final log = '${setup.tempDir.path}/host-port-requests.jsonl';
      final server = await _startFakeHost(
        setup,
        scenario: 'ok',
        requestLog: log,
      );
      addTearDown(server.stop);
      final port = server.port;
      final actualUrl = 'https://$host:$port/v1/health';

      final wrongHostDio = pcStatsHttpClient(
        Uri.parse('https://10.255.255.254:$port'),
        setup.fingerprint,
      );
      addTearDown(() => wrongHostDio.close(force: true));
      await expectLater(
        _withRealHttp(() => wrongHostDio.get<dynamic>(actualUrl)),
        throwsA(
          predicate(
            (error) =>
                error is DioException ||
                error is HandshakeException ||
                error is TlsException,
          ),
        ),
      );

      final otherPort = port == 65535 ? 65534 : port + 1;
      final wrongPortDio = pcStatsHttpClient(
        Uri.parse('https://$host:$otherPort'),
        setup.fingerprint,
      );
      addTearDown(() => wrongPortDio.close(force: true));
      await expectLater(
        _withRealHttp(() => wrongPortDio.get<dynamic>(actualUrl)),
        throwsA(
          predicate(
            (error) =>
                error is DioException ||
                error is HandshakeException ||
                error is TlsException,
          ),
        ),
      );

      expect(_readLogIfPresent(log), isEmpty);
    },
  );

  privateHostTest(
    'parses null metrics from the fake host without failing',
    () async {
      final server = await _startFakeHost(setup, scenario: 'nulls');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      final snapshot = await _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      );

      expect(snapshot.cpu.name, 'Intel Core i5-11400F');
      expect(snapshot.cpu.usage, isNull);
      expect(snapshot.cpu.temp, isNull);
      expect(snapshot.gpu.name, 'AMD Radeon RX 7600');
      expect(snapshot.gpu.usage, isNull);
      expect(snapshot.gpu.temp, isNull);
      expect(snapshot.gpu.tempKind, isNull);
      expect(snapshot.issues.toSet(), {
        pcStatsIssueCpuUsageUnavailable,
        pcStatsIssueCpuTempUnavailable,
        pcStatsIssueGpuUsageUnavailable,
        pcStatsIssueGpuTempUnavailable,
      });
    },
  );

  privateHostTest(
    'keeps the current host null CPU temperature as n/a data',
    () async {
      final server = await _startFakeHost(setup, scenario: 'cpu-missing');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      final snapshot = await _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      );

      expect(snapshot.cpu.temp, isNull);
      expect(snapshot.hasIssue(pcStatsIssueCpuTempUnavailable), isTrue);
      expect(snapshot.cpu.usage, 12.4);
      expect(snapshot.gpu.temp, 61.0);
    },
  );

  privateHostTest('rejects invalid JSON from the fake host', () async {
    final server = await _startFakeHost(setup, scenario: 'invalid-json');
    addTearDown(server.stop);
    final address = 'https://$host:${server.port}';

    await expectLater(
      _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      ),
      throwsA(isA<PcStatsFormatException>()),
    );
    final error = pcStatsErrorFor(PcStatsFormatException('bad'));
    expect(error.kind, PcStatsErrorKind.invalidResponse);
  });

  privateHostTest(
    'reports an unsupported schema from the fake host separately',
    () async {
      final server = await _startFakeHost(setup, scenario: 'unknown-schema');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';

      await expectLater(
        _withRealHttp(
          () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
        ),
        throwsA(
          isA<PcStatsUnsupportedSchemaException>().having(
            (e) => e.schema,
            'schema',
            2,
          ),
        ),
      );
    },
  );

  privateHostTest('times out a delayed fake host response', () async {
    final server = await _startFakeHost(setup, scenario: 'ok', delay: 5);
    addTearDown(server.stop);
    final address = 'https://$host:${server.port}';
    final watch = Stopwatch()..start();

    await expectLater(
      _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      ),
      throwsA(isA<PcStatsTimeoutException>()),
    );
    watch.stop();
    expect(watch.elapsed, greaterThanOrEqualTo(const Duration(seconds: 3)));
    expect(watch.elapsed, lessThan(const Duration(seconds: 10)));
  });

  privateHostTest('reports an offline fake host as unreachable', () async {
    final server = await _startFakeHost(setup, scenario: 'ok');
    final port = server.port;
    await server.stop();
    final address = 'https://$host:$port';
    final dio = pcStatsHttpClient(Uri.parse(address), setup.fingerprint);
    addTearDown(() => dio.close(force: true));
    // On Windows a closed private-interface port can take a few seconds to
    // refuse, racing the production 2 s connect timeout; keep production
    // pinning but allow the refusal to surface as unreachable here.
    dio.options.connectTimeout = const Duration(seconds: 15);

    await expectLater(
      _withRealHttp(
        () => fetchPcStats(
          _ctx(address, fingerprint: setup.fingerprint),
          dio: dio,
        ),
      ),
      throwsA(isA<PcStatsUnreachableException>()),
    );
  });

  privateHostTest('checks valid, missing and wrong bearer tokens without exposing them', () async {
    final server = await _startFakeHost(
      setup,
      scenario: 'ok',
      token: _fakeToken,
    );
    addTearDown(server.stop);
    final address = 'https://$host:${server.port}';

    await _withRealHttp(() async {
      final valid = await fetchPcStats(
        _ctx(address, token: _fakeToken, fingerprint: setup.fingerprint),
      );
      expect(valid.host, 'FAKE-PC');

      Object? missingError;
      try {
        await fetchPcStats(_ctx(address, fingerprint: setup.fingerprint));
      } catch (error) {
        missingError = error;
      }
      expect(missingError, isA<PcStatsHttpException>());
      expect((missingError! as PcStatsHttpException).statusCode, 401);
      expect(missingError.toString(), isNot(contains(_fakeToken)));

      Object? wrongError;
      try {
        await fetchPcStats(
          _ctx(
            address,
            token: 'wrong-test-token',
            fingerprint: setup.fingerprint,
          ),
        );
      } catch (error) {
        wrongError = error;
      }
      expect(wrongError, isA<PcStatsHttpException>());
      expect((wrongError! as PcStatsHttpException).statusCode, 401);
      expect(wrongError.toString(), isNot(contains(_fakeToken)));

      // Recovery: the correct token works again after an authentication error.
      final recovered = await fetchPcStats(
        _ctx(address, token: _fakeToken, fingerprint: setup.fingerprint),
      );
      expect(recovered.host, 'FAKE-PC');
    });
  });

  privateHostTest(
    'caches the last valid fake-host response and respects LRU limits',
    () async {
      final server = await _startFakeHost(setup, scenario: 'ok');
      addTearDown(server.stop);
      final address = 'https://$host:${server.port}';
      final destination = Uri.parse(address);
      final snapshot = await _withRealHttp(
        () => fetchPcStats(_ctx(address, fingerprint: setup.fingerprint)),
      );

      final t0 = DateTime.utc(2026, 12, 19, 12);
      final cache = PcStatsCache(clock: () => t0);
      cache.write(destination, snapshot);
      final entry = cache.read(destination)!;
      expect(entry.snapshot.host, 'FAKE-PC');
      expect(entry.isFresh(t0.add(const Duration(seconds: 30))), isTrue);
      expect(entry.isFresh(t0.add(const Duration(seconds: 31))), isFalse);

      for (var i = 0; i < 15; i++) {
        cache.write(Uri.parse('https://192.168.1.$i:8765'), snapshot);
      }
      expect(cache.length, 16);
      cache.read(destination); // promote the fake host destination
      cache.write(Uri.parse('https://192.168.2.1:8765'), snapshot);
      expect(cache.length, 16);
      expect(cache.peek(destination), isNotNull);
      expect(cache.peek(Uri.parse('https://192.168.1.0:8765')), isNull);

      // A failing request does not clear the last valid cached data.
      await server.stop();
      final dio = pcStatsHttpClient(Uri.parse(address), setup.fingerprint);
      addTearDown(() => dio.close(force: true));
      dio.options.connectTimeout = const Duration(seconds: 15);
      await _withRealHttp(() async {
        await expectLater(
          fetchPcStats(_ctx(address, fingerprint: setup.fingerprint), dio: dio),
          throwsA(isA<PcStatsUnreachableException>()),
        );
      });
      expect(cache.read(destination)?.snapshot.host, 'FAKE-PC');
    },
  );
}
