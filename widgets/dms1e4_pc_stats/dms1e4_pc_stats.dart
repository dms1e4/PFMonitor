// Scheletro del widget HomeCanvas "PC stats" (Fase 1).
//
// Contiene il descrittore del widget, il client HTTP minimale basato su
// `httpClient()` di HomeCanvas e una tile essenziale che usa il parser di
// `pc_stats_api.dart`. UI completa, cache, stati di errore e layout sono
// previsti dalla Fase 4.
import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';

import 'package:home_canvas/dashboard/widget_registry.dart';
import 'package:home_canvas/services/http_client.dart';
import 'package:home_canvas/widgets/pause_when_hidden.dart';
import 'package:home_canvas/widgets/shown_timers.dart';

import 'pc_stats_api.dart';

const String pcStatsType = 'dms1e4_pc_stats';
const Duration pcStatsConnectTimeout = Duration(seconds: 2);
const Duration pcStatsReceiveTimeout = Duration(seconds: 4);

/// Errore di configurazione del widget (indirizzo mancante o non valido).
class PcStatsConfigurationException implements Exception {
  const PcStatsConfigurationException(this.message);

  final String message;

  @override
  String toString() => 'PcStatsConfigurationException: $message';
}

/// Risposta HTTP con stato diverso da 200.
class PcStatsHttpException implements Exception {
  const PcStatsHttpException(this.statusCode);

  final int? statusCode;

  @override
  String toString() => 'PcStatsHttpException: HTTP $statusCode';
}

/// Valida e normalizza l'indirizzo HTTPS dell'host.
///
/// Ritorna `null` se manca o non è un URL HTTPS semplice (senza credenziali,
/// query, frammenti o percorsi). La verifica dell'IP privato e le regole
/// complete di configurazione sono completate in Fase 4.
Uri? parsePcStatsAddress(String raw) {
  final trimmed = raw.trim();
  if (trimmed.isEmpty) return null;
  final uri = Uri.tryParse(trimmed);
  if (uri == null || uri.scheme != 'https' || uri.host.isEmpty) return null;
  if (uri.userInfo.isNotEmpty || uri.hasQuery || uri.hasFragment) return null;
  if (uri.path.isNotEmpty && uri.path != '/') return null;
  return uri.replace(path: '', query: null, fragment: null);
}

/// Client HTTP del widget: usa il client di HomeCanvas con i timeout del
/// contratto e i redirect disabilitati.
Dio pcStatsHttpClient() => httpClient(
      connect: pcStatsConnectTimeout,
      receive: pcStatsReceiveTimeout,
      followRedirects: false,
    );

/// Client con adapter personalizzato, per i test del livello HTTP.
@visibleForTesting
Dio pcStatsDioWithAdapter(HttpClientAdapter adapter) =>
    Dio(BaseOptions(followRedirects: false))..httpClientAdapter = adapter;

/// Legge `GET /v1/stats` dall'host configurato e analizza la risposta.
Future<PcStatsSnapshot> fetchPcStats(DashboardWidgetContext w, {Dio? dio}) async {
  final base = parsePcStatsAddress(w.option<String>('address', ''));
  if (base == null) {
    throw const PcStatsConfigurationException('Indirizzo HTTPS mancante o non valido.');
  }
  final token = w.option<String>('token', '').trim();
  final client = dio ?? pcStatsHttpClient();

  final Response<dynamic> response;
  try {
    response = await client.get<dynamic>(
      '$base/v1/stats',
      options: Options(
        responseType: ResponseType.plain,
        followRedirects: false,
        headers: <String, dynamic>{
          if (token.isNotEmpty) 'Authorization': 'Bearer $token',
        },
      ),
    );
  } on DioException catch (e) {
    final status = e.response?.statusCode;
    if (status != null) throw PcStatsHttpException(status);
    rethrow;
  }

  final status = response.statusCode;
  if (status != 200) throw PcStatsHttpException(status);
  final data = response.data;
  final body = data is String ? data : jsonEncode(data);
  return PcStatsSnapshot.parse(body);
}

/// Tile essenziale della Fase 1: titolo e due righe CPU/GPU con i valori
/// letti. La UI completa arriva in Fase 4.
class PcStatsTile extends StatefulWidget {
  const PcStatsTile({super.key, required this.w, this.fetcher});

  final DashboardWidgetContext w;

  /// Sorgente dei dati sostituibile nei test (default: [fetchPcStats]).
  final Future<PcStatsSnapshot> Function(DashboardWidgetContext w)? fetcher;

  @override
  State<PcStatsTile> createState() => _PcStatsTileState();
}

class _PcStatsTileState extends State<PcStatsTile> with PauseWhenHidden, ShownTimers {
  PcStatsSnapshot? _stats;
  String? _error;
  Timer? _timer;

  int get _refreshSeconds {
    final raw = widget.w.option<String>('refresh', '2');
    final parsed = int.tryParse(raw);
    return const <int>[2, 3, 5, 10].contains(parsed) ? parsed! : 2;
  }

  Uri? get _address => parsePcStatsAddress(widget.w.option<String>('address', ''));

  @override
  void initState() {
    super.initState();
    // Nessuna richiesta in build: il primo fetch parte dopo il primo frame.
    WidgetsBinding.instance.addPostFrameCallback((_) => _refresh());
    _timer = everyWhileShown(Duration(seconds: _refreshSeconds), _refresh);
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _refresh() async {
    if (!mounted || !shown) return;
    if (_address == null) {
      setState(() {
        _stats = null;
        _error = null;
      });
      return;
    }
    final fetcher = widget.fetcher ?? fetchPcStats;
    try {
      final snapshot = await fetcher(widget.w);
      if (!mounted) return;
      setState(() {
        _stats = snapshot;
        _error = null;
      });
    } on PcStatsUnsupportedSchemaException {
      if (!mounted) return;
      setState(() => _error = 'Schema non supportato');
    } on PcStatsFormatException {
      if (!mounted) return;
      setState(() => _error = 'Risposta non valida');
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Host non raggiungibile');
    }
  }

  String _percent(double? value) => value == null ? 'n/d' : '${value.round()}%';

  String _temperature(double? value) => value == null ? 'n/d' : '${value.round()} °C';

  @override
  Widget build(BuildContext context) {
    final theme = widget.w.theme;
    final configuredName = widget.w.option<String>('name', '').trim();
    final stats = _stats;
    final title = configuredName.isNotEmpty
        ? configuredName
        : (stats != null && stats.host.isNotEmpty ? stats.host : 'PC stats');

    final children = <Widget>[
      Text(
        title,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: TextStyle(
          color: theme.accent,
          fontSize: 16,
          fontWeight: FontWeight.w700,
        ),
      ),
      const SizedBox(height: 8),
    ];

    if (_address == null) {
      children.add(Text(
        "Configura l'indirizzo HTTPS del PC nelle impostazioni.",
        style: TextStyle(color: theme.textSecondary, fontSize: 13),
      ));
    } else if (stats == null) {
      children.add(Text(
        _error ?? 'Lettura…',
        style: TextStyle(color: theme.textSecondary, fontSize: 13),
      ));
    } else {
      final cpuLine = 'CPU ${_percent(stats.cpu.usage)} · ${_temperature(stats.cpu.temp)}';
      final gpuLine = 'GPU ${_percent(stats.gpu.usage)} · ${_temperature(stats.gpu.temp)}';
      children.add(Text(cpuLine, style: TextStyle(color: theme.textPrimary, fontSize: 14)));
      children.add(const SizedBox(height: 4));
      children.add(Text(gpuLine, style: TextStyle(color: theme.textPrimary, fontSize: 14)));
      if (_error != null) {
        children.add(const SizedBox(height: 4));
        children.add(Text(_error!, style: TextStyle(color: theme.textSecondary, fontSize: 11)));
      }
    }

    return Padding(
      padding: const EdgeInsets.all(12),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: children,
      ),
    );
  }
}

final pcStatsWidgetType = DashboardWidgetType(
  type: 'dms1e4_pc_stats',
  name: 'PC stats',
  description: 'CPU and GPU usage and temperatures of a Windows PC on your home network.',
  glyph: '🖥️',
  category: WidgetCategory.homeLab,
  defaultWidth: 3,
  defaultHeight: 3,
  minWidth: 2,
  minHeight: 2,
  fitsItself: true,
  options: const [
    WidgetOption(
      key: 'address',
      label: 'Address',
      defaultValue: '',
      help: 'HTTPS address of the PC stats host, for example https://192.168.1.213:8765',
    ),
    WidgetOption(
      key: 'name',
      label: 'Name',
      defaultValue: '',
      help: 'Optional label shown instead of the PC name.',
    ),
    WidgetOption(
      key: 'refresh',
      label: 'Refresh every',
      kind: OptionKind.choice,
      defaultValue: '2',
      choices: {'2': '2 s', '3': '3 s', '5': '5 s', '10': '10 s'},
      help: 'How often to poll while the widget is visible.',
    ),
    WidgetOption(
      key: 'token',
      label: 'Token',
      kind: OptionKind.secret,
      defaultValue: '',
      help: 'Bearer token, if the host requires one. HomeCanvas stores it unencrypted in its configuration.',
    ),
  ],
  preview: const [
    PreviewLine('PC stats', scale: 0.12, accent: true),
    PreviewLine('CPU 12% · 54 °C', scale: 0.1),
    PreviewLine('GPU 33% · 61 °C', scale: 0.1),
  ],
  build: (context, w) => PcStatsTile(w: w),
);

/// Tipi registrati da questo add-on.
final widgetTypes = <DashboardWidgetType>[pcStatsWidgetType];
