import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

import 'package:home_canvas/services/code_widgets.dart';

String _findExport() {
  const fileName = 'dms1e4_pc_stats_custom.dart';
  final configured = Platform.environment['PFMONITOR_CUSTOM_WIDGET'];
  if (configured != null &&
      configured.isNotEmpty &&
      File(configured).existsSync()) {
    return File(configured).absolute.path;
  }
  var directory = Directory.current.absolute;
  for (var depth = 0; depth < 8; depth++) {
    final candidates = <String>[
      '${directory.path}/exports/$fileName',
      '${directory.path}/../exports/$fileName',
      '${directory.path}/../catalogue/exports/$fileName',
      '${directory.path}/catalogue/exports/$fileName',
      '${directory.path}/../../exports/$fileName',
    ];
    for (final candidate in candidates) {
      if (File(candidate).existsSync()) return File(candidate).absolute.path;
    }
    final parent = directory.parent;
    if (parent.path == directory.path) break;
    directory = parent;
  }
  throw StateError(
    'exports/$fileName not found: set PFMONITOR_CUSTOM_WIDGET to its path.',
  );
}

void main() {
  late String source;

  setUpAll(() {
    source = File(_findExport()).readAsStringSync();
  });

  test('single-file export meets the pinned HomeCanvas upload rules', () {
    expect(
      CodeWidgets.nameOf('dms1e4_pc_stats_custom.dart'),
      'dms1e4_pc_stats_custom',
    );
    expect(CodeWidgets.declares(source), isTrue);
    expect(utf8.encode(source).length, lessThanOrEqualTo(CodeWidgets.maxBytes));

    final imports = RegExp(
      r'''^\s*(?:import|export|part)\s+['"]([^'"]+)['"]''',
      multiLine: true,
    ).allMatches(source).map((m) => m.group(1)!).toList();
    expect(imports, isNotEmpty);
    for (final uri in imports) {
      expect(uri.contains('pc_stats_api.dart'), isFalse, reason: uri);
      expect(
        uri.startsWith('dart:') || uri.startsWith('package:'),
        isTrue,
        reason: 'own or relative import not uploaded: $uri',
      );
    }
    expect(source, isNot(contains("import 'pc_stats_api.dart'")));
    expect(source, isNot(contains("import 'dms1e4_pc_stats.dart'")));
    expect(
      RegExp(
        r'^\s*final\s+widgetType\s*=\s*DashboardWidgetType\s*\(',
        multiLine: true,
      ).hasMatch(source),
      isTrue,
    );
    expect(source, contains("type: 'dms1e4_pc_stats'"));
    expect(source, contains('fetchPcStatsHealth'));
    expect(source, contains('/v1/health'));
    expect(source, contains('HomeCanvasPcStats.exe --rotate-token'));
    expect(source, contains('Certificate fingerprint (SHA-256)'));
    expect(source, contains('withTrustedRoots: false'));
    expect(source, contains('badCertificateCallback'));
    expect(source, contains('sha256.convert(cert.der)'));
    expect(source, isNot(contains('tools/install-panel-ca.sh')));
    expect(source, isNot(contains('validateCertificate')));
    expect(source, isNot(contains('final widgetTypes')));
  });

  test(
    'Custom widgets upload path accepts and stores the single file',
    () async {
      final temp = await Directory.systemTemp.createTemp(
        'pfmonitor-custom-widget-test-',
      );
      addTearDown(() {
        try {
          temp.deleteSync(recursive: true);
        } catch (_) {}
      });
      final ran = <List<String>>[];
      final code = CodeWidgets(
        root: '/home/pi/homecanvas',
        sources: '${temp.path}/widgets-src',
        state: '${temp.path}/widget-build',
        run: (command) async {
          ran.add(command);
          return true;
        },
      );
      expect(await code.install('dms1e4_pc_stats_custom.dart', source), isNull);
      expect(
        File('${temp.path}/widget-build/incoming/dms1e4_pc_stats_custom.dart')
            .readAsStringSync(),
        source,
      );
      expect(code.status()['state'], 'building');
      expect(ran, hasLength(1));
      expect(ran.single.join(' '), contains('install dms1e4_pc_stats_custom'));
      expect(code.installed, isEmpty);
    },
  );

  test('upload name and declared widgetType match the panel expectations', () {
    expect(CodeWidgets.nameOf('dms1e4_pc_stats_custom.dart'), isNotNull);
    expect(
      CodeWidgets.declares('final widgetTypes = <DashboardWidgetType>[];'),
      isFalse,
    );
    expect(source, contains('final widgetType = DashboardWidgetType('));
    expect(source, isNot(contains('test-only-fake-token')));
    expect(source, isNot(contains('fake-token-for-tests-only')));
  });
}
