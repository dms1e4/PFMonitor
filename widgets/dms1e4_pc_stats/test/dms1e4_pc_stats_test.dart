import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:home_canvas/dashboard/dashboard_model.dart';
import 'package:home_canvas/dashboard/dashboard_theme.dart';
import 'package:home_canvas/dashboard/widget_registry.dart';
import 'package:home_canvas/dashboard/widgets/custom/addons/dms1e4_pc_stats/dms1e4_pc_stats.dart';
import 'package:home_canvas/dashboard/widgets/custom/addons/dms1e4_pc_stats/pc_stats_api.dart';

const String _statsBody = '''
{
  "schema": 1,
  "host": "SIMONE",
  "time": "2026-12-18T17:21:22Z",
  "cpu": { "name": "Intel Core i5-11400F", "usage": 12.4, "temp": 54.0 },
  "gpu": { "name": "AMD Radeon RX 7600", "usage": 33.0, "temp": 61.0, "tempKind": "core" },
  "issues": []
}
''';

const String _missingCpuTempBody = '''
{
  "schema": 1,
  "host": "SIMONE",
  "time": "2026-12-18T17:21:22Z",
  "cpu": { "name": "Intel Core i5-11400F", "usage": 3.2, "temp": null },
  "gpu": { "name": "AMD Radeon RX 7600", "usage": 1.0, "temp": 35.0, "tempKind": "core" },
  "issues": ["cpu_temp_unavailable"]
}
''';

DashboardWidgetContext _ctx([Map<String, dynamic> options = const {}]) => DashboardWidgetContext(
      config: DashboardWidgetConfig(
        id: 'w1',
        type: pcStatsType,
        x: 0,
        y: 0,
        width: 3,
        height: 3,
        options: Map<String, dynamic>.from(options),
      ),
      theme: kBuiltInThemes.first,
    );

Widget _host(Widget child, {bool shown = true}) => MaterialApp(
      home: Scaffold(
        body: TickerMode(
          enabled: shown,
          child: Center(
            child: SizedBox(width: 360, height: 360, child: child),
          ),
        ),
      ),
    );

class _FakeAdapter implements HttpClientAdapter {
  _FakeAdapter(this.body, {this.status = 200});

  final String body;
  final int status;
  final List<RequestOptions> requests = [];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    return ResponseBody.fromString(
      body,
      status,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

void main() {
  group('descriptor', () {
    test('declares the PC stats widget type and options from the plan', () {
      final t = pcStatsWidgetType;

      expect(t.type, 'dms1e4_pc_stats');
      expect(t.name, 'PC stats');
      expect(t.category, WidgetCategory.homeLab);
      expect(t.glyph, '🖥️');
      expect(t.defaultWidth, 3);
      expect(t.defaultHeight, 3);
      expect(t.minWidth, 2);
      expect(t.minHeight, 2);
      expect(t.fitsItself, isTrue);
      expect(widgetTypes, [pcStatsWidgetType]);

      final options = {for (final o in t.options) o.key: o};
      expect(options.keys, ['address', 'name', 'refresh', 'token']);

      expect(options['address']!.kind, OptionKind.text);
      expect(options['name']!.kind, OptionKind.text);
      expect(options['refresh']!.kind, OptionKind.choice);
      expect(options['refresh']!.defaultValue, '2');
      expect(options['refresh']!.choices.keys, ['2', '3', '5', '10']);
      expect(options['token']!.kind, OptionKind.secret);
      expect(options['token']!.defaultValue, '');

      expect(t.preview, isNotEmpty);
    });
  });

  group('address parsing', () {
    test('accepts simple HTTPS addresses and normalizes them', () {
      expect(parsePcStatsAddress('https://192.168.1.213:8765')?.toString(), 'https://192.168.1.213:8765');
      expect(parsePcStatsAddress('  https://192.168.1.213:8765/  ')?.toString(), 'https://192.168.1.213:8765');
    });

    test('rejects missing, plain HTTP and decorated addresses', () {
      for (final raw in <String>[
        '',
        '   ',
        '192.168.1.213:8765',
        'http://192.168.1.213:8765',
        'https://user:pass@192.168.1.213:8765',
        'https://192.168.1.213:8765/path',
        'https://192.168.1.213:8765/?x=1',
        'https://192.168.1.213:8765/#frag',
      ]) {
        expect(parsePcStatsAddress(raw), isNull, reason: raw);
      }
    });
  });

  group('fetchPcStats', () {
    test('calls the fixed stats path with timeouts disabled redirects and optional bearer', () async {
      final adapter = _FakeAdapter(_statsBody);
      final dio = pcStatsDioWithAdapter(adapter);

      final snapshot = await fetchPcStats(
        _ctx({'address': 'https://192.168.1.213:8765/', 'token': 'not-a-real-token'}),
        dio: dio,
      );

      expect(snapshot.cpu.usage, 12.4);
      expect(adapter.requests, hasLength(1));
      final req = adapter.requests.single;
      expect(req.uri.toString(), 'https://192.168.1.213:8765/v1/stats');
      expect(req.method, 'GET');
      expect(req.followRedirects, isFalse);
      expect(req.responseType, ResponseType.plain);
      expect(req.headers['Authorization'], 'Bearer not-a-real-token');
    });

    test('omits Authorization when the token option is empty', () async {
      final adapter = _FakeAdapter(_statsBody);
      final dio = pcStatsDioWithAdapter(adapter);

      await fetchPcStats(_ctx({'address': 'https://192.168.1.213:8765'}), dio: dio);

      expect(adapter.requests.single.headers.containsKey('Authorization'), isFalse);
    });

    test('rejects missing address before any network call', () async {
      final adapter = _FakeAdapter(_statsBody);
      final dio = pcStatsDioWithAdapter(adapter);

      await expectLater(fetchPcStats(_ctx(), dio: dio), throwsA(isA<PcStatsConfigurationException>()));
      expect(adapter.requests, isEmpty);
    });

    test('maps HTTP errors to PcStatsHttpException', () async {
      final adapter = _FakeAdapter('{"error":"unauthorized"}', status: 401);
      final dio = pcStatsDioWithAdapter(adapter);

      await expectLater(
        fetchPcStats(_ctx({'address': 'https://192.168.1.213:8765'}), dio: dio),
        throwsA(isA<PcStatsHttpException>().having((e) => e.statusCode, 'statusCode', 401)),
      );
    });

    test('lets parser errors through for malformed or unsupported bodies', () async {
      final invalid = pcStatsDioWithAdapter(_FakeAdapter('{not json'));
      await expectLater(
        fetchPcStats(_ctx({'address': 'https://192.168.1.213:8765'}), dio: invalid),
        throwsA(isA<PcStatsFormatException>()),
      );

      final wrongSchema = pcStatsDioWithAdapter(_FakeAdapter('{"schema":2}'));
      await expectLater(
        fetchPcStats(_ctx({'address': 'https://192.168.1.213:8765'}), dio: wrongSchema),
        throwsA(isA<PcStatsUnsupportedSchemaException>()),
      );
    });
  });

  group('PC stats tile skeleton', () {
    testWidgets('shows a configuration hint and does not fetch without an address', (tester) async {
      var calls = 0;
      await tester.pumpWidget(_host(PcStatsTile(
        w: _ctx(),
        fetcher: (_) async {
          calls++;
          return PcStatsSnapshot.parse(_statsBody);
        },
      )));
      await tester.pump();
      await tester.pump();

      expect(calls, 0);
      expect(find.textContaining("Configura l'indirizzo HTTPS"), findsOneWidget);

      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('fetches after the first frame and renders CPU and GPU values', (tester) async {
      var calls = 0;
      await tester.pumpWidget(_host(PcStatsTile(
        w: _ctx({'address': 'https://192.168.1.213:8765', 'name': 'Studio'}),
        fetcher: (_) async {
          calls++;
          return PcStatsSnapshot.parse(_statsBody);
        },
      )));
      await tester.pump();
      await tester.pump();

      expect(calls, 1);
      expect(find.text('Studio'), findsOneWidget);
      expect(find.text('CPU 12% · 54 °C'), findsOneWidget);
      expect(find.text('GPU 33% · 61 °C'), findsOneWidget);

      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('shows n/d for a missing metric and falls back to the host name', (tester) async {
      await tester.pumpWidget(_host(PcStatsTile(
        w: _ctx({'address': 'https://192.168.1.213:8765'}),
        fetcher: (_) async => PcStatsSnapshot.parse(_missingCpuTempBody),
      )));
      await tester.pump();
      await tester.pump();

      expect(find.text('SIMONE'), findsOneWidget);
      expect(find.text('CPU 3% · n/d'), findsOneWidget);
      expect(find.text('GPU 1% · 35 °C'), findsOneWidget);

      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('distinguishes parser errors in the skeleton', (tester) async {
      await tester.pumpWidget(_host(PcStatsTile(
        w: _ctx({'address': 'https://192.168.1.213:8765'}),
        fetcher: (_) async => throw const PcStatsUnsupportedSchemaException(2),
      )));
      await tester.pump();
      await tester.pump();
      expect(find.text('Schema non supportato'), findsOneWidget);
      await tester.pumpWidget(const SizedBox());

      await tester.pumpWidget(_host(PcStatsTile(
        w: _ctx({'address': 'https://192.168.1.213:8765'}),
        fetcher: (_) async => throw PcStatsFormatException('bad'),
      )));
      await tester.pump();
      await tester.pump();
      expect(find.text('Risposta non valida'), findsOneWidget);
      await tester.pumpWidget(const SizedBox());
    });

    testWidgets('does not fetch while hidden and catches up once shown', (tester) async {
      var calls = 0;
      Future<PcStatsSnapshot> fetcher(DashboardWidgetContext w) async {
        calls++;
        return PcStatsSnapshot.parse(_statsBody);
      }

      final options = {'address': 'https://192.168.1.213:8765'};
      await tester.pumpWidget(_host(PcStatsTile(w: _ctx(options), fetcher: fetcher), shown: false));
      await tester.pump();
      await tester.pump(const Duration(seconds: 2));
      expect(calls, 0);

      await tester.pumpWidget(_host(PcStatsTile(w: _ctx(options), fetcher: fetcher), shown: true));
      await tester.pump();
      await tester.pump();
      await tester.pump();
      expect(calls, 1);

      await tester.pumpWidget(const SizedBox());
    });
  });
}
