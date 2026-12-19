// GENERATED FILE — do not edit by hand.
// Single-file export of the HomeCanvas "PC stats" add-on for upload from the
// editor's Custom widgets page on the pinned app-ref (see README.md, #24).
// Canonical multi-file sources: widgets/dms1e4_pc_stats/.
// Regenerate with: python3 tools/export_custom_widget.py

import 'dart:async';
import 'dart:collection';
import 'dart:convert';
import 'dart:io';
import 'dart:math' as math;
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:home_canvas/dashboard/dashboard_theme.dart';
import 'package:home_canvas/dashboard/widget_registry.dart';
import 'package:home_canvas/dashboard/widgets/tile_bits.dart';
import 'package:home_canvas/services/http_client.dart';
import 'package:home_canvas/widgets/pause_when_hidden.dart';
import 'package:home_canvas/widgets/shown_timers.dart';

/// Parser del contratto JSON schema 1 di PFMonitor (vedi `docs/api.md`).
///
/// File puro Dart, senza dipendenze da Flutter: è condiviso dal parser del
/// widget e dai test iniziali della Fase 1.

/// Versione dello schema supportata da questo client.
const int pcStatsSchema = 1;

const String pcStatsIssueCpuUsageUnavailable = 'cpu_usage_unavailable';
const String pcStatsIssueCpuTempUnavailable = 'cpu_temp_unavailable';
const String pcStatsIssueGpuUsageUnavailable = 'gpu_usage_unavailable';
const String pcStatsIssueGpuTempUnavailable = 'gpu_temp_unavailable';

/// Codici documentati di `issues`. Codici sconosciuti sono tollerati.
const List<String> pcStatsKnownIssues = <String>[
  pcStatsIssueCpuUsageUnavailable,
  pcStatsIssueCpuTempUnavailable,
  pcStatsIssueGpuUsageUnavailable,
  pcStatsIssueGpuTempUnavailable,
];

const double pcStatsMinUsage = 0;
const double pcStatsMaxUsage = 100;
const double pcStatsMinTemp = -50;
const double pcStatsMaxTemp = 200;
const int pcStatsMaxHostLength = 255;

final RegExp _utcTimePattern = RegExp(
  r'^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})Z$',
);

/// Risposta non valida: JSON malformato, campi mancanti, tipi o valori errati.
class PcStatsFormatException implements FormatException {
  PcStatsFormatException(this.message, [this.source, this.offset]);

  @override
  final String message;

  @override
  final Object? source;

  @override
  final int? offset;

  @override
  String toString() => 'PcStatsFormatException: $message';
}

/// Il campo `schema` è un intero diverso da quello supportato (1).
class PcStatsUnsupportedSchemaException implements Exception {
  const PcStatsUnsupportedSchemaException(this.schema);

  final Object? schema;

  @override
  String toString() =>
      'PcStatsUnsupportedSchemaException: schema $schema non supportato (supportato: $pcStatsSchema)';
}

/// Risposta di `GET /v1/health` (stato e versione dell'host, nessun dato
/// hardware o di rete).
class PcStatsHealth {
  const PcStatsHealth({required this.status, required this.version});

  final String status;
  final String version;

  bool get isOk => status == 'ok';

  /// Analizza il corpo di `GET /v1/health` secondo `docs/api.md`.
  ///
  /// Lancia [PcStatsFormatException] se il JSON o i campi non sono validi.
  static PcStatsHealth parse(String body) {
    final Object? decoded;
    try {
      decoded = jsonDecode(body);
    } on FormatException catch (e) {
      throw PcStatsFormatException('Body non è JSON valido: ${e.message}');
    }
    if (decoded is! Map<String, dynamic>) {
      throw PcStatsFormatException('La radice deve essere un oggetto JSON.');
    }
    final status = decoded['status'];
    if (status is! String || status != 'ok') {
      throw PcStatsFormatException("'status' deve essere 'ok'.");
    }
    final version = decoded['version'];
    if (version is! String || version.trim().isEmpty || version.length > 64) {
      throw PcStatsFormatException(
        "'version' deve essere una stringa non vuota (max 64 caratteri).",
      );
    }
    return PcStatsHealth(status: status, version: version.trim());
  }
}

class PcCpuStats {
  const PcCpuStats({
    required this.name,
    required this.usage,
    required this.temp,
  });

  final String? name;
  final double? usage;
  final double? temp;
}

class PcGpuStats {
  const PcGpuStats({
    required this.name,
    required this.usage,
    required this.temp,
    required this.tempKind,
  });

  final String? name;
  final double? usage;
  final double? temp;

  /// `core`, `hotspot` o `null` (quando `temp` è `null`).
  final String? tempKind;
}

class PcStatsSnapshot {
  const PcStatsSnapshot({
    required this.schema,
    required this.host,
    required this.time,
    required this.cpu,
    required this.gpu,
    required this.issues,
  });

  final int schema;
  final String host;

  /// Istante del campionamento, in UTC.
  final DateTime time;
  final PcCpuStats cpu;
  final PcGpuStats gpu;
  final List<String> issues;

  bool hasIssue(String code) => issues.contains(code);

  /// Vero se la temperatura CPU manca (es. `cpu_temp_unavailable`).
  bool get cpuTempAvailable => cpu.temp != null;

  /// Analizza il corpo di `GET /v1/stats` secondo `docs/api.md`.
  ///
  /// Lancia [PcStatsUnsupportedSchemaException] se `schema` è un intero
  /// diverso da 1, [PcStatsFormatException] per ogni altra non conformità.
  static PcStatsSnapshot parse(String body) {
    final Object? decoded;
    try {
      decoded = jsonDecode(body);
    } on FormatException catch (e) {
      throw PcStatsFormatException('Body non è JSON valido: ${e.message}');
    }
    if (decoded is! Map<String, dynamic>) {
      throw PcStatsFormatException('La radice deve essere un oggetto JSON.');
    }
    final root = decoded;

    final schema = root['schema'];
    if (schema is! int) {
      throw PcStatsFormatException("'schema' deve essere un intero.");
    }
    if (schema != pcStatsSchema) {
      throw PcStatsUnsupportedSchemaException(schema);
    }

    final hostValue = _require(root, 'host', 'host');
    if (hostValue is! String ||
        hostValue.trim().isEmpty ||
        hostValue.length > pcStatsMaxHostLength) {
      throw PcStatsFormatException(
        "'host' deve essere una stringa non vuota (max $pcStatsMaxHostLength caratteri).",
      );
    }

    final timeValue = _require(root, 'time', 'time');
    if (timeValue is! String) {
      throw PcStatsFormatException("'time' deve essere una stringa.");
    }
    final time = _parseUtcTime(timeValue);

    final cpuValue = _require(root, 'cpu', 'cpu');
    if (cpuValue is! Map<String, dynamic>) {
      throw PcStatsFormatException("'cpu' deve essere un oggetto.");
    }
    final cpu = PcCpuStats(
      name: _readNullableString(cpuValue, 'name', 'cpu.name'),
      usage: _readUsage(cpuValue, 'usage', 'cpu.usage'),
      temp: _readTemp(cpuValue, 'temp', 'cpu.temp'),
    );

    final gpuValue = _require(root, 'gpu', 'gpu');
    if (gpuValue is! Map<String, dynamic>) {
      throw PcStatsFormatException("'gpu' deve essere un oggetto.");
    }
    final gpuTemp = _readTemp(gpuValue, 'temp', 'gpu.temp');
    var gpuTempKind = _readTempKind(gpuValue);
    if (gpuTemp == null) {
      gpuTempKind = null; // normalizzato: nessuna temperatura, nessun tipo
    } else if (gpuTempKind == null) {
      throw PcStatsFormatException(
        "'gpu.tempKind' deve essere 'core' o 'hotspot' quando 'gpu.temp' è presente.",
      );
    }
    final gpu = PcGpuStats(
      name: _readNullableString(gpuValue, 'name', 'gpu.name'),
      usage: _readUsage(gpuValue, 'usage', 'gpu.usage'),
      temp: gpuTemp,
      tempKind: gpuTempKind,
    );

    final issues = _readIssues(root);

    return PcStatsSnapshot(
      schema: schema,
      host: hostValue,
      time: time,
      cpu: cpu,
      gpu: gpu,
      issues: issues,
    );
  }
}

DateTime _parseUtcTime(String value) {
  final match = _utcTimePattern.firstMatch(value);
  if (match == null) {
    throw PcStatsFormatException(
      "'time' deve essere UTC nel formato YYYY-MM-DDTHH:MM:SSZ.",
    );
  }
  int part(int group) => int.parse(match.group(group)!);
  final year = part(1),
      month = part(2),
      day = part(3),
      hour = part(4),
      minute = part(5),
      second = part(6);
  final parsed = DateTime.utc(year, month, day, hour, minute, second);
  if (parsed.year != year ||
      parsed.month != month ||
      parsed.day != day ||
      parsed.hour != hour ||
      parsed.minute != minute ||
      parsed.second != second) {
    throw PcStatsFormatException("'time' non è una data UTC valida.");
  }
  return parsed;
}

Object? _require(Map<String, dynamic> parent, String key, String what) {
  if (!parent.containsKey(key)) {
    throw PcStatsFormatException("Proprietà obbligatoria mancante: '$what'.");
  }
  return parent[key];
}

String? _readNullableString(
  Map<String, dynamic> parent,
  String key,
  String what,
) {
  final value = _require(parent, key, what);
  if (value == null || value is String) return value as String?;
  throw PcStatsFormatException("'$what' deve essere una stringa o null.");
}

double? _readNullableNumber(
  Map<String, dynamic> parent,
  String key,
  String what,
) {
  final value = _require(parent, key, what);
  if (value == null) return null;
  if (value is! num) {
    throw PcStatsFormatException("'$what' deve essere un numero o null.");
  }
  final number = value.toDouble();
  if (!number.isFinite) {
    throw PcStatsFormatException("'$what' deve essere un numero finito.");
  }
  return number;
}

double? _readUsage(Map<String, dynamic> parent, String key, String what) {
  final value = _readNullableNumber(parent, key, what);
  if (value != null && (value < pcStatsMinUsage || value > pcStatsMaxUsage)) {
    throw PcStatsFormatException(
      "'$what' deve essere nell'intervallo [$pcStatsMinUsage, $pcStatsMaxUsage].",
    );
  }
  return value;
}

double? _readTemp(Map<String, dynamic> parent, String key, String what) {
  final value = _readNullableNumber(parent, key, what);
  if (value != null && (value < pcStatsMinTemp || value > pcStatsMaxTemp)) {
    throw PcStatsFormatException(
      "'$what' deve essere nell'intervallo [$pcStatsMinTemp, $pcStatsMaxTemp].",
    );
  }
  return value;
}

String? _readTempKind(Map<String, dynamic> gpu) {
  final value = _require(gpu, 'tempKind', 'gpu.tempKind');
  if (value == null) return null;
  if (value == 'core' || value == 'hotspot') return value as String;
  throw PcStatsFormatException(
    "'gpu.tempKind' deve essere 'core', 'hotspot' o null.",
  );
}

List<String> _readIssues(Map<String, dynamic> root) {
  if (!root.containsKey('issues')) return const <String>[];
  final value = root['issues'];
  if (value is! List) {
    throw PcStatsFormatException("'issues' deve essere un array di stringhe.");
  }
  final result = <String>[];
  for (final item in value) {
    if (item is! String) {
      throw PcStatsFormatException("'issues' deve contenere solo stringhe.");
    }
    result.add(item);
  }
  return List<String>.unmodifiable(result);
}

// Widget HomeCanvas "PC stats" (Fase 4, issue #21).
//
// Mostra utilizzo e temperatura di CPU e GPU di un PC Windows lette via HTTPS
// dall'host locale. Usa il client HTTP di HomeCanvas (timeout 2/4 s, redirect
// disabilitati), interroga solo quando il tile è visibile e conserva in
// memoria l'ultimo dato valido per indirizzo (cache LRU, 16 destinazioni).

const String pcStatsType = 'dms1e4_pc_stats';
const Duration pcStatsConnectTimeout = Duration(seconds: 2);
const Duration pcStatsReceiveTimeout = Duration(seconds: 4);

/// Durata entro cui l'ultimo dato valido è considerato fresco.
const Duration pcStatsCacheFreshFor = Duration(seconds: 30);

/// Numero massimo di destinazioni conservate in memoria dalla cache LRU.
const int pcStatsCacheCapacity = 16;

const String pcStatsMissingAddressMessage =
    "Apri le impostazioni del tile e inserisci l'indirizzo HTTPS del PC "
    '(es. https://192.168.1.213:8765).';
const String pcStatsInvalidAddressMessage =
    'Indirizzo non valido: apri le impostazioni del tile e usa HTTPS con IP '
    'privato e porta (es. https://192.168.1.213:8765).';
const String pcStatsLoadingMessage = 'Lettura iniziale…';
const String pcStatsTlsErrorMessage =
    'Errore TLS/CA non attendibile: installa la CA del PC sul pannello con '
    'tools/install-panel-ca.sh.';
const String pcStatsUnauthorizedMessage =
    'Token errato o mancante (401): inseriscilo nelle impostazioni del tile o '
    'rigeneralo con --rotate-token.';
const String pcStatsUnsupportedSchemaMessage =
    'Schema non supportato: aggiorna host e widget all\'ultima versione.';
const String pcStatsInvalidResponseMessage =
    'Risposta non valida: verifica l\'indirizzo dell\'host e la sua versione.';
const String pcStatsTimeoutMessage =
    'Timeout: verifica che il PC sia acceso e collegato alla stessa rete.';
const String pcStatsUnreachableMessage =
    'Host non raggiungibile: controlla PC acceso, indirizzo e regola firewall.';
const String pcStatsVerifyConnectionLabel = 'Verifica connessione';
const String pcStatsVerifyingMessage = 'Verifica connessione…';
const String pcStatsCpuTempUnavailableNote =
    'cpu_temp_unavailable · temperatura CPU n/d (PawnIO/ACL non disponibile).';
const String pcStatsCpuTempUnavailableTooltip =
    'Temperatura CPU non disponibile (cpu_temp_unavailable): installa PawnIO '
    'e verifica l\'ACL con install.ps1 -Verify.';

String pcStatsHttpErrorMessage(int? status) =>
    'Risposta inattesa (HTTP ${status ?? '?'}): controlla indirizzo e versione '
    'dell\'host.';

String pcStatsConnectionOkMessage(PcStatsHealth health) =>
    'Connessione OK · host ${health.version}';

/// Chiave del blocco metriche, per i test dell'attenuazione dei dati vecchi.
const Key pcStatsMetricsKey = Key('pc_stats_metrics');
const Key pcStatsErrorKey = Key('pc_stats_error');
const Key pcStatsNoticeKey = Key('pc_stats_notice');
const Key pcStatsVerifyKey = Key('pc_stats_verify');
const Key pcStatsVerifyResultKey = Key('pc_stats_verify_result');

/// Errore di configurazione del widget (indirizzo mancante o non valido).
class PcStatsConfigurationException implements Exception {
  const PcStatsConfigurationException(this.message, {this.missing = false});
  const PcStatsConfigurationException.missing([
    this.message = pcStatsMissingAddressMessage,
  ]) : missing = true;
  const PcStatsConfigurationException.invalid([
    this.message = pcStatsInvalidAddressMessage,
  ]) : missing = false;

  final String message;
  final bool missing;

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

/// Errore TLS: certificato non attendibile, CA sconosciuta o SAN errato.
class PcStatsTlsException implements Exception {
  const PcStatsTlsException();

  @override
  String toString() => 'Errore TLS';
}

/// Timeout di connessione o di risposta.
class PcStatsTimeoutException implements Exception {
  const PcStatsTimeoutException();

  @override
  String toString() => 'Timeout';
}

/// Host spento, rete assente o connessione rifiutata.
class PcStatsUnreachableException implements Exception {
  const PcStatsUnreachableException();

  @override
  String toString() => 'Host non raggiungibile';
}

/// Ultimo dato valido conservato per una destinazione.
class PcStatsCacheEntry {
  const PcStatsCacheEntry({required this.snapshot, required this.fetchedAt});

  final PcStatsSnapshot snapshot;
  final DateTime fetchedAt;

  Duration age(DateTime now) {
    final elapsed = now.difference(fetchedAt);
    return elapsed.isNegative ? Duration.zero : elapsed;
  }

  bool isFresh(DateTime now) => age(now) <= pcStatsCacheFreshFor;
}

/// Cache in memoria delle ultime risposte valide, con limite LRU.
///
/// La chiave è la sola destinazione normalizzata (schema, IP privato e porta):
/// il token non viene mai conservato né usato come chiave. Un errore non
/// scrive in cache, così l'ultimo dato valido resta disponibile.
class PcStatsCache {
  PcStatsCache({
    this.capacity = pcStatsCacheCapacity,
    DateTime Function()? clock,
  }) : assert(capacity > 0),
       _clock = clock ?? DateTime.now;

  final int capacity;
  final DateTime Function() _clock;
  final LinkedHashMap<String, PcStatsCacheEntry> _entries =
      LinkedHashMap<String, PcStatsCacheEntry>();

  int get length => _entries.length;

  List<String> get keys => List<String>.unmodifiable(_entries.keys);

  static String _key(Uri destination) =>
      destination.replace(path: '', query: null, fragment: null).toString();

  /// Legge la voce e la rende la più recente (accesso LRU).
  PcStatsCacheEntry? read(Uri destination) {
    final key = _key(destination);
    final entry = _entries.remove(key);
    if (entry == null) return null;
    _entries[key] = entry;
    return entry;
  }

  /// Guarda la voce senza alterare l'ordine LRU.
  PcStatsCacheEntry? peek(Uri destination) => _entries[_key(destination)];

  /// Salva l'ultimo dato valido, rendendolo la voce più recente.
  void write(Uri destination, PcStatsSnapshot snapshot, {DateTime? at}) {
    final key = _key(destination);
    _entries.remove(key);
    _entries[key] = PcStatsCacheEntry(
      snapshot: snapshot,
      fetchedAt: at ?? _clock(),
    );
    while (_entries.length > capacity) {
      _entries.remove(_entries.keys.first);
    }
  }

  void clear() => _entries.clear();
}

/// Cache condivisa tra i tile del pannello.
final PcStatsCache pcStatsCache = PcStatsCache();

/// Esito classificato di un errore mostrato dal widget.
enum PcStatsErrorKind {
  configurationMissing,
  configurationInvalid,
  tls,
  unauthorized,
  http,
  unsupportedSchema,
  invalidResponse,
  timeout,
  unreachable,
}

class PcStatsError {
  const PcStatsError(this.kind, this.message);

  final PcStatsErrorKind kind;
  final String message;

  @override
  String toString() => 'PcStatsError(${kind.name}): $message';
}

/// Classifica un errore di fetch/parsing in uno stato distinto del widget.
PcStatsError pcStatsErrorFor(Object error) {
  if (error is PcStatsConfigurationException) {
    return PcStatsError(
      error.missing
          ? PcStatsErrorKind.configurationMissing
          : PcStatsErrorKind.configurationInvalid,
      error.message,
    );
  }
  if (error is PcStatsTlsException) {
    return const PcStatsError(PcStatsErrorKind.tls, pcStatsTlsErrorMessage);
  }
  if (error is PcStatsTimeoutException) {
    return const PcStatsError(PcStatsErrorKind.timeout, pcStatsTimeoutMessage);
  }
  if (error is PcStatsUnreachableException) {
    return const PcStatsError(
      PcStatsErrorKind.unreachable,
      pcStatsUnreachableMessage,
    );
  }
  if (error is PcStatsHttpException) {
    if (error.statusCode == 401) {
      return const PcStatsError(
        PcStatsErrorKind.unauthorized,
        pcStatsUnauthorizedMessage,
      );
    }
    return PcStatsError(
      PcStatsErrorKind.http,
      pcStatsHttpErrorMessage(error.statusCode),
    );
  }
  if (error is PcStatsUnsupportedSchemaException) {
    return const PcStatsError(
      PcStatsErrorKind.unsupportedSchema,
      pcStatsUnsupportedSchemaMessage,
    );
  }
  if (error is PcStatsFormatException) {
    return const PcStatsError(
      PcStatsErrorKind.invalidResponse,
      pcStatsInvalidResponseMessage,
    );
  }
  if (error is DioException) {
    final status = error.response?.statusCode;
    if (status != null) return pcStatsErrorFor(PcStatsHttpException(status));
    if (error.type == DioExceptionType.badCertificate ||
        _isTlsFailure(error.error)) {
      return const PcStatsError(PcStatsErrorKind.tls, pcStatsTlsErrorMessage);
    }
    if (error.type == DioExceptionType.connectionTimeout ||
        error.type == DioExceptionType.receiveTimeout ||
        error.type == DioExceptionType.sendTimeout) {
      return const PcStatsError(
        PcStatsErrorKind.timeout,
        pcStatsTimeoutMessage,
      );
    }
    return const PcStatsError(
      PcStatsErrorKind.unreachable,
      pcStatsUnreachableMessage,
    );
  }
  return const PcStatsError(
    PcStatsErrorKind.unreachable,
    pcStatsUnreachableMessage,
  );
}

bool _isPrivateIpv4(String host) {
  final parts = host.split('.');
  if (parts.length != 4) return false;
  final octets = <int>[];
  for (final part in parts) {
    if (part.isEmpty || part.length > 3) return false;
    for (final unit in part.codeUnits) {
      if (unit < 0x30 || unit > 0x39) return false;
    }
    if (part.length > 1 && part.startsWith('0')) return false;
    final value = int.parse(part);
    if (value > 255) return false;
    octets.add(value);
  }
  final first = octets[0];
  final second = octets[1];
  // RFC1918 più loopback (usato dai test locali e dal fake host).
  return first == 10 ||
      (first == 172 && second >= 16 && second <= 31) ||
      (first == 192 && second == 168) ||
      first == 127;
}

/// Valida e normalizza l'indirizzo HTTPS dell'host.
///
/// Accetta solo HTTPS, IPv4 privato (RFC1918 o loopback), porta esplicita
/// valida e nessuna credenziale, query, frammento o percorso. Ritorna `null`
/// se manca o non è valido.
Uri? parsePcStatsAddress(String raw) {
  final trimmed = raw.trim();
  if (trimmed.isEmpty) return null;
  final uri = Uri.tryParse(trimmed);
  if (uri == null || uri.scheme != 'https' || uri.host.isEmpty) return null;
  if (!uri.hasAuthority ||
      uri.userInfo.isNotEmpty ||
      uri.hasQuery ||
      uri.hasFragment) {
    return null;
  }
  if (uri.path.isNotEmpty && uri.path != '/') return null;
  // Dart removes a default scheme port (:443) from Uri, so check the raw
  // authority to require an explicitly written port.
  final schemeEnd = trimmed.indexOf('://');
  if (schemeEnd < 0) return null;
  final afterScheme = trimmed.substring(schemeEnd + 3);
  var authorityEnd = afterScheme.length;
  for (final separator in const <String>['/', '?', '#']) {
    final index = afterScheme.indexOf(separator);
    if (index >= 0 && index < authorityEnd) authorityEnd = index;
  }
  final authority = afterScheme.substring(0, authorityEnd);
  if (!RegExp(r'^[^:@/?#]+:\d+$').hasMatch(authority)) return null;
  final port = uri.port;
  if (port < 1 || port > 65535) return null;
  if (!_isPrivateIpv4(uri.host)) return null;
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

Never _throwMappedDio(DioException error) {
  final status = error.response?.statusCode;
  if (status != null) throw PcStatsHttpException(status);
  if (error.type == DioExceptionType.badCertificate ||
      _isTlsFailure(error.error)) {
    throw const PcStatsTlsException();
  }
  if (error.type == DioExceptionType.connectionTimeout ||
      error.type == DioExceptionType.receiveTimeout ||
      error.type == DioExceptionType.sendTimeout) {
    throw const PcStatsTimeoutException();
  }
  throw const PcStatsUnreachableException();
}

bool _isTlsFailure(Object? error) {
  if (error == null) return false;
  if (error is HandshakeException ||
      error is TlsException ||
      error is CertificateException) {
    return true;
  }
  if (error is DioException) {
    return error.type == DioExceptionType.badCertificate ||
        _isTlsFailure(error.error);
  }
  return false;
}

/// Legge un endpoint fisso (`/v1/stats` o `/v1/health`) dall'host
/// configurato, con gli stessi timeout, redirect disabilitati e Bearer
/// opzionale. Non include mai il token nei messaggi di errore.
Future<String> _fetchPcStatsBody(
  DashboardWidgetContext w,
  String path, {
  Dio? dio,
}) async {
  final rawAddress = w.option<String>('address', '').trim();
  if (rawAddress.isEmpty) {
    throw const PcStatsConfigurationException.missing();
  }
  final base = parsePcStatsAddress(rawAddress);
  if (base == null) {
    throw const PcStatsConfigurationException.invalid();
  }
  final token = w.option<String>('token', '').trim();
  final client = dio ?? pcStatsHttpClient();
  try {
    final Response<dynamic> response;
    try {
      response = await client.get<dynamic>(
        base.replace(path: path).toString(),
        options: Options(
          responseType: ResponseType.plain,
          followRedirects: false,
          headers: <String, dynamic>{
            if (token.isNotEmpty) 'Authorization': 'Bearer $token',
          },
        ),
      );
    } on DioException catch (error) {
      _throwMappedDio(error);
    }
    final status = response.statusCode;
    if (status != 200) throw PcStatsHttpException(status);
    final data = response.data;
    return data is String ? data : (data == null ? '' : jsonEncode(data));
  } finally {
    if (dio == null) client.close(force: true);
  }
}

/// Legge `GET /v1/stats` dall'host configurato e analizza la risposta.
Future<PcStatsSnapshot> fetchPcStats(
  DashboardWidgetContext w, {
  Dio? dio,
}) async {
  final body = await _fetchPcStatsBody(w, '/v1/stats', dio: dio);
  return PcStatsSnapshot.parse(body);
}

/// Legge `GET /v1/health` dall'host configurato: verifica esplicita di
/// raggiungibilità, TLS e autenticazione senza campionare i sensori.
Future<PcStatsHealth> fetchPcStatsHealth(
  DashboardWidgetContext w, {
  Dio? dio,
}) async {
  final body = await _fetchPcStatsBody(w, '/v1/health', dio: dio);
  return PcStatsHealth.parse(body);
}

/// Formatta l'età del dato in italiano, senza presentarlo come aggiornato
/// quando è vecchio.
String formatPcStatsAge(Duration age) {
  final safe = age.isNegative ? Duration.zero : age;
  if (safe.inSeconds < 1) return 'ora';
  if (safe.inSeconds < 60) return '${safe.inSeconds} s fa';
  if (safe.inMinutes < 60) return '${safe.inMinutes} min fa';
  if (safe.inHours < 24) return '${safe.inHours} h fa';
  return '${safe.inDays} g fa';
}

String pcStatsAgeLabel(Duration age, {required bool stale}) => stale
    ? 'Ultimo dato: ${formatPcStatsAge(age)}'
    : 'Aggiornato ${formatPcStatsAge(age)}';

enum PcStatsLevel { normal, warn, critical }

PcStatsLevel pcStatsUsageLevel(double? usage) {
  if (usage == null) return PcStatsLevel.normal;
  if (usage >= 90) return PcStatsLevel.critical;
  if (usage >= 70) return PcStatsLevel.warn;
  return PcStatsLevel.normal;
}

/// Soglie distinte per temperatura core e hotspot: non sono intercambiabili.
PcStatsLevel pcStatsTempLevel(double? temp, {String? tempKind}) {
  if (temp == null) return PcStatsLevel.normal;
  final hotspot = tempKind == 'hotspot';
  final warnAt = hotspot ? 90.0 : 75.0;
  final criticalAt = hotspot ? 100.0 : 85.0;
  if (temp >= criticalAt) return PcStatsLevel.critical;
  if (temp >= warnAt) return PcStatsLevel.warn;
  return PcStatsLevel.normal;
}

Color pcStatsLevelColor(PcStatsLevel level, DashboardTheme theme) {
  final status = StatusColours.of(theme);
  switch (level) {
    case PcStatsLevel.normal:
      return theme.textPrimary;
    case PcStatsLevel.warn:
      return status.warn;
    case PcStatsLevel.critical:
      return status.bad;
  }
}

int _refreshSecondsOf(DashboardWidgetContext w) {
  final raw = w.config.options['refresh'];
  final text = raw is num
      ? raw.toInt().toString()
      : (raw is String ? raw : '2');
  final parsed = int.tryParse(text.trim());
  return const <int>[2, 3, 5, 10].contains(parsed) ? parsed! : 2;
}

String _optionAddress(DashboardWidgetContext w) =>
    w.option<String>('address', '').trim();

String _optionToken(DashboardWidgetContext w) =>
    w.option<String>('token', '').trim();

/// Tile del widget: polling solo da visibile, cache LRU e stati distinti.
class PcStatsTile extends StatefulWidget {
  const PcStatsTile({
    super.key,
    required this.w,
    this.fetcher,
    this.healthFetcher,
    this.cache,
    this.clock,
  });

  final DashboardWidgetContext w;

  /// Sorgente dei dati sostituibile nei test (default: [fetchPcStats]).
  final Future<PcStatsSnapshot> Function(DashboardWidgetContext w)? fetcher;

  /// Verifica di connessione sostituibile nei test (default:
  /// [fetchPcStatsHealth]); parte solo quando l'utente tocca il controllo.
  final Future<PcStatsHealth> Function(DashboardWidgetContext w)? healthFetcher;

  /// Cache sostituibile nei test (default: [pcStatsCache]).
  final PcStatsCache? cache;

  /// Orologio sostituibile nei test per l'età e la scadenza dei dati.
  final DateTime Function()? clock;

  @override
  State<PcStatsTile> createState() => _PcStatsTileState();
}

class _PcStatsTileState extends State<PcStatsTile>
    with PauseWhenHidden, ShownTimers {
  PcStatsSnapshot? _stats;
  DateTime? _fetchedAt;
  PcStatsError? _error;
  bool _inFlight = false;
  int _requestId = 0;
  Timer? _timer;
  PcStatsHealth? _health;
  PcStatsError? _healthError;
  bool _checkingHealth = false;
  int _healthRequestId = 0;

  PcStatsCache get _cache => widget.cache ?? pcStatsCache;
  DateTime _now() => (widget.clock ?? DateTime.now)();

  @override
  void initState() {
    super.initState();
    _loadCacheForCurrentAddress();
    // Nessuna richiesta in build: il primo fetch parte dopo il primo frame.
    WidgetsBinding.instance.addPostFrameCallback((_) => _refresh());
    _startTimer();
  }

  @override
  void didUpdateWidget(covariant PcStatsTile oldWidget) {
    super.didUpdateWidget(oldWidget);
    final oldUri = parsePcStatsAddress(_optionAddress(oldWidget.w));
    final newUri = parsePcStatsAddress(_optionAddress(widget.w));
    final oldMissing = _optionAddress(oldWidget.w).isEmpty;
    final newMissing = _optionAddress(widget.w).isEmpty;
    final destinationChanged =
        oldUri?.toString() != newUri?.toString() || oldMissing != newMissing;
    final tokenChanged = _optionToken(oldWidget.w) != _optionToken(widget.w);

    if (destinationChanged) {
      _requestId++;
      _inFlight = false;
      _resetHealthCheck();
      _loadCacheForCurrentAddress();
      _scheduleRefresh();
    } else if (tokenChanged) {
      _requestId++;
      _inFlight = false;
      _resetHealthCheck();
      _error = null;
      _scheduleRefresh();
    }

    if (_refreshSecondsOf(oldWidget.w) != _refreshSecondsOf(widget.w)) {
      _startTimer();
    }
  }

  @override
  void onShownChanged(bool shown) {
    super.onShownChanged(shown);
    if (shown) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) setState(() {});
      });
      _scheduleRefresh();
    }
  }

  void _loadCacheForCurrentAddress() {
    final address = parsePcStatsAddress(_optionAddress(widget.w));
    final cached = address == null ? null : _cache.read(address);
    _stats = cached?.snapshot;
    _fetchedAt = cached?.fetchedAt;
    _error = null;
  }

  /// Annulla una verifica di connessione in corso o il suo esito: il
  /// controllo manuale è indipendente dal polling e non tocca la cache.
  void _resetHealthCheck() {
    _healthRequestId++;
    _checkingHealth = false;
    _health = null;
    _healthError = null;
  }

  Future<void> _verifyConnection() async {
    if (!mounted || !shown || _checkingHealth) return;
    final rawAddress = _optionAddress(widget.w);
    if (parsePcStatsAddress(rawAddress) == null) return;
    final id = ++_healthRequestId;
    setState(() {
      _checkingHealth = true;
      _health = null;
      _healthError = null;
    });
    final fetcher = widget.healthFetcher ?? fetchPcStatsHealth;
    try {
      final health = await fetcher(widget.w);
      if (!mounted || id != _healthRequestId) return;
      setState(() {
        _checkingHealth = false;
        _health = health;
        _healthError = null;
      });
    } catch (error) {
      if (!mounted || id != _healthRequestId) return;
      setState(() {
        _checkingHealth = false;
        _health = null;
        _healthError = pcStatsErrorFor(error);
      });
    }
  }

  void _startTimer() {
    _timer?.cancel();
    _timer = everyWhileShown(
      Duration(seconds: _refreshSecondsOf(widget.w)),
      _refresh,
    );
  }

  void _scheduleRefresh() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _refresh();
    });
  }

  Future<void> _refresh() async {
    if (!mounted || !shown) return;
    final rawAddress = _optionAddress(widget.w);
    if (rawAddress.isEmpty) return;
    final address = parsePcStatsAddress(rawAddress);
    if (address == null) return;
    if (_inFlight) return;

    final id = ++_requestId;
    _inFlight = true;
    final fetcher = widget.fetcher ?? fetchPcStats;
    try {
      final snapshot = await fetcher(widget.w);
      if (!mounted || id != _requestId) return;
      final now = _now();
      _cache.write(address, snapshot, at: now);
      _resetHealthCheck();
      setState(() {
        _stats = snapshot;
        _fetchedAt = now;
        _error = null;
      });
    } catch (error) {
      if (!mounted || id != _requestId) return;
      setState(() {
        _error = pcStatsErrorFor(error);
      });
    } finally {
      if (id == _requestId) _inFlight = false;
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    _healthRequestId++;
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final theme = widget.w.theme;
    final rawAddress = _optionAddress(widget.w);
    final address = parsePcStatsAddress(rawAddress);
    final stats = _stats;
    final fetchedAt = _fetchedAt;
    final error = _error;
    final now = _now();
    final age = fetchedAt == null
        ? null
        : (now.difference(fetchedAt).isNegative
              ? Duration.zero
              : now.difference(fetchedAt));
    final stale = age != null && age > pcStatsCacheFreshFor;
    final configuredName = widget.w.option<String>('name', '').trim();
    final title = configuredName.isNotEmpty
        ? configuredName
        : (stats != null && stats.host.isNotEmpty ? stats.host : 'PC stats');

    if (stats == null) {
      if (rawAddress.isEmpty) {
        return _PcStatsMessageView(
          theme: theme,
          title: title,
          message: pcStatsMissingAddressMessage,
          icon: Icons.settings_ethernet,
        );
      }
      if (address == null) {
        return _PcStatsMessageView(
          theme: theme,
          title: title,
          message: pcStatsInvalidAddressMessage,
          icon: Icons.warning_amber_rounded,
          color: StatusColours.of(theme).warn,
        );
      }
      if (error != null) {
        return _PcStatsMessageView(
          theme: theme,
          title: title,
          message: error.message,
          icon: _errorIcon(error.kind),
          color: StatusColours.of(theme).bad,
          onVerify: () {
            _verifyConnection();
          },
          verifying: _checkingHealth,
          verifyMessage: _health != null
              ? pcStatsConnectionOkMessage(_health!)
              : _healthError?.message,
          verifyIsError: _healthError != null,
        );
      }
      return _PcStatsMessageView(
        theme: theme,
        title: title,
        message: pcStatsLoadingMessage,
        progress: true,
      );
    }

    final cpuTempUnavailable =
        stats.cpu.temp == null &&
        stats.hasIssue(pcStatsIssueCpuTempUnavailable);
    return _PcStatsDataView(
      theme: theme,
      stats: stats,
      title: title,
      age: age ?? Duration.zero,
      stale: stale,
      error: error,
      cpuTempUnavailableNote: cpuTempUnavailable
          ? pcStatsCpuTempUnavailableNote
          : null,
    );
  }
}

IconData _errorIcon(PcStatsErrorKind kind) {
  switch (kind) {
    case PcStatsErrorKind.configurationMissing:
    case PcStatsErrorKind.configurationInvalid:
      return Icons.settings_ethernet;
    case PcStatsErrorKind.tls:
      return Icons.gpp_bad_outlined;
    case PcStatsErrorKind.unauthorized:
      return Icons.lock_outline;
    case PcStatsErrorKind.http:
      return Icons.error_outline;
    case PcStatsErrorKind.unsupportedSchema:
      return Icons.system_update_alt_outlined;
    case PcStatsErrorKind.invalidResponse:
      return Icons.report_gmailerrorred_outlined;
    case PcStatsErrorKind.timeout:
      return Icons.timer_off_outlined;
    case PcStatsErrorKind.unreachable:
      return Icons.cloud_off_outlined;
  }
}

class _PcStatsMessageView extends StatelessWidget {
  const _PcStatsMessageView({
    required this.theme,
    required this.title,
    required this.message,
    this.icon,
    this.color,
    this.progress = false,
    this.onVerify,
    this.verifying = false,
    this.verifyMessage,
    this.verifyIsError = false,
  });

  final DashboardTheme theme;
  final String title;
  final String message;
  final IconData? icon;
  final Color? color;
  final bool progress;
  final VoidCallback? onVerify;
  final bool verifying;
  final String? verifyMessage;
  final bool verifyIsError;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        if (constraints.maxWidth <= 0 || constraints.maxHeight <= 0) {
          return const SizedBox.shrink();
        }
        final minSide = math.min(constraints.maxWidth, constraints.maxHeight);
        final pad = (minSide * 0.06).clamp(6.0, 16.0).toDouble();
        final maxWidth = math.max(20.0, constraints.maxWidth - pad * 2);
        final iconColor = color ?? theme.textSecondary;
        final status = StatusColours.of(theme);
        return Padding(
          padding: EdgeInsets.all(pad),
          child: Center(
            child: FittedBox(
              fit: BoxFit.scaleDown,
              child: ConstrainedBox(
                constraints: BoxConstraints(maxWidth: maxWidth),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    if (progress)
                      SizedBox(
                        width: 22,
                        height: 22,
                        child: CircularProgressIndicator(
                          strokeWidth: 2.2,
                          color: theme.accent,
                        ),
                      )
                    else if (icon != null)
                      Icon(icon, size: 28, color: iconColor),
                    const SizedBox(height: 8),
                    Text(
                      title,
                      textAlign: TextAlign.center,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: theme.textSecondary,
                        fontSize: 12,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      message,
                      textAlign: TextAlign.center,
                      maxLines: 4,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: color ?? theme.textPrimary,
                        fontSize: 14,
                        height: 1.25,
                      ),
                    ),
                    if (onVerify != null) ...[
                      const SizedBox(height: 8),
                      TextButton.icon(
                        key: pcStatsVerifyKey,
                        onPressed: verifying ? null : onVerify,
                        icon: const Icon(Icons.network_check, size: 16),
                        label: Text(
                          verifying
                              ? pcStatsVerifyingMessage
                              : pcStatsVerifyConnectionLabel,
                        ),
                        style: TextButton.styleFrom(
                          foregroundColor: theme.accent,
                          disabledForegroundColor: theme.textSecondary,
                          padding: const EdgeInsets.symmetric(
                            horizontal: 8,
                            vertical: 4,
                          ),
                          minimumSize: Size.zero,
                          tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                          textStyle: const TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ),
                      if (verifyMessage != null) ...[
                        const SizedBox(height: 2),
                        Text(
                          verifyMessage!,
                          key: pcStatsVerifyResultKey,
                          textAlign: TextAlign.center,
                          maxLines: 3,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            color: verifyIsError ? status.bad : status.good,
                            fontSize: 12,
                            height: 1.2,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ],
                    ],
                  ],
                ),
              ),
            ),
          ),
        );
      },
    );
  }
}

class _PcStatsDataView extends StatelessWidget {
  const _PcStatsDataView({
    required this.theme,
    required this.stats,
    required this.title,
    required this.age,
    required this.stale,
    required this.error,
    this.cpuTempUnavailableNote,
  });

  final DashboardTheme theme;
  final PcStatsSnapshot stats;
  final String title;
  final Duration age;
  final bool stale;
  final PcStatsError? error;
  final String? cpuTempUnavailableNote;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        if (constraints.maxWidth <= 0 || constraints.maxHeight <= 0) {
          return const SizedBox.shrink();
        }
        final minSide = math.min(constraints.maxWidth, constraints.maxHeight);
        final pad = (minSide * 0.06).clamp(6.0, 16.0).toDouble();
        final innerW = math.max(0.0, constraints.maxWidth - pad * 2);
        final innerH = math.max(0.0, constraints.maxHeight - pad * 2);
        final unit = math
            .min(innerW / 18, innerH / 14)
            .clamp(4.0, 22.0)
            .toDouble();
        final headerH = math.min(38.0, innerH * 0.17);
        final baseFooterH = math.min(32.0, innerH * 0.15);
        final footerLines =
            (error != null ? 1 : 0) + (cpuTempUnavailableNote != null ? 1 : 0);
        final footerH = footerLines == 0
            ? 0.0
            : baseFooterH * (footerLines == 2 ? 1.7 : 1.0);
        final footerLineH = footerLines == 0 ? footerH : footerH / footerLines;
        final gap = math.min(innerH * 0.03, unit * 0.35);
        final status = StatusColours.of(theme);
        return Padding(
          padding: EdgeInsets.all(pad),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              SizedBox(
                height: headerH,
                child: _Header(
                  theme: theme,
                  title: title,
                  ageLabel: pcStatsAgeLabel(age, stale: stale),
                  stale: stale,
                  warnColor: status.warn,
                  fontSize: (headerH * 0.52).clamp(8.0, 18.0).toDouble(),
                ),
              ),
              SizedBox(height: gap),
              Expanded(
                child: Opacity(
                  key: pcStatsMetricsKey,
                  opacity: stale ? 0.55 : 1.0,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Expanded(
                        child: _PcStatsMetricCard(
                          theme: theme,
                          label: 'CPU',
                          name: stats.cpu.name,
                          usage: stats.cpu.usage,
                          temp: stats.cpu.temp,
                          tempKind: 'core',
                          tempTooltip:
                              stats.cpu.temp == null &&
                                  stats.hasIssue(pcStatsIssueCpuTempUnavailable)
                              ? pcStatsCpuTempUnavailableTooltip
                              : 'Temperatura CPU',
                        ),
                      ),
                      SizedBox(height: gap),
                      Expanded(
                        child: _PcStatsMetricCard(
                          theme: theme,
                          label: 'GPU',
                          name: stats.gpu.name,
                          usage: stats.gpu.usage,
                          temp: stats.gpu.temp,
                          tempKind: stats.gpu.tempKind,
                          tempTooltip: stats.gpu.tempKind == 'hotspot'
                              ? 'Temperatura GPU (hotspot)'
                              : 'Temperatura GPU (core)',
                        ),
                      ),
                    ],
                  ),
                ),
              ),
              if (footerLines > 0) ...[
                SizedBox(height: gap),
                SizedBox(
                  height: footerH,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      if (error != null)
                        Expanded(
                          child: _ErrorLine(
                            theme: theme,
                            message: error!.message,
                            badColor: status.bad,
                            fontSize: (footerLineH * 0.55)
                                .clamp(8.0, 13.0)
                                .toDouble(),
                          ),
                        ),
                      if (error != null && cpuTempUnavailableNote != null)
                        const SizedBox(height: 2),
                      if (cpuTempUnavailableNote != null)
                        Expanded(
                          child: _NoticeLine(
                            theme: theme,
                            message: cpuTempUnavailableNote!,
                            fontSize: (footerLineH * 0.55)
                                .clamp(8.0, 12.0)
                                .toDouble(),
                          ),
                        ),
                    ],
                  ),
                ),
              ],
            ],
          ),
        );
      },
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({
    required this.theme,
    required this.title,
    required this.ageLabel,
    required this.stale,
    required this.warnColor,
    required this.fontSize,
  });

  final DashboardTheme theme;
  final String title;
  final String ageLabel;
  final bool stale;
  final Color warnColor;
  final double fontSize;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        final width = math.max(0.0, constraints.maxWidth);
        return FittedBox(
          fit: BoxFit.scaleDown,
          alignment: Alignment.centerLeft,
          child: SizedBox(
            width: width,
            child: Row(
              children: [
                Icon(
                  Icons.desktop_windows_outlined,
                  size: fontSize * 1.15,
                  color: theme.textSecondary,
                ),
                SizedBox(width: fontSize * 0.35),
                Expanded(
                  child: Text(
                    title,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: theme.textPrimary,
                      fontSize: fontSize,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
                SizedBox(width: fontSize * 0.4),
                ConstrainedBox(
                  constraints: BoxConstraints(maxWidth: width * 0.45),
                  child: Text(
                    ageLabel,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      color: stale ? warnColor : theme.textSecondary,
                      fontSize: fontSize * 0.72,
                      fontWeight: stale ? FontWeight.w600 : FontWeight.w400,
                    ),
                  ),
                ),
              ],
            ),
          ),
        );
      },
    );
  }
}

class _ErrorLine extends StatelessWidget {
  const _ErrorLine({
    required this.theme,
    required this.message,
    required this.badColor,
    required this.fontSize,
  });

  final DashboardTheme theme;
  final String message;
  final Color badColor;
  final double fontSize;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        final width = math.max(0.0, constraints.maxWidth);
        return Tooltip(
          message: message,
          child: FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: SizedBox(
              width: width,
              child: Row(
                children: [
                  Icon(
                    Icons.error_outline,
                    size: fontSize * 1.1,
                    color: badColor,
                  ),
                  SizedBox(width: fontSize * 0.35),
                  Expanded(
                    child: Text(
                      message,
                      key: pcStatsErrorKey,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: badColor,
                        fontSize: fontSize,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      },
    );
  }
}

class _NoticeLine extends StatelessWidget {
  const _NoticeLine({
    required this.theme,
    required this.message,
    required this.fontSize,
  });

  final DashboardTheme theme;
  final String message;
  final double fontSize;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        final width = math.max(0.0, constraints.maxWidth);
        return Tooltip(
          message: pcStatsCpuTempUnavailableTooltip,
          child: FittedBox(
            fit: BoxFit.scaleDown,
            alignment: Alignment.centerLeft,
            child: SizedBox(
              width: width,
              child: Row(
                children: [
                  Icon(
                    Icons.info_outline,
                    size: fontSize * 1.1,
                    color: theme.textSecondary,
                  ),
                  SizedBox(width: fontSize * 0.35),
                  Expanded(
                    child: Text(
                      message,
                      key: pcStatsNoticeKey,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        color: theme.textSecondary,
                        fontSize: fontSize,
                        fontWeight: FontWeight.w500,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        );
      },
    );
  }
}

class _PcStatsMetricCard extends StatelessWidget {
  const _PcStatsMetricCard({
    required this.theme,
    required this.label,
    required this.name,
    required this.usage,
    required this.temp,
    required this.tempKind,
    required this.tempTooltip,
  });

  final DashboardTheme theme;
  final String label;
  final String? name;
  final double? usage;
  final double? temp;
  final String? tempKind;
  final String tempTooltip;

  String _percent(double? value) => value == null ? 'n/d' : '${value.round()}%';
  String _temperature(double? value) =>
      value == null ? 'n/d' : '${value.round()} °C';

  @override
  Widget build(BuildContext context) {
    final usageColor = pcStatsLevelColor(pcStatsUsageLevel(usage), theme);
    final tempColor = pcStatsLevelColor(
      pcStatsTempLevel(temp, tempKind: tempKind),
      theme,
    );
    final accent = usageColor == theme.textPrimary ? theme.accent : usageColor;
    final metricName = (name ?? '').trim();
    final tooltip =
        '$label'
        '${metricName.isNotEmpty ? ' · $metricName' : ''}'
        ' · utilizzo ${_percent(usage)}'
        ' · $tempTooltip ${_temperature(temp)}';
    return Semantics(
      label: tooltip,
      child: DecoratedBox(
        decoration: BoxDecoration(
          color: theme.wash(0.05),
          borderRadius: BorderRadius.circular(
            math.min(theme.cornerRadius, 16) * 0.6,
          ),
          border: Border.all(color: theme.wash(0.09)),
        ),
        child: LayoutBuilder(
          builder: (context, constraints) {
            final padH = math.min(constraints.maxWidth * 0.04, 10.0);
            final padV = math.min(constraints.maxHeight * 0.08, 5.0);
            final width = math.max(0.0, constraints.maxWidth - padH * 2);
            final fs = math
                .min(constraints.maxWidth / 16, constraints.maxHeight / 2.9)
                .clamp(7.0, 30.0)
                .toDouble();
            final showName =
                metricName.isNotEmpty && constraints.maxWidth >= 250;
            return Padding(
              padding: EdgeInsets.symmetric(horizontal: padH, vertical: padV),
              child: FittedBox(
                fit: BoxFit.scaleDown,
                alignment: Alignment.centerLeft,
                child: SizedBox(
                  width: width,
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Row(
                        children: [
                          Text(
                            label,
                            style: TextStyle(
                              color: theme.accent,
                              fontSize: fs * 0.72,
                              height: 1.15,
                              fontWeight: FontWeight.w800,
                              letterSpacing: 0.5,
                            ),
                          ),
                          if (showName) ...[
                            SizedBox(width: fs * 0.4),
                            Expanded(
                              child: Text(
                                metricName,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  color: theme.textSecondary,
                                  fontSize: fs * 0.68,
                                  height: 1.15,
                                ),
                              ),
                            ),
                          ] else
                            const Spacer(),
                          SizedBox(width: fs * 0.3),
                          Text(
                            _temperature(temp),
                            style: TextStyle(
                              color: tempColor,
                              fontSize: fs * 0.95,
                              height: 1.15,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ],
                      ),
                      SizedBox(height: math.max(2.0, fs * 0.16)),
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.center,
                        children: [
                          Text(
                            _percent(usage),
                            style: TextStyle(
                              color: usageColor,
                              fontSize: fs * 1.45,
                              height: 1.05,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                          SizedBox(width: fs * 0.5),
                          Expanded(
                            child: TileProgress(
                              theme: theme,
                              value: usage == null
                                  ? 0.0
                                  : (usage!.clamp(0.0, 100.0) / 100).toDouble(),
                              height: math.max(3.0, fs * 0.26),
                              colour: usage == null
                                  ? theme.textSecondary.withValues(alpha: 0.3)
                                  : accent,
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
            );
          },
        ),
      ),
    );
  }
}

final widgetType = DashboardWidgetType(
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
      help:
          "HTTPS address of the PC stats host, set in the tile's settings: "
          'private IPv4 and explicit port, for example '
          'https://192.168.1.213:8765 (no HTTP, path or query).',
    ),
    WidgetOption(
      key: 'name',
      label: 'Name',
      defaultValue: '',
      help:
          'Optional label shown on the tile instead of the PC name reported '
          'by the host.',
    ),
    WidgetOption(
      key: 'refresh',
      label: 'Refresh every',
      kind: OptionKind.choice,
      defaultValue: '2',
      choices: {'2': '2 s', '3': '3 s', '5': '5 s', '10': '10 s'},
      help: 'How often to poll /v1/stats while the tile is visible (default 2 s).',
    ),
    WidgetOption(
      key: 'token',
      label: 'Token',
      kind: OptionKind.secret,
      defaultValue: '',
      help:
          'Optional bearer token, needed only if the host requires one '
          '(install.ps1 -GenerateToken). Regenerate it with '
          'HomeCanvasPcStats.exe --rotate-token. HomeCanvas stores it '
          'unencrypted in its configuration.',
    ),
  ],
  preview: const [
    PreviewLine('PC stats', scale: 0.12, accent: true),
    PreviewLine('CPU  12%  ·  54 °C', scale: 0.19),
    PreviewLine('GPU  33%  ·  61 °C', scale: 0.19),
    PreviewLine('Aggiornato ora', scale: 0.085, muted: true),
  ],
  build: (context, w) => PcStatsTile(w: w),
);
