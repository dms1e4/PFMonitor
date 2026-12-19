import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:dio/dio.dart';
import 'package:dio/io.dart';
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
    required this.tempDir,
    required this.caPath,
    required this.certPath,
    required this.keyPath,
  });

  final Directory tempDir;
  final String caPath;
  final String certPath;
  final String keyPath;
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

Future<_FakeHostSetup> _createSetup() async {
  final script = _findFakeHost();
  final toolsDir = File(script).parent.path;
  final tempDir = await Directory.systemTemp.createTemp(
    'pfmonitor-widget-test-',
  );
  final result = await Process.run(_python(), <String>[
    '-c',
    'import json, sys; sys.path.insert(0, sys.argv[1]); import fake_host; '
        'print(json.dumps(fake_host.generate_test_certs(sys.argv[2])))',
    toolsDir,
    tempDir.path,
  ]);
  if (result.exitCode != 0) {
    try {
      tempDir.deleteSync(recursive: true);
    } catch (_) {}
    throw StateError('Could not generate test certificates: ${result.stderr}');
  }
  final paths = (jsonDecode(result.stdout as String) as List).cast<String>();
  return _FakeHostSetup(
    tempDir: tempDir,
    caPath: paths[0],
    certPath: paths[1],
    keyPath: paths[2],
  );
}

Future<_FakeHost> _startFakeHost(
  _FakeHostSetup setup, {
  String scenario = 'ok',
  String? token,
  double? delay,
}) async {
  final args = <String>[
    _findFakeHost(),
    '--port',
    '0',
    '--cert',
    setup.certPath,
    '--key',
    setup.keyPath,
    '--scenario',
    scenario,
  ];
  if (token != null) args.addAll(<String>['--token', token]);
  if (delay != null) args.addAll(<String>['--delay', delay.toString()]);
  final process = await Process.start(_python(), args);
  final ready = Completer<_FakeHost>();
  final stderrBuffer = StringBuffer();
  process.stderr.transform(utf8.decoder).listen(stderrBuffer.write);
  int? port;
  process.stdout
      .transform(utf8.decoder)
      .transform(const LineSplitter())
      .listen(
        (line) {
          final match = RegExp(r'listening https://127\.0\.0\.1:(\d+)')
              .firstMatch(line);
          if (match != null) port = int.tryParse(match.group(1)!);
          if (line.trim() == 'ready' && port != null && !ready.isCompleted) {
            ready.complete(_FakeHost(process, port!));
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

class _ContextHttpOverrides extends HttpOverrides {
  _ContextHttpOverrides(this.context);

  final SecurityContext context;

  @override
  HttpClient createHttpClient(SecurityContext? _) =>
      super.createHttpClient(context);
}

/// Lets tests reach the real local fake host even when the Flutter test
/// binding installs its HTTP mock, using the provided trust store only.
Future<T> _withContext<T>(
  SecurityContext context,
  Future<T> Function() action,
) async {
  final previous = HttpOverrides.current;
  HttpOverrides.global = _ContextHttpOverrides(context);
  try {
    return await action();
  } finally {
    HttpOverrides.global = previous;
  }
}

SecurityContext _trustedContext(_FakeHostSetup setup) =>
    SecurityContext(withTrustedRoots: false)
      ..setTrustedCertificates(setup.caPath);

SecurityContext _untrustedContext() => SecurityContext(withTrustedRoots: false);

Dio _realDio() {
  final dio = pcStatsHttpClient();
  dio.httpClientAdapter = IOHttpClientAdapter(
    createHttpClient: () => HttpClient(),
  );
  return dio;
}

DashboardWidgetContext _ctx(String address, {String? token}) {
  final options = <String, dynamic>{'address': address};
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

void main() {
  late _FakeHostSetup setup;

  setUpAll(() async {
    setup = await _createSetup();
  });

  tearDownAll(() {
    try {
      setup.tempDir.deleteSync(recursive: true);
    } catch (_) {}
  });

  test('fetches a complete response over HTTPS from the fake host', () async {
    final server = await _startFakeHost(setup, scenario: 'ok');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    final snapshot = await _withContext(_trustedContext(setup), () async {
      return fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio);
    });

    expect(snapshot.schema, 1);
    expect(snapshot.host, 'FAKE-PC');
    expect(snapshot.cpu.usage, 12.4);
    expect(snapshot.cpu.temp, 54.0);
    expect(snapshot.gpu.usage, 33.0);
    expect(snapshot.gpu.temp, 61.0);
    expect(snapshot.gpu.tempKind, 'core');
    expect(snapshot.issues, isEmpty);
  });

  test(
    'checks /v1/health over HTTPS with trust, token and no stats sampling',
    () async {
      final server = await _startFakeHost(
        setup,
        scenario: 'server-error',
        token: _fakeToken,
      );
      addTearDown(server.stop);
      final dio = _realDio();
      addTearDown(() => dio.close(force: true));
      final address = 'https://127.0.0.1:${server.port}';

      await _withContext(_trustedContext(setup), () async {
        final health = await fetchPcStatsHealth(
          _ctx(address, token: _fakeToken),
          dio: dio,
        );
        expect(health.isOk, isTrue);
        expect(health.version, startsWith('0.1.0'));

        Object? unauthorized;
        try {
          await fetchPcStatsHealth(_ctx(address), dio: dio);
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
      });

      final untrustedDio = _realDio();
      addTearDown(() => untrustedDio.close(force: true));
      await _withContext(_untrustedContext(), () async {
        await expectLater(
          fetchPcStatsHealth(
            _ctx(address, token: _fakeToken),
            dio: untrustedDio,
          ),
          throwsA(isA<PcStatsTlsException>()),
        );
      });
    },
  );

  test('parses null metrics from the fake host without failing', () async {
    final server = await _startFakeHost(setup, scenario: 'nulls');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    final snapshot = await _withContext(_trustedContext(setup), () async {
      return fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio);
    });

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
  });

  test('keeps the current host null CPU temperature as n/d data', () async {
    final server = await _startFakeHost(setup, scenario: 'cpu-missing');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    final snapshot = await _withContext(_trustedContext(setup), () async {
      return fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio);
    });

    expect(snapshot.cpu.temp, isNull);
    expect(snapshot.hasIssue(pcStatsIssueCpuTempUnavailable), isTrue);
    expect(snapshot.cpu.usage, 12.4);
    expect(snapshot.gpu.temp, 61.0);
  });

  test('rejects invalid JSON from the fake host', () async {
    final server = await _startFakeHost(setup, scenario: 'invalid-json');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));

    await _withContext(_trustedContext(setup), () async {
      await expectLater(
        fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio),
        throwsA(isA<PcStatsFormatException>()),
      );
    });
    final error = pcStatsErrorFor(PcStatsFormatException('bad'));
    expect(error.kind, PcStatsErrorKind.invalidResponse);
  });

  test('reports an unsupported schema from the fake host separately', () async {
    final server = await _startFakeHost(setup, scenario: 'unknown-schema');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));

    await _withContext(_trustedContext(setup), () async {
      await expectLater(
        fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio),
        throwsA(
          isA<PcStatsUnsupportedSchemaException>().having(
            (e) => e.schema,
            'schema',
            2,
          ),
        ),
      );
    });
  });

  test('times out a delayed fake host response', () async {
    final server = await _startFakeHost(setup, scenario: 'ok', delay: 5);
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    final watch = Stopwatch()..start();

    await _withContext(_trustedContext(setup), () async {
      await expectLater(
        fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio),
        throwsA(isA<PcStatsTimeoutException>()),
      );
    });
    watch.stop();
    expect(watch.elapsed, greaterThanOrEqualTo(const Duration(seconds: 3)));
    expect(watch.elapsed, lessThan(const Duration(seconds: 10)));
  });

  test('refuses an untrusted TLS certificate from the fake host', () async {
    final server = await _startFakeHost(setup, scenario: 'ok');
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));

    await _withContext(_untrustedContext(), () async {
      await expectLater(
        fetchPcStats(_ctx('https://127.0.0.1:${server.port}'), dio: dio),
        throwsA(isA<PcStatsTlsException>()),
      );
    });
  });

  test('reports an offline fake host as unreachable', () async {
    final server = await _startFakeHost(setup, scenario: 'ok');
    final port = server.port;
    await server.stop();
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    // On Windows a closed loopback port can take about two seconds to refuse,
    // racing the production 2 s connect timeout; keep the production client
    // behaviour but allow the refusal to surface as unreachable here.
    dio.options.connectTimeout = const Duration(seconds: 15);

    await _withContext(_trustedContext(setup), () async {
      await expectLater(
        fetchPcStats(_ctx('https://127.0.0.1:$port'), dio: dio),
        throwsA(isA<PcStatsUnreachableException>()),
      );
    });
  });

  test('checks valid, missing and wrong bearer tokens without exposing them', () async {
    final server = await _startFakeHost(
      setup,
      scenario: 'ok',
      token: _fakeToken,
    );
    addTearDown(server.stop);
    final dio = _realDio();
    addTearDown(() => dio.close(force: true));
    final address = 'https://127.0.0.1:${server.port}';

    await _withContext(_trustedContext(setup), () async {
      final valid = await fetchPcStats(
        _ctx(address, token: _fakeToken),
        dio: dio,
      );
      expect(valid.host, 'FAKE-PC');

      Object? missingError;
      try {
        await fetchPcStats(_ctx(address), dio: dio);
      } catch (error) {
        missingError = error;
      }
      expect(missingError, isA<PcStatsHttpException>());
      expect((missingError! as PcStatsHttpException).statusCode, 401);
      expect(missingError.toString(), isNot(contains(_fakeToken)));

      Object? wrongError;
      try {
        await fetchPcStats(_ctx(address, token: 'wrong-test-token'), dio: dio);
      } catch (error) {
        wrongError = error;
      }
      expect(wrongError, isA<PcStatsHttpException>());
      expect((wrongError! as PcStatsHttpException).statusCode, 401);
      expect(wrongError.toString(), isNot(contains(_fakeToken)));

      // Recovery: the correct token works again after an authentication error.
      final recovered = await fetchPcStats(
        _ctx(address, token: _fakeToken),
        dio: dio,
      );
      expect(recovered.host, 'FAKE-PC');
    });
  });

  test(
    'caches the last valid fake-host response and respects LRU limits',
    () async {
      final server = await _startFakeHost(setup, scenario: 'ok');
      addTearDown(server.stop);
      final dio = _realDio();
      addTearDown(() => dio.close(force: true));
      final address = 'https://127.0.0.1:${server.port}';
      final destination = Uri.parse(address);
      final snapshot = await _withContext(_trustedContext(setup), () async {
        return fetchPcStats(_ctx(address), dio: dio);
      });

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
      dio.options.connectTimeout = const Duration(seconds: 15);
      await _withContext(_trustedContext(setup), () async {
        await expectLater(
          fetchPcStats(_ctx(address), dio: dio),
          throwsA(isA<PcStatsUnreachableException>()),
        );
      });
      expect(cache.read(destination)?.snapshot.host, 'FAKE-PC');
    },
  );
}
