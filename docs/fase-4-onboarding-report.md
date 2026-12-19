# Report Fase 4 — onboarding, messaggi azionabili e Custom widget single-file (#24)

- **Data:** 19/12/2026
- **Issue:** #24 — `Fase 4: onboarding, messaggi azionabili e variante Custom widget single-file`
- **Branch:** `fase-4/widget-onboarding-custom`
- **PR:** #36 — check CI verdi (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`)
- **Stato:** implementazione e test automatici completati sul checkout `app-ref` fissato; pronta per la verifica end-to-end sul Pi della Fase 5 (#26). Il repository resta privato.
- **Ambito:** widget `dms1e4_pc_stats` (multi-file canonico) e export single-file per la pagina **Custom widgets** di HomeCanvas, messaggi azionabili, nota `cpu_temp_unavailable`, testi di aiuto delle opzioni, verifica manuale di connessione su `/v1/health`, test Flutter/Python e documentazione. Nessuna modifica a host, firewall, PawnIO/HVCI, visibilità del repository o catalogo HomeCanvas.

## 1. Cosa è stato implementato

- **Export single-file generato:** `tools/export_custom_widget.py` unisce i sorgenti canonici `widgets/dms1e4_pc_stats/dms1e4_pc_stats.dart` e `pc_stats_api.dart` in `exports/dms1e4_pc_stats_custom.dart` (59.740 byte, un solo `.dart`). L’export:
  - dichiara `final widgetType = DashboardWidgetType(...)`, il nome che la pagina Custom widgets di HomeCanvas cerca con `CodeWidgets.declares`;
  - incorpora il parser senza import di `pc_stats_api.dart` né altri file propri non caricati; importa solo librerie Dart consentite e package dell’app (`home_canvas`, Flutter, Dio);
  - non contiene token, indirizzi reali o fixture di test;
  - è verificato da `python3 tools/export_custom_widget.py --check` e `python3 tools/test_export_custom_widget.py`.
  L’add-on multi-file resta il sorgente canonico e continua a funzionare come add-on di libreria; l’export è rigenerabile con `python3 tools/export_custom_widget.py`.
- **Compatibilità con la pagina Custom widgets:** in CI l’export viene copiato in `HOMECANVAS_WIDGETS` prima di `scripts/widget-build.sh generate`, quindi entra come `customCodeWidgets` di HomeCanvas ed è compilato dall’analizzatore sull’`app-ref` fissato (`9e3b4403e61d722f379c78db761808f8e75b4a03`, HomeCanvas 2.1.1+14). I test Dart verificano anche `CodeWidgets.nameOf`, `CodeWidgets.declares`, il limite di 256 KB e l’accettazione/storage dell’upload.
- **Messaggi azionabili e distinti:** configurazione mancante/non valida (con invito ad aprire le impostazioni del tile ed esempio `https://192.168.1.213:8765`), lettura iniziale, errore TLS/CA (con `tools/install-panel-ca.sh`), autenticazione `401`/token (con impostazioni del tile e `--rotate-token`), timeout, host irraggiungibile (con controllo PC/indirizzo/firewall), schema non supportato (aggiornare host e widget), risposta non valida e risposta HTTP inattesa. Un errore conserva l’ultimo dato valido; i test coprono anche il recupero successivo.
- **Temperatura CPU assente:** `cpu.temp: null` resta mostrato come `n/d` senza banner di errore o allarme; quando è presente `cpu_temp_unavailable` una nota attenuata spiega il codice e l’azione (`install.ps1 -Verify`, PawnIO/ACL non disponibile), con tooltip dedicato.
- **Testi di aiuto delle opzioni:** `address` indica di aprire le impostazioni del tile con esempio HTTPS su IP privato e porta; `token` spiega che è facoltativo, come rigenerarlo con `--rotate-token` e che HomeCanvas lo salva in chiaro nella propria configurazione; `name` e `refresh` spiegano etichetta facoltativa e polling solo quando il tile è visibile (default 2 s).
- **Verifica di connessione esplicita:** negli stati di errore con indirizzo valido compare il controllo “Verifica connessione” basato su `GET /v1/health` (stessi timeout, redirect disabilitati e Bearer opzionale). Parte solo al tocco dell’utente, non in `build`, non parte mentre il tile è nascosto, non tocca cache/timer di polling e mostra esito o errore senza esporre il token. Il controllo lato host `install.ps1 -Verify` introdotto in #23 resta disponibile e documentato.
- **Versione add-on:** portata a `0.3.0` in `widgets/dms1e4_pc_stats/addon.json` (dettaglio non richiesto dalla pagina Custom widgets, che usa l’export single-file).

## 2. Test aggiunti

- `tools/test_export_custom_widget.py` (7 test): export generato uguale al file committato, un solo `.dart`, dichiarazione `final widgetType = DashboardWidgetType(...)`, nessun import proprio/relativo, presenza di logica condivisa e nuovi messaggi/health check, assenza di fixture/token di test, rifiuto di export non validi o oltre 256 KB, rilevamento export non aggiornato.
- `test/dms1e4_pc_stats_custom_widget_test.dart` (3 test): regole di upload sull’`app-ref`, accettazione e storage tramite `CodeWidgets.install`, nome file/`widgetType` coerenti e assenza di token di test.
- `test/dms1e4_pc_stats_test.dart`: testi di aiuto delle quattro opzioni; messaggi azionabili e distinti; `fetchPcStatsHealth` con percorso fisso `/v1/health`, Bearer opzionale e mapping errori; nota `cpu_temp_unavailable` senza falso errore; verifica manuale solo al tocco, senza richieste in `build`, con polling/timer invariati e nessuna chiamata da tile nascosto; layout 2×2 con testo ingrandito per errore, controllo di connessione e nota `cpu_temp_unavailable`.
- `test/pc_stats_api_test.dart`: parsing di `PcStatsHealth` valido e rifiuto di corpi malformati/non `ok`.
- `test/pc_stats_fake_host_test.dart`: verifica reale HTTPS di `/v1/health` con CA attendibile, token valido/mancante, scenario stats `500` (health resta `200`) e CA non attendibile; nessun token negli errori.

## 3. Verifiche eseguite

Ambiente locale Windows: Flutter 3.47.7 (Dart 3.13.5), HomeCanvas all’`app-ref` `9e3b4403e61d722f379c78db761808f8e75b4a03` (2.1.1+14), Python 3.13.17 e OpenSSL per il fake host. La sorgente single-file è stata copiata in `HOMECANVAS_WIDGETS` prima di `scripts/widget-build.sh generate`, come in CI.

| Verifica | Esito |
|---|---|
| `python3 tools/export_custom_widget.py --check` | **Export corrente e valido** (59.740 byte) |
| `python3 tools/test_export_custom_widget.py` | **7 test superati** |
| `python3 tools/catalogue.py check` | **Nothing to put right**; unico avviso atteso: permesso `network` usato |
| `python3 tools/catalogue.py check --app <HomeCanvas app-ref>` | **Nothing to put right** |
| `python3 tools/test_catalogue.py` | **20 test superati** |
| `python3 tools/test_fake_host.py` | **8 test superati** |
| `flutter analyze --no-pub --no-fatal-infos --no-fatal-warnings lib/dashboard/widgets/custom test/addons` | **No issues found** (include add-on multi-file e export Custom widget) |
| `flutter test --no-pub test/addons test/editor_schema_test.dart` | **74 test superati**, 2 saltati (test del catalogo HomeCanvas che richiedono gli altri add-on non presenti) |
| `tool/addon_shots_test.dart` con `ADDON_SHOTS=dms1e4_pc_stats` | screenshot rigenerato, invariato (960×600, 29.506 byte, SHA-256 `C460C7FA65A9BA4F973ED13FE483742C205EF72854011CD3DC5938FF5A2C4B0E`) |
| CI PR #36 (`Safety and tools`, `Core tests (Ubuntu)`, `Host build and tests (Windows)`, `Widget compatibility (HomeCanvas app-ref)`) | **PASS** |

- **Screenshot e segreti:** lo screenshot deriva solo dai `preview` e non contiene indirizzi reali, nomi o token; i test usano solo token fittizi (`test-only-fake-token`, `fake-token-for-tests-only`), mai mostrati a schermo, in log, screenshot o repository.
- **Rischi/follow-up:** la verifica end-to-end sul Pi, l’upload reale dalla pagina Custom widgets e la prova da zero del percorso utente restano in #26/#25; la verifica dalla libreria di terze parti resta in #29 dopo pubblicazione e approvazione esplicita. Il repository resta privato e non è stata aperta alcuna PR al catalogo HomeCanvas.
